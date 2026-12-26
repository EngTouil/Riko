using System.Text.Json;
using System.Text.Json.Nodes;

namespace Riko.Core;

/// <summary>
/// All of Riko's memories in one file (for a new PC), and back. The file is plain JSON:
/// { "app": "Riko", "version": 1, "saved": "...", "files": { "todo.json": {...}, ... } }
/// </summary>
public static class Backup
{
    /// <summary>The only files a backup may hold: nothing else is ever written.</summary>
    public static readonly string[] Files = { "settings.json", "mood.json", "todo.json", "flock.json", "garden.json", "home.json", "games.json", "seeds.json" };

    private const long TooBig = 20_000_000;

    public static string Create(string folder, DateTime now)
    {
        var files = new JsonObject();
        foreach (string name in Files)
        {
            string path = Path.Combine(folder, name);
            if (!File.Exists(path)) continue;
            try
            {
                files[name] = JsonNode.Parse(File.ReadAllText(path));
            }
            catch (JsonException)
            {
                // A damaged file isn't worth carrying to another PC.
            }
        }
        var all = new JsonObject { ["app"] = "Riko", ["version"] = 1, ["saved"] = now.ToString("s"), ["files"] = files };
        return all.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Checks a backup without changing anything. False if it isn't one of Riko's.</summary>
    public static bool TryRead(string path, out IReadOnlyDictionary<string, string> files)
    {
        var found = new Dictionary<string, string>();
        files = found;
        try
        {
            if (new FileInfo(path).Length > TooBig) return false;
            if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject all) return false;
            if (all["app"] is not JsonValue app || !app.TryGetValue(out string? name) || name != "Riko") return false;
            if (all["files"] is not JsonObject inside) return false;
            foreach (string file in Files)
                if (inside[file] is JsonObject content) found[file] = content.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            return found.Count > 0;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Puts the memories back. What was there before is kept next to it (todo.json.before-restore).</summary>
    public static void Restore(string folder, IReadOnlyDictionary<string, string> files)
    {
        Directory.CreateDirectory(folder);
        foreach (string name in Files)
        {
            if (!files.TryGetValue(name, out string? content)) continue;
            string path = Path.Combine(folder, name);
            if (File.Exists(path)) File.Copy(path, path + ".before-restore", overwrite: true);
            string temp = path + ".tmp";
            File.WriteAllText(temp, content);
            File.Move(temp, path, overwrite: true);
        }
    }
}

/// <summary>Reads "What's new" out of CHANGELOG.md.</summary>
public static class Changelog
{
    /// <summary>The title and the points of the newest version.</summary>
    public static (string Title, IReadOnlyList<string> Points) Latest(string markdown)
    {
        string title = "";
        var points = new List<string>();
        foreach (string raw in markdown.Split('\n'))
        {
            string line = raw.TrimEnd('\r', ' ');
            if (line.StartsWith("## "))
            {
                if (title.Length > 0) break;      // the next version: done
                title = line[3..];
            }
            else if (title.Length > 0 && line.StartsWith("- "))
            {
                points.Add(line[2..].Replace("**", "").Replace("`", ""));
            }
        }
        return (title, points);
    }
}
