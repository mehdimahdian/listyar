using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using ListYar.Core;

namespace ListYar.App;

/// <summary>What a first-time user sees: three clear ways to begin.</summary>
public sealed class StartPage : IPage
{
    private readonly List<Button> _choices = [];
    public UIElement View { get; }
    public string Status => "اطلاعات شما فقط روی همین رایانه ذخیره می‌شود و به جایی فرستاده نمی‌شود.";
    public IEnumerable<Command> Commands => [];
    public void Refresh() { }
    public void FocusFirst() => _choices[0].Focus();

    public StartPage(MainWindow main)
    {
        var body = new StackPanel { MaxWidth = 720, VerticalAlignment = VerticalAlignment.Center };
        // Old diskette, to a tidy list, to a finished file.
        var art = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (g, h) in new[] { ("\uE74E", "slate"), ("\uE72B", ""), ("\uE787", "blue"), ("\uE72B", ""), ("\uE73E", "green") })
            art.Children.Add(h == "" ? Ui.Icon(g, 18).Paint(TextBlock.ForegroundProperty, "OnSolid").Margin(9, 0, 9, 0) : Ui.Tile(g, h, 52, true));
        TextBlock White(string s, double size, FontWeight weight) => new TextBlock { Text = s, FontSize = size, FontWeight = weight, TextWrapping = TextWrapping.Wrap }.Paint(TextBlock.ForegroundProperty, "OnSolid");
        var hero = new DockPanel(); DockPanel.SetDock(art, Dock.Right); hero.Children.Add(art);
        hero.Children.Add(Ui.Stack(White("خوش آمدید", 27, FontWeights.Bold), White("لیست بیمه را اینجا آماده کنید و فایلش را تحویل دهید.", 15, FontWeights.Normal)).Margin(0, 0, 20, 0));
        body.Children.Add(new Border { CornerRadius = new(16), Padding = new(28, 24, 28, 24), Child = hero }.Paint(Border.BackgroundProperty, "Hero"));
        body.Children.Add(Ui.Text("از کجا شروع کنیم؟", "H1").Margin(4, 24, 0, 12));
        var old = OldFolders().FirstOrDefault();
        if (old is not null) Add("\uE8B5", "green", "لیست‌دیسک قدیمی روی این رایانه پیدا شد", $"همهٔ کارگاه‌ها، افراد و لیست‌های قبلی را از «{old}» بیاور.", () => main.ImportAny(old));
        Add("\uE731", "orange", "شروع یک کارگاه جدید", "مشخصات کارگاه را وارد کنید؛ لیست این ماه هم خودکار ساخته می‌شود.", () => main.NewWorkshop(null));
        Add("\uE838", "blue", "آوردن اطلاعات از لیست‌دیسک قدیمی", "پوشهٔ برنامهٔ قدیمی، پشتیبان آن یا فلشی که فایل‌های DSKKAR و DSKWOR دارد.", main.ImportFolder);
        Add("\uE777", "purple", "بازیابی پشتیبان همین برنامه", "اگر رایانه را عوض کرده‌اید، فایل پشتیبان را انتخاب کنید.", main.ImportFile);
        View = body;

        void Add(string glyph, string hue, string title, string text, Action go)
        {
            var line = new DockPanel();
            line.Children.Add(Ui.Tile(glyph, hue, 52).Margin(2, 0, 18, 0));
            line.Children.Add(Ui.Stack(Ui.Text(title, "H2"), Ui.Text(text).Margin(0, 3, 0, 0)));
            var b = new Button { Content = line, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new(14), Margin = new(0, 0, 0, 10) }.Paint(Control.BackgroundProperty, "Surface").Paint(Control.BorderBrushProperty, "Line");
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            b.Click += (_, _) => go();
            _choices.Add(b); body.Children.Add(b);
        }
    }

    public static IEnumerable<string> OldFolders()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        // Windows redirects an old program's writes under Program Files to VirtualStore, so the live data is usually there.
        string[] places = [Path.Combine(local, @"VirtualStore\Program Files (x86)\Tamin"), Path.Combine(local, @"VirtualStore\Program Files\Tamin"),
            @"C:\Program Files (x86)\Tamin", @"C:\Program Files\Tamin", @"C:\bimeh"];
        return places.Where(p => Directory.Exists(Path.Combine(p, "DataBase")) || Directory.Exists(Path.Combine(p, "Dbf")));
    }
}

