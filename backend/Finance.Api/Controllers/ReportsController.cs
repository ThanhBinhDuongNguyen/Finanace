using Finance.Application.Reporting;
using System.Globalization;
using System.Text;
using Finance.Application.Security;
using Finance.Domain.Imports;
using Finance.Domain.Classification;
using Finance.Domain.Reconciliation;
using Finance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Controllers;

[ApiController, Route("api/finance/reports")]
public sealed class ReportsController(FinanceDbContext db, ICurrentActor actor) : ControllerBase
{
    [HttpGet("ledger")]
    public async Task<IActionResult> Ledger([FromQuery] string shopCode, [FromQuery] string currency, [FromQuery] DateOnly period, CancellationToken ct)
    {
        actor.RequireShop(shopCode);
        var shop = FinanceRules.Scope(shopCode); currency = FinanceRules.Scope(currency); period = FinanceRules.Month(period);
        var end = period.AddMonths(1);
        var entries = await db.JournalEntries.Include(j => j.Lines).Where(j => j.ShopCode == shop && j.Currency == currency && j.Period >= period && j.Period < end).ToListAsync(ct);
        var amounts = JournalReporting.Summarize(entries);
        var accounts = amounts.Accounts;
        var valid = await db.ImportBatches.Include(b => b.Lines).Where(b => b.ShopCode == shop && b.Currency == currency && b.Period >= period && b.Period < end).ToListAsync(ct);
        var classified = await db.ClassifiedTransactions.Where(t => t.Status == ClassificationStatus.Classified).Select(t => t.ImportLineId).ToListAsync(ct);
        var unknownCount = valid.SelectMany(b => b.Lines).Count(l => l.Status != ImportLineStatus.Valid || !classified.Contains(l.Id));
        var bankIds = await db.BankTransactions.Where(b => b.ShopCode == shop && b.Currency == currency && b.CreditedOn >= period && b.CreditedOn < end).Select(b => b.Id).ToListAsync(ct);
        var matched = await db.ReconciliationCases.Where(c => c.Status == ReconciliationStatus.FullyMatched).Select(c => c.Id).ToListAsync(ct);
        var bankAllocations = await db.Set<BankAllocation>().Where(a => matched.Contains(a.ReconciliationCaseId) && bankIds.Contains(a.BankTransactionId)).ToListAsync(ct);
        return Ok(new { shopCode = shop, currency, period, snapshotAt = DateTimeOffset.UtcNow, definitionVersion = "ledger-v1", timezone = "UTC", unknownCount,
            sourceStatus = entries.Count == 0 ? "Missing" : unknownCount > 0 ? "Provisional" : "PostedLedger",
            grossRevenue = amounts.GrossRevenue, deductions = amounts.Deductions, netRevenue = amounts.NetRevenue, cogs = amounts.Cogs, operatingExpense = amounts.OperatingExpense,
            managementProfit = amounts.ManagementProfit,
            receivedCash = bankAllocations.Sum(a => a.Amount), accounts, entries });
    }
    [HttpGet("management")]
    public async Task<IActionResult> Management([FromQuery] string shopCode, [FromQuery] string currency, [FromQuery] int year, CancellationToken ct)
    {
        actor.RequireShop(shopCode);
        if (year is < 1900 or > 9998) return BadRequest(new { message = "Năm báo cáo không hợp lệ." });
        var shop = FinanceRules.Scope(shopCode); currency = FinanceRules.Scope(currency);
        var from = new DateOnly(year, 1, 1); var to = from.AddYears(1);
        var entries = await db.JournalEntries.Include(x => x.Lines).Where(x => x.ShopCode == shop && x.Currency == currency && x.Period >= from && x.Period < to).ToListAsync(ct);
        var prior = await db.JournalEntries.Include(x => x.Lines).Where(x => x.ShopCode == shop && x.Currency == currency && x.Period < from).ToListAsync(ct);
        var imports = await db.ImportBatches.Include(x => x.Lines).Where(x => x.ShopCode == shop && x.Currency == currency && x.Period >= from && x.Period < to).ToListAsync(ct);
        var ids = imports.SelectMany(x => x.Lines).Select(x => x.Id).ToArray();
        var classified = (await db.ClassifiedTransactions.Where(x => ids.Contains(x.ImportLineId) && x.Status == ClassificationStatus.Classified).Select(x => x.ImportLineId).ToListAsync(ct)).ToHashSet();
        var bank = await db.BankTransactions.Where(x => x.ShopCode == shop && x.Currency == currency && x.CreditedOn >= from && x.CreditedOn < to).ToListAsync(ct);
        var bankIds = bank.Select(x => x.Id).ToArray();
        var matchedIds = await db.ReconciliationCases.Where(x => x.Status == ReconciliationStatus.FullyMatched).Select(x => x.Id).ToListAsync(ct);
        var allocations = await db.Set<BankAllocation>().Where(x => bankIds.Contains(x.BankTransactionId) && matchedIds.Contains(x.ReconciliationCaseId)).ToListAsync(ct);
        var months = Enumerable.Range(1, 12).Select(month =>
        {
            var posted = entries.Where(x => x.Period.Month == month).ToArray();
            var unknown = imports.Where(x => x.Period.Month == month).SelectMany(x => x.Lines).Count(x => x.Status != ImportLineStatus.Valid || !classified.Contains(x.Id));
            var monthBankIds = bank.Where(x => x.CreditedOn.Month == month).Select(x => x.Id).ToHashSet();
            var received = allocations.Where(x => monthBankIds.Contains(x.BankTransactionId)).ToArray();
            return new ManagementMonth(month, posted.Length, unknown, received.Length == 0 ? null : received.Sum(x => x.Amount), posted.Length == 0 ? null : JournalReporting.Summarize(posted));
        }).ToArray();
        var unknownCount = months.Sum(x => x.UnknownCount);
        return Ok(new ManagementYear(shop, currency, year, DateTimeOffset.UtcNow,
            entries.Count == 0 ? "Missing" : unknownCount > 0 ? "Provisional" : "PostedJournalsOnly", unknownCount,
            months, entries.Count == 0 ? null : JournalReporting.Summarize(entries), JournalReporting.TrialBalance(prior, entries), prior.Count));
    }

