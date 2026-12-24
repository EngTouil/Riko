using System.Globalization;

namespace Riko.Core;

public enum Holiday { None, NewYear, Ramadan, EidFitr, EidAdha }

/// <summary>
/// Holidays, worked out on this PC. Ramadan and Eid follow the moon, so in real life they can start a day or
/// two around the calculated date: you can move them in Settings.
/// </summary>
public static class Holidays
{
    public const int MaxShift = 2, EidDays = 3;
    private static readonly UmAlQuraCalendar Moon = new();

    /// <param name="shift">Days later (+) or earlier (-) than calculated.</param>
    public static Holiday On(DateTime day, bool newYear, bool ramadan, bool eid, int shift = 0)
    {
        if (newYear && day is ({ Month: 12, Day: 31 } or { Month: 1, Day: 1 })) return Holiday.NewYear;
        if (!ramadan && !eid) return Holiday.None;
        DateTime moon = day.Date.AddDays(-shift);
        if (moon < Moon.MinSupportedDateTime || moon > Moon.MaxSupportedDateTime.Date) return Holiday.None;
        int month = Moon.GetMonth(moon), date = Moon.GetDayOfMonth(moon);
        if (ramadan && month == 9) return Holiday.Ramadan;
        if (eid && month == 10 && date <= EidDays) return Holiday.EidFitr;
        if (eid && month == 12 && date is >= 10 and < 10 + EidDays) return Holiday.EidAdha;
        return Holiday.None;
    }

    /// <summary>The next first day of a holiday, today included. Null if the calendar doesn't reach that far.</summary>
    public static DateTime? Next(Holiday holiday, DateTime today, int shift = 0)
    {
        for (int i = 0; i < 400; i++)
        {
            DateTime day = today.Date.AddDays(i);
            if (On(day, true, true, true, shift) == holiday && On(day.AddDays(-1), true, true, true, shift) != holiday) return day;
        }
        return null;
    }

    /// <param name="inRoom">Said in his room. Otherwise on your desktop.</param>
    /// <param name="dark">Fireworks need a dark sky.</param>
    public static string Greeting(Holiday holiday, string name, bool inRoom, bool dark)
    {
        string you = name.Length > 0 ? ", " + name : "";
        return holiday switch
        {
            Holiday.NewYear => $"Happy New Year{you}! " + (!dark ? "Tonight there are fireworks at my window." : inRoom ? "Look, fireworks!" : "There are fireworks at my window!"),
            Holiday.Ramadan => $"Ramadan Mubarak{you}! I hung up lanterns" + (inRoom ? "." : " in my room."),
            Holiday.EidFitr or Holiday.EidAdha => $"Eid Mubarak{you}! There are sweets " + (inRoom ? "on the table." : "in my room."),
            _ => "",
        };
    }
}

/// <summary>Whose birthday it is today.</summary>
public enum Birthday { None, Yours, Rikos }

public static class Birthdays
{
    /// <summary>29 February is celebrated on the 28th in other years. Month 0 = not told.</summary>
    public static bool Is(DateTime day, int month, int date)
    {
        if (month is < 1 or > 12 || date < 1) return false;
        return day.Month == month && day.Day == Math.Min(date, DateTime.DaysInMonth(day.Year, month));
    }

    /// <param name="firstMet">Riko's birthday: the day you two met, every year after.</param>
    public static Birthday On(DateTime day, int month, int date, DateTime firstMet) =>
        Is(day, month, date) ? Birthday.Yours :
        day.Year > firstMet.Year && Is(day, firstMet.Month, firstMet.Day) ? Birthday.Rikos : Birthday.None;

    /// <param name="inRoom">In his room, next to the cake. Otherwise on your desktop.</param>
    public static string Greeting(Birthday birthday, string name, int years, bool inRoom) => birthday switch
    {
        Birthday.Yours => $"Happy birthday{(name.Length > 0 ? ", " + name : "")}! " + (inRoom ? "Blow out the candle and make a wish!" : "There is cake in my room!"),
        Birthday.Rikos => $"It's my birthday! We met {(years == 1 ? "one year" : years + " years")} ago. " + (inRoom ? "Will you blow out my candle?" : "There is cake in my room!"),
        _ => "",
    };

    /// <summary>How many days this month can have (29 for February: some people really are born then).</summary>
    public static int DaysIn(int month) => month is >= 1 and <= 12 ? DateTime.DaysInMonth(2024, month) : 31;
}

public static class Hello
{
    public const int MaxName = 24;

    public static string CleanName(string? name)
    {
        name = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name.Length > MaxName ? name[..MaxName].TrimEnd() : name;
    }

    /// <summary>"Good morning, Mohammed!" Now and then, instead of a story.</summary>
    public static string For(string name, DateTime now, Random rng)
    {
        string time = now.Hour switch { >= 5 and < 12 => "Good morning", >= 12 and < 18 => "Good afternoon", >= 18 and < 23 => "Good evening", _ => "Still awake" };
        string[] more = now.Hour is >= 23 or < 5
            ? new[] { $"{time}, {name}? Me too.", $"{name}, even the moon is yawning." }
            : new[] { $"{time}, {name}!", $"{time}, {name}! I saved you a spot.", $"There you are, {name}!", $"{name}! I was just thinking about you." };
        return more[rng.Next(more.Length)];
    }
}
