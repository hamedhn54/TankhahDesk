using TankhahDesk.Core.Accounting;
using TankhahDesk.Core.Domain;
using Xunit;

namespace TankhahDesk.Tests;

public sealed class BalanceCalculatorTests
{
    [Fact]
    public void BankBalance_IncludesExpenseAndBankFee_AndExcludesDeletedRecords()
    {
        var deposits = new[] { new CompanyDeposit { AmountRial = 10_000 } };
        var expenses = new[]
        {
            new Expense { AmountRial = 2_000, BankFeeRial = 100 },
            new Expense { AmountRial = 1_000, BankFeeRial = 50, IsDeleted = true }
        };
        Assert.Equal(7_900, BalanceCalculator.CalculateBankBalance(deposits, expenses));
    }

    [Fact]
    public void CarryForward_IsInternalAndEqualsPreviousPettyCashBalance()
        => Assert.Equal(5_500, BalanceCalculator.CalculateCarryForward(5_500));

    [Fact]
    public void PettyCashBalance_UsesOpeningCarryForwardAndItsOwnExpensesOnly()
    {
        var expenses = new[]
        {
            new Expense { PettyCashNumber = 12, AmountRial = 1_000, BankFeeRial = 20 },
            new Expense { PettyCashNumber = 13, AmountRial = 500, BankFeeRial = 0 }
        };
        Assert.Equal(3_980, BalanceCalculator.CalculatePettyCashBalance(12, 5_000, expenses));
    }
}
