using System.Runtime.InteropServices;
using System.Text;
using Riko.Core;
using static Riko.Platform.NativeMethods;

namespace Riko.Platform;

/// <summary>Read-only questions about the desktop. All coordinates are physical pixels.</summary>
public static class DesktopSensors
{
    // Shell and desktop windows Riko should never perch on.
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow",
        // Alt+Tab and Task View cover the whole screen for a moment; they aren't fullscreen apps.
        "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging",
    };

    /// <summary>The window you are using right now.</summary>
    public static IntPtr ForegroundWindow() => GetForegroundWindow();

    public static PixelPoint CursorPosition() =>
        GetCursorPos(out var p) ? new PixelPoint(p.X, p.Y) : new PixelPoint(0, 0);

    /// <summary>How long the keyboard and mouse have been untouched (any app, not only Riko).</summary>
    public static TimeSpan IdleTime()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
        uint millis = unchecked((uint)Environment.TickCount - info.dwTime);   // both wrap every 49.7 days
        return TimeSpan.FromMilliseconds(millis);
    }

    // ------------------------------------------------------------------ screens

    /// <summary>The name of the screen you chose for Riko. Empty: the main one.</summary>
    public static string ChosenScreen { get; set; } = "";

    /// <summary>All screens that are on now.</summary>
    public static IReadOnlyList<ScreenInfo> AllScreens()
    {
        var all = new List<ScreenInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref RECT _, IntPtr _) =>
        {
            if (Screen(monitor) is { } screen) all.Add(screen);
            return true;
        }, IntPtr.Zero);
        return all;
    }

    private static ScreenInfo? Screen(IntPtr monitor)
    {
        var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>(), szDevice = "" };
        if (!GetMonitorInfo(monitor, ref info)) return null;
        RECT b = info.rcMonitor, w = info.rcWork;
        return new ScreenInfo(info.szDevice, new PixelRect(b.Left, b.Top, b.Right, b.Bottom), new PixelRect(w.Left, w.Top, w.Right, w.Bottom), (info.dwFlags & MONITORINFOF_PRIMARY) != 0);
    }

    private sealed record Found(string For, long At, ScreenInfo? Screen);
    private static Found? _found;

    /// <summary>The chosen screen, or null for the main one (also when the chosen one is unplugged). Asked every frame, so it looks 4 times a second.</summary>
    private static ScreenInfo? Chosen()
    {
        if (ChosenScreen.Length == 0) return null;
        long now = Environment.TickCount64;
        if (_found is not { } found || found.For != ChosenScreen || now - found.At > 250)
            _found = found = new Found(ChosenScreen, now, Screens.Pick(AllScreens(), ChosenScreen) is { IsMain: false } screen ? screen : null);
        return found.Screen;
    }

    /// <summary>Riko's whole screen.</summary>
    private static PixelRect ScreenBounds() => Chosen()?.Bounds ?? new PixelRect(0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN));

    /// <summary>Another screen behind this side (1: right, -1: left) of Riko's screen.</summary>
    public static bool HasNeighbour(int side)
    {
        IReadOnlyList<ScreenInfo> all = AllScreens();
        return all.Count > 1 && Screens.Pick(all, ChosenScreen) is { } here && Screens.HasNeighbour(all, here, side);
    }

    /// <summary>The screen at this point, minus the taskbar: for the menu, that opens where you click.</summary>
    public static PixelRect WorkAreaAt(PixelPoint point) =>
        Screen(MonitorFromPoint(new POINT { X = point.X, Y = point.Y }, MONITOR_DEFAULTTONEAREST))?.Work ?? WorkArea();

    /// <summary>Riko's screen minus the taskbar.</summary>
    public static PixelRect WorkArea()
    {
        if (Chosen() is { } chosen) return chosen.Work;
        var r = new RECT();
        if (SystemParametersInfo(SPI_GETWORKAREA, 0, ref r, 0))
            return new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
        return new PixelRect(0, 0, GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN));
    }

    /// <summary>
    /// The birds' own windows. A bird's tail hanging over an edge doesn't hide that edge from the other bird.
    /// </summary>
    public static readonly OwnWindowSet OwnWindows = new();

    /// <summary>Riko's own windows (never perches). Safe to read from the background window scan.</summary>
    public sealed class OwnWindowSet
    {
        private readonly HashSet<IntPtr> _set = new();
        public void Add(IntPtr h) { lock (_set) _set.Add(h); }
        public void Remove(IntPtr h) { lock (_set) _set.Remove(h); }
        public bool Contains(IntPtr h) { lock (_set) return _set.Contains(h); }
    }

    /// <summary>Puts the mouse cursor at a point on screen (physical pixels).</summary>
    public static void SetCursor(PixelPoint point) => SetCursorPos(point.X, point.Y);

    /// <summary>
    /// Windows says now is a bad time for noise: a presentation, a fullscreen app or game, or quiet hours.
    /// </summary>
    public static bool IsQuietTime() =>
        SHQueryUserNotificationState(out int state) == 0 &&
        state is QUNS_BUSY or QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE or QUNS_QUIET_TIME;

    /// <summary>
    /// The desktop itself is the active window: you pressed Win+D, minimized everything,
    /// or clicked on the wallpaper.
    /// </summary>
    public static bool IsDesktopForeground()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        string cls = ClassName(fg);
        return cls is "Progman" or "WorkerW";
    }

    // Alt+Tab and Task View: they cover the screen for a moment, whatever is behind them.
    private static readonly HashSet<string> SwitcherClasses = new(StringComparer.Ordinal)
    {
        "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "TaskSwitcherWnd",
    };

    /// <summary>You're switching windows (Alt+Tab, Task View): no telling yet what will be in front.</summary>
    public static bool IsSwitchingWindows()
    {
        IntPtr fg = GetForegroundWindow();
        return fg == IntPtr.Zero || SwitcherClasses.Contains(ClassName(fg));
    }

    /// <summary>
    /// True while a fullscreen app, game or presentation is on the screen, also when you're not in it right now:
    /// a smaller window on top of it (Windows Settings, a chat, the Start menu) changes nothing.
    /// </summary>
    /// <param name="windowsToo">Any window that fills the screen counts: fullscreen, or maximized (also when the
    /// taskbar stays visible). Off: only fullscreen games and presentations.</param>
    public static bool IsFullscreenOnScreen(IntPtr self, bool windowsToo)
    {
        int state = SHQueryUserNotificationState(out int s) == 0 ? s : 0;
        if (state is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE) return true;
        if (!windowsToo) return false;
        if (state == QUNS_BUSY) return true;

        // Borderless fullscreen (videos, many games) doesn't always set the state above.
        PixelRect screen = ScreenBounds(), work = WorkArea();
        IntPtr fg = GetForegroundWindow();
        if (CoversScreen(fg, self, screen, work)) return true;

        IntPtr last = IntPtr.Zero;
        foreach (PixelPoint p in ScreenCover.Points(screen))
        {
            IntPtr hit = WindowFromPoint(new POINT { X = p.X, Y = p.Y });
            IntPtr root = hit == IntPtr.Zero ? hit : GetAncestor(hit, GA_ROOT);
            if (root == last) continue;      // the same window as the point before
            last = root;
            if (CoversScreen(root, self, screen, work)) return true;
        }
        return false;
    }

    private static bool CoversScreen(IntPtr hWnd, IntPtr self, PixelRect screen, PixelRect work)
    {
        if (hWnd == IntPtr.Zero || hWnd == self || OwnWindows.Contains(hWnd)) return false;
        // Any window that covers the whole screen counts, including a maximized app when the
        // taskbar auto-hides: Riko steps aside (and comes back quietly).
        if (!GetWindowRect(hWnd, out var r)) return false;
        var window = new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
        if (!ScreenCover.Covers(window, screen) &&
            !(IsZoomed(hWnd) && ScreenCover.Fills(window, work))) return false;
        // Not the wallpaper, and not a see-through layer some tools put over everything.
        long ex = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
        return (ex & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) == 0 && !IgnoredClasses.Contains(ClassName(hWnd));
    }

    /// <summary>
    /// The visible top edges of open windows that Riko could stand on.
    /// <paramref name="headroom"/> is the space Riko needs above an edge.
    /// </summary>
    public static IReadOnlyList<PerchEdge> FindWindowEdges(IntPtr self, PixelRect workArea, int minWidth, int headroom)
    {
        var edges = new List<PerchEdge>();
        EnumWindows((hWnd, _) =>
        {
            if (hWnd != self && TryGetTopEdge(hWnd, self, workArea, minWidth, headroom, out var edge))
                edges.Add(edge);
            return true;
        }, IntPtr.Zero);
        return edges;
    }

    /// <summary>
    /// The longest visible stretch of a window's top edge, or false if the window can't be perched on
    /// (closed, minimized, hidden, covered, too narrow, or too close to the top of the screen).
    /// </summary>
    public static bool TryGetTopEdge(IntPtr hWnd, IntPtr self, PixelRect workArea, int minWidth, int headroom,
                                     out PerchEdge edge)
    {
        edge = default;
        if (!IsPerchableWindow(hWnd) || !TryGetFrame(hWnd, out var frame)) return false;
        if (!PerchPlanner.CanStandOn(new PixelRect(frame.Left, frame.Top, frame.Right, frame.Bottom), workArea, minWidth, headroom))
            return false;

        int left = Math.Max(frame.Left, workArea.Left);
        int right = Math.Min(frame.Right, workArea.Right);
        int y = frame.Top;

        // Sample points along the edge and keep the longest run that isn't covered by another window.
        const int samples = 9;
        int step = (right - left) / samples;
        int bestStart = -1, bestLength = 0, runStart = -1;
        for (int i = 0; i < samples; i++)
        {
            int x = left + step * i + step / 2;
            if (IsTopEdgeVisibleAt(hWnd, self, x, y))
            {
                if (runStart < 0) runStart = i;
                int length = i - runStart + 1;
                if (length > bestLength) { bestLength = length; bestStart = runStart; }
            }
            else
            {
                runStart = -1;
            }
        }
        if (bestLength == 0) return false;

        int visibleLeft = left + step * bestStart;
        int visibleRight = bestStart + bestLength == samples ? right : left + step * (bestStart + bestLength);
        if (visibleRight - visibleLeft < minWidth) return false;

        edge = new PerchEdge(hWnd, visibleLeft, visibleRight, y);
        return true;
    }

    /// <summary>
    /// The cheap check, fine to call every frame: the window still exists, is shown, and where its
    /// visible frame is now. Unlike <see cref="TryGetTopEdge"/> it doesn't check whether other windows cover it.
    /// </summary>
    public static bool TryGetPerchFrame(IntPtr hWnd, out PixelRect frame)
    {
        frame = default;
        if (!IsWindow(hWnd) || !IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
        if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
        if (!TryGetFrame(hWnd, out var r)) return false;
        frame = new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
        return true;
    }

    /// <summary>Is another window covering this spot on the window's top edge (both sides of the bird)?</summary>
    public static bool IsSpotCovered(IntPtr hWnd, IntPtr self, int x, int y, int reach) =>
        !IsTopEdgeVisibleAt(hWnd, self, x - reach, y) && !IsTopEdgeVisibleAt(hWnd, self, x + reach, y);

    private static bool IsTopEdgeVisibleAt(IntPtr hWnd, IntPtr self, int x, int y)
    {
        IntPtr hit = WindowFromPoint(new POINT { X = x, Y = y + 3 });
        if (hit == IntPtr.Zero) return false;
        IntPtr root = GetAncestor(hit, GA_ROOT);
        return root == hWnd || root == self || OwnWindows.Contains(root);
    }

    private static bool IsPerchableWindow(IntPtr hWnd)
    {
        if (!IsWindow(hWnd) || !IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
        if (GetWindowTextLength(hWnd) == 0) return false;

        long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
        if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;

        // Windows on other virtual desktops and suspended store apps are "cloaked": present but not shown.
        if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;

        return !IgnoredClasses.Contains(ClassName(hWnd));
    }

    private static IntPtr _appWindow;
    private static PixelRect _appMargins;      // at 96 DPI

    /// <summary>Riko's own window has a see-through margin (for its shadow): birds stand on the card inside it.</summary>
    public static void SetAppWindow(IntPtr hWnd, PixelRect margins) => (_appWindow, _appMargins) = (hWnd, margins);

    /// <summary>The window's visible frame (without the invisible resize borders of Windows 10/11).</summary>
    private static bool TryGetFrame(IntPtr hWnd, out RECT rect)
    {
        if (hWnd == _appWindow && hWnd != IntPtr.Zero)
        {
            if (!GetWindowRect(hWnd, out rect)) return false;
            int dpi = WindowTools.Dpi(hWnd);
            rect.Left += _appMargins.Left * dpi / 96;
            rect.Top += _appMargins.Top * dpi / 96;
            rect.Right -= _appMargins.Right * dpi / 96;
            rect.Bottom -= _appMargins.Bottom * dpi / 96;
            return true;
        }
        if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>()) == 0)
            return true;
        return GetWindowRect(hWnd, out rect);
    }

    private static string ClassName(IntPtr hWnd)
    {
        var sb = new StringBuilder(256);
        return GetClassName(hWnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
    }
}
