using ListYar.Core;

namespace ListYar.Tests;

public sealed class PeopleTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("listyar").FullName;
    private readonly Store _s;
    public PeopleTests() => _s = new Store(Path.Combine(_dir, "t.db"));
    public void Dispose() { _s.Dispose(); Directory.Delete(_dir, true); }

    [Fact]
    public void SearchIgnoresSpacingAndLetterVariants()
    {
        _s.Save(new Person { FirstName = "علیرضا", LastName = "آذری", InsuranceNo = "11112222" });
        _s.Save(new Person { FirstName = "مریم", LastName = "گلکار", InsuranceNo = "33334444", IsFemale = true });
        var rows = _s.PersonRows();
        Assert.Single(new PeopleFilter("اذري عليرضا").Apply(rows));
        Assert.Single(new PeopleFilter("۱۱۱۱").Apply(rows));
        Assert.Equal("مریم", new PeopleFilter(Female: true).Apply(rows).Single().Person.FirstName);
        Assert.Equal(2, new PeopleFilter(Status: WorkStatus.Never).Apply(rows).Count);
    }

    [Fact]
    public void StatusFollowsTheLatestList()
    {
        var (w, l, e) = Sample.List();
        e[0].EndDate = $"{l.Year}{l.Month:00}10";
        _s.AddImported(new(w, l, e));
        var id = _s.Workshops().Single().Id;
        var rows = _s.PersonRows();
        Assert.Single(new PeopleFilter(WorkshopId: id, Status: WorkStatus.Working).Apply(rows));
        Assert.Single(new PeopleFilter(WorkshopId: id, Status: WorkStatus.Left).Apply(rows));
        Assert.Equal(2, new PeopleFilter(WageFrom: 1).Apply(rows).Count);
    }

    [Fact]
    public void CleaningRepairsAndPreviewLeavesTheOriginalAlone()
    {
        var p = new Person { FirstName = " علي ", LastName = "كاظمي", NationalCode = "84575948" };
        var c = Assert.Single(PeopleBatch.Preview([p], PeopleBatch.Clean));
        Assert.Equal(("علی", "کاظمی", "0084575948"), (c.After.FirstName, c.After.LastName, c.After.NationalCode));
        Assert.Equal("84575948", p.NationalCode);
        Assert.Empty(PeopleBatch.Preview([c.After], PeopleBatch.Clean));
    }

    [Fact]
    public void JoiningMovesHistoryAndRefusesTwoInOneList()
    {
        var (w, l, e) = Sample.List();
        _s.AddImported(new(w, l, e));
        var two = _s.People();
        Assert.Throws<InvalidOperationException>(() => _s.JoinPeople(two[0], two[1]));
        var twin = new Person { FirstName = "ناشناس", LastName = "تازه", InsuranceNo = "55556666", FatherName = "حسن" };
        _s.Save(twin);
        _s.SaveWage(new() { PersonId = two[0].Id, Year = 1405, Month = 1, DailyWage = 5 });
        _s.JoinPeople(twin, two[0]);
        Assert.Equal(2, _s.People().Count);
        Assert.Single(_s.History(twin.Id));
        Assert.Equal(5, _s.WageFor(twin.Id, 1405, 2)!.DailyWage);
    }

    [Fact]
    public void TenThousandPeopleSearchQuickly()
    {
        _s.InTransaction(() => { for (var i = 0; i < 10_000; i++) _s.Save(new Person { FirstName = "نام" + i, LastName = "خانوادگی" + i % 97, InsuranceNo = (10_000_000 + i).ToString() }); });
        var rows = _s.PersonRows();
        new PeopleFilter("x").Apply(rows);
        var t = System.Diagnostics.Stopwatch.StartNew();
        Assert.Single(new PeopleFilter("10009999").Apply(rows));
        Assert.True(t.ElapsedMilliseconds < 200, $"{t.ElapsedMilliseconds} ms");
    }
}
