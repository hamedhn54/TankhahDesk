using System.Windows;
using System.Windows.Threading;

namespace TankhahDesk.App;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            AppDataService.LogException("Unhandled WPF dispatcher exception", e.Exception);
            MessageBox.Show(
                $"یک خطای پیش‌بینی‌نشده رخ داد. جزئیات در فایل application-errors.log ذخیره شد.\n\n{e.Exception.GetType().Name}: {e.Exception.Message}",
                "خطای برنامه", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }
}
