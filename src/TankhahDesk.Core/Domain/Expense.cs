namespace TankhahDesk.Core.Domain;

/// <summary>All monetary values are integer Rial. Private metadata is deliberately separate from official fields.</summary>
public sealed class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int PettyCashNumber { get; set; }
    public DateOnly Date { get; set; }
    public Guid CategoryId { get; set; }
    public string OfficialDescription { get; set; } = string.Empty;
    public long AmountRial { get; set; }
    public long BankFeeRial { get; set; }
    public string? BankTrackingCode { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public List<string> RelatedPeople { get; set; } = [];
    public string? PrivateNote { get; set; }
    public List<string> SearchKeywords { get; set; } = [];
    public List<ExpenseAttachment> Attachments { get; set; } = [];
    public long TotalDebitRial => checked(AmountRial + BankFeeRial);
}

public sealed class ExpenseAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExpenseId { get; set; }
    public string RelativePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;
}
