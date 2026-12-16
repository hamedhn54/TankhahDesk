using Microsoft.EntityFrameworkCore;
using TankhahDesk.Core.Domain;

namespace TankhahDesk.Infrastructure.Persistence;

public sealed class TankhahDbContext(DbContextOptions<TankhahDbContext> options) : DbContext(options)
{
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpenseAttachment> ExpenseAttachments => Set<ExpenseAttachment>();
    public DbSet<CompanyDeposit> CompanyDeposits => Set<CompanyDeposit>();
    public DbSet<PettyCash> PettyCashes => Set<PettyCash>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Expense>().HasKey(x => x.Id);
        modelBuilder.Entity<Expense>().Property(x => x.AmountRial).IsRequired();
        modelBuilder.Entity<Expense>().Property(x => x.BankFeeRial).IsRequired();
        modelBuilder.Entity<Expense>().Property(x => x.RelatedPeople).HasConversion(
            v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
            v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>());
        modelBuilder.Entity<Expense>().Property(x => x.SearchKeywords).HasConversion(
            v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
            v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>());
        modelBuilder.Entity<Expense>().HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.ExpenseId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CompanyDeposit>().HasKey(x => x.Id);
        modelBuilder.Entity<PettyCash>().HasKey(x => x.Id);
        modelBuilder.Entity<PettyCash>().HasIndex(x => x.Number).IsUnique();
    }
}
