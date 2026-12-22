namespace Riko.Core;

/// <summary>Decides where Riko lands. Pure logic: the caller supplies the edges and the work area.</summary>
public sealed class PerchPlanner
{
    /// <summary>Chance of picking the taskbar even when window edges are available.</summary>
    public double TaskbarChance { get; init; } = 0.3;

    private readonly Random _rng;

    public PerchPlanner(Random rng) => _rng = rng;

    /// <summary>
    /// Picks a new perch for a short flight: a random window edge within <paramref name="maxDistance"/>,
    /// or a spot on the taskbar.
    /// </summary>
    public PerchTarget Choose(PixelPoint from, IReadOnlyList<PerchEdge> edges, PixelRect workArea,
                              int margin, int maxDistance)
    {
        var options = new List<PerchTarget>();
        foreach (var edge in edges)
        {
            int lo = edge.Left + margin, hi = edge.Right - margin;
            if (hi <= lo) continue;
            var target = new PerchTarget(edge.Window, _rng.Next(lo, hi + 1), edge.Y);
            double distance = Distance(from, target.Point);
            if (distance <= maxDistance && distance > margin) options.Add(target);
        }

        if (options.Count == 0 || _rng.NextDouble() < TaskbarChance)
        {
            int x = from.X + _rng.Next(-maxDistance / 2, maxDistance / 2 + 1);
            return OnTaskbar(x, workArea, margin);
        }
        return options[_rng.Next(options.Count)];
    }

    /// <summary>
    /// After Riko is dropped: the closest edge straight below the drop point, or the taskbar.
    /// </summary>
    public static PerchTarget DropBelow(PixelPoint drop, IReadOnlyList<PerchEdge> edges, PixelRect workArea, int margin)
    {
        PerchEdge? best = null;
        foreach (var edge in edges)
        {
            bool under = drop.X >= edge.Left + margin && drop.X <= edge.Right - margin;
            if (!under || edge.Y < drop.Y) continue;
            if (best is null || edge.Y < best.Value.Y) best = edge;
        }
        return best is { } e
            ? new PerchTarget(e.Window, drop.X, e.Y)
            : OnTaskbar(drop.X, workArea, margin);
    }

    /// <summary>Is a window's top edge somewhere a bird can stand: wide enough, on screen, with room above?</summary>
    public static bool CanStandOn(PixelRect frame, PixelRect workArea, int minWidth, int headroom) =>
        Math.Min(frame.Right, workArea.Right) - Math.Max(frame.Left, workArea.Left) >= minWidth &&
        frame.Top - headroom >= workArea.Top && frame.Top < workArea.Bottom - 4;

    /// <summary>A spot on the bottom of the work area (the top of the taskbar).</summary>
    public static PerchTarget OnTaskbar(int x, PixelRect workArea, int margin)
    {
        int lo = workArea.Left + margin, hi = Math.Max(lo, workArea.Right - margin);
        return new PerchTarget(0, Math.Clamp(x, lo, hi), workArea.Bottom);
    }

    private static double Distance(PixelPoint a, PixelPoint b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
