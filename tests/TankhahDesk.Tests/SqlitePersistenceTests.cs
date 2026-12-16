using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TankhahDesk.Core.Entities;
using TankhahDesk.Infrastructure.Persistence;
using Xunit;

namespace TankhahDesk.Tests;

public sealed class SqlitePersistenceTests
{
    [Fact]
    public void LocalDatabase_PersistsExpensesDepositsAndPettyCash()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<TankhahDbContext>()
            .UseSqlite(connection)
            .Options;

        using (var db = new TankhahDbContext(options))
        {
            db.Database.EnsureCreated();
            db.PettyCashFunds.Add(new PettyCash
            {
                Number = "50",
                StartDate = new DateTime(2026, 12, 16),
                IsActive = true,
                CarriedForwardRial = 125_000
            });
            db.Expenses.Add(new Expense
            {
                PettyCashNumber = "50",
                TransactionDate = new DateTime(2026, 12, 16),
                Description = "هزینه آزمایشی",
                AmountRial = 2_000_000,
                BankFeeRial = 15_000,
                PrivateNote = "یادداشت خصوصی"
            });
            db.CompanyDeposits.Add(new CompanyDeposit
            {
                TransactionDate = new DateTime(2026, 12, 16),
                AmountRial = 3_000_000,
                PettyCashNumber = "50"
            });
            db.SaveChanges();
        }

        using (var verify = new TankhahDbContext(options))
        {
            Assert.Equal(1, verify.PettyCashFunds.Count());
            Assert.Equal(2_000_000, verify.Expenses.Single().AmountRial);
            Assert.Equal("یادداشت خصوصی", verify.Expenses.Single().PrivateNote);
            Assert.Equal(3_000_000, verify.CompanyDeposits.Single().AmountRial);
        }
    }

    [Fact]
    public void PettyCashNumber_IsUnique()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<TankhahDbContext>()
            .UseSqlite(connection)
            .Options;
        using var db = new TankhahDbContext(options);
        db.Database.EnsureCreated();
        db.PettyCashFunds.AddRange(
            new PettyCash { Number = "50", StartDate = DateTime.Today },
            new PettyCash { Number = "50", StartDate = DateTime.Today });
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }
}
