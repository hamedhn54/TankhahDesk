using TankhahDesk.Core.Domain;

namespace TankhahDesk.Core.Accounting;

/// <summary>Pure accounting calculations. Administrative settlement and carry-forward never alter bank cash.</summary>
public static class BalanceCalculator
{
    public static long CalculateBankBalance(IEnumerable<CompanyDeposit> deposits, IEnumerable<Expense> expenses)
    {
        var incoming = deposits.Where(x => !x.IsDeleted).Aggregate(0L, (sum, x) => checked(sum + x.AmountRial));
        var outgoing = expenses.Where(x => !x.IsDeleted).Aggregate(0L, (sum, x) => checked(sum + x.TotalDebitRial));
        return checked(incoming - outgoing);
    }

    public static long CalculatePettyCashBalance(int number, long openingCarryForwardRial,
        IEnumerable<Expense> expenses) => checked(openingCarryForwardRial - expenses
            .Where(x => !x.IsDeleted && x.PettyCashNumber == number)
            .Aggregate(0L, (sum, x) => checked(sum + x.TotalDebitRial)));

    public static long CalculateCarryForward(long previousPettyCashBalanceRial) => previousPettyCashBalanceRial;
}
