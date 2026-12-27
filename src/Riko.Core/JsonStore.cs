using System.Globalization;
using System.Text.Json;

namespace Riko.Core;

/// <summary>What the app does with every memory file, whatever is in it.</summary>
public interface IMemoryFile
{
    string Path { get; }
    /// <summary>The file was there, but it couldn't be read.</summary>
    bool WasDamaged { get; }
    /// <summary>The day of the copy that was put back for it, or null: there was no good copy.</summary>
    DateTime? CopyFrom { get; }
    void KeepCopy(DateTime today);
    void Close();
}

/// <summary>
/// One small JSON file in %AppData%\Riko. A missing file gives the defaults. A file that can't be read is never thrown
/// away: it is kept next to it (todo.json.broken), and the newest good copy of the last days takes its place.
/// </summary>
public abstract class JsonStore<T> : IMemoryFile where T : class, new()
{
    /// <summary>So many days, one copy each.</summary>
    public const int CopiesKept = 3;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private bool _unreadable;   // the file on disk is not what we work with, and there is no .broken of it yet
    private bool _closed;

    public string Path { get; }
    public bool WasDamaged { get; private set; }
    public DateTime? CopyFrom { get; private set; }

    protected JsonStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\<paramref name="file"/></summary>
    protected static string InAppData(string file) => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", file);

    /// <summary>Repairs values a hand-edited file could break (missing lists, numbers out of range).</summary>
    protected virtual void Repair(T data) { }

    public T Load()
    {
        WasDamaged = false;
        CopyFrom = null;
        if (!File.Exists(Path)) return new T();
        if (Read(Path, attempts: 25) is { } data) return data;       // up to 2 s: a virus scanner or a backup can have it open

        WasDamaged = _unreadable = true;
        data = new T();
        foreach (var (day, copy) in Copies())
        {
            if (Read(copy, attempts: 4) is not { } good) continue;
            (data, CopyFrom) = (good, day);
            break;
        }
        try { Save(data); }                                          // so it is good again, also if nothing changes today
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return data;
    }

    private T? Read(string path, int attempts)
    {
        while (true)
        {
            try
            {
                T? data = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
                if (data is not null) Repair(data);
                return data;
            }
            catch (IOException) when (--attempts > 0)
            {
                Thread.Sleep(80);
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Writes to a temporary file first, so a crash never leaves a half-written file.</summary>
    public void Save(T data)
    {
        if (_closed) return;
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        if (_unreadable)
        {
            if (File.Exists(Path)) File.Copy(Path, Path + ".broken", overwrite: true);
            _unreadable = false;
        }
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, Options));
        File.Move(temp, Path, overwrite: true);
    }

    /// <summary>From now on nothing is written: the file was replaced, and what we have in memory is old.</summary>
    public void Close() => _closed = true;

    // ------------------------------------------------------------------ a copy of every day

    private string CopyFolder => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path) ?? "", "copies");
    private string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>The newest first.</summary>
    private IEnumerable<(DateTime Day, string File)> Copies()
    {
        if (!Directory.Exists(CopyFolder)) return [];
        var found = new List<(DateTime Day, string File)>();
        foreach (string file in Directory.GetFiles(CopyFolder))         // no pattern: "todo.*.json" doesn't find them on every Windows
            if (DateTime.TryParseExact(System.IO.Path.GetFileName(file), $"'{Name}.'yyyy-MM-dd'.json'", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day))
                found.Add((day, file));
        return found.OrderByDescending(c => c.Day);
    }

    /// <summary>The first time each day: a copy of the file as it is now, so as you left it the day before. Only of a good file.</summary>
    public void KeepCopy(DateTime today)
    {
        try
        {
            string copy = System.IO.Path.Combine(CopyFolder, FormattableString.Invariant($"{Name}.{today:yyyy-MM-dd}.json"));
            if (_closed || _unreadable || File.Exists(copy) || !File.Exists(Path) || Read(Path, attempts: 4) is null) return;
            Directory.CreateDirectory(CopyFolder);
            File.Copy(Path, copy + ".tmp", overwrite: true);
            File.Move(copy + ".tmp", copy, overwrite: true);
            // Older ones, and those of a day that isn't there yet (the clock was wrong), make room.
            var all = Copies().ToList();
            foreach (var old in all.Where(c => c.Day > today.Date).Concat(all.Where(c => c.Day <= today.Date).Skip(CopiesKept))) File.Delete(old.File);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // No copy today. The file itself is fine.
        }
    }
}

/// <summary>What Riko says when he couldn't read his memories.</summary>
public static class DamagedFiles
{
    public static string? Words(IEnumerable<(string What, IMemoryFile File)> all)
    {
        var damaged = all.Where(a => a.File.WasDamaged).ToList();
        if (damaged.Count == 0) return null;
        var lines = damaged.Select(a => a.File.CopyFrom is { } day
            ? FormattableString.Invariant($"•  {a.What}: I put back my copy from {day:d MMM yyyy}. What you changed after that can be missing.")
            : $"•  {a.What}: I had no copy yet, so this starts fresh.");
        return $"""
            Oops! I couldn't read {(damaged.Count == 1 ? "one" : damaged.Count.ToString(CultureInfo.InvariantCulture))} of my memory files.

            {string.Join("\n", lines)}

            Nothing was thrown away: the damaged {(damaged.Count == 1 ? "file is" : "files are")} still in {System.IO.Path.GetDirectoryName(damaged[0].File.Path)}, with .broken at the end of the name.
            """.Replace("\r", "");
    }
}
