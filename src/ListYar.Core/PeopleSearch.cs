namespace ListYar.Core;

public enum WorkStatus { Any, Working, Left, Never }
public enum PersonProblem { Any, Incomplete, BadNationalCode, Duplicate }

/// <summary>A person with what is known from the monthly lists, plus prepared text so searching stays instant.</summary>
public sealed class PersonRow
{
    public required Person Person { get; init; }
    public HashSet<long> Workshops { get; } = [];
    public HashSet<long> WorkingIn { get; } = [];
    public string WorkshopName { get; internal set; } = "";
    /// <summary>Year * 100 + month of the latest list, or 0.</summary>
    public int LastPeriod { get; internal set; }
    public long LastWage { get; internal set; }
    public bool IsDuplicate { get; internal set; }
    public bool BadNationalCode => !Person.IsForeign && Person.NationalCode != "" && !Validation.IsNationalCode(Person.NationalCode);
    public string Missing => string.Join("، ", new[]
    {
        (Person.InsuranceNo == "", "شماره بیمه"), (Person.NationalCode == "" && !Person.IsForeign, "کد ملی"), (Person.FirstName == "" || Person.LastName == "", "نام"), (Person.FatherName == "", "نام پدر"),
        (Person.IdNumber == "", "شماره شناسنامه"), (Person.BirthDate == "", "تاریخ تولد"), (Person.JobCode == "", "کد شغل")
    }.Where(x => x.Item1).Select(x => x.Item2));
    public WorkStatus Status => LastPeriod == 0 ? WorkStatus.Never : WorkingIn.Count > 0 ? WorkStatus.Working : WorkStatus.Left;
    public string StatusText => Status switch { WorkStatus.Working => "شاغل", WorkStatus.Left => "ترک کار", _ => "بدون سابقه" };
    public string LastText => LastPeriod == 0 ? "" : $"{Jalali.MonthNames[LastPeriod % 100 - 1]} {LastPeriod / 100}";
    public string Notes => string.Join("  •  ", new[] { IsDuplicate ? "شاید تکراری" : "", BadNationalCode ? "کد ملی نادرست" : "", Missing == "" ? "" : "ندارد: " + Missing }.Where(s => s != ""));

    private string? _text;
    internal string Text => _text ??= PersianText.Normalize($"{Person.FirstName} {Person.LastName} {Person.FirstName}|{Person.FatherName}|{Person.InsuranceNo}|{Person.NationalCode}|{Person.IdNumber}|{Person.IssuePlace}|{Person.JobTitle}|{Person.JobCode}|{WorkshopName}").Replace("آ", "ا");
    internal string Tight => _tight ??= Text.Replace(" ", "");
    private string? _tight;
}

public sealed record PeopleFilter(string Text = "", long WorkshopId = 0, WorkStatus Status = WorkStatus.Any, bool? Female = null, bool? Foreign = null, string Job = "",
    PersonProblem Problem = PersonProblem.Any, int BornFrom = 0, int BornTo = 0, long WageFrom = 0, long WageTo = 0)
{
    public bool IsEmpty => this == new PeopleFilter();
    public List<PersonRow> Apply(IEnumerable<PersonRow> rows)
    {
        // Every word must occur; spaces and آ/ا are ignored so «علی رضا» also finds «علیرضا».
        var words = PersianText.Normalize(Text).Replace("آ", "ا").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. rows.Where(r => Fits(r) && words.All(w => r.Text.Contains(w, StringComparison.OrdinalIgnoreCase) || r.Tight.Contains(w, StringComparison.OrdinalIgnoreCase)))];
    }
    private bool Fits(PersonRow r)
    {
        var p = r.Person;
        var born = p.BirthDate.Length == 8 ? int.Parse(p.BirthDate[..4]) : 0;
        var status = WorkshopId == 0 || r.Status == WorkStatus.Never ? r.Status : r.WorkingIn.Contains(WorkshopId) ? WorkStatus.Working : WorkStatus.Left;
        return (WorkshopId == 0 || r.Workshops.Contains(WorkshopId)) && (Status == WorkStatus.Any || status == Status) && (Female is null || p.IsFemale == Female) && (Foreign is null || p.IsForeign == Foreign)
            && (Job == "" || p.JobTitle == Job) && (BornFrom == 0 || born >= BornFrom) && (BornTo == 0 || (born > 0 && born <= BornTo))
            && (WageFrom == 0 || r.LastWage >= WageFrom) && (WageTo == 0 || (r.LastPeriod > 0 && r.LastWage <= WageTo))
            && Problem switch { PersonProblem.Incomplete => r.Missing != "", PersonProblem.BadNationalCode => r.BadNationalCode, PersonProblem.Duplicate => r.IsDuplicate, _ => true };
    }
}

