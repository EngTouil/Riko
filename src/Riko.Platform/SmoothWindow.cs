using System.Runtime.InteropServices;

namespace Riko.Platform;

/// <summary>
/// See-through corners and a soft shadow for a normal window. WPF's own way (AllowsTransparency) copies every frame
/// from the graphics card back to memory and hands it to Windows again. Here Windows only learns that the window has
/// transparent parts, and the graphics card does the rest.
/// </summary>
public static class SmoothWindow
{
    /// <summary>Call when the window has its handle and its background is transparent.</summary>
    public static bool LetThrough(nint window)
    {
        // "Blur behind" with an empty region: no blur anywhere, but the transparency counts. (No frame or shadow of
        // Windows' own comes with it, unlike with an extended glass frame.)
        nint nowhere = CreateRectRgn(0, 0, -1, -1);
        try
        {
            var how = new BlurBehind { Flags = 1 | 2, Enable = 1, Region = nowhere };
            bool works = DwmEnableBlurBehindWindow(window, how) == 0;
            int plain = 1, none = unchecked((int)0xFFFFFFFE);
            _ = DwmSetWindowAttribute(window, 33, plain, 4);       // Windows 11: don't round it, we do that
            _ = DwmSetWindowAttribute(window, 34, none, 4);        // Windows 11: no border line
            return works;
        }
        finally { DeleteObject(nowhere); }
    }

    /// <summary>The same with Windows' glass frame stretched over the whole window. Only to compare.</summary>
    public static bool Glass(nint window)
    {
        var all = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        return DwmExtendFrameIntoClientArea(window, all) == 0;
    }

    /// <summary>How many pictures a second the screen shows.</summary>
    public static int ScreenRate()
    {
        nint screen = GetDC(0);
        try { return GetDeviceCaps(screen, 116); }
        finally { _ = ReleaseDC(0, screen); }
    }

    /// <summary>One pixel of the screen, 0xBBGGRR. Only the speed test uses it, on its own two windows.</summary>
    public static int PixelAt(int x, int y)
    {
        nint screen = GetDC(0);
        try { return GetPixel(screen, x, y); }
        finally { _ = ReleaseDC(0, screen); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind
    {
        public uint Flags;
        public int Enable;
        public nint Region;
        public int OnMaximized;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(nint window, in Margins margins);
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(nint window, in BlurBehind how);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int what, in int value, int size);
    [DllImport("gdi32.dll")] private static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(nint thing);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(nint dc, int what);
    [DllImport("gdi32.dll")] private static extern int GetPixel(nint dc, int x, int y);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
}
