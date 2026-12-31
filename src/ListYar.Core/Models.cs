using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ListYar.Core;

public abstract class Record : INotifyPropertyChanged
{
    public long Id { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void ClearListeners() => PropertyChanged = null;
    protected void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; Changed(name); return true;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class NotStoredAttribute : Attribute;

public sealed class Workshop : Record
{
    public string Code { get; set; } = "";
    public string ContractRow { get; set; } = "000";
    public string Name { get; set; } = "";
    public string Employer { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal WorkerRate { get; set; } = 7;
    public decimal EmployerRate { get; set; } = 20;
    public decimal UnemploymentRate { get; set; } = 3;
    public decimal HardJobRate { get; set; }
    [NotStored] public string Display => $"{Name} ({Code}{(ContractRow is "" or "000" ? "" : " - " + ContractRow)})";
}

public sealed class Person : Record
{
    public string InsuranceNo { get; set; } = "";
    public string NationalCode { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string IdNumber { get; set; } = "";
    public string IssuePlace { get; set; } = "";
    public string IssueDate { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public bool IsFemale { get; set; }
    public string Nationality { get; set; } = Iranian;
    public string JobCode { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public const string Iranian = "ایرانی", Foreign = "غیرایرانی";
    public Person Clone() => (Person)MemberwiseClone();
    [NotStored] public string FullName => $"{LastName} {FirstName}".Trim();
    [NotStored] public string Gender => IsFemale ? "زن" : "مرد";
    [NotStored] public bool IsForeign => PersianText.Normalize(Nationality) is not ("" or Iranian);
}

public sealed class MonthlyList : Record
{
    public long WorkshopId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public string ListNo { get; set; } = "01";
    public string Description { get; set; } = "";
    /// <summary>For lists such as "غیر مشمول بیمه بیکاری", where no unemployment premium applies.</summary>
    public bool NoUnemployment { get; set; }
    [NotStored] public string MonthName => Jalali.MonthNames[Month - 1];
    [NotStored] public string Display => $"{Jalali.MonthNames[Month - 1]} {Year} - لیست {ListNo}";
}

/// <summary>One person's work in one monthly list. Amounts are whole rials.</summary>
public sealed class ListEntry : Record
{
    private int _days; private long _daily, _benefits, _irregular, _other; private long? _monthly;
    private string _start = "", _end = "", _jobCode = "", _jobTitle = "";
    public long ListId { get; set; }
    public long PersonId { get; set; }
    public int Row { get; set; }
    public int Days { get => _days; set { if (Set(ref _days, value)) Recalc(); } }
    public long DailyWage { get => _daily; set { if (Set(ref _daily, value)) Recalc(); } }
    /// <summary>Set only when the monthly wage is not simply days x daily wage.</summary>
    public long? MonthlyWageOverride { get => _monthly; set { if (Set(ref _monthly, value)) Recalc(); } }
    public long Benefits { get => _benefits; set { if (Set(ref _benefits, value)) Recalc(); } }
    /// <summary>Insurable benefits that are not paid every month; ListDisk keeps them apart but exports the sum.</summary>
    public long IrregularBenefits { get => _irregular; set { if (Set(ref _irregular, value)) Recalc(); } }
    public long NonInsurable { get => _other; set { if (Set(ref _other, value)) Recalc(); } }
    public string StartDate { get => _start; set => Set(ref _start, Jalali.Parse(value) ?? PersianText.Normalize(value)); }
    public string EndDate { get => _end; set => Set(ref _end, Jalali.Parse(value) ?? PersianText.Normalize(value)); }
    public string JobCode { get => _jobCode; set => Set(ref _jobCode, value); }
    public string JobTitle { get => _jobTitle; set => Set(ref _jobTitle, value); }

    [NotStored] public Person Person { get; set; } = new();
    [NotStored] public decimal WorkerRate { get; set; } = 7;
    [NotStored]
    public long MonthlyWage
    {
        get => _monthly ?? _daily * _days;
        set => MonthlyWageOverride = value == _daily * _days ? null : value;
    }
    [NotStored] public long AllBenefits => Benefits + IrregularBenefits;
    [NotStored] public long Insurable => MonthlyWage + AllBenefits;
    [NotStored] public long Total => Insurable + NonInsurable;
    /// <summary>Job codes containing a letter are the hard and hazardous ones.</summary>
    [NotStored] public bool IsHardJob => JobCode.Any(char.IsAsciiLetter);
    [NotStored] public string StartText { get => Jalali.Display(StartDate); set { StartDate = value; Changed(); } }
    [NotStored] public string EndText { get => Jalali.Display(EndDate); set { EndDate = value; Changed(); } }
    [NotStored] public long WorkerPremium => Money.Percent(Insurable, WorkerRate);

    public ListEntry Clone() => (ListEntry)MemberwiseCloneWithoutListeners();
    private object MemberwiseCloneWithoutListeners() { var c = (ListEntry)MemberwiseClone(); c.ClearListeners(); return c; }

    private void Recalc()
    {
        Changed(nameof(MonthlyWage)); Changed(nameof(AllBenefits)); Changed(nameof(Insurable)); Changed(nameof(Total)); Changed(nameof(WorkerPremium));
    }
}

public sealed class Job : Record
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
}

/// <summary>A person's daily wage from a given month on; the newest one not after a list's month is used in that list.</summary>
public sealed class WageRecord : Record
{
    public long PersonId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public long DailyWage { get; set; }
    public long Benefits { get; set; }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class XmlNameAttribute(string name, string label) : Attribute { public string Name => name; public string Label => label; }

/// <summary>ListDisk's "supplementary identity information", written to Support.xml.</summary>
public sealed class PersonExtra : Record
{
    public long PersonId { get; set; }
    [XmlName("risuSerial1", "سری شناسنامه")] public string Serial1 { get; set; } = "";
    [XmlName("risuSerial2", "مسلسل شناسنامه")] public string Serial2 { get; set; } = "";
    [XmlName("risuIDcode", "کد شهر محل صدور")] public string IssueCityCode { get; set; } = "";
    [XmlName("BirthCityCode", "کد شهر محل تولد")] public string BirthCityCode { get; set; } = "";
    [XmlName("bornCountry", "کد کشور محل تولد")] public string BirthCountry { get; set; } = "";
    [XmlName("risuADRS", "نشانی محل سکونت")] public string HomeAddress { get; set; } = "";
    [XmlName("risuADRSpost", "کد پستی")] public string PostalCode { get; set; } = "";
    [XmlName("telCODE", "پیش‌شماره شهر")] public string AreaCode { get; set; } = "";
    [XmlName("risuADRStel", "تلفن منزل")] public string HomePhone { get; set; } = "";
    [XmlName("CellPhoneNO", "تلفن همراه")] public string Mobile { get; set; } = "";
    [XmlName("emailADRS", "نشانی الکترونیکی")] public string Email { get; set; } = "";
    [XmlName("Language1", "زبان گویش")] public string Language { get; set; } = "";
    [XmlName("otherLANG", "زبان‌های دیگر")] public string OtherLanguages { get; set; } = "";
    [XmlName("AmountStudy", "کد تحصیلات")] public string EducationCode { get; set; } = "";
    [XmlName("FieldStudy", "کد رشته تحصیلی")] public string FieldOfStudyCode { get; set; } = "";
    [XmlName("CFFname1", "آشنای ۱: نام")] public string Contact1FirstName { get; set; } = "";
    [XmlName("CFLname1", "آشنای ۱: نام خانوادگی")] public string Contact1LastName { get; set; } = "";
    [XmlName("CFcell1", "آشنای ۱: همراه")] public string Contact1Mobile { get; set; } = "";
    [XmlName("CFcityCode1", "آشنای ۱: کد شهر")] public string Contact1AreaCode { get; set; } = "";
    [XmlName("CFtel1", "آشنای ۱: تلفن")] public string Contact1Phone { get; set; } = "";
    [XmlName("CFadrs1", "آشنای ۱: نشانی")] public string Contact1Address { get; set; } = "";
    [XmlName("CFFname2", "آشنای ۲: نام")] public string Contact2FirstName { get; set; } = "";
    [XmlName("CFLname2", "آشنای ۲: نام خانوادگی")] public string Contact2LastName { get; set; } = "";
    [XmlName("CFcell2", "آشنای ۲: همراه")] public string Contact2Mobile { get; set; } = "";
    [XmlName("CFcityCode2", "آشنای ۲: کد شهر")] public string Contact2AreaCode { get; set; } = "";
    [XmlName("CFtel2", "آشنای ۲: تلفن")] public string Contact2Phone { get; set; } = "";
    [XmlName("CFadrs2", "آشنای ۲: نشانی")] public string Contact2Address { get; set; } = "";
    public byte[]? Photo { get; set; }

    public static readonly (System.Reflection.PropertyInfo Property, string Name, string Label)[] Fields =
        [.. typeof(PersonExtra).GetProperties().Select(p => (p, (XmlNameAttribute?)Attribute.GetCustomAttribute(p, typeof(XmlNameAttribute))))
            .Where(x => x.Item2 is not null).Select(x => (x.p, x.Item2!.Name, x.Item2.Label))];
    [NotStored] public bool IsEmpty => Photo is null && Fields.All(f => (string)f.Property.GetValue(this)! == "");
}

public static class Money
{
    public static long Percent(long amount, decimal rate) => (long)Math.Round(amount * rate / 100m, MidpointRounding.AwayFromZero);
}

public sealed record ListTotals(int People, int Women, int Days, long DailyWage, long MonthlyWage, long Benefits, long Insurable, long Total,
    long WorkerPremium, long EmployerPremium, long UnemploymentPremium, long HardJobPremium)
{
    public int Men => People - Women;
    public long Payable => WorkerPremium + EmployerPremium + UnemploymentPremium + HardJobPremium;

    public static ListTotals Of(Workshop w, MonthlyList l, IReadOnlyCollection<ListEntry> e)
    {
        var insurable = e.Sum(x => x.Insurable);
        return new(e.Count, e.Count(x => x.Person.IsFemale), e.Sum(x => x.Days), e.Sum(x => x.DailyWage), e.Sum(x => x.MonthlyWage),
            e.Sum(x => x.AllBenefits), insurable, e.Sum(x => x.Total), e.Sum(x => x.WorkerPremium), Money.Percent(insurable, w.EmployerRate),
            l.NoUnemployment ? 0 : Money.Percent(insurable, w.UnemploymentRate),
            Money.Percent(e.Where(x => x.IsHardJob).Sum(x => x.Insurable), w.HardJobRate));
    }
}