/// <summary>A searchable table with a row of buttons; people and workshops both use it.</summary>
public abstract class TablePage<T> : IPage where T : class
{
    protected readonly MainWindow Main;
    protected readonly TextBox Search = new() { Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
    protected readonly DataGrid Grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Extended, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
    };
    private readonly TextBlock _count = Ui.Text("");
    private List<T> _all = [];
    public UIElement View { get; }
    public abstract string Status { get; }
    public abstract IEnumerable<Command> Commands { get; }
    protected abstract List<T> Load();
    protected abstract string[] Words(T x);
    protected abstract void Edit(T x);
    protected T? Selected => Grid.SelectedItem as T;

    /// <summary>Rows that match the search box; pages with more filters add them here.</summary>
    protected virtual List<T> Filter(List<T> all) => all.Where(x => Pickers.Matches(Search.Text, Words(x))).ToList();
    protected virtual void ClearFilters() => Search.Text = "";
    protected readonly WrapPanel Bar = new() { Margin = new(0, 12, 0, 4) }, Filters = new() { Margin = new(0, 0, 0, 10) };

    protected TablePage(MainWindow main, string title, string glyph, string hue, params (string Title, string Path, double Width)[] columns)
    {
        Main = main;
        Ui.Table(Grid); Search.ToolTip = Ui.Tip("جستجو", "Ctrl+F");
        foreach (var (t, p, w) in columns) Grid.Columns.Add(new DataGridTextColumn { Header = t, Binding = new Binding(p), ElementStyle = Ui.CellText(), Width = w > 0 ? w : new DataGridLength(1, DataGridLengthUnitType.Star) });
        System.Windows.Automation.AutomationProperties.SetName(Search, "جستجو"); System.Windows.Automation.AutomationProperties.SetName(Grid, title);
        var find = Ui.Wrap(Ui.Icon("\uE721", 20).Paint(TextBlock.ForegroundProperty, hue + ".Strong").Margin(2, 0, 10, 0), Search, _count.Margin(12, 6, 0, 0)); find.Margin = new(0, 0, 0, 10);
        var top = Ui.Stack(Ui.Head(glyph, hue, Ui.Text(title, "H1"), null, 46), Bar, find, Filters);
        var all = new DockPanel(); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); all.Children.Add(Grid);
        View = all;
        Search.TextChanged += (_, _) => Fill();
        Grid.SelectionChanged += (_, _) => Count();
        Search.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Down or Key.Enter) { e.Handled = true; FocusRow(); }
            else if (e.Key == Key.Escape) { e.Handled = true; ClearFilters(); }
        };
        Grid.MouseDoubleClick += (_, _) => { if (Selected is { } x) Edit(x); };
        Grid.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && Selected is { } x) { e.Handled = true; Edit(x); } };
    }

    protected void Fill()
    {
        var keep = Grid.SelectedIndex;
        var sort = Grid.Items.SortDescriptions.ToList();
        var rows = Filter(_all);
        Grid.ItemsSource = rows;
        foreach (var s in sort) Grid.Items.SortDescriptions.Add(s);
        Grid.SelectedIndex = rows.Count == 0 ? -1 : Math.Clamp(keep, 0, rows.Count - 1);
        Count();
    }
    private void Count() => _count.Text = Reports.Fa($"{Grid.Items.Count} از {_all.Count} مورد") + (Grid.SelectedItems.Count > 1 ? Reports.Fa($"  •  {Grid.SelectedItems.Count} مورد انتخاب شده") : "");
    protected IReadOnlyList<T> All => _all;
    public void Refresh() { _all = Load(); Fill(); }
    public void FocusFirst() { if (Grid.Items.Count > 0) FocusRow(); else Search.Focus(); }
    protected void FocusRow()
    {
        if (Grid.SelectedItem is not { } x) return;
        Grid.ScrollIntoView(x); Grid.UpdateLayout();
        Grid.CurrentCell = new DataGridCellInfo(x, Grid.Columns[0]);
        if (Grid.Columns[0].GetCellContent(x)?.Parent is DataGridCell c) c.Focus(); else Grid.Focus();
    }
    protected static Command Cmd(string group, string title, Key key, ModifierKeys mods, Action run) => new(group, title, key, mods, run);
    protected Command Find => new("جدول", "جستجو", Key.F, ModifierKeys.Control, () => { Search.Focus(); Search.SelectAll(); });
}

