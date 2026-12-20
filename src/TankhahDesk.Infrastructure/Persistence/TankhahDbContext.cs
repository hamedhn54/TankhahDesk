using Microsoft.EntityFrameworkCore;
using TankhahDesk.Core.Entities;

namespace TankhahDesk.Infrastructure.Persistence;

public sealed class TankhahDbContext(DbContextOptions<TankhahDbContext> options) : DbContext(options)
{
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CompanyDeposit> CompanyDeposits => Set<CompanyDeposit>();
    public DbSet<PettyCash> PettyCashFunds => Set<PettyCash>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<ExpenseChangeLog> ExpenseChangeLogs => Set<ExpenseChangeLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PettyCashNumber).HasMaxLength(50).IsRequired();
            entity.Property(x => x.CategoryName).HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.RelatedPeople).HasMaxLength(1000);
            entity.Property(x => x.PrivateNote).HasMaxLength(4000);
            entity.Property(x => x.SearchKeywords).HasMaxLength(1000);
            entity.HasIndex(x => new { x.PettyCashNumber, x.TransactionDate });
        });
        modelBuilder.Entity<CompanyDeposit>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TrackingCode).HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(1000);
        });
        modelBuilder.Entity<ExpenseCategory>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
        });
        modelBuilder.Entity<ExpenseChangeLog>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PettyCashNumber).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.PettyCashNumber, x.ChangedAtUtc });
        });
        modelBuilder.Entity<PettyCash>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Number).HasMaxLength(50).IsRequired();
            entity.Property(x => x.SettlementStatus).HasMaxLength(100).IsRequired();
            entity.Property(x => x.FinanceFeedback).HasMaxLength(4000);
            entity.HasIndex(x => x.Number).IsUnique();
        });
    }
}