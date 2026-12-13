namespace Finance.Domain.Reconciliation;

public enum ReconciliationStatus { Candidate, FullyMatched, Disputed }

public sealed class Payout
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string ExternalId { get; init; } = string.Empty;
    public string ShopCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateOnly PayoutOn { get; init; }
}

public sealed class BankTransaction
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string ExternalId { get; init; } = string.Empty;
    public string ShopCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateOnly CreditedOn { get; init; }
}

public sealed class ReconciliationCase
{
    public int Version { get; set; } = 1;
    public string Reason { get; set; } = "";
    public List<StatementAllocation> StatementAllocations { get; set; } = [];
    public List<BankAllocation> BankAllocations { get; set; } = [];
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PayoutId { get; set; }
    public Guid BankTransactionId { get; set; }
    public decimal Difference { get; set; }
    public decimal Tolerance { get; set; }
    public ReconciliationStatus Status { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string ProposedBy { get; set; } = string.Empty;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StatementAllocation
{
    public Guid? OrderLineId { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ReconciliationCaseId { get; init; }
    public Guid ImportLineId { get; init; }
    public decimal Amount { get; init; }
}
public sealed class BankAllocation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ReconciliationCaseId { get; init; }
    public Guid BankTransactionId { get; init; }
    public decimal Amount { get; init; }
}
public sealed class TolerancePolicy
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Currency { get; init; } = "";
    public decimal Amount { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public DateOnly EffectiveTo { get; init; }
    public string ApprovedBy { get; init; } = "";
    public string Evidence { get; init; } = "";
}
