using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ListYar.Core;

namespace ListYar.App;

/// <summary>
/// The app's colours. Each hue has three shades: Solid carries white text, Strong is for text and icons, Soft is a background for Strong.
/// Blue is lists, teal people, orange workshops, purple reports, green money and safety, amber warnings, red only errors and deleting.
/// </summary>
public static class Palette
{
    public sealed record Hue(string Name, int Solid, int Light, int LightSoft, int Dark, int DarkSoft);
    public static readonly Hue[] Hues =
    [
        new("blue", 0x1F6FB2, 0x17609C, 0xE3EFFA, 0x8CC4F2, 0x1B3A56), new("teal", 0x0F766E, 0x0B5F58, 0xD9F3EF, 0x5FD4C4, 0x12403C),
        new("orange", 0xC2410C, 0x9A3412, 0xFDE9DC, 0xFDAF7B, 0x4F2A17), new("purple", 0x7C3AED, 0x6D28D9, 0xEEE6FD, 0xC4AEFB, 0x3A2A63),
        new("green", 0x15803D, 0x166534, 0xDDF3E4, 0x7BDB9A, 0x17402A), new("slate", 0x475569, 0x3B4A5E, 0xE6EBF1, 0xB6C3D3, 0x333F4D),
        new("amber", 0xB45309, 0x854D0E, 0xFDF0CC, 0xF7CF6B, 0x4A3810), new("red", 0xC62828, 0xA61B1B, 0xFCE4E4, 0xFF9C96, 0x55221F)
    ];
    public static Color Rgb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    private static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public static void Apply(ResourceDictionary r)
    {
        var contrast = SystemParameters.HighContrast;
        var dark = !contrast && r["TextFillColorPrimaryBrush"] is SolidColorBrush t && t.Color.R > 128;
        foreach (var h in Hues)
        {
            r[h.Name + ".Solid"] = Brush(contrast ? SystemColors.HighlightColor : Rgb(h.Solid));
            r[h.Name + ".Strong"] = Brush(contrast ? SystemColors.WindowTextColor : Rgb(dark ? h.Dark : h.Light));
            r[h.Name + ".Soft"] = Brush(contrast ? SystemColors.WindowColor : Rgb(dark ? h.DarkSoft : h.LightSoft));
        }
        void Set(string key, int light, int night, Color system) => r[key] = Brush(contrast ? system : Rgb(dark ? night : light));
        Set("OnSolid", 0xFFFFFF, 0xFFFFFF, SystemColors.HighlightTextColor);
        Set("Canvas", 0xF1F5FA, 0x171D24, SystemColors.WindowColor);
        Set("Surface", 0xFFFFFF, 0x212932, SystemColors.WindowColor);
        Set("Line", 0xD3DEE9, 0x3A4653, SystemColors.WindowTextColor);
        Set("Zebra", 0xF6F9FD, 0x262F39, SystemColors.WindowColor);
        Set("Nav.Back", 0x0D3A61, 0x0B2238, SystemColors.WindowColor);
        Set("Nav.Text", 0xE8F1F9, 0xDCE8F3, SystemColors.WindowTextColor);
        Set("Nav.Over", 0x1B4F7C, 0x16385A, SystemColors.WindowColor);
        Set("Nav.Selected", 0xFFFFFF, 0x1F6FB2, SystemColors.HighlightColor);
        Set("Nav.SelectedText", 0x0D3A61, 0xFFFFFF, SystemColors.HighlightTextColor);
        Brush hero = contrast ? Brush(SystemColors.HighlightColor) : new LinearGradientBrush(Rgb(0x0D3A61), Rgb(0x1A67A6), 20);
        hero.Freeze(); r["Hero"] = hero;
    }
}

/// <summary>A person's round badge: the colour belongs to the name, so the same person always looks the same.</summary>
public sealed class BadgeConverter : IValueConverter
{
    public static readonly BadgeConverter Colour = new(false), Letter = new(true);
    private static readonly Brush[] _colours = [.. Palette.Hues.Where(h => h.Name is not ("red" or "slate")).Select(h => { var b = new SolidColorBrush(Palette.Rgb(h.Solid)); b.Freeze(); return (Brush)b; })];
    private readonly bool _letter;
    private BadgeConverter(bool letter) => _letter = letter;
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        var name = v is Person x ? x.LastName + x.FirstName : v as string ?? "";
        return _letter ? name.Length > 0 ? name[..1] : "؟" : _colours[name.Sum(ch => ch) % _colours.Length];
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
