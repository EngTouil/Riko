using System.Text.Json.Serialization;

namespace Riko.Core;

/// <summary>The friend's nature. Never shown in words: you find out by watching.</summary>
public enum Personality { Shy, Clingy, Calm, Sleepy }

/// <summary>Things the two birds do together. Each one brings them a little closer.</summary>
public enum FlockMoment { Preen, Bump, Chase, FocusNap, Berry, Cheer, Cuddle, Swing }

/// <summary>Riko's friend: the second bird. It always lives on the branch in the app; on your desktop only if you want.</summary>
public sealed class FlockFriend
{
    public const int MaxNameLength = 16;
    /// <summary>Friendship grows slowly: at most this much in one day.</summary>
    public const double DailyFriendship = 8;

    public string Name { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Personality Personality { get; set; }
    public DateTime AdoptedAt { get; set; } = DateTime.Now;
    /// <summary>Only on the branch, not on the desktop.</summary>
    public bool Away { get; set; }
    public RikoMood Mood { get; set; } = new();

    /// <summary>How close the two birds are, 0 to 100.</summary>
    public double Friendship { get; set; }
    public DateTime FriendshipDay { get; set; }
    public double FriendshipToday { get; set; }

    /// <summary>A new friend starts calm. One day its real nature comes out (null: it already did).</summary>
    public DateTime? OpensUpAt { get; set; }

    [JsonIgnore] public int Hearts => (int)Math.Ceiling(Math.Clamp(Friendship, 0, 100) / 20);

    [JsonIgnore] public string FriendshipWord => Friendship switch
    {
        < 20 => "New friends",
        < 40 => "Getting along",
        < 60 => "Good friends",
        < 80 => "Close friends",
        _ => "Inseparable",
    };

    /// <summary>They did something together.</summary>
    public void Together(FlockMoment moment, DateTime now)
    {
        if (FriendshipDay.Date != now.Date)
        {
            FriendshipDay = now.Date;
            FriendshipToday = 0;
        }
        double plus = moment switch
        {
            FlockMoment.Chase or FlockMoment.FocusNap or FlockMoment.Cheer => 1.5,
            FlockMoment.Preen or FlockMoment.Bump or FlockMoment.Cuddle => 0.7,
            _ => 1,
        };
        plus = Math.Min(plus, DailyFriendship - FriendshipToday);
        if (plus <= 0) return;
        FriendshipToday += plus;
        Friendship = Math.Min(100, Friendship + plus);
    }

    /// <summary>After a week or two it stops being "just calm". Quietly: nobody tells you. True if it happened now.</summary>
    public bool OpenUp(DateTime now, Random rng)
    {
        if (OpensUpAt is not { } day || now < day) return false;
        OpensUpAt = null;
        Personality = rng.Next(3) switch { 0 => Personality.Shy, 1 => Personality.Clingy, _ => Personality.Sleepy };
        return true;
    }

    /// <summary>Time on the branch, while it is not on your desktop. Riko keeps it company, so it never gets really sad.</summary>
    public void LiveOnBranch(TimeSpan time, bool asleep)
    {
        Mood.Update(time, asleep ? MoodActivity.Sleeping : MoodActivity.Awake);
        Mood.Boredom = Math.Min(Mood.Boredom, 75);
        Mood.Happiness = Math.Max(Mood.Happiness, 35);
    }

    /// <summary>Riko danced for it.</summary>
    public void CheeredUp()
    {
        Mood.Boredom = Math.Max(0, Mood.Boredom - 45);
        Mood.Happiness = Math.Min(100, Mood.Happiness + 20);
    }

    /// <summary>Cleans up a typed name. Empty means "suggest one".</summary>
    public static string CleanName(string? name)
    {
        string clean = string.Join(" ", (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxNameLength ? clean[..MaxNameLength].TrimEnd() : clean;
    }
}

/// <summary>What the two do together once they are close enough. Preening and bumping heads they do from the start.</summary>
public static class FriendshipSteps
{
    private static readonly (FlockMoment Moment, double From, string Name)[] Steps =
    {
        (FlockMoment.Berry, 20, "sharing a berry"),
        (FlockMoment.Chase, 40, "playing chase"),
        (FlockMoment.Cuddle, 60, "cuddling up"),
        (FlockMoment.Swing, 80, "swinging the branch"),
    };

    public static bool Can(FlockMoment moment, double friendship)
    {
        foreach (var step in Steps)
            if (step.Moment == moment) return friendship >= step.From;
        return true;
    }

    /// <summary>What comes next, or null when they do everything.</summary>
    public static string? Next(double friendship)
    {
        foreach (var step in Steps)
            if (friendship < step.From) return step.Name;
        return null;
    }

    /// <summary>What they do now. The newest things more often: you should see them.</summary>
    public static FlockMoment Pick(double friendship, FlockMoment? last, Random rng)
    {
        var can = new List<FlockMoment> { FlockMoment.Preen, FlockMoment.Bump };
        foreach (var step in Steps)
            if (friendship >= step.From) { can.Add(step.Moment); can.Add(step.Moment); }
        can.RemoveAll(m => m == last);
        return can[rng.Next(can.Count)];
    }
}

/// <summary>Everything about the flock that is saved: the friend (there are always two birds).</summary>
public sealed class FlockData
{
    public const string DefaultName = "Rika";

    public FlockFriend? Friend { get; set; }

    /// <summary>Everybody has a friend from the start. Yours stays exactly as it is if you already had one.</summary>
    public FlockFriend Ensure(Random rng, DateTime now)
    {
        return Friend ??= new FlockFriend
        {
            Name = DefaultName,
            Personality = Personality.Calm,
            AdoptedAt = now,
            Away = true,                      // not on the desktop unless you ask for it
            Friendship = 5,
            OpensUpAt = now.AddDays(rng.Next(6, 13)),
            Mood = new RikoMood { LastUpdate = now },
        };
    }
}

/// <summary>
/// When the friend does things on its own. Shy friends hang back, clingy ones stick close, sleepy ones are slow.
/// All of them sometimes take their time (or stay behind) when Riko flies off.
/// </summary>
public sealed class FlockTiming
{
    private readonly Random _rng;

    public FlockTiming(Random rng) => _rng = rng;

    /// <summary>How long the friend waits before following Riko to its new perch.</summary>
    public TimeSpan FollowDelay(Personality personality)
    {
        var (late, from, spread) = personality switch
        {
            Personality.Shy => (0.30, 2.0, 4.0),
            Personality.Clingy => (0.15, 0.3, 1.2),
            Personality.Sleepy => (0.35, 2.5, 4.5),
            _ => (0.20, 1.0, 2.5),
        };
        if (_rng.NextDouble() < late) return TimeSpan.FromSeconds(_rng.Next(20, 61));   // stays behind a while
        return TimeSpan.FromSeconds(from + _rng.NextDouble() * spread);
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

/// <summary>%AppData%\Riko\flock.json</summary>
public sealed class FlockStore : JsonStore<FlockData>
{
    public FlockStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("flock.json");

    protected override void Repair(FlockData data)
    {
        if (data.Friend is not { } friend) return;
        friend.Mood ??= new();
        if (string.IsNullOrWhiteSpace(friend.Name)) friend.Name = FlockData.DefaultName;
        // From before friendship was counted: the days together count.
        if (friend.Friendship <= 0) friend.Friendship = Math.Clamp(20 + (DateTime.Now - friend.AdoptedAt).TotalDays * 2, 20, 60);
        friend.Friendship = Math.Min(100, friend.Friendship);
    }
}
