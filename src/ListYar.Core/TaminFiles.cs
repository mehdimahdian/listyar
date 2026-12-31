using System.Globalization;
using System.Text;

namespace ListYar.Core;

public enum TextMode { IranSystem, Windows1256 }

/// <summary>Column widths: those of ListDisk 2.7's own files, or those of Tamin's 1392 document.</summary>
public enum WidthMode { ListDisk, Document1392 }

public sealed record ExportOptions(TextMode Text = TextMode.IranSystem, WidthMode Widths = WidthMode.ListDisk, bool AsText = false);

public sealed record ImportedList(Workshop Workshop, MonthlyList List, List<ListEntry> Entries);

public static class TaminFiles
{
    public const string WorkshopFile = "DSKKAR00.DBF", WorkersFile = "DSKWOR00.DBF";

    /// <summary>The list descriptions ListDisk's help defines.</summary>
    public static readonly string[] Descriptions =
    [
        "لیست اصلی", "لیست اصلی معوق", "لیست متمم", "لیست اصلی پورسانتاژی", "لیست اصلی پورسانتاژی معوق", "لیست متمم پورسانتاژی",
        "لیست جانبازان 25%", "لیست جانبازان 50%", "لیست معلولین"
    ];

    static TaminFiles() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static DbfField[] Layout(string spec, WidthMode mode) => spec.Split(' ').Select(s =>
    {
        var p = s.Split(':');
        var w = p[2].Split('/');
        return new DbfField(p[0], p[1][0], int.Parse(mode == WidthMode.ListDisk ? w[0] : w[^1]));
    }).ToArray();

    // name:type:width, or name:type:listdisk/document
    public static DbfField[] WorkshopLayout(WidthMode m) => Layout(
        "DSK_ID:C:10 DSK_NAME:C:30/100 DSK_FARM:C:30/100 DSK_ADRS:C:40/100 DSK_KIND:N:1 DSK_YY:N:2 DSK_MM:N:2 DSK_LISTNO:C:12 " +
        "DSK_DISC:C:30/100 DSK_NUM:N:5 DSK_TDD:N:6 DSK_TROOZ:N:12 DSK_TMAH:N:12 DSK_TMAZ:N:12 DSK_TMASH:N:12 DSK_TTOTL:N:12 " +
        "DSK_TBIME:N:12 DSK_TKOSO:N:12 DSK_BIC:N:12 DSK_RATE:N:5 DSK_PRATE:N:2 DSK_BIMH:N:12 MON_PYM:C:3", m);

    public static DbfField[] WorkersLayout(WidthMode m) => Layout(
        "DSW_ID:C:10 DSW_YY:N:2 DSW_MM:N:2 DSW_LISTNO:C:12 DSW_ID1:C:8/10 DSW_FNAME:C:60/100 DSW_LNAME:C:60/100 DSW_DNAME:C:60/100 " +
        "DSW_IDNO:C:15 DSW_IDPLC:C:30/100 DSW_IDATE:C:8 DSW_BDATE:C:8 DSW_SEX:C:3 DSW_NAT:C:10 DSW_OCP:C:50/100 DSW_SDATE:C:8 " +
        "DSW_EDATE:C:8 DSW_DD:N:2 DSW_ROOZ:N:12 DSW_MAH:N:12 DSW_MAZ:N:12 DSW_MASH:N:12 DSW_TOTL:N:12 DSW_BIME:N:12 DSW_PRATE:N:2 " +
        "DSW_JOB:C:6 PER_NATCOD:C:10", m);

    public static byte[] EncodeText(string? text, TextMode mode)
    {
        var s = PersianText.Normalize(text);
        return mode switch
        {
            TextMode.IranSystem => IranSystem.Encode(s),
            _ => Encoding.GetEncoding(1256).GetBytes(s.Replace('ی', 'ي').Replace('ک', 'ك'))
        };
    }

    public static string DecodeText(byte[] raw, TextMode mode) => mode switch
    {
        TextMode.IranSystem => PersianText.Normalize(IranSystem.Decode(raw)),
        _ => PersianText.Normalize(Encoding.GetEncoding(1256).GetString(raw))
    };

    /// <summary>Iran System leaves 0xB0-0xDF unused for letters, while Windows-1256 puts most letters there.</summary>
    public static TextMode Detect(params DbfTable[] tables)
    {
        var data = tables.SelectMany(t => t.Rows).SelectMany(r => r).Where(c => c.Any(b => b >= 0x80)).ToList();
        if (data.Count == 0) return TextMode.IranSystem;
        return data.Any(c => c.Any(b => b is >= 0xC0 and <= 0xDF)) ? TextMode.Windows1256 : TextMode.IranSystem;
    }

    private sealed class RowWriter(DbfTable table, TextMode mode)
    {
        private readonly List<byte[]> _cells = [];
        public RowWriter Text(string? v) { _cells.Add(EncodeText(v, mode)); return this; }
        public RowWriter Code(string? v) { _cells.Add(Encoding.ASCII.GetBytes(PersianText.Normalize(v))); return this; }
        public RowWriter Number(long v) { _cells.Add(Encoding.ASCII.GetBytes(v.ToString(CultureInfo.InvariantCulture))); return this; }
        public void Done()
        {
            if (_cells.Count != table.Fields.Count) throw new InvalidOperationException("Column count mismatch.");
            table.Rows.Add([.. _cells]);
        }
    }

