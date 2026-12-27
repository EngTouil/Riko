using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Riko.Core;

/// <summary>
/// A small note about what went wrong, in %AppData%\Riko\crash.log. It never leaves the PC. It only says where in the
/// code it happened. The text of an error is left out on purpose: that can hold a task, a name or a folder.
/// </summary>
public static class CrashLog
{
    /// <summary>The newest notes stay, older ones go.</summary>
    public const int Kept = 20;
    private const string Line = "----------------------------------------";

    public static string PathIn(string folder) => Path.Combine(folder, "crash.log");

    public static string Note(Exception error, string version, string windows, DateTime now)
    {
        var note = new StringBuilder();
        note.AppendLine(CultureInfo.InvariantCulture, $"{now:yyyy-MM-dd HH:mm:ss}  Riko {version}  Windows {windows}");
        int depth = 0;
        for (Exception? e = error; e is not null && depth < 6; e = e.InnerException, depth++)
        {
            note.AppendLine(CultureInfo.InvariantCulture, $"{(depth == 0 ? "" : "because of ")}{e.GetType().FullName} (0x{e.HResult:X8})");
            foreach (StackFrame frame in new StackTrace(e, fNeedFileInfo: true).GetFrames().Take(40))
            {
                if (frame.GetMethod() is not { } method) continue;
                string where = frame.GetFileName() is { Length: > 0 } file ? $"  ({file[(file.LastIndexOfAny(['\\', '/']) + 1)..]}:{frame.GetFileLineNumber()})" : "";
                note.AppendLine(CultureInfo.InvariantCulture, $"   {method.DeclaringType?.FullName}.{method.Name}{where}");
            }
        }
        return note.ToString().Replace("\r\n", "\n");
    }

    /// <summary>Never throws: there is trouble enough.</summary>
    public static void Add(string path, string note)
    {
        try
        {
            var notes = File.Exists(path) ? File.ReadAllText(path).Split(Line + "\n", StringSplitOptions.RemoveEmptyEntries).ToList() : [];
            notes.Add(note);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Join(Line + "\n", notes.TakeLast(Kept)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }
}

/// <summary>After a crash Riko comes back by himself, but only once: when that one crashes too, he stays closed.</summary>
public static class CrashRule
{
    public const string AfterCrash = "--after-crash";

    public static bool ComesBack(IEnumerable<string> startedWith) => !startedWith.Contains(AfterCrash);
}
