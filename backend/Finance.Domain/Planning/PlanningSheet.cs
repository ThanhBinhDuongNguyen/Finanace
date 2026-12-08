namespace Finance.Domain.Planning;

public sealed class PlanningSheet
{
    public required string ShopCode { get; init; }
    public required string Currency { get; init; }
    public required string SheetKey { get; init; }
    public int Version { get; set; }
    public required string Payload { get; set; }
    public required string UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