public sealed class WorkshopsPage : TablePage<Workshop>
{
    public WorkshopsPage(MainWindow main) : base(main, "کارگاه‌ها", "\uE731", "orange", ("نام کارگاه", "Name", 210), ("کد کارگاه", "Code", 120), ("ردیف پیمان", "ContractRow", 90), ("کارفرما", "Employer", 180), ("نشانی", "Address", 0))
    {
        Ui.Draw(Grid, 0, "WorkshopCell");
        foreach (var b in new[]
        {
            Ui.Button("کارگاه جدید", () => main.NewWorkshop(null), "\uE710", "Ctrl+N", true), Ui.Button("بخش یا پیمان تازه از روی این", Copy, "\uE8C8", "Ctrl+D"), Ui.Button("ویرایش", EditSelected, "\uE70F", "Enter"),
            Ui.Button("رفتن به لیست‌ها", Go, "\uE787", "F8"), Ui.Button("حذف", Delete, "\uE74D", "Delete")
        }) Bar.Children.Add(b);
    }

    public override string Status => "هر شرکت، شعبه یا پیمان یک ردیف است. برای چند پیمانِ یک کارگاه، کد یکسان و ردیف پیمان متفاوت بدهید.";
    public override IEnumerable<Command> Commands =>
    [
        Cmd("کارگاه‌ها", "کارگاه جدید", Key.N, ModifierKeys.Control, () => Main.NewWorkshop(null)), Cmd("کارگاه‌ها", "بخش یا پیمان تازه از روی این کارگاه", Key.D, ModifierKeys.Control, Copy),
        Cmd("کارگاه‌ها", "رفتن به لیست‌های این کارگاه", Key.F8, ModifierKeys.None, Go), Cmd("کارگاه‌ها", "حذف کارگاه", Key.Delete, ModifierKeys.None, Delete), Find
    ];
    protected override List<Workshop> Load() => App.Db.Workshops();
    protected override string[] Words(Workshop w) => [w.Name, w.Code, w.ContractRow, w.Employer, w.Address];
    protected override void Edit(Workshop w) { Forms.Workshop(w); Main.ReloadWorkshops(); Refresh(); FocusRow(); }
    private void EditSelected() { if (Selected is { } w) Edit(w); }
    private void Copy() { if (Selected is { } w) Main.NewWorkshop(w); }
    private void Go() { if (Selected is { } w) { Main.SelectWorkshop(w); Main.Open(0); } }
    private void Delete()
    {
        if (Selected is not { } w) return;
        var lists = App.Db.Lists(w.Id).Count;
        if (!Ui.Confirm("حذف کارگاه", Reports.Fa($"«{w.Name}» و {lists} لیست ماهانهٔ آن حذف شود؟ مشخصات افراد باقی می‌ماند و پیش از حذف پشتیبان گرفته می‌شود."), "حذف کن", Tone.Delete)) return;
        App.Backups.Create(App.Db, "before-delete", out _);
        App.Db.Delete(w); Main.ReloadAll(2); Main.Say("کارگاه حذف شد.");
    }
}

public sealed class ReportsPage : IPage
{
    private readonly MainWindow _main;
    private readonly ComboBox _list = new() { MinWidth = 260, DisplayMemberPath = "Display" };
    private readonly WrapPanel _buttons = new();
    public UIElement View { get; }
    public string Status => !App.KeyHints ? "هر گزارش را می‌توانید چاپ کنید یا به صورت PDF و اکسل ذخیره کنید." : "در پیش‌نمایش: Ctrl+P چاپ  •  Ctrl+S ذخیرهٔ PDF  •  Ctrl+E اکسل  •  Esc بستن";

