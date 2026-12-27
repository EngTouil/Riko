namespace Riko.Core;

/// <summary>One screen of the PC. <paramref name="Work"/> is without the taskbar.</summary>
public sealed record ScreenInfo(string Name, PixelRect Bounds, PixelRect Work, bool IsMain);

/// <summary>Riko lives on one screen: the main one, or the one you chose.</summary>
public static class Screens
{
    /// <summary>The chosen one. If it isn't there now (unplugged): the main one, and your choice waits.</summary>
    public static ScreenInfo? Pick(IReadOnlyList<ScreenInfo> all, string chosen) =>
        (chosen.Length > 0 ? all.FirstOrDefault(s => s.Name == chosen) : null) ?? all.FirstOrDefault(s => s.IsMain) ?? all.FirstOrDefault();

    /// <summary>For the settings: the main one first, the others from left to right. The main one is saved as "".</summary>
    public static (string Text, string Value)[] Choices(IReadOnlyList<ScreenInfo> all) =>
        [.. all.Where(s => s.IsMain).Select(_ => ("Main", "")),
         .. all.Where(s => !s.IsMain).OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).Select((s, i) => ($"Screen {i + 2}", s.Name))];

    /// <summary>Is there another screen right behind this side? Then he can't hide behind that edge.</summary>
    /// <param name="side">1: right, -1: left.</param>
    public static bool HasNeighbour(IReadOnlyList<ScreenInfo> all, ScreenInfo here, int side) =>
        all.Any(s => s != here && s.Bounds.Top < here.Bounds.Bottom && s.Bounds.Bottom > here.Bounds.Top &&
                     (side > 0 ? Math.Abs(s.Bounds.Left - here.Bounds.Right) < 40 : Math.Abs(s.Bounds.Right - here.Bounds.Left) < 40));
}
