namespace Riko.Core;

/// <summary>How busy a bird is: calm (set to Quiet), normal, or playful because you just played with it.</summary>
public enum Pace { Calm, Normal, Playful }

/// <summary>
/// A bird left alone is quiet. Click it, carry it or pet it, and it's in the mood to play for a few minutes.
/// </summary>
public sealed class Playfulness
{
    public static readonly TimeSpan Lasts = TimeSpan.FromMinutes(3);
    private DateTime _until;

    public void PlayedWith(DateTime now) => _until = now + Lasts;

    public Pace PaceAt(DateTime now, Temper temper) =>
        temper == Temper.Quiet ? Pace.Calm :
        temper == Temper.Playful || now < _until ? Pace.Playful : Pace.Normal;
}

/// <summary>Where a sitting bird's head points. The order is the way the head travels around.</summary>
public enum Look { Level, Quarter, QuarterBack, Back, Up, Down }

/// <summary>The head follows your cursor, one small step at a time. Distances are in sprite pixels.</summary>
public static class HeadLook
{
    public const int RangeX = 150, RangeY = 130;

    /// <summary>
    /// The look that points at the cursor. <paramref name="ahead"/>: how far the cursor is in front of the
    /// bird (negative = behind it); <paramref name="below"/>: how far it is below the bird's eyes.
    /// </summary>
    public static Look Toward(double ahead, double below)
    {
        if (Math.Abs(ahead) > RangeX || Math.Abs(below) > RangeY) return Look.Level;   // too far away to care
        if (ahead < -16) return Look.Back;
        if (ahead < -2) return Look.QuarterBack;
        if (ahead < 13) return Look.Quarter;
        if (below < -0.5 * ahead) return Look.Up;
        if (below > 0.7 * ahead) return Look.Down;
        return Look.Level;
    }

    /// <summary>The next head position on the way from one look to another: heads turn, they don't jump.</summary>
    public static Look Step(Look from, Look to)
    {
        if (from == to) return to;
        if (from is Look.Up or Look.Down) return Look.Level;
        if (to is Look.Up or Look.Down) return from == Look.Level ? to : from - 1;
        return to > from ? from + 1 : from - 1;
    }

    /// <summary>The breathing loop that shows this look.</summary>
    public static string Animation(Look look) => look switch
    {
        Look.Up => "idle_up",
        Look.Down => "idle_down",
        Look.Quarter => "idle_q",
        Look.QuarterBack => "idle_qb",
        Look.Back => "idle_back",
        _ => "idle",
    };
}

/// <summary>
/// What the wings do in the air: hard flapping going up, gliding going down, and a mix
/// (a few beats, then a glide) in between.
/// </summary>
public sealed class AirPose
{
    private const double Climbing = -14, Sinking = 16;   // sprite pixels per second
    private const double HoldSeconds = 0.35;             // no flickering between two poses

    private double _lastT, _lastY, _speed, _changedAt;
    private bool _started;
    private string _pose = "fly";

    public void Reset()
    {
        _started = false;
        _pose = "fly";
    }

    /// <param name="t">Seconds on the flight clock.</param>
    /// <param name="y">Height on screen in sprite pixels (down is positive).</param>
    public string Update(double t, double y)
    {
        if (!_started || t < _lastT)
        {
            _started = true;
            (_lastT, _lastY, _speed, _changedAt) = (t, y, 0, t);
            return _pose;
        }
        double dt = t - _lastT;
        if (dt < 0.03) return _pose;
        _speed = _speed * 0.7 + (y - _lastY) / dt * 0.3;
        (_lastT, _lastY) = (t, y);

        string want = _speed < Climbing ? "fly" : _speed > Sinking ? "glide" : "cruise";
        if (want != _pose && t - _changedAt >= HoldSeconds)
        {
            _pose = want;
            _changedAt = t;
        }
        return _pose;
    }
}

/// <summary>
/// How a bird hangs from your cursor. Its body is a little pendulum: it trails behind your hand, swings
/// past the middle when you stop, and settles. Going fast makes it flap; up and down have their own pose.
/// Speeds are in sprite pixels per second; right and down are positive.
/// </summary>
public sealed class HeldPose
{
    /// <summary>Swing positions 0..8 in the pictures: 4 hangs straight down, 8 trails far behind the bird.</summary>
    public const int Middle = 4;

    private const double DegreesPerStep = 13, MaxAngle = 56;
    private const double FullSwingSpeed = 330;              // sideways speed that lifts it all the way
    private const double Springiness = 11, Damping = 0.24;  // about 1.7 swings a second, fading in about a second
    private const double Fast = 230, Vertical = 150, TurnSpeed = 70, TurnAfter = 0.22, ModeHold = 0.16;

    private double _angle, _spin, _vx, _vy, _against, _modeFor;
    private int _step = Middle;
    private string _mode = "";