    public ReportsPage(MainWindow main)
    {
        _main = main;
        System.Windows.Automation.AutomationProperties.SetName(_list, "لیست");
        _buttons.MaxWidth = 860; _buttons.HorizontalAlignment = HorizontalAlignment.Left;
        var pick = Ui.Wrap(new TextBlock { Text = "لیست:", VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0) }, _list); pick.Margin = new(0, 12, 0, 14);
        View = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Ui.Stack(Ui.Head("\uE749", "purple", Ui.Text("گزارش‌ها", "H1"), null, 46), pick, _buttons) };
        (string Glyph, string Hue)[] looks = [("\uE787", "blue"), ("\uE8A5", "green"), ("\uE8AB", "orange"), ("\uE8D4", "teal"), ("\uE9D2", "purple"), ("\uE716", "slate")];
        foreach (var (c, look) in Commands.Zip(looks))
        {
            var title = Ui.Text(c.Title, "H2"); title.FontSize = 15;
            var line = Ui.Head(look.Glyph, look.Hue, title, Ui.Keys(c.Keys), 52);
            var b = new Button { Content = line, Width = 400, MinHeight = 88, Padding = new(16, 12, 16, 12), Margin = new(0, 0, 12, 12), HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = Ui.Tip(c.Title, c.Keys) }
                .Paint(Control.BackgroundProperty, "Surface").Paint(Control.BorderBrushProperty, "Line");
            System.Windows.Automation.AutomationProperties.SetName(b, c.Title);
            b.Click += (_, _) => c.Run(); _buttons.Children.Add(b);
        }
    }
    private void Open(int first)
    {
        if (_main.Workshop is not { } w || _list.SelectedItem is not MonthlyList l) { _main.Say("اول یک لیست ماهانه بسازید."); return; }
        ReportWindow.Show(ReportWindow.ForList(w, l, App.Db.Entries(w, l)), first);
    }
    public IEnumerable<Command> Commands =>
    [
        new("گزارش‌ها", "لیست ماهانه (صورت دستمزد و حق بیمه)", Key.F7, ModifierKeys.None, () => Open(0)),
        new("گزارش‌ها", "خلاصه وضعیت برای تحویل به شعبه", Key.F8, ModifierKeys.None, () => Open(1)),
        new("گزارش‌ها", "ورود و خروج کارکنان", Key.F9, ModifierKeys.None, () => Open(2)),
        new("گزارش‌ها", "مشخصات افراد این لیست", Key.F10, ModifierKeys.None, () => Open(3)),
        new("گزارش‌ها", "خلاصهٔ سال این کارگاه", Key.F11, ModifierKeys.None, () => Open(4)),
        new("گزارش‌ها", "مشخصات همهٔ بیمه‌شدگان", Key.F12, ModifierKeys.None, () => ReportWindow.Show([("بیمه‌شدگان", () => Reports.People("همهٔ کارگاه‌ها", App.Db.People()))]))
    ];
    public void Refresh() { _list.ItemsSource = _main.Workshop is { } w ? App.Db.Lists(w.Id) : []; _list.SelectedIndex = 0; }
    public void FocusFirst() => _buttons.Children[0].Focus();
}

