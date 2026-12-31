using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ListYar.Core;

namespace ListYar.App;

/// <summary>Shows amounts with separators and accepts Persian or Latin digits, with or without separators.</summary>
public sealed class NumberConverter : IValueConverter
{
    public static readonly NumberConverter Instance = new();
    public object Convert(object? v, Type t, object? p, CultureInfo c) => v is null ? "" : System.Convert.ToInt64(v).ToString("#,##0", CultureInfo.InvariantCulture);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) =>
        Ui.TryNumber(v as string, out var n) && (t != typeof(int) || n is >= int.MinValue and <= int.MaxValue) ? t == typeof(int) ? (object)(int)n : n : DependencyProperty.UnsetValue;
}

public static class Ui
{
    /// <summary>Table text: centred vertically, never spilling into the next column.</summary>
    public static Style CellText(bool faded = false)
    {
        var s = new Style(typeof(TextBlock));
        s.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        s.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
        s.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 0)));
        if (faded) s.Setters.Add(new Setter(UIElement.OpacityProperty, .72));
        return s;
    }

    public static bool TryNumber(string? text, out long n)
    {
        var s = PersianText.Normalize(text).Replace(",", "").Replace("٬", "").Replace("،", "").Replace(" ", "");
        n = 0;
        return s == "" || long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
    }

    public static object Res(string key) => Application.Current.FindResource(key);
    public static T Style<T>(this T e, string key) where T : FrameworkElement { e.SetResourceReference(FrameworkElement.StyleProperty, key); return e; }
    public static T Paint<T>(this T e, DependencyProperty p, string brush) where T : FrameworkElement { e.SetResourceReference(p, brush); return e; }
    public static T At<T>(this T e, int row = 0, int column = 0) where T : UIElement { Grid.SetRow(e, row); Grid.SetColumn(e, column); return e; }
    public static T Margin<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }

    public static TextBlock Text(string s, string style = "Dim") => new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap }.Style(style);
    public static TextBlock Icon(string glyph, double size = 16) => new() { Text = glyph, FontFamily = (FontFamily)Res("Icons"), FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    public static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var i in items) p.Children.Add(i); return p; }
    public static WrapPanel Wrap(params UIElement[] items) { var p = new WrapPanel(); foreach (var i in items) p.Children.Add(i); return p; }

    public static Button Button(string text, Action click, string? glyph = null, string? keys = null, bool accent = false)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph is not null) line.Children.Add(Icon(glyph).Margin(0, 0, 8, 0));
        line.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        if (keys is not null)
        {
            var k = new TextBlock { Text = keys, Opacity = .65, FontSize = 11, FlowDirection = FlowDirection.LeftToRight, Margin = new(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            NumberSubstitution.SetSubstitution(k, NumberSubstitutionMethod.European);
            line.Children.Add(k);
        }
        var b = new Button { Content = line, Margin = new(0, 0, 6, 6), Padding = new(10, 7, 10, 7) };
        if (accent) b.Style("AccentButtonStyle");
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => click();
        return b;
    }

    public static Border Card(params UIElement[] items) => new Border { Child = Stack(items), Margin = new(0, 0, 0, 12) }.Style("Card");

    public static Window Dialog(string title, UIElement content, double width)
    {
        var w = new Window
        {
            Title = title, Content = content, Width = width, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height - 20, FlowDirection = FlowDirection.RightToLeft,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, FontFamily = (FontFamily)Res("AppFont"), FontSize = 14
        };
        w.Language = System.Windows.Markup.XmlLanguage.GetLanguage("fa-IR");
        NumberSubstitution.SetCultureSource(w, NumberCultureSource.Text); NumberSubstitution.SetSubstitution(w, NumberSubstitutionMethod.NativeNational);
        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive) ?? Application.Current.MainWindow;
        if (owner is { IsLoaded: true } && owner != w) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !(Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true } or ComboBoxItem)) { e.Handled = true; w.Close(); } };
        return w;
    }

    /// <summary>Asks a question. The first choice is the default (Enter); Esc returns -1.</summary>
    public static int Ask(string title, string message, params string[] choices)
    {
        var result = -1;
        Window w = null!;
        var buttons = new WrapPanel { Margin = new(0, 20, 0, 0) };
        for (var i = 0; i < choices.Length; i++)
        {
            var n = i;
            var b = Button(choices[i], () => { result = n; w.Close(); }, accent: i == 0);
            b.IsDefault = i == 0;
            buttons.Children.Add(b);
        }
        var body = Stack(Text(title, "H2"), new ScrollViewer { MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Text(message).Margin(0, 10, 0, 0) }, buttons);
        body.Margin = new(24);
        w = Dialog(title, body, 500);
        w.Loaded += (_, _) => (buttons.Children.Count > 0 ? buttons.Children[0] : null)?.Focus();
        w.ShowDialog();
        return result;
    }
    public static void Error(string title, string message) => Ask(title, message, "متوجه شدم");
    public static bool Confirm(string title, string message, string yes) => Ask(title, message, yes, "انصراف") == 0;
}

