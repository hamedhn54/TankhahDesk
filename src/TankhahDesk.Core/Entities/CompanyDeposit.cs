namespace TankhahDesk.Core.Entities;

public sealed class CompanyDeposit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime TransactionDate { get; set; }
    public long AmountRial { get; set; }
    public string? TrackingCode { get; set; }
    public string? Description { get; set; }
    public string? PettyCashNumber { get; set; }
    public string? ReceiptPath { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}