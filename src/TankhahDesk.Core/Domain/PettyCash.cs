namespace TankhahDesk.Core.Domain;

public enum SettlementStatus { ReadyToSubmit, Submitted, NeedsCorrection, Approved }

public sealed class PettyCash
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Number { get; set; }
    public DateOnly StartDate { get; set; }
    public string? Description { get; set; }
    public long OpeningCarryForwardRial { get; set; }
    public bool IsActive { get; set; }
    public SettlementStatus SettlementStatus { get; set; } = SettlementStatus.ReadyToSubmit;
    public string? FinanceFeedback { get; set; }
}