public enum FieldKind { Text, Number, Date, Choice, Flag, Job }

public sealed record Field(string Label, FieldKind Kind, Func<string> Get, Action<string> Set)
{
    public string Hint { get; init; } = "";
    public bool Required { get; init; }
    public bool Wide { get; init; }
    public string[] Options { get; init; } = [];
    public bool FreeText { get; init; }
    /// <summary>Returns a problem in plain words, or null.</summary>
    public Func<string, string?>? Check { get; init; }
    /// <summary>For job fields: receives the chosen job's title.</summary>
    public Action<Job>? JobPicked { get; init; }
}

/// <summary>A form built from a list of fields. Enter goes to the next field and saves on the last one; Ctrl+Enter saves from anywhere.</summary>
public static class Form
{
    public static bool Show(string title, string intro, IReadOnlyList<Field> fields, string save = "ذخیره", Func<string?>? finish = null, UIElement? extra = null)
    {
        var ok = false;
        Window w = null!;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new());
        var inputs = new List<(Field F, Control Input, TextBlock Problem)>();
        int row = 0, column = 0;
        foreach (var f in fields)
        {
            if (f.Wide && column == 1) { row++; column = 0; }
            while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Control input = f.Kind switch
            {
                FieldKind.Choice => new ComboBox { ItemsSource = f.Options, IsEditable = f.FreeText, Text = f.Get(), SelectedItem = f.Options.Contains(f.Get()) ? f.Get() : null, HorizontalAlignment = HorizontalAlignment.Stretch },
                FieldKind.Flag => new CheckBox { Content = f.Label, IsChecked = f.Get() == "1" },
                _ => new TextBox { Text = f.Kind == FieldKind.Date ? Jalali.Display(f.Get()) : f.Get() }
            };
            System.Windows.Automation.AutomationProperties.SetName(input, f.Label);
            var problem = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed }.Paint(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
            var cell = new StackPanel { Margin = new(0, 0, 14, 12) };
            if (f.Kind != FieldKind.Flag) cell.Children.Add(new TextBlock { Text = f.Label + (f.Required ? " *" : "") }.Margin(0, 0, 0, 4));
            if (f.Kind == FieldKind.Job)
            {
                var line = new DockPanel();
                void Pick()
                {
                    if (Pickers.Job(((TextBox)input).Text) is not { } j) return;
                    ((TextBox)input).Text = j.Code; f.JobPicked?.Invoke(j);
                    foreach (var (o, i, _) in inputs) if (o != f && i is TextBox t && o.Kind == FieldKind.Text && o.Label == "شرح شغل") t.Text = j.Title;
                }
                var b = new Button { Content = "جستجو F4", Margin = new(6, 0, 0, 0), IsTabStop = false };
                b.Click += (_, _) => Pick();
                input.PreviewKeyDown += (_, e) => { if (e.Key == Key.F4) { e.Handled = true; Pick(); } };
                DockPanel.SetDock(b, Dock.Right); line.Children.Add(b); line.Children.Add(input); cell.Children.Add(line);
            }
            else cell.Children.Add(input);
            if (f.Hint != "") cell.Children.Add(Ui.Text(f.Hint).Margin(0, 3, 0, 0));
            cell.Children.Add(problem);
            Grid.SetRow(cell, row); Grid.SetColumn(cell, column);
            if (f.Wide) { Grid.SetColumnSpan(cell, 2); row++; } else if (column == 1) { row++; column = 0; } else column = 1;
            grid.Children.Add(cell);
            inputs.Add((f, input, problem));
        }

