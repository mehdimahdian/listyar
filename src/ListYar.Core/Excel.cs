using ClosedXML.Excel;

namespace ListYar.Core;

/// <summary>Round-trips one monthly list through a spreadsheet, so it can be filled in Excel or by payroll software.</summary>
public static class Excel
{
    private sealed record Column(string Title, Func<ListEntry, XLCellValue> Get, Action<ListEntry, string>? Set);

    private static long Amount(string s)
    {
        s = PersianText.Normalize(s).Replace(",", "").Replace("٬", "").Replace(" ", "");
        if (s == "") return 0;
        return decimal.TryParse(s, System.Globalization.NumberStyles.Number | System.Globalization.NumberStyles.AllowExponent, System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? (long)Math.Round(d, MidpointRounding.AwayFromZero) : throw new FormatException($"«{s}» عدد نیست.");
    }
    private static string Date(string s) => Jalali.Parse(s) ?? PersianText.Normalize(s);

    private static readonly Column[] Columns =
    [
        new("شماره بیمه", e => e.Person.InsuranceNo, (e, v) => e.Person.InsuranceNo = v),
        new("کد ملی", e => e.Person.NationalCode, (e, v) => e.Person.NationalCode = v.Length is 8 or 9 && v.All(char.IsAsciiDigit) ? v.PadLeft(10, '0') : v),
        new("نام", e => e.Person.FirstName, (e, v) => e.Person.FirstName = v),
        new("نام خانوادگی", e => e.Person.LastName, (e, v) => e.Person.LastName = v),
        new("نام پدر", e => e.Person.FatherName, (e, v) => e.Person.FatherName = v),
        new("شماره شناسنامه", e => e.Person.IdNumber, (e, v) => e.Person.IdNumber = v),
        new("محل صدور", e => e.Person.IssuePlace, (e, v) => e.Person.IssuePlace = v),
        new("تاریخ صدور", e => Jalali.Display(e.Person.IssueDate), (e, v) => e.Person.IssueDate = Date(v)),
        new("تاریخ تولد", e => Jalali.Display(e.Person.BirthDate), (e, v) => e.Person.BirthDate = Date(v)),
        new("جنسیت", e => e.Person.Gender, (e, v) => e.Person.IsFemale = v == "زن"),
        new("ملیت", e => e.Person.Nationality, (e, v) => e.Person.Nationality = v == "" ? Person.Iranian : v),
        new("کد شغل", e => e.JobCode, (e, v) => e.JobCode = e.Person.JobCode = v),
        new("شرح شغل", e => e.JobTitle, (e, v) => e.JobTitle = e.Person.JobTitle = v),
        new("تاریخ شروع به کار", e => Jalali.Display(e.StartDate), (e, v) => e.StartDate = Date(v)),
        new("تاریخ ترک کار", e => Jalali.Display(e.EndDate), (e, v) => e.EndDate = Date(v)),
        new("روز کارکرد", e => e.Days, (e, v) => e.Days = (int)Amount(v)),
        new("دستمزد روزانه", e => e.DailyWage, (e, v) => e.DailyWage = Amount(v)),
        new("مزایای ماهانه مشمول", e => e.Benefits, (e, v) => e.Benefits = Amount(v)),
        new("مزایای مشمول غیرمستمر", e => e.IrregularBenefits, (e, v) => e.IrregularBenefits = Amount(v)),
        new("مزایای غیرمشمول", e => e.NonInsurable, (e, v) => e.NonInsurable = Amount(v)),
        new("دستمزد ماهانه", e => e.MonthlyWage, (e, v) => { if (v != "") e.MonthlyWage = Amount(v); }),
        new("جمع مشمول", e => e.Insurable, null),
        new("جمع کل", e => e.Total, null),
        new("حق بیمه سهم بیمه‌شده", e => e.WorkerPremium, null),
    ];

    public static void Export(string path, string sheetName, IReadOnlyList<ListEntry> entries)
    {
        using var book = new XLWorkbook();
        var ws = book.AddWorksheet(SheetName(sheetName));
        ws.RightToLeft = true;
        for (var c = 0; c < Columns.Length; c++)
        {
            ws.Cell(1, c + 1).Value = Columns[c].Title;
            for (var r = 0; r < entries.Count; r++)
            {
                var cell = ws.Cell(r + 2, c + 1);
                var v = Columns[c].Get(entries[r]);
                if (v.IsText) cell.Style.NumberFormat.Format = "@"; else cell.Style.NumberFormat.Format = "#,##0";
                cell.Value = v;
            }
        }
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents(1, Math.Min(entries.Count + 1, 200));
        book.SaveAs(path);
    }

    public static void Export(string path, Report report)
    {
        using var book = new XLWorkbook();
        var ws = book.AddWorksheet(SheetName(report.Title));
        ws.RightToLeft = true;
        ws.Cell(1, 1).Value = report.Title; ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        var r = 2;
        foreach (var (k, v) in report.Header) { ws.Cell(r, 1).Value = k; ws.Cell(r++, 2).SetValue(v); }
        r++;
        for (var c = 0; c < report.Columns.Count; c++) ws.Cell(r, c + 1).Value = report.Columns[c];
        ws.Row(r).Style.Font.Bold = true;
        foreach (var row in report.Rows.Concat(report.Totals is { } t ? [t] : []))
        {
            r++;
            for (var c = 0; c < row.Length; c++)
            {
                if (row[c] is long or int) { ws.Cell(r, c + 1).Value = Convert.ToInt64(row[c]); ws.Cell(r, c + 1).Style.NumberFormat.Format = "#,##0"; }
                else { ws.Cell(r, c + 1).Style.NumberFormat.Format = "@"; ws.Cell(r, c + 1).Value = row[c]?.ToString() ?? ""; }
            }
        }
        if (report.Totals is not null) ws.Row(r).Style.Font.Bold = true;
        r++;
        foreach (var (k, v) in report.Footer) { ws.Cell(++r, 1).Value = k; ws.Cell(r, 2).SetValue(v); }
        ws.Columns().AdjustToContents(3, 200);
        book.SaveAs(path);
    }

    private static string SheetName(string s) => new(s.Where(c => !@"[]:*?/\".Contains(c)).Take(31).ToArray());

    public static List<ListEntry> Import(string path)
    {
        using var book = new XLWorkbook(path);
        var ws = book.Worksheets.First();
        var map = new Dictionary<int, Column>();
        foreach (var cell in ws.Row(1).CellsUsed())
            if (Columns.FirstOrDefault(c => PersianText.Normalize(c.Title) == PersianText.Normalize(cell.GetString())) is { Set: not null } col)
                map[cell.Address.ColumnNumber] = col;
        if (!map.Values.Any(c => c.Title is "شماره بیمه" or "کد ملی")) throw new InvalidDataException("ستون «شماره بیمه» یا «کد ملی» در ردیف اول پیدا نشد.");
        // The monthly wage is compared with days x daily wage, so it has to be set last.
        var ordered = map.OrderBy(m => Array.IndexOf(Columns, m.Value)).ToList();
        var result = new List<ListEntry>();
        foreach (var row in ws.RowsUsed().Skip(1))
        {
            var e = new ListEntry { Person = new Person(), Row = result.Count + 1 };
            var any = false;
            foreach (var (n, col) in ordered)
            {
                var cell = row.Cell(n);
                var v = PersianText.Normalize(cell.Value.IsNumber ? cell.GetDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) : cell.GetString());
                any |= v != "";
                try { col.Set!(e, v); }
                catch (FormatException x) { throw new InvalidDataException($"ردیف {row.RowNumber()}، ستون «{col.Title}»: {x.Message}"); }
            }
            if (any) result.Add(e);
        }
        return result;
    }
}