    /// <summary>The bird faces the way you drag it (after a moment, so shaking doesn't flip it back and forth).</summary>
    public bool FacingRight { get; private set; }

    public void Reset(bool facingRight)
    {
        _angle = _spin = _vx = _vy = _against = 0;
        _modeFor = ModeHold;
        _step = Middle;
        _mode = "";
        FacingRight = facingRight;
    }

    /// <summary>One frame later. Returns the animation to show.</summary>
    public string Update(double seconds, double vx, double vy)
    {
        seconds = Math.Clamp(seconds, 0, 0.1);
        double follow = 1 - Math.Exp(-seconds * 18);
        _vx += (vx - _vx) * follow;
        _vy += (vy - _vy) * follow;

        // The pendulum, in small steps so it behaves the same on every screen. Positive = swung to the right.
        double target = -Math.Clamp(_vx / FullSwingSpeed, -1, 1) * MaxAngle;
        for (double left = seconds; left > 0; left -= 0.005)
        {
            double dt = Math.Min(left, 0.005);
            _spin += (Springiness * Springiness * (target - _angle) - 2 * Damping * Springiness * _spin) * dt;
            _angle = Math.Clamp(_angle + _spin * dt, -MaxAngle - 6, MaxAngle + 6);
        }

        bool against = Math.Abs(_vx) > TurnSpeed && _vx > 0 != FacingRight;
        _against = against ? _against + seconds : 0;
        if (_against > TurnAfter)
        {
            FacingRight = !FacingRight;
            _against = 0;
            _step = 2 * Middle - _step;   // same swing on screen, seen by a bird that looks the other way
        }

        // Behind the bird is to the right when it faces left. A small margin keeps it from flickering between two steps.
        double steps = Middle + (FacingRight ? -_angle : _angle) / DegreesPerStep;
        if (Math.Abs(steps - _step) > 0.6) _step = Math.Clamp((int)Math.Round(steps), 0, 2 * Middle);

        string mode =
            Math.Abs(_vy) > Vertical && Math.Abs(_vy) > Math.Abs(_vx) * 1.2 ? (_vy > 0 ? "down_" : "up_") :
            Math.Sqrt(_vx * _vx + _vy * _vy) > Fast ? "flap_" : "";
        _modeFor += seconds;
        if (mode != _mode && _modeFor >= ModeHold)
        {
            _mode = mode;
            _modeFor = 0;
        }
        return $"held_{_mode}{_step}";
    }
}

/// <summary>
/// The little things a bird does while it sits: tiny ones (a blink, a glance) every few seconds,
/// bigger ones (preening, stretching, a yawn) now and then. Never the same big one twice in a row.
/// </summary>
public sealed class IdleActs
{
    private static readonly string[] Tiny = { "blink", "blink", "blink", "blink2", "glance_up", "head_tilt" };
    private static readonly string[] Big = { "preen_self", "shake", "scratch", "stretch", "yawn", "peck" };
    private static readonly string[] Bored = { "bored_pebble", "bored_tail" };

    private readonly Random _rng;
    private DateTime _nextTiny, _nextBig;
    private string _lastBig = "";
    private Pace _lastPace = Pace.Normal;

    public IdleActs(Random rng, DateTime now)
    {
        _rng = rng;
        _nextTiny = now.AddSeconds(2);
        _nextBig = now.AddSeconds(12);
    }

    /// <summary>The act to do now, or null. <paramref name="extra"/>: this bird's own acts.</summary>
    public string? Next(DateTime now, Pace pace, bool bored, params string[] extra)
    {
        if (pace > _lastPace)
        {
            // You just played with it: don't make you wait for the first act.
            DateTime soon = now.AddSeconds(Between(4, 10));
            if (_nextBig > soon) _nextBig = soon;
        }
        _lastPace = pace;

        if (now >= _nextBig)
        {
            _nextBig = now.AddSeconds(pace switch { Pace.Playful => Between(12, 30), Pace.Normal => Between(40, 90), _ => Between(100, 200) });
            _nextTiny = now.AddSeconds(4 + Between(0, 3));
            var pool = new List<string>(Big);
            pool.AddRange(extra);
            if (bored)
            {
                pool.AddRange(Bored);
                pool.AddRange(Bored);     // bored: mostly plays alone
            }
            pool.RemoveAll(a => a == _lastBig);
            return _lastBig = pool[_rng.Next(pool.Count)];
        }
        if (now >= _nextTiny)
        {
            _nextTiny = now.AddSeconds(pace switch { Pace.Playful => Between(2, 6), Pace.Normal => Between(4, 9), _ => Between(5, 12) });
            return Tiny[_rng.Next(Tiny.Length)];
        }
        return null;
    }

    private double Between(double a, double b) => a + _rng.NextDouble() * (b - a);
}
