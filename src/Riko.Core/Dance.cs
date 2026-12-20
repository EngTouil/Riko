namespace Riko.Core;

public enum DanceMoveKind
{
    Groove,      // the normal bob
    FastGroove,  // a quicker bob
    Spin,        // turn left and right quickly
    Hop,         // a little jump sideways along the perch
    Loop,        // a small loop-the-loop in the air, back to the same spot
    WingWave,    // wing raised high
}

public readonly record struct DanceMove(DanceMoveKind Kind, double Seconds);

/// <summary>
/// Picks Riko's next dance move at random, so a long song never looks like a loop.
/// The same move never comes twice in a row, except the plain groove.
/// </summary>
public sealed class DanceChoreographer
{
    private static readonly (DanceMoveKind Kind, int Weight, double MinSeconds, double MaxSeconds)[] Moves =
    {
        (DanceMoveKind.Groove, 30, 2.0, 4.0),
        (DanceMoveKind.FastGroove, 15, 1.5, 3.0),
        (DanceMoveKind.Spin, 15, 1.0, 1.5),
        (DanceMoveKind.Hop, 20, 0.45, 0.45),
        (DanceMoveKind.Loop, 10, 1.6, 1.6),
        (DanceMoveKind.WingWave, 10, 1.7, 1.7),
    };

    private readonly Random _rng;
    private DanceMoveKind? _last;

    public DanceChoreographer(Random rng) => _rng = rng;

    public DanceMove Next()
    {
        int total = 0;
        foreach (var m in Moves)
            if (Allowed(m.Kind)) total += m.Weight;

        int pick = _rng.Next(total);
        foreach (var m in Moves)
        {
            if (!Allowed(m.Kind)) continue;
            if (pick < m.Weight)
            {
                _last = m.Kind;
                double seconds = m.MinSeconds + _rng.NextDouble() * (m.MaxSeconds - m.MinSeconds);
                return new DanceMove(m.Kind, seconds);
            }
            pick -= m.Weight;
        }
        _last = DanceMoveKind.Groove;
        return new DanceMove(DanceMoveKind.Groove, 3);
    }

    /// <summary>A new song: start fresh.</summary>
    public void Reset() => _last = null;

    private bool Allowed(DanceMoveKind kind) => kind == DanceMoveKind.Groove || kind != _last;
}

/// <summary>A short movement during a dance (a hop or a loop) that starts and ends on the perch.</summary>
public sealed class DanceMotion
{
    private readonly PixelPoint _start;
    private readonly int _dx;
    private readonly double _height;
    private readonly double _radius;
    private readonly int _direction;
    private readonly bool _isLoop;

    public double DurationSeconds { get; }
    public PixelPoint End => new(_start.X + _dx, _start.Y);
    public int Dx => _dx;

    private DanceMotion(PixelPoint start, int dx, double height, double radius, int direction, bool isLoop, double seconds)
    {
        _start = start;
        _dx = dx;
        _height = height;
        _radius = radius;
        _direction = direction;
        _isLoop = isLoop;
        DurationSeconds = seconds;
    }

    /// <summary>A jump that lands <paramref name="dx"/> pixels to the side, <paramref name="height"/> pixels high.</summary>
    public static DanceMotion Hop(PixelPoint start, int dx, double height, double seconds) =>
        new(start, dx, height, 0, Math.Sign(dx), false, seconds);

    /// <summary>A loop-the-loop above the perch that ends where it started. Direction +1 goes right first.</summary>
    public static DanceMotion Loop(PixelPoint start, double radius, int direction, double seconds) =>
        new(start, 0, 0, radius, direction >= 0 ? 1 : -1, true, seconds);

    public PixelPoint PositionAt(double seconds)
    {
        double u = Math.Clamp(seconds / DurationSeconds, 0, 1);
        if (_isLoop)
        {
            double angle = 2 * Math.PI * u * u * (3 - 2 * u);   // eased: slow take-off and landing
            double x = _start.X + _direction * _radius * Math.Sin(angle);
            double y = _start.Y - _radius * (1 - Math.Cos(angle));
            return new PixelPoint((int)Math.Round(x), (int)Math.Round(y));
        }
        double hx = _start.X + _dx * u;
        double hy = _start.Y - _height * 4 * u * (1 - u);
        return new PixelPoint((int)Math.Round(hx), (int)Math.Round(hy));
    }

    /// <summary>Which way Riko is moving sideways right now (+1 right, -1 left, 0 straight up or down).</summary>
    public int HorizontalDirectionAt(double seconds)
    {
        if (!_isLoop) return Math.Sign(_dx);
        double u = Math.Clamp(seconds / DurationSeconds, 0, 1);
        double angle = 2 * Math.PI * u * u * (3 - 2 * u);
        double cos = Math.Cos(angle);
        return Math.Abs(cos) < 0.2 ? 0 : _direction * Math.Sign(cos);
    }

    public bool IsFinished(double seconds) => seconds >= DurationSeconds;
}
