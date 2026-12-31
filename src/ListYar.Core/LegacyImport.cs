using System.Data.OleDb;
using System.Runtime.Versioning;

namespace ListYar.Core;

/// <summary>Everything one old source holds, ready to be merged into the store.</summary>
public sealed class LegacyData
{
    public List<string> Sources { get; } = [];
    public List<Workshop> Workshops { get; } = [];
    public List<Person> People { get; } = [];
    public List<ImportedList> Lists { get; } = [];
    public List<(Person Person, WageRecord Wage)> Wages { get; } = [];
    public List<(Person Person, PersonExtra Extra)> Extras { get; } = [];
    public List<Job> Jobs { get; } = [];
    /// <summary>Rows that could not be used, with the reason.</summary>
    public List<string> Problems { get; } = [];
}

/// <summary>Reads ListDisk's own Access database. The Jet driver that ships with Windows is 32-bit, so this needs a 32-bit process.</summary>
[SupportedOSPlatform("windows")]
public static class LegacyImport
{
    public static LegacyData Read(string mdbPath)
    {
        // Work on a copy: Jet creates lock files beside the database and may touch it.
        var copy = Path.Combine(Path.GetTempPath(), $"listyar-{Guid.NewGuid():N}.mdb");
        File.Copy(mdbPath, copy);
        File.SetAttributes(copy, FileAttributes.Normal);
        try { return ReadCopy(copy); }
        finally
        {
            try { File.Delete(copy); File.Delete(Path.ChangeExtension(copy, ".ldb")); } catch (IOException) { }
        }
    }

