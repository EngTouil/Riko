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

/// <summary>Riko closes (or the power goes) in the middle of a focus.</summary>
public sealed class UnfinishedFocusTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 27, 14, 0, 0);
    private readonly string _path = Path.Combine(Path.GetTempPath(), "riko-garden-" + Guid.NewGuid() + ".json");
    public void Dispose() => File.Delete(_path);

    private static readonly TodoItem Homework = new() { Text = "TP6" };

    /// <summary>A 90 minute focus, <paramref name="worked"/> long; then Riko closes and comes back.</summary>
    private GardenData CloseAfter(double worked, DateTime? back = null, Action<GardenData>? before = null)
    {
        var garden = new GardenData();
        before?.Invoke(garden);
        garden.Begin(FocusPreset.Deep, T0, new Random(1), Homework);
        garden.Keep(TimeSpan.FromMinutes(worked), T0.AddMinutes(worked));
        new GardenStore(_path).Save(garden);
        GardenData again = new GardenStore(_path).Load();
        Minutes = again.Recover(back ?? T0.AddMinutes(worked + 5));
        return again;
    }

    private int Minutes { get; set; }

    [Fact]
    public void TheMinutes_AreSaved_AndCountedOnce()
    {
        GardenData garden = CloseAfter(37.6);
        Assert.Equal(37, Minutes);                                 // for the task
        Assert.Equal("Today: 37 minutes", garden.TodayLine(T0.AddHours(1)));
        new GardenStore(_path).Save(garden);
        GardenData third = new GardenStore(_path).Load();
        Assert.Equal(0, third.Recover(T0.AddHours(1)));            // started once more: not again
        Assert.Equal(37, third.MinutesToday);
    }

    [Fact]
    public void GoingOn_GivesTheSamePlant_AndOnlyTheRest()
    {
        GardenData garden = CloseAfter(40);
        Assert.True(garden.CanContinue(T0.AddHours(2)));
        PlantKind kind = garden.Unfinished!.Plant.Kind;
        UnfinishedFocus cut = garden.Continue()!;
        Assert.Equal(Homework.Id, cut.TaskId);

        var session = new FocusSession();
        session.Start(cut.Preset!, T0, cut.Worked);
        Assert.Equal(50, session.Remaining(T0).TotalMinutes, 3);
        Assert.Equal(FocusEvent.None, session.Update(T0.AddMinutes(49)));
        Assert.Equal(FocusEvent.FocusEnded, session.Update(T0.AddMinutes(50)));

        GardenPlant plant = garden.Finish(T0.AddHours(3))!;
        Assert.Equal((kind, 90), (plant.Kind, plant.Minutes));
        Assert.Equal(50, plant.Minutes - garden.CountedBefore);    // for the task
        Assert.Equal("Today: 1 session, 90 minutes", garden.TodayLine(T0.AddHours(3)));
        Assert.Null(garden.Unfinished);
    }

    [Fact]
    public void ClosedTwice_StillCountsEveryMinuteOnce()
    {
        GardenData garden = CloseAfter(30);
        garden.Continue();
        garden.Keep(TimeSpan.FromMinutes(45), T0.AddHours(1));
        new GardenStore(_path).Save(garden);
        GardenData again = new GardenStore(_path).Load();
        Assert.Equal(15, again.Recover(T0.AddHours(1)));
        Assert.Equal(45, again.MinutesToday);
        again.Continue();
        Assert.Equal(5, again.StopEarly(TimeSpan.FromMinutes(50), T0.AddHours(2)));
        Assert.Equal(50, again.MinutesToday);
        Assert.Null(again.Unfinished);
    }

    [Fact]
    public void TheNextDay_TheTaskGetsItsMinutes_ButTodayIsEmpty()
    {
        GardenData garden = CloseAfter(20, back: T0.AddDays(1).AddHours(-3));
        Assert.Equal(20, Minutes);
        Assert.Equal("No focus yet today", garden.TodayLine(T0.AddDays(1).AddHours(-3)));
        Assert.True(garden.CanContinue(T0.AddDays(1).AddHours(-3)));
        Assert.False(garden.CanContinue(T0.AddDays(2)));           // too long ago to ask
        garden.Continue();
        Assert.NotEqual(PlantKind.Moon, garden.Finish(T0.AddDays(1))!.Kind);      // that one is for working past midnight
    }

    [Fact]
    public void LessThanAMinute_IsNothingToAskAbout()
    {
        GardenData garden = CloseAfter(0.7);
        Assert.Equal(0, Minutes);
        Assert.False(garden.CanContinue(T0.AddMinutes(5)));
    }

    [Fact]
    public void ANewFocus_ForgetsTheOldOne()
    {
        GardenData garden = CloseAfter(37);
        garden.Begin(FocusPreset.Short, T0.AddHours(1), new Random(2));
        Assert.Null(garden.Unfinished);
        Assert.Equal(0, garden.CountedBefore);
        garden.Finish(T0.AddHours(2));
        Assert.Equal(37 + 25, garden.MinutesToday);
    }

    [Theory]
    [InlineData("{\"Plant\":null}")]
    [InlineData("{\"Plant\":{\"Kind\":99,\"Minutes\":25}}")]
    [InlineData("{\"Plant\":{\"Kind\":1,\"Minutes\":26}}")]
    [InlineData("{\"Plant\":{\"Kind\":1,\"Minutes\":25},\"WorkedSeconds\":99999}")]
    [InlineData("{\"Plant\":{\"Kind\":1,\"Minutes\":25},\"WorkedSeconds\":60,\"Counted\":-5}")]
    public void ADamagedOne_IsDropped_AndThePlantsStay(string cut)
    {
        File.WriteAllText(_path, "{\"Plants\":[{\"Kind\":2,\"Minutes\":25}],\"Unfinished\":" + cut + "}");
        GardenData garden = new GardenStore(_path).Load();
        Assert.Null(garden.Unfinished);
        Assert.Single(garden.Plants);
    }
}
