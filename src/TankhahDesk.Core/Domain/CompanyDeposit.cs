namespace TankhahDesk.Core.Domain;

public sealed class CompanyDeposit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public long AmountRial { get; set; }
    public string? BankTrackingNumber { get; set; }
    public string? Description { get; set; }
    public int? PettyCashNumber { get; set; }
    public string? ReceiptRelativePath { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}