    private static List<Dictionary<string, object>> Table(OleDbConnection db, string name)
    {
        using var c = new OleDbCommand($"SELECT * FROM [{name}]", db);
        using var r = c.ExecuteReader();
        var rows = new List<Dictionary<string, object>>();
        while (r.Read())
        {
            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < r.FieldCount; i++) d[r.GetName(i)] = r.GetValue(i);
            rows.Add(d);
        }
        return rows;
    }

    private static string S(Dictionary<string, object> r, params string[] names)
    {
        foreach (var n in names)
            if (r.TryGetValue(n, out var v) && v is not DBNull && PersianText.Normalize(Convert.ToString(v)) is { Length: > 0 } s) return s;
        return "";
    }
    private static long N(Dictionary<string, object> r, string name) =>
        r.TryGetValue(name, out var v) && v is not DBNull ? (long)Math.Round(Convert.ToDouble(v), MidpointRounding.AwayFromZero) : 0;
    private static string D(Dictionary<string, object> r, string name) { var s = S(r, name); return Jalali.Parse(s) ?? PersianText.Digits(s); }

    private static LegacyData ReadCopy(string path)
    {
        using var db = new OleDbConnection($"Provider=Microsoft.Jet.OLEDB.4.0;Data Source={path}");
        try { db.Open(); }
        catch (InvalidOperationException x) { throw new InvalidOperationException("خواندن فایل Access فقط در نسخهٔ ۳۲ بیتی برنامه ممکن است.", x); }
        var tables = db.GetSchema("Tables").Rows.Cast<System.Data.DataRow>().Select(r => (string)r["TABLE_NAME"]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!tables.Contains("Kar_Spec") || !tables.Contains("Bim_Spec")) throw new InvalidDataException("این فایل، پایگاه دادهٔ لیست‌دیسک نیست.");
        List<Dictionary<string, object>> Rows(string name) => tables.Contains(name) ? Table(db, name) : [];

        var data = new LegacyData();
        var workshops = Rows("Kar_Spec").ToDictionary(r => N(r, "Kar_ID"), r => new Workshop
        {
            Code = S(r, "Kar_Code"), Name = S(r, "Kar_Name"), Employer = S(r, "Kar_Mang"), Address = S(r, "Kar_Adrs"),
            ContractRow = S(r, "Kar_pym") is { Length: > 0 } p ? p : "000"
        });
        var people = Rows("Bim_Spec").ToDictionary(r => N(r, "Per_ID"), r => new Person
        {
            InsuranceNo = S(r, "Per_Bim"), NationalCode = S(r, "Per_NatCod"), FirstName = S(r, "Per_FName"), LastName = S(r, "Per_LName"),
            FatherName = S(r, "Per_DName"), IdNumber = S(r, "Per_IdNo"), IssuePlace = S(r, "Per_IdPl1"), BirthDate = D(r, "Per_BDate"),
            IsFemale = S(r, "Per_Sex") is not ("" or "1"), Nationality = S(r, "Per_Nat") is "" or "1" ? Person.Iranian : Person.Foreign,
            JobCode = S(r, "Per_Job"), JobTitle = S(r, "Per_JobName")
        });
        data.Workshops.AddRange(workshops.Values); data.People.AddRange(people.Values);

        foreach (var r in Rows("Bim_Wage"))
            if (people.TryGetValue(N(r, "Per_ID"), out var p) && int.TryParse(S(r, "Per_YY"), out var y) && int.TryParse(S(r, "Per_MM"), out var m) && m is >= 1 and <= 12)
                data.Wages.Add((p, new() { Year = Jalali.ExpandYear(y), Month = m, DailyWage = N(r, "Per_Wage"), Benefits = N(r, "Per_RMaz") }));

        var byInsurance = people.Values.Where(p => p.InsuranceNo != "").GroupBy(p => p.InsuranceNo).ToDictionary(g => g.Key, g => g.First());
        foreach (var r in Rows("Support"))
        {
            if (!byInsurance.TryGetValue(S(r, "risuID"), out var p)) continue;
            var x = new PersonExtra { Photo = r.TryGetValue("Photo", out var ph) ? OldImage(ph as byte[]) : null };
            foreach (var f in PersonExtra.Fields) f.Property.SetValue(x, S(r, f.Name));
            if (!x.IsEmpty) data.Extras.Add((p, x));
        }

        var work = Rows("Kar_Work").ToLookup(r => N(r, "ID"));
        foreach (var r in Rows("Kar_Mon"))
        {
            if (!workshops.TryGetValue(N(r, "Mon_Kar_ID"), out var w) || !int.TryParse(S(r, "Mon_YY"), out var y) || !int.TryParse(S(r, "Mon_MM"), out var m) || m is < 1 or > 12)
            {
                data.Problems.Add($"لیست ماهانهٔ شمارهٔ {N(r, "ID")}: کارگاه، سال یا ماه آن معتبر نیست.");
                continue;
            }
            var pym = S(r, "MonPym") is { Length: > 0 } q ? q : w.ContractRow;
            var owner = pym == w.ContractRow ? w : new Workshop { Code = w.Code, Name = w.Name, Employer = w.Employer, Address = w.Address, ContractRow = pym };
            var list = new MonthlyList
            {
                Year = Jalali.ExpandYear(y), Month = m, ListNo = S(r, "Mon_Seq") is { Length: > 0 } sq ? sq : "01",
                NoUnemployment = N(r, "Mon_BimB") == 0 && N(r, "Mon_TMash") > 0
            };
            var entries = new List<ListEntry>();
            foreach (var x in work[N(r, "ID")].OrderBy(x => N(x, "Wor_Radif")))
            {
                if (!people.TryGetValue(N(x, "Per_ID"), out var person)) { data.Problems.Add($"{list.Display}: مشخصات یکی از بیمه‌شدگان در پایگاه داده نیست."); continue; }
                if (entries.Any(e => ReferenceEquals(e.Person, person))) { data.Problems.Add($"{list.Display}: «{person.FullName}» دو بار آمده بود؛ بار دوم کنار گذاشته شد."); continue; }
                entries.Add(new ListEntry
                {
                    Person = person, Row = entries.Count + 1, Days = (int)N(x, "Wor_Days"), DailyWage = N(x, "Wor_Wage"), MonthlyWage = N(x, "Wor_TotW"),
                    Benefits = N(x, "Wor_RMaz"), IrregularBenefits = N(x, "Wor_TotE"), NonInsurable = Math.Max(0, N(x, "Wor_TotH") - N(x, "Wor_TotM")),
                    StartDate = D(x, "Wor_SDate"), EndDate = D(x, "Wor_EDate"),
                    JobCode = S(x, "Wor_Jobcod", "Wor_Job") is { Length: > 0 } jc ? jc : person.JobCode,
                    JobTitle = S(x, "wor_JobName") is { Length: > 0 } jn ? jn : person.JobTitle
                });
            }
            data.Lists.Add(new(owner, list, entries));
        }
        data.Jobs.AddRange(Rows("Tab_Job").Select(r => new Job { Code = S(r, "Job_Code"), Title = S(r, "Job_Desc") })
            .Where(j => j.Code != "" && j.Title != "").DistinctBy(j => (j.Code, j.Title)));
        return data;
    }

    /// <summary>Access wraps pictures in an OLE header, so look for where the image itself starts.</summary>
    private static byte[]? OldImage(byte[]? b)
    {
        if (b is null || b.Length < 64) return null;
        foreach (var magic in new byte[][] { [0xFF, 0xD8, 0xFF], [0x89, 0x50, 0x4E, 0x47], [0x47, 0x49, 0x46, 0x38] })
            if (b.AsSpan(0, Math.Min(b.Length, 4096)).IndexOf(magic) is >= 0 and var i) return b[i..];
        return b[0] == 'B' && b[1] == 'M' ? b : null;
    }
}