    public static (DbfTable Workshop, DbfTable Workers) Build(Workshop w, MonthlyList list, IReadOnlyList<ListEntry> entries, ExportOptions o)
    {
        var t = ListTotals.Of(w, list, entries);
        int yy = list.Year % 100;
        var kar = new DbfTable(WorkshopLayout(o.Widths)) { LanguageDriver = 0x7E };
        new RowWriter(kar, o.Text).Code(w.Code).Text(w.Name).Text(w.Employer).Text(w.Address).Number(0).Number(yy).Number(list.Month)
            .Code(list.ListNo).Text(list.Description).Number(t.People).Number(t.Days).Number(t.DailyWage).Number(t.MonthlyWage)
            .Number(t.Benefits).Number(t.Insurable).Number(t.Total).Number(t.WorkerPremium).Number(t.EmployerPremium)
            .Number(t.UnemploymentPremium).Number((long)(w.EmployerRate + (list.NoUnemployment ? 0 : w.UnemploymentRate))).Number(0).Number(t.HardJobPremium)
            .Code(w.ContractRow).Done();

        var wor = new DbfTable(WorkersLayout(o.Widths));
        foreach (var e in entries)
        {
            var p = e.Person;
            new RowWriter(wor, o.Text).Code(w.Code).Number(yy).Number(list.Month).Code(list.ListNo).Code(p.InsuranceNo).Text(p.FirstName)
                .Text(p.LastName).Text(p.FatherName).Code(p.IdNumber).Text(p.IssuePlace).Code(p.IssueDate).Code(p.BirthDate)
                .Text(p.Gender).Text(p.Nationality).Text(e.JobTitle).Code(e.StartDate).Code(e.EndDate).Number(e.Days).Number(e.DailyWage)
                .Number(e.MonthlyWage).Number(e.AllBenefits).Number(e.Insurable).Number(e.Total).Number(e.WorkerPremium).Number(0)
                .Code(e.JobCode).Code(p.NationalCode).Done();
        }
        return (kar, wor);
    }

    /// <summary>Writes the pair for one list. Several lists can share a folder by giving each its own number (00, 01, ...).</summary>
    public static void Export(string folder, Workshop w, MonthlyList list, IReadOnlyList<ListEntry> entries, ExportOptions o, int number = 0)
    {
        var (kar, wor) = Build(w, list, entries, o);
        Directory.CreateDirectory(folder);
        var ext = o.AsText ? "TXT" : "DBF";
        string k = Path.Combine(folder, $"DSKKAR{number:00}.{ext}"), r = Path.Combine(folder, $"DSKWOR{number:00}.{ext}");
        // Write both to temporary names first, so a failure never leaves a mismatched pair behind.
        try
        {
            Write(kar, k + ".tmp"); Write(wor, r + ".tmp");
            File.Move(k + ".tmp", k, true); File.Move(r + ".tmp", r, true);
        }
        finally { File.Delete(k + ".tmp"); File.Delete(r + ".tmp"); }

        void Write(DbfTable t, string path) { if (o.AsText) SaveText(t, path); else t.Save(path, DateTime.Today); }
    }

    private static void SaveText(DbfTable t, string path)
    {
        t.CheckLengths();
        using var f = File.Create(path);
        foreach (var row in t.Rows)
        {
            for (var i = 0; i < row.Length; i++)
            {
                if (i > 0) f.WriteByte((byte)',');
                // A comma inside a value would be read as a separator.
                f.Write([.. row[i].Select(b => b == (byte)',' ? (byte)' ' : b)]);
            }
            f.Write("\r\n"u8);
        }
    }

    private static DbfTable LoadText(string path, DbfField[] layout)
    {
        var t = new DbfTable(layout);
        var data = File.ReadAllBytes(path);
        var n = 0;
        for (var p = 0; p < data.Length;)
        {
            var end = Array.IndexOf(data, (byte)'\n', p);
            if (end < 0) end = data.Length;
            var line = data[p..end].Where(b => b != (byte)'\r').ToArray();
            p = end + 1; n++;
            if (line.All(b => b is (byte)' ' or 0x1A)) continue;
            var cells = new List<byte[]>();
            for (int s = 0, i = 0; i <= line.Length; i++)
                if (i == line.Length || line[i] == (byte)',') { cells.Add(TrimCell(line[s..i])); s = i + 1; }
            if (cells.Count != layout.Length)
                throw new InvalidDataException($"{Path.GetFileName(path)}، سطر {n}: به‌جای {layout.Length} ستون، {cells.Count} ستون دارد.");
            t.Rows.Add([.. cells]);
        }
        return t;

        // Spaces stay: in Iran System text a leading one can be the space before a number.
        static byte[] TrimCell(byte[] c) => c.Length >= 2 && c[0] == (byte)'"' && c[^1] == (byte)'"' ? c[1..^1] : c;
    }

