namespace TankhahDesk.Core.Entities;

public sealed class PettyCash
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Number { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public string? Description { get; set; }
    public long CarriedForwardRial { get; set; }
    public bool IsActive { get; set; }
    public string SettlementStatus { get; set; } = "آماده ارائه";
    public string? FinanceFeedback { get; set; }
}