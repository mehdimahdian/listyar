using ListYar.Core;

namespace ListYar.Tests;

public class IranSystemTests
{
    // Reference bytes come from emulating win2ira in ListDisk 2.7's Conv.dll.
    [Theory]
    [InlineData("مرد", "A2A4F5")]
    [InlineData("زن", "F6A5")]
    [InlineData("ایرانی", "FCF790A4FE90")]
    [InlineData("محمد", "A2F59FF5")]
    [InlineData("علي", "FCF3E4")]
    [InlineData("كريمي", "FCF5FEA4EE")]
    [InlineData("لاله", "F9F3F2")]
    [InlineData("سلام", "F4F2A8")]
    [InlineData("مسئول", "F1F88EA8F5")]
    [InlineData("آقا", "91EC8D")]
    [InlineData("طاهره", "F9A4FB91AF")]
    [InlineData("عظیم", "F4FEE0E4")]
    [InlineData("شعبه", "F993E3AA")]
    [InlineData("باغ", "E59193")]
    [InlineData("ABC", "434241")]
    [InlineData("(تهران)", "29F690A4FA9728")]
    [InlineData("خانه - 5", "202D20F9F791A185")]
    public void MatchesListDisk(string text, string hex) => Assert.Equal(hex, Convert.ToHexString(IranSystem.Encode(text)));

    [Fact]
    public void DigitRunsKeepOrder() => Assert.Equal([0x81, 0x82, 0x83], IranSystem.Encode("۱۲۳"));

    [Theory]
    [InlineData("خیابان 12 پلاک 345")]
    [InlineData("کریمی")]
    [InlineData("گل پژوه چی")]
    [InlineData("شرکت ABC تهران، طبقه 3")]
    [InlineData("شیء بالا لایق غلام")]
    public void RoundTrips(string text) => Assert.Equal(text, IranSystem.Decode(IranSystem.Encode(text)));

    [Fact]
    public void KafAndWawHamzaAreNotGarbledAsListDiskDoes()
    {
        Assert.Equal(IranSystem.Encode("كريمي"), IranSystem.Encode("کریمی"));
        Assert.Equal("موذن", IranSystem.Decode(IranSystem.Encode("مؤذن")));
    }
}

public class RuleTests
{
    [Theory]
    [InlineData("0013542419", true)]
    [InlineData("0013542418", false)]
    [InlineData("1111111111", false)]
    [InlineData("123", false)]
    [InlineData("", false)]
    public void NationalCode(string code, bool ok) => Assert.Equal(ok, Validation.IsNationalCode(code));

    [Theory]
    [InlineData("1405/7/1", "14050701")]
    [InlineData("۱۴۰۵/۰۷/۰۱", "14050701")]
    [InlineData("13920701", "13920701")]
    [InlineData("65/1/31", "13650131")]
    [InlineData("1405/7/31", null)]
    [InlineData("1405/13/1", null)]
    [InlineData("", null)]
    public void Dates(string text, string? expected) => Assert.Equal(expected, Jalali.Parse(text));

    [Fact]
    public void LeapEsfand()
    {
        Assert.Equal(30, Jalali.DaysInMonth(1403, 12));
        Assert.Equal(29, Jalali.DaysInMonth(1404, 12));
    }

    [Theory]
    [InlineData(92, 1392)] [InlineData(0, 1400)] [InlineData(5, 1405)] [InlineData(1405, 1405)]
    public void TwoDigitYears(int yy, int year) => Assert.Equal(year, Jalali.ExpandYear(yy));

    [Fact]
    public void Premiums()
    {
        var e = new ListEntry { Days = 30, DailyWage = 1_000_001, Benefits = 500_000, NonInsurable = 100_000 };
        Assert.Equal(30_000_030, e.MonthlyWage);
        Assert.Equal(30_500_030, e.Insurable);
        Assert.Equal(30_600_030, e.Total);
        Assert.Equal(2_135_002, e.WorkerPremium);
        var t = ListTotals.Of(new Workshop(), new MonthlyList { Month = 1 }, [e]);
        Assert.Equal((6_100_006, 915_001), (t.EmployerPremium, t.UnemploymentPremium));
    }

