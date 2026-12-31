using System.Runtime.Versioning;
using System.Text;
using ListYar.Core;

namespace ListYar.Tests;

[SupportedOSPlatform("windows")]
public sealed class OldDataTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("listyar").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    private string P(string n) => Path.Combine(_dir, n);

    private void Fox(string name, string spec, params string[][] rows)
    {
        var t = new DbfTable([.. spec.Split(' ').Select(s => { var p = s.Split(':'); return new DbfField(p[0], p[1][0], int.Parse(p[1][1..])); })]);
        foreach (var r in rows) t.Rows.Add([.. r.Select(c => c.Any(x => x > 127) ? IranSystem.Encode(c) : Encoding.ASCII.GetBytes(c))]);
        t.Save(P(name), new DateTime(2003, 1, 1));
    }

    [Fact]
    public void StoreEditionBringsTheOrdinaryEditionsDataOnce()
    {
        string from = P("local"), to = P("profile");
        Assert.False(Backups.CarryOver(from, to, "listyar.db"));
        Directory.CreateDirectory(from);
        using (var db = new Store(Path.Combine(from, "listyar.db")))
        {
            db.Save(new Workshop { Code = "0123456789", Name = "کارگاه نمونه", Employer = "شرکت" });
            new Backups(Path.Combine(from, "Backups"), () => "").Create(db, "hand", out _);
            // Still open on purpose: changes not yet merged into the main file must come along too.
            Assert.True(Backups.CarryOver(from, to, "listyar.db"));
        }
        using (var db = new Store(Path.Combine(to, "listyar.db"))) Assert.Equal("کارگاه نمونه", Assert.Single(db.Workshops()).Name);
        Assert.Single(Directory.GetFiles(Path.Combine(to, "Backups")));
        Assert.True(File.Exists(Path.Combine(from, "listyar.db")));
        Assert.False(Backups.CarryOver(from, to, "listyar.db"));
    }

    [Fact]
    public void ReadsTheDosVersionsFiveTables()
    {
        Fox("KAR_SPEC.DBF", "KAR_CODE:C10 KAR_NAME1:C30 KAR_MANG:C30 KAR_ADRS:C40", ["0123456789", "کارگاه نمونه", "شرکت آزمون", "تهران پلاک 12"]);
        Fox("BIM_SPEC.DBF", "PER_BIM:C8 PER_FNAME:C15 PER_LNAME:C22 PER_DNAME:C15 PER_BDATE:C6 PER_SEX:C1 PER_NAT:C1 PER_JOB:C30 PER_JOBCODE:C6",
            ["12345678", "نمونه", "آزمایشی", "الف", "650101", "1", "1", "کارگر", "000001"], ["87654321", "فرضی", "گلکار", "ب", "", "2", "1", "منشی", ""]);
        Fox("BIM_WAGE.DBF", "PER_BIM:C8 PER_YY:C2 PER_MM:C2 PER_WAGE:N10 PER_RMAZ:N10", ["12345678", "81", "01", "50000", "1000"]);
        Fox("KAR_MON.DBF", "MON_KAR:C10 MON_PYM:C3 MON_YY:C2 MON_MM:C2 MON_SEQ:C2 MON_TMASH:N12 MON_BIMB:N12", ["0123456789", "", "81", "02", "01", "100", "3"]);
        Fox("KAR_WORK.DBF", "WOR_KAR:C10 WOR_PYM:C3 WOR_YY:C2 WOR_MM:C2 WOR_BIM:C8 WOR_SEQ:C2 WOR_DAYS:N2 WOR_WAGE:N10 WOR_TOTW:N12 WOR_RMAZ:N12 WOR_TOTE:N12 WOR_TOTM:N12 WOR_TOTH:N12 WOR_SDATE:C6",
            ["0123456789", "", "81", "02", "12345678", "01", "31", "50000", "1550000", "1000", "200", "1551200", "1551500", "810201"],
            ["0123456789", "", "81", "02", "99999999", "01", "31", "50000", "1550000", "0", "0", "1550000", "1550000", ""]);

        var d = OldData.Read(_dir);
        Assert.Equal(("کارگاه نمونه", "تهران پلاک 12"), (d.Workshops.Single().Name, d.Workshops.Single().Address));
        Assert.Equal(["آزمایشی", "گلکار"], d.People.Select(p => p.LastName));
        Assert.Equal(("13650101", false, true), (d.People[0].BirthDate, d.People[0].IsFemale, d.People[1].IsFemale));
        var list = d.Lists.Single();
        Assert.Equal((1381, 2), (list.List.Year, list.List.Month));
        var e = list.Entries.Single();
        Assert.Equal((1551200L, 1551500L, "13810201", "کارگر"), (e.Insurable, e.Total, e.StartDate, e.JobTitle));
        Assert.Contains(d.Problems, p => p.Contains("99999999"));

        using var s = new Store(P("t.db"));
        Assert.Equal(new ImportReport(1, 2, 1, 0, 0), s.Add(d));
        Assert.Equal(50000, s.WageFor(s.People().First(p => p.InsuranceNo == "12345678").Id, 1381, 5)!.DailyWage);
        Assert.Equal(new ImportReport(0, 0, 0, 1, 0), s.Add(OldData.Read(_dir)));
        Assert.Equal(new ImportReport(0, 0, 1, 0, 0), s.Add(OldData.Read(_dir), replaceLists: true));
    }

    [Fact]
    public void SupportXmlRoundTrips()
    {
        var (_, _, e) = Sample.List();
        var x = new PersonExtra { HomeAddress = "تهران، خیابان <آزادی> & \"یک\"", Mobile = "09120000000", Photo = [0xFF, 0xD8, 0xFF, .. new byte[200]] };
        OldData.WriteXml(P("Support.xml"), [(e[1].Person, x)]);
        var d = OldData.Read(P("Support.xml"));
        var (p, y) = d.Extras.Single();
        Assert.Equal((e[1].Person.NationalCode, e[1].Person.LastName, true), (p.NationalCode, p.LastName, p.IsFemale));
        Assert.Equal((x.HomeAddress, x.Mobile), (y.HomeAddress, y.Mobile));
        Assert.Equal(x.Photo, y.Photo);
    }

    [Fact]
    public void ReadsJobTables()
    {
        File.WriteAllText(P("tab_job.txt"), "000001,کارگر ساده\r\n02A032,جوشکار\r\nbad line\r\n");
        Assert.Equal(["000001", "02A032"], OldData.Read(P("tab_job.txt")).Jobs.Select(j => j.Code));
    }

    [Fact]
    public void FolderWithSeveralNumberedListsIsReadWhole()
    {
        var (w, l, e) = Sample.List();
        TaminFiles.Export(_dir, w, l, e, new(), 0);
        l.Month = 10;
        TaminFiles.Export(_dir, w, l, e, new(), 1);
        File.WriteAllText(P("DSKKAR02.DBF"), "broken"); File.WriteAllText(P("DSKWOR02.DBF"), "broken");
        var d = OldData.Read(_dir);
        Assert.Equal([9, 10], d.Lists.Select(x => x.List.Month));
        Assert.Contains(d.Problems, p => p.Contains("DSKKAR02"));
    }

    [Fact]
    public void UnknownFolderIsReported() => Assert.Throws<InvalidDataException>(() => OldData.Read(_dir));

    [Fact]
    public void RestoreBringsBackDataAndKeepsASafetyCopy()
    {
        var backups = new Backups(P("backups"), () => P("usb"));
        var s = new Store(P("t.db"));
        try
        {
            var (w, l, e) = Sample.List();
            s.AddImported(new(w, l, e));
            var file = backups.Create(s, "manual", out var warning);
            Assert.Null(warning);
            Assert.True(File.Exists(Path.Combine(P("usb"), Path.GetFileName(file))));
            s.Delete(s.Workshops().Single());
            s = backups.Restore(s, file);
            Assert.Equal(2, s.Entries(s.Workshops().Single(), s.Lists(s.Workshops().Single().Id).Single()).Count);
            Assert.Equal(2, backups.List().Count);

            File.WriteAllBytes(P("bad.listyar"), File.ReadAllBytes(file)[..5000]);
            Assert.Throws<InvalidDataException>(() => backups.Restore(s, P("bad.listyar")));
            Assert.Single(s.Workshops());
        }
        finally { s.Dispose(); }
    }

    [Fact]
    public void ReportsCarryTotalsAndEscapeText()
    {
        var (w, l, e) = Sample.List();
        w.Name = "<b>نام</b>";
        var html = Reports.Html(Reports.Monthly(w, l, e));
        Assert.DoesNotContain("<b>", html);
        Assert.Contains("۲۴۹٬۰۰۰٬۰۰۰", html);
        Excel.Export(P("r.xlsx"), Reports.Summary(w, l, e));
        Assert.True(new FileInfo(P("r.xlsx")).Length > 1000);
    }

    [Theory]
    [InlineData(0, "صفر")]
    [InlineData(1000, "یک هزار")]
    [InlineData(1_234_567, "یک میلیون و دویست و سی و چهار هزار و پانصد و شصت و هفت")]
    [InlineData(20_000_000_019, "بیست میلیارد و نوزده")]
    public void AmountsInWords(long n, string text) => Assert.Equal(text, Reports.Words(n));

    [Fact]
    public void HardJobsAndLeaversAndRaises()
    {
        using var s = new Store(P("t.db"));
        var (w, l, e) = Sample.List();
        w.HardJobRate = 4; e[0].JobCode = "02A032"; l.NoUnemployment = true;
        var t = ListTotals.Of(w, l, e);
        Assert.Equal((0, 6_360_000), (t.UnemploymentPremium, t.HardJobPremium));
        s.AddImported(new(w, l, e));
        var person = s.People().First(p => p.LastName == "آزمایشی");
        s.SaveWage(new() { PersonId = person.Id, Year = 1406, Month = 1, DailyWage = 7_000_000 });
        var copy = s.CopyList(s.Workshops().Single(), s.Lists(1).Single(), 1406, 1, "01");
        Assert.Equal([7_000_000, 6_000_000], s.Entries(s.Workshops().Single(), copy).Select(x => x.DailyWage));
    }
}
