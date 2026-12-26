namespace Riko.Core;

/// <summary>
/// Feather colors. No new drawings: every shade of the feathers gets another color, from dark to light, and the rest
/// (crest, face, cheeks, beak, feet, hats) stays as it is.
/// </summary>
public static class Feathers
{
    /// <summary>Five colors from the darkest shade to the lightest.</summary>
    private static readonly Dictionary<string, uint[]> Ramps = new()
    {
        ["gray"] = [0x62626C, 0x8A8A95, 0xB0B0BA, 0xCDCDD5, 0xEAEAEF],
        ["white"] = [0x8C93AB, 0xB4BBCE, 0xD6DBE7, 0xEDF0F6, 0xFFFFFF],
        ["yellow"] = [0xA87C28, 0xCFA23C, 0xEBC45C, 0xF6D983, 0xFDEFB8],
        ["cinnamon"] = [0x6A4632, 0x936547, 0xBB8B65, 0xD9B48F, 0xF3E0C8],
        ["pink"] = [0xA44E6B, 0xCC7690, 0xEA9FB3, 0xF6C2CF, 0xFDE5EB],
        ["mint"] = [0x3B7A6B, 0x5FA18D, 0x8CC8B2, 0xB6E1CE, 0xE0F6EB],
        ["sky"] = [0x3A6798, 0x5F8DBF, 0x8FB7E0, 0xBAD6F0, 0xE4F1FC],
    };

    /// <summary>The shades in the pictures (art/pixel/bird_rig.py), and how light each one is: 0 to 1.</summary>
    private static readonly (uint Color, double Light)[]
        Riko = [(0x565660, 0), (0x7C7C88, 0.15), (0x6C6C76, 0.18), (0x70707A, 0.2), (0x92929C, 0.42), (0x9696A0, 0.45), (0x9C9CA6, 0.5), (0xB8B8C0, 0.68), (0xC8C8D0, 0.8), (0xDEDEE4, 0.92), (0xE4E4EA, 1)],
        Friend = [(0xA4A9B9, 0), (0xBEC8DC, 0.12), (0xB6BAC6, 0.2), (0xCDD4E2, 0.3), (0xD6DCE8, 0.45), (0xE2E7F1, 0.55), (0xE4E9F2, 0.6), (0xF3F5FA, 0.78), (0xFAFBFE, 0.95), (0xFFFFFF, 1)];

    public static IEnumerable<string> Names => Ramps.Keys;

    /// <summary>Old color to new color, for one bird. Colors are 0xRRGGBB.</summary>
    public static IReadOnlyDictionary<uint, uint> Map(bool friend, string feather)
    {
        uint[] ramp = Ramps[feather];
        var map = new Dictionary<uint, uint>();
        foreach (var (color, light) in friend ? Friend : Riko)
        {
            int step = Math.Min(3, (int)(light * 4));
            double rest = light * 4 - step;
            uint Mix(int shift)
            {
                double a = ramp[step] >> shift & 255, b = ramp[step + 1] >> shift & 255;
                return (uint)Math.Round(a + (b - a) * rest) << shift;
            }
            map[color] = Mix(16) | Mix(8) | Mix(0);
        }
        return map;
    }
}