/// <summary>One person before and after a group edit; keeping both makes preview and undo possible.</summary>
public sealed record PersonChange(Person Before, Person After, string Summary);

public static class PeopleBatch
{
    public static readonly (string Label, Func<Person, string> Get, Action<Person, string> Set)[] TextFields =
    [
        ("نام", p => p.FirstName, (p, v) => p.FirstName = v), ("نام خانوادگی", p => p.LastName, (p, v) => p.LastName = v), ("نام پدر", p => p.FatherName, (p, v) => p.FatherName = v),
        ("محل صدور", p => p.IssuePlace, (p, v) => p.IssuePlace = v), ("ملیت", p => p.Nationality, (p, v) => p.Nationality = v), ("کد شغل", p => p.JobCode, (p, v) => p.JobCode = v), ("شرح شغل", p => p.JobTitle, (p, v) => p.JobTitle = v)
    ];
    private static readonly (string Label, Func<Person, string> Get)[] Shown =
        [.. TextFields.Select(f => (f.Label, f.Get)), ("شماره بیمه", p => p.InsuranceNo), ("کد ملی", p => p.NationalCode), ("شماره شناسنامه", p => p.IdNumber), ("جنسیت", p => p.Gender)];

    /// <summary>Applies an edit to copies and returns only the people it really changes.</summary>
    public static List<PersonChange> Preview(IEnumerable<Person> people, Action<Person> edit)
    {
        var result = new List<PersonChange>();
        foreach (var p in people)
        {
            var after = p.Clone();
            edit(after);
            var diff = Shown.Where(f => f.Get(p) != f.Get(after)).Select(f => $"{f.Label}: «{f.Get(p)}» ← «{f.Get(after)}»").ToList();
            if (diff.Count > 0) result.Add(new(p, after, string.Join("، ", diff)));
        }
        return result;
    }

    /// <summary>Repairs what can be repaired safely: Arabic letters, stray spaces, digits, and national codes that lost their leading zeros in Excel.</summary>
    public static void Clean(Person p)
    {
        foreach (var (_, get, set) in TextFields) set(p, PersianText.Normalize(get(p)));
        if (p.Nationality == "") p.Nationality = Person.Iranian;
        p.IdNumber = PersianText.Normalize(p.IdNumber);
        p.InsuranceNo = Tidy(p.InsuranceNo); p.NationalCode = Tidy(p.NationalCode);
        if (!p.IsForeign && p.NationalCode.Length is 8 or 9 && Validation.IsNationalCode(p.NationalCode.PadLeft(10, '0'))) p.NationalCode = p.NationalCode.PadLeft(10, '0');
        static string Tidy(string s) => PersianText.Normalize(s).Replace("-", "").Replace(" ", "");
    }

    public static void Replace(Person p, string field, string find, string with)
    {
        var f = TextFields.First(x => x.Label == field);
        f.Set(p, PersianText.Normalize(PersianText.Normalize(f.Get(p)).Replace(PersianText.Normalize(find), PersianText.Normalize(with))));
    }
}
