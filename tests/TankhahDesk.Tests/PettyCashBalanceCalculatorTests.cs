using TankhahDesk.Core.Accounting;
using TankhahDesk.Core.Entities;
using Xunit;

namespace TankhahDesk.Tests;

public sealed class PettyCashBalanceCalculatorTests
{
    [Fact]
    public void Calculate_IncludesCarryForwardAndOnlyMatchingNumberTransactions()
    {
        var pettyCash = new PettyCash { Number = "50", CarriedForwardRial = 2_000_000 };
        var deposits = new[]
        {
            new CompanyDeposit { PettyCashNumber = "50", AmountRial = 5_000_000 },
            new CompanyDeposit { PettyCashNumber = "49", AmountRial = 9_000_000 }
        };
        var expenses = new[]
        {
            new Expense { PettyCashNumber = "50", AmountRial = 1_000_000, BankFeeRial = 10_000 }
        };
        Assert.Equal(5_990_000, PettyCashBalanceCalculator.Calculate(pettyCash, deposits, expenses));
    }

    [Fact]
    public void Calculate_IgnoresSoftDeletedItems()
    {
        var pettyCash = new PettyCash { Number = "51", CarriedForwardRial = 100 };
        var deposits = new[] { new CompanyDeposit { PettyCashNumber = "51", AmountRial = 500, IsDeleted = true } };
        var expenses = new[] { new Expense { PettyCashNumber = "51", AmountRial = 200, IsDeleted = true } };
        Assert.Equal(100, PettyCashBalanceCalculator.Calculate(pettyCash, deposits, expenses));
    }
}