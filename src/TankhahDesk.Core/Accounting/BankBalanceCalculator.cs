using TankhahDesk.Core.Entities;

namespace TankhahDesk.Core.Accounting;

public static class BankBalanceCalculator
{
    public static long Calculate(
        long openingBalanceRial,
        IEnumerable<CompanyDeposit> deposits,
        IEnumerable<Expense> expenses)
    {
        var depositTotal = deposits
            .Where(x => !x.IsDeleted)
            .Aggregate(0L, (total, item) => checked(total + item.AmountRial));

        var expenseTotal = expenses
            .Where(x => !x.IsDeleted)
            .Aggregate(0L, (total, item) =>
                checked(total + item.AmountRial + item.BankFeeRial));

        return checked(openingBalanceRial + depositTotal - expenseTotal);
    }
}
