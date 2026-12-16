using Microsoft.EntityFrameworkCore;
using Microsoft.UI.Xaml;
using TankhahDesk.Infrastructure.Persistence;

namespace TankhahDesk.App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = "TankhahDesk | مدیریت تنخواه";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TankhahDesk");
            Directory.CreateDirectory(folder);
            var databasePath = Path.Combine(folder, "tankhahdesk.db");
            var options = new DbContextOptionsBuilder<TankhahDbContext>()
                .UseSqlite($"Data Source={databasePath}")
                .Options;
            using var db = new TankhahDbContext(options);
            db.Database.EnsureCreated();
            DatabaseStatus.Text = "پایگاه داده محلی با موفقیت آماده شد.\n" + databasePath;
        }
        catch (Exception ex)
        {
            DatabaseStatus.Text = "راه‌اندازی پایگاه داده ناموفق بود: " + ex.Message;
        }
    }
}
