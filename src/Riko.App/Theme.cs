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
        ("Cream",         "#FFFCF7", "#2F2723"),   // the window
        ("Card",          "#FFFFFF", "#3B322D"),
        ("Line",          "#F0E9DE", "#4A3F39"),   // card edges and dividers
        ("Soft",          "#F3EEE6", "#473C36"),   // soft buttons, the tab bar
        ("SoftHover",     "#ECE5DA", "#53473F"),
        ("SoftEdge",      "#E3DACC", "#382F2A"),
        ("RowHover",      "#FBF8F3", "#433934"),
        ("TabPill",       "#FFFFFF", "#5E5048"),
        ("Accent",        "#6BAF5A", "#669F55"),
        ("AccentHover",   "#5E9E4F", "#74AF62"),
        ("AccentPressed", "#538C46", "#55874A"),
        ("AccentEdge",    "#528B45", "#4A7540"),
        ("ToggleOff",     "#DDD6CB", "#64564D"),
        ("Badge",         "#EAF5E1", "#3D4735"),   // soft green
        ("Danger",        "#E0766B", "#CF6D62"),
        ("DangerEdge",    "#BC5A50", "#9E4F46"),
        ("HappyColor",    "#F2899A", "#EE8C9C"),
        ("EnergyColor",   "#F2BE4E", "#EDBE58"),
        ("BoredColor",    "#9D93DD", "#A79DE0"),
        ("HoverInk",      "#000000", "#FFFFFF"),   // laid over buttons under the mouse, almost see-through
    };

    public static bool IsDark { get; private set; }

    /// <summary>For the few places that paint with colors directly.</summary>
    public static event Action? Changed;

    public static void Apply(bool dark)
    {
        IsDark = dark;
        foreach (var (key, light, cocoa) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? cocoa : light));
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }
        Changed?.Invoke();
    }

    public static Color Get(string key) => ((SolidColorBrush)Application.Current.Resources[key]).Color;
}
