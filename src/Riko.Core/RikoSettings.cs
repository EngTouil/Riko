using System.Text.Json.Serialization;

namespace Riko.Core;

/// <summary>How Riko is in general. Quiet also switches off tricks, sounds and talking (see <see cref="RikoSettings.Effective"/>).</summary>
public enum Temper { Quiet, Normal, Playful }

/// <summary>How often Riko shares a thought.</summary>
public enum HowOften { Rarely, Sometimes, Often }

/// <summary>Everything the user can switch on or off. Saved as one small JSON file.</summary>
public sealed class RikoSettings
{
    public static readonly int[] BreakChoices = { 30, 45, 60 };
    public static readonly int[] NapChoices = { 3, 5, 10, 30 };

    /// <summary>False until the user has seen and saved the welcome window once.</summary>
    public bool FirstRunDone { get; set; }
    /// <summary>Short flights every few minutes and looking at the cursor.</summary>
    public bool Wandering { get; set; } = true;
    /// <summary>Quiet, Normal (playful for a few minutes after you play with it) or always Playful.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<Temper>))]
    public Temper Temper { get; set; } = Temper.Normal;
    /// <summary>Old setting (before 1.3.0), only read once: off becomes Quiet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Lively { get; set; }
    /// <summary>Stays on the taskbar instead of visiting windows.</summary>
    public bool TaskbarOnly { get; set; }
    /// <summary>The screen he lives on, by its name in Windows. Empty: the main one.</summary>
    public string Screen { get; set; } = "";
    /// <summary>Hides while a window fills the screen: maximized, or a fullscreen app or video. (Games always hide it.)</summary>
    public bool HideInFullscreen { get; set; } = true;
    /// <summary>Falls asleep when the user is away from the PC.</summary>
    public bool IdleSleep { get; set; } = true;
    /// <summary>Minutes away before Riko naps.</summary>
    public int NapMinutes { get; set; } = 5;
    /// <summary>Nightcap and slower moves at night.</summary>
    public bool NightMode { get; set; } = true;
    /// <summary>Night starts and ends at these hours (0–23); it can go past midnight.</summary>
    public int NightFrom { get; set; } = NightClock.DefaultStartHour;
    public int NightTo { get; set; } = NightClock.DefaultEndHour;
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
    /// <summary>All the little sounds.</summary>
    public bool Sounds { get; set; } = false;   // off until you turn it on
    /// <summary>Sound volume, 0–100. Quiet by default. (Another name in the file than before 1.8: the old beeps were much louder.)</summary>
    [JsonPropertyName("SoundVolume")]
    public int Volume { get; set; } = 50;
    /// <summary>Rain, the fire and the fish tank while you look at his room.</summary>
    public bool RoomSounds { get; set; } = true;
    /// <summary>A little thought in a speech bubble when you go back to the desktop.</summary>
    public bool Quotes { get; set; } = true;
    [JsonConverter(typeof(JsonStringEnumConverter<HowOften>))]
    public HowOften QuotesHowOften { get; set; } = HowOften.Sometimes;
    /// <summary>Only by hand in settings.json: draws the window the old, slower way, for a PC that shows black corners.</summary>
    public bool OldWindow { get; set; }
    /// <summary>Bored, he sometimes asks if you want to play a game. Once a day at most.</summary>
    public bool GameInvites { get; set; } = true;
    /// <summary>Letters and little gifts in his room, and rare moments. Off: nothing new comes, what you have stays.</summary>
    public bool Surprises { get; set; } = true;
    /// <summary>Once you're close friends, Riko sometimes rides on your resting cursor.</summary>
    public bool RideCursor { get; set; } = true;
    /// <summary>Riko's own sound when you click it (separate from the other sounds).</summary>
    public bool ClickSound { get; set; } = true;
    /// <summary>The song's own volume, 0–100.</summary>
    public int SongVolume { get; set; } = 100;
    /// <summary>A little ta-da when a focus session ends. Not chosen yet: follows <see cref="Sounds"/>.</summary>
    public bool? EndSound { get; set; }
    /// <summary>The app window in cocoa colors.</summary>
    public bool DarkMode { get; set; }
    /// <summary>
    /// Your own games (program names like "cs2.exe", comma separated). While one runs, Riko hides,
    /// like it does for anti-cheat programs and known games.
    /// </summary>
    public string MyGames { get; set; } = "";
    /// <summary>Extra safe: Riko closes completely when a game starts (instead of hiding).</summary>
    public bool CloseForGames { get; set; }

