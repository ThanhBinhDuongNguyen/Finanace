using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Finance.Infrastructure.Persistence;

namespace Finance.Tests;

public sealed class FinanceFactory : WebApplicationFactory<Program>
{
    readonly string database = Path.Combine(Path.GetTempPath(), "finance-tests-" + Guid.NewGuid() + ".db");
    // Each factory owns a fresh file: tests never touch the developer database.
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development").ConfigureServices(services =>
    {
        services.RemoveAll<DbContextOptions<FinanceDbContext>>();
        services.RemoveAll<FinanceDbContext>();
        services.AddDbContext<FinanceDbContext>(options => options.UseSqlite($"Data Source={database}"));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
    });
}

public sealed class FinanceApiTests
{
    static HttpClient Client(FinanceFactory factory) { var client = factory.CreateClient(new() { AllowAutoRedirect = false }); client.DefaultRequestHeaders.Add("X-Finance-Client", "web"); return client; }
    static async Task Login(HttpClient client, string username) => (await client.PostAsJsonAsync("/api/auth/login", new { username, password = "FinanceDemo!2026" })).EnsureSuccessStatusCode();
    static async Task<JsonElement> Post(HttpClient client, string path, object payload) { var response = await client.PostAsJsonAsync(path, payload); Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync()); return (await response.Content.ReadFromJsonAsync<JsonElement>()); }
    static object Batch(string id, decimal amount = 100) => new { sourceType = "MarketplaceStatement", shopCode = "TIKTOK-HCM", currency = "VND", period = "2026-12-01", importedBy = "spoofed", lines = new[] { new { externalId = id, amount, occurredOn = "2026-12-10", businessType = "Revenue", rawData = (string?)null } } };

    [Fact]
    public async Task Authentication_and_shop_scope_apply_to_reads_and_writes()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/finance/import-batches")).StatusCode);
        await Login(client, "maker");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/finance/ledger/periods/close", new { shopCode = "TIKTOK-HCM", period = "2026-12-01", closedBy = "controller" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/finance/import-batches", new { shopCode = "SHOPEE-HCM", sourceType = "MarketplaceStatement", currency = "VND", period = "2026-12-01", importedBy = "admin", lines = new[] { new { externalId = "x", amount = 10, occurredOn = "2026-12-01", businessType = "Revenue" } } })).StatusCode);
        await Login(client, "admin");
        await Post(client, "/api/finance/import-batches", new { shopCode = "SHOPEE-HCM", sourceType = "MarketplaceStatement", currency = "VND", period = "2026-12-01", importedBy = "admin", lines = new[] { new { externalId = "other-shop", amount = 10, occurredOn = "2026-12-01", businessType = "Revenue" } } });
        await Login(client, "maker");
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("maker", me.GetProperty("username").GetString());
        var rows = await client.GetFromJsonAsync<JsonElement>("/api/finance/import-batches");
        Assert.True(rows.GetArrayLength() == 0, rows.ToString());
    }

    [Fact]
    public async Task Import_preview_is_readonly_and_duplicate_events_are_quarantined()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        await Post(client, "/api/finance/import-batches/preview", Batch("one"));
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/finance/import-batches")).GetArrayLength());
        var first = await Post(client, "/api/finance/import-batches", Batch("one"));
        var retry = await Post(client, "/api/finance/import-batches", Batch("one"));
        Assert.Equal(first.GetProperty("id").GetString(), retry.GetProperty("id").GetString());
        Assert.True(retry.GetProperty("isDuplicate").GetBoolean());
        var changedAmount = await Post(client, "/api/finance/import-batches", Batch("one", 200));
        Assert.Equal(1, changedAmount.GetProperty("quarantinedLines").GetInt32());
        var differentId = await Post(client, "/api/finance/import-batches", Batch("two"));
        Assert.NotEqual(first.GetProperty("id").GetString(), differentId.GetProperty("id").GetString());
    }

    [Fact]
    public async Task Journal_export_matches_period_currency_and_scope_and_logout_revokes_session()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        object Journal(string id, string period, string currency) => new { shopCode = "TIKTOK-HCM", currency, referenceType = "Settlement", referenceId = id, period, postedBy = "spoofed", reason = "Verified adjustment", evidence = "approved-evidence", lines = new[] { new { accountCode = "112", debit = 100m, credit = 0m }, new { accountCode = "511", debit = 0m, credit = 100m } } };
        await Post(client, "/api/finance/ledger/journals", Journal("export-dec-vnd", "2026-12-01", "VND"));
        await Post(client, "/api/finance/ledger/journals", Journal("export-nov-vnd", "2026-11-01", "VND"));
        await Post(client, "/api/finance/ledger/journals", Journal("export-dec-usd", "2026-12-01", "USD"));
        var csv = await client.GetStringAsync("/api/finance/reports/journals.csv?shopCode=TIKTOK-HCM&currency=VND&period=2026-12-01");
        Assert.Contains("export-dec-vnd", csv);
        Assert.DoesNotContain("export-nov-vnd", csv);
        Assert.DoesNotContain("export-dec-usd", csv);
        var report = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/ledger?shopCode=TIKTOK-HCM&currency=VND&period=2026-12-01");
        Assert.Equal(100m, report.GetProperty("netRevenue").GetDecimal());
        Assert.Equal(1, report.GetProperty("entries").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/finance/reports/journals.csv?shopCode=SHOPEE-HCM")).StatusCode);
        (await client.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Management_report_uses_journals_with_scope_currency_missing_and_cash_transfer_controls()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "admin");
        async Task Journal(string id, string debit, string credit, decimal amount, string currency = "VND", string period = "2026-12-01", string shop = "TIKTOK-HCM") => await Post(client, "/api/finance/ledger/journals", new { shopCode = shop, currency, referenceType = "Manual", referenceId = id, period, postedBy = "ignored", reason = "Checked source", evidence = "approved", lines = new[] { new { accountCode = debit, debit = amount, credit = 0m }, new { accountCode = credit, debit = 0m, credit = amount } } });
        await Journal("report-sale", "112", "511", 1000.25m);
        await Journal("report-return", "521", "112", 100.25m);
        await Journal("report-cogs", "632", "156", 300m);
        await Journal("report-selling", "641", "112", 50m);
        await Journal("report-admin", "642", "112", 20m);
        await Journal("report-transfer", "111", "112", 200m);
        await Journal("report-usd", "112", "511", 999m, currency: "USD");
        await Journal("report-next-year", "112", "511", 777m, period: "2027-01-01");
        await Journal("report-other-shop", "112", "511", 888m, shop: "SHOPEE-HCM");
        await Journal("report-opening", "112", "411", 500m, period: "2025-12-01");
        await Login(client, "maker");
        var report = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/management?shopCode=TIKTOK-HCM&currency=VND&year=2026");
        var totals = report.GetProperty("totals");
        Assert.Equal(900m, totals.GetProperty("netRevenue").GetDecimal());
        Assert.Equal(300m, totals.GetProperty("cogs").GetDecimal());
        Assert.Equal(530m, totals.GetProperty("managementProfit").GetDecimal());
        Assert.Equal(1000.25m, totals.GetProperty("cashIn").GetDecimal());
        Assert.Equal(170.25m, totals.GetProperty("cashOut").GetDecimal());
        Assert.Equal(830m, totals.GetProperty("cashNet").GetDecimal());
        Assert.True(totals.GetProperty("isBalanced").GetBoolean());
        Assert.Equal("CarriedFromRecordedJournals", report.GetProperty("openingBalanceStatus").GetString());
        Assert.Equal(1, report.GetProperty("priorJournalCount").GetInt32());
        var cashAccount = report.GetProperty("trialAccounts").EnumerateArray().Single(x => x.GetProperty("accountCode").GetString() == "112");
        Assert.Equal(500m, cashAccount.GetProperty("openingDebit").GetDecimal());
        Assert.Equal(1130m, cashAccount.GetProperty("closingDebit").GetDecimal());
        var closingDebit = report.GetProperty("trialAccounts").EnumerateArray().Sum(x => x.GetProperty("closingDebit").GetDecimal());
        var closingCredit = report.GetProperty("trialAccounts").EnumerateArray().Sum(x => x.GetProperty("closingCredit").GetDecimal());
        Assert.Equal(closingDebit, closingCredit);
        Assert.Equal(JsonValueKind.Null, report.GetProperty("months")[0].GetProperty("amounts").ValueKind);
        Assert.Equal(6, report.GetProperty("months")[11].GetProperty("journalCount").GetInt32());
        var ledger = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/ledger?shopCode=TIKTOK-HCM&currency=VND&period=2026-12-01");
        Assert.Equal(ledger.GetProperty("managementProfit").GetDecimal(), totals.GetProperty("managementProfit").GetDecimal());
        await Post(client, "/api/finance/import-batches", Batch("report-unknown"));
        var partial = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/management?shopCode=TIKTOK-HCM&currency=VND&year=2026");
        Assert.Equal("Provisional", partial.GetProperty("sourceStatus").GetString());
        Assert.Equal(1, partial.GetProperty("unknownCount").GetInt32());
        var csv = await client.GetStringAsync("/api/finance/reports/management.csv?shopCode=TIKTOK-HCM&currency=VND&year=2026");
        Assert.Contains("definitionVersion,management-journal-v2", csv);
        Assert.Contains("unknownCount,1", csv);
        Assert.Contains("openingDebit,openingCredit,movementDebit,movementCredit,closingDebit,closingCredit", csv);
        var december = csv.Split("\r\n").Single(line => line.StartsWith("12,")).Split(',');
        Assert.Equal("6", december[1]);
        Assert.Equal(900m, decimal.Parse(december[3], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(530m, decimal.Parse(december[6], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(830m, decimal.Parse(december[9], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("", december[10]);
        var missing = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/management?shopCode=TIKTOK-HCM&currency=VND&year=1999");
        Assert.Equal("Missing", missing.GetProperty("sourceStatus").GetString());
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("totals").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/finance/reports/management?shopCode=SHOPEE-HCM&currency=VND&year=2026")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/finance/reports/management.csv?shopCode=SHOPEE-HCM&currency=VND&year=2026")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/finance/reports/management?shopCode=TIKTOK-HCM&currency=VND&year=0")).StatusCode);
    }

    [Fact]
    public void Journal_reversals_keep_decimal_balance_and_undefined_margins()
    {
        var sale = new Finance.Domain.Ledger.JournalEntry { Lines = [new() { AccountCode = "112", Debit = 0.3m }, new() { AccountCode = "511", Credit = 0.1m }, new() { AccountCode = "511", Credit = 0.2m }] };
        var reversal = new Finance.Domain.Ledger.JournalEntry { Lines = [new() { AccountCode = "511", Debit = 0.3m }, new() { AccountCode = "112", Credit = 0.3m }] };
        var result = Finance.Application.Reporting.JournalReporting.Summarize([sale, reversal]);
        Assert.True(result.IsBalanced);
        Assert.Equal(0m, result.NetRevenue);
        Assert.Equal(0m, result.ManagementProfit);
        Assert.Equal(0m, result.CashNet);
        Assert.Null(result.GrossMarginPercent);
        Assert.Null(result.ManagementMarginPercent);
    }

    [Fact]
    public async Task Journal_retry_is_idempotent_and_whole_month_is_closed()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        object Journal(string id, string period, decimal amount = 100) => new { shopCode = "TIKTOK-HCM", currency = "VND", referenceType = "Settlement", referenceId = id, period, postedBy = "spoofed", reason = "Verified adjustment", evidence = "approved-evidence", lines = new[] { new { accountCode = "112", debit = amount, credit = 0m }, new { accountCode = "511", debit = 0m, credit = amount } } };
        var entry = await Post(client, "/api/finance/ledger/journals", Journal("j1", "2026-12-15"));
        Assert.Equal(entry.GetProperty("id").GetString(), (await Post(client, "/api/finance/ledger/journals", Journal("j1", "2026-12-20"))).GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/finance/ledger/journals", Journal("j1", "2026-12-15", 200))).StatusCode);
        await Login(client, "controller");
        (await client.PostAsJsonAsync("/api/finance/ledger/periods/close", new { shopCode = "TIKTOK-HCM", period = "2026-12-31", closedBy = "spoofed" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/finance/ledger/journals", Journal("j2", "2026-12-02"))).StatusCode);
        var reverse = await Post(client, $"/api/finance/ledger/journals/{entry.GetProperty("id").GetString()}/reverse", new { period = "2027-01-02", postedBy = "spoofed" });
        Assert.Equal(entry.GetProperty("id").GetString(), reverse.GetProperty("reversesJournalEntryId").GetString());
    }

    [Fact]
    public async Task WaitingExternal_needs_verified_outcome_and_real_checker()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        var entry = await Post(client, "/api/finance/exceptions", new { referenceType = "Statement", referenceId = "ex1", shopCode = "TIKTOK-HCM", reasonCode = "FEE", amount = 10, owner = "maker", dueOn = "2026-12-31", evidence = "source", createdBy = "fake" });
        var path = "/api/finance/exceptions/" + entry.GetProperty("id").GetString();
        await Post(client, path + "/wait-external", new { actor = "fake", note = "sent ticket", evidence = "ticket" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path + "/request-closure", new { actor = "fake", note = "sent", evidence = "ticket" })).StatusCode);
        await Post(client, path + "/request-closure", new { actor = "fake", note = "bank compensation verified", evidence = "bank-proof", outcome = "Verified" });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path + "/approve-closure", new { actor = "checker", note = "yes", evidence = "review" })).StatusCode);
        await Login(client, "checker");
        var closed = await Post(client, path + "/approve-closure", new { actor = "fake", note = "yes", evidence = "review" });
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Unmapped_line_can_be_reclassified_after_mapping_added()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        var batch = await Post(client, "/api/finance/import-batches", Batch("mapping"));
        var path = $"/api/finance/classification/batches/{batch.GetProperty("id").GetString()}/classify";
        Assert.Equal(1, (await Post(client, path, new { effectiveOn = "2026-12-10", actor = "fake" })).GetProperty("unmapped").GetInt32());
        await Login(client, "admin");
        var mapping = new { sourceType = "MarketplaceStatement", sourceBusinessType = "Revenue", targetCategory = "Revenue", version = 1, effectiveFrom = "2026-01-01", effectiveTo = "2026-12-31", createdBy = "fake" };
        (await client.PostAsJsonAsync("/api/finance/classification/mappings", mapping)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/finance/classification/mappings", mapping)).StatusCode);
        Assert.Equal(1, (await Post(client, path, new { effectiveOn = "2030-01-01", actor = "fake" })).GetProperty("classified").GetInt32());
    }

    [Fact]
    public async Task Reconciliation_requires_statement_scope_and_cannot_reuse_bank_money()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        await Post(client, "/api/finance/import-batches", Batch("settlement", 100));
        var batch = (await client.GetFromJsonAsync<JsonElement>("/api/finance/import-batches"))[0];
        var lineId = batch.GetProperty("lines")[0].GetProperty("id").GetString();
        var order = await Post(client, "/api/finance/extensions/orders", new { externalId = "order-line-1", orderId = "order-1", shopCode = "TIKTOK-HCM", legalEntity = "ENTITY-1", channel = "TikTok", currency = "VND", sku = "SKU-1", skuGroup = "Fashion", quantity = 1, netAmount = 100, occurredOn = "2026-12-10", evidence = "OMS-delivered" });
        await client.PostAsJsonAsync("/api/finance/reconciliation/payouts", new { externalId = "p1", shopCode = "TIKTOK-HCM", currency = "VND", amount = 100, payoutOn = "2026-12-10" });
        await client.PostAsJsonAsync("/api/finance/reconciliation/payouts", new { externalId = "p2", shopCode = "TIKTOK-HCM", currency = "VND", amount = 100, payoutOn = "2026-12-10" });
        await client.PostAsJsonAsync("/api/finance/reconciliation/bank-transactions", new { externalId = "b1", shopCode = "TIKTOK-HCM", currency = "VND", amount = 100, creditedOn = "2026-12-11" });
        var payouts = await client.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/payouts");
        var banks = await client.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/bank-transactions");
        var firstPayout = payouts.EnumerateArray().First(p => p.GetProperty("externalId").GetString() == "p1").GetProperty("id").GetString();
        var secondPayout = payouts.EnumerateArray().First(p => p.GetProperty("externalId").GetString() == "p2").GetProperty("id").GetString();
        object Case(string? payoutId, int tolerance = 0) => new { payoutId, bankTransactionId = banks[0].GetProperty("id").GetString(), tolerance, evidence = "bank-credit-proof", proposedBy = "checker", reason = "Source payout reference verified", allocations = new[] { new { importLineId = lineId, amount = 100, orderLineId = order.GetProperty("id").GetString() } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/finance/reconciliation/cases", Case(firstPayout, 100))).StatusCode);
        var candidate = await Post(client, "/api/finance/reconciliation/cases", Case(firstPayout));
        Assert.Equal("Candidate", candidate.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/finance/reconciliation/cases", Case(secondPayout))).StatusCode);
        await Login(client, "checker");
        var matched = await Post(client, $"/api/finance/reconciliation/cases/{candidate.GetProperty("id").GetString()}/confirm?expectedVersion=1", "maker");
        Assert.Equal("FullyMatched", matched.GetProperty("status").GetString());
        Assert.Equal("checker", matched.GetProperty("reviewedBy").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/finance/reports/journals.csv?shopCode=SHOPEE-HCM")).StatusCode);
        var report = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/ledger?shopCode=TIKTOK-HCM&currency=VND&period=2026-12-01");
        Assert.Equal(100, report.GetProperty("receivedCash").GetDecimal());
        Assert.Equal("Missing", report.GetProperty("sourceStatus").GetString());
        var management = await client.GetFromJsonAsync<JsonElement>("/api/finance/reports/management?shopCode=TIKTOK-HCM&currency=VND&year=2026");
        Assert.Equal(100m, management.GetProperty("months")[11].GetProperty("matchedBankReceived").GetDecimal());
        Assert.Equal(JsonValueKind.Null, management.GetProperty("months")[11].GetProperty("amounts").ValueKind);
    }

    [Fact]
    public async Task Source_switch_requires_independent_approval_and_blocks_old_writer()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "admin");
        var request = await Post(client, "/api/finance/sources/switch-requests", new { shopCode = "TIKTOK-HCM", targetMode = "Connected", expectedVersion = 1, checkpoint = "source-checkpoint-1", mapping = new Dictionary<string, string> { ["local-shop"] = "TIKTOK-HCM" } });
        var path = "/api/finance/sources/switch-requests/" + request.GetProperty("id").GetString() + "/approve";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path, new { })).StatusCode);
        await Login(client, "checker");
        Assert.Equal("Connected", (await Post(client, path, new { })).GetProperty("mode").GetString());
        await Login(client, "maker");
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/finance/import-batches", Batch("old-writer"))).StatusCode);
    }

    [Fact]
    public async Task Concurrent_journal_posts_never_duplicate_financial_effect()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        var journal = new { shopCode = "TIKTOK-HCM", currency = "VND", referenceType = "Manual", referenceId = "concurrent-event", period = "2026-12-01", postedBy = "ignored", reason = "checked", evidence = "approved", lines = new[] { new { accountCode = "112", debit = 100, credit = 0 }, new { accountCode = "511", debit = 0, credit = 100 } } };
        var responses = await Task.WhenAll(client.PostAsJsonAsync("/api/finance/ledger/journals", journal), client.PostAsJsonAsync("/api/finance/ledger/journals", journal));
        Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, (await client.GetFromJsonAsync<JsonElement>("/api/finance/ledger/journals")).GetArrayLength());
    }

    [Fact]
    public async Task Checker_cannot_approve_beyond_monetary_limit()
    {
        await using var factory = new FinanceFactory(); using var client = Client(factory); await Login(client, "maker");
        (await client.PostAsJsonAsync("/api/finance/reconciliation/payouts", new { externalId = "high-payout", shopCode = "TIKTOK-HCM", currency = "VND", amount = 20_000_000, payoutOn = "2026-12-10" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/finance/reconciliation/bank-transactions", new { externalId = "high-bank", shopCode = "TIKTOK-HCM", currency = "VND", amount = 20_000_000, creditedOn = "2026-12-10" })).EnsureSuccessStatusCode();
        var payout = (await client.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/payouts"))[0];
        var bank = (await client.GetFromJsonAsync<JsonElement>("/api/finance/reconciliation/bank-transactions"))[0];
        var candidate = await Post(client, "/api/finance/reconciliation/cases", new { payoutId = payout.GetProperty("id").GetString(), bankTransactionId = bank.GetProperty("id").GetString(), tolerance = 0, evidence = "bank", proposedBy = "maker", reason = "payout source" });
        await Login(client, "checker");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/finance/reconciliation/cases/{candidate.GetProperty("id").GetString()}/confirm?expectedVersion=1", "checker")).StatusCode);
    }
}
