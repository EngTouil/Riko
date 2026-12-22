using System.Text.Json;

namespace Riko.Core;

/// <summary>The contents of birds.json, written by art/pixel/export_birds.py.</summary>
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
        ?? throw new InvalidDataException("birds.json is empty.");

    public static SpriteManifest Parse(string json) =>
        JsonSerializer.Deserialize<SpriteManifest>(json, Options)
        ?? throw new InvalidDataException("birds.json is empty.");
}

public sealed class AnimationInfo
{
    /// <summary>File name of the picture that holds the frames (one per bird, day and night).</summary>
    public string Sheet { get; set; } = "";
    /// <summary>Where this animation starts in that picture, and how many frames sit side by side.</summary>
    public int SheetY { get; set; }
    public int Columns { get; set; } = int.MaxValue;
    public int FrameWidth { get; set; }
    public int FrameHeight { get; set; }
    /// <summary>Number of distinct frames in the sheet.</summary>
    public int Frames { get; set; }
    /// <summary>Which frame to show at each step.</summary>
    public List<int> Order { get; set; } = new();
    /// <summary>How long each step lasts, in milliseconds. Missing: one tick of the manifest's fps.</summary>
    public List<int>? Ms { get; set; }
    /// <summary>The point that sits on the perch (Riko's feet), in frame pixels.</summary>
    public int AnchorX { get; set; }
    public int AnchorY { get; set; }
}

/// <summary>One frame held for some milliseconds.</summary>
public readonly record struct FrameRun(int Frame, int Ms);

public static class FrameRuns
{
    /// <summary>
    /// Merges repeated frames, so the player only wakes up when the picture changes.
    /// Frames 0,0,1 lasting 80,80,50 ms become (0,160) (1,50).
    /// </summary>
    public static IReadOnlyList<FrameRun> From(IReadOnlyList<int> order, IReadOnlyList<int>? ms, int fps)
    {
        int tick = 1000 / Math.Max(1, fps);
        var runs = new List<FrameRun>();
        for (int i = 0; i < order.Count; i++)
        {
            int length = ms is not null && i < ms.Count ? Math.Max(10, ms[i]) : tick;
            if (runs.Count > 0 && runs[^1].Frame == order[i])
                runs[^1] = runs[^1] with { Ms = runs[^1].Ms + length };
            else
                runs.Add(new FrameRun(order[i], length));
        }
        return runs;
    }

    /// <summary>Which run is showing <paramref name="ms"/> into the loop (to switch looks without restarting the breathing).</summary>
    public static int RunAt(IReadOnlyList<FrameRun> runs, int ms)
    {
        int total = runs.Sum(r => r.Ms);
        if (total <= 0) return 0;
        ms %= total;
        for (int i = 0; i < runs.Count; i++)
        {
            if (ms < runs[i].Ms) return i;
            ms -= runs[i].Ms;
        }
        return 0;
    }
}
