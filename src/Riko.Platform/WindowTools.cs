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

    /// <summary>
    /// Only moves the window (no resize, no change in stacking): the cheap call for every frame
    /// of a flight. <see cref="Place"/> is for size changes, <see cref="StayOnTop"/> keeps it on top.
    /// </summary>
    public static void Move(IntPtr self, int x, int y) =>
        SetWindowPos(self, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    /// <summary>Puts the window back above other always-on-top windows (like the taskbar after a click).</summary>
    public static void StayOnTop(IntPtr self) =>
        SetWindowPos(self, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    /// <summary>While hidden, the window isn't an always-on-top window either: nothing over your game, not even an invisible one.</summary>
    public static void StepBack(IntPtr self) =>
        SetWindowPos(self, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

    /// <summary>You started a program that isn't needed: another one may bring its window to the front instead.</summary>
    public static void LetOthersComeForward() => AllowSetForegroundWindow(-1);

    /// <summary>The window's DPI (96 = 100% scaling).</summary>
    public static int Dpi(IntPtr self)
    {
        uint dpi = GetDpiForWindow(self);
        return dpi == 0 ? 96 : (int)dpi;
    }
}
