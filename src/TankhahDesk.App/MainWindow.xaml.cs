using System.Globalization;
using System.Data;
using ClosedXML.Excel;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.EntityFrameworkCore;
using TankhahDesk.Core.Entities;
using TankhahDesk.Core.Accounting;

namespace TankhahDesk.App;

public partial class MainWindow : Window
{
    private readonly PersianCalendar _calendar = new();
    private readonly string[] _categories = ["حمل و نقل", "ایاب و ذهاب", "پذیرایی", "ملزومات اداری", "استخدام و منابع انسانی", "کارمزد بانکی", "سایر هزینه‌ها"];
    private string? ActiveNumber;
    private string? _expenseEntryDate;

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            AppDataService.Initialize();
            TodayLabel.Text = $"امروز  {TodayJalali()}";
            RefreshDashboard();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"راه‌اندازی پایگاه داده انجام نشد.\n{ex.Message}", "TankhahDesk", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string TodayJalali()
    {
        var now = DateTime.Now;
        return $"{_calendar.GetYear(now):0000}/{_calendar.GetMonth(now):00}/{_calendar.GetDayOfMonth(now):00}";
    }

    private DateTime ParseJalali(string value)
    {
        var p = value.Trim().Replace('-', '/').Split('/');
        if (p.Length != 3 || !int.TryParse(p[0], out var y) || !int.TryParse(p[1], out var m) || !int.TryParse(p[2], out var d))
            throw new FormatException("تاریخ را به شکل 1405/09/25 وارد کنید.");
        return _calendar.ToDateTime(y, m, d, 0, 0, 0, 0);
    }