public sealed class DataPage : IPage
{
    private readonly MainWindow _main;
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column, Height = 250, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal };
    private readonly TextBlock _second = Ui.Text("");
    private readonly Button _first;
    public UIElement View { get; }
    public string Status => "با هر بار بستن برنامه، یک پشتیبان خودکار گرفته می‌شود.";
    public IEnumerable<Command> Commands => [new("پشتیبان", "بازیابی پشتیبان انتخاب‌شده", Key.R, ModifierKeys.Control, RestoreSelected), new("پشتیبان", "ذخیرهٔ پشتیبان در جای دلخواه", Key.S, ModifierKeys.Control, SaveCopy)];
    private sealed record Row(BackupInfo Info)
    {
        public string When => Reports.Fa(MainWindow.Shamsi(Info.Time));
        public string Kind => Info.Name.Contains("-auto") ? "خودکار" : Info.Name.Contains("-manual") ? "دستی" : Info.Name.Contains("before-restore") ? "پیش از بازیابی" : Info.Name.Contains("before-import") ? "پیش از انتقال" : "پیش از حذف";
        public string Contents => Reports.Fa($"{Info.Workshops} کارگاه، {Info.People} نفر، {Info.Lists} لیست");
        public string Size => Reports.Fa($"{Math.Max(1, Info.Size / 1024)} کیلوبایت");
    }

    public DataPage(MainWindow main)
    {
        _main = main;
        foreach (var (t, p, w) in new[] { ("زمان", "When", 230.0), ("نوع", "Kind", 130), ("محتوا", "Contents", 240), ("حجم", "Size", 120) }) _grid.Columns.Add(new DataGridTextColumn { Header = t, Binding = new Binding(p), ElementStyle = Ui.CellText(), Width = p == "Size" ? new DataGridLength(1, DataGridLengthUnitType.Star) : w });
        System.Windows.Automation.AutomationProperties.SetName(_grid, "پشتیبان‌ها"); Ui.Table(_grid);
        _grid.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; RestoreSelected(); } };
        _first = Ui.Button("انتخاب پوشه", main.ImportFolder, "\uE838", accent: true);
        View = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = Ui.Stack(Ui.Head("\uE8B7", "green", Ui.Text("انتقال و پشتیبان", "H1"), null, 46).Margin(0, 0, 0, 14),
                Ui.Card(Ui.Head("\uE838", "blue", Ui.Text("آوردن اطلاعات قدیمی", "H2"), null, 34),
                    Ui.Text("پوشهٔ لیست‌دیسک، پشتیبان قدیمی یا فلش را انتخاب کنید یا با ماوس روی پنجرهٔ برنامه بیندازید. نوع آن خودکار تشخیص داده می‌شود.").Margin(0, 10, 0, 12),
                    Ui.Wrap(_first, Ui.Button("انتخاب فایل", main.ImportFile, "\uE8E5"))),
                Ui.Card(Ui.Head("\uE777", "green", Ui.Text("پشتیبان‌ها", "H2"), null, 34), Ui.Text("برای برگشت به هر زمان، ردیف آن را انتخاب و «بازیابی» را بزنید. پیش از بازیابی، از وضع فعلی هم پشتیبان گرفته می‌شود.").Margin(0, 10, 0, 10),
                    Ui.Wrap(Ui.Button("پشتیبان بگیر", main.BackupNow, "\uE74E", "Ctrl+B", true), Ui.Button("بازیابی", RestoreSelected, "\uE777", "Ctrl+R"), Ui.Button("ذخیره در جای دلخواه", SaveCopy, "\uE792", "Ctrl+S"), Ui.Button("بازیابی از فایل", main.ImportFile, "\uE8E5")), _grid),
                Ui.Card(Ui.Head("\uE88E", "purple", Ui.Text("نسخهٔ دوم روی فلش یا پوشهٔ دیگر", "H2"), null, 34), _second.Margin(0, 10, 0, 10), Ui.Wrap(Ui.Button("انتخاب پوشهٔ دوم", Second, "\uE88E"), Ui.Button("بدون نسخهٔ دوم", () => { App.Db.SetSetting("backup2", ""); Refresh(); }))))
        };
    }
    public void Refresh()
    {
        var rows = App.Backups.List().Select(b => new Row(b)).ToList();
        _grid.ItemsSource = rows; _grid.SelectedIndex = rows.Count > 0 ? 0 : -1;
        _second.Text = App.Db.Setting("backup2") is { Length: > 0 } s ? $"هر پشتیبان در «{s}» هم کپی می‌شود." : "اگر رایانه خراب شود، پشتیبانِ روی همان رایانه هم از دست می‌رود. یک فلش یا پوشهٔ دیگر انتخاب کنید تا هر پشتیبان آنجا هم کپی شود.";
    }
    public void FocusFirst() => _first.Focus();
    private void RestoreSelected() { if (_grid.SelectedItem is Row r) _main.Restore(r.Info.Path); }
    private void SaveCopy()
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "پشتیبان لیست‌یار|*" + Backups.Extension, FileName = $"ListYar-{DateTime.Now:yyyyMMdd-HHmm}{Backups.Extension}" };
        if (d.ShowDialog() != true) return;
        App.Db.Backup(d.FileName); _main.Say("پشتیبان ذخیره و کنترل شد.");
    }
    private void Second()
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "پوشهٔ نسخهٔ دوم پشتیبان" };
        if (d.ShowDialog() == true) { App.Db.SetSetting("backup2", d.FolderName); Refresh(); _main.BackupNow(); }
    }
}

public sealed class SettingsPage : IPage
{
    private readonly MainWindow _main;
    private readonly ContentControl _host = new() { Focusable = false };
    private Control? _first;
    public UIElement View => _host;
    public string Status => "تنظیمات همان لحظه ذخیره می‌شود.";
    public IEnumerable<Command> Commands => [];
    public SettingsPage(MainWindow main) => _main = main;
    public void FocusFirst() => _first?.Focus();

