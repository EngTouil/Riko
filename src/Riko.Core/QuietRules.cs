namespace Riko.Core;

/// <summary>
/// Hides at once, comes back slowly: Riko only returns after things have been clear for a while.
/// So a quick Alt+Tab, a loading screen or a game that restarts itself never makes it pop up in between.
/// </summary>
public sealed class QuietHold
{
    private readonly TimeSpan _clearFor;
    private DateTime? _clearSince;

    public QuietHold(TimeSpan clearFor) => _clearFor = clearFor;

    public bool IsQuiet { get; private set; }

    /// <param name="busy">A fullscreen app or a game is there right now.</param>
    /// <param name="unsure">Can't tell for a moment (Alt+Tab covers the screen): stay as we are.</param>
    public bool Update(bool busy, DateTime now, bool unsure = false)
    {
        if (busy)
        {
            IsQuiet = true;
            _clearSince = null;
        }
        else if (IsQuiet)
        {
            if (unsure) _clearSince = null;
            else if (now - (_clearSince ??= now) >= _clearFor) IsQuiet = false;
        }
        return IsQuiet;
    }
}

/// <summary>What the screen shows, seen through a grid of points spread over it.</summary>
public static class ScreenCover
{
    /// <summary>
    /// Points to look at: some close to every edge, so a fullscreen window is still seen when a smaller
    /// window (Windows Settings, a chat) is open on top of it.
    /// </summary>
    public static IEnumerable<PixelPoint> Points(int width, int height)
    {
        double[] at = { 0.02, 0.26, 0.5, 0.74, 0.98 };
        foreach (double y in at)
            foreach (double x in at)
                yield return new PixelPoint((int)(width * x), (int)(height * y));
    }

    /// <summary>The window covers the whole screen, taskbar included.</summary>
    public static bool Covers(PixelRect window, int width, int height) =>
        window.Left <= 0 && window.Top <= 0 && window.Right >= width && window.Bottom >= height;

    /// <summary>A maximized window that fills the screen next to a taskbar that is always there.</summary>
    public static bool Fills(PixelRect window, PixelRect workArea) =>
        window.Left <= workArea.Left && window.Top <= workArea.Top && window.Right >= workArea.Right && window.Bottom >= workArea.Bottom;
}
