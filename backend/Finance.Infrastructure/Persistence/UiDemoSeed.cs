using Finance.Domain.Imports;
using Finance.Domain.Reconciliation;
using Finance.Domain.Ledger;
using Finance.Domain.Exceptions;
using Finance.Domain.Classification;
using Finance.Domain.Extensions;
using Finance.Domain.Planning;
using Finance.Application.Planning;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Finance.Infrastructure.Persistence;

public static class UiDemoSeed
{
    public static async Task InitializeAsync(FinanceDbContext db)
    {
        await RetailDemoSeed.InitializeAsync(db);
        const string marker = "ui-demo-v1";
        const string shop = "TIKTOK-HCM";
        if (await db.Set<FinanceExtensionAudit>().IgnoreQueryFilters().AnyAsync(x => x.Actor == marker)) return;
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime.AddHours(7));
        var month = new DateOnly(today.Year, today.Month, 1);
        var batch = new ImportBatch { ShopCode = shop, Currency = "VND", SourceType = ImportSourceType.MarketplaceStatement, Period = month, Checksum = marker, ImportedBy = marker, ImportedAt = now };
        var bankBatch = new ImportBatch { ShopCode = shop, Currency = "VND", SourceType = ImportSourceType.BankStatement, Period = month, Checksum = marker + "-bank", ImportedBy = marker, ImportedAt = now };
        var banks = new List<BankTransaction>();
        for (var i = 0; i < 20; i++)
        {
            var bank = new BankTransaction { ExternalId = $"DEMO-BANK-{i + 1:000}", ShopCode = shop, Currency = "VND", Amount = 1_000_000 + i * 100_000, CreditedOn = today.AddDays(-i) };
            banks.Add(bank); db.BankTransactions.Add(bank);
            bankBatch.Lines.Add(new ImportLine { ImportBatchId = bankBatch.Id, ExternalId = bank.ExternalId, SourceKey = marker + "-bank-" + i, Amount = bank.Amount, OccurredOn = bank.CreditedOn, BusinessType = "DEMO_BANK_CREDIT", RawData = "UI DEMO fictional bank statement", Status = ImportLineStatus.Valid });
        }
        for (var i = 0; i < 8; i++)
        {
            var difference = i < 6 ? 0 : i % 2 == 0 ? 15000 : -10000;
            var payout = new Payout { ExternalId = $"DEMO-PAYOUT-{i + 1:000}", ShopCode = shop, Currency = "VND", Amount = banks[i].Amount - difference, PayoutOn = banks[i].CreditedOn };
            db.Payouts.Add(payout);
            var line = new ImportLine { ImportBatchId = batch.Id, ExternalId = payout.ExternalId, SourceKey = marker + "-payout-" + i, Amount = payout.Amount, OccurredOn = payout.PayoutOn, BusinessType = "DEMO_PAYOUT", RawData = "UI DEMO fictional marketplace statement", Status = ImportLineStatus.Valid };
            batch.Lines.Add(line);
            var rec = new ReconciliationCase { PayoutId = payout.Id, BankTransactionId = banks[i].Id, Difference = difference, Tolerance = 0,
                Status = i < 4 ? ReconciliationStatus.FullyMatched : i < 6 ? ReconciliationStatus.Candidate : ReconciliationStatus.Disputed,
                Evidence = "UI DEMO: statement and bank fixtures", Reason = difference == 0 ? "Exact match - UI demo" : "Fee variance - UI demo", ProposedBy = "maker", ReviewedBy = i < 4 ? "checker" : null, CreatedAt = now.AddDays(-i) };
            rec.StatementAllocations.Add(new StatementAllocation { ReconciliationCaseId = rec.Id, ImportLineId = line.Id, Amount = payout.Amount });
            rec.BankAllocations.Add(new BankAllocation { ReconciliationCaseId = rec.Id, BankTransactionId = banks[i].Id, Amount = banks[i].Amount });
            db.ReconciliationCases.Add(rec);
        }
        db.ImportBatches.AddRange(batch, bankBatch);
        for (var i = 0; i < 12; i++)
        {
            var journal = new JournalEntry { ReferenceType = "DEMO_OPENING", ReferenceId = "DEMO-JOURNAL-" + i, ShopCode = shop, Currency = "VND", Period = month, PostedBy = "controller", Evidence = "UI DEMO - fictional balanced journal", Reason = "Local UI demonstration", PostedAt = now.AddDays(-i) };
            journal.Lines.Add(new JournalLine { JournalEntryId = journal.Id, AccountCode = "112", Debit = 1000000 + i * 10000 });
            journal.Lines.Add(new JournalLine { JournalEntryId = journal.Id, AccountCode = "131", Credit = 1000000 + i * 10000 });
            db.JournalEntries.Add(journal);
        }
        for (var i = 0; i < 4; i++)
        {
            var exception = new FinanceException { ReferenceType = "DEMO_PAYOUT", ReferenceId = $"DEMO-PAYOUT-{i + 5:000}", ShopCode = shop, ReasonCode = i % 2 == 0 ? "DEMO_FEE_VARIANCE" : "DEMO_MISSING_EVIDENCE",
                Amount = 15000, Owner = "maker", DueOn = today.AddDays(i - 1), Evidence = "UI DEMO variance evidence", CreatedBy = marker,
                Status = new[] { FinanceExceptionStatus.Open, FinanceExceptionStatus.WaitingExternal, FinanceExceptionStatus.PendingApproval, FinanceExceptionStatus.Closed }[i] };
            exception.Activities.Add(new ExceptionActivity { FinanceExceptionId = exception.Id, Action = "Created", Actor = marker, Note = "UI DEMO case", Evidence = "UI DEMO" });
            if (i == 3)
            {
                exception.Activities.Add(new ExceptionActivity { FinanceExceptionId = exception.Id, Action = "Approved", Actor = "checker", Note = "Independent demo review", Evidence = "UI DEMO verified resolution" });
                exception.Activities.Add(new ExceptionActivity { FinanceExceptionId = exception.Id, Action = "Closed", Actor = "maker", Note = "Verified fixture outcome", Evidence = "UI DEMO verified resolution" });
            }
            db.FinanceExceptions.Add(exception);
        }
        var mapping = new ClassificationMapping { SourceType = ImportSourceType.MarketplaceStatement, SourceBusinessType = "DEMO_PAYOUT", TargetCategory = "Revenue", Version = 1, EffectiveFrom = today.AddDays(-30), CreatedBy = marker };
        db.ClassificationMappings.Add(mapping);
        foreach (var line in batch.Lines)
            db.ClassifiedTransactions.Add(new ClassifiedTransaction { ImportBatchId = batch.Id, ImportLineId = line.Id, ClassificationMappingId = mapping.Id, Category = "Revenue", Status = ClassificationStatus.Classified, ClassifiedBy = marker });
        (string Sku, string Name, long Price, long Cost)[] catalog =
        [
        ("DEMO-EAR-001", "Tai nghe Nexus Air", 349000L, 199000L),
        ("DEMO-HOM-014", "Den ban Lumi", 459000L, 260000L),
        ("DEMO-CBL-008", "Cap USB-C 1m", 99000L, 45000L),
        ("DEMO-SPK-004", "Loa Bluetooth S400", 699000L, 390000L),
        ("DEMO-KBD-005", "Ban phim Compact", 890000L, 510000L),
        ("DEMO-MSE-006", "Chuot Wireless", 249000L, 130000L),
        ("DEMO-HUB-007", "Hub USB-C 6 cong", 549000L, 300000L),
        ("DEMO-PWB-009", "Pin du phong 10000", 399000L, 220000L),
        ("DEMO-CAM-010", "Webcam Full HD", 599000L, 340000L),
        ("DEMO-STD-011", "Gia do laptop", 299000L, 160000L),
        ("DEMO-CHR-012", "Sac nhanh 30W", 329000L, 180000L),
        ("DEMO-BAG-013", "Tui chong soc laptop", 199000L, 90000L),
        ];
        for (var i = 0; i < 12; i++)
        {
            var item = catalog[i];
            var line = new FinanceOrderLine { ExternalId = $"DEMO-LINE-{i + 1:000}", OrderId = $"DEMO-SO-{i + 1:000}", ShopCode = shop, LegalEntity = "LE-DEMO", Channel = "TIKTOK", Currency = "VND", Sku = item.Sku, SkuGroup = "DEMO-ELECTRONICS", Quantity = 1, NetAmount = item.Price, OccurredOn = today.AddDays(-i), Evidence = "UI DEMO snapshot - not a live OMS connection", ImportedBy = marker };
            db.Set<FinanceOrderLine>().Add(line);
            db.Set<FinanceCostLayer>().Add(new FinanceCostLayer { ShopCode = shop, Sku = item.Sku, Currency = "VND", SourceReceiptId = $"DEMO-GRN-{i + 1:000}", Quantity = 100, UnitCost = item.Cost, ReceivedOn = today.AddDays(-30), Evidence = "UI DEMO receipt cost layer" });
            if (i < 3) db.Set<FinanceRefundRequest>().Add(new FinanceRefundRequest { ShopCode = shop, SourceRequestId = $"DEMO-REFUND-{i + 1:000}", OrderLineId = line.Id, Amount = item.Price, RequestedBy = "maker", Reason = "UI DEMO return request", Evidence = "UI DEMO - no inventory change" });
        }
        if (!await db.Set<SourceAuthority>().IgnoreQueryFilters().AnyAsync(x => x.ShopCode == shop))
            db.Set<SourceAuthority>().Add(new SourceAuthority { ShopCode = shop, Mode = "Local", ApprovedBy = marker });
        var policy = new FinanceCostPolicy { ShopCode = shop, SkuGroup = "DEMO-ELECTRONICS", Period = month, Method = CostMethod.Fifo, ApprovedBy = "controller", Evidence = "UI DEMO FIFO policy" };
        db.Set<FinanceCostPolicy>().Add(policy);
        var demoOrders = db.ChangeTracker.Entries<FinanceOrderLine>().Select(x => x.Entity).ToArray();
        var demoLayers = db.ChangeTracker.Entries<FinanceCostLayer>().Select(x => x.Entity).ToArray();
        foreach (var line in demoOrders.Take(6))
            db.Set<FinanceCostAssessment>().Add(new FinanceCostAssessment { OrderLineId = line.Id, ShopCode = shop, Status = FinanceCostStatus.Temporary,
                Amount = demoLayers.Single(x => x.Sku == line.Sku).UnitCost, Evidence = "UI DEMO provisional cost - not final", AssessedBy = "maker", PostedOn = today });
        for (var i = 0; i < 3; i++)
        {
            var document = new FinanceDocument { ShopCode = shop, ExternalId = "UI-DEMO-DOC-" + i, Kind = "DEMO_STATEMENT", SourceId = batch.Id };
            var content = System.Text.Encoding.UTF8.GetBytes("UI DEMO - fictional statement " + i);
            document.Revisions.Add(new FinanceDocumentRevision { FinanceDocumentId = document.Id, Version = 1, FileName = "ui-demo-statement-" + i + ".txt",
                Content = content, Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)), Reason = "Fictional UI sample", UploadedBy = "maker",
                Status = new[] { FinanceDocumentStatus.PendingReview, FinanceDocumentStatus.Verified, FinanceDocumentStatus.Rejected }[i],
                ReviewedBy = i == 0 ? null : "checker", ReviewedAt = i == 0 ? null : now, ReviewNote = i == 0 ? null : "UI DEMO independent review" });
            db.Set<FinanceDocument>().Add(document);
        }
        var accountChange = new PayoutAccountChange { ShopCode = shop, SourceRequestId = "UI-DEMO-ACCOUNT-CHANGE", NewAccountReference = "DEMO-ACCOUNT-NOT-A-REAL-BANK",
            IndependentChannelEvidence = "UI DEMO verification call", Reason = "Fictional UI demo account", ProposedBy = "maker", Status = PayoutAccountChangeStatus.Approved,
            ApprovedBy = "checker", ApprovedAt = now, ApprovalEvidence = "UI DEMO independent checker" };
        if (!await db.Set<PayoutReceivingAccount>().IgnoreQueryFilters().AnyAsync(x => x.ShopCode == shop && x.DeactivatedAt == null))
        {
            db.Set<PayoutAccountChange>().Add(accountChange);
            db.Set<PayoutReceivingAccount>().Add(new PayoutReceivingAccount { ShopCode = shop, AccountReference = accountChange.NewAccountReference, ApprovedChangeId = accountChange.Id });
        }
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        if (!await db.PlanningSheets.IgnoreQueryFilters().AnyAsync(x => x.ShopCode == shop && x.Currency == "VND" && x.SheetKey == "cash"))
        {
            var cash = new CashPlan(monday, 50_000_000, 10_000_000, Enumerable.Range(0, 13).SelectMany(i => new[] { new CashEntry(monday.AddDays(i * 7), "In", 5_000_000 + i * 200000, "UI DEMO payout"), new CashEntry(monday.AddDays(i * 7 + 2), "Out", 6_000_000, "UI DEMO purchase") }).ToArray());
            CommercialPlanning.Project(cash, "VND");
            db.PlanningSheets.Add(new PlanningSheet { ShopCode = shop, Currency = "VND", SheetKey = "cash", Version = 1, Payload = JsonSerializer.Serialize(cash, json), UpdatedBy = marker, UpdatedAt = now });
        }
        var key = "daily:" + month.ToString("yyyy-MM");
        if (!await db.PlanningSheets.IgnoreQueryFilters().AnyAsync(x => x.ShopCode == shop && x.Currency == "VND" && x.SheetKey == key))
        {
            var daily = new DailyPlan(month, Enumerable.Range(0, today.Day).Select(i => new DailyInput(month.AddDays(i), 10 + i, 15 + i, 5_000_000 + i * 100000, 150000, 700000, 2_500_000, i % 3 == 0 ? 349000 : 0, 500000)).ToArray());
            CommercialPlanning.Report(daily, "VND");
            db.PlanningSheets.Add(new PlanningSheet { ShopCode = shop, Currency = "VND", SheetKey = key, Version = 1, Payload = JsonSerializer.Serialize(daily, json), UpdatedBy = marker, UpdatedAt = now });
        }
        db.Set<FinanceExtensionAudit>().Add(new FinanceExtensionAudit { ShopCode = shop, Actor = marker, Action = "DemoDataSeeded", Evidence = "Fictional UI demo data; existing records preserved" });
        await db.SaveChangesAsync();
    }
}
