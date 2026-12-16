namespace TankhahDesk.Core.Entities;

public sealed class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PettyCashNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long AmountRial { get; set; }
    public long BankFeeRial { get; set; }
    public string? BankTrackingCode { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}
