using System.IO;
using Microsoft.EntityFrameworkCore;
using TankhahDesk.Infrastructure.Persistence;
using TankhahDesk.Core.Entities;

namespace TankhahDesk.App;

internal static class AppDataService
{
    public static string RootPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TankhahDesk");
    public static string DatabasePath => Path.Combine(RootPath, "tankhahdesk.db");
    public static string AttachmentsPath => Path.Combine(RootPath, "Attachments");
    public static string TemplatePath => Path.Combine(RootPath, "statement-template-path.txt");

    public static TankhahDbContext CreateContext()
    {
        Directory.CreateDirectory(RootPath);
        Directory.CreateDirectory(AttachmentsPath);
        var options = new DbContextOptionsBuilder<TankhahDbContext>().UseSqlite($"Data Source={DatabasePath};Cache=Shared").EnableDetailedErrors().Options;
        return new TankhahDbContext(options);
    }

    public static void Initialize()
    {
        using var db = CreateContext();
        db.Database.EnsureCreated();
        if (!db.ExpenseCategories.Any())
        {
            var defaults = new[] { "حمل و نقل", "ایاب و ذهاب", "پذیرایی", "ملزومات اداری", "استخدام و منابع انسانی", "کارمزد بانکی", "سایر هزینه‌ها" };
            db.ExpenseCategories.AddRange(defaults.Select(name => new ExpenseCategory { Name = name, IsSystemDefault = true }));
            db.SaveChanges();
        }
        var cutoff = DateTime.UtcNow.AddDays(-60);
        db.Expenses.RemoveRange(db.Expenses.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
        db.CompanyDeposits.RemoveRange(db.CompanyDeposits.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
        db.SaveChanges();
    }

    public static string StoreAttachment(string sourcePath)
    {
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".pdf")) throw new InvalidOperationException("فقط فایل‌های JPG، PNG و PDF قابل پیوست هستند.");
        Directory.CreateDirectory(AttachmentsPath);
        var destination = Path.Combine(AttachmentsPath, $"{Guid.NewGuid():N}{extension}");
        File.Copy(sourcePath, destination, false);
        return destination;
    }
}