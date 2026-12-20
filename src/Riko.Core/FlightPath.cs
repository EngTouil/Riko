namespace Riko.Core;

/// <summary>A flight from one point to another along a gentle arc, with ease-in and ease-out.</summary>
public sealed class FlightPath
{
    private readonly PixelPoint _from;
    private readonly PixelPoint _to;
    private readonly double _arcHeight;

    public double DurationSeconds { get; }
    public bool GoesRight => _to.X > _from.X;

    /// <param name="speed">Average speed in pixels per second.</param>
    /// <param name="minSeconds">Shortest flight, so tiny hops still read as a flight.</param>
    public FlightPath(PixelPoint from, PixelPoint to, double speed, double minSeconds = 0.5)
    {
        _from = from;
        _to = to;
        double dx = to.X - from.X, dy = to.Y - from.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        DurationSeconds = Math.Max(minSeconds, distance / speed);
        _arcHeight = Math.Min(160, distance * 0.25);
    }

    public PixelPoint PositionAt(double seconds)
    {
        double u = Math.Clamp(seconds / DurationSeconds, 0, 1);
        double eased = u * u * (3 - 2 * u);              // smoothstep
        double lift = _arcHeight * 4 * u * (1 - u);      // parabola, highest in the middle
        double x = _from.X + (_to.X - _from.X) * eased;
        double y = _from.Y + (_to.Y - _from.Y) * eased - lift;
        return new PixelPoint((int)Math.Round(x), (int)Math.Round(y));
    }

    public bool IsFinished(double seconds) => seconds >= DurationSeconds;
}
