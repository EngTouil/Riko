using System.Text.Json;

namespace Riko.Core;

/// <summary>The contents of riko_sprites.json, written by art/pixel/make_riko_anims.py.</summary>
public sealed class SpriteManifest
{
    public int Fps { get; set; } = 12;
    public Dictionary<string, AnimationInfo> Animations { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static SpriteManifest Load(Stream json) =>
        JsonSerializer.Deserialize<SpriteManifest>(json, Options)
        ?? throw new InvalidDataException("riko_sprites.json is empty.");

    public static SpriteManifest Parse(string json) =>
        JsonSerializer.Deserialize<SpriteManifest>(json, Options)
        ?? throw new InvalidDataException("riko_sprites.json is empty.");
}

public sealed class AnimationInfo
{
    /// <summary>File name of the 1x sprite sheet: frames side by side.</summary>
    public string Sheet { get; set; } = "";
    public int FrameWidth { get; set; }
    public int FrameHeight { get; set; }
    /// <summary>Number of distinct frames in the sheet.</summary>
    public int Frames { get; set; }
    /// <summary>Which sheet frame to show at each tick of the loop.</summary>
    public List<int> Order { get; set; } = new();
    /// <summary>The point that sits on the perch (Riko's feet), in frame pixels.</summary>
    public int AnchorX { get; set; }
    public int AnchorY { get; set; }
}

/// <summary>One frame held for several ticks.</summary>
public readonly record struct FrameRun(int Frame, int Ticks);

public static class FrameRuns
{
    /// <summary>
    /// Collapses repeated frames into runs, so the player only wakes up when the picture changes.
    /// [0,0,0,1,1,0] becomes (0,3) (1,2) (0,1).
    /// </summary>
    public static IReadOnlyList<FrameRun> FromOrder(IReadOnlyList<int> order)
    {
        var runs = new List<FrameRun>();
        foreach (int frame in order)
        {
            if (runs.Count > 0 && runs[^1].Frame == frame)
                runs[^1] = runs[^1] with { Ticks = runs[^1].Ticks + 1 };
            else
                runs.Add(new FrameRun(frame, 1));
        }
        return runs;
    }
}
