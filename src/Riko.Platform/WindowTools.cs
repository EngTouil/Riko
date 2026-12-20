using static Riko.Platform.NativeMethods;

namespace Riko.Platform;

/// <summary>Things Riko does to its own window. It never touches other windows.</summary>
public static class WindowTools
{
    /// <summary>Hides the window from Alt+Tab and stops it from taking focus when clicked.</summary>
    public static void MakeQuietOverlay(IntPtr self)
    {
        long ex = GetWindowLongPtr(self, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(self, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
    }

    /// <summary>Moves and sizes the window in physical pixels, keeping it on top without activating it.</summary>
    public static void Place(IntPtr self, int x, int y, int width, int height) =>
        SetWindowPos(self, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    /// <summary>The window's DPI (96 = 100% scaling).</summary>
    public static int Dpi(IntPtr self)
    {
        uint dpi = GetDpiForWindow(self);
        return dpi == 0 ? 96 : (int)dpi;
    }
}
