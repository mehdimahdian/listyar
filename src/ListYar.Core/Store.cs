using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;

namespace ListYar.Core;

/// <summary>All application data in one SQLite file.</summary>
public sealed class Store : IDisposable
{
    private readonly SqliteConnection _db;
    private SqliteTransaction? _tx;
    public const int SchemaVersion = 1;
    public string FilePath { get; }

    public Store(string path)
    {
        FilePath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FilePath, ForeignKeys = true, Pooling = false }.ToString());
        _db.Open();
        if (Convert.ToInt32(Scalar("PRAGMA user_version")) > SchemaVersion)
        {
            _db.Dispose();
            throw new InvalidDataException("این فایل با نسخهٔ جدیدتری از برنامه ساخته شده است؛ برنامه را به‌روز کنید.");
        }
        Run("""
            CREATE TABLE IF NOT EXISTS Workshop(Id INTEGER PRIMARY KEY, Code TEXT NOT NULL, ContractRow TEXT NOT NULL, Name TEXT NOT NULL,
              Employer TEXT NOT NULL, Address TEXT NOT NULL, WorkerRate TEXT NOT NULL, EmployerRate TEXT NOT NULL,
              UnemploymentRate TEXT NOT NULL, HardJobRate TEXT NOT NULL, UNIQUE(Code, ContractRow));
            CREATE TABLE IF NOT EXISTS Person(Id INTEGER PRIMARY KEY, InsuranceNo TEXT NOT NULL, NationalCode TEXT NOT NULL,
              FirstName TEXT NOT NULL, LastName TEXT NOT NULL, FatherName TEXT NOT NULL, IdNumber TEXT NOT NULL, IssuePlace TEXT NOT NULL,
              IssueDate TEXT NOT NULL, BirthDate TEXT NOT NULL, IsFemale INTEGER NOT NULL, Nationality TEXT NOT NULL,
              JobCode TEXT NOT NULL, JobTitle TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS MonthlyList(Id INTEGER PRIMARY KEY, WorkshopId INTEGER NOT NULL REFERENCES Workshop(Id) ON DELETE CASCADE,
              Year INTEGER NOT NULL, Month INTEGER NOT NULL, ListNo TEXT NOT NULL, Description TEXT NOT NULL,
              NoUnemployment INTEGER NOT NULL, UNIQUE(WorkshopId, Year, Month, ListNo));
            CREATE TABLE IF NOT EXISTS ListEntry(Id INTEGER PRIMARY KEY, ListId INTEGER NOT NULL REFERENCES MonthlyList(Id) ON DELETE CASCADE,
              PersonId INTEGER NOT NULL REFERENCES Person(Id), Row INTEGER NOT NULL, Days INTEGER NOT NULL, DailyWage INTEGER NOT NULL,
              MonthlyWageOverride INTEGER, Benefits INTEGER NOT NULL, IrregularBenefits INTEGER NOT NULL, NonInsurable INTEGER NOT NULL, StartDate TEXT NOT NULL,
              EndDate TEXT NOT NULL, JobCode TEXT NOT NULL, JobTitle TEXT NOT NULL, UNIQUE(ListId, PersonId));
            CREATE TABLE IF NOT EXISTS Job(Id INTEGER PRIMARY KEY, Code TEXT NOT NULL, Title TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS JobCode ON Job(Code);
            CREATE TABLE IF NOT EXISTS WageRecord(Id INTEGER PRIMARY KEY, PersonId INTEGER NOT NULL REFERENCES Person(Id) ON DELETE CASCADE,
              Year INTEGER NOT NULL, Month INTEGER NOT NULL, DailyWage INTEGER NOT NULL, Benefits INTEGER NOT NULL, UNIQUE(PersonId, Year, Month));
            CREATE INDEX IF NOT EXISTS EntryPerson ON ListEntry(PersonId);
            CREATE TABLE IF NOT EXISTS Setting(Name TEXT PRIMARY KEY, Value TEXT NOT NULL);
            """);
        Run($"CREATE TABLE IF NOT EXISTS PersonExtra(Id INTEGER PRIMARY KEY, PersonId INTEGER NOT NULL UNIQUE REFERENCES Person(Id) ON DELETE CASCADE, Photo BLOB, {string.Join(", ", PersonExtra.Fields.Select(f => f.Property.Name + " TEXT NOT NULL"))})");
        Run($"PRAGMA user_version={SchemaVersion}");
    }

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Columns = new();
    private static PropertyInfo[] ColumnsOf(Type t) => Columns.GetOrAdd(t, x => x.GetProperties()
        .Where(p => p is { CanRead: true, CanWrite: true } && p.Name != nameof(Record.Id) && p.GetCustomAttribute<NotStoredAttribute>() is null).ToArray());

    private SqliteCommand Command(string sql, params object?[] args)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql; c.Transaction = _tx;
        for (var i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        return c;
    }

    private int Run(string sql, params object?[] args) { using var c = Command(sql, args); return c.ExecuteNonQuery(); }
    private object? Scalar(string sql, params object?[] args) { using var c = Command(sql, args); return c.ExecuteScalar(); }

    private List<T> Query<T>(string tail, params object?[] args) where T : Record, new()
    {
        var cols = ColumnsOf(typeof(T));
        using var c = Command($"SELECT Id,{string.Join(',', cols.Select(p => p.Name))} FROM {typeof(T).Name} {tail}", args);
        using var r = c.ExecuteReader();
        var result = new List<T>();
        while (r.Read())
        {
            var x = new T { Id = r.GetInt64(0) };
            for (var i = 0; i < cols.Length; i++)
            {
                if (r.IsDBNull(i + 1)) continue;
                if (cols[i].PropertyType == typeof(byte[])) { cols[i].SetValue(x, r.GetValue(i + 1)); continue; }
                var type = Nullable.GetUnderlyingType(cols[i].PropertyType) ?? cols[i].PropertyType;
                cols[i].SetValue(x, Convert.ChangeType(r.GetValue(i + 1), type, CultureInfo.InvariantCulture));
            }
            result.Add(x);
        }
        return result;
    }

    public void Save<T>(T x) where T : Record
    {
        var cols = ColumnsOf(typeof(T));
        var values = cols.Select(p => p.GetValue(x) is decimal d ? d.ToString(CultureInfo.InvariantCulture) : p.GetValue(x)).ToList();
        if (x.Id == 0)
        {
            Run($"INSERT INTO {typeof(T).Name}({string.Join(',', cols.Select(p => p.Name))}) VALUES({string.Join(',', cols.Select((_, i) => "$" + i))})", [.. values]);
            x.Id = (long)Scalar("SELECT last_insert_rowid()")!;
        }
        else
        {
            values.Add(x.Id);
            Run($"UPDATE {typeof(T).Name} SET {string.Join(',', cols.Select((p, i) => $"{p.Name}=${i}"))} WHERE Id=${cols.Length}", [.. values]);
        }
    }

    public void Delete<T>(T x) where T : Record => Run($"DELETE FROM {typeof(T).Name} WHERE Id=$0", x.Id);

    public void InTransaction(Action work)
    {
        if (_tx is not null) { work(); return; }
        using var tx = _db.BeginTransaction();
        _tx = tx;
        try { work(); tx.Commit(); } finally { _tx = null; }
    }

    public List<Workshop> Workshops() => Query<Workshop>("ORDER BY Name");
    public List<Person> People() => Query<Person>("ORDER BY LastName, FirstName");
    public List<MonthlyList> Lists(long workshopId) => Query<MonthlyList>("WHERE WorkshopId=$0 ORDER BY Year DESC, Month DESC, ListNo", workshopId);
    public bool PersonIsUsed(long id) => Scalar("SELECT 1 FROM ListEntry WHERE PersonId=$0 LIMIT 1", id) is not null;

    public List<ListEntry> Entries(Workshop w, MonthlyList list)
    {
        var people = Query<Person>("WHERE Id IN (SELECT PersonId FROM ListEntry WHERE ListId=$0)", list.Id).ToDictionary(p => p.Id);
        var entries = Query<ListEntry>("WHERE ListId=$0 ORDER BY Row, Id", list.Id);
        foreach (var e in entries) { e.Person = people[e.PersonId]; e.WorkerRate = w.WorkerRate; }
        return entries;
    }

    public void Renumber(IEnumerable<ListEntry> entries) => InTransaction(() =>
    {
        var i = 0;
        foreach (var e in entries) { e.Row = ++i; Save(e); }
    });

    /// <summary>Starts a new month from an earlier one: people who left are dropped, full months stay full, dates that applied once are cleared.</summary>
    public MonthlyList CopyList(Workshop w, MonthlyList source, int year, int month, string listNo)
    {
        var copy = new MonthlyList { WorkshopId = w.Id, Year = year, Month = month, ListNo = listNo, Description = source.Description, NoUnemployment = source.NoUnemployment };
        int oldDays = Jalali.DaysInMonth(source.Year, source.Month), newDays = Jalali.DaysInMonth(year, month);
        InTransaction(() =>
        {
            Save(copy);
            var row = 0;
            foreach (var e in Entries(w, source).Where(e => e.EndDate == ""))
                Save(new ListEntry
                {
                    ListId = copy.Id, PersonId = e.PersonId, Row = ++row, Days = e.Days == oldDays ? newDays : Math.Min(e.Days, newDays),
                    DailyWage = WageFor(e.PersonId, year, month) is { } n && WageFor(e.PersonId, source.Year, source.Month) is var o && (o is null || o.Id != n.Id) ? n.DailyWage : e.DailyWage,
                    Benefits = e.Benefits, NonInsurable = e.NonInsurable, JobCode = e.JobCode, JobTitle = e.JobTitle
                });
        });
        return copy;
    }

    private Person? FindPerson(Person p) =>
        (p.NationalCode != "" ? Query<Person>("WHERE NationalCode=$0 LIMIT 1", p.NationalCode).FirstOrDefault() : null)
        ?? (p.InsuranceNo != "" ? Query<Person>("WHERE InsuranceNo=$0 LIMIT 1", p.InsuranceNo).FirstOrDefault() : null);

    /// <summary>Adds the person, or fills only the blanks of the record already stored for the same national code or insurance number.</summary>
    public Person MergePerson(Person p)
    {
        var old = FindPerson(p);
        if (old is null) { p.Id = 0; Save(p); return p; }
        foreach (var c in ColumnsOf(typeof(Person)).Where(c => c.PropertyType == typeof(string)))
            if ((string)c.GetValue(old)! == "") c.SetValue(old, c.GetValue(p));
        Save(old);
        return old;
    }

    public Workshop MergeWorkshop(Workshop w)
    {
        var old = Query<Workshop>("WHERE Code=$0 AND ContractRow=$1", w.Code, w.ContractRow).FirstOrDefault();
        if (old is not null) return old;
        w.Id = 0; Save(w); return w;
    }

    /// <summary>Stores an imported list. Returns null, changing nothing in lists, when that month and list number already exist.</summary>
    public MonthlyList? AddImported(ImportedList x)
    {
        MonthlyList? result = null;
        InTransaction(() =>
        {
            var w = MergeWorkshop(x.Workshop);
            if (Scalar("SELECT 1 FROM MonthlyList WHERE WorkshopId=$0 AND Year=$1 AND Month=$2 AND ListNo=$3", w.Id, x.List.Year, x.List.Month, x.List.ListNo) is not null) return;
            x.List.WorkshopId = w.Id; x.List.Id = 0;
            Save(x.List);
            var seen = new HashSet<long>();
            foreach (var e in x.Entries)
            {
                e.Person = MergePerson(e.Person.Clone());
                if (!seen.Add(e.Person.Id)) throw new InvalidDataException($"«{e.Person.FullName}» در لیست {x.List.Display} تکراری است.");
                e.Id = 0; e.ListId = x.List.Id; e.PersonId = e.Person.Id;
                Save(e);
            }
            result = x.List;
        });
        return result;
    }

    public List<ListEntry> History(long personId) => Query<ListEntry>("WHERE PersonId=$0", personId);
    public MonthlyList? List(long id) => Query<MonthlyList>("WHERE Id=$0", id).FirstOrDefault();
    public List<WageRecord> Wages(long personId) => Query<WageRecord>("WHERE PersonId=$0 ORDER BY Year DESC, Month DESC", personId);
    public WageRecord? WageFor(long personId, int year, int month) =>
        Query<WageRecord>("WHERE PersonId=$0 AND (Year<$1 OR (Year=$1 AND Month<=$2)) ORDER BY Year DESC, Month DESC LIMIT 1", personId, year, month).FirstOrDefault();
    public void SaveWage(WageRecord w)
    {
        Run("DELETE FROM WageRecord WHERE PersonId=$0 AND Year=$1 AND Month=$2 AND Id<>$3", w.PersonId, w.Year, w.Month, w.Id);
        Save(w);
    }
    public PersonExtra Extra(long personId) => Query<PersonExtra>("WHERE PersonId=$0", personId).FirstOrDefault() ?? new() { PersonId = personId };
    public void SaveExtra(PersonExtra x) { if (!x.IsEmpty) Save(x); else if (x.Id != 0) { Delete(x); x.Id = 0; } }

    /// <summary>Puts a list's rows back exactly as given; used by undo.</summary>
    public void ReplaceEntries(MonthlyList list, IEnumerable<ListEntry> entries) => InTransaction(() =>
    {
        Run("DELETE FROM ListEntry WHERE ListId=$0", list.Id);
        foreach (var e in entries) { e.Id = 0; e.ListId = list.Id; Save(e); }
    });

    /// <summary>The first unused two-digit list number for a month.</summary>
    public string NextListNo(long workshopId, int year, int month)
    {
        var used = Lists(workshopId).Where(l => l.Year == year && l.Month == month).Select(l => l.ListNo).ToHashSet();
        return Enumerable.Range(1, 99).Select(i => i.ToString("00")).First(n => !used.Contains(n));
    }

    public ImportReport Add(LegacyData d, bool replaceLists = false)
    {
        int newLists = 0, skipped = 0, before = People().Count, workshopsBefore = Workshops().Count, jobs = 0;
        InTransaction(() =>
        {
            foreach (var w in d.Workshops) MergeWorkshop(w);
            foreach (var p in d.People) p.Id = MergePerson(p).Id;
            foreach (var (person, wage) in d.Wages) { wage.Id = 0; wage.PersonId = MergePerson(person).Id; if (Wages(wage.PersonId).All(x => (x.Year, x.Month) != (wage.Year, wage.Month))) Save(wage); }
            foreach (var (person, extra) in d.Extras)
            {
                var id = MergePerson(person).Id;
                var old = Extra(id);
                foreach (var f in PersonExtra.Fields) if ((string)f.Property.GetValue(old)! == "") f.Property.SetValue(old, f.Property.GetValue(extra));
                old.Photo ??= extra.Photo;
                SaveExtra(old);
            }
            foreach (var l in d.Lists)
            {
                if (replaceLists)
                    Run("DELETE FROM MonthlyList WHERE Year=$2 AND Month=$3 AND ListNo=$4 AND WorkshopId IN (SELECT Id FROM Workshop WHERE Code=$0 AND ContractRow=$1)",
                        l.Workshop.Code, l.Workshop.ContractRow, l.List.Year, l.List.Month, l.List.ListNo);
                if (AddImported(l) is null) skipped++; else newLists++;
            }
            if (d.Jobs.Count > 0) { ReplaceJobs(d.Jobs); jobs = d.Jobs.Count; }
        });
        return new(Workshops().Count - workshopsBefore, People().Count - before, newLists, skipped, jobs);
    }

    /// <summary>A full month for one person, using the wage on record or else the latest list's.</summary>
    public ListEntry NewEntry(Workshop w, MonthlyList list, Person p, int row)
    {
        var wage = WageFor(p.Id, list.Year, list.Month);
        var previous = wage is null ? Query<ListEntry>("WHERE PersonId=$0 ORDER BY (SELECT Year * 100 + Month FROM MonthlyList WHERE Id = ListId) DESC, Id DESC LIMIT 1", p.Id).FirstOrDefault() : null;
        return new()
        {
            ListId = list.Id, PersonId = p.Id, Person = p, WorkerRate = w.WorkerRate, Row = row, Days = Jalali.DaysInMonth(list.Year, list.Month),
            DailyWage = wage?.DailyWage ?? previous?.DailyWage ?? 0, Benefits = wage?.Benefits ?? previous?.Benefits ?? 0, JobCode = p.JobCode, JobTitle = p.JobTitle
        };
    }

    /// <summary>Everyone, with where and when they last worked.</summary>
    public List<PersonRow> PersonRows()
    {
        var workshops = Workshops().ToDictionary(w => w.Id, w => w.Name);
        var rows = People().Select(p => new PersonRow { Person = p }).ToList();
        var byId = rows.ToDictionary(r => r.Person.Id);
        var newest = new Dictionary<long, int>();
        using var c = _db.CreateCommand();
        // Newest first, so the first line seen for a person is their latest work.
        c.CommandText = "SELECT e.PersonId, l.WorkshopId, l.Year * 100 + l.Month, e.DailyWage, e.EndDate FROM ListEntry e JOIN MonthlyList l ON l.Id = e.ListId ORDER BY 3 DESC, e.Id DESC";
        using (var r = c.ExecuteReader())
            while (r.Read())
            {
                if (!byId.TryGetValue(r.GetInt64(0), out var row)) continue;
                long workshop = r.GetInt64(1); var period = r.GetInt32(2);
                newest.TryAdd(workshop, period);
                if (row.LastPeriod == 0) { row.LastPeriod = period; row.LastWage = r.GetInt64(3); row.WorkshopName = workshops.GetValueOrDefault(workshop, ""); }
                row.Workshops.Add(workshop);
                if (period == newest[workshop] && r.GetString(4) == "") row.WorkingIn.Add(workshop);
            }
        void Mark(Func<Person, string> key)
        {
            foreach (var g in rows.Where(r => key(r.Person) != "").GroupBy(r => key(r.Person)).Where(g => g.Count() > 1)) foreach (var r in g) r.IsDuplicate = true;
        }
        Mark(p => p.InsuranceNo); Mark(p => p.NationalCode);
        Mark(p => p.FirstName == "" || p.LastName == "" || p.FatherName == "" ? "" : PersianText.Normalize($"{p.FirstName}{p.LastName}|{p.FatherName}|{p.BirthDate}").Replace(" ", ""));
        return rows;
    }

    /// <summary>Joins a second record of the same person into <paramref name="keep"/>, moving the whole history.</summary>
    public void JoinPeople(Person keep, Person other)
    {
        if (keep.Id == other.Id) return;
        if (Scalar("SELECT 1 FROM ListEntry a JOIN ListEntry b ON a.ListId = b.ListId WHERE a.PersonId = $0 AND b.PersonId = $1 LIMIT 1", keep.Id, other.Id) is not null)
            throw new InvalidOperationException("این دو ردیف در یک لیست ماهانه با هم آمده‌اند، پس یکی کردنشان ممکن نیست. اول یکی را از آن لیست حذف کنید.");
        InTransaction(() =>
        {
            Run("UPDATE ListEntry SET PersonId = $0 WHERE PersonId = $1", keep.Id, other.Id);
            foreach (var w in Wages(other.Id))
                if (Wages(keep.Id).Any(k => (k.Year, k.Month) == (w.Year, w.Month))) Delete(w); else { w.PersonId = keep.Id; Save(w); }
            var extra = Extra(other.Id);
            if (extra.Id != 0) { if (Extra(keep.Id).Id == 0) { extra.PersonId = keep.Id; Save(extra); } else Delete(extra); }
            foreach (var p in typeof(Person).GetProperties().Where(p => p.PropertyType == typeof(string) && p.CanWrite))
                if ((string)p.GetValue(keep)! == "") p.SetValue(keep, p.GetValue(other));
            Delete(other); Save(keep);
        });
    }

    public int JobCount() => Convert.ToInt32(Scalar("SELECT COUNT(*) FROM Job"));
    public List<Job> FindJobs(string text, int limit = 200)
    {
        var s = PersianText.Normalize(text).Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return Query<Job>("WHERE Code LIKE $0 || '%' ESCAPE '\\' OR Title LIKE '%' || $0 || '%' ESCAPE '\\' ORDER BY length(Title), Title LIMIT $1", s, limit);
    }
    public void ReplaceJobs(IEnumerable<Job> jobs) => InTransaction(() =>
    {
        Run("DELETE FROM Job");
        using var c = Command("INSERT INTO Job(Code,Title) VALUES($0,$1)", "", "");
        c.Prepare();
        foreach (var j in jobs) { c.Parameters[0].Value = j.Code; c.Parameters[1].Value = PersianText.Normalize(j.Title); c.ExecuteNonQuery(); }
    });

    public string Setting(string name, string fallback = "") => Scalar("SELECT Value FROM Setting WHERE Name=$0", name) as string ?? fallback;
    public void SetSetting(string name, string value) =>
        Run("INSERT INTO Setting VALUES($0,$1) ON CONFLICT(Name) DO UPDATE SET Value=excluded.Value", name, value);

    public ExportOptions ExportOptions
    {
        get => new(Enum.TryParse<TextMode>(Setting("text"), out var t) ? t : default, Enum.TryParse<WidthMode>(Setting("widths"), out var w) ? w : default, Setting("astext") == "1");
        set { SetSetting("text", value.Text.ToString()); SetSetting("widths", value.Widths.ToString()); SetSetting("astext", value.AsText ? "1" : "0"); }
    }

    /// <summary>Writes a complete, compacted copy of the database, and only keeps it if it can be read back.</summary>
    public void Backup(string path)
    {
        if (Path.GetFullPath(path).Equals(FilePath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("مسیر پشتیبان نمی‌تواند خود فایل برنامه باشد.");
        var temp = path + ".tmp";
        File.Delete(temp);
        try
        {
            Run("VACUUM INTO $0", temp);
            if (BackupInfo.Read(temp) is null) throw new IOException("فایل پشتیبان نوشته شد اما قابل خواندن نیست.");
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    public void Dispose() => _db.Dispose();
}

public sealed record ImportReport(int Workshops, int People, int Lists, int SkippedLists, int Jobs);
