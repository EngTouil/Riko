using System.Text.Json.Serialization;

namespace Riko.Core;

/// <summary>Same order as the rows in assets/garden/plants.png (make_garden.py). Add new ones at the end.</summary>
public enum PlantKind { Fern, Daisy, Tulip, Cactus, Lavender, Sunflower, Strawberry, Clover, Rose, Mint, Blossom, Lemon, Star, Moon }

public static class Plants
{
    /// <summary>Pictures per kind and size: sprout, small, bigger, bud, full.</summary>
    public const int Stages = 5;

    private static readonly PlantKind[] Common =
    {
        PlantKind.Fern, PlantKind.Daisy, PlantKind.Tulip, PlantKind.Cactus, PlantKind.Lavender, PlantKind.Sunflower,
        PlantKind.Strawberry, PlantKind.Clover, PlantKind.Rose, PlantKind.Mint,
    };
    private static readonly PlantKind[] Rare = { PlantKind.Blossom, PlantKind.Lemon, PlantKind.Star };

    public static bool IsRare(PlantKind kind) => kind >= PlantKind.Blossom;

    /// <summary>About one in ten is a rare one. The moon flower never comes by luck. Never the same kind twice in a row.</summary>
    public static PlantKind Pick(Random rng, PlantKind? last = null)
    {
        while (true)
        {
            PlantKind kind = rng.Next(10) == 0 ? Rare[rng.Next(Rare.Length)] : Common[rng.Next(Common.Length)];
            if (kind != last) return kind;
        }
    }

    /// <summary>0 small, 1 medium, 2 big: longer sessions grow bigger plants.</summary>
    public static int SizeFor(FocusPreset preset) => preset.FocusMinutes >= 90 ? 2 : preset.FocusMinutes >= 50 ? 1 : 0;

    /// <summary>Which picture fits, for how much of the session is done (0 to 1). Only a finished session shows the full plant.</summary>
    public static int Stage(double done) => done < 0.08 ? -1 : done < 0.3 ? 0 : done < 0.55 ? 1 : done < 0.8 ? 2 : 3;

    public static string Name(PlantKind kind) => kind switch
    {
        PlantKind.Clover => "Lucky clover",
        PlantKind.Blossom => "Cherry blossom",
        PlantKind.Lemon => "Lemon tree",
        PlantKind.Star => "Star flower",
        PlantKind.Moon => "Moon flower",
        _ => kind.ToString(),
    };
}

/// <summary>One plant: grown during one focus session.</summary>
public sealed class GardenPlant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public PlantKind Kind { get; set; }
    public int Size { get; set; }
    public DateTime PlantedAt { get; set; }
    public int Minutes { get; set; }
    /// <summary>What you worked on, if you picked a task.</summary>
    public string? Task { get; set; }

    /// <summary>From Riko, on your first day. It didn't need a focus session.</summary>
    public bool Gift { get; set; }

    [JsonIgnore] public Guid? TaskId { get; set; }

    /// <summary>"Grew on 22 Dec 2026 at 15:04, in 25 minutes"</summary>
    public string Story => Gift ? FormattableString.Invariant($"A gift from Riko, {PlantedAt:d MMM yyyy}") : FormattableString.Invariant($"Grew on {PlantedAt:d MMM yyyy} at {PlantedAt:HH:mm}, in {Minutes} minutes");
}

/// <summary>The plants from your focus sessions, the one in the pot, and how much you focused today.</summary>
public sealed class GardenData
{
    public const int Room = 100;

    public List<GardenPlant> Plants { get; set; } = new();
    /// <summary>Grown while the garden was full. They move in as soon as there is room.</summary>
    public List<GardenPlant> Waiting { get; set; } = new();
    public DateTime Day { get; set; }
    public int MinutesToday { get; set; }
    public int SessionsToday { get; set; }

    /// <summary>Growing right now.</summary>
    [JsonIgnore] public GardenPlant? Growing { get; private set; }
    /// <summary>Just grown: stays in the pot until the next session.</summary>
    [JsonIgnore] public GardenPlant? InPot { get; private set; }
    /// <summary>The last session stopped early: just a sprout in the pot.</summary>
    [JsonIgnore] public bool Sprout { get; private set; }
    /// <summary>The task of the session that just ended: is it done?</summary>
    [JsonIgnore] public Guid? AskAbout { get; set; }

