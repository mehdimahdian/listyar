using System.Globalization;

namespace ListYar.Core;

public static class Jalali
{
    private static readonly PersianCalendar Calendar = new();
    public static readonly string[] MonthNames =
        ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];

    public static (int Year, int Month) CurrentMonth => (Calendar.GetYear(DateTime.Today), Calendar.GetMonth(DateTime.Today));
    public static int DaysInMonth(int year, int month) => Calendar.GetDaysInMonth(year, month);

    /// <summary>Accepts 1405/7/1, 14050701 or two-digit 13xx years and returns yyyymmdd; null when it is not a real date.</summary>
    public static string? Parse(string? text)
    {
        var s = PersianText.Normalize(text);
        int y, m, d;
        var parts = s.Split('/', '-', '.');
        if (parts.Length == 3)
        {
            if (!int.TryParse(parts[0], out y) || !int.TryParse(parts[1], out m) || !int.TryParse(parts[2], out d)) return null;
        }
        else if (s.Length is 8 or 6 && s.All(char.IsAsciiDigit))
        {
            y = int.Parse(s[..^4]); m = int.Parse(s[^4..^2]); d = int.Parse(s[^2..]);
        }
        else return null;
        if (y is >= 0 and < 100) y += 1300;
        if (y is < 1250 or > 1500 || m is < 1 or > 12 || d < 1 || d > DaysInMonth(y, m)) return null;
        return $"{y:0000}{m:00}{d:00}";
    }

    public static string Display(string? yyyymmdd) =>
        yyyymmdd is { Length: 8 } s ? $"{s[..4]}/{s[4..6]}/{s[6..]}" : yyyymmdd ?? "";

    /// <summary>Tamin files hold two-digit years; 50-99 means 13xx and 00-49 means 14xx.</summary>
    public static int ExpandYear(int yy) => yy >= 100 ? yy : yy >= 50 ? 1300 + yy : 1400 + yy;
}
