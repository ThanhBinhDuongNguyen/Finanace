using Finance.Application.Reconciliation;
using Finance.Domain.Reconciliation;
using Microsoft.EntityFrameworkCore;
using Finance.Domain.Imports;
using Finance.Domain.Extensions;
using System.Text.Json;

namespace Finance.Infrastructure.Persistence;

public sealed class EfReconciliationRepository(FinanceDbContext db) : IReconciliationRepository
{
    public Task<Payout?> FindPayoutAsync(Guid id, CancellationToken cancellationToken) => db.Payouts.FindAsync([id], cancellationToken).AsTask();
    public Task<Payout?> FindPayoutByExternalIdAsync(string externalId, string shopCode, CancellationToken cancellationToken) => db.Payouts.SingleOrDefaultAsync(value => value.ExternalId == externalId && value.ShopCode == shopCode, cancellationToken);
    public Task<BankTransaction?> FindBankTransactionAsync(Guid id, CancellationToken cancellationToken) => db.BankTransactions.FindAsync([id], cancellationToken).AsTask();
    public Task<BankTransaction?> FindBankTransactionByExternalIdAsync(string externalId, string shopCode, CancellationToken cancellationToken) => db.BankTransactions.SingleOrDefaultAsync(value => value.ExternalId == externalId && value.ShopCode == shopCode, cancellationToken);
    public Task<ReconciliationCase?> FindCaseAsync(Guid id, CancellationToken cancellationToken) => db.ReconciliationCases.Include(v => v.StatementAllocations).Include(v => v.BankAllocations).SingleOrDefaultAsync(v => v.Id == id, cancellationToken);
    public async Task AddPayoutAsync(Payout payout, CancellationToken cancellationToken) { db.Payouts.Add(payout); await db.SaveChangesAsync(cancellationToken); }
    public async Task AddBankTransactionAsync(BankTransaction transaction, CancellationToken cancellationToken) { db.BankTransactions.Add(transaction); await db.SaveChangesAsync(cancellationToken); }
    public async Task AddCaseAsync(ReconciliationCase value, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var payout=await db.Payouts.SingleAsync(p=>p.Id==value.PayoutId,ct);
        if(await db.ReconciliationCases.AnyAsync(c=>c.PayoutId==value.PayoutId,ct))throw new InvalidOperationException("Payout đã có case đối soát. Chỉnh case hiện tại nếu chưa xác nhận.");
        await ValidateAllocations(value,payout,Guid.Empty,ct);
        db.ReconciliationCases.Add(value);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<ReconciliationCase> UpdateCaseAsync(Guid id,ReconciliationCase draft,int expectedVersion,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var current=await db.ReconciliationCases.Include(x=>x.StatementAllocations).Include(x=>x.BankAllocations).SingleOrDefaultAsync(x=>x.Id==id,ct)??throw new ArgumentException("Không tìm thấy case trong scope.");
        if(current.Version!=expectedVersion||current.Status==ReconciliationStatus.FullyMatched)throw new InvalidOperationException("Case đã thay đổi hoặc đã xác nhận. Không sửa phân bổ đã chốt.");
        if(draft.PayoutId!=current.PayoutId)throw new ArgumentException("Không đổi payout của case hiện tại.");
        var payout=await db.Payouts.SingleAsync(x=>x.Id==current.PayoutId,ct);
        await ValidateAllocations(draft,payout,current.Id,ct);
        var before=JsonSerializer.Serialize(current);
        db.RemoveRange(current.BankAllocations);db.RemoveRange(current.StatementAllocations);
        current.BankAllocations.Clear();current.StatementAllocations.Clear();
        current.BankAllocations.AddRange(draft.BankAllocations.Select(x=>new BankAllocation{ReconciliationCaseId=current.Id,BankTransactionId=x.BankTransactionId,Amount=x.Amount}));current.StatementAllocations.AddRange(draft.StatementAllocations.Select(x=>new StatementAllocation{ReconciliationCaseId=current.Id,ImportLineId=x.ImportLineId,OrderLineId=x.OrderLineId,Amount=x.Amount}));
        current.BankTransactionId=draft.BankTransactionId;current.Difference=draft.Difference;current.Tolerance=draft.Tolerance;current.Evidence=draft.Evidence;current.Reason=draft.Reason;current.ProposedBy=draft.ProposedBy;current.ReviewedBy=null;current.Status=draft.Status;current.Version++;
        db.Add(new FinanceExtensionAudit{ShopCode=payout.ShopCode,SourceId=current.Id,Action="ReconciliationReworked",Actor=draft.ProposedBy,Evidence=JsonSerializer.Serialize(new{before,after=current})});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return current;
    }
    private async Task ValidateAllocations(ReconciliationCase value,Payout payout,Guid excluded,CancellationToken ct)
    {
        if (value.BankAllocations.Select(b => b.BankTransactionId).Distinct().Count() != value.BankAllocations.Count || value.StatementAllocations.Select(a => a.ImportLineId).Distinct().Count() != value.StatementAllocations.Count) throw new ArgumentException("Allocation bị trùng trong request.");
        foreach (var allocation in value.BankAllocations)
        {
            var source = await db.BankTransactions.SingleAsync(b => b.Id == allocation.BankTransactionId, ct);
            var reserved = (await db.Set<BankAllocation>().Where(a => a.BankTransactionId == source.Id && a.ReconciliationCaseId != excluded).ToListAsync(ct)).Sum(a => a.Amount);
            if (allocation.Amount <= 0 || allocation.Amount + reserved > source.Amount) throw new InvalidOperationException("Bank allocation vượt số dư chưa phân bổ.");
        }
        foreach (var allocation in value.StatementAllocations)
        {
            var line = await db.ImportLines.SingleOrDefaultAsync(l => l.Id == allocation.ImportLineId, ct) ?? throw new ArgumentException("Không tìm thấy dòng statement.");
            var batch = await db.ImportBatches.SingleAsync(b => b.Id == line.ImportBatchId, ct);
            var used = (await db.Set<StatementAllocation>().Where(a => a.ImportLineId == line.Id && a.ReconciliationCaseId != excluded).ToListAsync(ct)).Sum(a => Math.Abs(a.Amount));
            if (line.Status != ImportLineStatus.Valid || batch.ShopCode != payout.ShopCode || batch.Currency != payout.Currency || batch.SourceType != ImportSourceType.MarketplaceStatement || Math.Sign(allocation.Amount) != Math.Sign(line.Amount) || Math.Abs(allocation.Amount) + used > Math.Abs(line.Amount)) throw new ArgumentException("Statement allocation không hợp lệ hoặc vượt nguồn.");
            if (allocation.OrderLineId is not null)
            {
                var order = await db.Set<FinanceOrderLine>().SingleOrDefaultAsync(o => o.Id == allocation.OrderLineId, ct) ?? throw new ArgumentException("Không tìm thấy order line.");
                var allocatedToOrder = (await db.Set<StatementAllocation>().Where(a => a.OrderLineId == order.Id && a.Amount > 0 && a.ReconciliationCaseId != excluded).ToListAsync(ct)).Sum(a => a.Amount);
                if (order.ShopCode != payout.ShopCode || order.Currency != payout.Currency || allocation.Amount > 0 && allocation.Amount + allocatedToOrder > order.NetAmount) throw new ArgumentException("Order allocation vượt doanh thu hoặc sai scope.");
            }
        }
        if (value.StatementAllocations.Count > 0 && value.StatementAllocations.Sum(a => a.Amount) != payout.Amount) throw new ArgumentException("Tổng statement allocation phải bằng payout.");
    }
    public async Task<decimal> GetToleranceAsync(string currency, DateOnly on, CancellationToken ct) => (await db.Set<TolerancePolicy>().Where(p => p.Currency == currency && p.EffectiveFrom <= on && p.EffectiveTo >= on).ToListAsync(ct)).SingleOrDefault()?.Amount ?? 0;
    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
    public async Task<IReadOnlyList<Payout>> GetPayoutsAsync(CancellationToken cancellationToken) => await db.Payouts.OrderByDescending(value => value.PayoutOn).ToListAsync(cancellationToken);
    public async Task<IReadOnlyList<BankTransaction>> GetBankTransactionsAsync(CancellationToken cancellationToken) => await db.BankTransactions.OrderByDescending(value => value.CreditedOn).ToListAsync(cancellationToken);
    public async Task<IReadOnlyList<ReconciliationCase>> GetCasesAsync(CancellationToken cancellationToken) => await db.ReconciliationCases.Include(v => v.StatementAllocations).Include(v => v.BankAllocations).ToListAsync(cancellationToken);
}
