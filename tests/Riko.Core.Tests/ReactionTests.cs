using Riko.Core;

namespace Riko.Core.Tests;

public class MusicDetectorTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(250);

    private static int TicksUntil(MusicDetector detector, float peak, bool playing)
    {
        for (int i = 1; i <= 200; i++)
        {
            detector.Update(peak, Tick);
            if (detector.IsPlaying == playing) return i;
        }
        return -1;
    }

    [Fact]
    public void StartsDancingAfterAboutOneAndAHalfSecondsOfSound()
    {
        var detector = new MusicDetector();
        int ticks = TicksUntil(detector, 0.3f, playing: true);
        Assert.InRange(ticks * 0.25, 1.0, 2.0);
    }

    [Fact]
    public void AShortBeepIsNotMusic()
    {
        var detector = new MusicDetector();
        detector.Update(0.5f, Tick);
        detector.Update(0.5f, Tick);
        for (int i = 0; i < 20; i++) detector.Update(0f, Tick);
        Assert.False(detector.IsPlaying);
    }

    [Fact]
    public void StopsAfterAboutTwoAndAHalfSecondsOfSilence()
    {
        var detector = new MusicDetector();
        for (int i = 0; i < 40; i++) detector.Update(0.3f, Tick);
        int ticks = TicksUntil(detector, 0f, playing: false);
        Assert.InRange(ticks * 0.25, 2.0, 3.0);
    }

    [Fact]
    public void ABriefPauseInASongKeepsTheDanceGoing()
    {
        var detector = new MusicDetector();
        for (int i = 0; i < 40; i++) detector.Update(0.3f, Tick);
        for (int i = 0; i < 4; i++) detector.Update(0f, Tick);   // 1 s of silence
        Assert.True(detector.IsPlaying);
    }
}

public class LoadTrackerTests
{
    [Fact]
    public void ABriefSpikeIsNotBusy()
    {
        var tracker = new LoadTracker();
        for (int i = 0; i < 10; i++) tracker.Update(0.1);
        tracker.Update(1.0);
        tracker.Update(1.0);
        Assert.False(tracker.IsBusy);
    }

    [Fact]
    public void SustainedLoadIsBusyAndRecovers()
    {
        var tracker = new LoadTracker();
        for (int i = 0; i < 10; i++) tracker.Update(0.95);
        Assert.True(tracker.IsBusy);
        for (int i = 0; i < 10; i++) tracker.Update(0.2);
        Assert.False(tracker.IsBusy);
    }
}

public class BatteryRuleTests
{
    [Theory]
    [InlineData(true, 15, true)]
    [InlineData(true, 20, true)]
    [InlineData(true, 21, false)]
    [InlineData(false, 5, false)]   // plugged in
    [InlineData(true, -1, false)]   // unknown level
    public void LowOnlyOnBatteryAt20PercentOrLess(bool onBattery, int percent, bool low) =>
        Assert.Equal(low, BatteryRule.IsLow(onBattery, percent));
}

public class DanceTests
{
    [Fact]
    public void NeverRepeatsAnActiveMoveTwiceInARow()
    {
        var choreographer = new DanceChoreographer(new Random(3));
        DanceMove previous = choreographer.Next();
        var seen = new HashSet<DanceMoveKind> { previous.Kind };
        for (int i = 0; i < 500; i++)
        {
            DanceMove move = choreographer.Next();
            if (move.Kind != DanceMoveKind.Groove) Assert.NotEqual(previous.Kind, move.Kind);
            Assert.InRange(move.Seconds, 0.4, 4.0);
            seen.Add(move.Kind);
            previous = move;
        }
        Assert.Equal(Enum.GetValues<DanceMoveKind>().Length, seen.Count);   // every move shows up
    }

    [Fact]
    public void AHopLandsToTheSideAndPeaksInTheMiddle()
    {
        var hop = DanceMotion.Hop(new PixelPoint(500, 1000), dx: 30, height: 24, seconds: 0.5);
        Assert.Equal(new PixelPoint(530, 1000), hop.PositionAt(0.5));
        Assert.Equal(976, hop.PositionAt(0.25).Y);
    }

    [Fact]
    public void ALoopEndsWhereItStartedAndGoesUpFirst()
    {
        var start = new PixelPoint(500, 1000);
        var loop = DanceMotion.Loop(start, radius: 60, direction: 1, seconds: 1.6);
        Assert.Equal(start, loop.PositionAt(1.6));
        Assert.Equal(880, loop.PositionAt(0.8).Y);   // the top of the loop: two radii up
        Assert.True(loop.PositionAt(0.3).X > start.X);
    }
}
