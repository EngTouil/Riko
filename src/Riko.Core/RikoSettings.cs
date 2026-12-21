using System.Text.Json;

namespace Riko.Core;

/// <summary>Everything the user can switch on or off. Saved as one small JSON file.</summary>
public sealed class RikoSettings
{
    public static readonly int[] BreakChoices = { 30, 45, 60 };

    /// <summary>False until the user has seen and saved the welcome window once.</summary>
    public bool FirstRunDone { get; set; }
    /// <summary>Short flights every few minutes and looking at the cursor.</summary>
    public bool Wandering { get; set; } = true;
    /// <summary>Falls asleep when the user is away from the PC.</summary>
    public bool IdleSleep { get; set; } = true;
    /// <summary>Nightcap and slower moves at night.</summary>
    public bool NightMode { get; set; } = true;
    /// <summary>Dances when sound is playing (reads the speaker level only).</summary>
    public bool MusicReaction { get; set; } = true;
    /// <summary>Tired when the CPU is busy, droopy on low battery.</summary>
    public bool PcReactions { get; set; } = true;
    public bool BreakReminder { get; set; } = true;
    public int BreakMinutes { get; set; } = 45;
    public bool StartWithWindows { get; set; } = true;
    /// <summary>When the mouse rests for 15 s, Riko sometimes borrows the cursor for a moment.</summary>
    public bool CursorThief { get; set; } = true;
    /// <summary>Peekaboo from the screen edge, staring and silent screen tapping.</summary>
    public bool Playful { get; set; } = true;
    /// <summary>Little 8-bit chirps.</summary>
    public bool Sounds { get; set; } = false;   // off until you turn it on
    /// <summary>Sound volume, 0–100. Quiet by default.</summary>
    public int Volume { get; set; } = 20;
    /// <summary>A little thought in a speech bubble when you go back to the desktop.</summary>
    public bool Quotes { get; set; } = true;
    /// <summary>Once you're close friends, Riko sometimes rides on your resting cursor.</summary>
    public bool RideCursor { get; set; } = true;
    /// <summary>Riko's own sound when you click it (separate from the 8-bit chirps).</summary>
    public bool ClickSound { get; set; } = true;
    /// <summary>
    /// Your own games (program names like "cs2.exe", comma separated). While one runs, Riko hides,
    /// like it does for anti-cheat programs and known games.
    /// </summary>
    public string MyGames { get; set; } = "";

    public RikoSettings Clone() => (RikoSettings)MemberwiseClone();

    /// <summary>Fixes values a hand-edited file could break.</summary>
    public void Normalize()
    {
        if (Array.IndexOf(BreakChoices, BreakMinutes) < 0) BreakMinutes = 45;
        Volume = Math.Clamp(Volume, 0, 100);
        MyGames ??= "";
        if (MyGames.Length > 2000) MyGames = MyGames[..2000];
    }
}

/// <summary>Loads and saves <see cref="RikoSettings"/>. A missing or broken file gives the defaults.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; }

    public SettingsStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\settings.json</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", "settings.json");

    public RikoSettings Load()
    {
        try
        {
            if (!File.Exists(Path)) return new RikoSettings();
            var settings = JsonSerializer.Deserialize<RikoSettings>(File.ReadAllText(Path), Options) ?? new RikoSettings();
            settings.Normalize();
            return settings;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new RikoSettings();
        }
    }

    /// <summary>Writes to a temporary file first, so a crash never leaves a half-written file.</summary>
    public void Save(RikoSettings settings)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
