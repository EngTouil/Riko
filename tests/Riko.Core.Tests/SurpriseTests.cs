using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class SurpriseTests
{
    private static readonly DateTime Start = new(2027, 1, 1, 9, 0, 0);

    /// <summary>Lives through the days, looks every ten minutes, and opens everything in the evening.</summary>
    private static List<(DateTime Day, Surprise Gift)> Live(int days, int seed, int focus = 0, int openEvery = 1)
    {
        var data = new SurpriseData();
        var wallet = new WalletData();
        var rng = new Random(seed);
        var came = new List<(DateTime, Surprise)>();
        for (int day = 0; day < days; day++)
        {
            for (int m = 0; m < 14 * 60; m += 10)
            {
                DateTime now = Start.AddDays(day).AddMinutes(m);
                if (Surprises.Look(data, now, new SurpriseNews(day + 1, focus), rng)) came.Add((now, data.Waiting!));
            }
            if (day % openEvery == 0) Surprises.Open(data, wallet, Start.AddDays(day).AddHours(14));
        }
        data.Repair();
        return came;
    }

    [Fact]
    public void AboutTwiceAWeekAndNeverTwiceADay()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var came = Live(364, seed);
            Assert.InRange(came.Count / 52.0, 1.6, 2.5);
            Assert.Equal(came.Count, came.Select(c => c.Day.Date).Distinct().Count());
            Assert.True(came[0].Day.Date > Start.Date);                       // not on the first day
            Assert.True((came[0].Day - Start).TotalDays < 2);
        }
    }

    [Fact]
    public void NoLetterAndNoTreasureTwice()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var came = Live(400, seed, focus: seed % 2 * 300);
            foreach (SurpriseKind kind in new[] { SurpriseKind.Letter, SurpriseKind.Treasure })
            {
                var ids = came.Where(c => c.Gift.Kind == kind).Select(c => c.Gift.Id).ToList();
                Assert.Equal(ids.Count, ids.Distinct().Count());
            }
            Assert.Equal(12, came.Count(c => c.Gift.Kind == SurpriseKind.Treasure));       // a year is enough for all of them
            Assert.All(came.Where(c => c.Gift.Kind == SurpriseKind.Seeds), c => Assert.InRange(c.Gift.Seeds, 20, 100));
        }
    }

    [Fact]
    public void SpecialDaysComeOnTheirDay()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var came = Live(380, seed);
            foreach (var (id, day) in new[] { ("days30", 30), ("days100", 100), ("year1", 365) })
                Assert.InRange((came.Single(c => c.Gift.Id == id).Day.Date - Start.Date).Days + 1, day, day + 1);
        }
        // Somebody who has been here for long doesn't get old news.
        var late = new SurpriseData { Next = Start.AddDays(3) };
        Assert.False(Surprises.Look(late, Start, new SurpriseNews(200, 0), new Random(1)));
    }

    [Fact]
    public void KindWordsOnlyAfterALotOfWork()
    {
        Assert.DoesNotContain(Live(200, 5), c => Letters.Find(c.Gift.Id)?.About == LetterAbout.Work);
        var kind = Live(200, 5, focus: Surprises.HardWeek).Where(c => Letters.Find(c.Gift.Id)?.About == LetterAbout.Work).ToList();
        Assert.Equal(Letters.All.Count(l => l.About == LetterAbout.Work), kind.Count);
        Assert.All(kind.Zip(kind.Skip(1)), p => Assert.True((p.Second.Day - p.First.Day).TotalDays >= 8));
    }

    [Fact]
    public void WaitsUntilYouOpenIt()
    {
        var data = new SurpriseData { Next = Start };
        var rng = new Random(3);
        Assert.True(Surprises.Look(data, Start, new SurpriseNews(5, 0), rng));
        Surprise first = data.Waiting!;
        for (int day = 1; day < 60; day++) Assert.False(Surprises.Look(data, Start.AddDays(day), new SurpriseNews(5 + day, 0), rng));
        Assert.Same(first, data.Waiting);
        var wallet = new WalletData { Seeds = 7 };
        Assert.Same(first, Surprises.Open(data, wallet, Start));
        Assert.Null(Surprises.Open(data, wallet, Start));
        Assert.Equal(first.Seeds + 7, wallet.Seeds);
        Assert.Equal(first.Kind == SurpriseKind.Letter ? 1 : 0, data.Letters.Count);
        Assert.Equal(first.Kind == SurpriseKind.Treasure ? 1 : 0, data.Treasures.Count);
    }

    [Fact]
    public void AWishBringsTheNextOneTomorrow()
    {
        var data = new SurpriseData { Next = Start.AddDays(5) };
        Surprises.Wish(data, Start, new Random(1));
        Assert.Equal(Start.Date.AddDays(1), data.Next.Date);
        data.Next = Start.AddHours(2);
        Surprises.Wish(data, Start, new Random(1));
        Assert.Equal(Start.AddHours(2), data.Next);                            // never later than it would come anyway
    }

    [Fact]
    public void AWrongClockDoesNotStopIt()
    {
        var data = new SurpriseData { Next = Start.AddYears(5), Last = Start.AddYears(5), NextMoment = Start.AddYears(5), NextDance = Start.AddYears(5) };
        var rng = new Random(1);
        Surprises.Look(data, Start, new SurpriseNews(3, 0), rng);
        Assert.True(data.Next < Start.AddDays(2));
        Assert.True(Surprises.Look(data, Start.AddDays(2), new SurpriseNews(5, 0), rng));
        RareMoments.Pick(data, Start, SkyTime.Day, Weather.Clear, false, rng);
        RareMoments.DanceIsDue(data, Start, rng);
        Assert.True(data.NextMoment < Start.AddDays(2) && data.NextDance < Start.AddDays(2));
    }

    [Fact]
    public void ABrokenFileIsRepaired()
    {
        var data = new SurpriseData
        {
            Letters = [null!, new Kept { Id = "sock" }, new Kept { Id = "sock" }, new Kept { Id = "nonsense" }],
            Treasures = null!, Waiting = new Surprise { Kind = SurpriseKind.Letter, Id = "sock" },
        };
        data.Repair();
        Assert.Equal("sock", Assert.Single(data.Letters).Id);
        Assert.Empty(data.Treasures);
        Assert.Null(data.Waiting);                                             // you already have it
        data.Waiting = new Surprise { Kind = SurpriseKind.Seeds, Seeds = 1_000_000 };
        data.Repair();
        Assert.Null(data.Waiting);
    }

    [Fact]
    public void RareMomentsFitTheHour()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var rng = new Random(seed);
            var data = new SurpriseData { NextMoment = Start };
            Assert.Null(RareMoments.Pick(data, Start.AddHours(-1), SkyTime.Day, Weather.Clear, true, rng));
            Assert.Equal(RareMoment.Butterfly, RareMoments.Pick(data, Start, SkyTime.Day, Weather.Rain, true, rng));
            Assert.Equal(RareMoment.PowerCut, RareMoments.Pick(data, Start, SkyTime.Night, Weather.Rain, true, rng));
            Assert.Null(RareMoments.Pick(data, Start, SkyTime.Night, Weather.Snow, false, rng));
            data.LastMoment = RareMoment.PowerCut;
            Assert.Equal(RareMoment.ShootingStar, RareMoments.Pick(data, Start, SkyTime.Night, Weather.Clear, true, rng));
            RareMoments.Happened(data, RareMoment.ShootingStar, Start, rng);
            Assert.InRange((data.NextMoment - Start).TotalDays, 1, 3);
        }
    }

    [Fact]
    public void RainbowsComeAfterTheRain()
    {
        int seen = 0;
        for (DateTime t = new(2027, 1, 1); t.Year < 2028; t = t.AddMinutes(30))
        {
            if (!Outside.RainbowAt(t)) continue;
            seen++;
            Assert.NotEqual(SkyTime.Night, Outside.TimeOf(t));
            Assert.True(Outside.WeatherAt(t) is Weather.Clear or Weather.Cloudy);
            Assert.Equal(Weather.Rain, Outside.WeatherAt(t.AddMinutes(-90)));
        }
        Assert.InRange(seen / 3, 20, 220);                                     // days with a rainbow in a year
    }

    [Fact]
    public void EveryLetterFitsOnItsPaper()
    {
        Assert.Equal(Letters.All.Count, Letters.All.Select(l => l.Id).Distinct().Count());
        foreach (Letter letter in Letters.All)
        {
            Assert.InRange(letter.Words("A very long name").Length, 60, 260);
            Assert.InRange(letter.Title.Length, 3, 32);
            Assert.DoesNotContain("{", letter.Words("Rika"));
        }
    }

    [Fact]
    public void TheLetterBoxFindsAPlaceAndTheOldShelfIsGone()
    {
        // An early 1.7.0 had a shelf for the treasures on the wall.
        var layout = new RoomLayout { Things = [new PlacedThing { Id = "s_shelf", X = 0, Y = 1 }], Box = ["s_shelf"] };
        var plan = new RoomPlan(layout, f => f.Sold is null);
        Assert.NotNull(plan.Where(RoomCatalog.LetterBox));
        Assert.DoesNotContain(layout.Things, t => t.Id == "s_shelf");
        Assert.Empty(layout.Box);
        Assert.Contains(plan.RidersOn("wardrobe"), r => r.Id == RoomCatalog.LetterBox);
    }
}
