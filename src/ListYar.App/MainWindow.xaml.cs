using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ListYar.Core;

namespace ListYar.App;

/// <summary>One thing the user can do. The same list feeds the shortcuts, the command search and the key guide.</summary>
public sealed record Command(string Group, string Title, Key Key, ModifierKeys Mods, Action Run)
{
    public string Keys => Key == Key.None ? "" : (Mods.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (Mods.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + Key switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(Key - Key.D0)).ToString(), Key.Return => "Enter", _ => Key.ToString()
    };
}

public interface IPage
{
    UIElement View { get; }
    string Status { get; }
    IEnumerable<Command> Commands { get; }
    void Refresh();
    void FocusFirst();
}

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly (string Title, string Glyph, string Hue, Func<IPage> Make)[] _pages;
    private readonly Dictionary<int, IPage> _made = [];
    private bool _loading;
    public Workshop? Workshop { get; private set; }
    public IPage? Current { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        _pages =
        [
            ("لیست ماهانه", "\uE787", "blue", () => new ListsPage(this)), ("بیمه‌شدگان", "\uE716", "teal", () => new PeoplePage(this)), ("کارگاه‌ها", "\uE731", "orange", () => new WorkshopsPage(this)),
            ("گزارش‌ها", "\uE749", "purple", () => new ReportsPage(this)), ("انتقال و پشتیبان", "\uE8B7", "green", () => new DataPage(this)), ("تنظیمات", "\uE713", "slate", () => new SettingsPage(this))
        ];
        for (var i = 0; i < _pages.Length; i++) Nav.Items.Add(NavItem(_pages[i].Title, _pages[i].Glyph, _pages[i].Hue, $"Ctrl+{i + 1}"));
        Tools.Items.Add(NavItem("جستجوی کارها", "\uE721", "slate", "Ctrl+K"));
        Tools.Items.Add(NavItem("راهنما", "\uE897", "slate", "F1"));
        // These two act like buttons, so nothing stays selected.
        void Tool() { var n = Tools.SelectedIndex; Tools.SelectedIndex = -1; if (n == 0) Palette(); else if (n == 1) Help(); }
        Tools.IsKeyboardFocusWithinChanged += (_, _) => { if (!Tools.IsKeyboardFocusWithin) Tools.SelectedIndex = -1; };
        Tools.PreviewMouseLeftButtonUp += (_, _) => Tool();
        Tools.PreviewKeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space && Keyboard.FocusedElement is ListBoxItem i) { e.Handled = true; Tools.SelectedItem = i; Tool(); } };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };
        Nav.SelectionChanged += (_, _) => { if (!_loading && Nav.SelectedIndex >= 0) Open(Nav.SelectedIndex, false); };
        WorkshopBox.SelectionChanged += (_, _) => { if (!_loading && WorkshopBox.SelectedItem is Workshop w) SelectWorkshop(w); };
        PreviewKeyDown += OnKeys;
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } f) Dispatcher.BeginInvoke(() => ImportAny(f[0])); };
        if (SystemParameters.WorkArea.Width < 1500) WindowState = WindowState.Maximized;
        Zoom();
        ReloadWorkshops();
        Loaded += (_, _) => Open(0);
    }

    private static ListBoxItem NavItem(string title, string glyph, string hue, string keys)
    {
        var line = new DockPanel();
        line.Children.Add(Ui.Tile(glyph, hue, 32).Margin(0, 0, 12, 0));
        var k = Ui.Keys(keys); DockPanel.SetDock(k, Dock.Right); line.Children.Add(k);
        line.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
        var item = new ListBoxItem { Content = line, ToolTip = Ui.Tip(title, keys) };
        System.Windows.Automation.AutomationProperties.SetName(item, title);
        return item;
    }

    public void Zoom()
    {
        var z = double.TryParse(App.Db.Setting("zoom", "100"), out var v) ? v / 100 : 1;
        Root.LayoutTransform = new ScaleTransform(z, z);
    }

    // ---------- navigation ----------

    public void Open(int page, bool focus = true)
    {
        var start = page is 0 or 1 or 3 && App.Db.Workshops().Count == 0;
        IPage p;
        if (start) p = new StartPage(this);
        else if (!_made.TryGetValue(page, out p!)) _made[page] = p = _pages[page].Make();
        Current = p;
        WorkshopBar.Visibility = !start && page is 0 or 3 && App.Db.Workshops().Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _loading = true; Nav.SelectedIndex = page; _loading = false;
        p.Refresh();
        Page.Content = p.View;
        Status.Text = p.Status;
        if (focus) Dispatcher.BeginInvoke(p.FocusFirst, DispatcherPriority.Input);
    }

    /// <summary>Rereads everything, after an import, a restore or a change to the workshops.</summary>
    public void ReloadAll(int page)
    {
        _made.Clear();
        ReloadWorkshops();
        Open(page);
    }

    public void ReloadWorkshops(long select = 0)
    {
        _loading = true;
        var all = App.Db.Workshops();
        if (select == 0) long.TryParse(App.Db.Setting("workshop"), out select);
        WorkshopBox.ItemsSource = all;
        Workshop = all.FirstOrDefault(w => w.Id == select) ?? all.FirstOrDefault();
        WorkshopBox.SelectedItem = Workshop;
        _loading = false;
    }

    public void SelectWorkshop(Workshop w)
    {
        Workshop = w;
        App.Db.SetSetting("workshop", w.Id.ToString());
        _loading = true; WorkshopBox.SelectedItem = WorkshopBox.Items.OfType<Workshop>().FirstOrDefault(x => x.Id == w.Id); _loading = false;
        Current?.Refresh();
    }

    // ---------- messages ----------

    public void Say(string message)
    {
        ToastText.Text = message; Toast.Visibility = Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(ToastText, System.Windows.Automation.AutomationLiveSetting.Polite);
        _toastTimer.Stop(); _toastTimer.Start();
    }

    /// <summary>Runs slow work off the screen thread while input is blocked, so the database is never used from two places.</summary>
    public async Task<T?> Work<T>(string message, Func<T> work) where T : class
    {
        BusyText.Text = message; Busy.Visibility = Visibility.Visible; Busy.Focus();
        try { return await Task.Run(work); }
        catch (Exception x) when (x is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException or System.Data.OleDb.OleDbException or System.Xml.XmlException or Microsoft.Data.Sqlite.SqliteException or ArgumentException)
        {
            Busy.Visibility = Visibility.Collapsed;
            Ui.Error("این کار انجام نشد", x.Message + "\n\nاطلاعات قبلی شما تغییری نکرده است.");
            return null;
        }
        finally { Busy.Visibility = Visibility.Collapsed; }
    }

    // ---------- keyboard ----------

    private IEnumerable<Command> General =>
    [
        .. _pages.Select((p, i) => new Command("رفتن به", p.Title, Key.D1 + i, ModifierKeys.Control, () => Open(i))),
        new("عمومی", "جستجوی همهٔ کارها", Key.K, ModifierKeys.Control, Palette),
        new("عمومی", "راهنمای کلیدها", Key.F1, ModifierKeys.None, Help),
        new("عمومی", "تعویض کارگاه", Key.O, ModifierKeys.Control, SwitchWorkshop),
        new("عمومی", "راه‌اندازی کارگاه جدید", Key.N, ModifierKeys.Control | ModifierKeys.Shift, () => NewWorkshop(null)),
        new("عمومی", "گرفتن پشتیبان همین حالا", Key.B, ModifierKeys.Control, BackupNow),
        new("عمومی", "آوردن اطلاعات قدیمی از پوشه", Key.None, ModifierKeys.None, ImportFolder),
        new("عمومی", "آوردن اطلاعات قدیمی از فایل", Key.None, ModifierKeys.None, ImportFile),
        new("عمومی", "بازیابی از پشتیبان", Key.None, ModifierKeys.None, () => Open(4))
    ];
    private IEnumerable<Command> AllCommands => (Current?.Commands ?? []).Concat(General);

    private void OnKeys(object sender, KeyEventArgs e)
    {
        if (Busy.Visibility == Visibility.Visible) { e.Handled = true; return; }
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var typing = Keyboard.FocusedElement is TextBox;
        foreach (var c in AllCommands)
        {
            if (c.Key == Key.None || c.Key != key || c.Mods != Keyboard.Modifiers) continue;
            // While a cell or box is being typed in, these belong to the text.
            if (typing && (key is Key.Delete or Key.Insert || (key == Key.Z && c.Mods == ModifierKeys.Control))) continue;
            e.Handled = true;
            c.Run();
            return;
        }
    }

    public void Palette()
    {
        var commands = AllCommands.Where(c => c.Title != "جستجوی همهٔ کارها").ToList();
        var workshops = App.Db.Workshops();
        var people = App.Db.PersonRows();
        Pickers.Show<Found>("چه کاری انجام شود؟", "بخشی از نام کار، کارگاه یا بیمه‌شده را بنویسید؛ Enter اجرا می‌کند.", q =>
        {
            var found = commands.Where(c => Pickers.Matches(q, c.Title, c.Group)).Select(c => new Found(c.Title, c.Keys == "" ? c.Group : "\u200E" + c.Keys, c.Run)).ToList();
            if (q.Trim().Length < 2) return found;
            found.AddRange(workshops.Where(w => Pickers.Matches(q, w.Display)).Select(w => new Found("کارگاه " + w.Display, "تعویض", () => { SelectWorkshop(w); Open(0); })));
            found.AddRange(new PeopleFilter(q).Apply(people).Take(30).Select(r => new Found(r.Person.FullName, r.Person.InsuranceNo, () => { if (Forms.Person(r.Person) is not null) Current?.Refresh(); })));
            return found;
        }, f => (f.Main, f.Side), f => f.Run());
    }
    private sealed record Found(string Main, string Side, Action Run);

    public void Help()
    {
        var body = new StackPanel { Margin = new(24) };
        body.Children.Add(Ui.Text("همهٔ کارها بدون ماوس هم انجام می‌شود. اگر کلیدی یادتان نبود Ctrl+K را بزنید و نام کار را بنویسید."));
        var list = new StackPanel();
        foreach (var g in AllCommands.Where(c => c.Key != Key.None).Concat(
            [new("در جدول‌ها", "رفتن به خانهٔ بعد", Key.Return, ModifierKeys.None, () => { }), new("در جدول‌ها", "ویرایش خانه (یا فقط شروع به نوشتن کنید)", Key.F2, ModifierKeys.None, () => { })]).GroupBy(c => c.Group))
        {
            list.Children.Add(Ui.Text(g.Key, "H2").Margin(0, 14, 0, 4));
            foreach (var c in g)
            {
                var line = new DockPanel { Margin = new(0, 2, 12, 2) };
                var k = new TextBlock { Text = c.Keys, FontWeight = FontWeights.SemiBold, FlowDirection = FlowDirection.LeftToRight };
                NumberSubstitution.SetSubstitution(k, NumberSubstitutionMethod.European);
                DockPanel.SetDock(k, Dock.Right); line.Children.Add(k); line.Children.Add(new TextBlock { Text = c.Title }); list.Children.Add(line);
            }
        }
        body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Ui.Dialog("راهنما", Ui.Stack(Ui.Band("\uE897", "blue", "راهنمای کلیدها", ""), body), 560).ShowDialog();
    }

    // ---------- things reachable from every page ----------

    public void SwitchWorkshop() => Pickers.Show("تعویض کارگاه", "نام، کد یا ردیف پیمان را بنویسید.",
        q => App.Db.Workshops().Where(w => Pickers.Matches(q, w.Name, w.Code, w.ContractRow, w.Employer)).ToList(), w => (w.Name, $"{w.Code} - {w.ContractRow}"), w => { SelectWorkshop(w); Open(0); },
        extra: ("کارگاه جدید", Key.F3, _ => NewWorkshop(null)));

    public void NewWorkshop(Workshop? template)
    {
        var (w, list) = Forms.Workshop(null, template);
        if (w is null) return;
        App.Db.SetSetting("workshop", w.Id.ToString());
        ReloadAll(0);
        Say(list is null ? $"کارگاه «{w.Name}» ثبت شد." : $"کارگاه «{w.Name}» و لیست {Reports.Fa(list.Display)} آماده است. با کلید Insert نفر اضافه کنید.");
    }

    public void BackupNow()
    {
        App.Backups.Create(App.Db, "manual", out var warning);
        Say(warning ?? "پشتیبان کامل گرفته شد.");
        if (Current is DataPage) Current.Refresh();
    }

    public void ImportFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "پوشهٔ لیست‌دیسک، پشتیبان قدیمی یا فلش را انتخاب کنید" };
        if (d.ShowDialog(this) == true) ImportAny(d.FolderName);
    }

    public void ImportFile()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "فایل قدیمی را انتخاب کنید", Filter = "همهٔ فایل‌های قابل خواندن|*.mdb;*.dbf;*.txt;*.xml;*.csv;*" + Backups.Extension };
        if (d.ShowDialog(this) == true) ImportAny(d.FileName);
    }

    public async void ImportAny(string path)
    {
        if (Path.GetExtension(path).Equals(Backups.Extension, StringComparison.OrdinalIgnoreCase)) { Restore(path); return; }
        if (await Work("در حال خواندن اطلاعات قدیمی…", () => OldData.Read(path)) is not { } data) return;
        var lists = data.Lists.Count;
        var known = data.Problems.Count == 0 ? "" : $"\n\n{Reports.Fa(data.Problems.Count)} مورد قابل خواندن نبود:\n" + string.Join("\n", data.Problems.Take(15).Select(p => "• " + p));
        var answer = Ui.Ask("اطلاعات قدیمی پیدا شد", Reports.Fa($"از: {string.Join("، ", data.Sources.Distinct())}\n\n" +
            $"• کارگاه: {data.Workshops.Concat(data.Lists.Select(l => l.Workshop)).DistinctBy(w => (w.Code, w.ContractRow)).Count()}\n• بیمه‌شده: {data.People.Concat(data.Lists.SelectMany(l => l.Entries).Select(e => e.Person)).DistinctBy(p => p.InsuranceNo + "|" + p.NationalCode).Count()}\n" +
            $"• لیست ماهانه: {lists}\n• سابقهٔ دستمزد: {data.Wages.Count}\n• کد شغل: {data.Jobs.Count}") + known + "\n\nفایل‌های قدیمی دست نمی‌خورند و پیش از شروع، پشتیبان گرفته می‌شود.",
            lists > 0 ? ["اضافه کن", "اضافه کن و لیست‌های تکراری را جایگزین کن", "انصراف"] : ["اضافه کن", "انصراف"]);
        if (answer < 0 || answer == (lists > 0 ? 2 : 1)) return;
        var report = await Work("در حال ذخیرهٔ اطلاعات…", () =>
        {
            App.Backups.Create(App.Db, "before-import", out _);
            return App.Db.Add(data, answer == 1);
        });
        if (report is null) return;
        ReloadAll(0);
        Ui.Done("انتقال انجام شد", Reports.Fa($"• {report.Workshops} کارگاه تازه\n• {report.People} بیمه‌شدهٔ تازه\n• {report.Lists} لیست ماهانه\n• {report.Jobs} کد شغل" +
            (report.SkippedLists > 0 ? $"\n\n{report.SkippedLists} لیست از قبل در برنامه بود و دست نخورد." : "")));
    }

    public async void Restore(string path)
    {
        if (await Work("در حال بررسی پشتیبان…", () => BackupInfo.Read(path) ?? throw new InvalidDataException("این فایل پشتیبان سالم نیست یا مربوط به این برنامه نیست.")) is not { } i) return;
        if (!Ui.Confirm("بازیابی پشتیبان", Reports.Fa($"این پشتیبان مربوط به {Shamsi(i.Time)} است و دارد:\n• {i.Workshops} کارگاه\n• {i.People} بیمه‌شده\n• {i.Lists} لیست ماهانه\n\n") +
            "اطلاعات فعلی برنامه با آن جایگزین می‌شود. پیش از آن، از وضع فعلی هم خودکار پشتیبان گرفته می‌شود تا بتوانید برگردید.", "بازیابی کن")) return;
        var file = App.Db.FilePath;
        try { App.Db = App.Backups.Restore(App.Db, path); }
        catch (Exception x) when (x is IOException or InvalidDataException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            // The previous data was put back; reopen it if it had already been closed.
            try { App.Db.Setting("theme"); } catch (InvalidOperationException) { App.Db = new Store(file); }
            Ui.Error("بازیابی انجام نشد", x.Message + "\n\nاطلاعات قبلی شما سر جای خود است.");
            return;
        }
        App.ApplyTheme(); Zoom(); ReloadAll(0);
        Say("پشتیبان بازیابی شد.");
    }

    public static string Shamsi(DateTime t)
    {
        var c = new System.Globalization.PersianCalendar();
        return $"{c.GetDayOfMonth(t)} {Jalali.MonthNames[c.GetMonth(t) - 1]} {c.GetYear(t)} ساعت {t:HH:mm}";
    }
}
