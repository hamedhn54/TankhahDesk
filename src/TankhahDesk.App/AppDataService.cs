using System.Data.Common;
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
    public static string OpeningBalancePath => Path.Combine(RootPath, "opening-bank-balance-rial.txt");

    public static long GetOpeningBankBalanceRial()
    {
        if (!File.Exists(OpeningBalancePath)) return 0;
        return long.TryParse(File.ReadAllText(OpeningBalancePath).Trim(), out var value) && value >= 0 ? value : 0;
    }

    public static void SetOpeningBankBalanceRial(long value)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "مانده افتتاحیه نمی‌تواند منفی باشد.");
        Directory.CreateDirectory(RootPath);
        File.WriteAllText(OpeningBalancePath, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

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
        // Lightweight additive schema upgrades keep user data intact between app versions.
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ExpenseCategories (Id TEXT NOT NULL CONSTRAINT PK_ExpenseCategories PRIMARY KEY, Name TEXT NOT NULL, IsActive INTEGER NOT NULL, IsSystemDefault INTEGER NOT NULL);");
        db.Database.ExecuteSqlRaw("CREATE UNIQUE INDEX IF NOT EXISTS IX_ExpenseCategories_Name ON ExpenseCategories (Name);");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ExpenseChangeLogs (Id TEXT NOT NULL CONSTRAINT PK_ExpenseChangeLogs PRIMARY KEY, ExpenseId TEXT NOT NULL, PettyCashNumber TEXT NOT NULL, ChangedAtUtc TEXT NOT NULL, Action TEXT NOT NULL, BeforeJson TEXT NULL, AfterJson TEXT NOT NULL);");
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_ExpenseChangeLogs_PettyCashNumber_ChangedAtUtc ON ExpenseChangeLogs (PettyCashNumber, ChangedAtUtc);");
        EnsureColumn(db, "Expenses", "SortOrder", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(db, "Expenses", "StatementNote", "TEXT NULL");
        EnsureColumn(db, "Expenses", "RelatedPeople", "TEXT NULL");
        EnsureColumn(db, "Expenses", "PrivateNote", "TEXT NULL");
        EnsureColumn(db, "Expenses", "SearchKeywords", "TEXT NULL");
        EnsureColumn(db, "Expenses", "AttachmentPathsJson", "TEXT NULL");
        EnsureColumn(db, "CompanyDeposits", "ReceiptPath", "TEXT NULL");
        EnsureColumn(db, "PettyCashFunds", "FinanceFeedback", "TEXT NULL");

        if (!db.ExpenseCategories.Any())
        {
            var defaults = new[] { "حمل و نقل", "ایاب و ذهاب", "پذیرایی", "ملزومات اداری", "استخدام و منابع انسانی", "کارمزد بانکی", "سایر هزینه‌ها" };
            db.ExpenseCategories.AddRange(defaults.Select(name => new ExpenseCategory { Name = name, IsSystemDefault = true }));
            db.SaveChanges();
        }
        // Preserve the existing visible order for legacy records, then append newly entered expenses.
        var legacyExpenses = db.Expenses.Where(x => x.SortOrder == 0).OrderByDescending(x => x.TransactionDate).ThenBy(x => x.Id).ToList();
        if (legacyExpenses.Count > 0)
        {
            var nextOrder = db.Expenses.Where(x => x.SortOrder > 0).Select(x => (int?)x.SortOrder).Max() ?? 0;
            foreach (var expense in legacyExpenses) expense.SortOrder = ++nextOrder;
            db.SaveChanges();
        }

        var cutoff = DateTime.UtcNow.AddDays(-60);
        db.Expenses.RemoveRange(db.Expenses.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
        db.CompanyDeposits.RemoveRange(db.CompanyDeposits.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
        db.SaveChanges();
    }

    private static void EnsureColumn(DbContext db, string table, string column, string definition)
    {
        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed) connection.Open();
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info({table});";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return;
        }
        finally { if (wasClosed) connection.Close(); }
        var sql = (table, column) switch
        {
            ("Expenses", "SortOrder") => "ALTER TABLE Expenses ADD COLUMN SortOrder INTEGER NOT NULL DEFAULT 0;",
            ("Expenses", "StatementNote") => "ALTER TABLE Expenses ADD COLUMN StatementNote TEXT NULL;",
            ("Expenses", "RelatedPeople") => "ALTER TABLE Expenses ADD COLUMN RelatedPeople TEXT NULL;",
            ("Expenses", "PrivateNote") => "ALTER TABLE Expenses ADD COLUMN PrivateNote TEXT NULL;",
            ("Expenses", "SearchKeywords") => "ALTER TABLE Expenses ADD COLUMN SearchKeywords TEXT NULL;",
            ("Expenses", "AttachmentPathsJson") => "ALTER TABLE Expenses ADD COLUMN AttachmentPathsJson TEXT NULL;",
            ("CompanyDeposits", "ReceiptPath") => "ALTER TABLE CompanyDeposits ADD COLUMN ReceiptPath TEXT NULL;",
            ("PettyCashFunds", "FinanceFeedback") => "ALTER TABLE PettyCashFunds ADD COLUMN FinanceFeedback TEXT NULL;",
            _ => throw new InvalidOperationException("Unsupported schema upgrade.")
        };
        db.Database.ExecuteSqlRaw(sql);
    }

    public static void LogException(string operation, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(RootPath);
            File.AppendAllText(Path.Combine(RootPath, "application-errors.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {operation}{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}");
        }
        catch { }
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