using Riko.Core;

namespace Riko.Core.Tests;

public class BreakTrackerTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void RemindsAfterTheIntervalOfWork()
    {
        var tracker = new BreakTracker(TimeSpan.FromMinutes(45));
        int reminders = 0;
        for (int s = 0; s < 45 * 60; s++)
            if (tracker.Update(Second, idle: TimeSpan.FromSeconds(3))) reminders++;
        Assert.Equal(1, reminders);
    }

    [Fact]
    public void ShortPausesStillCountAsWork()
    {
        var tracker = new BreakTracker(TimeSpan.FromMinutes(1));
        bool due = false;
        for (int s = 0; s < 60 && !due; s++) due = tracker.Update(Second, idle: TimeSpan.FromSeconds(40));
        Assert.True(due);
    }

    [Fact]
    public void FiveMinutesAwayIsABreak()
    {
        var tracker = new BreakTracker(TimeSpan.FromMinutes(45));
        for (int s = 0; s < 40 * 60; s++) tracker.Update(Second, idle: TimeSpan.Zero);
        tracker.Update(Second, idle: TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.Zero, tracker.WorkedSinceBreak);
    }

    [Fact]
    public void IdleBetweenOneAndFiveMinutesPausesTheCount()
    {
        var tracker = new BreakTracker(TimeSpan.FromMinutes(45));
        tracker.Update(TimeSpan.FromMinutes(10), idle: TimeSpan.Zero);
        tracker.Update(TimeSpan.FromMinutes(2), idle: TimeSpan.FromMinutes(2));
        Assert.Equal(TimeSpan.FromMinutes(10), tracker.WorkedSinceBreak);
    }
}

public class NightClockTests
{
    [Theory]
    [InlineData(21, true)]
    [InlineData(23, true)]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(12, false)]
    [InlineData(20, false)]
    public void NightRunsFrom21To6(int hour, bool night) =>
        Assert.Equal(night, NightClock.IsNight(new TimeOnly(hour, 30)));
}

public class SettingsStoreTests
{
    [Fact]
    public void SavesAndLoadsTheSameSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), $"riko-test-{Guid.NewGuid():N}", "settings.json");
        var store = new SettingsStore(path);
        var saved = new RikoSettings { FirstRunDone = true, NightMode = false, BreakMinutes = 30 };

        store.Save(saved);
        var loaded = store.Load();

        Assert.True(loaded.FirstRunDone);
        Assert.False(loaded.NightMode);
        Assert.Equal(30, loaded.BreakMinutes);
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
    }

    [Fact]
    public void ABrokenFileGivesTheDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"riko-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ not json");
        var loaded = new SettingsStore(path).Load();
        Assert.False(loaded.FirstRunDone);
        Assert.Equal(45, loaded.BreakMinutes);
        File.Delete(path);
    }

    [Fact]
    public void AnUnsupportedBreakLengthFallsBackTo45()
    {
        var settings = new RikoSettings { BreakMinutes = 7 };
        settings.Normalize();
        Assert.Equal(45, settings.BreakMinutes);
    }
}
