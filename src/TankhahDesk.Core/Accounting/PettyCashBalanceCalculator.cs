using TankhahDesk.Core.Entities;

namespace TankhahDesk.Core.Accounting;

public static class PettyCashBalanceCalculator
{
    public static long Calculate(
        PettyCash pettyCash,
        IEnumerable<CompanyDeposit> deposits,
        IEnumerable<Expense> expenses)
    {
        ArgumentNullException.ThrowIfNull(pettyCash);
        var received = deposits
            .Where(x => !x.IsDeleted && string.Equals(x.PettyCashNumber, pettyCash.Number, StringComparison.Ordinal))
            .Aggregate(0L, (total, item) => checked(total + item.AmountRial));
        var spent = expenses
            .Where(x => !x.IsDeleted && string.Equals(x.PettyCashNumber, pettyCash.Number, StringComparison.Ordinal))
            .Aggregate(0L, (total, item) => checked(total + item.AmountRial + item.BankFeeRial));
        return checked(pettyCash.CarriedForwardRial + received - spent);
    }
}