    /// <summary>What Riko calls you. Empty: you didn't say.</summary>
    public string UserName { get; set; } = "";
    /// <summary>Your birthday, without the year. 0: you didn't say.</summary>
    public int BirthMonth { get; set; }
    public int BirthDay { get; set; }
    public bool NewYear { get; set; } = true;
    public bool Ramadan { get; set; }
    public bool Eid { get; set; }
    /// <summary>Ramadan and Eid: this many days later (or earlier) than calculated.</summary>
    public int MoonShift { get; set; }

    /// <summary>
    /// What really applies. On Quiet, tricks, sounds and talking are off, whatever their own switches say;
    /// the switches keep their positions for when you go back to Normal.
    /// </summary>
    public RikoSettings Effective()
    {
        RikoSettings s = Clone();
        if (Temper != Temper.Quiet) return s;
        s.CursorThief = s.Playful = s.RideCursor = s.Quotes = s.GameInvites = s.Sounds = s.ClickSound = false;
        s.EndSound = false;
        return s;
    }

    /// <summary>Every switch as it was at the start, but not who you are, your games and the tour.</summary>
    public RikoSettings Reset()
    {
        var fresh = new RikoSettings
        {
            FirstRunDone = FirstRunDone, MyGames = MyGames, UserName = UserName, BirthMonth = BirthMonth, BirthDay = BirthDay,
            Ramadan = Ramadan, Eid = Eid, MoonShift = MoonShift,
        };
        fresh.Normalize();
        return fresh;
    }

    public RikoSettings Clone() => (RikoSettings)MemberwiseClone();

    /// <summary>Fixes values a hand-edited file could break.</summary>
    public void Normalize()
    {
        if (Array.IndexOf(BreakChoices, BreakMinutes) < 0) BreakMinutes = 45;
        if (Array.IndexOf(NapChoices, NapMinutes) < 0) NapMinutes = 5;
        Volume = Math.Clamp(Volume, 0, 100);
        SongVolume = Math.Clamp(SongVolume, 0, 100);
        NightFrom = Math.Clamp(NightFrom, 0, 23);
        NightTo = Math.Clamp(NightTo, 0, 23);
        if (!Enum.IsDefined(Temper)) Temper = Temper.Normal;
        if (!Enum.IsDefined(QuotesHowOften)) QuotesHowOften = HowOften.Sometimes;
        if (Lively == false && Temper == Temper.Normal) Temper = Temper.Quiet;
        Lively = null;
        EndSound ??= Sounds;
        MyGames ??= "";
        Screen = Screen is { Length: <= 32 } ? Screen : "";
        UserName = Hello.CleanName(UserName);
        if (BirthMonth is < 1 or > 12 || BirthDay < 1 || BirthDay > Birthdays.DaysIn(BirthMonth)) BirthMonth = BirthDay = 0;
        MoonShift = Math.Clamp(MoonShift, -Holidays.MaxShift, Holidays.MaxShift);
        if (MyGames.Length > 2000) MyGames = MyGames[..2000];
    }
}

/// <summary>%AppData%\Riko\settings.json</summary>
public sealed class SettingsStore : JsonStore<RikoSettings>
{
    public SettingsStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("settings.json");
    protected override void Repair(RikoSettings settings) => settings.Normalize();
}