    [HttpGet("management.csv")]
    public async Task<IActionResult> ManagementCsv([FromQuery] string shopCode, [FromQuery] string currency, [FromQuery] int year, CancellationToken ct)
    {
        var response = await Management(shopCode, currency, year, ct);
        if (response is not OkObjectResult { Value: ManagementYear data }) return response;
        static string Cell(string text) { var value = text.AsSpan().TrimStart(); if (!value.IsEmpty && "=+-@".Contains(value[0])) text = "'" + text; return "\"" + text.Replace("\"", "\"\"") + "\""; }
        static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
        var rows = new List<string> { "timezone,UTC", $"snapshotAt,{Cell(data.SnapshotAt.ToString("O"))}",
            $"filters,{Cell($"{data.ShopCode}/{data.Currency}/{data.Year}")}", "definitionVersion,management-journal-v2",
            $"unknownCount,{data.UnknownCount}", $"openingBalanceStatus,{data.OpeningBalanceStatus}", $"sourceStatus,{data.SourceStatus}", "",
            "month,journalCount,unknownCount,netRevenue,cogs,operatingExpense,managementProfit,cashInJournal,cashOutJournal,cashNetJournal,matchedBankReceived" };
        foreach (var month in data.Months) rows.Add(string.Join(',', new[] { month.Month.ToString(), month.JournalCount.ToString(), month.UnknownCount.ToString(),
            Number(month.Amounts?.NetRevenue), Number(month.Amounts?.Cogs), Number(month.Amounts?.OperatingExpense), Number(month.Amounts?.ManagementProfit),
            Number(month.Amounts?.CashIn), Number(month.Amounts?.CashOut), Number(month.Amounts?.CashNet), Number(month.MatchedBankReceived) }));
        rows.Add(""); rows.Add("account,openingDebit,openingCredit,movementDebit,movementCredit,closingDebit,closingCredit");
        foreach (var account in data.TrialAccounts) rows.Add(string.Join(',', new[] { Cell(account.AccountCode), Number(account.OpeningDebit), Number(account.OpeningCredit), Number(account.Debit), Number(account.Credit), Number(account.ClosingDebit), Number(account.ClosingCredit) }));
        return File(Encoding.UTF8.GetBytes("\uFEFF" + string.Join("\r\n", rows)), "text/csv; charset=utf-8", $"finance-management-{year}.csv");
    }

    private sealed record ManagementMonth(int Month, int JournalCount, int UnknownCount, decimal? MatchedBankReceived, JournalAmounts? Amounts);
    private sealed record ManagementYear(string ShopCode, string Currency, int Year, DateTimeOffset SnapshotAt, string SourceStatus,
        int UnknownCount, IReadOnlyList<ManagementMonth> Months, JournalAmounts? Totals, IReadOnlyList<TrialAccount> TrialAccounts, int PriorJournalCount)
    {
        public string Timezone => "UTC";
        public string DefinitionVersion => "management-journal-v2";
        public string OpeningBalanceStatus => PriorJournalCount > 0 ? "CarriedFromRecordedJournals" : "NoPriorJournalHistory";
    }

    [HttpGet("journals.csv")]
    public async Task<IActionResult> Export([FromQuery] string shopCode, [FromQuery] string? currency, [FromQuery] DateOnly? period, CancellationToken ct)
    {
        actor.RequireShop(shopCode); var shop = FinanceRules.Scope(shopCode);
        var query = db.JournalEntries.Include(j => j.Lines).Where(j => j.ShopCode == shop);
        if (!string.IsNullOrWhiteSpace(currency)) { var selectedCurrency = FinanceRules.Scope(currency); query = query.Where(j => j.Currency == selectedCurrency); }
        if (period.HasValue) { var start = FinanceRules.Month(period.Value); var end = start.AddMonths(1); query = query.Where(j => j.Period >= start && j.Period < end); }
        var journals = await query.OrderBy(j => j.Period).ThenBy(j => j.Id).ToListAsync(ct);
        static string Cell(string value)
        {
            var trimmed = value.AsSpan().TrimStart();
            if (value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n') ||
                (!trimmed.IsEmpty && "=+-@".Contains(trimmed[0])))
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        var csv = new StringBuilder("JournalId,Source,Period,Currency,Account,Debit,Credit\r\n");
        foreach (var journal in journals) foreach (var line in journal.Lines) csv.AppendLine(string.Join(",", Cell(journal.Id.ToString()), Cell(journal.ReferenceId), Cell(journal.Period.ToString("yyyy-MM-dd")), Cell(journal.Currency), Cell(line.AccountCode), line.Debit.ToString(CultureInfo.InvariantCulture), line.Credit.ToString(CultureInfo.InvariantCulture)));
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "journals.csv");
    }
}
