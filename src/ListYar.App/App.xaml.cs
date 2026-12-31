using System.IO;
using System.Windows;
using System.Windows.Media;
using ListYar.Core;

namespace ListYar.App;

public partial class App : Application
{
    /// <summary>The portable edition ships a portable.txt beside the program and keeps its data there too.</summary>
    public static bool IsPortable { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.txt"));
    /// <summary>The Microsoft Store edition. Windows erases a Store app's AppData when it is removed, so its data lives in the user's own folder.</summary>
    public static bool IsStore { get; } = InPackage();
    private static readonly string LocalData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ListYar");
    public static string DataFolder { get; set; } = IsPortable ? Path.Combine(AppContext.BaseDirectory, "Data")
        : IsStore ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ListYar") : LocalData;

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int length, char[]? name);
    private static bool InPackage() { const int noPackage = 15700; var n = 0; return GetCurrentPackageFullName(ref n, null) != noPackage; }
    public static Store Db { get; set; } = null!;
    public static Backups Backups { get; private set; } = null!;
    private Mutex? _single;

    public static void OpenData()
    {
        Db = new Store(Path.Combine(DataFolder, "listyar.db"));
        Backups = new Backups(Path.Combine(DataFolder, "Backups"), () => Db.Setting("backup2"));
        ApplyTheme();
    }

    public static void ApplyTheme()
    {
        Current.ThemeMode = Db.Setting("theme") switch { "light" => ThemeMode.Light, "dark" => ThemeMode.Dark, _ => ThemeMode.System };
        Recolour();
        Current.Resources["KeyHints"] = KeyHints ? Visibility.Visible : Visibility.Collapsed;
    }
    /// <summary>Whether shortcut names are printed on the buttons. They are always in the tooltips and in the key guide.</summary>
    public static bool KeyHints => Db.Setting("keyhints") == "1";

    /// <summary>Windows' accent colour can be red, which would make every ordinary button look like a warning. Use blue throughout.</summary>
    private static void Recolour()
    {
        var res = Current.Resources;
        foreach (var k in _ours) res.Remove(k);
        _ours.Clear();
        Palette.Apply(res);
        if (SystemParameters.HighContrast) return;
        Color[] accents = [SystemColors.AccentColor, SystemColors.AccentColorLight1, SystemColors.AccentColorLight2, SystemColors.AccentColorLight3, SystemColors.AccentColorDark1, SystemColors.AccentColorDark2, SystemColors.AccentColorDark3];
        // From the lightest to the darkest, matching the order of the list above.
        Color[] blues = [C(0x1F6FB2), C(0x3D8FD1), C(0x6DB3EA), C(0xA3D2F7), C(0x17609C), C(0x114B7B), C(0x0B3457)];
        static Color C(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        foreach (var dictionary in res.MergedDictionaries) Walk(dictionary);

        void Walk(ResourceDictionary d)
        {
            foreach (var x in d.MergedDictionaries) Walk(x);
            foreach (var key in d.Keys)
            {
                Color? Swap(Color c)
                {
                    var i = Array.FindIndex(accents, a => (a.R, a.G, a.B) == (c.R, c.G, c.B));
                    return i < 0 ? null : Color.FromArgb(c.A, blues[i].R, blues[i].G, blues[i].B);
                }
                Brush brush;
                if (d[key] is SolidColorBrush s && Swap(s.Color) is { } solid) brush = new SolidColorBrush(solid) { Opacity = s.Opacity };
                else if (d[key] is LinearGradientBrush g && g.GradientStops.Any(x => Swap(x.Color) is not null))
                {
                    var copy = g.Clone();
                    foreach (var x in copy.GradientStops) x.Color = Swap(x.Color) ?? x.Color;
                    brush = copy;
                }
                else continue;
                brush.Freeze();
                res[key] = brush; _ours.Add(key);
            }
        }
    }
    private static readonly List<object> _ours = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, x) =>
        {
            x.Handled = true;
            Ui.Error("مشکلی پیش آمد", x.Exception is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException
                ? x.Exception.Message : "این کار انجام نشد. اطلاعات ذخیره‌شدهٔ شما سر جای خود است.\n\nجزئیات فنی: " + x.Exception.Message);
        };
        _single = new Mutex(true, @"Local\ListYar", out var first);
        if (!first) { Ui.Error("برنامه باز است", "برنامه همین حالا در یک پنجرهٔ دیگر باز است."); Shutdown(); return; }
        try
        {
            if (IsStore) Core.Backups.CarryOver(LocalData, DataFolder, "listyar.db");
            OpenData();
        }
        catch (Exception x)
        {
            Ui.Error("اطلاعات برنامه باز نشد", $"{x.Message}\n\nنسخه‌های پشتیبان در این پوشه هستند:\n{Path.Combine(DataFolder, "Backups")}");
            Shutdown(1);
            return;
        }
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(Recolour);
        (MainWindow = new MainWindow()).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Db is not null)
        {
            // One automatic backup per closing, so a day's work always has a copy.
            try { if (Db.Workshops().Count > 0) Backups.Create(Db, "auto", out _); } catch (Exception x) when (x is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException) { }
            Db.Dispose();
        }
        base.OnExit(e);
    }
}