        static string Value(Field f, Control c)
        {
            var s = c switch { ComboBox x => x.IsEditable ? x.Text : x.SelectedItem as string ?? "", CheckBox x => x.IsChecked == true ? "1" : "0", TextBox x => x.Text, _ => "" };
            s = PersianText.Normalize(s);
            return f.Kind switch { FieldKind.Date => Jalali.Parse(s) ?? s, FieldKind.Number => s.Replace(",", "").Replace("٬", ""), _ => s };
        }
        static string? Problem(Field f, string v)
        {
            if (v == "") return f.Required ? "این مورد لازم است." : null;
            if (f.Kind == FieldKind.Date && Jalali.Parse(v) is null) return "تاریخ را مثل ۱۴۰۵/۰۷/۰۱ بنویسید.";
            if (f.Kind == FieldKind.Number && (!decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) || n < 0)) return "فقط عدد بنویسید.";
            if (f.Kind == FieldKind.Text && PersianText.HasForbidden(v)) return "نویسه‌های \" ' < > & در فایل بیمه مجاز نیست.";
            return f.Check?.Invoke(v);
        }
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new(0, 0, 0, 10) }.Paint(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        void Save()
        {
            Control? firstBad = null;
            foreach (var (f, input, problem) in inputs)
            {
                var p = Problem(f, Value(f, input));
                problem.Text = p ?? ""; problem.Visibility = p is null ? Visibility.Collapsed : Visibility.Visible;
                if (p is not null) firstBad ??= input;
            }
            if (firstBad is not null) { firstBad.Focus(); return; }
            foreach (var (f, input, _) in inputs) f.Set(Value(f, input));
            if (finish?.Invoke() is { } bad) { summary.Text = bad; summary.Visibility = Visibility.Visible; return; }
            ok = true; w.Close();
        }

        var body = new DockPanel { Margin = new(24, 20, 10, 12) };
        var foot = Ui.Wrap(Ui.Button(save, Save, "\uE74E", "Ctrl+Enter", true), Ui.Button("انصراف", () => w.Close(), null, "Esc"));
        foot.Margin = new(0, 12, 0, 0);
        DockPanel.SetDock(foot, Dock.Bottom); body.Children.Add(foot);
        DockPanel.SetDock(summary, Dock.Bottom); body.Children.Add(summary);
        var top = Ui.Stack(Ui.Text(title, "H1"), Ui.Text(intro).Margin(0, 4, 14, 14));
        DockPanel.SetDock(top, Dock.Top); body.Children.Add(top);
        body.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = extra is null ? grid : Ui.Stack(grid, extra) });
        w = Ui.Dialog(title, body, 720);
        w.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || Keyboard.FocusedElement is Button or ComboBoxItem) return;
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
            e.Handled = true;
            if (Keyboard.Modifiers == ModifierKeys.Control) { Save(); return; }
            var i = inputs.FindIndex(x => x.Input.IsKeyboardFocusWithin);
            if (i < 0 || i == inputs.Count - 1) Save(); else inputs[i + 1].Input.Focus();
        };
        foreach (var (_, input, _) in inputs) if (input is TextBox t) t.GotKeyboardFocus += (_, _) => t.SelectAll();
        w.Loaded += (_, _) => (inputs.FirstOrDefault(x => x.F.Required && x.F.Get() == "") is { Input: not null } first ? first.Input : inputs[0].Input).Focus();
        w.ShowDialog();
        return ok;
    }
}

