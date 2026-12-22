using System;
using System.IO;
using System.Linq;
using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class GardenTests
{
    private static readonly DateTime Noon = new(2026, 12, 22, 12, 0, 0);
    private readonly Random _rng = new(5);

    private GardenPlant Grow(GardenData g, FocusPreset preset, DateTime start, TodoItem? task = null)
    {
        g.Begin(preset, start, _rng, task);
        return g.Finish(start.AddMinutes(preset.FocusMinutes))!;
    }

    [Fact]
    public void A_full_session_grows_a_plant_and_counts()
    {
        var g = new GardenData();
        var task = new TodoItem { Text = "TP6" };
        GardenPlant p = Grow(g, FocusPreset.Long, Noon, task);
        Assert.Same(p, Assert.Single(g.Plants));
        Assert.Equal(1, p.Size);
        Assert.Equal("TP6", p.Task);
        Assert.Equal(task.Id, g.AskAbout);
        Assert.Same(p, g.InPot);
        Assert.Equal("Today: 1 session, 50 minutes", g.TodayLine(Noon));
        Assert.Equal("Grew on 22 Dec 2026 at 12:00, in 50 minutes", p.Story);
    }

    [Fact]
    public void Stopping_early_gives_a_sprout_but_the_minutes_count()
    {
        var g = new GardenData();
        g.Begin(FocusPreset.Short, Noon, _rng);
        Assert.Equal(12, g.StopEarly(TimeSpan.FromMinutes(12.8), Noon.AddMinutes(13)));
        Assert.Empty(g.Plants);
        Assert.True(g.Sprout);
        Assert.Equal("Today: 12 minutes", g.TodayLine(Noon));
        Assert.Null(g.Finish(Noon));
        Assert.Equal(0, g.StopEarly(TimeSpan.FromMinutes(5), Noon));      // nothing is growing anymore
        Assert.Equal("No focus yet today", g.TodayLine(Noon.AddDays(1)));
    }

    [Fact]
    public void Past_midnight_a_moon_flower_grows()
    {
        var g = new GardenData();
        Assert.Equal(PlantKind.Moon, Grow(g, FocusPreset.Short, new DateTime(2026, 12, 22, 23, 50, 0)).Kind);
        Assert.NotEqual(PlantKind.Moon, Grow(g, FocusPreset.Short, Noon).Kind);
    }

    [Fact]
    public void A_full_garden_makes_new_plants_wait_until_there_is_room()
    {
        var g = new GardenData();
        for (int i = 0; i < GardenData.Room; i++) Grow(g, FocusPreset.Short, Noon.AddDays(i));
        GardenPlant late = Grow(g, FocusPreset.Deep, Noon.AddDays(200));
        GardenPlant later = Grow(g, FocusPreset.Deep, Noon.AddDays(201));
        Assert.Equal(GardenData.Room, g.Plants.Count);
        Assert.Equal(2, g.Waiting.Count);
        g.Remove(g.Plants[0].Id);
        Assert.Same(late, g.Latest);
        Assert.Same(later, Assert.Single(g.Waiting));
    }

    [Fact]
    public void Luck_gives_about_one_rare_plant_in_ten_and_never_the_moon()
    {
        var kinds = Enumerable.Range(0, 5000).Select(_ => Plants.Pick(_rng)).ToList();
        Assert.InRange(kinds.Count(Plants.IsRare), 350, 650);
        Assert.DoesNotContain(PlantKind.Moon, kinds);
        Assert.Equal(13, kinds.Distinct().Count());
    }

    [Fact]
    public void Never_the_same_plant_twice_in_a_row()
    {
        var g = new GardenData();
        for (int i = 0; i < 90; i++) Grow(g, FocusPreset.Short, Noon.AddDays(i));
        Assert.All(g.Plants.Zip(g.Plants.Skip(1)), p => Assert.NotEqual(p.First.Kind, p.Second.Kind));
    }

    [Fact]
    public void It_grows_step_by_step_and_is_only_full_at_the_end()
    {
        Assert.Equal(-1, Plants.Stage(0));
        int last = -1;
        for (double d = 0; d <= 1; d += 0.01)
        {
            int s = Plants.Stage(d);
            Assert.InRange(s, last, Math.Min(last + 1, Plants.Stages - 2));
            last = s;
        }
        Assert.Equal(Plants.Stages - 2, last);
    }

    [Fact]
    public void The_garden_survives_a_restart()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var g = new GardenData();
            Grow(g, FocusPreset.Deep, Noon, new TodoItem { Text = "Study" });
            new GardenStore(path).Save(g);
            GardenData back = new GardenStore(path).Load();
            Assert.Equal("Study", Assert.Single(back.Plants).Task);
            Assert.Equal(90, back.MinutesToday);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Time_worked_does_not_count_pauses()
    {
        var f = new FocusSession();
        f.Start(FocusPreset.Short, Noon);
        f.Pause(Noon.AddMinutes(5));
        f.Resume(Noon.AddMinutes(30));
        Assert.Equal(TimeSpan.FromMinutes(7), f.Worked(Noon.AddMinutes(32)));
    }
}
