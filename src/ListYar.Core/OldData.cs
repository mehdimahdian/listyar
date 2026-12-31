using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ListYar.Core;

/// <summary>Recognises and reads every file ListDisk and its FoxPro predecessor produced.</summary>
[SupportedOSPlatform("windows")]
public static class OldData
{
    private static readonly string[] Fox = ["KAR_SPEC", "BIM_SPEC", "BIM_WAGE", "KAR_MON", "KAR_WORK"];
    private const RegexOptions Ci = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>Reads a file, or everything recognisable in a folder and its DataBase / Dbf subfolder.</summary>
    public static LegacyData Read(string path)
    {
        var data = new LegacyData();
        if (Directory.Exists(path))
        {
            var folders = Directory.GetDirectories(path).Where(d => Regex.IsMatch(Path.GetFileName(d), "^(database|dbf)$", Ci)).Prepend(path).ToList();
            foreach (var f in folders) ReadFolder(f, data);
        }
        else ReadFile(path, data);
        if (data.Sources.Count == 0) throw new InvalidDataException(data.Problems.Count > 0 ? string.Join("\n", data.Problems) : "در این مسیر، فایل قابل شناسایی از لیست‌دیسک پیدا نشد.");
        return data;
    }

    private static void ReadFolder(string folder, LegacyData data)
    {
        var files = Directory.GetFiles(folder);
        // Newest structure first: where two databases overlap, the first one read wins.
        foreach (var f in files.Where(f => Regex.IsMatch(f, @"\.mdb$", Ci)).OrderByDescending(f => Path.GetFileName(f).Contains('2')).ThenByDescending(File.GetLastWriteTimeUtc)) Try(f);
        if (files.Any(f => Regex.IsMatch(Path.GetFileName(f), @"^(KAR|BIM)_SPEC\.DBF$", Ci))) Try(files.First(f => Regex.IsMatch(Path.GetFileName(f), @"^(KAR|BIM)_SPEC\.DBF$", Ci)));
        foreach (var f in TaminFiles.FindPairs(folder)) Try(f);
        foreach (var f in files.Where(f => Path.GetFileName(f).Equals("Support.xml", StringComparison.OrdinalIgnoreCase))) Try(f);
        foreach (var f in files.Where(f => Regex.IsMatch(Path.GetFileName(f), @"^TAB_JOB\.(DBF|TXT)$", Ci))) Try(f);

        void Try(string f)
        {
            try { ReadFile(f, data); }
            catch (Exception x) when (x is InvalidDataException or IOException or XmlException or System.Data.OleDb.OleDbException or UnauthorizedAccessException)
            { data.Problems.Add($"{Path.GetFileName(f)}: {x.Message}"); }
        }
    }

    private static void ReadFile(string file, LegacyData data)
    {
        string name = Path.GetFileNameWithoutExtension(file).ToUpperInvariant(), ext = Path.GetExtension(file).ToUpperInvariant();
        if (ext == ".MDB") Merge(data, LegacyImport.Read(file));
        else if (ext is ".DBF" or ".TXT" && Regex.IsMatch(name, @"^DSK(KAR|WOR)\d*$"))
        {
            // ListDisk's own folder holds blank DSKKAR00/DSKWOR00 templates; there is nothing to report about those.
            if (ext == ".DBF" && DbfTable.Load(file).Rows.Count == 0) return;
            data.Lists.Add(TaminFiles.ImportFile(file));
        }
        else if (ext == ".DBF" && Fox.Contains(name)) ReadFox(Path.GetDirectoryName(Path.GetFullPath(file))!, data);
        else if (ext == ".XML") ReadXml(file, data);
        else if (ext is ".DBF" or ".TXT" or ".CSV") data.Jobs.AddRange(ReadJobs(file));
        else throw new InvalidDataException("نوع این فایل شناخته‌شده نیست.");
        data.Sources.Add(Path.GetFileName(file));
    }

