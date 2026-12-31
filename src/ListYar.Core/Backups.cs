using Microsoft.Data.Sqlite;

namespace ListYar.Core;

/// <summary>What a backup file contains, read without changing it.</summary>
public sealed record BackupInfo(string Path, DateTime Time, long Size, int Workshops, int People, int Lists)
{
    public string Name => System.IO.Path.GetFileName(Path);

    /// <summary>Null when the file is damaged or is not a ListYar database.</summary>
    public static BackupInfo? Read(string path)
    {
        try
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            db.Open();
            object? Scalar(string sql) { using var c = db.CreateCommand(); c.CommandText = sql; return c.ExecuteScalar(); }
            if (Scalar("PRAGMA integrity_check") as string != "ok" || Convert.ToInt32(Scalar("PRAGMA user_version")) > Store.SchemaVersion) return null;
            int Count(string t) => Convert.ToInt32(Scalar("SELECT COUNT(*) FROM " + t));
            var f = new FileInfo(path);
            Count("ListEntry");
            return new(path, f.LastWriteTime, f.Length, Count("Workshop"), Count("Person"), Count("MonthlyList"));
        }
        catch (SqliteException) { return null; }
    }
}

/// <summary>Dated backups in one folder, with an optional second folder (a USB stick or a synced folder).</summary>
public sealed class Backups(string folder, Func<string> secondFolder, int keep = 60)
{
    public const string Extension = ".listyar";
    public string Folder { get; } = folder;

    public string Create(Store store, string reason, out string? warning)
    {
        Directory.CreateDirectory(Folder);
        var name = $"ListYar-{DateTime.Now:yyyyMMdd-HHmmss-fff}-{reason}{Extension}";
        var path = System.IO.Path.Combine(Folder, name);
        store.Backup(path);
        warning = null;
        var second = secondFolder();
        if (second != "")
        {
            try { Directory.CreateDirectory(second); File.Copy(path, System.IO.Path.Combine(second, name), true); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { warning = $"نسخهٔ دوم در «{second}» ذخیره نشد: {x.Message}"; }
        }
        // Only automatic ones are thinned out; those the user made by hand are kept.
        foreach (var old in Files().Where(f => f.Contains("-auto")).Skip(keep)) File.Delete(old);
        return path;
    }

    private IEnumerable<string> Files() => Directory.Exists(Folder)
        ? Directory.GetFiles(Folder, "ListYar-*" + Extension).OrderDescending(StringComparer.Ordinal) : [];

    /// <summary>First start of the Store edition: brings the data of the ordinary edition along. The old copy is left as it was.</summary>
    public static bool CarryOver(string from, string to, string database)
    {
        var source = System.IO.Path.Combine(from, database); var target = System.IO.Path.Combine(to, database);
        if (File.Exists(target) || !File.Exists(source) || BackupInfo.Read(source) is null) return false;
        Directory.CreateDirectory(to);
        var incoming = target + ".incoming";
        File.Delete(incoming);
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = source, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        using (var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = incoming, Pooling = false }.ToString())) { old.Open(); copy.Open(); old.BackupDatabase(copy); }
        var backups = System.IO.Path.Combine(from, "Backups");
        if (Directory.Exists(backups))
        {
            var folder = Directory.CreateDirectory(System.IO.Path.Combine(to, "Backups")).FullName;
            foreach (var f in Directory.GetFiles(backups, "ListYar-*" + Extension)) File.Copy(f, System.IO.Path.Combine(folder, System.IO.Path.GetFileName(f)), true);
        }
        File.Move(incoming, target);
        return true;
    }

    public bool HasToday => Files().Any(f => System.IO.Path.GetFileName(f).StartsWith($"ListYar-{DateTime.Now:yyyyMMdd}"));
    public List<BackupInfo> List() => [.. Files().Select(BackupInfo.Read).OfType<BackupInfo>()];

    /// <summary>Replaces the open database with a backup, after saving the current state. Returns the reopened store.</summary>
    public Store Restore(Store current, string backup)
    {
        if (BackupInfo.Read(backup) is null) throw new InvalidDataException("این فایل پشتیبان سالم نیست یا مربوط به این برنامه نیست. چیزی تغییر نکرد.");
        var target = current.FilePath;
        var incoming = target + ".incoming";
        File.Copy(backup, incoming, true);
        var safety = Create(current, "before-restore", out _);
        current.Dispose();
        try
        {
            File.Move(incoming, target, true);
            return new Store(target);
        }
        catch
        {
            File.Copy(safety, target, true);
            throw;
        }
        finally { File.Delete(incoming); }
    }
}
