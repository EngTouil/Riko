namespace Riko.Core;

/// <summary>A point on screen, in physical (device) pixels.</summary>
public readonly record struct PixelPoint(int X, int Y);

/// <summary>A rectangle on screen, in physical (device) pixels. Right and Bottom are exclusive.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool Contains(PixelPoint p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;
}

/// <summary>
/// A horizontal line Riko can stand on: the visible part of a window's top edge.
/// <see cref="Window"/> is the window handle, or 0 for the taskbar / bottom of the screen.
/// </summary>
public readonly record struct PerchEdge(nint Window, int Left, int Right, int Y);

/// <summary>Where Riko will land: a point on an edge. <see cref="Window"/> is 0 for the taskbar.</summary>
public readonly record struct PerchTarget(nint Window, int X, int Y)
{
    public PixelPoint Point => new(X, Y);
}
