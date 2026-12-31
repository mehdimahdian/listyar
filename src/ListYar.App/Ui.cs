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
    /// <summary>Table text: centred vertically, never spilling into the next column. A hue colours it until its cell is selected.</summary>
    public static Style CellText(string? hue = null, bool bold = false)
    {
        var s = new Style(typeof(TextBlock));
        s.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        s.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
        s.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 0)));
        if (bold) s.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
        if (hue is not null)
        {
            var plain = new DataTrigger { Binding = new Binding("IsSelected") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(DataGridCell), 1) }, Value = false };
            plain.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(hue + ".Strong")));
            s.Triggers.Add(plain);
        }
        return s;
    }

    /// <summary>The look every table shares.</summary>
    public static DataGrid Table(DataGrid g)
    {
        g.RowHeight = 36; g.AlternationCount = 2; g.BorderThickness = new(1);
        g.SetResourceReference(Control.BackgroundProperty, "Surface"); g.SetResourceReference(Control.BorderBrushProperty, "Line");
        g.SetResourceReference(DataGrid.RowBackgroundProperty, "Surface"); g.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "Zebra");
        g.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "Line");
        var head = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader), Application.Current.TryFindResource(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader)) as Style);
        head.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("blue.Soft")));
        head.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("blue.Strong")));
        head.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        g.ColumnHeaderStyle = head;
        return g;
    }

    /// <summary>A column with the person's coloured initial beside the name.</summary>
    public static DataGridTemplateColumn PersonColumn(string title, string path, double width)
    {
        var round = new FrameworkElementFactory(typeof(Border));
        round.SetValue(FrameworkElement.WidthProperty, 26.0); round.SetValue(FrameworkElement.HeightProperty, 26.0); round.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
        round.SetValue(Border.BorderBrushProperty, Brushes.White); round.SetValue(Border.BorderThicknessProperty, new Thickness(1.5)); round.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0)); round.SetBinding(Border.BackgroundProperty, new Binding("Person") { Converter = BadgeConverter.Colour });
        var letter = new FrameworkElementFactory(typeof(TextBlock));
        letter.SetBinding(TextBlock.TextProperty, new Binding("Person") { Converter = BadgeConverter.Letter }); letter.SetValue(TextBlock.ForegroundProperty, Brushes.White); letter.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        letter.SetValue(TextBlock.FontSizeProperty, 13.0); letter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); letter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        round.AppendChild(letter);
        var name = new FrameworkElementFactory(typeof(TextBlock));
        name.SetBinding(TextBlock.TextProperty, new Binding(path)); name.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        name.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        var line = new FrameworkElementFactory(typeof(DockPanel)); line.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0)); line.AppendChild(round); line.AppendChild(name);
        return new() { Header = title, Width = width, SortMemberPath = path, CanUserSort = true, IsReadOnly = true, ClipboardContentBinding = new Binding(path), CellTemplate = new DataTemplate { VisualTree = line } };
    }
    /// <summary>Swaps a text column for one drawn by a template, keeping its title, width and sorting.</summary>
    public static void Draw(DataGrid g, int column, string template)
    {
        var old = (DataGridTextColumn)g.Columns[column];
        g.Columns[column] = new DataGridTemplateColumn { Header = old.Header, Width = old.Width, SortMemberPath = old.SortMemberPath, CanUserSort = true, IsReadOnly = true, ClipboardContentBinding = old.Binding, CellTemplate = (DataTemplate)Res(template) };
    }

    /// <summary>An icon on a coloured tile, the app's main visual mark.</summary>
    public static Border Tile(string glyph, string hue, double size = 40, bool soft = false) => new Border
    {
        Width = size, Height = size, CornerRadius = new(size / 4), VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = glyph, FontFamily = (FontFamily)Res("Icons"), FontSize = size * .5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }.Paint(TextBlock.ForegroundProperty, soft ? hue + ".Strong" : "OnSolid")
    }.Paint(Border.BackgroundProperty, hue + (soft ? ".Soft" : ".Solid"));

    /// <summary>A tile with a title and an optional line under it.</summary>
    public static DockPanel Head(string glyph, string hue, UIElement title, UIElement? sub = null, double size = 40)
    {
        var p = new DockPanel(); p.Children.Add(Tile(glyph, hue, size).Margin(0, 0, 14, 0));
        var text = sub is null ? Stack(title) : Stack(title, sub); text.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(text);
        return p;
    }

    /// <summary>The coloured band at the top of a dialog.</summary>
    public static Border Band(string glyph, string hue, string title, string intro)
    {
        var h = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap }.Paint(TextBlock.ForegroundProperty, hue + ".Strong");
        var i = new TextBlock { Text = intro, TextWrapping = TextWrapping.Wrap, Visibility = intro == "" ? Visibility.Collapsed : Visibility.Visible }.Paint(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        return new Border { Padding = new(24, 16, 24, 16), Child = Head(glyph, hue, h, i, 44) }.Paint(Border.BackgroundProperty, hue + ".Soft");
    }

    /// <summary>The icon and colour that go with a subject, so a dialog looks like the page it belongs to.</summary>
    public static (string Glyph, string Hue) Look(string title) =>
        title.Contains("بررسی") ? ("\uE7BA", "amber") : title.Contains("دستمزد") ? ("\uE8C7", "green") : title.Contains("کارگاه") || title.Contains("بخش") ? ("\uE731", "orange") : title.Contains("شغل") ? ("\uE821", "purple") :
        title.Contains("تکمیلی") ? ("\uE8D4", "purple") : title.Contains("بیمه‌شده") || title.Contains("نفر") || title.Contains("گروهی") ? ("\uE716", "teal") : title.Contains("لیست") ? ("\uE787", "blue") : ("\uE70F", "blue");

    /// <summary>What an icon means decides its colour, so the same action has the same colour on every page.</summary>
    private static string HueOf(string glyph) => glyph switch
    {
        "\uE74D" => "red", "\uE749" or "\uE81C" or "\uE8D4" => "purple", "\uE74E" or "\uE9D5" or "\uE8C7" or "\uE9F9" or "\uE792" or "\uE88E" => "green",
        "\uE70F" or "\uE777" => "orange", "\uE762" or "\uE8FA" => "teal", "\uE894" => "slate", _ => "blue"
    };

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
        if (glyph is not null)
        {
            var i = Icon(glyph, 17).Margin(0, 0, 8, 0);
            if (!accent) i.Paint(TextBlock.ForegroundProperty, HueOf(glyph) + ".Strong");
            line.Children.Add(i);
        }
        line.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        if (keys is not null)
        {
            line.Children.Add(Keys(keys).Margin(8, 0, 0, 0));
        }
        var b = new Button { Content = line, Margin = new(0, 0, 6, 6), Padding = new(10, 7, 10, 7) };
        if (accent) b.Style("AccentButtonStyle");
        if (keys is { Length: > 0 }) b.ToolTip = Tip(text, keys);
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>A shortcut's name, printed only when the user has asked for that in the settings.</summary>
    public static TextBlock Keys(string keys)
    {
        var k = new TextBlock { Text = keys, FontSize = 11, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center }.Paint(UIElement.VisibilityProperty, "KeyHints");
        NumberSubstitution.SetSubstitution(k, NumberSubstitutionMethod.European);
        return k;
    }
    public static ToolTip Tip(string text, string keys)
    {
        var k = new TextBlock { Text = keys, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        NumberSubstitution.SetSubstitution(k, NumberSubstitutionMethod.European);
        return new() { FontFamily = (FontFamily)Res("AppFont"), FlowDirection = FlowDirection.RightToLeft, Content = Stack(new TextBlock { Text = text }, k) };
    }

    public static Border Card(params UIElement[] items) => new Border { Child = Stack(items), Margin = new(0, 0, 0, 12) }.Style("Card");

    public static Window Dialog(string title, UIElement content, double width)
    {
        var w = new Window
        {
            Title = title, Content = content, Width = width, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height - 20, FlowDirection = FlowDirection.RightToLeft,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, FontFamily = (FontFamily)Res("AppFont"), FontSize = 14
        };
        w.SetResourceReference(Control.BackgroundProperty, "Canvas");
        w.Language = System.Windows.Markup.XmlLanguage.GetLanguage("fa-IR");
        NumberSubstitution.SetCultureSource(w, NumberCultureSource.Text); NumberSubstitution.SetSubstitution(w, NumberSubstitutionMethod.NativeNational);
        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive) ?? Application.Current.MainWindow;
        if (owner is { IsLoaded: true } && owner != w) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !(Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true } or ComboBoxItem)) { e.Handled = true; w.Close(); } };
        return w;
    }

    private static (string Glyph, string Hue) Mark(Tone tone) => tone switch { Tone.Done => ("\uE73E", "green"), Tone.Warning => ("\uE7BA", "amber"), Tone.Error => ("\uE783", "red"), Tone.Delete => ("\uE74D", "red"), _ => ("\uE9CE", "blue") };

    /// <summary>Asks a question. The first choice is the default (Enter); Esc returns -1.</summary>
    public static int Ask(string title, string message, params string[] choices) => Ask(Tone.Question, title, message, choices);
    public static int Ask(Tone tone, string title, string message, params string[] choices)
    {
        var result = -1;
        Window w = null!;
        var buttons = new WrapPanel { Margin = new(24, 4, 24, 16) };
        for (var i = 0; i < choices.Length; i++)
        {
            var n = i;
            var b = Button(choices[i], () => { result = n; w.Close(); }, accent: i == 0 && tone != Tone.Delete);
            if (i == 0 && tone == Tone.Delete) b.Style("DeleteButton");
            b.IsDefault = i == 0; b.MinWidth = 96;
            buttons.Children.Add(b);
        }
        var (glyph, hue) = Mark(tone);
        w = Dialog(title, Stack(Band(glyph, hue, title, ""), new ScrollViewer { MaxHeight = 420, Margin = new(24, 16, 24, 14), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, LineHeight = 25 }.Paint(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush") }, buttons), 520);
        w.Loaded += (_, _) => (buttons.Children.Count > 0 ? buttons.Children[0] : null)?.Focus();
        w.ShowDialog();
        return result;
    }
    public static void Error(string title, string message) => Ask(Tone.Error, title, message, "متوجه شدم");
    public static void Done(string title, string message) => Ask(Tone.Done, title, message, "بسیار خوب");
    public static bool Confirm(string title, string message, string yes, Tone tone = Tone.Question) => Ask(tone, title, message, yes, "انصراف") == 0;
}

/// <summary>What kind of message a dialog carries; it sets the icon and colour.</summary>
public enum Tone { Question, Done, Warning, Error, Delete }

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
            if (f.Kind != FieldKind.Flag) cell.Children.Add(new TextBlock { Text = f.Label + (f.Required ? " *" : ""), FontWeight = FontWeights.SemiBold }.Margin(0, 0, 0, 4));
            if (f.Kind == FieldKind.Job)
            {
                var line = new DockPanel();
                void Pick()
                {
                    if (Pickers.Job(((TextBox)input).Text) is not { } j) return;
                    ((TextBox)input).Text = j.Code; f.JobPicked?.Invoke(j);
                    foreach (var (o, i, _) in inputs) if (o != f && i is TextBox t && o.Kind == FieldKind.Text && o.Label == "شرح شغل") t.Text = j.Title;
                }
                var b = new Button { Content = Ui.Icon("\uE721"), ToolTip = Ui.Tip("جستجوی شغل", "F4"), Margin = new(6, 0, 0, 0), IsTabStop = false };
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

        var inner = new DockPanel { Margin = new(24, 16, 10, 12) };
        var foot = Ui.Wrap(Ui.Button(save, Save, "\uE74E", "Ctrl+Enter", true), Ui.Button("انصراف", () => w.Close(), null, "Esc"));
        foot.Margin = new(0, 12, 0, 0);
        DockPanel.SetDock(foot, Dock.Bottom); inner.Children.Add(foot);
        DockPanel.SetDock(summary, Dock.Bottom); inner.Children.Add(summary);
        var (glyph, hue) = Ui.Look(title);
        var body = new DockPanel(); var top = Ui.Band(glyph, hue, title, intro);
        DockPanel.SetDock(top, Dock.Top); body.Children.Add(top); body.Children.Add(inner);
        inner.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = extra is null ? grid : Ui.Stack(grid, extra) });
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
        var list = new ListBox { Height = 380, Margin = new(0, 10, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch, ItemContainerStyle = (Style)Ui.Res("PickItem") }.Paint(Control.BackgroundProperty, "Surface").Paint(Control.BorderBrushProperty, "Line");
        VirtualizingPanel.SetIsVirtualizing(list, true);
        var status = Ui.Text(hint).Margin(2, 8, 0, 0);
        void Fill()
        {
            list.Items.Clear();
            foreach (var x in search(box.Text).Take(200))
            {
                var (main, side) = show(x);
                var line = new DockPanel { Tag = x };
                // The text belongs to the list, not to its row, so it has to be told to follow the selected row's colour.
                line.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) });
                System.Windows.Automation.AutomationProperties.SetName(line, $"{main} {side}");
                var s = new TextBlock { Text = side, Margin = new(12, 0, 0, 0) };
                // Shortcut names (marked left-to-right) keep the digits printed on the keyboard.
                if (side.StartsWith('\u200E')) { NumberSubstitution.SetSubstitution(s, NumberSubstitutionMethod.European); s.FlowDirection = FlowDirection.LeftToRight; s.Margin = new(0, 0, 12, 0); }
                s.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(s, Dock.Right); line.Children.Add(s);
                if ((x as Person ?? (x as PersonRow)?.Person) is { } p) line.Children.Add(Badge(p));
                line.Children.Add(new TextBlock { Text = main, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold });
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
        var body = Ui.Stack(box, list, status);
        if (extra is { } ex) body.Children.Add(Ui.Button(ex.Text, () => { w.Close(); ex.Do(box.Text); }, "\uE710", ex.Key.ToString()).Margin(0, 10, 0, 0));
        body.Margin = new(20);
        var (glyph, hue) = title.EndsWith('؟') ? ("\uE721", "blue") : Ui.Look(title);
        w = Ui.Dialog(title, Ui.Stack(Ui.Band(glyph, hue, title, ""), body), 640);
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

    private static Border Badge(Person p) => new()
    {
        Width = 28, Height = 28, CornerRadius = new(14), Margin = new(0, 0, 10, 0), BorderThickness = new(1.5), BorderBrush = Brushes.White, Background = (Brush)BadgeConverter.Colour.Convert(p, typeof(Brush), null, CultureInfo.InvariantCulture),
        Child = new TextBlock { Text = (string)BadgeConverter.Letter.Convert(p, typeof(string), null, CultureInfo.InvariantCulture), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
    };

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
