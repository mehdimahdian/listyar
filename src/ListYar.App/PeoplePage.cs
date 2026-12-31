using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ListYar.Core;

namespace ListYar.App;

/// <summary>The personnel database: instant search, filters that combine, and edits to many people at once.</summary>
public sealed class PeoplePage : TablePage<PersonRow>
{
    private readonly ComboBox _workshop = new(), _status = new(), _gender = new(), _nation = new(), _job = new(), _problem = new();
    private readonly TextBox _bornFrom = new(), _bornTo = new(), _wageFrom = new(), _wageTo = new();
    private readonly Stack<(string What, Action Undo)> _undo = new();
    private bool _filling;

    public PeoplePage(MainWindow main) : base(main, "بیمه‌شدگان", "\uE716", "teal",
        ("نام خانوادگی", "Person.LastName", 135), ("نام", "Person.FirstName", 105), ("نام پدر", "Person.FatherName", 95), ("شماره بیمه", "Person.InsuranceNo", 100), ("کد ملی", "Person.NationalCode", 105),
        ("وضعیت", "StatusText", 85), ("آخرین لیست", "LastText", 110), ("کارگاه", "WorkshopName", 140), ("شغل", "Person.JobTitle", 140), ("نیاز به توجه", "Notes", 260))
    {
        // Sorting by the month's name would be alphabetical.
        Grid.Columns[6].SortMemberPath = "LastPeriod";
        Grid.Columns[0] = Ui.PersonColumn("نام خانوادگی", "Person.LastName", 150); Ui.Draw(Grid, 5, "StatusCell"); Ui.Draw(Grid, 9, "NotesCell");
        foreach (var b in new[]
        {
            Ui.Button("بیمه‌شدهٔ جدید", New, "\uE8FA", "Ctrl+N", true), Ui.Button("ویرایش", EditSelected, "\uE70F", "Enter"), Ui.Button("ویرایش گروهی", Batch, "\uE762", "Ctrl+G"),
            Ui.Button("دستمزد", Wage, "\uE8C7", "Ctrl+W"), Ui.Button("تکمیلی و عکس", Extra, "\uE8D4", "Ctrl+T"), Ui.Button("سابقه", History, "\uE81C", "F7"), Ui.Button("حذف", Delete, "\uE74D", "Delete")
        }) Bar.Children.Add(b);

        Choice("کارگاه", _workshop, 190); Choice("وضعیت", _status, 125, "همه", "شاغل", "ترک کار", "بدون سابقه"); Choice("جنسیت", _gender, 95, "همه", "مرد", "زن"); Choice("ملیت", _nation, 120, "همه", "ایرانی", "غیرایرانی");
        Choice("شغل", _job, 180); Choice("نیاز به توجه", _problem, 160, "همه", "اطلاعات ناقص", "کد ملی نادرست", "شاید تکراری");
        var more = Ui.Button("فیلترهای بیشتر", () => { _more = !_more; ShowMore(); }, "\uE71C"); more.VerticalAlignment = VerticalAlignment.Bottom;
        Filters.Children.Add(more);
        _extraFrom = Filters.Children.Count;
        Box("تولد از سال", _bornFrom, 80); Box("تا سال", _bornTo, 80); Box("دستمزد روزانه از", _wageFrom, 120); Box("تا", _wageTo, 120);
        ShowMore();
        var clear = Ui.Button("پاک کردن", ClearFilters, "\uE894", "Esc"); clear.VerticalAlignment = VerticalAlignment.Bottom; clear.Margin = new(0, 0, 0, 6);
        Filters.Children.Add(clear);
    }

    private readonly int _extraFrom;
    private bool _more;
    private void ShowMore()
    {
        for (var i = _extraFrom; i < _extraFrom + 4; i++) Filters.Children[i].Visibility = _more ? Visibility.Visible : Visibility.Collapsed;
        if (_more) _bornFrom.Focus();
        else { _filling = true; foreach (var t in new[] { _bornFrom, _bornTo, _wageFrom, _wageTo }) t.Text = ""; _filling = false; if (Grid.ItemsSource is not null) Fill(); }
    }