    public void Refresh()
    {
        _first = null;
        var o = App.Db.ExportOptions;
        ComboBox Choice(string name, (string Text, string Value)[] options, string value, Action<string> set)
        {
            var c = new ComboBox { Width = 400, HorizontalAlignment = HorizontalAlignment.Left, ItemsSource = options.Select(x => x.Text).ToList(), SelectedIndex = Math.Max(0, Array.FindIndex(options, x => x.Value == value)), Margin = new(0, 4, 0, 14) };
            System.Windows.Automation.AutomationProperties.SetName(c, name);
            c.SelectionChanged += (_, _) => { set(options[c.SelectedIndex].Value); _main.Say("ذخیره شد."); };
            _first ??= c;
            return c;
        }
        void Option(Func<ExportOptions, ExportOptions> f) => App.Db.ExportOptions = f(App.Db.ExportOptions);
        var min = new TextBox { Width = 400, HorizontalAlignment = HorizontalAlignment.Left, Text = App.Db.Setting("minwage"), Margin = new(0, 4, 0, 14) };
        min.LostFocus += (_, _) => { if (Ui.TryNumber(min.Text, out var n) && n >= 0) App.Db.SetSetting("minwage", n == 0 ? "" : n.ToString()); else min.Text = App.Db.Setting("minwage"); };
        _host.Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = Ui.Stack(Ui.Head("\uE713", "slate", Ui.Text("تنظیمات", "H1"), null, 46).Margin(0, 0, 0, 14),
                Ui.Card(Ui.Head("\uE790", "purple", Ui.Text("ظاهر", "H2"), null, 34).Margin(0, 0, 0, 12), Ui.Text("اندازهٔ نوشته‌ها"), Choice("اندازه", [("معمولی", "100"), ("بزرگ", "115"), ("خیلی بزرگ", "130")], App.Db.Setting("zoom", "100"), v => { App.Db.SetSetting("zoom", v); _main.Zoom(); }),
                    Ui.Text("رنگ"), Choice("رنگ", [("مثل ویندوز", ""), ("روشن", "light"), ("تیره", "dark")], App.Db.Setting("theme"), v => { App.Db.SetSetting("theme", v); App.ApplyTheme(); }),
                    Ui.Text("نام کلیدهای میان‌بر"), Choice("نام کلیدها", [("فقط با نگه داشتن ماوس روی دکمه‌ها", ""), ("همیشه روی دکمه‌ها", "1")], App.Db.Setting("keyhints"), v => { App.Db.SetSetting("keyhints", v); App.ApplyTheme(); })),
                Ui.Card(Ui.Head("\uE73E", "green", Ui.Text("بررسی لیست", "H2"), null, 34).Margin(0, 0, 0, 12), Ui.Text("حداقل دستمزد روزانهٔ سال (ریال) - اگر خالی باشد بررسی نمی‌شود"), min),
                Ui.Card(Ui.Head("\uE74E", "orange", Ui.Text("قالب فایل بیمه", "H2"), null, 34), Ui.Text("اگر شعبه یا سامانه مشکلی نگفته، به این بخش دست نزنید.").Margin(0, 10, 0, 12),
                    Ui.Text("نوشتار فارسی"), Choice("نوشتار", [("ایران‌سیستم - مثل لیست‌دیسک (پیشنهادی)", "IranSystem"), ("ویندوز ۱۲۵۶", "Windows1256")], o.Text.ToString(), v => Option(x => x with { Text = Enum.Parse<TextMode>(v) })),
                    Ui.Text("طول فیلدها"), Choice("طول", [("مثل لیست‌دیسک ۲٫۷ (پیشنهادی)", "ListDisk"), ("سند ۱۳۹۲ - برای شماره بیمهٔ ده‌رقمی", "Document1392")], o.Widths.ToString(), v => Option(x => x with { Widths = Enum.Parse<WidthMode>(v) })),
                    Ui.Text("نوع فایل"), Choice("نوع", [("DBF (پیشنهادی)", "0"), ("متنی TXT", "1")], o.AsText ? "1" : "0", v => Option(x => x with { AsText = v == "1" }))),
                Ui.Card(Ui.Head("\uE946", "blue", Ui.Text("دربارهٔ برنامه", "H2"), null, 34), Ui.Text($"لیست‌یار نسخهٔ {Reports.Fa(typeof(App).Assembly.GetName().Version!.ToString(3))} - نرم‌افزار آزاد با مجوز MIT.\nاین برنامه مستقل است و به سازمان تأمین اجتماعی وابسته نیست. اطلاعات شما فقط روی همین رایانه است:\n{App.DataFolder}").Margin(0, 6, 0, 0)))
        };
    }
}
