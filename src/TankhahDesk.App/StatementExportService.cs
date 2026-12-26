using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using ClosedXML.Excel;
using TankhahDesk.Core.Entities;

namespace TankhahDesk.App;

internal static class StatementExportService
{
    private static readonly PersianCalendar Calendar = new();

    public static string Export(string templatePath, string outputPath, PettyCash pettyCash,
        IReadOnlyList<Expense> expenses, IReadOnlyList<CompanyDeposit> deposits)
    {
        if (!File.Exists(templatePath)) throw new FileNotFoundException("فایل الگوی اکسل پیدا نشد.", templatePath);
        using var workbook = new XLWorkbook(templatePath);
        IXLWorksheet sheet;
        if (workbook.Worksheets.TryGetWorksheet(pettyCash.Number, out var existingSheet))
        {
            sheet = existingSheet;
        }
        else
        {
            // The output workbook is a separate copy of the user's template. Reuse and rename
            // the latest numbered sheet rather than reconstructing it, preserving every cell,
            // merge, row height, print setting and signature block exactly.
            var templateSheet = workbook.Worksheets
                .Where(x => int.TryParse(x.Name, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                .OrderByDescending(x => int.Parse(x.Name, CultureInfo.InvariantCulture))
                .FirstOrDefault();
            if (templateSheet is null)
                throw new InvalidDataException("در فایل الگو هیچ برگه شماره‌دار معتبری برای ساخت صورت‌حساب وجود ندارد.");
            templateSheet.Name = pettyCash.Number;
            sheet = templateSheet;
        }

        var lastUsed = sheet.LastRowUsed()?.RowNumber() ?? 54;
        var summaryRow = FindLabelRow(sheet, "جمع کل", lastUsed);
        if (summaryRow < 5) throw new InvalidDataException("ساختار برگه انتخاب‌شده با الگوی صورت‌حساب مورد تأیید مطابقت ندارد.");
        var bankFees = expenses.Sum(x => x.BankFeeRial);
        var requiredRows = expenses.Count + (bankFees > 0 ? 1 : 0);
        var capacity = summaryRow - 5;
        if (requiredRows > capacity)
        {
            var extra = requiredRows - capacity;
            sheet.Row(summaryRow).InsertRowsAbove(extra);
            for (var row = summaryRow; row < summaryRow + extra; row++)
            {
                sheet.Range(row, 1, row, 10).Style = sheet.Range(5, 1, 5, 10).Style;
                sheet.Cell(row, 2).FormulaA1 = "ROW()-4";
                sheet.Range(row, 4, row, 7).Merge();
                sheet.Range(row, 9, row, 10).Merge();
            }
            summaryRow += extra;
        }

        for (var row = 5; row < summaryRow; row++)
        {
            sheet.Cell(row, 2).FormulaA1 = "ROW()-4";
            sheet.Cell(row, 3).Clear(XLClearOptions.Contents);
            sheet.Cell(row, 4).Clear(XLClearOptions.Contents);
            sheet.Cell(row, 8).Clear(XLClearOptions.Contents);
            sheet.Cell(row, 9).Clear(XLClearOptions.Contents);
        }

        for (var i = 0; i < expenses.Count; i++)
        {
            var row = 5 + i;
            var expense = expenses[i];
            sheet.Cell(row, 3).Value = ToJalali(expense.TransactionDate);
            sheet.Cell(row, 4).Value = expense.Description;
            sheet.Cell(row, 8).Value = expense.AmountRial;
            // Private note, related people and keywords are deliberately excluded.
            sheet.Cell(row, 9).Value = expense.StatementNote ?? "";
        }
        if (bankFees > 0)
        {
            var feeRow = 5 + expenses.Count;
            sheet.Cell(feeRow, 3).Clear(XLClearOptions.Contents);
            sheet.Cell(feeRow, 4).Value = "کارمزد";
            sheet.Cell(feeRow, 8).Value = bankFees;
            sheet.Cell(feeRow, 9).Clear(XLClearOptions.Contents);
        }

        sheet.Cell("G3").Value = pettyCash.Number;
        var firstDate = expenses.Count == 0 ? pettyCash.StartDate : expenses.Min(x => x.TransactionDate);
        var lastDate = expenses.Count == 0 ? pettyCash.StartDate : expenses.Max(x => x.TransactionDate);
        sheet.Cell("H3").Value = $"از تاریخ:\n{ToJalali(firstDate)}\n";
        sheet.Cell("I3").Value = $"تا تاریخ:\n{ToJalali(lastDate)}";

        var receivedRow = FindLabelRow(sheet, "تنخواه دریافتی", summaryRow + 10);
        var carryRow = FindLabelRow(sheet, "مانده تنخواه از قبل", summaryRow + 10);
        var balanceRow = FindLabelRow(sheet, "مانده تنخواه فعلی", summaryRow + 10);
        sheet.Cell(summaryRow, 8).FormulaA1 = $"SUM(H5:H{summaryRow - 1})";
        if (receivedRow > 0) sheet.Cell(receivedRow, 8).Value = deposits.Where(x => !x.IsDeleted && x.PettyCashNumber == pettyCash.Number).Sum(x => x.AmountRial);
        if (carryRow > 0) sheet.Cell(carryRow, 8).Value = pettyCash.CarriedForwardRial;
        if (balanceRow > 0) sheet.Cell(balanceRow, 8).FormulaA1 = $"H{carryRow}+H{receivedRow}-H{summaryRow}";

        sheet.Visibility = XLWorksheetVisibility.Visible;
        sheet.SetTabActive();
        foreach (var other in workbook.Worksheets.Where(x => x.Name != pettyCash.Number))
            other.Visibility = XLWorksheetVisibility.Hidden;
        workbook.SaveAs(outputPath);
        return outputPath;
    }

    private static int FindLabelRow(IXLWorksheet sheet, string label, int maxRow)
    {
        for (var row = 1; row <= maxRow; row++)
            if (string.Equals(sheet.Cell(row, 2).GetString().Trim(), label, StringComparison.Ordinal))
                return row;
        return 0;
    }

    private static string ToJalali(DateTime date) =>
        $"{Calendar.GetYear(date):0000}/{Calendar.GetMonth(date):00}/{Calendar.GetDayOfMonth(date):00}";

    public static void ExportPdfUsingExcel(string xlsxPath, string pdfPath)
    {
        var excelType = Type.GetTypeFromProgID("Excel.Application");
        if (excelType is null)
            throw new InvalidOperationException("برای تبدیل دقیق صورت‌حساب به PDF، Microsoft Excel باید روی این ویندوز نصب باشد. فایل Excel با موفقیت ساخته شده و بدون تغییر در دسترس است.");
        object? excel = null;
        object? workbook = null;
        try
        {
            excel = Activator.CreateInstance(excelType);
            if (excel is null) throw new InvalidOperationException("اجرای Microsoft Excel ممکن نشد.");
            dynamic app = excel;
            app.Visible = false;
            app.DisplayAlerts = false;
            workbook = app.Workbooks.Open(Path.GetFullPath(xlsxPath), ReadOnly: true);
            dynamic book = workbook;
            book.ExportAsFixedFormat(0, Path.GetFullPath(pdfPath));
            book.Close(false);
            app.Quit();
        }
        finally
        {
            if (workbook is not null && Marshal.IsComObject(workbook)) Marshal.FinalReleaseComObject(workbook);
            if (excel is not null && Marshal.IsComObject(excel)) Marshal.FinalReleaseComObject(excel);
        }
    }
}