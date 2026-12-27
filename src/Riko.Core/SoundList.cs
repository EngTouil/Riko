namespace Riko.Core;

/// <summary>Everything you can hear in the app, except his song and the records.</summary>
public enum RikoSound
{
    // buttons: one family, wood and paper
    Click, Page, SwitchOn, SwitchOff, Close, Nope,
    // things
    Check, Crumple, Seeds, Cloth, Lamp, Put, Bowl, Ball, Bell, Splash, Horse, Needle, Leaves, Bubbles, Train, Chest, Clock,
    // the birds
    Chirp, Giggle, Trill, Sleepy, Squeak, Coo, Wings, Land, Step, Preen, Crunch,
    // moments
    Letter, Success, Calm, Done, Lose, Sparkle,
    // games
    Piece, Card, Cup,
}

/// <param name="Clip">Its name in the sound file.</param>
/// <param name="Db">How loud, next to the others.</param>
/// <param name="Rest">Milliseconds before you can hear it again: a double click is one sound.</param>
/// <param name="Copies">How many at the same time.</param>
/// <param name="Wobble">Every time a little higher or lower (0.03: up to 3 %), so it never gets boring. Notes stay in tune.</param>
/// <param name="Voice">From a beak: not while he sings, and the friend has her own.</param>
public sealed record SoundInfo(string Clip, double Db, int Rest, int Copies = 2, double Wobble = 0.03, bool Voice = false)
{
    public double Gain => Math.Pow(10, Db / 20);
}

public static class SoundList
{
    /// <summary>From a bird: its voice, wings and feet.</summary>
    public static bool IsBird(RikoSound sound) => sound is >= RikoSound.Chirp and <= RikoSound.Crunch;

    /// <summary>Small moves are nearly silent. What you hear a hundred times a day is quieter than what you hear once.</summary>
    public static SoundInfo Of(RikoSound sound) => sound switch
    {
        RikoSound.Click => new("click", -8, 45),
        RikoSound.Page => new("page", -13, 90),
        RikoSound.SwitchOn => new("switchon", -9, 45),
        RikoSound.SwitchOff => new("switchoff", -9, 45),
        RikoSound.Close => new("close", -9, 90),
        RikoSound.Nope => new("nope", -7, 180),
        RikoSound.Check => new("check", -9, 60),
        RikoSound.Crumple => new("crumple", -12, 120),
        RikoSound.Seeds => new("pouch", -7, 120),
        RikoSound.Cloth => new("cloth", -9, 120),
        RikoSound.Lamp => new("lamp", -10, 60),
        RikoSound.Put => new("put", -9, 60),
        RikoSound.Bowl => new("bowl", -11, 200),
        RikoSound.Ball => new("ball", -9, 150),
        RikoSound.Bell => new("ding", -8, 150, Wobble: 0),
        RikoSound.Splash => new("splash", -11, 150),
        RikoSound.Horse => new("horse", -13, 700, 1),
        RikoSound.Needle => new("needle", -8, 200, 1),
        RikoSound.Leaves => new("leaves", -12, 100),
        RikoSound.Bubbles => new("bubbles", -9, 100),
        RikoSound.Train => new("train", -11, 700, 1, 0),
        RikoSound.Chest => new("chest", -8, 250, 1),
        RikoSound.Clock => new("clock", -8, 100),
        RikoSound.Chirp => new("chirp", -8, 500, 1, 0.04, true),
        RikoSound.Giggle => new("giggle", -8, 600, 1, 0.04, true),
        RikoSound.Trill => new("trill", -8, 600, 1, 0.04, true),
        RikoSound.Sleepy => new("sleepy", -13, 2500, 1, 0.04, true),
        RikoSound.Squeak => new("squeak", -10, 500, 1, 0.05, true),
        RikoSound.Coo => new("sleepy", -17, 3500, 1, 0.08, true),
        RikoSound.Wings => new("wings", -12, 500, 2, 0.05),
        RikoSound.Land => new("land", -16, 200, 2, 0.05),
        RikoSound.Step => new("step", -25, 70, 2, 0.08),
        RikoSound.Preen => new("preen", -19, 500, 1, 0.05),
        RikoSound.Crunch => new("crunch", -11, 150, 2, 0.05),
        RikoSound.Letter => new("letter", -9, 250, 1),
        RikoSound.Success => new("success", -8, 200, 2, 0),
        RikoSound.Calm => new("calm", -7, 400, 1, 0),
        RikoSound.Done => new("done", -7, 800, 1, 0),
        RikoSound.Lose => new("lose", -9, 400, 1, 0),
        RikoSound.Sparkle => new("sparkle", -13, 400, 1, 0),
        RikoSound.Piece => new("piece", -9, 60),
        RikoSound.Card => new("card", -10, 60),
        RikoSound.Cup => new("cup", -12, 60),
        _ => throw new ArgumentOutOfRangeException(nameof(sound)),
    };