    private static void Merge(LegacyData to, LegacyData from)
    {
        to.Workshops.AddRange(from.Workshops); to.People.AddRange(from.People); to.Lists.AddRange(from.Lists);
        to.Wages.AddRange(from.Wages); to.Extras.AddRange(from.Extras); to.Problems.AddRange(from.Problems);
        // Several databases carry their own job table; the fullest is the current one.
        if (from.Jobs.Count > to.Jobs.Count) { to.Jobs.Clear(); to.Jobs.AddRange(from.Jobs); }
    }

    /// <summary>The five tables of the DOS version (c:\bimeh\dbf).</summary>
    private static void ReadFox(string folder, LegacyData data)
    {
        var found = Directory.GetFiles(folder).Where(f => Fox.Contains(Path.GetFileNameWithoutExtension(f).ToUpperInvariant()) && Path.GetExtension(f).Equals(".dbf", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f).ToUpperInvariant(), DbfTable.Load);
        var empty = new DbfTable([]);
        DbfTable kar = found.GetValueOrDefault("KAR_SPEC", empty), bim = found.GetValueOrDefault("BIM_SPEC", empty), wage = found.GetValueOrDefault("BIM_WAGE", empty),
            mon = found.GetValueOrDefault("KAR_MON", empty), work = found.GetValueOrDefault("KAR_WORK", empty);
        var mode = TaminFiles.Detect(kar, bim);
        static string Date(string s) => Jalali.Parse(s) ?? "";
        static string Pym(string s) => s == "" ? "000" : s;

        var workshops = new Dictionary<string, Workshop>();
        foreach (var r in kar.Rows)
        {
            var w = new Workshop
            {
                Code = kar.Code(r, "KAR_CODE"), Name = $"{kar.Text(r, mode, "KAR_NAME1", "KAR_NAME")} {kar.Text(r, mode, "KAR_NAME2")}".Trim(),
                Employer = kar.Text(r, mode, "KAR_MANG"), Address = kar.Text(r, mode, "KAR_ADRS")
            };
            if (workshops.TryAdd(w.Code, w)) data.Workshops.Add(w);
        }
        var people = new Dictionary<string, Person>();
        foreach (var r in bim.Rows)
        {
            var p = new Person
            {
                InsuranceNo = bim.Code(r, "PER_BIM"), NationalCode = bim.Code(r, "PER_NATCOD"), FirstName = bim.Text(r, mode, "PER_FNAME"), LastName = bim.Text(r, mode, "PER_LNAME"),
                FatherName = bim.Text(r, mode, "PER_DNAME"), IdNumber = bim.Code(r, "PER_IDNO"), IssuePlace = bim.Text(r, mode, "PER_IDPL1"), BirthDate = Date(bim.Code(r, "PER_BDATE")),
                IsFemale = bim.Code(r, "PER_SEX") is not ("" or "1"), Nationality = bim.Code(r, "PER_NAT") is "" or "1" ? Person.Iranian : Person.Foreign,
                JobCode = bim.Code(r, "PER_JOBCODE"), JobTitle = bim.Text(r, mode, "PER_JOB")
            };
            if (p.InsuranceNo == "") { data.Problems.Add($"«{p.FullName}» شماره بیمه ندارد و کنار گذاشته شد."); continue; }
            if (people.TryAdd(p.InsuranceNo, p)) data.People.Add(p);
        }
        foreach (var r in wage.Rows)
            if (people.TryGetValue(wage.Code(r, "PER_BIM"), out var p) && wage.Number(r, "PER_MM") is >= 1 and <= 12 and var m)
                data.Wages.Add((p, new() { Year = Jalali.ExpandYear((int)wage.Number(r, "PER_YY")), Month = (int)m, DailyWage = wage.Number(r, "PER_WAGE"), Benefits = wage.Number(r, "PER_RMAZ") }));

        string Key(DbfTable t, byte[][] r, string prefix) =>
            $"{t.Code(r, prefix + "KAR")}|{Pym(t.Code(r, prefix + "PYM"))}|{t.Number(r, prefix + "YY")}|{t.Number(r, prefix + "MM")}|{t.Code(r, prefix + "SEQ")}";
        var rows = work.Rows.ToLookup(r => Key(work, r, "WOR_"));
        foreach (var r in mon.Rows)
        {
            string code = mon.Code(r, "MON_KAR"), pym = Pym(mon.Code(r, "MON_PYM"));
            var month = (int)mon.Number(r, "MON_MM");
            if (month is < 1 or > 12 || !workshops.TryGetValue(code, out var w)) { data.Problems.Add($"یک لیست ماهانه با کد کارگاه «{code}» قابل استفاده نبود."); continue; }
            if (pym != w.ContractRow) w = new Workshop { Code = w.Code, Name = w.Name, Employer = w.Employer, Address = w.Address, ContractRow = pym };
            var list = new MonthlyList
            {
                Year = Jalali.ExpandYear((int)mon.Number(r, "MON_YY")), Month = month, ListNo = mon.Code(r, "MON_SEQ") is { Length: > 0 } s ? s : "01",
                NoUnemployment = mon.Number(r, "MON_BIMB") == 0 && mon.Number(r, "MON_TMASH") > 0
            };
            var entries = new List<ListEntry>();
            foreach (var x in rows[Key(mon, r, "MON_")])
            {
                var no = work.Code(x, "WOR_BIM");
                if (!people.TryGetValue(no, out var p)) { data.Problems.Add($"{list.Display}: بیمه‌شده با شماره «{no}» در فایل افراد نیست."); continue; }
                if (entries.Any(e => ReferenceEquals(e.Person, p))) { data.Problems.Add($"{list.Display}: «{p.FullName}» دو بار آمده بود؛ بار دوم کنار گذاشته شد."); continue; }
                entries.Add(new ListEntry
                {
                    Person = p, Row = entries.Count + 1, Days = (int)work.Number(x, "WOR_DAYS"), DailyWage = work.Number(x, "WOR_WAGE"), MonthlyWage = work.Number(x, "WOR_TOTW"),
                    Benefits = work.Number(x, "WOR_RMAZ"), IrregularBenefits = work.Number(x, "WOR_TOTE"), NonInsurable = Math.Max(0, work.Number(x, "WOR_TOTH") - work.Number(x, "WOR_TOTM")),
                    StartDate = Date(work.Code(x, "WOR_SDATE")), EndDate = Date(work.Code(x, "WOR_EDATE")),
                    JobCode = work.Code(x, "WOR_JOBCOD") is { Length: > 0 } jc ? jc : p.JobCode, JobTitle = work.Text(x, mode, "WOR_JOBNAME") is { Length: > 0 } jn ? jn : p.JobTitle
                });
            }
            data.Lists.Add(new(w, list, entries));
        }
    }

