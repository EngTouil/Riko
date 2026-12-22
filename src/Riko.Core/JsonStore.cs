using System.Text.Json;

namespace Riko.Core;

/// <summary>
/// One small JSON file in %AppData%\Riko. A missing file gives the defaults. A file that can't be
/// read is never thrown away: the next save first keeps a copy next to it (todo.json.broken).
/// </summary>
public abstract class JsonStore<T> where T : class, new()
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private bool _unreadable;   // the file exists, but we started from the defaults instead

    public string Path { get; }

    protected JsonStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\<paramref name="file"/></summary>
    protected static string InAppData(string file) => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", file);

    /// <summary>Repairs values a hand-edited file could break (missing lists, numbers out of range).</summary>
    protected virtual void Repair(T data) { }

    public T Load()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                if (!File.Exists(Path)) return new T();
                T data = JsonSerializer.Deserialize<T>(File.ReadAllText(Path), Options) ?? new T();
                Repair(data);
                return data;
            }
            catch (IOException) when (attempt < 4)
            {
                Thread.Sleep(80);   // another program (a virus scanner, a backup) has it open for a moment
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                _unreadable = true;
                return new T();
            }
        }
    }

    /// <summary>Writes to a temporary file first, so a crash never leaves a half-written file.</summary>
    public void Save(T data)
    {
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
}
