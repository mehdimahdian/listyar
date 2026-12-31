using System.Text;

namespace ListYar.Core;

public sealed record DbfField(string Name, char Type, int Length);

/// <summary>Minimal dBASE III table: character and integer numeric fields, which is all Tamin files use.</summary>
public sealed class DbfTable(IReadOnlyList<DbfField> fields)
{
    public IReadOnlyList<DbfField> Fields { get; } = fields;
    public List<byte[][]> Rows { get; } = [];
    public byte LanguageDriver { get; init; }

    public int IndexOf(string name)
    {
        for (var i = 0; i < Fields.Count; i++) if (Fields[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public string Text(byte[][] row, TextMode mode, params string[] names)
    {
        foreach (var n in names)
            if (IndexOf(n) is >= 0 and var i && TaminFiles.DecodeText(row[i], mode) is { Length: > 0 } s) return s;
        return "";
    }
    public long Number(byte[][] row, string name) =>
        decimal.TryParse(Code(row, name), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v)
            ? (long)Math.Round(v, MidpointRounding.AwayFromZero) : 0;
    /// <summary>ASCII values: codes, numbers and dates, which are never stored reversed.</summary>
    public string Code(byte[][] row, params string[] names)
    {
        foreach (var n in names)
            if (IndexOf(n) is >= 0 and var i && PersianText.Normalize(Encoding.ASCII.GetString(row[i]).Trim('\0', ' ')) is { Length: > 0 } s) return s;
        return "";
    }

    public void CheckLengths()
    {
        foreach (var row in Rows)
            for (var i = 0; i < Fields.Count; i++)
                if (row[i].Length > Fields[i].Length)
                    throw new InvalidDataException($"مقدار فیلد {Fields[i].Name} از {Fields[i].Length} نویسه بلندتر است.");
    }

    public void Save(string path, DateTime date)
    {
        CheckLengths();
        using var w = new BinaryWriter(File.Create(path));
        w.Write((byte)3);
        w.Write((byte)(date.Year % 100)); w.Write((byte)date.Month); w.Write((byte)date.Day);
        w.Write(Rows.Count);
        w.Write((ushort)(33 + 32 * Fields.Count));
        w.Write((ushort)(1 + Fields.Sum(f => f.Length)));
        w.Write(new byte[17]); w.Write(LanguageDriver); w.Write(new byte[2]);
        foreach (var f in Fields)
        {
            var name = new byte[11];
            Encoding.ASCII.GetBytes(f.Name).CopyTo(name, 0);
            w.Write(name); w.Write((byte)f.Type); w.Write(new byte[4]); w.Write((byte)f.Length); w.Write(new byte[15]);
        }
        w.Write((byte)0x0D);
        foreach (var row in Rows)
        {
            w.Write((byte)' ');
            for (var i = 0; i < Fields.Count; i++)
            {
                var f = Fields[i];
                var cell = new byte[f.Length];
                Array.Fill(cell, (byte)' ');
                row[i].CopyTo(cell, f.Type == 'N' ? f.Length - row[i].Length : 0);
                w.Write(cell);
            }
        }
        w.Write((byte)0x1A);
    }

    public static DbfTable Load(string path)
    {
        var b = File.ReadAllBytes(path);
        if (b.Length < 33) throw new InvalidDataException("فایل DBF ناقص است.");
        int count = BitConverter.ToInt32(b, 4), header = BitConverter.ToUInt16(b, 8), size = BitConverter.ToUInt16(b, 10);
        if (count < 0 || header < 33 || header > b.Length || size < 2) throw new InvalidDataException("سرآیند فایل DBF معتبر نیست.");
        var fields = new List<DbfField>();
        for (var p = 32; p + 32 <= header && b[p] != 0x0D; p += 32)
        {
            var len = Array.IndexOf(b, (byte)0, p, 11);
            fields.Add(new(Encoding.ASCII.GetString(b, p, (len < 0 ? p + 11 : len) - p), (char)b[p + 11], b[p + 16]));
        }
        if (1 + fields.Sum(f => f.Length) > size) throw new InvalidDataException("ساختار فیلدهای فایل DBF معتبر نیست.");
        var t = new DbfTable(fields) { LanguageDriver = b[29] };
        for (var r = 0; r < count; r++)
        {
            var p = header + r * size;
            if (p + size > b.Length) throw new InvalidDataException("فایل DBF ناقص است؛ تعداد رکوردها با سرآیند نمی‌خواند.");
            if (b[p] == (byte)'*') continue;
            p++;
            var row = new byte[fields.Count][];
            for (var i = 0; i < fields.Count; p += fields[i].Length, i++) row[i] = b[p..(p + fields[i].Length)];
            t.Rows.Add(row);
        }
        return t;
    }
}
