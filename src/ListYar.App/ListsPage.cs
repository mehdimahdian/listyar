using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using ListYar.Core;
using Validation = ListYar.Core.Validation;

namespace ListYar.App;

/// <summary>The month's list: a sheet that saves itself, with everything reachable from the keyboard.</summary>
public sealed class ListsPage : IPage
{
    private readonly MainWindow _main;
    private readonly ListBox _months = new() { BorderThickness = new(0), Background = System.Windows.Media.Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch, ItemTemplate = (DataTemplate)Ui.Res("Month"), ItemContainerStyle = (Style)Ui.Res("MonthItem") };
    private readonly DataGrid _grid;
    private readonly TextBlock _title = Ui.Text("", "H1"), _sub = Ui.Text("");
    private readonly Grid _totals = new() { Margin = new(0, 12, 0, 0) };
    private readonly Button _check;
    private readonly StackPanel _empty;
    private readonly Stack<List<ListEntry>> _undo = new();
    private List<ListEntry> _entries = [], _last = [];
    private List<Issue> _issues = [];
    private MonthlyList? _list;
    private bool _loading;

    public UIElement View { get; }
    public string Status => !App.KeyHints ? "همه چیز خودکار ذخیره می‌شود." : "همه چیز خودکار ذخیره می‌شود.   Insert افزودن نفر  •  Ctrl+D ماه بعد  •  F9 بررسی  •  F7 چاپ  •  Ctrl+E ساخت فایل بیمه";
    private Workshop W => _main.Workshop!;

    public ListsPage(MainWindow main)
    {
        _main = main;
        _grid = MakeGrid();
        _check = Ui.Button("بررسی", Check, "\uE9D5", "F9");
        var bar = Ui.Wrap(Ui.Button("افزودن نفر", AddPeople, "\uE8FA", "Insert", true), Ui.Button("ساختن ماه بعد", NextMonth, "\uE8C8", "Ctrl+D"), _check,
            Ui.Button("چاپ", Print, "\uE749", "F7"), Ui.Button("ساخت فایل بیمه", Export, "\uE74E", "Ctrl+E"));
        bar.Margin = new(0, 12, 0, 2);
        var art = Ui.Tile("\uE8FA", "teal", 84, true); art.HorizontalAlignment = HorizontalAlignment.Center; art.Margin = new(0, 0, 0, 14);
        var first = Ui.Button("افزودن نفر", AddPeople, "\uE8FA", "Insert", true); first.HorizontalAlignment = HorizontalAlignment.Center; first.Margin = new(0, 14, 0, 0);
        _empty = Ui.Stack(art, Ui.Text("این لیست هنوز خالی است", "H2"), Ui.Text("نام یا شمارهٔ بیمهٔ افراد را جستجو کنید؛ اگر کسی ثبت نشده، همان‌جا ثبتش کنید.").Margin(0, 6, 0, 0), first);
        ((FrameworkElement)_empty.Children[1]).HorizontalAlignment = HorizontalAlignment.Center;
        _empty.HorizontalAlignment = HorizontalAlignment.Center; _empty.VerticalAlignment = VerticalAlignment.Center;

        var sheet = new Grid(); sheet.Children.Add(_grid); sheet.Children.Add(_empty);
        var right = new DockPanel();
        var top = Ui.Stack(Ui.Head("\uE787", "blue", _title, _sub, 46), bar);
        DockPanel.SetDock(top, Dock.Top); right.Children.Add(top);
        DockPanel.SetDock(_totals, Dock.Bottom); right.Children.Add(_totals);
        right.Children.Add(sheet);

        var left = new DockPanel { Width = 162, Margin = new(0, 0, 16, 0) };
        var add = Ui.Button("لیست جدید", NewList, "\uE710", "Ctrl+N"); add.HorizontalAlignment = HorizontalAlignment.Stretch; add.Margin = new(0, 0, 0, 8);
        DockPanel.SetDock(add, Dock.Top); left.Children.Add(add); left.Children.Add(_months);
        var all = new DockPanel(); all.Children.Add(left); all.Children.Add(right);
        View = all;
        System.Windows.Automation.AutomationProperties.SetName(_months, "ماه‌ها");
        System.Windows.Automation.AutomationProperties.SetName(_grid, "ریز کارکرد");
        _months.SelectionChanged += (_, _) => { if (!_loading) Load(_months.SelectedItem as MonthlyList); };
    }