    [JsonIgnore] public bool IsFull => Plants.Count >= Room;
    [JsonIgnore] public GardenPlant? Latest => Plants.Count > 0 ? Plants[^1] : null;

    /// <summary>A first plant to start with. Only once, and only for an empty garden.</summary>
    public bool GiveFirstPlant(DateTime now)
    {
        if (Plants.Count > 0 || Waiting.Count > 0) return false;
        Plants.Add(new GardenPlant { Kind = PlantKind.Daisy, PlantedAt = now, Gift = true });
        return true;
    }

    public void Begin(FocusPreset preset, DateTime now, Random rng, TodoItem? task = null)
    {
        Growing = new GardenPlant
        {
            Kind = Core.Plants.Pick(rng, (Waiting.Count > 0 ? Waiting[^1] : Latest)?.Kind),
            Size = Core.Plants.SizeFor(preset),
            PlantedAt = now,
            Minutes = preset.FocusMinutes,
            Task = task?.Text,
            TaskId = task?.Id,
        };
        InPot = null;
        Sprout = false;
        AskAbout = null;
    }

    /// <summary>The whole session is done: the plant is grown. Null if nothing was growing.</summary>
    public GardenPlant? Finish(DateTime now)
    {
        if (Growing is not { } plant) return null;
        Growing = null;
        if (now.Date > plant.PlantedAt.Date) plant.Kind = PlantKind.Moon;     // you worked past midnight: a surprise
        InPot = plant;
        AskAbout = plant.TaskId;
        Count(plant.Minutes, now);
        SessionsToday++;
        if (IsFull) Waiting.Add(plant);
        else Plants.Add(plant);
        return plant;
    }

    /// <summary>Stopped early: only a sprout, but the minutes count. Returns those minutes.</summary>
    public int StopEarly(TimeSpan worked, DateTime now)
    {
        if (Growing is null) return 0;
        Growing = null;
        int minutes = Math.Max(0, (int)worked.TotalMinutes);
        Sprout = minutes > 0;
        Count(minutes, now);
        return minutes;
    }

    public void Remove(Guid id)
    {
        Plants.RemoveAll(p => p.Id == id);
        while (!IsFull && Waiting.Count > 0)
        {
            Plants.Add(Waiting[0]);
            Waiting.RemoveAt(0);
        }
    }

    private void Count(int minutes, DateTime now)
    {
        NewDay(now);
        MinutesToday += minutes;
    }

    private void NewDay(DateTime now)
    {
        if (Day.Date == now.Date) return;
        Day = now.Date;
        MinutesToday = 0;
        SessionsToday = 0;
    }

    /// <summary>"Today: 2 sessions, 50 minutes"</summary>
    public string TodayLine(DateTime now)
    {
        NewDay(now);
        if (MinutesToday == 0) return "No focus yet today";
        string minutes = MinutesToday == 1 ? "1 minute" : $"{MinutesToday} minutes";
        return SessionsToday switch
        {
            0 => $"Today: {minutes}",
            1 => $"Today: 1 session, {minutes}",
            _ => $"Today: {SessionsToday} sessions, {minutes}",
        };
    }
}

/// <summary>%AppData%\Riko\garden.json</summary>
public sealed class GardenStore : JsonStore<GardenData>
{
    public GardenStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("garden.json");

    protected override void Repair(GardenData data)
    {
        data.Plants ??= new();
        data.Waiting ??= new();
        foreach (var list in new[] { data.Plants, data.Waiting })
        {
            list.RemoveAll(p => p is null || !Enum.IsDefined(p.Kind));
            foreach (GardenPlant p in list) p.Size = Math.Clamp(p.Size, 0, 2);
        }
        data.MinutesToday = Math.Max(0, data.MinutesToday);
        data.SessionsToday = Math.Max(0, data.SessionsToday);
    }
}
