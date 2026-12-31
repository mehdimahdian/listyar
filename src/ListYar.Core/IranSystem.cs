using System.Text;

namespace ListYar.Core;

/// <summary>
/// The Iran System DOS code page, laid out the way ListDisk writes it: letters are stored as
/// already-joined glyphs, and every run of non-digit characters is stored back to front.
/// Runs of digits keep their normal order, and the runs themselves stay in reading order.
/// </summary>
public static class IranSystem
{
    // letter -> isolated, final, initial, medial
    private static readonly Dictionary<char, byte[]> Glyphs = new()
    {
        ['آ'] = [0x8D, 0x8D, 0x8D, 0x8D], ['ئ'] = [0x8E, 0x8E, 0x8E, 0x8E], ['ء'] = [0x8F, 0x8F, 0x8F, 0x8F],
        ['ا'] = [0x90, 0x91, 0x90, 0x91], ['ب'] = [0x92, 0x92, 0x93, 0x93], ['پ'] = [0x94, 0x94, 0x95, 0x95],
        ['ت'] = [0x96, 0x96, 0x97, 0x97], ['ث'] = [0x98, 0x98, 0x99, 0x99], ['ج'] = [0x9A, 0x9A, 0x9B, 0x9B],
        ['چ'] = [0x9C, 0x9C, 0x9D, 0x9D], ['ح'] = [0x9E, 0x9E, 0x9F, 0x9F], ['خ'] = [0xA0, 0xA0, 0xA1, 0xA1],
        ['د'] = [0xA2, 0xA2, 0xA2, 0xA2], ['ذ'] = [0xA3, 0xA3, 0xA3, 0xA3], ['ر'] = [0xA4, 0xA4, 0xA4, 0xA4],
        ['ز'] = [0xA5, 0xA5, 0xA5, 0xA5], ['ژ'] = [0xA6, 0xA6, 0xA6, 0xA6], ['س'] = [0xA7, 0xA7, 0xA8, 0xA8],
        ['ش'] = [0xA9, 0xA9, 0xAA, 0xAA], ['ص'] = [0xAB, 0xAB, 0xAC, 0xAC], ['ض'] = [0xAD, 0xAD, 0xAE, 0xAE],
        ['ط'] = [0xAF, 0xAF, 0xAF, 0xAF], ['ظ'] = [0xE0, 0xE0, 0xE0, 0xE0], ['ع'] = [0xE1, 0xE2, 0xE4, 0xE3],
        ['غ'] = [0xE5, 0xE6, 0xE8, 0xE7], ['ف'] = [0xE9, 0xE9, 0xEA, 0xEA], ['ق'] = [0xEB, 0xEB, 0xEC, 0xEC],
        ['ک'] = [0xED, 0xED, 0xEE, 0xEE], ['گ'] = [0xEF, 0xEF, 0xF0, 0xF0], ['ل'] = [0xF1, 0xF1, 0xF3, 0xF3],
        ['م'] = [0xF4, 0xF4, 0xF5, 0xF5], ['ن'] = [0xF6, 0xF6, 0xF7, 0xF7], ['و'] = [0xF8, 0xF8, 0xF8, 0xF8],
        ['ه'] = [0xF9, 0xF9, 0xFB, 0xFA], ['ی'] = [0xFD, 0xFC, 0xFE, 0xFE],
    };
    private const byte LamAlef = 0xF2;
    private const char LamAlefMark = '\uFEFB';
    private const string JoinsOnlyToPrevious = "ادذرزژو\uFEFB";
    private const string NeverJoins = "آء";

    private static readonly string[] Decoded = BuildDecodeTable();

    private static string[] BuildDecodeTable()
    {
        var t = new string[256];
        for (var i = 0; i < 256; i++) t[i] = i < 0x80 ? ((char)i).ToString() : "?";
        for (var i = 0; i < 10; i++) t[0x80 + i] = ((char)('0' + i)).ToString();
        t[0x8A] = "،"; t[0x8B] = "ـ"; t[0x8C] = "؟"; t[0xFF] = " "; t[LamAlef] = "لا";
        foreach (var (letter, forms) in Glyphs)
            foreach (var f in forms) t[f] = letter.ToString();
        return t;
    }

    private static bool IsLetter(char c) => c == LamAlefMark || Glyphs.ContainsKey(c);
    private static bool AcceptsPrevious(char c) => IsLetter(c) && !NeverJoins.Contains(c);
    private static bool JoinsNext(char c) => AcceptsPrevious(c) && !JoinsOnlyToPrevious.Contains(c);

    public static byte[] Encode(string? text)
    {
        var s = PersianText.Normalize(text).Replace("لا", LamAlefMark.ToString());
        var bytes = new byte[s.Length];
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == LamAlefMark) bytes[i] = LamAlef;
            else if (Glyphs.TryGetValue(c, out var forms))
            {
                var prev = i > 0 && JoinsNext(s[i - 1]) && AcceptsPrevious(c);
                var next = i + 1 < s.Length && JoinsNext(c) && AcceptsPrevious(s[i + 1]);
                bytes[i] = forms[(prev ? 1 : 0) + (next ? 2 : 0)];
            }
            else bytes[i] = c switch
            {
                >= '0' and <= '9' => (byte)(0x80 + c - '0'),
                '،' => 0x8A, 'ـ' => 0x8B, '؟' => 0x8C,
                < '\x80' => (byte)c,
                _ => (byte)'?'
            };
        }
        ReverseTextRuns(bytes);
        return bytes;
    }

    public static string Decode(ReadOnlySpan<byte> data)
    {
        var bytes = data.ToArray();
        ReverseTextRuns(bytes);
        var sb = new StringBuilder(bytes.Length);
        foreach (var b in bytes) sb.Append(Decoded[b]);
        return sb.ToString().Trim();
    }

    private static void ReverseTextRuns(byte[] b)
    {
        static bool Digit(byte x) => x is >= 0x80 and <= 0x89;
        for (var i = 0; i < b.Length;)
        {
            if (Digit(b[i])) { i++; continue; }
            var start = i;
            while (i < b.Length && !Digit(b[i])) i++;
            Array.Reverse(b, start, i - start);
        }
    }
}