    private void Labelled(string label, Control c, double width)
    {
        c.Width = width;
        System.Windows.Automation.AutomationProperties.SetName(c, "فیلتر " + label);
        var cell = Ui.Stack(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 2) }.Paint(TextBlock.ForegroundProperty, "teal.Strong"), c); cell.Margin = new(0, 0, 8, 6);
        Filters.Children.Add(cell);
    }
    private void Choice(string label, ComboBox c, double width, params string[] options)
    {
        Labelled(label, c, width);
        if (options.Length > 0) { c.ItemsSource = options; c.SelectedIndex = 0; }
        c.SelectionChanged += (_, _) => { if (!_filling) Fill(); };
    }
    private void Box(string label, TextBox t, double width) { Labelled(label, t, width); t.TextChanged += (_, _) => { if (!_filling) Fill(); }; }

    public override string Status => !App.KeyHints ? "برای مرتب کردن، روی عنوان ستون کلیک کنید. با نگه داشتن Ctrl چند نفر را با هم انتخاب کنید." : "انتخاب چند نفر: Shift یا Ctrl با کلیدهای جهت، Ctrl+A همه  •  روی عنوان ستون کلیک کنید تا مرتب شود  •  Esc فیلترها را پاک می‌کند";
    public override IEnumerable<Command> Commands =>
    [
        Cmd("بیمه‌شدگان", "بیمه‌شدهٔ جدید", Key.N, ModifierKeys.Control, New), Cmd("بیمه‌شدگان", "ویرایش گروهی، اصلاح و یکی کردن", Key.G, ModifierKeys.Control, Batch),
        Cmd("بیمه‌شدگان", "ثبت دستمزد از ماه دلخواه", Key.W, ModifierKeys.Control, Wage), Cmd("بیمه‌شدگان", "اطلاعات تکمیلی و عکس", Key.T, ModifierKeys.Control, Extra),
        Cmd("بیمه‌شدگان", "سابقهٔ کارکرد", Key.F7, ModifierKeys.None, History), Cmd("بیمه‌شدگان", "حذف بیمه‌شده", Key.Delete, ModifierKeys.None, Delete),
        Cmd("بیمه‌شدگان", "برگرداندن آخرین ویرایش گروهی", Key.Z, ModifierKeys.Control, Undo), Cmd("بیمه‌شدگان", "چاپ و خروجی اکسل همین نتیجه", Key.P, ModifierKeys.Control, Print),
        Cmd("بیمه‌شدگان", "رفتن به فیلترها", Key.F6, ModifierKeys.None, () => _workshop.Focus()), Find
    ];

    protected override List<PersonRow> Load()
    {
        var rows = App.Db.PersonRows();
        _filling = true;
        var (w, j) = ((_workshop.SelectedItem as Pick)?.Id ?? 0, _job.SelectedItem as string);
        List<Pick> workshops = [new(0, "همه"), .. App.Db.Workshops().Select(x => new Pick(x.Id, x.Display))];
        _workshop.ItemsSource = workshops; _workshop.SelectedItem = workshops.FirstOrDefault(x => x.Id == w) ?? workshops[0];
        List<string> jobs = ["همه", .. rows.Select(r => r.Person.JobTitle).Where(t => t != "").Distinct().Order()];
        _job.ItemsSource = jobs; _job.SelectedItem = j is not null && jobs.Contains(j) ? j : "همه";
        _filling = false;
        return rows;
    }
    private sealed record Pick(long Id, string Name) { public override string ToString() => Name; }
    protected override string[] Words(PersonRow r) => [];

    private PeopleFilter Current
    {
        get
        {
            static long N(TextBox t) => Ui.TryNumber(t.Text, out var n) ? n : 0;
            // A year only counts once all four digits are typed.
            static int Y(TextBox t) => N(t) is >= 1200 and <= 1499 and var y ? (int)y : 0;
            return new(Search.Text, (_workshop.SelectedItem as Pick)?.Id ?? 0, (WorkStatus)Math.Max(0, _status.SelectedIndex), _gender.SelectedIndex switch { 1 => false, 2 => true, _ => null },
                _nation.SelectedIndex switch { 1 => false, 2 => true, _ => null }, _job.SelectedIndex > 0 ? (string)_job.SelectedItem : "", (PersonProblem)Math.Max(0, _problem.SelectedIndex), Y(_bornFrom), Y(_bornTo), N(_wageFrom), N(_wageTo));
        }
    }
    protected override List<PersonRow> Filter(List<PersonRow> all) => Current.Apply(all);
    protected override void ClearFilters()
    {
        _filling = true;
        foreach (var c in new[] { _workshop, _status, _gender, _nation, _job, _problem }) c.SelectedIndex = 0;
        foreach (var t in new[] { _bornFrom, _bornTo, _wageFrom, _wageTo }) t.Text = "";
        _filling = false;
        Search.Text = ""; Fill(); Search.Focus();
    }

    // ---------- one person ----------

    protected override void Edit(PersonRow r) { if (Forms.Person(r.Person) is not null) { Refresh(); FocusRow(); Main.Say("ذخیره شد."); } }
    private void EditSelected() { if (Selected is { } r) Edit(r); }
    private void New()
    {
        if (Forms.Person(null, Search.Text) is not { } p) return;
        ClearFilters(); Refresh();
        Grid.SelectedItem = Grid.Items.OfType<PersonRow>().FirstOrDefault(x => x.Person.Id == p.Id); FocusRow();
        Main.Say($"«{p.FullName}» ثبت شد.");
    }
    private void Wage() { if (Selected is { } r && Forms.Wage(r.Person)) Main.Say("دستمزد ثبت شد و از آن ماه به بعد در لیست‌های تازه می‌آید."); }
    private void Extra() { if (Selected is { } r && Forms.Extra(r.Person)) Main.Say("اطلاعات تکمیلی ذخیره شد."); }
    private void History() { if (Selected is { } r) ReportWindow.Show([("سابقهٔ کارکرد", () => Reports.History(App.Db, r.Person))]); }
    private void Print()
    {
        var people = Grid.Items.OfType<PersonRow>().Select(r => r.Person).ToList();
        ReportWindow.Show([("بیمه‌شدگان", () => Reports.People(Current.IsEmpty ? "همهٔ کارگاه‌ها" : "نتیجهٔ جستجو", people))]);
    }

    private void Delete()
    {
        var rows = Grid.SelectedItems.OfType<PersonRow>().ToList();
        if (rows.Count == 0) return;
        var free = rows.Where(r => r.LastPeriod == 0).Select(r => r.Person).ToList();
        if (free.Count == 0) { Ui.Error("حذف نشد", $"«{rows[0].Person.FullName}» در لیست‌های ماهانه آمده است و برای حفظ سابقه حذف نمی‌شود."); return; }
        var kept = rows.Count - free.Count;
        if (!Ui.Confirm("حذف بیمه‌شده", (free.Count == 1 ? $"«{free[0].FullName}» حذف شود؟" : Reports.Fa($"{free.Count} نفر حذف شوند؟")) + (kept > 0 ? Reports.Fa($"\n{kept} نفر چون در لیست‌ها سابقه دارند باقی می‌مانند.") : "") + "\nپیش از حذف، پشتیبان گرفته می‌شود.", "حذف کن", Tone.Delete)) return;
        App.Backups.Create(App.Db, "before-delete", out _);
        App.Db.InTransaction(() => free.ForEach(App.Db.Delete));
        Refresh(); FocusFirst(); Main.Say("حذف شد.");
    }

    // ---------- many people ----------

    /// <summary>The people an edit applies to. With a single row selected, ask rather than guess.</summary>
    private List<PersonRow>? Scope()
    {
        var selected = Grid.SelectedItems.OfType<PersonRow>().ToList();
        if (selected.Count > 1) return selected;
        var shown = Grid.Items.OfType<PersonRow>().ToList();
        if (shown.Count == 0) { Main.Say("کسی در نتیجه نیست."); return null; }
        if (shown.Count == 1 || selected.Count == 0) return shown;
        return Ui.Ask("ویرایش برای چه کسانی؟", "برای انتخاب چند نفر مشخص، اول با Ctrl یا Shift انتخابشان کنید.", Reports.Fa($"هر {shown.Count} نفرِ این نتیجه"), $"فقط «{selected[0].Person.FullName}»") switch { 0 => shown, 1 => selected, _ => null };
    }

    private void Batch()
    {
        if (Scope() is not { } rows) return;
        (string Title, string Side, Action Run)[] all =
        [
            ("اصلاح خودکار نوشته‌ها و شماره‌ها", "حروف عربی، فاصله‌ها، صفر اول کد ملی", () => Apply(rows, PeopleBatch.Clean, "اصلاح خودکار")),
            ("تعیین شغل", "کد و شرح شغل", () => { if (Pickers.Job("") is { } j) Apply(rows, p => { p.JobCode = j.Code; p.JobTitle = j.Title; }, "تعیین شغل"); }),
            ("تغییر یک مورد برای همه", "جنسیت، ملیت، محل صدور و …", () => SetField(rows)),
            ("جستجو و جایگزینی", "بخشی از نوشته را عوض کن", () => FindReplace(rows)),
            ("ثبت دستمزد یا افزایش از یک ماه", "برای لیست‌های تازه", () => Raise(rows)),
            ("افزودن به آخرین لیست کارگاه فعلی", Main.Workshop?.Name ?? "", () => AddToList(rows)),
            ("یکی کردن دو ردیف تکراری", "سابقه‌ها با هم جمع می‌شود", () => Join(rows))
        ];
        Pickers.Show(Reports.Fa($"ویرایش گروهی {rows.Count} نفر"), "پیش از هر تغییر، نتیجه نشان داده می‌شود. برگرداندن: Ctrl+Z", q => all.Where(a => Pickers.Matches(q, a.Title, a.Side)).Select(a => new Item<(string Title, string Side, Action Run)>(a)).ToList(), a => (a.Value.Title, a.Value.Side), a => a.Value.Run());
    }
    private sealed record Item<TValue>(TValue Value);

    private void Apply(List<PersonRow> rows, Action<Person> edit, string what)
    {
        var changes = PeopleBatch.Preview(rows.Select(r => r.Person), edit);
        if (changes.Count == 0) { Main.Say("چیزی برای تغییر نبود."); return; }
        var clash = changes.Where(c => c.After.NationalCode != c.Before.NationalCode && c.After.NationalCode != "" && All.Any(r => r.Person.Id != c.After.Id && r.Person.NationalCode == c.After.NationalCode)).ToList();
        if (!Ui.Confirm(what, Reports.Fa($"{changes.Count} نفر تغییر می‌کنند:\n\n") + string.Join("\n", changes.Take(100).Select(c => $"• {c.Before.FullName} - {c.Summary}")) + (changes.Count > 100 ? Reports.Fa($"\n… و {changes.Count - 100} نفر دیگر") : "")
            + (clash.Count > 0 ? Reports.Fa($"\n\nتوجه: کد ملی {clash.Count} نفر با فرد دیگری یکی می‌شود؛ بعد از این کار فیلتر «شاید تکراری» را ببینید.") : ""), "انجام بده")) return;
        void Write(Func<PersonChange, Person> side) => App.Db.InTransaction(() => changes.ForEach(c => App.Db.Save(side(c))));
        Write(c => c.After);
        _undo.Push((what, () => Write(c => c.Before)));
        Refresh(); FocusFirst(); Main.Say(Reports.Fa($"{changes.Count} نفر تغییر کردند. برگرداندن: Ctrl+Z"));
    }

    private void Undo()
    {
        if (!_undo.TryPop(out var u)) { Main.Say("چیزی برای برگرداندن نیست."); return; }
        u.Undo(); Refresh(); FocusFirst(); Main.Say($"«{u.What}» برگشت.");
    }

    private void SetField(List<PersonRow> rows)
    {
        string field = "محل صدور", value = "";
        string[] options = ["محل صدور", "ملیت", "جنسیت", "نام پدر", "کد شغل", "شرح شغل"];
        if (!Form.Show("تغییر یک مورد برای همه", Reports.Fa($"برای {rows.Count} نفر"),
            [new("کدام مورد", FieldKind.Choice, () => field, v => field = v) { Options = options, Required = true }, new("مقدار جدید", FieldKind.Text, () => "", v => value = v) { Hint = "برای جنسیت بنویسید: مرد یا زن", Required = true }], "ادامه",
            () => field == "جنسیت" && value is not ("مرد" or "زن") ? "برای جنسیت فقط «مرد» یا «زن» بنویسید." : field == "کد شغل" && value.Length > 6 ? "کد شغل حداکثر شش نویسه است." : null)) return;
        Apply(rows, p => { if (field == "جنسیت") p.IsFemale = value == "زن"; else PeopleBatch.TextFields.First(f => f.Label == field).Set(p, value); }, "تغییر " + field);
    }

    private void FindReplace(List<PersonRow> rows)
    {
        string field = "شرح شغل", find = "", with = "";
        if (!Form.Show("جستجو و جایگزینی", Reports.Fa($"در مشخصات {rows.Count} نفر"),
            [new("در کدام مورد", FieldKind.Choice, () => field, v => field = v) { Options = [.. PeopleBatch.TextFields.Select(f => f.Label)], Required = true, Wide = true },
             new("این نوشته", FieldKind.Text, () => "", v => find = v) { Required = true }, new("بشود", FieldKind.Text, () => "", v => with = v) { Hint = "اگر خالی باشد، آن نوشته پاک می‌شود." }], "ادامه")) return;
        Apply(rows, p => PeopleBatch.Replace(p, field, find, with), "جایگزینی");
    }

    private void Raise(List<PersonRow> rows)
    {
        var (year, month) = Jalali.CurrentMonth;
        decimal percent = 0; long wage = 0; string benefits = "";
        static decimal D(string s) => decimal.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;
        static string? Whole(string v) => long.TryParse(v, out var n) && n <= 99_999_999_999 ? null : "یک عدد صحیح بنویسید.";
        if (!Form.Show("دستمزد گروهی", Reports.Fa($"برای {rows.Count} نفر - لیست‌های قبلی تغییر نمی‌کنند."),
        [
            new("از سال", FieldKind.Number, () => year.ToString(), v => year = int.Parse(v)) { Required = true, Check = v => int.TryParse(v, out var y) && y is >= 1300 and <= 1499 ? null : "سال را چهاررقمی بنویسید." },
            new("از ماه", FieldKind.Choice, () => Jalali.MonthNames[month - 1], v => month = Array.IndexOf(Jalali.MonthNames, v) + 1) { Options = Jalali.MonthNames, Required = true },
            new("درصد افزایش", FieldKind.Number, () => "", v => percent = v == "" ? 0 : D(v)) { Hint = "روی آخرین دستمزد هر نفر" },
            new("یا دستمزد روزانهٔ یکسان (ریال)", FieldKind.Number, () => "", v => wage = v == "" ? 0 : long.Parse(v)) { Check = Whole },
            new("مزایای مستمر ماهانه (ریال)", FieldKind.Number, () => "", v => benefits = v) { Hint = "خالی: مزایای قبلی هر نفر بماند.", Check = Whole }
        ], "ثبت", () => (percent == 0) == (wage == 0) ? "یکی از این دو را بنویسید: درصد افزایش یا دستمزد یکسان." : null)) return;

        int done = 0, skipped = 0;
        var old = new List<(WageRecord Now, WageRecord? Before)>();
        App.Db.InTransaction(() =>
        {
            foreach (var r in rows)
            {
                var id = r.Person.Id;
                var last = App.Db.WageFor(id, year, month);
                // A list can be newer than the last wage record; the raise builds on whichever wage is really in use.
                var based = last is null || r.LastPeriod > last.Year * 100 + last.Month && r.LastPeriod <= year * 100 + month ? r.LastWage : last.DailyWage;
                if (wage == 0 && based == 0) { skipped++; continue; }
                var now = new WageRecord { PersonId = id, Year = year, Month = month, DailyWage = wage > 0 ? wage : Money.Percent(based, 100 + percent), Benefits = benefits != "" ? long.Parse(benefits) : last?.Benefits ?? App.Db.History(id).MaxBy(h => h.Id)?.Benefits ?? 0 };
                var same = App.Db.Wages(id).FirstOrDefault(x => (x.Year, x.Month) == (year, month));
                App.Db.SaveWage(now); old.Add((now, same)); done++;
            }
        });
        _undo.Push(("دستمزد گروهی", () => App.Db.InTransaction(() =>
        {
            foreach (var (now, before) in old)
                if (before is not null) App.Db.SaveWage(before);
                else foreach (var x in App.Db.Wages(now.PersonId).Where(x => (x.Year, x.Month) == (now.Year, now.Month))) App.Db.Delete(x);
        })));
        Main.Say(Reports.Fa($"دستمزد {done} نفر از {Jalali.MonthNames[month - 1]} {year} ثبت شد.") + (skipped > 0 ? Reports.Fa($" {skipped} نفر دستمزد قبلی نداشتند.") : "") + " برگرداندن: Ctrl+Z");
    }

    private void AddToList(List<PersonRow> rows)
    {
        if (Main.Workshop is not { } w || App.Db.Lists(w.Id).FirstOrDefault() is not { } list) { Main.Say("اول برای کارگاه فعلی یک لیست ماهانه بسازید."); return; }
        var entries = App.Db.Entries(w, list);
        var fresh = rows.Where(r => entries.All(e => e.PersonId != r.Person.Id)).ToList();
        if (fresh.Count == 0) { Main.Say("همهٔ این افراد در لیست هستند."); return; }
        if (!Ui.Confirm("افزودن به لیست", Reports.Fa($"{fresh.Count} نفر به لیست {list.Display} در «{w.Name}» اضافه شوند؟"), "اضافه کن")) return;
        var added = new List<ListEntry>();
        App.Db.InTransaction(() => { foreach (var r in fresh) { var e = App.Db.NewEntry(w, list, r.Person, entries.Count + added.Count + 1); App.Db.Save(e); added.Add(e); } });
        _undo.Push(("افزودن به لیست", () => App.Db.InTransaction(() => added.ForEach(App.Db.Delete))));
        Refresh(); Main.Say(Reports.Fa($"{fresh.Count} نفر اضافه شدند. برگرداندن: Ctrl+Z"));
    }

    private void Join(List<PersonRow> rows)
    {
        if (rows.Count != 2) { Ui.Error("دو نفر را انتخاب کنید", "فیلتر «شاید تکراری» را بزنید، دو ردیفی را که یک نفرند با Ctrl انتخاب کنید و دوباره Ctrl+G را بزنید."); return; }
        string Line(PersonRow r) => $"{r.Person.FullName}، بیمه {r.Person.InsuranceNo}، کد ملی {r.Person.NationalCode}، {r.StatusText} {r.LastText}";
        var a = Ui.Ask("کدام مشخصات درست است؟", $"۱) {Line(rows[0])}\n۲) {Line(rows[1])}\n\nردیف دیگر حذف می‌شود و سابقه و دستمزدهایش به ردیف درست منتقل می‌شود. پیش از آن پشتیبان گرفته می‌شود.", "اولی درست است", "دومی درست است", "انصراف");
        if (a is not (0 or 1)) return;
        App.Backups.Create(App.Db, "before-delete", out _);
        App.Db.JoinPeople(rows[a].Person, rows[1 - a].Person);
        // Older undo steps could bring the removed record back.
        _undo.Clear();
        Refresh(); FocusFirst(); Main.Say("دو ردیف یکی شد.");
    }
}
