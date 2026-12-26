using System;
using System.Windows;
using System.Windows.Media;

namespace Riko.App;

/// <summary>The app's colors: cream by day, cocoa in dark mode. Change them here, every page follows.</summary>
public static class Theme
{
    private static readonly (string Key, string Light, string Cocoa)[] Colors =
    {
        ("Ink",           "#2F2D38", "#F6ECE0"),   // text
        ("Muted",         "#8A8696", "#B9A99B"),   // quiet text
        ("Cream",         "#FFFCF7", "#2F2723"),   // the window by day, and Riko's speech bubbles
        ("Card",          "#FFFFFF", "#3B322D"),
        ("Line",          "#F0E9DE", "#4A3F39"),   // card edges and dividers
        ("Soft",          "#F3EEE6", "#473C36"),   // soft buttons, the tab bar
        ("SoftHover",     "#ECE5DA", "#53473F"),
        ("SoftEdge",      "#E3DACC", "#382F2A"),
        ("RowHover",      "#FBF8F3", "#433934"),
        ("TabPill",       "#FFFFFF", "#5E5048"),
        ("Accent",        "#6BAF5A", "#7F9B5E"),
        ("AccentHover",   "#5E9E4F", "#8CA96A"),
        ("AccentPressed", "#538C46", "#6C8650"),
        ("AccentEdge",    "#528B45", "#5D7345"),
        ("ToggleOff",     "#DDD6CB", "#64564D"),
        ("Badge",         "#EAF5E1", "#40432F"),   // soft green
        ("Danger",        "#E0766B", "#C66F5E"),
        ("DangerEdge",    "#BC5A50", "#95503F"),
        ("HappyColor",    "#F2899A", "#D98D85"),
        ("EnergyColor",   "#F2BE4E", "#D9AE63"),
        ("BoredColor",    "#9D93DD", "#AD9ABD"),
        ("OnColor",       "#FFFFFF", "#FAF0E2"),   // text, ticks and knobs on a colored button
        ("HoverInk",      "#000000", "#FFFFFF"),   // laid over buttons under the mouse, almost see-through
    };

    public static bool IsDark { get; private set; }

    /// <summary>For the few places that paint with colors directly.</summary>
    public static event Action? Changed;

    /// <summary>Just before the colors change, so the window can keep a picture of the old ones and fade.</summary>
    public static event Action<bool>? Changing;

    public static void Apply(bool dark)
    {
        if (dark != IsDark) Changing?.Invoke(dark);
        IsDark = dark;
        foreach (var (key, light, cocoa) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? cocoa : light));
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }
        Application.Current.Resources["WindowBack"] = dark ? Dusk() : Application.Current.Resources["Cream"];
        Changed?.Invoke();
    }

    /// <summary>The window in dark mode: warm at the top, darker and darker to the bottom.</summary>
    private static Brush Dusk()
    {
        var dusk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (color, at) in new[] { ("#352C27", 0.0), ("#2A221E", 0.45), ("#191310", 1.0) })
            dusk.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(color), at));
        dusk.Freeze();
        return dusk;
    }

    public static Color Get(string key) => ((SolidColorBrush)Application.Current.Resources[key]).Color;
}
