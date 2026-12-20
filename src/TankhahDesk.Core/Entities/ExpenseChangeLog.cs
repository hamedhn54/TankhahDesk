namespace TankhahDesk.Core.Entities;

public sealed class ExpenseChangeLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExpenseId { get; set; }
    public string PettyCashNumber { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? BeforeJson { get; set; }
    public string AfterJson { get; set; } = string.Empty;
}