    public IEnumerable<Command> Commands =>
    [
        new("لیست ماهانه", "افزودن نفر به لیست", Key.Insert, ModifierKeys.None, AddPeople),
        new("لیست ماهانه", "حذف ردیف‌های انتخاب‌شده", Key.Delete, ModifierKeys.None, RemoveRows),
        new("لیست ماهانه", "ساختن ماه بعد از روی این لیست", Key.D, ModifierKeys.Control, NextMonth),
        new("لیست ماهانه", "ساختن ماه بعد برای همهٔ کارگاه‌ها", Key.D, ModifierKeys.Control | ModifierKeys.Shift, NextMonthAll),
        new("لیست ماهانه", "لیست خالی جدید", Key.N, ModifierKeys.Control, NewList),
        new("لیست ماهانه", "رفتن به ریز کارکرد", Key.F8, ModifierKeys.None, FocusFirst),
        new("لیست ماهانه", "رفتن به فهرست ماه‌ها", Key.F6, ModifierKeys.None, () => FocusMonths()),
        new("لیست ماهانه", "بررسی خطاها", Key.F9, ModifierKeys.None, Check),
        new("لیست ماهانه", "چاپ و PDF", Key.F7, ModifierKeys.None, Print),
        new("لیست ماهانه", "ساخت فایل بیمه (DBF)", Key.E, ModifierKeys.Control, Export),
        new("لیست ماهانه", "ساخت فایل بیمهٔ این ماه برای همهٔ کارگاه‌ها", Key.E, ModifierKeys.Control | ModifierKeys.Shift, ExportAll),
        new("لیست ماهانه", "همین مقدار برای همهٔ ردیف‌های پایین", Key.Return, ModifierKeys.Control, FillDown),
        new("لیست ماهانه", "انتخاب شغل برای ردیف", Key.F4, ModifierKeys.None, PickJob),
        new("لیست ماهانه", "ویرایش مشخصات این نفر", Key.F3, ModifierKeys.None, EditPerson),
        new("لیست ماهانه", "افزایش دستمزد همه", Key.R, ModifierKeys.Control, Raise),
        new("لیست ماهانه", "برگرداندن آخرین تغییر", Key.Z, ModifierKeys.Control, Undo),
        new("لیست ماهانه", "ویرایش مشخصات لیست", Key.L, ModifierKeys.Control, EditList),
        new("لیست ماهانه", "خروجی اکسل", Key.None, ModifierKeys.None, ToExcel),
        new("لیست ماهانه", "ورود از اکسل", Key.None, ModifierKeys.None, FromExcel),
        new("لیست ماهانه", "ساخت XML اطلاعات تکمیلی", Key.None, ModifierKeys.None, ToXml),
        new("لیست ماهانه", "حذف این لیست", Key.None, ModifierKeys.None, DeleteList)
    ];

    // ---------- the sheet ----------

    private DataGrid MakeGrid()
    {
        var g = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, CanUserReorderColumns = false, CanUserSortColumns = false, SelectionUnit = DataGridSelectionUnit.CellOrRowHeader,
            HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, EnableRowVirtualization = true, FrozenColumnCount = 2
        };
        void Col(string title, string path, double width, bool number = false, bool edit = false)
        {
            var b = new Binding(path) { Mode = edit ? BindingMode.TwoWay : BindingMode.OneWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus };
            if (number) b.Converter = NumberConverter.Instance;
            var c = new DataGridTextColumn { Header = title, Binding = b, Width = width, IsReadOnly = !edit, SortMemberPath = path };
            c.ElementStyle = path is "Insurable" or "WorkerPremium" ? Ui.CellText("green", true) : path == "Days" ? Ui.CellText("blue", true) : Ui.CellText();
            g.Columns.Add(c);
        }
        Col("ردیف", "Row", 48); g.Columns.Add(Ui.PersonColumn("نام", "Person.FullName", 166)); Col("شماره بیمه", "Person.InsuranceNo", 86);
        Col("روز", "Days", 46, true, true); Col("دستمزد روزانه", "DailyWage", 98, true, true); Col("دستمزد ماهانه", "MonthlyWage", 108, true, true);
        Col("مزایای مستمر", "Benefits", 102, true, true); Col("مزایای غیرمستمر", "IrregularBenefits", 118, true, true); Col("غیرمشمول", "NonInsurable", 86, true, true);
        Col("جمع مشمول", "Insurable", 112, true); Col("سهم بیمه‌شده", "WorkerPremium", 108, true);
        Col("شروع به کار", "StartText", 98, false, true); Col("ترک کار", "EndText", 98, false, true); Col("کد شغل", "JobCode", 78, false, true); Col("شرح شغل", "JobTitle", 150, false, true);

