namespace Riko.Core;

public enum MischiefKind { CursorThief, Peekaboo, Stare, Tap }

/// <summary>
/// When Riko plays: peekaboo, staring and tapping each happen a few times an hour; boredom makes
/// staring come three times sooner. (The cursor thief has its own rule: <see cref="AwayThief"/>.)
/// </summary>
public sealed class MischiefPlanner
{
    private readonly Random _rng;
    private readonly Dictionary<MischiefKind, DateTime> _next = new();
    private readonly Dictionary<MischiefKind, DateTime> _since = new();   // when each wait started

    public MischiefPlanner(Random rng, DateTime now)
    {
        _rng = rng;
        foreach (MischiefKind kind in Enum.GetValues<MischiefKind>())
        {
            _since[kind] = now;
            _next[kind] = now + Gap();
        }
    }

    /// <summary>12 to 25 minutes between two of the same trick: a few times an hour.</summary>
    private TimeSpan Gap() => TimeSpan.FromMinutes(_rng.Next(12, 26));

    /// <summary>Is it time for this trick? <paramref name="playful"/>: you played with Riko a moment ago.</summary>
    public bool IsDue(MischiefKind kind, DateTime now, bool bored, bool playful = true)
    {
        DateTime due = _next[kind];
        if (bored && kind == MischiefKind.Stare) due = _since[kind] + (due - _since[kind]) / 3;
        if (!playful) due += due - _since[kind];      // left alone: half as often
        return now >= due;
    }

    /// <summary>The trick happened: plan the next one.</summary>
    public void Done(MischiefKind kind, DateTime now)
    {
        _since[kind] = now;
        _next[kind] = now + Gap();
    }

    /// <summary>How long Riko carries the cursor around: 5 to 7 seconds.</summary>
    public TimeSpan HoldTime() => TimeSpan.FromSeconds(5 + _rng.NextDouble() * 2);
}

/// <summary>
/// The path of the cursor while Riko carries it: a gentle eased glide, lifted in the middle,
/// with a little up-and-down wobble from the wing beats (<paramref name="Wobble"/> pixels).
/// </summary>
public readonly record struct CursorCarry(PixelPoint From, PixelPoint To, double Seconds, double Wobble = 0)
{
    public PixelPoint At(double t)
    {
        double u = Math.Clamp(t / Seconds, 0, 1);
        double e = u * u * (3 - 2 * u);
        // a small hop in the middle, like being lifted
        double lift = Math.Sin(Math.PI * u) * Math.Min(30, Math.Abs(To.X - From.X) * 0.3);
        // wing beats: about 3 bobs a second, fading out at both ends so start and end are exact
        double bob = Wobble * Math.Sin(2 * Math.PI * 3 * t) * Math.Sin(Math.PI * u);
        return new PixelPoint((int)Math.Round(From.X + (To.X - From.X) * e),
                              (int)Math.Round(From.Y + (To.Y - From.Y) * e - lift + bob));
    }

    public bool IsFinished(double t) => t >= Seconds;
}

/// <summary>Notices when you move the mouse while Riko holds the cursor.</summary>
public static class TugOfWar
{
    /// <summary>The cursor is not where Riko last put it: you're pulling.</summary>
    public static bool IsPulling(PixelPoint placed, PixelPoint actual, int tolerance = 4) =>
        Math.Abs(placed.X - actual.X) > tolerance || Math.Abs(placed.Y - actual.Y) > tolerance;
}

/// <summary>
/// The cursor thief's rule: every time you step away (no mouse or keyboard for a random
/// 10 to 15 seconds, different each time), Riko steals the cursor once. If you're still away after that, only once in a while
/// (every 4 to 8 minutes). Moving the cursor itself doesn't count as you coming back:
/// only input after the last theft does.
/// </summary>
public sealed class AwayThief
{
    public const double MinStillSeconds = 10, MaxStillSeconds = 15;
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1.5);

    private readonly Random _rng;
    private DateTime? _lastTheftEnd;
    private DateTime _next;

    public AwayThief(Random rng)
    {
        _rng = rng;
        Rethink();
    }

    /// <summary>How long you must be away this time before Riko goes for the cursor.</summary>
    public TimeSpan StillFor { get; private set; }

    /// <summary>Picks a new random wait (after a theft, or when Riko changed its mind).</summary>
    public void Rethink() =>
        StillFor = TimeSpan.FromSeconds(MinStillSeconds + _rng.NextDouble() * (MaxStillSeconds - MinStillSeconds));

    /// <summary>Time for a theft? <paramref name="idle"/>: how long the mouse and keyboard have been untouched.</summary>
    public bool ShouldSteal(DateTime now, TimeSpan idle)
    {
        DateTime lastInput = now - idle;
        bool cameBack = _lastTheftEnd is not { } end || lastInput > end + Grace;
        if (cameBack) return idle >= StillFor;     // a new time away: steal once after 10–15 s
        return now >= _next;                        // still away: once in a while
    }

    /// <summary>A theft just finished.</summary>
    public void Stole(DateTime end)
    {
        _lastTheftEnd = end;
        _next = end + TimeSpan.FromMinutes(4 + _rng.NextDouble() * 4);
        Rethink();
    }
}