    /// <summary>The sounds that belong to a bird's move, and when in it (milliseconds). Same picture, same sound, everywhere.</summary>
    public static IReadOnlyList<(int Ms, RikoSound Sound)> OfMove(string move) => Moves.TryGetValue(move, out var sounds) ? sounds : [];

    private static readonly Dictionary<string, (int, RikoSound)[]> Moves = new()
    {
        ["takeoff"] = [(600, RikoSound.Wings)],
        ["release"] = [(0, RikoSound.Wings)],
        ["touchdown"] = [(0, RikoSound.Land)],
        ["stumble"] = [(0, RikoSound.Land), (700, RikoSound.Squeak)],
        ["walk"] = [(0, RikoSound.Step), (320, RikoSound.Step)],
        ["hop"] = [(320, RikoSound.Step)],
        ["peck"] = [(500, RikoSound.Step), (900, RikoSound.Step)],
        ["tap"] = [(500, RikoSound.Step), (900, RikoSound.Step)],
        ["bored_pebble"] = [(500, RikoSound.Step)],
        ["preen_self"] = [(300, RikoSound.Preen), (1200, RikoSound.Preen)],
        ["preen"] = [(400, RikoSound.Preen)],
        ["scratch"] = [(200, RikoSound.Preen)],
        ["shake"] = [(100, RikoSound.Preen)],
        ["stretch"] = [(300, RikoSound.Preen)],
        ["yawn"] = [(300, RikoSound.Sleepy)],
        ["fall_asleep"] = [(600, RikoSound.Sleepy)],
        ["startled"] = [(0, RikoSound.Squeak)],
        ["huff"] = [(100, RikoSound.Squeak)],
        ["giggle"] = [(0, RikoSound.Giggle)],
        ["click_spin"] = [(0, RikoSound.Giggle)],
        ["click_puff"] = [(0, RikoSound.Chirp)],
        ["click_bow"] = [(0, RikoSound.Trill)],
        ["pet"] = [(200, RikoSound.Coo)],
        ["pet2"] = [(200, RikoSound.Coo)],
        ["pet3"] = [(200, RikoSound.Coo)],
    };
}

/// <summary>Which take of a sound comes next, and whether it may come at all. The clock comes from outside (milliseconds).</summary>
public sealed class SoundPicker
{
    private readonly Random _rng;
    private readonly Dictionary<string, long> _last = new();
    private readonly Dictionary<string, int> _take = new();

    public SoundPicker(Random rng) => _rng = rng;

    /// <summary>False: the same sound was there a moment ago (a double click, two things that ask for it together).</summary>
    public bool MayPlay(string clip, int rest, long now)
    {
        if (_last.TryGetValue(clip, out long then) && now - then < rest && now >= then) return false;
        _last[clip] = now;
        return true;
    }

    /// <summary>Another take than the last time, if there is more than one.</summary>
    public int Take(string clip, int takes)
    {
        if (takes <= 1) return 0;
        int next = _take.TryGetValue(clip, out int last) && last < takes ? (last + 1 + _rng.Next(takes - 1)) % takes : _rng.Next(takes);
        return _take[clip] = next;
    }

    public double Pitch(double wobble) => 1 + (_rng.NextDouble() * 2 - 1) * wobble;
}

/// <summary>
/// On the desktop he is quiet by himself: you hear him when you play with him, and otherwise only for a few seconds
/// every now and then.
/// </summary>
public sealed class QuietBird
{
    private readonly Random _rng;
    private DateTime _openUntil, _next;

    public QuietBird(Random rng, DateTime now)
    {
        _rng = rng;
        _next = now.AddMinutes(1 + rng.NextDouble() * 2);
    }

    /// <summary>You clicked, carried or petted him.</summary>
    public void Touched(DateTime now) => _openUntil = Later(_openUntil, now.AddSeconds(10));

    public bool MayPlay(DateTime now)
    {
        if (now < _openUntil) return true;
        if (now < _next) return false;
        _openUntil = now.AddSeconds(5);
        _next = now.AddMinutes(4 + _rng.NextDouble() * 5);
        return true;
    }

    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;
}

/// <summary>When Riko is allowed to make a sound.</summary>
public static class SoundRules
{
    /// <summary>
    /// Sounds are on and audible, no focus session and no game is running, and Windows isn't in a
    /// do-not-disturb state (presentation, fullscreen, quiet hours).
    /// </summary>
    public static bool MayPlay(RikoSettings settings, bool focusing, bool windowsQuiet) =>
        settings.Sounds && settings.Volume > 0 && !focusing && !windowsQuiet;

    /// <summary>Ears hear loudness, not numbers: half way should feel like half.</summary>
    public static double Loudness(int percent) => Math.Pow(Math.Clamp(percent, 0, 100) / 100.0, 1.6);
}
