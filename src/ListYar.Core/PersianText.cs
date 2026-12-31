using System.Text;

namespace ListYar.Core;

public static class PersianText
{
    /// <summary>Unifies Arabic/Persian letter variants, digits and spacing so text compares and exports consistently.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var r = c switch
            {
                'ي' or 'ى' => 'ی', 'ك' => 'ک', 'ة' or 'ۀ' => 'ه', 'ؤ' => 'و', 'أ' or 'إ' or 'ٱ' => 'ا',
                >= '۰' and <= '۹' => (char)('0' + c - '۰'),
                >= '٠' and <= '٩' => (char)('0' + c - '٠'),
                '\u200C' or '\u00A0' or '\t' or '\r' or '\n' => ' ',
                _ => c
            };
            if (r is >= '\u064B' and <= '\u0655' or '\u200D' or '\u200E' or '\u200F' or '\uFEFF') continue;
            if (r == ' ' && (sb.Length == 0 || sb[^1] == ' ')) continue;
            sb.Append(r);
        }
        return sb.ToString().TrimEnd();
    }

    public static string Digits(string? text) => new(Normalize(text).Where(char.IsAsciiDigit).ToArray());

    public static bool HasForbidden(string? text) => text?.IndexOfAny(['"', '\'', '<', '>', '&', '‘', '’', '“', '”']) >= 0;
}