    private static string Money(long value) => $"{value:N0} ریال";
    private static TextBlock Text(string value, double size = 12, bool bold = false) =>
        new() { Text = value, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = new SolidColorBrush(Color.FromRgb(37, 53, 75)), Margin = new Thickness(0, 5, 0, 5) };
    private static TextBox Input(string hint, string? value = null)
    {
        var hasValue = !string.IsNullOrWhiteSpace(value);
        var box = new TextBox
        {
            Text = hasValue ? value! : hint, Tag = hint, ToolTip = hint,
            Foreground = hasValue ? new SolidColorBrush(Color.FromRgb(37, 53, 75)) : new SolidColorBrush(Color.FromRgb(145, 155, 170)),
            Height = 38, Padding = new Thickness(10, 7, 10, 7), FontSize = 12,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 227, 236)), BorderThickness = new Thickness(1), Background = Brushes.White
        };
        box.GotFocus += (_, _) =>
        {
            if (box.Text == (string)box.Tag) { box.Text = ""; box.Foreground = new SolidColorBrush(Color.FromRgb(37, 53, 75)); }
        };
        box.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(box.Text)) { box.Text = (string)box.Tag; box.Foreground = new SolidColorBrush(Color.FromRgb(145, 155, 170)); }
        };
        return box;
    }

    private static string InputValue(TextBox box) =>
        box.Text == (string?)box.Tag ? "" : box.Text.Trim();

    private static string InputValue(ComboBox box) => (box.Text ?? "").Trim();

    private static TextBox MoneyInput(string hint, string? value = null)
    {
        var box = Input(hint, string.IsNullOrWhiteSpace(value) ? null : FormatDigits(value));
        box.TextChanged += (_, _) =>
        {
            if (!box.IsKeyboardFocusWithin) return;
            var digits = new string(box.Text.Where(char.IsDigit).ToArray());
            if (digits.Length == 0) return;
            if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return;
            var formatted = number.ToString("N0", CultureInfo.InvariantCulture);
            if (box.Text == formatted) return;
            var caretFromEnd = box.Text.Length - box.CaretIndex;
            box.Text = formatted;
            box.CaretIndex = Math.Max(0, box.Text.Length - caretFromEnd);
        };
        return box;
    }

    private static string FormatDigits(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("N0", CultureInfo.InvariantCulture) : value;
    }
    private static Button Action(string caption, bool primary = false) =>
        new() { Content = caption, Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(4), MinWidth = 100, Cursor = System.Windows.Input.Cursors.Hand,
            Background = primary ? new SolidColorBrush(Color.FromRgb(57, 120, 212)) : new SolidColorBrush(Color.FromRgb(241, 244, 248)),
            Foreground = primary ? Brushes.White : new SolidColorBrush(Color.FromRgb(49, 68, 94)), BorderThickness = new Thickness(0), FontWeight = FontWeights.SemiBold };

    private void Navigate(string title, string subtitle, UIElement content)
    {
        PageTitle.Text = title;
        PageSubtitle.Text = subtitle;
        DashboardView.Visibility = Visibility.Collapsed;
        PageHost.Visibility = Visibility.Visible;
        PageHost.Content = content;
    }

    private Border PageCard(UIElement content) => new()
    {
        Background = Brushes.White, CornerRadius = new CornerRadius(16), BorderBrush = new SolidColorBrush(Color.FromRgb(233, 237, 243)),
        BorderThickness = new Thickness(1), Padding = new Thickness(22), Child = content,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.05 }
    };

    private void RefreshDashboard()
    {
        using var db = AppDataService.CreateContext();
        var expenses = db.Expenses.Where(x => !x.IsDeleted).ToList();
        var deposits = db.CompanyDeposits.Where(x => !x.IsDeleted).ToList();
        var active = db.PettyCashFunds.FirstOrDefault(x => x.IsActive);
        ActiveNumber = active?.Number;
        var expenseTotal = expenses.Aggregate(0L, (s, x) => checked(s + x.AmountRial));
        var fees = expenses.Aggregate(0L, (s, x) => checked(s + x.BankFeeRial));
        var depositTotal = deposits.Aggregate(0L, (s, x) => checked(s + x.AmountRial));
        var bank = checked(AppDataService.GetOpeningBankBalanceRial() + depositTotal - expenseTotal - fees);
        BankBalanceLabel.Text = Money(bank);
        DepositsTotalLabel.Text = depositTotal.ToString("N0");
        ExpensesTotalLabel.Text = expenseTotal.ToString("N0");
        FeesTotalLabel.Text = fees.ToString("N0");
        SidebarPettyCashBalance.Text = Money(bank);
        ActivePettyCashLabel.Text = active is null ? "ایجاد نشده" : $"شماره {active.Number}";
        SettlementStatusLabel.Text = active is null ? "هنوز تنخواهی ایجاد نشده است" : active.SettlementStatus;
        var recent = expenses.OrderByDescending(x => x.TransactionDate).Take(5).Select(x => $"{x.Description}   •   {Money(x.AmountRial + x.BankFeeRial)}").ToArray();
        RecentTransactionsPlaceholder.Text = recent.Length == 0 ? "پس از ثبت اولین تراکنش، گردش‌های اخیر در این بخش نمایش داده می‌شوند." : string.Join("\n\n", recent);

        CategoryChartHost.Children.Clear();
        var categoryTotals = expenses
            .GroupBy(x => string.IsNullOrWhiteSpace(x.CategoryName) ? "بدون دسته" : x.CategoryName!)
            .Select(g => new { Name = g.Key, Amount = g.Aggregate(0L, (sum, item) => checked(sum + item.AmountRial)) })
            .OrderByDescending(x => x.Amount).Take(6).ToList();
        if (categoryTotals.Count == 0)
        {
            CategoryChartHost.Children.Add(Text("هنوز هزینه‌ای برای تحلیل ثبت نشده است.", 11));
        }
        else
        {
            var max = Math.Max(1L, categoryTotals.Max(x => x.Amount));
            foreach (var item in categoryTotals)
            {
                var row = new StackPanel { Margin = new Thickness(0, 5, 0, 8) };
                var header = new DockPanel();
                header.Children.Add(Text(item.Name, 11, true));
                var amountText = Text(item.Amount.ToString("N0") + " ریال", 10);
                DockPanel.SetDock(amountText, Dock.Left);
                header.Children.Add(amountText);
                row.Children.Add(header);
                var track = new Border { Height = 9, Background = new SolidColorBrush(Color.FromRgb(238, 242, 247)), CornerRadius = new CornerRadius(5), ClipToBounds = true };
                var fill = new Border
                {
                    Height = 9,
                    Width = Math.Max(4, 300d * item.Amount / max),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    CornerRadius = new CornerRadius(5),
                    Background = new LinearGradientBrush(Color.FromRgb(75, 140, 231), Color.FromRgb(32, 166, 154), 0)
                };
                track.Child = fill;
                row.Children.Add(track);
                CategoryChartHost.Children.Add(row);
            }
        }
    }

    private static long CalculatePettyCashBalance(TankhahDesk.Infrastructure.Persistence.TankhahDbContext db, PettyCash p) =>
        PettyCashBalanceCalculator.Calculate(p, db.CompanyDeposits.ToList(), db.Expenses.ToList());

    private void Dashboard_Click(object sender, RoutedEventArgs e) { PageHost.Content = null; PageHost.Visibility = Visibility.Collapsed; DashboardView.Visibility = Visibility.Visible; PageTitle.Text = "داشبورد"; PageSubtitle.Text = "نمای هوشمند وضعیت حساب و تنخواه"; RefreshDashboard(); }
    private void Expenses_Click(object sender, RoutedEventArgs e)
    {
        try { ShowExpenses(); }
        catch (Exception ex)
        {
            AppDataService.LogException("Opening expense management", ex);
            MessageBox.Show($"صفحه مدیریت هزینه‌ها باز نشد. جزئیات خطا در گزارش برنامه ذخیره شد.\n\n{ex.GetType().Name}: {ex.Message}",
                "خطا در مدیریت هزینه‌ها", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    private void Deposits_Click(object sender, RoutedEventArgs e) => ShowDeposits();
    private void PettyCash_Click(object sender, RoutedEventArgs e) => ShowPettyCash();
    private void Reports_Click(object sender, RoutedEventArgs e) => ShowReports();
    private void RecycleBin_Click(object sender, RoutedEventArgs e) => ShowRecycleBin();
    private void Settings_Click(object sender, RoutedEventArgs e) => ShowSettings();
    private void QuickExpense_Click(object sender, RoutedEventArgs e) => ShowExpenseForm();
    private void QuickDeposit_Click(object sender, RoutedEventArgs e) => ShowDepositForm();

    private void ShowExpenses(string? requestedNumber = null)
    {
        using var db = AppDataService.CreateContext();
        var panel = new StackPanel();
        var active = db.PettyCashFunds.FirstOrDefault(x => x.IsActive);
        var periods = db.PettyCashFunds.ToList().OrderBy(x => int.TryParse(x.Number, out var n) ? n : int.MaxValue).ThenBy(x => x.Number, StringComparer.Ordinal).ToList();
        var activeNumber = requestedNumber ?? active?.Number;
        var selectedPeriod = periods.FirstOrDefault(x => x.Number == activeNumber);
        if (selectedPeriod is null && periods.Count > 0) { selectedPeriod = periods[^1]; activeNumber = selectedPeriod.Number; }
        if (selectedPeriod is not null && !selectedPeriod.IsActive) { ShowArchivedExpenses(selectedPeriod.Number); return; }
        var categoryNames = db.ExpenseCategories.Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => x.Name).ToList();
        if (!categoryNames.Contains("بدون دسته")) categoryNames.Insert(0, "بدون دسته");

        var header = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(Text("ثبت سریع و مدیریت هزینه‌ها", 17, true));
        var periodSelector = new ComboBox { Width = 180, Height = 36, Padding = new Thickness(8), Margin = new Thickness(4), ItemsSource = periods.Select(p => p.Number).ToList(), SelectedItem = activeNumber };
        periodSelector.SelectionChanged += (_, _) => { if (periodSelector.SelectedItem is string numberValue && numberValue != activeNumber) ShowExpenses(numberValue); };
        DockPanel.SetDock(periodSelector, Dock.Left); header.Children.Add(periodSelector);
        var fullForm = Action("فرم کامل هزینه", true);
        fullForm.Click += (_, _) => ShowExpenseForm();
        DockPanel.SetDock(fullForm, Dock.Left); header.Children.Add(fullForm);
        panel.Children.Add(header);

        var quickCard = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(244, 248, 253)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 231, 245)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 14)
        };
        var quick = new StackPanel();
        quick.Children.Add(Text(active is null ? "برای ثبت هزینه ابتدا یک دوره تنخواه فعال ایجاد کنید." : $"ثبت فوری در تنخواه شماره {active.Number}", 12, true));
        var quickFields = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(0, 7, 0, 8) };
        _expenseEntryDate ??= TodayJalali();
        var quickDate = Input("تاریخ شمسی", _expenseEntryDate);
        var quickCategory = new ComboBox { ItemsSource = categoryNames, SelectedIndex = 0, Height = 38, FontSize = 12, Padding = new Thickness(8), Margin = new Thickness(3) };
        // Use a plain TextBox for typing and a separate Popup for suggestions.
        // This avoids ComboBox editable-text selection/reset behavior on every keystroke.
        var priorDescriptions = db.Expenses.Where(x => !x.IsDeleted && x.Description != "")
            .OrderByDescending(x => x.SortOrder).Select(x => x.Description).Take(300).ToList()
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        var quickDescription = new TextBox
        {
            ToolTip = "شرح را تایپ کنید؛ حداکثر ۶ پیشنهاد مرتبط نمایش داده می‌شود. انتخاب پیشنهاد اختیاری است.",
            Height = 38, FontSize = 12, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(3),
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 227, 236)),
            BorderThickness = new Thickness(1), Background = Brushes.White
        };
        var suggestionList = new ListBox { MaxHeight = 180, MinWidth = 280, FontSize = 12 };
        var suggestionPopup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = quickDescription, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            StaysOpen = false, AllowsTransparency = true,
            Child = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(220, 227, 236)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = suggestionList }
        };
        quickDescription.TextChanged += (_, _) =>
        {
            var typed = quickDescription.Text.Trim();
            var matches = string.IsNullOrWhiteSpace(typed)
                ? priorDescriptions.Take(6).ToList()
                : priorDescriptions
                    .Select((description, index) => new
                    {
                        Description = description, Index = index,
                        Rank = description.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase) ? 0
                            : description.Contains(typed, StringComparison.CurrentCultureIgnoreCase) ? 1 : 2
                    })
                    .Where(x => x.Rank < 2).OrderBy(x => x.Rank).ThenBy(x => x.Index)
                    .Take(6).Select(x => x.Description).ToList();
            suggestionList.ItemsSource = matches;
            suggestionPopup.IsOpen = matches.Count > 0 && quickDescription.IsKeyboardFocusWithin;
        };
        suggestionList.MouseLeftButtonUp += (_, _) =>
        {
            if (suggestionList.SelectedItem is string selected)
            {
                quickDescription.Text = selected;
                quickDescription.CaretIndex = quickDescription.Text.Length;
                suggestionPopup.IsOpen = false;
                quickDescription.Focus();
            }
        };
        // Do not close on TextBox focus loss: clicking an item in the Popup moves focus first.
        // StaysOpen=false already dismisses the Popup when the user clicks outside it.
        var quickAmount = MoneyInput("مبلغ هزینه به ریال");
        var quickFee = MoneyInput("کارمزد بانکی به ریال");
        var quickPeople = Input("اشخاص مرتبط (اختیاری)");
        // Reuse previously entered related-person names as optional suggestions.
        var priorPeople = db.Expenses.Where(x => !x.IsDeleted && x.RelatedPeople != "")
            .Select(x => x.RelatedPeople).Take(500).ToList()
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .SelectMany(x => x!.Split(new[] { ',', '،', ';', '؛' }, StringSplitOptions.RemoveEmptyEntries))
            .Select(x => x.Trim()).Where(x => x.Length > 0)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        var peopleSuggestionList = new ListBox { MaxHeight = 160, MinWidth = 240, FontSize = 12 };
        var peopleSuggestionPopup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = quickPeople, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            StaysOpen = false, AllowsTransparency = true,
            Child = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(220, 227, 236)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = peopleSuggestionList }
        };
        quickPeople.TextChanged += (_, _) =>
        {
            var typed = quickPeople.Text.Trim();
            var matches = string.IsNullOrWhiteSpace(typed)
                ? priorPeople.Take(6).ToList()
                : priorPeople.Where(x => x.Contains(typed, StringComparison.CurrentCultureIgnoreCase))
                    .OrderBy(x => x.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                    .Take(6).ToList();
            peopleSuggestionList.ItemsSource = matches;
            peopleSuggestionPopup.IsOpen = matches.Count > 0 && quickPeople.IsKeyboardFocusWithin;
        };
        peopleSuggestionList.MouseLeftButtonUp += (_, _) =>
        {
            if (peopleSuggestionList.SelectedItem is string selected)
            {
                var current = quickPeople.Text.Trim();
                var parts = current.Split(new[] { ',', '،', ';', '؛' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (parts.Count == 0 || !parts.Contains(selected, StringComparer.CurrentCultureIgnoreCase))
                    parts.Add(selected);
                quickPeople.Text = string.Join("، ", parts);
                quickPeople.CaretIndex = quickPeople.Text.Length;
                peopleSuggestionPopup.IsOpen = false;
                quickPeople.Focus();
            }
        };
        var quickAttachmentPaths = new List<string>();
        var quickAttachmentLabel = Text("پیوستی انتخاب نشده", 10);
        var quickAttach = Action("＋ افزودن پیوست");
        quickAttach.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "فایل‌های مجاز|*.jpg;*.jpeg;*.png;*.pdf", Multiselect = true };
            if (picker.ShowDialog() != true) return;
            foreach (var file in picker.FileNames)
                if (!quickAttachmentPaths.Contains(file, StringComparer.OrdinalIgnoreCase)) quickAttachmentPaths.Add(file);
            quickAttachmentLabel.Text = quickAttachmentPaths.Count == 0 ? "پیوستی انتخاب نشده" : $"{quickAttachmentPaths.Count} فایل برای پیوست انتخاب شد";
        };
        foreach (var control in new Control[] { quickDate, quickCategory, quickDescription, quickAmount, quickFee })
        {
            control.Margin = new Thickness(3);
            control.PreviewKeyDown += (_, keyEvent) =>
            {
                if (keyEvent.Key != System.Windows.Input.Key.Enter) return;
                keyEvent.Handled = true;
                control.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
            };
            quickFields.Children.Add(control);
        }
        quick.Children.Add(quickFields);
        quick.Children.Add(suggestionPopup);
        var quickExtra = new WrapPanel { Margin = new Thickness(0, 0, 0, 6), VerticalAlignment = VerticalAlignment.Center };
        quickPeople.Width = 320;
        quickExtra.Children.Add(quickPeople);
        quickExtra.Children.Add(peopleSuggestionPopup);
        quickExtra.Children.Add(quickAttach);
        quickExtra.Children.Add(quickAttachmentLabel);
        quick.Children.Add(quickExtra);
        var quickActions = new DockPanel();
        var hint = Text("برای تغییر ترتیب، یک ردیف را انتخاب کنید و از فلش‌های زیر جدول استفاده کنید.", 10);
        quickActions.Children.Add(hint);
        var quickSave = Action("＋ ثبت سریع هزینه", true);
        DockPanel.SetDock(quickSave, Dock.Left); quickActions.Children.Add(quickSave);
        quick.Children.Add(quickActions);
        quickCard.Child = quick; panel.Children.Add(quickCard);

        var search = Input("جستجوی فوری در شرح، دسته، تاریخ، مبلغ، اشخاص، یادداشت و کلیدواژه‌ها");
        search.Margin = new Thickness(0, 0, 0, 10); panel.Children.Add(search);
        var grid = new DataGrid
        {
            AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false,
            MinHeight = 260, MaxHeight = 430, Height = 360,
            RowHeight = 27, FontSize = 11,
            CellStyle = new Style(typeof(DataGridCell))
            {
                Setters =
                {
                    new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(38, 52, 72))),
                    new Setter(Control.BackgroundProperty, Brushes.Transparent),
                    new Setter(Control.BorderThicknessProperty, new Thickness(0))
                },
                Triggers =
                {
                    new DataTrigger
                    {
                        Binding = new System.Windows.Data.Binding("IsSelected")
                        {
                            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(DataGridRow), 1)
                        },
                        Value = true,
                        Setters =
                        {
                            new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(20, 32, 48))),
                            new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(218, 234, 252)))
                        }
                    }
                }
            },
            RowStyle = new Style(typeof(DataGridRow))
            {
                Setters =
                {
                    new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(38, 52, 72))),
                    new Setter(Control.BackgroundProperty, Brushes.White),
                    new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(235, 239, 245))),
                    new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1))
                },
                Triggers =
                {
                    new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true, Setters =
                    {
                        new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(218, 234, 252))),
                        new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(25, 45, 70)))
                    }}
                }
            },
            HeadersVisibility = DataGridHeadersVisibility.Column,
            SelectionMode = DataGridSelectionMode.Single,
            RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.Collapsed,
            Margin = new Thickness(0, 0, 0, 8)
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "ردیف", Binding = new System.Windows.Data.Binding("RowNumber"), Width = 48 });
        grid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new System.Windows.Data.Binding("Date"), Width = 105 });
        grid.Columns.Add(new DataGridTextColumn { Header = "شماره", Binding = new System.Windows.Data.Binding("Number"), Width = 70 });
        grid.Columns.Add(new DataGridTextColumn { Header = "دسته", Binding = new System.Windows.Data.Binding("Category"), Width = 125 });
        grid.Columns.Add(new DataGridTextColumn { Header = "شرح هزینه", Binding = new System.Windows.Data.Binding("Description"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "مبلغ (ریال)", Binding = new System.Windows.Data.Binding("Amount"), Width = 135 });
        grid.Columns.Add(new DataGridTextColumn { Header = "کارمزد", Binding = new System.Windows.Data.Binding("Fee"), Width = 105 });
        var rows = db.Expenses.Where(x => !x.IsDeleted && x.PettyCashNumber == activeNumber).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList()
            .Select((x, index) => new ExpenseGridRow
            {
                RowNumber = index + 1, Id = x.Id, Date = Jalali(x.TransactionDate), Number = x.PettyCashNumber, Category = x.CategoryName,
                Description = x.Description, Amount = x.AmountRial.ToString("N0"), Fee = x.BankFeeRial.ToString("N0"),
                Search = $"{x.RelatedPeople} {x.PrivateNote} {x.SearchKeywords} {x.BankTrackingCode} {x.StatementNote} {x.AmountRial} {x.BankFeeRial}",
                People = x.RelatedPeople, PrivateNote = x.PrivateNote, Keywords = x.SearchKeywords,
                Tracking = x.BankTrackingCode, StatementNote = x.StatementNote, Attachments = x.AttachmentPathsJson
            }).ToList();
        grid.ItemsSource = rows;
        search.TextChanged += (_, _) =>
        {
            grid.ItemsSource = rows.Where(x => $"{x.Description} {x.Category} {x.Number} {x.Date} {x.Amount} {x.Fee} {x.Search}"
                .Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        };


        var details = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 253)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(225, 232, 241)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14), Margin = new Thickness(0, 4, 0, 10),
            Child = Text("برای مشاهده اطلاعات خصوصی و پیوست‌ها، یک ردیف را انتخاب کنید.", 11)
        };
        grid.SelectionChanged += (_, _) =>
        {
            if (grid.SelectedItem is null)
            {
                details.Child = Text("برای مشاهده اطلاعات تکمیلی، یک ردیف را انتخاب کنید.", 11);
                return;
            }
            dynamic row = grid.SelectedItem;
            var id = (Guid)row.Id;
            var detailPanel = new StackPanel();
            detailPanel.Children.Add(Text($"جزئیات هزینه • {row.Description}", 13, true));
            detailPanel.Children.Add(Text($"اشخاص مرتبط: {Blank(row.People)}     یادداشت خصوصی: {Blank(row.PrivateNote)}", 11));
            detailPanel.Children.Add(Text($"کلیدواژه‌ها: {Blank(row.Keywords)}     کد رهگیری: {Blank(row.Tracking)}", 11));
            detailPanel.Children.Add(Text($"توضیحات صورت‌حساب: {Blank(row.StatementNote)}", 11));
            var files = string.IsNullOrWhiteSpace((string?)row.Attachments)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>((string)row.Attachments) ?? new List<string>();
            detailPanel.Children.Add(Text($"پیوست‌ها: {files.Count} فایل", 11, true));
            var actions = new WrapPanel();
            var edit = Action("ویرایش فرم کامل");
            edit.Click += (_, _) => ShowExpenseForm(id);
            var open = Action("بازکردن پیوست‌ها");
            open.Click += (_, _) =>
            {
                var available = files.Where(File.Exists).ToList();
                if (available.Count == 0) { MessageBox.Show("پیوست قابل دسترسی برای این هزینه ثبت نشده است."); return; }
                foreach (var file in available)
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
            };
            var remove = Action("انتقال به بازیابی");
            remove.Click += (_, _) =>
            {
                if (MessageBox.Show("این هزینه به بخش بازیابی منتقل شود؟ اثر مالی آن از مانده حذف می‌شود.", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                using var ctx = AppDataService.CreateContext();
                var item = ctx.Expenses.Find(id); if (item is null) return;
                item.IsDeleted = true; item.DeletedAtUtc = DateTime.UtcNow; ctx.SaveChanges();
                RefreshDashboard(); ShowExpenses();
            };
            actions.Children.Add(edit); actions.Children.Add(open); actions.Children.Add(remove);
            detailPanel.Children.Add(actions);
            details.Child = detailPanel;
        };
        quickSave.Click += (_, _) =>
        {
            try
            {
                if (active is null) throw new InvalidOperationException("ابتدا یک شماره تنخواه فعال ایجاد کنید.");
                var amountValue = ParseRial(InputValue(quickAmount));
                var feeValue = string.IsNullOrWhiteSpace(InputValue(quickFee)) ? 0 : ParseRial(InputValue(quickFee));
                if (amountValue <= 0 || feeValue < 0 || string.IsNullOrWhiteSpace(InputValue(quickDescription)))
                    throw new InvalidOperationException("شرح الزامی است؛ مبلغ باید مثبت و کارمزد نمی‌تواند منفی باشد.");
                using var ctx = AppDataService.CreateContext();
                var nextSortOrder = (ctx.Expenses.Where(x => x.PettyCashNumber == active.Number).Select(x => (int?)x.SortOrder).Max() ?? 0) + 1;
                ctx.Expenses.Add(new Expense
                {
                    SortOrder = nextSortOrder,
                    PettyCashNumber = active.Number,
                    TransactionDate = ParseJalali(InputValue(quickDate)),
                    CategoryName = quickCategory.Text,
                    Description = InputValue(quickDescription),
                    RelatedPeople = InputValue(quickPeople),
                    AttachmentPathsJson = quickAttachmentPaths.Count == 0 ? null : JsonSerializer.Serialize(quickAttachmentPaths.Select(AppDataService.StoreAttachment).ToList()),
                    AmountRial = amountValue,
                    BankFeeRial = feeValue
                });
                ctx.SaveChanges();
                _expenseEntryDate = InputValue(quickDate);
                RefreshDashboard(); ShowExpenses();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "ثبت سریع هزینه", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        panel.Children.Add(grid);

        // Explicit row-order controls move the selected expense record and persist its SortOrder.
        var reorderBar = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 8) };
        var reorderHint = Text("ردیف انتخاب‌شده را با فلش‌ها جابه‌جا کنید؛ ترتیب جدید ذخیره می‌شود.", 10);
        DockPanel.SetDock(reorderHint, Dock.Right);
        reorderBar.Children.Add(reorderHint);
        var moveDown = Action("↓ انتقال به پایین");
        var moveUp = Action("↑ انتقال به بالا");
        DockPanel.SetDock(moveDown, Dock.Left);
        DockPanel.SetDock(moveUp, Dock.Left);
        reorderBar.Children.Add(moveDown);
        reorderBar.Children.Add(moveUp);

        void MoveSelectedExpense(int offset)
        {
            if (!string.IsNullOrWhiteSpace(InputValue(search)))
            {
                MessageBox.Show("برای مرتب‌سازی دستی، ابتدا عبارت جستجو را پاک کنید.", "مرتب‌سازی هزینه‌ها", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (grid.SelectedItem is not ExpenseGridRow selected)
            {
                MessageBox.Show("ابتدا ردیف موردنظر را انتخاب کنید.", "مرتب‌سازی هزینه‌ها", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var currentIndex = rows.FindIndex(x => x.Id == selected.Id);
            var targetIndex = currentIndex + offset;
            if (currentIndex < 0 || targetIndex < 0 || targetIndex >= rows.Count) return;

            (rows[currentIndex], rows[targetIndex]) = (rows[targetIndex], rows[currentIndex]);
            for (var i = 0; i < rows.Count; i++) rows[i].RowNumber = i + 1;

            using (var reorderDb = AppDataService.CreateContext())
            {
                var orderById = rows.Select((row, index) => new { row.Id, SortOrder = index + 1 })
                    .ToDictionary(x => x.Id, x => x.SortOrder);
                var activeExpenses = reorderDb.Expenses.Where(x => !x.IsDeleted).ToList();
                foreach (var expense in activeExpenses)
                    if (orderById.TryGetValue(expense.Id, out var sortOrder))
                        expense.SortOrder = sortOrder;
                reorderDb.SaveChanges();
            }

            grid.ItemsSource = null;
            grid.ItemsSource = rows;
            grid.SelectedItem = selected;
            grid.ScrollIntoView(selected);
            grid.Focus();
        }

        moveUp.Click += (_, _) => MoveSelectedExpense(-1);
        moveDown.Click += (_, _) => MoveSelectedExpense(1);
        reorderBar.Children.Add(new Border { Width = 8, Background = Brushes.Transparent });
        panel.Children.Add(reorderBar);
        panel.Children.Add(details);
        var footer = Text($"تعداد نمایش: {rows.Count:N0}     مجموع هزینه‌ها: {Money(rows.Sum(x => ParseRial(x.Amount)))}", 11, true);
        panel.Children.Add(footer);
        Navigate("مدیریت هزینه‌ها", $"تنخواه انتخاب‌شده: شماره {activeNumber} — ثبت و مدیریت هزینه‌ها", PageCard(panel));
    }

    private sealed class ExpenseGridRow
    {
        public int RowNumber { get; set; }
        public Guid Id { get; set; }
        public string Date { get; set; } = "";
        public string Number { get; set; } = "";
        public string? Category { get; set; }
        public string Description { get; set; } = "";
        public string Amount { get; set; } = "";
        public string Fee { get; set; } = "";
        public string Search { get; set; } = "";
        public string? People { get; set; }
        public string? PrivateNote { get; set; }
        public string? Keywords { get; set; }
        public string? Tracking { get; set; }
        public string? StatementNote { get; set; }
        public string? Attachments { get; set; }
    }

    private static string Blank(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;
    private static long ParseRial(string value) =>
        long.Parse(value.Replace(",", "").Replace("٬", "").Replace(" ", "").Trim(), CultureInfo.InvariantCulture);

    private void ShowExpenseForm(Guid? editingId = null, string? targetPettyCashNumber = null)
    {
        using var db = AppDataService.CreateContext();
        var editing = editingId is null ? null : db.Expenses.FirstOrDefault(x => x.Id == editingId.Value);
        var active = db.PettyCashFunds.FirstOrDefault(x => x.IsActive);
        var number = editing?.PettyCashNumber ?? targetPettyCashNumber ?? active?.Number;
        var categoryNames = db.ExpenseCategories.Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => x.Name).ToList();
        if (!categoryNames.Contains("بدون دسته")) categoryNames.Insert(0, "بدون دسته");

        var dialog = new Window
        {
            Title = editing is null ? "ثبت جزئیات هزینه" : "ویرایش هزینه",
            Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 760, Height = 690, MinWidth = 680, MinHeight = 580,
            FlowDirection = FlowDirection.RightToLeft, ResizeMode = ResizeMode.CanResize,
            Background = new SolidColorBrush(Color.FromRgb(245, 248, 252))
        };
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(Text(editing is null ? "فرم کامل هزینه" : "ویرایش اطلاعات هزینه", 18, true));
        root.Children.Add(Text(number is null ? "ابتدا یک شماره تنخواه فعال ایجاد کنید." : $"هزینه متعلق به تنخواه شماره {number}", 11));
        var fields = new Grid { Margin = new Thickness(0, 8, 0, 4) };
        fields.ColumnDefinitions.Add(new ColumnDefinition());
        fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 5; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var date = Input("تاریخ شمسی", editing is null ? TodayJalali() : Jalali(editing.TransactionDate));
        var category = new ComboBox { ItemsSource = categoryNames, SelectedItem = editing?.CategoryName ?? "بدون دسته", Height = 38, FontSize = 12, Padding = new Thickness(8), Margin = new Thickness(4) };
        var description = Input("شرح رسمی پرداخت", editing?.Description);
        var amount = MoneyInput("مبلغ هزینه به ریال", editing?.AmountRial.ToString());
        var fee = MoneyInput("کارمزد بانکی به ریال", editing is { BankFeeRial: > 0 } ? editing.BankFeeRial.ToString() : null);
        var tracking = Input("کد رهگیری بانکی", editing?.BankTrackingCode);
        var statementNote = Input("توضیحات صورت‌حساب", editing?.StatementNote);
        var people = Input("اشخاص مرتبط — خصوصی", editing?.RelatedPeople);
        var note = Input("یادداشت خصوصی", editing?.PrivateNote);
        var keywords = Input("کلیدواژه خصوصی", editing?.SearchKeywords);
        var controls = new Control[] { date, category, description, amount, fee, tracking, statementNote, people, note, keywords };
        var beforeSnapshot = editing is null ? null : JsonSerializer.Serialize(new { editing.PettyCashNumber, editing.TransactionDate, editing.CategoryName, editing.Description, editing.AmountRial, editing.BankFeeRial, editing.BankTrackingCode, editing.StatementNote });
        var labels = new[] { "تاریخ پرداخت", "دسته‌بندی", "شرح رسمی", "مبلغ (ریال)", "کارمزد بانکی (ریال)", "کد رهگیری", "توضیحات صورت‌حساب", "اشخاص مرتبط — خصوصی", "یادداشت خصوصی", "کلیدواژه جستجو — خصوصی" };
        for (var i = 0; i < controls.Length; i++)
        {
            var cell = new StackPanel { Margin = new Thickness(4, 3, 4, 5) };
            cell.Children.Add(Text(labels[i], 10, true)); cell.Children.Add(controls[i]);
            Grid.SetRow(cell, i / 2); Grid.SetColumn(cell, i % 2); fields.Children.Add(cell);
        }
        var attachments = editing?.AttachmentPathsJson is null ? new List<string>() :
            JsonSerializer.Deserialize<List<string>>(editing.AttachmentPathsJson) ?? new List<string>();
        var newFiles = new List<string>(); var removedFiles = new List<string>();
        var fileList = new ListBox { Height = 78, ItemsSource = attachments.ToList(), Margin = new Thickness(4) };
        var fileActions = new WrapPanel();
        var addFiles = Action("افزودن JPG / PNG / PDF");
        addFiles.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "فایل‌های مجاز|*.jpg;*.jpeg;*.png;*.pdf", Multiselect = true };
            if (picker.ShowDialog() != true) return;
            newFiles.AddRange(picker.FileNames.Where(x => !attachments.Contains(x) && !newFiles.Contains(x)));
            fileList.ItemsSource = attachments.Concat(newFiles).ToList();
        };
        var removeFile = Action("حذف فایل انتخاب‌شده");
        removeFile.Click += (_, _) =>
        {
            if (fileList.SelectedItem is not string selected) return;
            if (!newFiles.Remove(selected)) { attachments.Remove(selected); removedFiles.Add(selected); }
            fileList.ItemsSource = attachments.Concat(newFiles).ToList();
        };
        fileActions.Children.Add(addFiles); fileActions.Children.Add(removeFile);
        root.Children.Add(fields);
        root.Children.Add(Text("پیوست‌ها", 11, true));
        root.Children.Add(fileActions); root.Children.Add(fileList);
        var buttons = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var cancel = Action("انصراف"); cancel.Click += (_, _) => dialog.Close();
        var save = Action(editing is null ? "ذخیره هزینه" : "ذخیره تغییرات", true);
        DockPanel.SetDock(cancel, Dock.Left); buttons.Children.Add(cancel); buttons.Children.Add(save);
        save.Click += (_, _) =>
        {
            try
            {
                if (number is null) throw new InvalidOperationException("ابتدا شماره تنخواه فعال بسازید.");
                var amountValue = ParseRial(InputValue(amount));
                var feeValue = string.IsNullOrWhiteSpace(InputValue(fee)) ? 0 : ParseRial(InputValue(fee));
                if (amountValue <= 0 || feeValue < 0 || string.IsNullOrWhiteSpace(InputValue(description)))
                    throw new InvalidOperationException("شرح الزامی است؛ مبلغ باید مثبت و کارمزد نمی‌تواند منفی باشد.");
                foreach (var file in newFiles) attachments.Add(AppDataService.StoreAttachment(file));
                using var ctx = AppDataService.CreateContext();
                var item = editingId is null ? new Expense { SortOrder = (ctx.Expenses.Where(x => x.PettyCashNumber == number).Select(x => (int?)x.SortOrder).Max() ?? 0) + 1 } : ctx.Expenses.First(x => x.Id == editingId.Value);
                item.PettyCashNumber = number; item.TransactionDate = ParseJalali(InputValue(date));
                item.CategoryName = category.Text; item.Description = InputValue(description).Trim();
                item.AmountRial = amountValue; item.BankFeeRial = feeValue;
                item.BankTrackingCode = InputValue(tracking).Trim(); item.StatementNote = InputValue(statementNote).Trim();
                item.RelatedPeople = InputValue(people).Trim(); item.PrivateNote = InputValue(note).Trim();
                item.SearchKeywords = InputValue(keywords).Trim(); item.AttachmentPathsJson = JsonSerializer.Serialize(attachments);
                if (editingId is null) ctx.Expenses.Add(item);
                ctx.SaveChanges();
                if (targetPettyCashNumber is not null)
                {
                    var afterSnapshot = JsonSerializer.Serialize(new { item.PettyCashNumber, item.TransactionDate, item.CategoryName, item.Description, item.AmountRial, item.BankFeeRial, item.BankTrackingCode, item.StatementNote });
                    ctx.ExpenseChangeLogs.Add(new ExpenseChangeLog
                    {
                        ExpenseId = item.Id,
                        PettyCashNumber = number,
                        ChangedAtUtc = DateTime.UtcNow,
                        Action = editingId is null ? "ثبت در تنخواه بسته‌شده" : "اصلاح هزینه تنخواه بسته‌شده",
                        BeforeJson = beforeSnapshot,
                        AfterJson = afterSnapshot
                    });
                    RecalculateFollowingCarryForwards(ctx, number);
                    ctx.SaveChanges();
                    if (ctx.PettyCashFunds.Any(x => x.Number == number && x.SettlementStatus == "تأییدشده"))
                        MessageBox.Show("هزینه اصلاح شد. وضعیت تأیید اداری حفظ شده است؛ با این حال، مبلغ صورت‌حساب تأییدشده ممکن است با اطلاعات جدید اختلاف داشته باشد. موضوع را با واحد مالی تطبیق دهید.",
                            "هشدار مغایرت صورت‌حساب", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                foreach (var removed in removedFiles) if (File.Exists(removed)) File.Delete(removed);
                dialog.DialogResult = true; dialog.Close();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "بررسی اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        root.Children.Add(buttons);
        dialog.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
        if (dialog.ShowDialog() == true) { RefreshDashboard(); if (targetPettyCashNumber is not null) ShowArchivedExpenses(targetPettyCashNumber); else ShowExpenses(); }
    }

    private void ShowDeposits()
    {
        using var db = AppDataService.CreateContext();
        var panel = new StackPanel();
        var top = new DockPanel { LastChildFill = false };
        top.Children.Add(Text("ورودی‌های وجه از شرکت", 15, true));
        var add = Action("＋ ثبت واریزی", true); add.Click += (_, _) => ShowDepositForm(); DockPanel.SetDock(add, Dock.Left); top.Children.Add(add); panel.Children.Add(top);
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, Height = 470, Margin = new Thickness(0, 16, 0, 12) };
        grid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new System.Windows.Data.Binding("Date"), Width = 110 });
        grid.Columns.Add(new DataGridTextColumn { Header = "شماره تنخواه", Binding = new System.Windows.Data.Binding("Number"), Width = 110 });
        grid.Columns.Add(new DataGridTextColumn { Header = "مبلغ (ریال)", Binding = new System.Windows.Data.Binding("Amount"), Width = 150 });
        grid.Columns.Add(new DataGridTextColumn { Header = "شماره پیگیری", Binding = new System.Windows.Data.Binding("Tracking"), Width = 150 });
        grid.Columns.Add(new DataGridTextColumn { Header = "شرح", Binding = new System.Windows.Data.Binding("Description"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        var rows = db.CompanyDeposits.Where(x => !x.IsDeleted).OrderByDescending(x => x.TransactionDate).ToList()
            .Select(x => new { x.Id, Date = Jalali(x.TransactionDate), Number = x.PettyCashNumber, Amount = x.AmountRial.ToString("N0"), Tracking = x.TrackingCode, Description = x.Description, Receipt = x.ReceiptPath }).ToList();
        var search = Input("جستجو در تاریخ، مبلغ، شماره تنخواه، پیگیری و شرح");
        search.Margin = new Thickness(0, 12, 0, 0);
        search.TextChanged += (_, _) => grid.ItemsSource = rows.Where(x => $"{x.Date} {x.Number} {x.Amount} {x.Tracking} {x.Description}".Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        panel.Children.Add(search);
        grid.ItemsSource = rows; panel.Children.Add(grid);
        var commands = new WrapPanel();
        var edit = Action("ویرایش واریزی"); edit.Click += (_, _) => { if (grid.SelectedItem is null) return; var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!; ShowDepositForm(id); };
        var openReceipt = Action("بازکردن رسید واریزی");
        openReceipt.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) return;
            var receiptPath = (string?)grid.SelectedItem.GetType().GetProperty("Receipt")!.GetValue(grid.SelectedItem);
            if (string.IsNullOrWhiteSpace(receiptPath) || !File.Exists(receiptPath))
            {
                MessageBox.Show("رسید قابل دسترسی برای این واریزی ثبت نشده است.");
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(receiptPath) { UseShellExecute = true });
        };
        commands.Children.Add(openReceipt);
        var remove = Action("انتقال به بازیابی"); remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) return;
            if (MessageBox.Show("واریزی به بخش بازیابی منتقل شود؟ اثر آن از مانده بانکی حذف خواهد شد.", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext(); var item = ctx.CompanyDeposits.Find(id); if (item is null) return;
            item.IsDeleted = true; item.DeletedAtUtc = DateTime.UtcNow; ctx.SaveChanges(); ShowDeposits(); RefreshDashboard();
        };
        commands.Children.Add(edit); commands.Children.Add(remove); panel.Children.Add(commands);
        Navigate("واریزی‌های شرکت", "ثبت، ویرایش و پیگیری منابع تأمین تنخواه", PageCard(panel));
    }

    private void ShowDepositForm(Guid? editingId = null)
    {
        var form = new StackPanel { MaxWidth = 700 };
        using var db = AppDataService.CreateContext();
        var editing = editingId is null ? null : db.CompanyDeposits.FirstOrDefault(x => x.Id == editingId.Value);
        form.Children.Add(Text(editing is null ? "ثبت واریزی جدید" : "ویرایش واریزی", 19, true));
        var date = Input("تاریخ شمسی", editing is null ? TodayJalali() : Jalali(editing.TransactionDate));
        var amount = MoneyInput("مبلغ واریزی به ریال", editing?.AmountRial.ToString());
        var tracking = Input("شماره پیگیری", editing?.TrackingCode);
        var description = Input("شرح واریزی", editing?.Description);
        var number = Input("شماره تنخواه مرتبط (اختیاری)", editing?.PettyCashNumber ?? ActiveNumber);
        AddField(form, "تاریخ واریز", date); AddField(form, "مبلغ (ریال)", amount);
        AddField(form, "شماره پیگیری", tracking); AddField(form, "شرح", description); AddField(form, "شماره تنخواه مرتبط", number);
        var receipt = editing?.ReceiptPath;
        var previousReceipt = editing?.ReceiptPath;
        var receiptLabel = Text(receipt is null ? "رسید پیوست نشده است" : "رسید ثبت شده است", 11);
        var attach = Action("انتخاب یا جایگزینی رسید");
        attach.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "تصویر یا PDF (*.jpg;*.jpeg;*.png;*.pdf)|*.jpg;*.jpeg;*.png;*.pdf" };
            if (dialog.ShowDialog() == true) { receipt = dialog.FileName; receiptLabel.Text = "رسید جدید انتخاب شد"; }
        };
        var clearReceipt = Action("حذف رسید پیوست‌شده");
        clearReceipt.Click += (_, _) => { receipt = null; receiptLabel.Text = "رسید حذف خواهد شد"; };
        form.Children.Add(attach); form.Children.Add(clearReceipt); form.Children.Add(receiptLabel);
        var save = Action(editing is null ? "ذخیره واریزی" : "ذخیره تغییرات", true); save.Margin = new Thickness(0, 16, 0, 0);
        save.Click += (_, _) =>
        {
            try
            {
                var a = long.Parse(InputValue(amount).Replace(",", "").Replace("٬", "").Trim());
                if (a <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "مبلغ باید بیشتر از صفر باشد.");
                using var ctx = AppDataService.CreateContext();
                var item = editingId is null ? new CompanyDeposit() : ctx.CompanyDeposits.First(x => x.Id == editingId.Value);
                item.TransactionDate = ParseJalali(InputValue(date)); item.AmountRial = a; item.TrackingCode = InputValue(tracking).Trim();
                item.Description = InputValue(description).Trim(); item.PettyCashNumber = InputValue(number).Trim();
                if (string.IsNullOrWhiteSpace(receipt)) item.ReceiptPath = null;
                else if (receipt != editing?.ReceiptPath) item.ReceiptPath = AppDataService.StoreAttachment(receipt);
                if (editingId is null) ctx.CompanyDeposits.Add(item);
                ctx.SaveChanges();
                if (!string.IsNullOrWhiteSpace(previousReceipt) && previousReceipt != item.ReceiptPath && File.Exists(previousReceipt))
                    File.Delete(previousReceipt);
                RefreshDashboard(); ShowDeposits();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "بررسی اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        form.Children.Add(save); Navigate("ثبت واریزی", "ثبت دریافت وجه در دفتر بانکی", PageCard(form));
    }

    private void ShowArchivedExpenses(string numberValue)
    {
        using var db = AppDataService.CreateContext();
        var petty = db.PettyCashFunds.First(x => x.Number == numberValue);
        var panel = new StackPanel();
        panel.Children.Add(Text($"آرشیو هزینه‌های تنخواه شماره {numberValue}", 17, true));
        panel.Children.Add(Text("این تنخواه بسته شده است. برای هرگونه ثبت یا ویرایش باید جداگانه وارد حالت اصلاح شوید.", 11));
        var rows = db.Expenses.Where(x => !x.IsDeleted && x.PettyCashNumber == numberValue)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.TransactionDate).ToList()
            .Select((x, i) => new { ردیف = i + 1, x.Id, تاریخ = Jalali(x.TransactionDate), دسته = x.CategoryName, شرح = x.Description,
                مبلغ = x.AmountRial.ToString("N0"), مجموع_با_کارمزد = checked(x.AmountRial + x.BankFeeRial).ToString("N0") }).ToList();
        var grid = new DataGrid { AutoGenerateColumns = true, IsReadOnly = true, CanUserAddRows = false, Height = 360, Margin = new Thickness(0, 12, 0, 12) };
        grid.ItemsSource = rows;
        panel.Children.Add(grid);
        var commands = new WrapPanel();
        var add = Action("ثبت هزینه در تنخواه بسته‌شده");
        add.Click += (_, _) =>
        {
            if (MessageBox.Show($"در حال ورود به حالت اصلاح تنخواه بسته‌شده شماره {numberValue} هستید. هزینه جدید به همین دوره منتسب می‌شود و مانده دوره‌های بعدی نیز مجدداً محاسبه خواهد شد. ادامه می‌دهید؟",
                "تأیید اصلاح تنخواه بسته‌شده", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            ShowExpenseForm(null, numberValue);
        };
        var edit = Action("ویرایش هزینه انتخاب‌شده", true);
        edit.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) { MessageBox.Show("ابتدا یک هزینه را انتخاب کنید."); return; }
            var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!;
            if (MessageBox.Show($"هزینه انتخاب‌شده متعلق به تنخواه بسته‌شده شماره {numberValue} است. تغییرات در تاریخچه ثبت و مانده تنخواه‌های بعدی به‌روزرسانی می‌شود. ادامه می‌دهید؟",
                "تأیید ویرایش تنخواه بسته‌شده", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            ShowExpenseForm(id, numberValue);
        };
        var history = Action("مشاهده تاریخچه اصلاحات");
        history.Click += (_, _) =>
        {
            using var ctx = AppDataService.CreateContext();
            var entries = ctx.ExpenseChangeLogs.Where(x => x.PettyCashNumber == numberValue).OrderByDescending(x => x.ChangedAtUtc).ToList();
            var historyGrid = new DataGrid { AutoGenerateColumns = true, IsReadOnly = true, CanUserAddRows = false, Height = 320,
                ItemsSource = entries.Select(x => new { زمان = x.ChangedAtUtc.ToLocalTime().ToString("yyyy/MM/dd HH:mm"), عملیات = x.Action, شناسه_هزینه = x.ExpenseId, قبل_از_تغییر = x.BeforeJson, بعد_از_تغییر = x.AfterJson }).ToList() };
            var window = new Window { Title = $"تاریخچه اصلاحات تنخواه {numberValue}", Owner = this, Width = 1000, Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft,
                Content = new Border { Padding = new Thickness(16), Child = historyGrid } };
            window.ShowDialog();
        };
        var excel = Action("خروجی رسمی Excel", true);
        excel.Click += (_, _) => ExportStatementForNumber(numberValue, false);
        var pdf = Action("خروجی رسمی PDF");
        pdf.Click += (_, _) => ExportStatementForNumber(numberValue, true);
        commands.Children.Add(add); commands.Children.Add(edit); commands.Children.Add(history); commands.Children.Add(excel); commands.Children.Add(pdf);
        panel.Children.Add(commands);
        var back = Action("بازگشت به دوره‌های تنخواه");
        back.Click += (_, _) => ShowPettyCash();
        panel.Children.Add(back);
        Navigate($"هزینه‌های تنخواه {numberValue}", $"وضعیت دوره: {(petty.IsActive ? "فعال" : "بسته")} — مشاهده و اصلاح کنترل‌شده", PageCard(panel));
    }

    private void ExportStatementForNumber(string numberValue, bool asPdf)
    {
        var templatePath = File.Exists(AppDataService.TemplatePath) ? File.ReadAllText(AppDataService.TemplatePath) : "";
        if (!File.Exists(templatePath))
        {
            var open = new OpenFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", Title = "انتخاب فایل الگوی اصلی صورت‌حساب تنخواه" };
            if (open.ShowDialog() != true) return;
            templatePath = open.FileName; File.WriteAllText(AppDataService.TemplatePath, templatePath);
        }
        var save = new SaveFileDialog { Filter = asPdf ? "PDF (*.pdf)|*.pdf" : "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = asPdf ? $"صورت‌حساب-تنخواه-{numberValue}.pdf" : $"صورت‌حساب-تنخواه-{numberValue}.xlsx" };
        if (save.ShowDialog() != true) return;
        var tempXlsx = Path.Combine(Path.GetTempPath(), $"TankhahDesk-Statement-{Guid.NewGuid():N}.xlsx");
        try
        {
            using var ctx = AppDataService.CreateContext();
            var petty = ctx.PettyCashFunds.First(x => x.Number == numberValue);
            var expenses = ctx.Expenses.Where(x => !x.IsDeleted && x.PettyCashNumber == numberValue).OrderBy(x => x.TransactionDate).ToList();
            var deposits = ctx.CompanyDeposits.Where(x => !x.IsDeleted && x.PettyCashNumber == numberValue).ToList();
            if (asPdf)
            {
                StatementExportService.Export(templatePath, tempXlsx, petty, expenses, deposits);
                StatementExportService.ExportPdfUsingExcel(tempXlsx, save.FileName);
            }
            else StatementExportService.Export(templatePath, save.FileName, petty, expenses, deposits);
            MessageBox.Show(asPdf ? "فایل PDF ساخته شد." : "فایل Excel ساخته شد.", "خروجی موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "خطا در خروجی", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { if (File.Exists(tempXlsx)) File.Delete(tempXlsx); }
    }

    private static void RecalculateFollowingCarryForwards(TankhahDesk.Infrastructure.Persistence.TankhahDbContext db, string changedNumber)
    {
        var periods = db.PettyCashFunds.ToList()
            .OrderBy(x => int.TryParse(x.Number, out var n) ? n : int.MaxValue)
            .ThenBy(x => x.Number, StringComparer.Ordinal).ToList();
        var index = periods.FindIndex(x => x.Number == changedNumber);
        if (index < 0) return;
        for (var i = index + 1; i < periods.Count; i++)
            periods[i].CarriedForwardRial = CalculatePettyCashBalance(db, periods[i - 1]);
    }

    private void ShowPettyCash()
    {
        using var db = AppDataService.CreateContext();
        var panel = new StackPanel();
        panel.Children.Add(Text("مدیریت دوره‌ها و شماره‌های تنخواه", 17, true));
        var rows = db.PettyCashFunds.ToList()
            .OrderBy(x => int.TryParse(x.Number, out var n) ? n : int.MaxValue)
            .ThenBy(x => x.Number, StringComparer.Ordinal)
            .Select(x =>
            {
                var deposits = db.CompanyDeposits.Where(d => !d.IsDeleted && d.PettyCashNumber == x.Number).Sum(d => (long?)d.AmountRial) ?? 0L;
                var costs = db.Expenses.Where(e => !e.IsDeleted && e.PettyCashNumber == x.Number)
                    .Sum(e => (long?)(e.AmountRial + e.BankFeeRial)) ?? 0L;
                return new { شماره = x.Number, تاریخ_شروع = Jalali(x.StartDate), مانده_اولیه = x.CarriedForwardRial.ToString("N0"),
                    مبلغ_دریافتی = deposits.ToString("N0"), مجموع_هزینه‌ها = costs.ToString("N0"),
                    مانده_پایان_دوره = CalculatePettyCashBalance(db, x).ToString("N0"), وضعیت = x.IsActive ? "فعال" : "بسته",
                    وضعیت_صورت = x.SettlementStatus, توضیح_مالی = x.FinanceFeedback };
            }).ToList();
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, Height = 330, Margin = new Thickness(0, 12, 0, 14) };
        void AddPeriodColumn(string header, string binding, double width) => grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new System.Windows.Data.Binding(binding), Width = width });
        AddPeriodColumn("شماره تنخواه", "شماره", 100); AddPeriodColumn("تاریخ شروع", "تاریخ_شروع", 115);
        AddPeriodColumn("مانده اولیه", "مانده_اولیه", 125); AddPeriodColumn("مبلغ دریافتی", "مبلغ_دریافتی", 125);
        AddPeriodColumn("مجموع هزینه‌ها", "مجموع_هزینه‌ها", 130); AddPeriodColumn("مانده پایان دوره", "مانده_پایان_دوره", 135);
        AddPeriodColumn("وضعیت دوره", "وضعیت", 90); AddPeriodColumn("وضعیت صورت", "وضعیت_صورت", 150); AddPeriodColumn("توضیحات مالی", "توضیح_مالی", 180);
        grid.ItemsSource = rows;
        grid.MouseDoubleClick += (_, _) =>
        {
            if (grid.SelectedItem is null) return;
            var numberValue = (string)grid.SelectedItem.GetType().GetProperty("شماره")!.GetValue(grid.SelectedItem)!;
            ShowArchivedExpenses(numberValue);
        };
        panel.Children.Add(grid);
        var periodActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        var showPeriodExpenses = Action("لیست هزینه‌ها", true);
        showPeriodExpenses.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) { MessageBox.Show("ابتدا یک دوره را انتخاب کنید."); return; }
            var numberValue = (string)grid.SelectedItem.GetType().GetProperty("شماره")!.GetValue(grid.SelectedItem)!;
            ShowArchivedExpenses(numberValue);
        };
        var deletePeriod = Action("حذف تنخواه بدون هزینه");
        deletePeriod.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) { MessageBox.Show("ابتدا یک دوره را انتخاب کنید."); return; }
            var numberValue = (string)grid.SelectedItem.GetType().GetProperty("شماره")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext();
            var target = ctx.PettyCashFunds.First(x => x.Number == numberValue);
            var hasExpenses = ctx.Expenses.Any(x => x.PettyCashNumber == numberValue);
            var hasDeposits = ctx.CompanyDeposits.Any(x => x.PettyCashNumber == numberValue);
            if (hasExpenses || hasDeposits) { MessageBox.Show("این تنخواه دارای هزینه یا واریزی ثبت‌شده است و برای جلوگیری از به‌هم‌خوردن سوابق مالی قابل حذف نیست.", "امکان حذف وجود ندارد", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (MessageBox.Show($"تنخواه شماره {numberValue} حذف شود؟ این عملیات فقط برای دوره بدون هزینه و واریزی مجاز است.", "تأیید حذف تنخواه", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var ordered = ctx.PettyCashFunds.ToList().OrderBy(item => int.TryParse(item.Number, out var n) ? n : int.MaxValue).ThenBy(item => item.Number, StringComparer.Ordinal).ToList();
            var index = ordered.FindIndex(item => item.Number == numberValue);
            var prior = index > 0 ? ordered[index - 1] : null;
            var next = index >= 0 && index + 1 < ordered.Count ? ordered[index + 1] : null;
            var carry = prior is null ? AppDataService.GetOpeningBankBalanceRial() : CalculatePettyCashBalance(ctx, prior);
            if (next is not null) next.CarriedForwardRial = carry;
            var wasActive = target.IsActive;
            ctx.PettyCashFunds.Remove(target);
            if (wasActive)
            {
                foreach (var period in ctx.PettyCashFunds) period.IsActive = false;
                var replacement = prior ?? next;
                if (replacement is not null) replacement.IsActive = true;
            }
            ctx.SaveChanges();
            if (next is not null) RecalculateFollowingCarryForwards(ctx, next.Number);
            ctx.SaveChanges(); RefreshDashboard(); ShowPettyCash();
        };
        periodActions.Children.Add(showPeriodExpenses); periodActions.Children.Add(deletePeriod);
        panel.Children.Add(periodActions);
        var firstPeriod = db.PettyCashFunds.ToList()
            .OrderBy(item => int.TryParse(item.Number, out var n) ? n : int.MaxValue)
            .ThenBy(item => item.Number, StringComparer.Ordinal).FirstOrDefault();
        if (firstPeriod is not null)
        {
            var openingPanel = new StackPanel { MaxWidth = 650, Margin = new Thickness(0, 4, 0, 16) };
            openingPanel.Children.Add(Text("اصلاح مانده افتتاحیه اولین تنخواه", 14, true));
            openingPanel.Children.Add(Text("این مبلغ، موجودی حساب بانکی در ابتدای شروع ثبت تنخواه‌هاست و پس از ذخیره، مانده اولین دوره و مانده انتقالی دوره‌های بعدی نیز دوباره محاسبه می‌شود.", 11));
            var openingAmount = MoneyInput("مانده افتتاحیه حساب بانکی به ریال", AppDataService.GetOpeningBankBalanceRial().ToString("N0"));
            AddField(openingPanel, "مانده افتتاحیه حساب بانکی (ریال)", openingAmount);
            var saveOpening = Action("ذخیره و محاسبه مجدد مانده‌ها", true);
            saveOpening.Click += (_, _) =>
            {
                try
                {
                    var raw = InputValue(openingAmount).Replace(",", "").Replace("٬", "").Trim();
                    if (!long.TryParse(raw, out var value) || value < 0)
                        throw new InvalidOperationException("مانده افتتاحیه باید عدد صحیح و غیرمنفی به ریال باشد.");
                    using var ctx = AppDataService.CreateContext();
                    var first = ctx.PettyCashFunds.ToList()
                        .OrderBy(item => int.TryParse(item.Number, out var n) ? n : int.MaxValue)
                        .ThenBy(item => item.Number, StringComparer.Ordinal).First();
                    AppDataService.SetOpeningBankBalanceRial(value);
                    first.CarriedForwardRial = value;
                    RecalculateFollowingCarryForwards(ctx, first.Number);
                    ctx.SaveChanges();
                    RefreshDashboard();
                    ShowPettyCash();
                    MessageBox.Show("مانده افتتاحیه و مانده انتقالی دوره‌ها به‌روزرسانی شد.", "اصلاح مانده افتتاحیه", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "اصلاح مانده افتتاحیه", MessageBoxButton.OK, MessageBoxImage.Warning); }
            };
            openingPanel.Children.Add(saveOpening);
            panel.Children.Add(PageCard(openingPanel));
        }
        var statusPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        statusPanel.Children.Add(Text("به‌روزرسانی وضعیت اداری صورت تنخواه", 13, true));
        var statuses = new ComboBox { ItemsSource = new[] { "آماده ارائه", "ارائه‌شده به واحد مالی", "تأییدشده", "دارای ایراد و نیازمند اصلاح" }, SelectedIndex = 0, Height = 36, Padding = new Thickness(8) };
        var feedback = Input("بازخورد یا شرح ایراد واحد مالی");
        AddField(statusPanel, "وضعیت صورت", statuses); AddField(statusPanel, "توضیحات واحد مالی", feedback);
        var updateStatus = Action("ذخیره وضعیت و بازخورد");
        updateStatus.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) { MessageBox.Show("ابتدا یک شماره تنخواه را انتخاب کنید."); return; }
            var numberValue = (string)grid.SelectedItem.GetType().GetProperty("شماره")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext(); var item = ctx.PettyCashFunds.First(x => x.Number == numberValue);
            item.SettlementStatus = statuses.Text; item.FinanceFeedback = InputValue(feedback).Trim(); ctx.SaveChanges(); ShowPettyCash(); RefreshDashboard();
        };
        statusPanel.Children.Add(updateStatus); panel.Children.Add(statusPanel);
        var form = new StackPanel { MaxWidth = 650, Margin = new Thickness(0, 20, 0, 0) };
        form.Children.Add(Text("ایجاد شماره تنخواه جدید", 15, true));
        var number = Input("شماره تنخواه"); var date = Input("تاریخ شروع شمسی", TodayJalali()); var desc = Input("توضیحات");
        var firstPeriodCreation = !db.PettyCashFunds.Any();
        var initialBank = firstPeriodCreation ? MoneyInput("مانده اولیه حساب بانکی به ریال", AppDataService.GetOpeningBankBalanceRial().ToString("N0")) : null;
        AddField(form, "شماره تنخواه", number); AddField(form, "تاریخ شروع", date); AddField(form, "توضیحات", desc);
        if (initialBank is not null) AddField(form, "مانده اولیه حساب بانکی (ریال)", initialBank);
        var create = Action("ایجاد و فعال‌سازی شماره جدید", true);
        create.Click += (_, _) =>
        {
            try
            {
                if (!int.TryParse(InputValue(number).Trim(), out var parsedNumber) || parsedNumber <= 0)
                    throw new InvalidOperationException("شماره تنخواه باید یک عدد صحیح مثبت باشد.");
                using var ctx = AppDataService.CreateContext();
                if (ctx.PettyCashFunds.Any(x => x.Number == InputValue(number).Trim())) throw new InvalidOperationException("این شماره قبلاً ثبت شده است.");
                var previous = ctx.PettyCashFunds.FirstOrDefault(x => x.IsActive);
                long carry = previous is null ? 0 : CalculatePettyCashBalance(ctx, previous);
                if (previous is null && initialBank is not null)
                {
                    var rawOpening = InputValue(initialBank).Replace(",", "").Replace("٬", "").Trim();
                    if (!long.TryParse(rawOpening, out carry) || carry < 0) throw new InvalidOperationException("مانده اولیه باید عدد صحیح و غیرمنفی به ریال باشد.");
                    AppDataService.SetOpeningBankBalanceRial(carry);
                }
                if (previous is not null) previous.IsActive = false;
                ctx.PettyCashFunds.Add(new PettyCash { Number = InputValue(number).Trim(), StartDate = ParseJalali(InputValue(date)), Description = InputValue(desc).Trim(), CarriedForwardRial = carry, IsActive = true });
                ctx.SaveChanges(); RefreshDashboard(); ShowPettyCash();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "بررسی اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        form.Children.Add(create); panel.Children.Add(PageCard(form));
        Navigate("دوره‌های تنخواه", "مانده اولیه، دریافتی، مجموع هزینه و مانده پایان هر دوره", PageCard(panel));
    }

    private void ShowReports()
    {
        var panel = new StackPanel();
        panel.Children.Add(Text("مرکز گزارش‌ها و تحلیل", 18, true));
        var filters = new WrapPanel { Margin = new Thickness(0, 10, 0, 14) };
        var reportType = new ComboBox { Width = 250, Height = 38, Padding = new Thickness(8), ItemsSource = new[] { "گردش حساب بانکی", "هزینه به تفکیک دسته", "هزینه به تفکیک اشخاص مرتبط", "هزینه به تفکیک شماره تنخواه", "کارمزد بانکی", "واریزی‌های شرکت" }, SelectedIndex = 0 };
        var from = Input("از تاریخ شمسی", Jalali(DateTime.Now.AddMonths(-1)));
        var to = Input("تا تاریخ شمسی", TodayJalali());
        using var filterDb = AppDataService.CreateContext();
        var pettyCashOptions = new[] { "همه تنخواه‌ها" }.Concat(filterDb.PettyCashFunds
            .ToList().OrderBy(x => int.TryParse(x.Number, out var n) ? n : int.MaxValue).Select(x => x.Number)).ToList();
        var pettyCashFilter = new ComboBox { Width = 150, Height = 38, Padding = new Thickness(8), ItemsSource = pettyCashOptions, SelectedIndex = 0, Margin = new Thickness(3) };
        filters.Children.Add(reportType); filters.Children.Add(from); filters.Children.Add(to); filters.Children.Add(pettyCashFilter);
        var refresh = Action("نمایش گزارش", true); filters.Children.Add(refresh);
        var export = Action("خروجی Excel"); filters.Children.Add(export);
        panel.Children.Add(filters);
        var grid = new DataGrid { AutoGenerateColumns = true, IsReadOnly = true, CanUserAddRows = false, Height = 500 };
        grid.AutoGeneratingColumn += (_, e) =>
        {
            if (e.Column is DataGridTextColumn textColumn &&
                (e.PropertyType == typeof(long) || e.PropertyType == typeof(int) || e.PropertyType == typeof(decimal)))
                textColumn.Binding = new System.Windows.Data.Binding(e.PropertyName) { StringFormat = "N0" };
        };
        panel.Children.Add(grid);
        DataTable? current = null;
        void LoadReport()
        {
            try { current = BuildReport(reportType.Text, ParseJalali(InputValue(from)), ParseJalali(InputValue(to)), pettyCashFilter.SelectedIndex <= 0 ? null : pettyCashFilter.SelectedItem?.ToString()); grid.ItemsSource = current.DefaultView; }
            catch (Exception ex) { MessageBox.Show(ex.Message, "فیلتر گزارش", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
        refresh.Click += (_, _) => LoadReport();
        export.Click += (_, _) =>
        {
            if (current is null) LoadReport();
            if (current is null) return;
            var dialog = new SaveFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", FileName = "گزارش-تنخواه.xlsx" };
            if (dialog.ShowDialog() != true) return;
            try
            {
                using var workbook = new XLWorkbook();
                var sheet = workbook.Worksheets.Add("گزارش");
                sheet.Cell(1, 1).InsertTable(current, "TankhahReport", true);
                sheet.RightToLeft = true; sheet.Columns().AdjustToContents();
                workbook.SaveAs(dialog.FileName);
                MessageBox.Show("گزارش اکسل ایجاد شد.", "خروجی موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "خطا در خروجی", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        LoadReport();
        Navigate("گزارش‌ها و تحلیل", "فیلتر بازه زمانی و خروجی اکسل گزارش‌های مالی", PageCard(panel));
    }

    private DataTable BuildReport(string type, DateTime from, DateTime to, string? pettyCashNumber = null)
    {
        using var db = AppDataService.CreateContext();
        var table = new DataTable(type);
        var expenses = db.Expenses.Where(x => !x.IsDeleted && x.TransactionDate >= from && x.TransactionDate <= to && (pettyCashNumber == null || x.PettyCashNumber == pettyCashNumber)).ToList();
        var deposits = db.CompanyDeposits.Where(x => !x.IsDeleted && x.TransactionDate >= from && x.TransactionDate <= to && (pettyCashNumber == null || x.PettyCashNumber == pettyCashNumber)).ToList();
        if (type == "گردش حساب بانکی")
        {
            table.Columns.Add("تاریخ"); table.Columns.Add("نوع"); table.Columns.Add("شرح"); table.Columns.Add("شماره تنخواه"); table.Columns.Add("ورودی (ریال)", typeof(long)); table.Columns.Add("خروجی (ریال)", typeof(long));
            foreach (var x in deposits) table.Rows.Add(Jalali(x.TransactionDate), "واریزی", x.Description ?? "", x.PettyCashNumber ?? "", x.AmountRial, 0L);
            foreach (var x in expenses) table.Rows.Add(Jalali(x.TransactionDate), "هزینه", x.Description, x.PettyCashNumber, 0L, checked(x.AmountRial + x.BankFeeRial));
        }
        else if (type == "هزینه به تفکیک دسته")
        {
            table.Columns.Add("دسته‌بندی"); table.Columns.Add("مبلغ هزینه (ریال)", typeof(long)); table.Columns.Add("کارمزد (ریال)", typeof(long));
            foreach (var g in expenses.GroupBy(x => string.IsNullOrWhiteSpace(x.CategoryName) ? "بدون دسته" : x.CategoryName)) table.Rows.Add(g.Key, g.Sum(x => x.AmountRial), g.Sum(x => x.BankFeeRial));
        }
        else if (type == "هزینه به تفکیک اشخاص مرتبط")
        {
            table.Columns.Add("شخص مرتبط"); table.Columns.Add("مبلغ هزینه (ریال)", typeof(long));
            foreach (var g in expenses.SelectMany(x => (x.RelatedPeople ?? "").Split(new[] { ',', '،', ';', '؛' }, StringSplitOptions.RemoveEmptyEntries).Select(n => new { Name = n.Trim(), x.AmountRial })).Where(x => x.Name.Length > 0).GroupBy(x => x.Name)) table.Rows.Add(g.Key, g.Sum(x => x.AmountRial));
        }
        else if (type == "هزینه به تفکیک شماره تنخواه")
        {
            table.Columns.Add("شماره تنخواه"); table.Columns.Add("مبلغ هزینه (ریال)", typeof(long)); table.Columns.Add("کارمزد (ریال)", typeof(long));
            foreach (var g in expenses.GroupBy(x => x.PettyCashNumber)) table.Rows.Add(g.Key, g.Sum(x => x.AmountRial), g.Sum(x => x.BankFeeRial));
        }
        else if (type == "کارمزد بانکی")
        {
            table.Columns.Add("تاریخ"); table.Columns.Add("شرح هزینه"); table.Columns.Add("شماره تنخواه"); table.Columns.Add("کارمزد (ریال)", typeof(long));
            foreach (var x in expenses.Where(x => x.BankFeeRial > 0)) table.Rows.Add(Jalali(x.TransactionDate), x.Description, x.PettyCashNumber, x.BankFeeRial);
        }
        else
        {
            table.Columns.Add("تاریخ"); table.Columns.Add("مبلغ (ریال)", typeof(long)); table.Columns.Add("شماره پیگیری"); table.Columns.Add("شرح"); table.Columns.Add("شماره تنخواه");
            foreach (var x in deposits) table.Rows.Add(Jalali(x.TransactionDate), x.AmountRial, x.TrackingCode, x.Description, x.PettyCashNumber);
        }
        return table;
    }

    private void ShowRecycleBin()
    {
        using var db = AppDataService.CreateContext();
        var panel = new StackPanel();
        panel.Children.Add(Text("رکوردهای حذف‌شده — نگهداری ۶۰ روزه", 16, true));
        var grid = new DataGrid { AutoGenerateColumns = true, IsReadOnly = true, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Extended, Height = 420, Margin = new Thickness(0, 14, 0, 12) };
        var rows = db.Expenses.Where(x => x.IsDeleted).ToList().Select(x => new { x.Id, نوع = "هزینه", شرح = x.Description, مبلغ = x.AmountRial.ToString("N0"), حذف_در = x.DeletedAtUtc })
            .Concat(db.CompanyDeposits.Where(x => x.IsDeleted).ToList().Select(x => new { x.Id, نوع = "واریزی", شرح = x.Description ?? "", مبلغ = x.AmountRial.ToString("N0"), حذف_در = x.DeletedAtUtc })).ToList();
        grid.ItemsSource = rows;
        panel.Children.Add(grid);
        var commands = new WrapPanel();
        var restore = Action("بازیابی رکورد انتخاب‌شده", true);
        restore.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) return;
            var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext();
            var expense = ctx.Expenses.Find(id);
            if (expense is not null) { expense.IsDeleted = false; expense.DeletedAtUtc = null; }
            else { var deposit = ctx.CompanyDeposits.Find(id); if (deposit is not null) { deposit.IsDeleted = false; deposit.DeletedAtUtc = null; } }
            ctx.SaveChanges(); RefreshDashboard(); ShowRecycleBin();
        };
        var permanent = Action("حذف دائمی انتخاب‌شده");
        permanent.Click += (_, _) =>
        {
            if (grid.SelectedItems.Count == 0) return;
            if (MessageBox.Show($"حذف دائمی {grid.SelectedItems.Count} رکورد برگشت‌ناپذیر است. ادامه می‌دهید؟", "تأیید حذف دائمی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var ids = grid.SelectedItems.Cast<object>().Select(row => (Guid)row.GetType().GetProperty("Id")!.GetValue(row)!).ToList();
            using var ctx = AppDataService.CreateContext();
            foreach (var id in ids)
            {
                var expense = ctx.Expenses.Find(id);
                if (expense is not null) ctx.Expenses.Remove(expense);
                else { var deposit = ctx.CompanyDeposits.Find(id); if (deposit is not null) ctx.CompanyDeposits.Remove(deposit); }
            }
            ctx.SaveChanges(); ShowRecycleBin(); RefreshDashboard();
        };
        var deleteAll = Action("حذف دائمی همه رکوردهای بازیابی");
        deleteAll.Click += (_, _) =>
        {
            if (MessageBox.Show("تمام رکوردهای موجود در بازیابی برای همیشه حذف شوند؟ این عملیات برگشت‌ناپذیر است.", "تأیید حذف همه", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            using var ctx = AppDataService.CreateContext();
            ctx.Expenses.RemoveRange(ctx.Expenses.Where(x => x.IsDeleted));
            ctx.CompanyDeposits.RemoveRange(ctx.CompanyDeposits.Where(x => x.IsDeleted));
            ctx.SaveChanges(); ShowRecycleBin(); RefreshDashboard();
        };
        var purge = Action("پاکسازی موارد بیش از ۶۰ روز");
        purge.Click += (_, _) =>
        {
            if (MessageBox.Show("تمام رکوردهای حذف‌شده با عمر بیش از ۶۰ روز برای همیشه پاک شوند؟", "پاکسازی بایگانی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            using var ctx = AppDataService.CreateContext();
            var cutoff = DateTime.UtcNow.AddDays(-60);
            ctx.Expenses.RemoveRange(ctx.Expenses.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
            ctx.CompanyDeposits.RemoveRange(ctx.CompanyDeposits.Where(x => x.IsDeleted && x.DeletedAtUtc < cutoff));
            ctx.SaveChanges(); ShowRecycleBin();
        };
        commands.Children.Add(restore); commands.Children.Add(permanent); commands.Children.Add(deleteAll); commands.Children.Add(purge);
        panel.Children.Add(commands);
        Navigate("بازیابی و بایگانی", "بازگردانی اثر مالی یا حذف برگشت‌ناپذیر رکوردها", PageCard(panel));
    }

    private void ShowSettings()
    {
        var panel = new StackPanel();
        panel.Children.Add(Text("تنظیمات و نگهداری داده‌ها", 18, true));
        panel.Children.Add(Text($"مسیر پایگاه داده محلی: {AppDataService.DatabasePath}", 12));
        panel.Children.Add(Text("داده‌ها فقط روی همین دستگاه ذخیره می‌شوند. پشتیبان شامل پایگاه داده و پیوست‌ها خواهد بود.", 12));
        var openingBalance = MoneyInput("مانده افتتاحیه حساب بانکی به ریال", AppDataService.GetOpeningBankBalanceRial().ToString("N0"));
        AddField(panel, "مانده افتتاحیه حساب بانکی (ریال)", openingBalance);
        var saveOpeningBalance = Action("ذخیره مانده افتتاحیه");
        saveOpeningBalance.Click += (_, _) =>
        {
            try
            {
                var raw = InputValue(openingBalance).Replace(",", "").Replace("٬", "").Trim();
                if (!long.TryParse(raw, out var value) || value < 0)
                    throw new InvalidOperationException("مانده افتتاحیه باید عدد صحیح و غیرمنفی به ریال باشد.");
                AppDataService.SetOpeningBankBalanceRial(value);
                RefreshDashboard();
                MessageBox.Show("مانده افتتاحیه ذخیره شد و در مانده بانکی محاسبه می‌شود.", "تنظیمات حساب", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "مانده افتتاحیه", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        panel.Children.Add(saveOpeningBalance);
        var template = Action("انتخاب فایل الگوی صورت‌حساب اکسل");
        template.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "Excel Workbook (*.xlsx)|*.xlsx", Title = "انتخاب فایل الگوی صورت‌حساب تنخواه" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllText(AppDataService.TemplatePath, dialog.FileName);
            MessageBox.Show("مسیر الگوی صورت‌حساب ذخیره شد.", "TankhahDesk", MessageBoxButton.OK, MessageBoxImage.Information);
        };
        var backup = Action("تهیه نسخه پشتیبان", true);
        backup.Click += (_, _) =>
        {
            var dialog = new SaveFileDialog { Filter = "TankhahDesk Backup (*.zip)|*.zip", FileName = $"TankhahDesk-Backup-{DateTime.Now:yyyyMMdd-HHmm}.zip" };
            if (dialog.ShowDialog() != true) return;
            try { ZipFile.CreateFromDirectory(AppDataService.RootPath, dialog.FileName, CompressionLevel.Optimal, false); MessageBox.Show("نسخه پشتیبان با موفقیت ایجاد شد.", "پشتیبان‌گیری", MessageBoxButton.OK, MessageBoxImage.Information); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "خطا در پشتیبان‌گیری", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        var restore = Action("بازیابی نسخه پشتیبان");
        restore.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "TankhahDesk Backup (*.zip)|*.zip", Title = "انتخاب نسخه پشتیبان" };
            if (dialog.ShowDialog() != true) return;
            if (MessageBox.Show("بازیابی، اطلاعات فعلی را با اطلاعات نسخه پشتیبان جایگزین می‌کند. ابتدا از داده‌های فعلی نسخه پشتیبان بگیرید. ادامه می‌دهید؟", "تأیید بازیابی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var staging = Path.Combine(Path.GetTempPath(), $"TankhahDesk-Restore-{Guid.NewGuid():N}");
            try
            {
                ZipFile.ExtractToDirectory(dialog.FileName, staging);
                var database = Path.Combine(staging, "tankhahdesk.db");
                if (!File.Exists(database)) throw new InvalidDataException("فایل پایگاه داده در نسخه پشتیبان پیدا نشد.");
                File.Copy(database, AppDataService.DatabasePath, true);
                var attachments = Path.Combine(staging, "Attachments");
                if (Directory.Exists(attachments))
                {
                    if (Directory.Exists(AppDataService.AttachmentsPath)) Directory.Delete(AppDataService.AttachmentsPath, true);
                    CopyDirectory(attachments, AppDataService.AttachmentsPath);
                }
                AppDataService.Initialize(); RefreshDashboard();
                MessageBox.Show("بازیابی نسخه پشتیبان انجام شد.", "TankhahDesk", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "خطا در بازیابی", MessageBoxButton.OK, MessageBoxImage.Error); }
            finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        };
        var categories = Action("مدیریت دسته‌بندی هزینه‌ها");
        categories.Click += (_, _) => ShowCategories();
        var open = Action("باز کردن پوشه داده‌ها");
        open.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", AppDataService.RootPath) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(ex.Message); } };
        panel.Children.Add(template); panel.Children.Add(categories); panel.Children.Add(backup); panel.Children.Add(restore); panel.Children.Add(open);
        Navigate("تنظیمات", "مدیریت داده‌های محلی، الگوی خروجی و ایمنی اطلاعات", PageCard(panel));
    }

    private void ShowCategories()
    {
        using var db = AppDataService.CreateContext();
        var panel = new StackPanel();
        panel.Children.Add(Text("مدیریت دسته‌بندی هزینه‌ها", 18, true));
        var grid = new DataGrid { AutoGenerateColumns = true, IsReadOnly = true, CanUserAddRows = false, Height = 360, Margin = new Thickness(0, 12, 0, 14) };
        grid.ItemsSource = db.ExpenseCategories.OrderBy(x => x.Name).ToList().Select(x => new { x.Id, نام = x.Name, وضعیت = x.IsActive ? "فعال" : "غیرفعال", پیش‌فرض = x.IsSystemDefault ? "بله" : "خیر" }).ToList();
        panel.Children.Add(grid);
        var name = Input("نام دسته‌بندی");
        AddField(panel, "نام دسته جدید یا نام جایگزین", name);
        var commands = new WrapPanel();
        var add = Action("افزودن دسته", true);
        add.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(InputValue(name))) return;
            using var ctx = AppDataService.CreateContext();
            var normalized = InputValue(name).Trim();
            if (ctx.ExpenseCategories.Any(x => x.Name == normalized)) { MessageBox.Show("این دسته‌بندی قبلاً ثبت شده است."); return; }
            ctx.ExpenseCategories.Add(new ExpenseCategory { Name = normalized }); ctx.SaveChanges(); ShowCategories();
        };
        var rename = Action("تغییر نام دسته انتخاب‌شده");
        rename.Click += (_, _) =>
        {
            if (grid.SelectedItem is null || string.IsNullOrWhiteSpace(InputValue(name))) return;
            var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext(); var category = ctx.ExpenseCategories.Find(id); if (category is null) return;
            var next = InputValue(name).Trim();
            if (ctx.ExpenseCategories.Any(x => x.Name == next && x.Id != id)) { MessageBox.Show("نام انتخابی تکراری است."); return; }
            var previous = category.Name; category.Name = next;
            foreach (var expense in ctx.Expenses.Where(x => x.CategoryName == previous)) expense.CategoryName = next;
            ctx.SaveChanges(); ShowCategories();
        };
        var deactivate = Action("غیرفعال‌سازی دسته");
        deactivate.Click += (_, _) =>
        {
            if (grid.SelectedItem is null) return;
            var id = (Guid)grid.SelectedItem.GetType().GetProperty("Id")!.GetValue(grid.SelectedItem)!;
            using var ctx = AppDataService.CreateContext(); var category = ctx.ExpenseCategories.Find(id); if (category is null) return;
            if (ctx.Expenses.Any(x => x.CategoryName == category.Name && !x.IsDeleted)) { MessageBox.Show("این دسته هنوز در هزینه‌های فعال استفاده شده است و قابل غیرفعال‌سازی نیست."); return; }
            category.IsActive = false; ctx.SaveChanges(); ShowCategories();
        };
        commands.Children.Add(add); commands.Children.Add(rename); commands.Children.Add(deactivate); panel.Children.Add(commands);
        Navigate("دسته‌بندی هزینه‌ها", "افزودن، تغییر نام و غیرفعال‌سازی دسته‌های بلااستفاده", PageCard(panel));
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var directory in Directory.GetDirectories(source)) CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    private void AddField(Panel panel, string caption, Control control)
    {
        panel.Children.Add(Text(caption, 11, true)); panel.Children.Add(control);
    }

    private string Jalali(DateTime date) => $"{_calendar.GetYear(date):0000}/{_calendar.GetMonth(date):00}/{_calendar.GetDayOfMonth(date):00}";
}