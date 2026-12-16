namespace TankhahDesk.Core.Entities;

public sealed class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PettyCashNumber { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTime TransactionDate { get; set; }
    public string? CategoryName { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? StatementNote { get; set; }
    public long AmountRial { get; set; }
    public long BankFeeRial { get; set; }
    public string? BankTrackingCode { get; set; }
    public string? RelatedPeople { get; set; }
    public string? PrivateNote { get; set; }
    public string? SearchKeywords { get; set; }
    public string? AttachmentPathsJson { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}