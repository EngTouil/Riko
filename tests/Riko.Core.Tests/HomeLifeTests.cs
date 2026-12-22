using Riko.Core;

namespace Riko.Core.Tests;

public class HomeLifeTests
{
    [Fact]
    public void Treats_ThreeADay_NeverTheSameTwiceInARow()
    {
        var home = new HomeData();
        var rng = new Random(3);
        var day = new DateTime(2026, 12, 22, 15, 0, 0);
        string last = "";
        for (int d = 0; d < 20; d++)
        {
            for (int i = 0; i < HomeData.TreatsPerDay; i++)
            {
                string? treat = home.GiveTreat(day.AddDays(d), rng);
                Assert.NotNull(treat);
                Assert.NotEqual(last, treat);
                last = treat!;
            }
            Assert.Null(home.GiveTreat(day.AddDays(d), rng));
            Assert.Equal(0, home.TreatsLeft(day.AddDays(d)));
            Assert.Equal(3, home.TreatsLeft(day.AddDays(d + 1)));
        }
    }

    [Fact]
    public void Stories_AllComeBeforeAnyRepeats()
    {
        var home = new HomeData();
        var rng = new Random(1);
        var first = Enumerable.Range(0, Stories.All.Length).Select(_ => home.NextStory(rng)).ToList();
        Assert.Equal(Stories.All.Length, first.Distinct().Count());
        Assert.NotEqual(first[^1], home.NextStory(rng));
    }

    [Fact]
    public void Gifts_ComeInOrder()
    {
        Assert.Equal(RoomGift.Cushion, RoomGifts.Next(0));
        Assert.Equal(RoomGift.Swing, RoomGifts.Next(30));
        Assert.Equal(RoomGift.Mirror, RoomGifts.Next(55));
        Assert.Null(RoomGifts.Next(90));
    }

    [Fact]
    public void Weather_FitsTheSeason_AndStaysForAWhile()
    {
        var seen = new Dictionary<Season, HashSet<Weather>>();
        for (var t = new DateTime(2026, 1, 1); t.Year == 2026; t = t.AddHours(4))
        {
            Season s = Outside.SeasonOf(t);
            if (!seen.TryGetValue(s, out var set)) seen[s] = set = new();
            set.Add(Outside.WeatherAt(t));
            Assert.Equal(Outside.WeatherAt(t), Outside.WeatherAt(t.AddHours(3.9)));
        }
        Assert.Contains(Weather.Snow, seen[Season.Winter]);
        Assert.DoesNotContain(Weather.Snow, seen[Season.Summer]);
        Assert.DoesNotContain(Weather.Snow, seen[Season.Spring]);
        Assert.All(seen.Values, set => Assert.Contains(Weather.Clear, set));
    }

    [Fact]
    public void Sky_FollowsTheClock_WithLongerSummerDays()
    {
        Assert.Equal(SkyTime.Night, Outside.TimeOf(new DateTime(2026, 12, 22, 3, 0, 0)));
        Assert.Equal(SkyTime.Day, Outside.TimeOf(new DateTime(2026, 12, 22, 13, 0, 0)));
        Assert.Equal(SkyTime.Night, Outside.TimeOf(new DateTime(2026, 12, 22, 19, 30, 0)));
        Assert.Equal(SkyTime.Day, Outside.TimeOf(new DateTime(2026, 6, 22, 18, 30, 0)));
        Assert.Contains(SkyTime.Dawn, Enumerable.Range(0, 48).Select(i => Outside.TimeOf(new DateTime(2026, 3, 1).AddMinutes(30 * i))));
        Assert.Contains(SkyTime.Sunset, Enumerable.Range(0, 48).Select(i => Outside.TimeOf(new DateTime(2026, 3, 1).AddMinutes(30 * i))));
    }

    [Fact]
    public void Petting_CanStartSooner()
    {
        var quick = new PetDetector(3, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(0.7));
        bool started = false;
        for (int i = 0; i < 60 && !started; i++)
            started = quick.Update(TimeSpan.FromSeconds(i * 0.03), true, i % 6 < 3 ? i % 6 * 4 : (6 - i % 6) * 4) == PetEvent.Started;
        Assert.True(started);
    }
}

public class LightsOutTests
{
    private static readonly DateTime T0 = new(2026, 12, 22, 22, 0, 0);

    [Fact]
    public void GetsSleepyThenSleepsAndLightWakesHim()
    {
        var l = new LightsOut();
        Assert.Equal(Drowsiness.Awake, l.Update(true, T0));
        Assert.Equal(Drowsiness.Sleepy, l.Update(true, T0.AddSeconds(10)));
        Assert.Equal(Drowsiness.Asleep, l.Update(true, T0.AddSeconds(30)));
        Assert.Equal(Drowsiness.Awake, l.Update(false, T0.AddSeconds(31)));
        Assert.Equal(Drowsiness.Awake, l.Update(true, T0.AddSeconds(32)));       // starts from zero
    }

    [Fact]
    public void AClickKeepsHimUpForAnother30Seconds()
    {
        var l = new LightsOut();
        l.Disturb(T0);                                                           // light on: nothing to disturb
        l.Update(true, T0);
        l.Disturb(T0.AddSeconds(40));
        Assert.Equal(Drowsiness.Awake, l.Update(true, T0.AddSeconds(41)));
        Assert.Equal(Drowsiness.Asleep, l.Update(true, T0.AddSeconds(70)));
    }
}
