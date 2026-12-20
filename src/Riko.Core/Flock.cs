using System.Text.Json;
using System.Text.Json.Serialization;

namespace Riko.Core;

/// <summary>The friend's nature. Picked at random when adopted and never shown in words.</summary>
public enum Personality { Shy, Clingy }

/// <summary>Things the two birds do together, counted per day for the Flock tab's log.</summary>
public enum FlockMoment { Preen, Bump, Chase, FocusNap }

/// <summary>Riko's friend: the second bird.</summary>
public sealed class FlockFriend
{
    public const int MaxNameLength = 16;

    public string Name { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Personality Personality { get; set; }
    public DateTime AdoptedAt { get; set; } = DateTime.Now;
    /// <summary>Said goodbye: off-screen until called back.</summary>
    public bool Away { get; set; }
    public RikoMood Mood { get; set; } = new();

    /// <summary>The day the log counts are for.</summary>
    public DateTime LogDay { get; set; } = DateTime.Today;
    public Dictionary<string, int> Log { get; set; } = new();

    /// <summary>Counts one shared moment for today (a new day starts a fresh log).</summary>
    public void Count(FlockMoment moment, DateTime now)
    {
        StartDay(now);
        string key = moment.ToString();
        Log[key] = Log.GetValueOrDefault(key) + 1;
    }

    /// <summary>Today's log in words, like "Mochi and Riko preened each other 3 times".</summary>
    public IReadOnlyList<string> TodayLines(DateTime now)
    {
        StartDay(now);
        var lines = new List<string>();
        void Add(FlockMoment m, Func<int, string> words)
        {
            int n = Log.GetValueOrDefault(m.ToString());
            if (n > 0) lines.Add(words(n));
        }
        Add(FlockMoment.Preen, n => $"{Name} and Riko preened each other {Times(n)}");
        Add(FlockMoment.Bump, n => $"They bumped heads {Times(n)}");
        Add(FlockMoment.Chase, n => $"They chased each other around the screen {Times(n)}");
        Add(FlockMoment.FocusNap, n => n == 1
            ? $"{Name} napped next to Riko's laptop during your focus session"
            : $"{Name} napped next to Riko's laptop during {n} focus sessions");
        return lines;
    }

    private static string Times(int n) => n == 1 ? "once" : n == 2 ? "twice" : $"{n} times";

    private void StartDay(DateTime now)
    {
        if (LogDay.Date == now.Date) return;
        LogDay = now.Date;
        Log.Clear();
    }

    /// <summary>Cleans up a typed name. Empty means "suggest one".</summary>
    public static string CleanName(string? name)
    {
        string clean = string.Join(" ", (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxNameLength ? clean[..MaxNameLength].TrimEnd() : clean;
    }
}

/// <summary>Everything about the flock that is saved: for now just the friend (max 2 birds).</summary>
public sealed class FlockData
{
    public FlockFriend? Friend { get; set; }

    /// <summary>Adopts a friend. An empty name gets a cute random one. Personality is random.</summary>
    public FlockFriend Adopt(string? name, Random rng, DateTime now)
    {
        string clean = FlockFriend.CleanName(name);
        Friend = new FlockFriend
        {
            Name = clean.Length > 0 ? clean : FriendNames.Suggest(rng),
            Personality = rng.Next(2) == 0 ? Personality.Shy : Personality.Clingy,
            AdoptedAt = now,
            LogDay = now.Date,
            Mood = new RikoMood { LastUpdate = now },
        };
        return Friend;
    }
}

public static class FriendNames
{
    public static readonly string[] All =
    {
        "Mochi", "Pip", "Snow", "Kiwi", "Pearl", "Cloud", "Sugar", "Bubbles", "Coco", "Lumi",
        "Nimbus", "Tofu", "Marsh", "Puff", "Yuki", "Blue", "Daisy", "Pebble", "Bao", "Frost",
    };

    public static string Suggest(Random rng) => All[rng.Next(All.Length)];
}

/// <summary>
/// When the friend does things on its own. Shy friends hang back; clingy ones stick close.
/// Both sometimes take their time (or stay behind) when Riko flies off.
/// </summary>
public sealed class FlockTiming
{
    private readonly Random _rng;

    public FlockTiming(Random rng) => _rng = rng;

    /// <summary>How long the friend waits before following Riko to its new perch.</summary>
    public TimeSpan FollowDelay(Personality personality)
    {
        double lateChance = personality == Personality.Shy ? 0.3 : 0.15;
        if (_rng.NextDouble() < lateChance) return TimeSpan.FromSeconds(_rng.Next(20, 61));   // stays behind a while
        return personality == Personality.Shy
            ? TimeSpan.FromSeconds(2 + _rng.NextDouble() * 4)
            : TimeSpan.FromSeconds(0.3 + _rng.NextDouble() * 1.2);
    }

    /// <summary>A chase every 5 to 10 minutes.</summary>
    public TimeSpan NextChase() => TimeSpan.FromSeconds(_rng.Next(5 * 60, 10 * 60 + 1));

    /// <summary>A preen or a head bump every 3 to 8 minutes.</summary>
    public TimeSpan NextMoment() => TimeSpan.FromSeconds(_rng.Next(3 * 60, 8 * 60 + 1));

    /// <summary>Preening is more common than bumping heads.</summary>
    public FlockMoment PickMoment() => _rng.NextDouble() < 0.6 ? FlockMoment.Preen : FlockMoment.Bump;

    /// <summary>A clingy friend visits your cursor every 4 to 10 minutes (only sometimes).</summary>
    public TimeSpan NextCursorVisit() => TimeSpan.FromSeconds(_rng.Next(4 * 60, 10 * 60 + 1));
}

/// <summary>
/// One bird's path during a chase. The leader loops around above its perch and comes back;
/// the follower flies the same shape from its own perch a moment later, so it looks like it
/// is chasing. Both start and end on their own perch.
/// </summary>
public sealed class ChasePath
{
    private readonly PixelPoint _home;
    private readonly double _rx, _ry, _loopSeconds, _delay;
    private readonly int _direction;

    public double DurationSeconds => _loopSeconds + _delay;
    public PixelPoint End => _home;

    private ChasePath(PixelPoint home, double rx, double ry, int direction, double seconds, double delay)
    {
        _home = home;
        _rx = rx;
        _ry = ry;
        _direction = direction;
        _loopSeconds = seconds;
        _delay = delay;
    }

    /// <summary>
    /// Paths for both birds. <paramref name="rx"/>, <paramref name="ry"/>: how far the loop goes
    /// sideways and up (pixels). <paramref name="lag"/>: how far behind the follower is (seconds).
    /// </summary>
    public static (ChasePath Leader, ChasePath Follower) Pair(
        PixelPoint leaderHome, PixelPoint followerHome, double rx, double ry, int direction, double seconds, double lag = 0.45)
    {
        int dir = direction >= 0 ? 1 : -1;
        return (new ChasePath(leaderHome, rx, ry, dir, seconds, 0),
                new ChasePath(followerHome, rx, ry, dir, seconds, lag));
    }

    public PixelPoint PositionAt(double seconds)
    {
        var (x, y) = Offset(seconds);
        return new PixelPoint(_home.X + (int)Math.Round(x), _home.Y + (int)Math.Round(y));
    }

    /// <summary>+1 moving right, -1 moving left, 0 barely moving sideways.</summary>
    public int HorizontalDirectionAt(double seconds)
    {
        double dx = Offset(seconds + 0.05).X - Offset(seconds - 0.05).X;
        return Math.Abs(dx) < 0.5 ? 0 : Math.Sign(dx);
    }

    public bool IsFinished(double seconds) => seconds >= DurationSeconds;

    /// <summary>True for the last moment, when the bird brakes to land.</summary>
    public bool IsLanding(double seconds) => DurationSeconds - seconds < 0.3;

    private (double X, double Y) Offset(double seconds)
    {
        double u = Math.Clamp((seconds - _delay) / _loopSeconds, 0, 1);
        double envelope = Math.Sin(Math.PI * u);                   // 0 at take-off and landing
        double x = _direction * _rx * Math.Sin(2 * Math.PI * 1.5 * u) * envelope;
        double y = -_ry * envelope * (1 + 0.25 * Math.Sin(2 * Math.PI * 3 * u));
        return (x, y);
    }
}

public sealed class FlockStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; }

    public FlockStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\flock.json</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", "flock.json");

    public FlockData Load()
    {
        try
        {
            if (!File.Exists(Path)) return new FlockData();
            return JsonSerializer.Deserialize<FlockData>(File.ReadAllText(Path), Options) ?? new FlockData();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new FlockData();
        }
    }

    public void Save(FlockData data)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
