using TankhahDesk.Core.Accounting;
using TankhahDesk.Core.Entities;
using Xunit;

namespace TankhahDesk.Tests;

public sealed class BankBalanceCalculatorTests
{
    [Fact]
    public void Calculate_IncludesDepositsAndDeductsExpenseAndBankFee()
    {
        var deposits = new[]
        {
            new CompanyDeposit { AmountRial = 10_000_000 },
            new CompanyDeposit { AmountRial = 2_000_000 }
        };
        var expenses = new[]
        {
            new Expense { AmountRial = 3_000_000, BankFeeRial = 25_000 }
        };

        var result = BankBalanceCalculator.Calculate(1_000_000, deposits, expenses);

        Assert.Equal(9_975_000, result);
    }

    [Fact]
    public void Calculate_IgnoresSoftDeletedTransactions()
    {
        var deposits = new[]
        {
            new CompanyDeposit { AmountRial = 5_000_000, IsDeleted = true }
        };
        var expenses = new[]
        {
            new Expense { AmountRial = 1_000_000, BankFeeRial = 10_000, IsDeleted = true }
        };

        var result = BankBalanceCalculator.Calculate(7_500_000, deposits, expenses);

        Assert.Equal(7_500_000, result);
    }
}