    [Fact]
    public void ReportsRealMistakes()
    {
        var (w, l, e) = Sample.List();
        Assert.DoesNotContain(Validation.Check(w, l, e, new()), i => i.IsError);
        e[0].Days = 31;
        e[1].Person.NationalCode = e[0].Person.NationalCode;
        e[1].Person.InsuranceNo = "1234567890";
        var errors = Validation.Check(w, l, e, new()).Where(i => i.IsError).ToList();
        Assert.Contains(errors, i => i.Message.Contains("روزهای کارکرد"));
        Assert.Contains(errors, i => i.Message.Contains("تکراری"));
        Assert.Contains(errors, i => i.Message.Contains("10 رقمی"));
        Assert.DoesNotContain(Validation.Check(w, l, e, new(Widths: WidthMode.Document1392)), i => i.Message.Contains("10 رقمی"));
    }
}

internal static class Sample
{
    public static (Workshop, MonthlyList, List<ListEntry>) List()
    {
        var w = new Workshop { Code = "0123456789", Name = "کارگاه نمونه", Employer = "شرکت آزمون", Address = "تهران پلاک 12" };
        var l = new MonthlyList { Year = 1405, Month = 9, ListNo = "01", Description = "لیست اصلی" };
        var a = new Person { InsuranceNo = "12345678", NationalCode = "0013542419", FirstName = "نمونه", LastName = "آزمایشی", FatherName = "الف", IdNumber = "1", IssuePlace = "تهران", BirthDate = "13650101", JobCode = "000001", JobTitle = "کارگر" };
        var b = new Person { InsuranceNo = "87654321", NationalCode = "0000000019", FirstName = "فرضی", LastName = "گلکار", FatherName = "ب", IdNumber = "2", IssuePlace = "شیراز", BirthDate = "13700230", IsFemale = true, JobCode = "000002", JobTitle = "منشی" };
        return (w, l, [
            new() { Person = a, Row = 1, Days = 30, DailyWage = 5_000_000, Benefits = 9_000_000, NonInsurable = 1_000_000, JobCode = a.JobCode, JobTitle = a.JobTitle },
            new() { Person = b, Row = 2, Days = 15, DailyWage = 6_000_000, StartDate = "14050916", JobCode = b.JobCode, JobTitle = b.JobTitle }]);
    }
}

