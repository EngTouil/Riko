using System.Runtime.CompilerServices;
using Riko.Core;

namespace Riko.Core.Tests;

public class BirdMotionTests
{
    [Theory]
    [InlineData(60, 0, Look.Level)]
    [InlineData(60, -60, Look.Up)]
    [InlineData(40, 60, Look.Down)]
    [InlineData(0, -40, Look.Quarter)]
    [InlineData(-60, 0, Look.Back)]
    [InlineData(400, 0, Look.Level)]
    [InlineData(-400, 0, Look.Level)]
    public void HeadPointsAtTheCursor(double ahead, double below, Look look) =>
        Assert.Equal(look, HeadLook.Toward(ahead, below));

    [Fact]
    public void HeadTurnsStepByStep_AndAlwaysArrives()
    {
        foreach (Look from in Enum.GetValues<Look>())
        foreach (Look to in Enum.GetValues<Look>())
        {
            Look at = from;
            int steps = 0;
            while (at != to && steps < 10) { at = HeadLook.Step(at, to); steps++; }
            Assert.Equal(to, at);
            Assert.True(steps <= 6);
        }
        Assert.Equal(Look.Quarter, HeadLook.Step(Look.Level, Look.Back));
    }

    [Fact]
    public void Wings_FlapUp_GlideDown()
    {
        var air = new AirPose();
        string pose = "";
        for (int i = 0; i < 60; i++) pose = air.Update(i / 60.0, -i * 0.8);     // 48 px/s up
        Assert.Equal("fly", pose);
        for (int i = 60; i < 120; i++) pose = air.Update(i / 60.0, -48 + (i - 60) * 0.8);
        Assert.Equal("glide", pose);
        for (int i = 120; i < 200; i++) pose = air.Update(i / 60.0, 0);
        Assert.Equal("cruise", pose);
    }

    private static string Drag(HeldPose held, double seconds, double vx, double vy = 0)
    {
        string pose = "";
        for (int i = 0; i < seconds * 60; i++) pose = held.Update(1 / 60.0, vx, vy);
        return pose;
    }

    [Fact]
    public void Held_TrailsBehindYourHand_ThenSwingsAndSettles()
    {
        var held = new HeldPose();
        held.Reset(facingRight: false);
        Assert.Equal("held_4", Drag(held, 1, 0));
        Assert.Equal("held_6", Drag(held, 2, -150));    // dragged forward: the body trails behind

        var seen = new HashSet<string>();
        for (int i = 0; i < 40; i++) seen.Add(held.Update(1 / 60.0, 0, 0));
        Assert.Contains(seen, p => p is "held_2" or "held_3");   // you stop: it swings past the middle
        Assert.Equal("held_4", Drag(held, 3, 0));
    }

    [Fact]
    public void Held_ReactsToFastUpAndDown()
    {
        var held = new HeldPose();
        held.Reset(false);
        Assert.StartsWith("held_flap_", Drag(held, 1, -500));
        Assert.StartsWith("held_up_", Drag(held, 1, 0, -400));
        Assert.StartsWith("held_down_", Drag(held, 1, 0, 400));
    }

    [Fact]
    public void Held_FacesTheWayYouDrag_ButShakingDoesNotFlipIt()
    {
        var held = new HeldPose();
        held.Reset(false);
        Drag(held, 0.6, 200);
        Assert.True(held.FacingRight);
        for (int i = 0; i < 12; i++)
        {
            Drag(held, 0.12, i % 2 == 0 ? -500 : 500);
            Assert.True(held.FacingRight);
        }
    }

    [Fact]
    public void Playing_MakesABirdPlayful_ForAFewMinutes()
    {
        var now = new DateTime(2026, 12, 22, 12, 0, 0);
        var play = new Playfulness();
        Assert.Equal(Pace.Normal, play.PaceAt(now, Temper.Normal));
        play.PlayedWith(now);
        Assert.Equal(Pace.Playful, play.PaceAt(now.AddMinutes(2), Temper.Normal));
        Assert.Equal(Pace.Calm, play.PaceAt(now.AddMinutes(2), Temper.Quiet));      // Quiet: always calm
        Assert.Equal(Pace.Normal, play.PaceAt(now.AddMinutes(4), Temper.Normal));
        Assert.Equal(Pace.Playful, play.PaceAt(now.AddMinutes(60), Temper.Playful));
    }

    [Fact]
    public void Singing_LastsAsLongAsTheSong()
    {
        foreach (string name in new[] { "sing", "sing_show", "sing_night", "sing_show_night" })
            Assert.InRange(Birds().Animations[name].Ms!.Sum(), 6900, 7050);   // riko_click.wav is 6.97 s
    }

    [Fact]
    public void IdleActs_LivelyDoesMoreThanCalm_AndNeverRepeatsABigOne()
    {
        int Count(Pace pace)
        {
            var now = new DateTime(2026, 12, 22, 10, 0, 0);
            var acts = new IdleActs(new Random(5), now);
            int big = 0;
            string last = "";
            for (int s = 0; s < 3600; s++)
            {
                string? act = acts.Next(now.AddSeconds(s), pace, bored: false);
                if (act is null || act.StartsWith("blink") || act is "glance_up" or "head_tilt") continue;
                Assert.NotEqual(last, act);
                last = act;
                big++;
            }
            return big;
        }
        Assert.InRange(Count(Pace.Playful), 120, 260);
        Assert.InRange(Count(Pace.Normal), 40, 80);
        Assert.InRange(Count(Pace.Calm), 15, 40);
    }

    // ---- the real sprite file

    private static SpriteManifest Birds([CallerFilePath] string here = "")
    {
        string path = Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "assets", "birds", "birds.json");
        return SpriteManifest.Parse(File.ReadAllText(path));
    }

    [Fact]
    public void EveryAnimationTheRulesAskFor_Exists_DayAndNight()
    {
        var all = Birds().Animations;
        var names = Enum.GetValues<Look>().Select(HeadLook.Animation).ToList();
        names.AddRange(Enum.GetValues<DanceMoveKind>().Select(DanceChoreographer.Animation).OfType<string>());
        names.AddRange(new[] { "fly", "glide", "cruise", "release", "air_turn" });
        foreach (string mode in new[] { "", "flap_", "up_", "down_" })
            for (int step = 0; step <= 2 * HeldPose.Middle; step++) names.Add($"held_{mode}{step}");
        var acts = new IdleActs(new Random(1), DateTime.MinValue);
        for (int i = 0; i < 4000; i++)
            if (acts.Next(DateTime.MinValue.AddSeconds(i * 5), Pace.Playful, bored: false) is { } a) names.Add(a);
        foreach (string n in names.Distinct())
        foreach (string full in new[] { n, n + "_night", "friend_" + n, "friend_" + n + "_night" })
            Assert.True(all.ContainsKey(full), full);
    }

    [Fact]
    public void EveryLook_HasTheSameLength_SoBreathingNeverJumps()
    {
        var birds = Birds();
        foreach (string night in new[] { "", "_night" })
            Assert.Single(Enum.GetValues<Look>().Select(l => birds.Animations[HeadLook.Animation(l) + night].Ms!.Sum()).Distinct());
    }

    [Fact]
    public void FramesAndTimes_MatchUp()
    {
        foreach (var (name, a) in Birds().Animations)
        {
            Assert.True(a.Order.Count == a.Ms!.Count, name);
            Assert.True(a.Order.All(i => i >= 0 && i < a.Frames), name);
            Assert.True(a.Columns > 0 && a.AnchorX > 0 && a.AnchorY > 0, name);
        }
    }
}