        g.PreparingCellForEdit += (_, e) => { if (e.EditingElement is TextBox t && e.EditingEventArgs is not TextCompositionEventArgs) t.SelectAll(); };
        g.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None) return;
            e.Handled = true;
            Step();
        };
        return Ui.Table(g);
    }

    /// <summary>Enter walks through the cells that need typing, row after row.</summary>
    private void Step()
    {
        if (!_grid.CommitEdit(DataGridEditingUnit.Cell, true)) return;
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        var editable = _grid.Columns.Where(c => !c.IsReadOnly && c.SortMemberPath is not ("MonthlyWage" or "JobTitle")).ToList();
        if (_grid.CurrentCell.Item is not ListEntry e || _grid.CurrentCell.Column is not { } column) return;
        var next = editable.FirstOrDefault(c => c.DisplayIndex > column.DisplayIndex);
        var row = _entries.IndexOf(e);
        if (next is null) { next = editable[0]; row = Math.Min(row + 1, _entries.Count - 1); }
        Go(row, next);
    }

    private void Go(int row, DataGridColumn column)
    {
        if (row < 0 || row >= _entries.Count) return;
        var cell = new DataGridCellInfo(_entries[row], column);
        _grid.ScrollIntoView(cell.Item, column);
        _grid.SelectedCells.Clear(); _grid.CurrentCell = cell; _grid.SelectedCells.Add(cell);
        _grid.Dispatcher.BeginInvoke(() =>
        {
            if (_grid.Columns[column.DisplayIndex].GetCellContent(cell.Item)?.Parent is DataGridCell c) c.Focus(); else _grid.Focus();
        }, DispatcherPriority.Background);
    }

    private ListEntry? CurrentEntry => _grid.CurrentCell.Item as ListEntry;

    // ---------- loading and saving ----------

    public void Refresh()
    {
        _undo.Clear();
        var lists = App.Db.Lists(W.Id);
        _loading = true;
        _months.ItemsSource = lists;
        _months.SelectedItem = lists.FirstOrDefault(l => l.Id == _list?.Id) ?? lists.FirstOrDefault();
        _loading = false;
        Load(_months.SelectedItem as MonthlyList);
    }

    private void Load(MonthlyList? list)
    {
        if (_list?.Id != list?.Id) _undo.Clear();
        _list = list;
        Bind(list is null ? [] : App.Db.Entries(W, list));
    }

    private void Bind(List<ListEntry> entries)
    {
        foreach (var e in _entries) e.PropertyChanged -= OnChanged;
        _entries = entries;
        foreach (var e in _entries) e.PropertyChanged += OnChanged;
        _last = [.. _entries.Select(e => e.Clone())];
        _grid.ItemsSource = _entries;
        _grid.Items.Refresh();
        Totals();
    }

    private bool _batch;
    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Derived amounts announce themselves too; only stored values need saving.
        if (_batch || e.PropertyName is not (nameof(ListEntry.Days) or nameof(ListEntry.DailyWage) or nameof(ListEntry.MonthlyWageOverride) or nameof(ListEntry.Benefits) or nameof(ListEntry.IrregularBenefits)
            or nameof(ListEntry.NonInsurable) or nameof(ListEntry.StartDate) or nameof(ListEntry.EndDate) or nameof(ListEntry.JobCode) or nameof(ListEntry.JobTitle))) return;
        App.Db.Save((ListEntry)sender!);
        Remember();
        Totals();
    }

    private void Remember()
    {
        _undo.Push(_last);
        _last = [.. _entries.Select(e => e.Clone())];
    }

    private void Batch(Action<ListEntry> change, IEnumerable<ListEntry> rows)
    {
        _batch = true;
        try { App.Db.InTransaction(() => { foreach (var e in rows) { change(e); App.Db.Save(e); } }); }
        finally { _batch = false; }
        Remember(); Totals();
    }

    private void Undo()
    {
        if (_list is null || _undo.Count == 0) { _main.Say("چیزی برای برگرداندن نیست."); return; }
        var before = _undo.Pop();
        App.Db.ReplaceEntries(_list, before);
        Bind(App.Db.Entries(W, _list));
        _main.Say("آخرین تغییر برگشت.");
    }

    private void Totals()
    {
        _empty.Visibility = _list is not null && _entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _totals.Children.Clear(); _totals.ColumnDefinitions.Clear(); _totals.RowDefinitions.Clear();
        if (_list is null)
        {
            _title.Text = "هنوز لیستی ندارید"; _sub.Text = "با دکمهٔ «لیست جدید» اولین لیست ماهانهٔ این کارگاه را بسازید."; _issues = [];
            return;
        }
        var t = ListTotals.Of(W, _list, _entries);
        _title.Text = Reports.Fa($"{_list.MonthName} {_list.Year}"); _sub.Text = Reports.Fa($"لیست {_list.ListNo} - {_list.Description}");
        _totals.ColumnDefinitions.Add(new() { Width = new(1.35, GridUnitType.Star) });
        for (var i = 0; i < 3; i++) _totals.ColumnDefinitions.Add(new());
        _totals.RowDefinitions.Add(new()); _totals.RowDefinitions.Add(new());

        // Amounts reach many digits: a clipped total would look like a smaller, valid one, so shrink instead.
        static Viewbox Fit(TextBlock text) => new() { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Child = text };
        (string Label, string Value, string Glyph, string Hue)[] items =
        [
            ("نفر / روز", $"{t.People:#,##0} / {t.Days:#,##0}", "\uE716", "teal"), ("جمع مشمول", $"{t.Insurable:#,##0}", "\uE8EF", "purple"), ("سهم بیمه‌شده", $"{t.WorkerPremium:#,##0}", "\uE77B", "amber"),
            ("سهم کارفرما", $"{t.EmployerPremium:#,##0}", "\uE731", "blue"), ("بیمه بیکاری", $"{t.UnemploymentPremium:#,##0}", "\uE95E", "green"), ("سخت و زیان‌آور", $"{t.HardJobPremium:#,##0}", "\uE7BA", "orange")
        ];
        for (var i = 0; i < items.Length; i++)
        {
            var (label, value, glyph, tint) = items[i];
            var line = Ui.Head(glyph, tint, Ui.Text(label), Fit(new TextBlock { Text = value, FontWeight = FontWeights.Bold, FontSize = 16 }), 34);
            ((TextBlock)((StackPanel)line.Children[1]).Children[0]).FontSize = 12; ((FrameworkElement)line.Children[0]).Margin = new(0, 0, 10, 0);
            var card = new Border { Margin = new(8, i < 3 ? 0 : 8, 0, 0), Child = line }.Style("Card");
            card.Padding = new(10, 6, 10, 6);
            Grid.SetColumn(card, i % 3 + 1); Grid.SetRow(card, i / 3); _totals.Children.Add(card);
        }

        // The amount to pay, and a bar showing who pays which part of it.
        var bar = new Grid { Height = 10, Margin = new(0, 10, 0, 0) };
        foreach (var (part, colour) in new[] { (t.WorkerPremium, 0xF7CF6B), (t.EmployerPremium, 0x8CC4F2), (t.UnemploymentPremium, 0x7BDB9A), (t.HardJobPremium, 0xFDAF7B) })
        {
            if (part <= 0) continue;
            var piece = new Border { Background = new System.Windows.Media.SolidColorBrush(Palette.Rgb(colour)), CornerRadius = new(3), Margin = new(0, 0, 2, 0) };
            Grid.SetColumn(piece, bar.ColumnDefinitions.Count); bar.ColumnDefinitions.Add(new() { Width = new(part, GridUnitType.Star) }); bar.Children.Add(piece);
        }
        TextBlock White(string s, double size) => new TextBlock { Text = s, FontSize = size, FontWeight = FontWeights.Bold }.Paint(TextBlock.ForegroundProperty, "OnSolid");
        var body = Ui.Stack(White("قابل پرداخت (ریال)", 13), Fit(White($"{t.Payable:#,##0}", 27)), bar); body.VerticalAlignment = VerticalAlignment.Center;
        var pay = new Border { CornerRadius = new(12), Padding = new(18, 8, 18, 10), Child = body }.Paint(Border.BackgroundProperty, "Hero");
        Grid.SetRowSpan(pay, 2); _totals.Children.Add(pay);
        _issues = Validation.Check(W, _list, _entries, App.Db.ExportOptions, long.TryParse(App.Db.Setting("minwage"), out var m) ? m : 0);
        var errors = _issues.Count(i => i.IsError);
        var (mark, hue) = errors > 0 ? ("\uE783", "red") : _issues.Count > 0 ? ("\uE7BA", "amber") : ("\uE73E", "green");
        var icon = (TextBlock)((StackPanel)_check.Content).Children[0]; icon.Text = mark; icon.Paint(TextBlock.ForegroundProperty, hue + ".Strong");
        _check.SetResourceReference(Control.BackgroundProperty, hue + ".Soft"); _check.SetResourceReference(Control.ForegroundProperty, hue + ".Strong");
        ((TextBlock)((StackPanel)_check.Content).Children[1]).Text = _entries.Count == 0 ? "بررسی" : errors > 0 ? Reports.Fa($"{errors} خطا") : _issues.Count > 0 ? Reports.Fa($"{_issues.Count} هشدار") : "بدون خطا";
    }

    public void FocusFirst()
    {
        if (_entries.Count == 0) { FocusMonths(); return; }
        if (_grid.CurrentCell.Item is ListEntry e && _entries.Contains(e)) Go(_entries.IndexOf(e), _grid.CurrentCell.Column); else Go(0, _grid.Columns[3]);
    }
    private void FocusMonths()
    {
        if (_months.SelectedItem is { } s && _months.ItemContainerGenerator.ContainerFromItem(s) is ListBoxItem i) i.Focus(); else _months.Focus();
    }

    // ---------- months ----------

    private void NewList()
    {
        if (Forms.List(W, null) is not { } l) return;
        _list = l; Refresh(); AddPeople();
    }
    private void EditList() { if (_list is not null) { Forms.List(W, _list); Refresh(); } }

    private static (int, int) After(MonthlyList l) => l.Month == 12 ? (l.Year + 1, 1) : (l.Year, l.Month + 1);

    private void NextMonth()
    {
        if (_list is null) { NewList(); return; }
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        var (y, m) = After(_list);
        if (App.Db.Lists(W.Id).FirstOrDefault(l => (l.Year, l.Month, l.ListNo) == (y, m, _list.ListNo)) is { } there)
        {
            _list = there; Refresh();
            _main.Say(Reports.Fa($"لیست {there.MonthName} {there.Year} از قبل ساخته شده بود و باز شد."));
            return;
        }
        var left = _entries.Count(e => e.EndDate != "");
        _list = App.Db.CopyList(W, _list, y, m, _list.ListNo);
        Refresh(); FocusFirst();
        _main.Say(Reports.Fa($"لیست {_list.MonthName} {_list.Year} با {_entries.Count} نفر ساخته شد." + (left > 0 ? $" {left} نفر که ترک کار کرده بودند منتقل نشدند." : "")));
    }

    private void NextMonthAll()
    {
        var plan = App.Db.Workshops().Select(w => (w, l: App.Db.Lists(w.Id).FirstOrDefault())).Where(x => x.l is not null).ToList();
        if (plan.Count == 0) return;
        if (!Ui.Confirm("ساختن ماه بعد برای همهٔ کارگاه‌ها", Reports.Fa("برای هر کارگاه، از روی آخرین لیستش ماه بعد ساخته می‌شود:\n\n") +
            string.Join("\n", plan.Select(x => { var (y, m) = After(x.l!); return Reports.Fa($"• {x.w.Name}: {Jalali.MonthNames[m - 1]} {y}"); })), "بساز")) return;
        App.Db.InTransaction(() =>
        {
            foreach (var (w, last) in plan)
            {
                var (y, m) = After(last!);
                // A workshop can have several lists in one month; carry all of them over.
                foreach (var l in App.Db.Lists(w.Id).Where(l => (l.Year, l.Month) == (last!.Year, last.Month))) App.Db.CopyList(w, l, y, m, l.ListNo);
            }
        });
        _list = null; Refresh();
        _main.Say(Reports.Fa($"ماه بعد برای {plan.Count} کارگاه ساخته شد."));
    }

    private void DeleteList()
    {
        if (_list is null || !Ui.Confirm("حذف لیست", Reports.Fa($"لیست {_list.Display} با {_entries.Count} نفر حذف شود؟ مشخصات خود افراد باقی می‌ماند. پیش از حذف، پشتیبان گرفته می‌شود."), "حذف کن", Tone.Delete)) return;
        App.Backups.Create(App.Db, "before-delete", out _);
        App.Db.Delete(_list); _list = null; Refresh();
        _main.Say("لیست حذف شد. برای برگرداندن، از «انتقال و پشتیبان» استفاده کنید.");
    }

    // ---------- people in the list ----------

    private void AddPeople()
    {
        if (_list is null) { NewList(); return; }
        var added = 0;
        var people = App.Db.PersonRows();
        void Add(Person p)
        {
            if (_entries.Any(e => e.PersonId == p.Id)) { _main.Say($"«{p.FullName}» در این لیست هست."); return; }
            var entry = App.Db.NewEntry(W, _list!, p, _entries.Count + 1);
            App.Db.Save(entry);
            entry.PropertyChanged += OnChanged;
            _entries.Add(entry); added++;
            Remember(); _grid.Items.Refresh(); Totals();
        }
        Pickers.Show("افزودن نفر به لیست", "نام، شماره بیمه یا کد ملی را بنویسید و Enter بزنید.",
            q => new PeopleFilter(q).Apply(people.Where(r => _entries.All(e => e.PersonId != r.Person.Id))),
            r => ($"{r.Person.FirstName} {r.Person.LastName}", $"{r.Person.FatherName}   {r.Person.InsuranceNo}"), r => Add(r.Person), true, extra: ("ثبت بیمه‌شدهٔ جدید", Key.F3, typed => { if (Forms.Person(null, typed) is { } p) { Add(p); AddPeople(); } }));
        if (added > 0) Go(_entries.Count - added, _grid.Columns[3]);
    }

    private void RemoveRows()
    {
        var rows = _grid.SelectedCells.Select(c => c.Item).OfType<ListEntry>().Distinct().ToList();
        if (_list is null || rows.Count == 0 || !_grid.IsKeyboardFocusWithin) return;
        App.Db.InTransaction(() => { foreach (var r in rows) { App.Db.Delete(r); r.PropertyChanged -= OnChanged; _entries.Remove(r); } App.Db.Renumber(_entries); });
        Remember(); _grid.Items.Refresh(); Totals();
        _main.Say((rows.Count == 1 ? $"«{rows[0].Person.FullName}»" : Reports.Fa($"{rows.Count} نفر")) + " از لیست حذف شد. برگرداندن: Ctrl+Z");
        FocusFirst();
    }

    private void FillDown()
    {
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        if (CurrentEntry is not { } from || _grid.CurrentCell.Column is not { IsReadOnly: false } column) return;
        var p = typeof(ListEntry).GetProperty(column.SortMemberPath)!;
        var value = p.GetValue(from);
        var rows = _entries.Skip(_entries.IndexOf(from) + 1).ToList();
        Batch(e => p.SetValue(e, value), rows);
        _main.Say(Reports.Fa($"«{column.Header}» برای {rows.Count} ردیف پایین یکی شد. برگرداندن: Ctrl+Z"));
    }

    private void PickJob()
    {
        if (CurrentEntry is not { } e || Pickers.Job(e.JobCode) is not { } j) return;
        Batch(x => { x.JobCode = j.Code; x.JobTitle = j.Title; }, [e]);
        if (e.Person.JobCode == "") { e.Person.JobCode = j.Code; e.Person.JobTitle = j.Title; App.Db.Save(e.Person); }
    }

    private void EditPerson()
    {
        if (CurrentEntry is not { } e) return;
        var row = _entries.IndexOf(e);
        if (Forms.Person(e.Person) is null) return;
        Load(_list); Go(row, _grid.Columns[3]);
    }

    private void Raise()
    {
        if (_entries.Count == 0 || Forms.Raise() is not { } r) return;
        Batch(e => e.DailyWage = Money.Percent(e.DailyWage, 100 + r.Percent) + r.Fixed, _entries);
        _main.Say(Reports.Fa($"دستمزد روزانهٔ {_entries.Count} نفر تغییر کرد. برگرداندن: Ctrl+Z"));
    }

    // ---------- checking and output ----------

    private void Check()
    {
        _grid.CommitEdit(DataGridEditingUnit.Row, true); Totals();
        if (_list is null) return;
        if (_issues.Count == 0) { Ui.Done("همه چیز درست است", "در این لیست خطایی پیدا نشد. حالا می‌توانید فایل بیمه را بسازید."); return; }
        Pickers.Show("نتیجهٔ بررسی", "روی هر مورد Enter بزنید تا به همان ردیف بروید. تا خطاها رفع نشوند فایل بیمه ساخته نمی‌شود.",
            q => _issues.OrderByDescending(i => i.IsError).Where(i => Pickers.Matches(q, i.Subject, i.Message)).ToList(), i => ((i.IsError ? "⛔ " : "⚠ ") + i.Message, i.Subject),
            i =>
            {
                if (i.Subject == "کارگاه") { if (Forms.Workshop(W).Workshop is not null) _main.ReloadAll(0); return; }
                var row = _entries.FindIndex(e => i.Subject.StartsWith($"{e.Row}. ") || i.Subject.Contains(e.Person.FullName));
                Go(row, _grid.Columns[3]);
                if (row >= 0 && !new[] { "روز", "دستمزد", "کارکرد", "ترک کار", "شروع به کار", "شغل", "مبلغ" }.Any(i.Message.Contains)) _grid.Dispatcher.BeginInvoke(EditPerson, DispatcherPriority.Background);
            });
    }

    private void Print()
    {
        if (_list is null) return;
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        ReportWindow.Show(ReportWindow.ForList(W, _list, _entries));
    }

    private static string? PickFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "فایل بیمه کجا ذخیره شود؟ (فلش یا یک پوشه)", InitialDirectory = App.Db.Setting("exportfolder") };
        if (d.ShowDialog() != true) return null;
        App.Db.SetSetting("exportfolder", d.FolderName);
        return d.FolderName;
    }

    private void Export()
    {
        if (_list is null) return;
        _grid.CommitEdit(DataGridEditingUnit.Row, true); Totals();
        if (_issues.Any(i => i.IsError)) { Check(); return; }
        if (_issues.Count > 0 && Ui.Ask(Tone.Warning, "چند هشدار هست", string.Join("\n", _issues.Take(12).Select(i => $"• {i.Subject}: {i.Message}")), "با همین وضع بساز", "اول بررسی می‌کنم") != 0) return;
        if (PickFolder() is not { } folder) return;
        // Each list gets its own folder, so one month never overwrites another.
        var target = Path.Combine(folder, Safe($"{W.Code}-{W.ContractRow}-{_list.Year}-{_list.Month:00}-{_list.ListNo}"));
        TaminFiles.Export(target, W, _list, _entries, App.Db.ExportOptions);
        // Read the files back: what the branch gets must equal what is on screen.
        var back = TaminFiles.ImportFile(TaminFiles.FindPairs(target)[0]);
        if (back.Entries.Count != _entries.Count || back.Entries.Sum(e => e.Insurable) != _entries.Sum(e => e.Insurable)) throw new IOException("فایل ساخته شد اما با لیست یکی نیست. آن را به شعبه ندهید و دوباره بسازید.");
        if (Ui.Ask(Tone.Done, "فایل بیمه آماده است", $"دو فایل DSKKAR00 و DSKWOR00 ساخته و دوباره خوانده و کنترل شد:\n{target}\n\nهمین دو فایل را در سامانهٔ تأمین اجتماعی بارگذاری کنید یا به شعبه بدهید.", "باز کردن پوشه", "بستن") == 0)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { target } });
    }
    private static string Safe(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));

    private void ExportAll()
    {
        if (_list is null) return;
        var jobs = App.Db.Workshops().SelectMany(w => App.Db.Lists(w.Id).Where(l => (l.Year, l.Month) == (_list.Year, _list.Month)).Select(l => (w, l, e: App.Db.Entries(w, l)))).ToList();
        var bad = jobs.Where(j => Validation.Check(j.w, j.l, j.e, App.Db.ExportOptions).Any(i => i.IsError)).ToList();
        var good = jobs.Except(bad).ToList();
        if (Ui.Ask(Reports.Fa($"فایل بیمهٔ {_list.MonthName} {_list.Year} برای همهٔ کارگاه‌ها"), Reports.Fa($"{good.Count} لیست آماده است.") + (bad.Count == 0 ? "" : "\n\nاین‌ها خطا دارند و ساخته نمی‌شوند:\n" + string.Join("\n", bad.Select(j => $"• {j.w.Display} - لیست {j.l.ListNo}"))),
            good.Count > 0 ? ["بساز", "انصراف"] : ["بستن"]) != 0 || good.Count == 0 || PickFolder() is not { } folder) return;
        foreach (var (w, l, e) in good) TaminFiles.Export(Path.Combine(folder, Safe($"{w.Code}-{w.ContractRow}-{l.Year}-{l.Month:00}-{l.ListNo}")), w, l, e, App.Db.ExportOptions);
        _main.Say(Reports.Fa($"فایل {good.Count} لیست، هر کدام در پوشهٔ خودش ساخته شد."));
    }

    private string? SaveAs(string filter, string name)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = Safe(name) };
        return d.ShowDialog() == true ? d.FileName : null;
    }
    private void ToExcel()
    {
        if (_list is null || SaveAs("Excel|*.xlsx", $"{W.Name} {_list.MonthName} {_list.Year}.xlsx") is not { } f) return;
        Excel.Export(f, $"{_list.MonthName} {_list.Year}", _entries); _main.Say("فایل اکسل ساخته شد.");
    }
    private void FromExcel()
    {
        if (_list is null) return;
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Excel|*.xlsx", Title = "فایلی با ستون‌های خروجی اکسل همین برنامه" };
        if (d.ShowDialog() != true) return;
        var rows = Excel.Import(d.FileName);
        if (!Ui.Confirm("ورود از اکسل", Reports.Fa($"{rows.Count} ردیف خوانده شد. ردیف افراد موجود به‌روز و افراد جدید اضافه می‌شوند. برگرداندن: Ctrl+Z"), "وارد کن")) return;
        App.Db.InTransaction(() =>
        {
            var n = _entries.Count;
            foreach (var r in rows)
            {
                r.Person = App.Db.MergePerson(r.Person); r.PersonId = r.Person.Id; r.ListId = _list.Id;
                if (_entries.FirstOrDefault(e => e.PersonId == r.PersonId) is { } old) { r.Id = old.Id; r.Row = old.Row; } else r.Row = ++n;
                App.Db.Save(r);
            }
        });
        _undo.Push(_last);
        Bind(App.Db.Entries(W, _list)); _main.Say(Reports.Fa($"{rows.Count} ردیف از اکسل وارد شد."));
    }
    private void ToXml()
    {
        if (_list is null || SaveAs("XML|*.xml", "Support.xml") is not { } f) return;
        OldData.WriteXml(f, _entries.Select(e => (e.Person, App.Db.Extra(e.PersonId)))); _main.Say("فایل اطلاعات تکمیلی ساخته شد.");
    }
}