    /// <summary>All workshop files in a folder whose matching workers file is also there: DSKKAR00, DSKKAR01, DSKKAR, as DBF or TXT.</summary>
    public static List<string> FindPairs(string folder) => [.. Directory.EnumerateFiles(folder)
        .Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"^DSKKAR\d*\.(DBF|TXT)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) && PairOf(f) is not null)
        .Order(StringComparer.OrdinalIgnoreCase)];

    public static string? PairOf(string file)
    {
        var name = Path.GetFileName(file);
        var kar = name.StartsWith("DSKKAR", StringComparison.OrdinalIgnoreCase);
        if (!kar && !name.StartsWith("DSKWOR", StringComparison.OrdinalIgnoreCase)) return null;
        var other = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, (kar ? "DSKWOR" : "DSKKAR") + name[6..]);
        return File.Exists(other) ? other : null;
    }

    public static ImportedList Import(string folder, TextMode? forced = null) => ImportFile(Path.Combine(folder, WorkshopFile), forced);

    /// <summary>Reads a pair, given either of its two files.</summary>
    public static ImportedList ImportFile(string file, TextMode? forced = null)
    {
        var pair = PairOf(file) ?? throw new FileNotFoundException("فایل همراه آن (DSKKAR یا DSKWOR) کنار این فایل پیدا نشد.");
        if (Path.GetFileName(file).StartsWith("DSKWOR", StringComparison.OrdinalIgnoreCase)) (file, pair) = (pair, file);
        var text = Path.GetExtension(file).Equals(".txt", StringComparison.OrdinalIgnoreCase);
        var kar = text ? LoadText(file, WorkshopLayout(WidthMode.Document1392)) : DbfTable.Load(file);
        var wor = text ? LoadText(pair, WorkersLayout(WidthMode.Document1392)) : DbfTable.Load(pair);
        if (kar.Rows.Count == 0) throw new InvalidDataException("فایل مشخصات کارگاه خالی است.");
        var mode = forced ?? Detect(kar, wor);
        string T(DbfTable t, byte[][] r, string f) => t.IndexOf(f) is >= 0 and var i ? DecodeText(r[i], mode) : "";
        string C(DbfTable t, byte[][] r, string f) => t.IndexOf(f) is >= 0 and var i ? Encoding.ASCII.GetString(r[i]).Trim('\0', ' ') : "";
        long N(DbfTable t, byte[][] r, string f) =>
            decimal.TryParse(C(t, r, f), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? (long)v : 0;

        var k = kar.Rows[0];
        var workshop = new Workshop
        {
            Code = C(kar, k, "DSK_ID"), Name = T(kar, k, "DSK_NAME"), Employer = T(kar, k, "DSK_FARM"), Address = T(kar, k, "DSK_ADRS"),
            ContractRow = C(kar, k, "MON_PYM") is { Length: > 0 } c ? c : "000"
        };
        var month = (int)N(kar, k, "DSK_MM");
        if (month is < 1 or > 12) throw new InvalidDataException("ماه عملکرد در فایل معتبر نیست.");
        var list = new MonthlyList
        {
            Year = Jalali.ExpandYear((int)N(kar, k, "DSK_YY")), Month = month,
            NoUnemployment = N(kar, k, "DSK_BIC") == 0 && N(kar, k, "DSK_TMASH") > 0,
            ListNo = C(kar, k, "DSK_LISTNO"), Description = T(kar, k, "DSK_DISC")
        };
        var entries = new List<ListEntry>();
        foreach (var r in wor.Rows)
        {
            var insurable = N(wor, r, "DSW_MASH");
            var person = new Person
            {
                InsuranceNo = C(wor, r, "DSW_ID1"), NationalCode = C(wor, r, "PER_NATCOD"), FirstName = T(wor, r, "DSW_FNAME"),
                LastName = T(wor, r, "DSW_LNAME"), FatherName = T(wor, r, "DSW_DNAME"), IdNumber = C(wor, r, "DSW_IDNO"),
                IssuePlace = T(wor, r, "DSW_IDPLC"), IssueDate = C(wor, r, "DSW_IDATE"), BirthDate = C(wor, r, "DSW_BDATE"),
                IsFemale = T(wor, r, "DSW_SEX") == "زن", Nationality = T(wor, r, "DSW_NAT"),
                JobCode = C(wor, r, "DSW_JOB"), JobTitle = T(wor, r, "DSW_OCP")
            };
            entries.Add(new ListEntry
            {
                Person = person, Row = entries.Count + 1, Days = (int)N(wor, r, "DSW_DD"), DailyWage = N(wor, r, "DSW_ROOZ"),
                MonthlyWage = N(wor, r, "DSW_MAH"), Benefits = N(wor, r, "DSW_MAZ"),
                NonInsurable = Math.Max(0, N(wor, r, "DSW_TOTL") - insurable), StartDate = C(wor, r, "DSW_SDATE"),
                EndDate = C(wor, r, "DSW_EDATE"), JobCode = person.JobCode, JobTitle = person.JobTitle
            });
        }
        return new(workshop, list, entries);
    }
}
