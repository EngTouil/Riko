using Riko.Core;

namespace Riko.Core.Tests;

public class CelebrationTests
{
    private static Holiday On(int y, int m, int d, int shift = 0) => Holidays.On(new DateTime(y, m, d, 13, 0, 0), true, true, true, shift);

    [Fact]
    public void Holidays_KnownDates()
    {
        Assert.Equal(Holiday.NewYear, On(2026, 12, 31));
        Assert.Equal(Holiday.NewYear, On(2027, 1, 1));
        Assert.Equal(Holiday.None, On(2027, 1, 2));
        Assert.Equal(Holiday.None, On(2027, 2, 7));
        Assert.Equal(Holiday.Ramadan, On(2027, 2, 8));
        Assert.Equal(Holiday.Ramadan, On(2027, 3, 8));
        Assert.Equal(Holiday.EidFitr, On(2027, 3, 9));
        Assert.Equal(Holiday.EidFitr, On(2027, 3, 11));
        Assert.Equal(Holiday.None, On(2027, 3, 12));
        Assert.Equal(Holiday.EidAdha, On(2027, 5, 16));
        Assert.Equal(Holiday.None, On(2027, 5, 19));
    }

    [Fact]
    public void Holidays_OneDayLater()
    {
        // Morocco started Ramadan 2026 on 19 February, a day after the calculated date.
        Assert.Equal(Holiday.Ramadan, On(2026, 2, 18));
        Assert.Equal(Holiday.None, On(2026, 2, 18, shift: 1));
        Assert.Equal(Holiday.Ramadan, On(2026, 2, 19, shift: 1));
        Assert.Equal(Holiday.Ramadan, On(2026, 2, 17, shift: -1));
        Assert.Equal(new DateTime(2027, 2, 9), Holidays.Next(Holiday.Ramadan, new DateTime(2026, 12, 24), 1));
        Assert.Equal(new DateTime(2027, 3, 9), Holidays.Next(Holiday.EidFitr, new DateTime(2026, 12, 24)));
        Assert.Equal(new DateTime(2027, 2, 8), Holidays.Next(Holiday.Ramadan, new DateTime(2027, 2, 8)));
    }

    [Fact]
    public void Holidays_SwitchedOff_AndFarAway()
    {
        Assert.Equal(Holiday.None, Holidays.On(new DateTime(2026, 12, 31), false, true, true));
        Assert.Equal(Holiday.None, Holidays.On(new DateTime(2027, 2, 10), true, false, true));
        Assert.Equal(Holiday.None, Holidays.On(new DateTime(2027, 3, 9), true, true, false));
        Assert.Equal(Holiday.None, Holidays.On(new DateTime(2150, 6, 1), true, true, true));      // no crash when the calendar ends
        Assert.Null(Holidays.Next(Holiday.Ramadan, new DateTime(2150, 6, 1)));
    }

    [Fact]
    public void Birthdays_YoursAndRikos()
    {
        var met = new DateTime(2026, 12, 14, 9, 0, 0);
        Assert.Equal(Birthday.Yours, Birthdays.On(new DateTime(2027, 7, 4), 7, 4, met));
        Assert.Equal(Birthday.None, Birthdays.On(new DateTime(2027, 7, 5), 7, 4, met));
        Assert.Equal(Birthday.None, Birthdays.On(new DateTime(2026, 12, 14), 0, 0, met));      // the day you met is not a birthday yet
        Assert.Equal(Birthday.Rikos, Birthdays.On(new DateTime(2027, 12, 14), 7, 4, met));
        Assert.Equal(Birthday.Yours, Birthdays.On(new DateTime(2027, 12, 14), 12, 14, met));   // the same day: you go first
    }

    [Fact]
    public void Birthdays_LeapDay()
    {
        Assert.True(Birthdays.Is(new DateTime(2028, 2, 29), 2, 29));
        Assert.False(Birthdays.Is(new DateTime(2028, 2, 28), 2, 29));
        Assert.True(Birthdays.Is(new DateTime(2027, 2, 28), 2, 29));
        Assert.Equal(29, Birthdays.DaysIn(2));
    }

    [Fact]
    public void Settings_RepairAndReset()
    {
        var s = new RikoSettings { UserName = "  Mo   hammed  ", BirthMonth = 4, BirthDay = 31, MoonShift = 9, Ramadan = true, Volume = 80 };
        s.Normalize();
        Assert.Equal("Mo hammed", s.UserName);
        Assert.Equal((0, 0), (s.BirthMonth, s.BirthDay));      // there is no 31 April
        Assert.Equal(2, s.MoonShift);
        RikoSettings fresh = s.Reset();
        Assert.Equal(("Mo hammed", true, 20), (fresh.UserName, fresh.Ramadan, fresh.Volume));
    }

    [Fact]
    public void Greetings_OnlyOnce_AndFirstPlant()
    {
        var home = new HomeData();
        Assert.True(home.Greet("birthday-2027"));
        Assert.False(home.Greet("birthday-2027"));
        for (int i = 0; i < 30; i++) home.Greet("day" + i);
        Assert.True(home.Greeted.Count <= 12);

        var garden = new GardenData();
        Assert.True(garden.GiveFirstPlant(new DateTime(2026, 12, 24)));
        Assert.False(garden.GiveFirstPlant(new DateTime(2026, 12, 24)));
        Assert.Equal("A gift from Riko, 24 Dec 2026", garden.Latest!.Story);
        Assert.Equal("No focus yet today", garden.TodayLine(new DateTime(2026, 12, 24)));
        Assert.DoesNotContain("  ", Hello.For("Mo", new DateTime(2026, 12, 24, 9, 0, 0), new Random(1)));
    }
}
