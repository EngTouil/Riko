using Riko.Core;

namespace Riko.Core.Tests;

public class PettingTests
{
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    /// <summary>Feeds a rub: back and forth between x0 and x0 + width, one sample every 30 ms.</summary>
    private static List<PetEvent> Rub(PetDetector d, ref double t, double seconds, double x0 = 100, double width = 20)
    {
        var events = new List<PetEvent>();
        double end = t + seconds * 1000;
        while (t < end)
        {
            double phase = (t / 300.0) % 2;               // 300 ms per stroke
            double x = x0 + (phase < 1 ? phase : 2 - phase) * width;
            var e = d.Update(Ms(t), true, x);
            if (e != PetEvent.None) events.Add(e);
            t += 30;
        }
        return events;
    }

    [Fact]
    public void RestingAloneDoesNothing()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        for (double t = 0; t < 5000; t += 30) Assert.Equal(PetEvent.None, d.Update(Ms(t), true, 100));
        Assert.False(d.IsPetting);
    }

    [Fact]
    public void RubbingRightAwayDoesNotCountUntil2Seconds()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        Assert.Empty(Rub(d, ref t, 1.8));                  // rubbing too early: nothing
        Assert.Contains(PetEvent.Started, Rub(d, ref t, 2));
    }

    [Fact]
    public void RestThenRubStartsPetting()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100);
        Assert.Contains(PetEvent.Started, Rub(d, ref t, 1.5));
        Assert.True(d.IsPetting);
    }

    [Fact]
    public void TooMuchAfterTenSeconds()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100);
        var events = Rub(d, ref t, 12);
        Assert.Equal(PetEvent.TooMuch, events.Last());
    }

    [Fact]
    public void LeavingStopsPetting()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100);
        Rub(d, ref t, 1.5);
        Assert.Equal(PetEvent.None, d.Update(Ms(t), false, 500));            // just left: still petting
        Assert.True(d.IsPetting);
        Assert.Equal(PetEvent.Stopped, d.Update(Ms(t + 1400), false, 500));  // gone more than 1.3 s
    }

    [Fact]
    public void ABriefTripOffTheBirdKeepsPetting()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100);
        Assert.Contains(PetEvent.Started, Rub(d, ref t, 1.5));
        for (double end = t + 900; t < end; t += 30)                      // 0.9 s off the bird
            Assert.Equal(PetEvent.None, d.Update(Ms(t), false, 300));
        Assert.True(d.IsPetting);
        Assert.DoesNotContain(PetEvent.Stopped, Rub(d, ref t, 1.5));     // back and rubbing
    }

    [Fact]
    public void UpDownRubbingCountsToo()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100, 100);
        var events = new List<PetEvent>();
        for (double end = t + 1500; t < end; t += 30)
        {
            double phase = (t / 300.0) % 2;
            double y = 100 + (phase < 1 ? phase : 2 - phase) * 20;
            var e = d.Update(Ms(t), true, 100, y);
            if (e != PetEvent.None) events.Add(e);
        }
        Assert.Contains(PetEvent.Started, events);
    }

    [Fact]
    public void TinyJiggleIsNotPetting()
    {
        var d = new PetDetector(6, TimeSpan.FromSeconds(10));
        double t = 0;
        for (; t < 2100; t += 30) d.Update(Ms(t), true, 100);
        Assert.Empty(Rub(d, ref t, 3, width: 3));          // strokes shorter than 6 px
    }
}

public class BondTests
{
    private static readonly DateTime Day1 = new(2026, 12, 20, 10, 0, 0);

    [Fact]
    public void AboutAWeekToBestFriends()
    {
        var mood = new RikoMood();
        for (int day = 0; day < 7; day++)
        {
            DateTime d = Day1.AddDays(day);
            mood.Visit(d);
            mood.Visit(d.AddHours(3));                      // once per day only
            for (int i = 0; i < 3; i++) mood.Petted(d);
        }
        Assert.True(mood.Bond >= RikoMood.BestFriendsBond);
        Assert.Equal("Best friends", mood.BondWord);
        Assert.Equal(5, mood.Hearts);
    }

    [Fact]
    public void PettingBondIsCappedPerDay()
    {
        var mood = new RikoMood();
        for (int i = 0; i < 50; i++) mood.Petted(Day1);
        Assert.Equal(RikoMood.PetBondPerDayMax, mood.Bond);
    }

    [Fact]
    public void FirstDayShowsOneHeart()
    {
        var mood = new RikoMood();
        mood.Visit(Day1);
        Assert.Equal(1, mood.Hearts);
        Assert.Equal("New friends", mood.BondWord);
    }
}

public class AttentionTests
{
    [Fact]
    public void SulksAfterTwoActiveHours()
    {
        var a = new AttentionTracker();
        for (int m = 0; m < 119; m++) a.Update(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(5));
        Assert.False(a.IsSulking);
        a.Update(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(5));
        Assert.True(a.IsSulking);
        a.Noticed();
        Assert.False(a.IsSulking);
    }

    [Fact]
    public void TimeAwayDoesNotCount()
    {
        var a = new AttentionTracker();
        a.Update(TimeSpan.FromHours(5), TimeSpan.FromMinutes(10));
        Assert.False(a.IsSulking);
    }
}

public class QuoteTests
{
    [Fact]
    public void NoRepeatsUntilAllShown()
    {
        var bag = QuoteBag.Default(new Random(3));
        int total = Quotes.Riko.Length + Quotes.Famous.Length;
        var seen = new HashSet<string>();
        for (int i = 0; i < total; i++) Assert.True(seen.Add(bag.Next()));
    }

    [Fact]
    public void NeverTheSameTwiceInARow()
    {
        var bag = new QuoteBag(new Random(4), new[] { "a", "b" });
        string last = bag.Next();
        for (int i = 0; i < 50; i++)
        {
            string next = bag.Next();
            Assert.NotEqual(last, next);
            last = next;
        }
    }

    [Fact]
    public void QuotesFitInABubble()
    {
        Assert.All(Quotes.Riko.Concat(Quotes.Famous), q => Assert.InRange(q.Length, 10, 130));
    }
}