/// <summary>Type to search, arrows to move, Enter to choose. Used for people, jobs and the command list.</summary>
public static class Pickers
{
    /// <param name="stayOpen">When true, Enter calls <paramref name="choose"/> and the window stays for the next search.</param>
    public static void Show<T>(string title, string hint, Func<string, IReadOnlyList<T>> search, Func<T, (string Main, string Side)> show, Action<T> choose,
        bool stayOpen = false, string start = "", (string Text, Key Key, Action<string> Do)? extra = null) where T : class
    {
        Window w = null!;
        var box = new TextBox { Text = start, FontSize = 17, Padding = new(10, 8, 10, 8) };
        System.Windows.Automation.AutomationProperties.SetName(box, title);
        var list = new ListBox { Height = 380, Margin = new(0, 10, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        VirtualizingPanel.SetIsVirtualizing(list, true);
        var status = Ui.Text(hint).Margin(2, 8, 0, 0);
        void Fill()
        {
            list.Items.Clear();
            foreach (var x in search(box.Text).Take(200))
            {
                var (main, side) = show(x);
                var line = new DockPanel { Tag = x };
                var s = new TextBlock { Text = side, Opacity = .7, Margin = new(12, 0, 0, 0) };
                // Shortcut names (marked left-to-right) keep the digits printed on the keyboard.
                if (side.StartsWith('\u200E')) NumberSubstitution.SetSubstitution(s, NumberSubstitutionMethod.European);
                DockPanel.SetDock(s, Dock.Right); line.Children.Add(s);
                line.Children.Add(new TextBlock { Text = main, TextTrimming = TextTrimming.CharacterEllipsis });
                list.Items.Add(line);
            }
            list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
        }
        void Choose()
        {
            if (list.SelectedItem is not DockPanel { Tag: T x }) return;
            if (!stayOpen) { w.Close(); choose(x); return; }
            choose(x);
            status.Text = $"«{show(x).Main}» اضافه شد. نفر بعدی را جستجو کنید یا Esc بزنید.";
            box.Text = ""; Fill(); box.Focus();
        }
        box.TextChanged += (_, _) => Fill();
        list.MouseDoubleClick += (_, _) => Choose();
        var body = Ui.Stack(Ui.Text(title, "H2").Margin(0, 0, 0, 10), box, list, status);
        if (extra is { } ex) body.Children.Add(Ui.Button(ex.Text, () => { w.Close(); ex.Do(box.Text); }, "\uE710", ex.Key.ToString()).Margin(0, 10, 0, 0));
        body.Margin = new(20);
        w = Ui.Dialog(title, body, 640);
        w.PreviewKeyDown += (_, e) =>
        {
            if (extra is { } k && e.Key == k.Key) { e.Handled = true; w.Close(); k.Do(box.Text); return; }
            var step = e.Key switch { Key.Down => 1, Key.Up => -1, Key.PageDown => 10, Key.PageUp => -10, _ => 0 };
            if (step != 0 && list.Items.Count > 0)
            {
                e.Handled = true;
                list.SelectedIndex = Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
                list.ScrollIntoView(list.SelectedItem);
            }
            else if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button) { e.Handled = true; Choose(); }
        };
        w.Loaded += (_, _) => { Fill(); box.Focus(); box.SelectAll(); };
        w.ShowDialog();
    }

    public static bool Matches(string query, params string[] texts)
    {
        var all = PersianText.Normalize(string.Join(' ', texts));
        return PersianText.Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(q => all.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    public static Job? Job(string start)
    {
        if (App.Db.JobCount() == 0)
        {
            Ui.Error("جدول شغل‌ها خالی است", "برای جستجوی شغل، یک بار جدول شغل‌ها را از لیست‌دیسک قدیمی یا فایل شعبه دریافت کنید:\nبخش «انتقال و پشتیبان» ← «آوردن اطلاعات قدیمی».\n\nتا آن زمان می‌توانید کد و شرح شغل را دستی بنویسید.");
            return null;
        }
        Job? result = null;
        Show("انتخاب شغل", "بخشی از نام یا کد شغل را بنویسید. کدهایی که حرف لاتین دارند، سخت و زیان‌آورند.", s => App.Db.FindJobs(s), j => (j.Title, j.Code), j => result = j, start: start);
        return result;
    }
}