    private static List<Job> ReadJobs(string file)
    {
        List<Job> jobs;
        if (Path.GetExtension(file).Equals(".dbf", StringComparison.OrdinalIgnoreCase))
        {
            var t = DbfTable.Load(file);
            if (t.IndexOf("JOB_CODE") < 0 || t.IndexOf("JOB_DESC") < 0) throw new InvalidDataException("این DBF شناخته‌شده نیست (ستون‌های JOB_CODE و JOB_DESC را ندارد).");
            var mode = TaminFiles.Detect(t);
            jobs = [.. t.Rows.Select(r => new Job { Code = t.Code(r, "JOB_CODE"), Title = t.Text(r, mode, "JOB_DESC") })];
        }
        else
        {
            var raw = File.ReadAllBytes(file);
            string text;
            try { text = new UTF8Encoding(false, true).GetString(raw); }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding(1256).GetString(raw); }
            jobs = [.. text.Split('\n').Select(l => l.Trim('\r', '\uFEFF', ' ').Split([',', '\t', ';'], 2)).Where(p => p.Length == 2)
                .Select(p => new Job { Code = PersianText.Normalize(p[0].Trim('"', ' ')), Title = PersianText.Normalize(p[1].Trim('"', ' ')) })];
        }
        jobs = [.. jobs.Where(j => Regex.IsMatch(j.Code, @"^[0-9A-Za-z]{1,6}$") && j.Title != "").DistinctBy(j => (j.Code, j.Title))];
        return jobs.Count > 0 ? jobs : throw new InvalidDataException("در این فایل هیچ کد شغلی پیدا نشد.");
    }

    private static readonly XNamespace Rs = "urn:schemas-microsoft-com:rowset", Z = "#RowsetSchema", Sx = "uuid:BDC6E3F0-6DA3-11d1-A2A3-00AA00C14882", Dt = "uuid:C2F41010-65B3-11d1-A29F-00AA00C14882";

    private static void ReadXml(string file, LegacyData data)
    {
        using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var rows = XDocument.Load(reader).Descendants(Z + "row").ToList();
        if (rows.Count == 0) throw new InvalidDataException("این XML اطلاعات تکمیلی لیست‌دیسک نیست یا خالی است.");
        foreach (var r in rows)
        {
            string A(string n) => PersianText.Normalize((string?)r.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(n, StringComparison.OrdinalIgnoreCase)));
            var p = new Person
            {
                InsuranceNo = A("risuID"), NationalCode = A("risuNatCode"), FirstName = A("risuFname"), LastName = A("risuLname"), FatherName = A("risuDname"), IdNumber = A("risuIDno"),
                IssuePlace = A("risuIDplc"), BirthDate = Jalali.Parse(A("risuBdate")) ?? "", IsFemale = A("SexCode") is not ("" or "1"), Nationality = A("NationCode") is "" or "1" ? Person.Iranian : Person.Foreign
            };
            if (p.InsuranceNo == "" && p.NationalCode == "") { data.Problems.Add($"«{p.FullName}» شماره بیمه و کد ملی ندارد."); continue; }
            var x = new PersonExtra();
            foreach (var f in PersonExtra.Fields) f.Property.SetValue(x, A(f.Name));
            if (A("photo") is { Length: > 100 } h) x.Photo = Bytes(h);
            data.People.Add(p); data.Extras.Add((p, x));
        }

        static byte[]? Bytes(string s)
        {
            try { return s.All(char.IsAsciiHexDigit) ? Convert.FromHexString(s) : Convert.FromBase64String(s); } catch (FormatException) { return null; }
        }
    }

    /// <summary>Writes Support.xml in the ADO rowset form ListDisk used.</summary>
    public static void WriteXml(string path, IEnumerable<(Person Person, PersonExtra Extra)> people)
    {
        string[] basics = ["risuID", "risuLname", "risuFname", "risuDname", "SexCode", "NationCode", "risuBdate", "risuIDno", "risuIDplc", "risuNatCode"];
        var names = basics.Concat(PersonExtra.Fields.Select(f => f.Name)).Append("photo").ToList();
        XElement Row(Person p, PersonExtra x)
        {
            string[] values = [p.InsuranceNo, p.LastName, p.FirstName, p.FatherName, p.IsFemale ? "2" : "1", p.IsForeign ? "2" : "1", p.BirthDate, p.IdNumber, p.IssuePlace, p.NationalCode,
                .. PersonExtra.Fields.Select(f => (string)f.Property.GetValue(x)!), x.Photo is null ? "" : Convert.ToBase64String(x.Photo)];
            return new(Z + "row", names.Zip(values).Where(v => v.Second != "").Select(v => new XAttribute(v.First, v.Second)));
        }
        var doc = new XDocument(new XElement("xml", new XAttribute(XNamespace.Xmlns + "s", Sx), new XAttribute(XNamespace.Xmlns + "dt", Dt), new XAttribute(XNamespace.Xmlns + "rs", Rs), new XAttribute(XNamespace.Xmlns + "z", Z),
            new XElement(Sx + "Schema", new XAttribute("id", "RowsetSchema"),
                new XElement(Sx + "ElementType", new XAttribute("name", "row"), new XAttribute("content", "eltOnly"),
                    names.Select((n, i) => new XElement(Sx + "AttributeType", new XAttribute("name", n), new XAttribute(Rs + "number", i + 1), new XAttribute(Rs + "nullable", "true"),
                        new XElement(Sx + "datatype", new XAttribute(Dt + "type", "string")))),
                    new XElement(Sx + "extends", new XAttribute("type", "rs:rowbase")))),
            new XElement(Rs + "data", people.Select(p => Row(p.Person, p.Extra)))));
        doc.Save(path);
    }
}