public sealed class FileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("listyar").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    private string P(string n) => Path.Combine(_dir, n);

    [Fact]
    public void LayoutMatchesListDiskTemplates()
    {
        Assert.Equal((23, 286), (TaminFiles.WorkshopLayout(0).Length, TaminFiles.WorkshopLayout(0).Sum(f => f.Length)));
        Assert.Equal((27, 446), (TaminFiles.WorkersLayout(0).Length, TaminFiles.WorkersLayout(0).Sum(f => f.Length)));
    }

    [Theory]
    [InlineData(TextMode.IranSystem, WidthMode.ListDisk)]
    [InlineData(TextMode.IranSystem, WidthMode.Document1392)]
    [InlineData(TextMode.Windows1256, WidthMode.ListDisk)]
    [InlineData(TextMode.IranSystem, WidthMode.ListDisk, true)]
    [InlineData(TextMode.Windows1256, WidthMode.Document1392, true)]
    public void ExportThenImport(TextMode text, WidthMode widths, bool asText = false)
    {
        var (w, l, e) = Sample.List();
        TaminFiles.Export(_dir, w, l, e, new(text, widths, asText), 3);
        Assert.Equal(2, Directory.GetFiles(_dir).Length);
        var x = TaminFiles.ImportFile(Assert.Single(TaminFiles.FindPairs(_dir)));
        Assert.Equal((w.Code, w.Name, w.Address, w.ContractRow), (x.Workshop.Code, x.Workshop.Name, x.Workshop.Address, x.Workshop.ContractRow));
        Assert.Equal((1405, 9, "01", "لیست اصلی"), (x.List.Year, x.List.Month, x.List.ListNo, x.List.Description));
        Assert.Equal(e.Select(Key), x.Entries.Select(Key));
        static string Key(ListEntry i) => $"{i.Person.InsuranceNo}|{i.Person.NationalCode}|{i.Person.FirstName}|{i.Person.LastName}|{i.Person.FatherName}|{i.Person.IssuePlace}|{i.Person.BirthDate}|{i.Person.Gender}|{i.Person.Nationality}|{i.JobTitle}|{i.StartDate}|{i.Days}|{i.DailyWage}|{i.MonthlyWage}|{i.Insurable}|{i.Total}|{i.WorkerPremium}";
    }

    [Fact]
    public void FileHasDbase3Shape()
    {
        var (w, l, e) = Sample.List();
        TaminFiles.Export(_dir, w, l, e, new());
        var b = File.ReadAllBytes(P(TaminFiles.WorkersFile));
        Assert.Equal((3, 2, 897, 447), (b[0], BitConverter.ToInt32(b, 4), BitConverter.ToUInt16(b, 8), BitConverter.ToUInt16(b, 10)));
        Assert.Equal(897 + 2 * 447 + 1, b.Length);
        Assert.Equal(0x1A, b[^1]);
    }

    [Fact]
    public void TooLongValueIsRefusedAndLeavesNothingBehind()
    {
        var (w, l, e) = Sample.List();
        w.Name = new string('ب', 31);
        Assert.Throws<InvalidDataException>(() => TaminFiles.Export(_dir, w, l, e, new()));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void TruncatedDbfIsRejected()
    {
        var (w, l, e) = Sample.List();
        TaminFiles.Export(_dir, w, l, e, new());
        var p = P(TaminFiles.WorkersFile);
        File.WriteAllBytes(p, File.ReadAllBytes(p)[..1000]);
        Assert.Throws<InvalidDataException>(() => DbfTable.Load(p));
    }

    [Fact]
    public void ExcelRoundTrip()
    {
        var (_, _, e) = Sample.List();
        e[0].MonthlyWage = 151_000_000;
        Excel.Export(P("a.xlsx"), "آذر 1405", e);
        var x = Excel.Import(P("a.xlsx"));
        Assert.Equal(e.Select(i => (i.Person.NationalCode, i.Person.FullName, i.Days, i.MonthlyWage, i.Total, i.StartDate)),
            x.Select(i => (i.Person.NationalCode, i.Person.FullName, i.Days, i.MonthlyWage, i.Total, i.StartDate)));
    }

    [Fact]
    public void StoreKeepsListsAndCopiesMonth()
    {
        using var s = new Store(P("t.db"));
        var (w, l, e) = Sample.List();
        w.WorkerRate = 7.5m;
        e[1].EndDate = "14050930";
        Assert.NotNull(s.AddImported(new(w, l, e)));
        var (w2, l2, e2) = Sample.List();
        Assert.Null(s.AddImported(new(w2, l2, e2)));
        Assert.Equal(2, s.People().Count);

        w = s.Workshops().Single();
        Assert.Equal(7.5m, w.WorkerRate);
        var list = s.Lists(w.Id).Single();
        var copy = s.CopyList(w, list, 1406, 1, "01");
        var c = Assert.Single(s.Entries(w, copy));
        Assert.Equal((31, 5_000_000), (c.Days, c.DailyWage));
        Assert.Equal(2, s.Entries(w, list).Count);

        s.Backup(P("b.db"));
        Assert.True(BackupInfo.Read(P("b.db")) is { Lists: 2, People: 2 });
        File.WriteAllText(P("no.db"), "not a database, just some text");
        Assert.Null(BackupInfo.Read(P("no.db")));
        s.Delete(list);
        Assert.Single(s.Lists(w.Id));
    }

    [Fact]
    public void FailedImportRollsBack()
    {
        using var s = new Store(P("t.db"));
        var (w, l, e) = Sample.List();
        e.Add(e[0]);
        Assert.Throws<InvalidDataException>(() => s.AddImported(new(w, l, e)));
        Assert.Empty(s.Workshops()); Assert.Empty(s.People());
    }

    [Fact]
    public void JobSearchTreatsWildcardsLiterally()
    {
        using var s = new Store(P("t.db"));
        s.ReplaceJobs([new() { Code = "001", Title = "کارگر ساده" }, new() { Code = "002", Title = "منشی" }]);
        Assert.Equal("001", Assert.Single(s.FindJobs("كارگر")).Code);
        Assert.Empty(s.FindJobs("%"));
    }
}
