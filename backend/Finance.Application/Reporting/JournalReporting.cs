using Finance.Domain.Ledger;

namespace Finance.Application.Reporting;

public sealed record AccountAmount(string AccountCode, decimal Debit, decimal Credit) { public decimal Balance => Debit - Credit; }
public sealed record JournalAmounts(decimal GrossRevenue, decimal Deductions, decimal NetRevenue, decimal Cogs,
    decimal SellingExpense, decimal AdminExpense, decimal OperatingExpense, decimal GrossProfit, decimal ManagementProfit,
    decimal? GrossMarginPercent, decimal? ManagementMarginPercent, decimal CashIn, decimal CashOut, decimal CashNet,
    IReadOnlyList<AccountAmount> Accounts)
{
    public decimal TotalDebit => Accounts.Sum(x => x.Debit);
    public decimal TotalCredit => Accounts.Sum(x => x.Credit);
    public bool IsBalanced => TotalDebit == TotalCredit;
}

public sealed record TrialAccount(string AccountCode, decimal OpeningDebit, decimal OpeningCredit, decimal Debit, decimal Credit, decimal ClosingDebit, decimal ClosingCredit);

public static class JournalReporting
{
    public static IReadOnlyList<TrialAccount> TrialBalance(IEnumerable<JournalEntry> prior, IEnumerable<JournalEntry> current)
    {
        var opening = Summarize(prior).Accounts.ToDictionary(x => x.AccountCode);
        var movement = Summarize(current).Accounts.ToDictionary(x => x.AccountCode);
        return opening.Keys.Union(movement.Keys).Order(StringComparer.Ordinal).Select(code =>
        {
            var before = opening.GetValueOrDefault(code)?.Balance ?? 0;
            var debit = movement.GetValueOrDefault(code)?.Debit ?? 0;
            var credit = movement.GetValueOrDefault(code)?.Credit ?? 0;
            var after = before + debit - credit;
            return new TrialAccount(code, Math.Max(before, 0), Math.Max(-before, 0), debit, credit, Math.Max(after, 0), Math.Max(-after, 0));
        }).ToArray();
    }

    public static JournalAmounts Summarize(IEnumerable<JournalEntry> source)
    {
        var entries = source.ToArray();
        var accounts = entries.SelectMany(x => x.Lines).GroupBy(x => x.AccountCode)
            .Select(g => new AccountAmount(g.Key, g.Sum(x => x.Debit), g.Sum(x => x.Credit))).OrderBy(x => x.AccountCode).ToArray();
        decimal Net(string prefix) => accounts.Where(x => x.AccountCode.StartsWith(prefix, StringComparison.Ordinal)).Sum(x => x.Credit - x.Debit);
        var gross = Net("511"); var deductions = -Net("521"); var net = gross - deductions; var cogs = -Net("632");
        var selling = -Net("641"); var admin = -Net("642"); var operating = selling + admin; var profit = net - cogs - operating;
        // Net each journal first: a transfer between 111/112 contributes no external cash movement.
        var cash = entries.Select(x => x.Lines.Where(l => l.AccountCode.StartsWith("111", StringComparison.Ordinal) || l.AccountCode.StartsWith("112", StringComparison.Ordinal)).Sum(l => l.Debit - l.Credit)).ToArray();
        var incoming = cash.Where(x => x > 0).Sum(); var outgoing = -cash.Where(x => x < 0).Sum();
        return new(gross, deductions, net, cogs, selling, admin, operating, net - cogs, profit,
            net == 0 ? null : (net - cogs) / net * 100, net == 0 ? null : profit / net * 100,
            incoming, outgoing, incoming - outgoing, accounts);
    }
}
