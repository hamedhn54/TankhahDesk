using System.IO;
using Microsoft.EntityFrameworkCore;
using TankhahDesk.Infrastructure.Persistence;

namespace TankhahDesk.App;

internal static class AppDataService
{
    private static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TankhahDesk");

    public static string DatabasePath => Path.Combine(Root, "tankhahdesk.db");

    public static TankhahDbContext CreateContext()
    {
        Directory.CreateDirectory(Root);
        var options = new DbContextOptionsBuilder<TankhahDbContext>()
            .UseSqlite($"Data Source={DatabasePath};Cache=Shared")
            .EnableDetailedErrors()
            .Options;
        return new TankhahDbContext(options);
    }

    public static void Initialize()
    {
        using var db = CreateContext();
        db.Database.EnsureCreated();
        var defaults = new[] { "حمل و نقل", "ایاب و ذهاب", "پذیرایی", "ملزومات اداری", "استخدام و منابع انسانی", "کارمزد بانکی", "سایر هزینه‌ها" };
        // Categories are stored as distinct category names on expenses; defaults are supplied by the entry UI.
        _ = defaults;
    }
}