namespace Riko.Core;

public enum Season { Spring, Summer, Autumn, Winter }

public enum SkyTime { Dawn, Day, Sunset, Night }

public enum Weather { Clear, Cloudy, Rain, Snow }

/// <summary>
/// The world outside Riko's window. Riko never goes online, so this is his own weather: random, but it
/// fits the season and stays the same for a few hours (and for everybody who looks at the same time).
/// </summary>
public static class Outside
{
    public static Season SeasonOf(DateTime day) => day.Month switch
    {
        3 or 4 or 5 => Season.Spring,
        6 or 7 or 8 => Season.Summer,
        9 or 10 or 11 => Season.Autumn,
        _ => Season.Winter,
    };

    public static SkyTime TimeOf(DateTime now)
    {
        // Days are longer in summer: the sun comes up and goes down about 1.5 hours around the middle.
        double longDay = -Math.Cos(2 * Math.PI * (now.DayOfYear + 10) / 365.0);      // -1 in December, +1 in June
        double sunrise = 7.0 - longDay * 1.2, sunset = 18.8 + longDay * 1.4;
        double hour = now.TimeOfDay.TotalHours;
        if (hour < sunrise - 0.6 || hour >= sunset + 0.6) return SkyTime.Night;
        if (hour < sunrise + 0.8) return SkyTime.Dawn;
        return hour >= sunset - 0.8 ? SkyTime.Sunset : SkyTime.Day;
    }

    /// <summary>The weather for this moment. It changes every 4 hours.</summary>
    public static Weather WeatherAt(DateTime now)
    {
        int seed = (int)(now.Date.Ticks / TimeSpan.TicksPerDay) * 6 + now.Hour / 4;
        double roll = new Random(seed * 7919).NextDouble();
        var (clear, cloudy, rain) = SeasonOf(now) switch
        {
            Season.Spring => (0.50, 0.78, 1.0),
            Season.Summer => (0.80, 0.95, 1.0),
            Season.Autumn => (0.35, 0.68, 1.0),
            _ => (0.35, 0.60, 0.82),           // winter: the rest is snow
        };
        return roll < clear ? Weather.Clear : roll < cloudy ? Weather.Cloudy : roll < rain ? Weather.Rain : Weather.Snow;
    }

    /// <summary>It rained until a moment ago, and there is light: a rainbow, for an hour and a half.</summary>
    public static bool RainbowAt(DateTime now)
    {
        DateTime changed = now.Date.AddHours(now.Hour / 4 * 4);
        return now - changed < TimeSpan.FromMinutes(90) && TimeOf(now) != SkyTime.Night &&
               WeatherAt(now) is (Weather.Clear or Weather.Cloudy) && WeatherAt(changed.AddMinutes(-1)) == Weather.Rain;
    }
}

/// <summary>Things that appear in the room as you two get closer.</summary>
public enum RoomGift { Cushion, Swing, Mirror }

public static class RoomGifts
{
    public static double BondFor(RoomGift gift) => gift switch
    {
        RoomGift.Cushion => 25,                    // "Getting close"
        RoomGift.Swing => RikoMood.BuddiesBond,
        _ => RikoMood.BestFriendsBond,
    };

    public static bool Has(RoomGift gift, double bond) => bond >= BondFor(gift);

    /// <summary>What comes next, or null when Riko has everything.</summary>
    public static RoomGift? Next(double bond)
    {
        foreach (RoomGift gift in Enum.GetValues<RoomGift>())
            if (!Has(gift, bond)) return gift;
        return null;
    }

    public static string Name(RoomGift gift) => gift switch
    {
        RoomGift.Cushion => "a soft cushion",
        RoomGift.Swing => "a swing",
        _ => "a mirror",
    };

    /// <summary>What Riko says the first time he sees it.</summary>
    public static string Thanks(RoomGift gift) => gift switch
    {
        RoomGift.Cushion => "A cushion! So soft... is it really for me?",
        RoomGift.Swing => "A swing! Wheee, watch me!",
        _ => "A mirror! Who's that handsome bird?",
    };
}

/// <summary>What the Home page remembers. Saved as home.json.</summary>
public sealed class HomeData
{
    public const int TreatsPerDay = 3;
    public static readonly string[] Treats = { "seed", "berry", "apple", "biscuit", "sunflower", "corn" };

    public DateTime TreatDay { get; set; }
    public int TreatsToday { get; set; }
    public string LastTreat { get; set; } = "";
    /// <summary>Stories Riko already told, so none comes twice before all were told.</summary>
    public List<int> Told { get; set; } = new();
    /// <summary>Gifts Riko already said thank you for.</summary>
    public List<string> Thanked { get; set; } = new();
    /// <summary>Special days already greeted ("birthday-2027"), and the last candle blown out.</summary>
    public List<string> Greeted { get; set; } = new();
    public DateTime CandleOut { get; set; }
    /// <summary>How you arranged his room.</summary>
    public RoomLayout Room { get; set; } = new();
    /// <summary>The record player: how loud, 0 to 100. Quiet at first, so nobody jumps.</summary>
    public int RecordVolume { get; set; } = 13;
    /// <summary>Letters, treasures and rare moments.</summary>
    public SurpriseData Surprises { get; set; } = new();

    /// <summary>True only the first time for this day.</summary>
    public bool Greet(string day)
    {
        if (Greeted.Contains(day)) return false;
        Greeted.Add(day);
        if (Greeted.Count > 12) Greeted.RemoveAt(0);
        return true;
    }

    public int TreatsLeft(DateTime now) => TreatDay.Date == now.Date ? Math.Max(0, TreatsPerDay - TreatsToday) : TreatsPerDay;

    /// <summary>A treat for the bowl (never the same twice in a row), or null when Riko is full for today.</summary>
    public string? GiveTreat(DateTime now, Random rng)
    {
        if (TreatsLeft(now) == 0) return null;
        if (TreatDay.Date != now.Date)
        {
            TreatDay = now.Date;
            TreatsToday = 0;
        }
        TreatsToday++;
        string treat;
        do treat = Treats[rng.Next(Treats.Length)]; while (treat == LastTreat);
        return LastTreat = treat;
    }

    public string NextStory(Random rng)
    {
        Told.RemoveAll(i => i < 0 || i >= Stories.All.Length);
        if (Told.Count >= Stories.All.Length) Told = new List<int> { Told[^1] };      // all told: start again, not with the same one
        int pick;
        do pick = rng.Next(Stories.All.Length); while (Told.Contains(pick));
        Told.Add(pick);
        return Stories.All[pick];
    }
}

/// <summary>Riko's little stories. He tells one each time you open the window.</summary>
public static class Stories
{
    public static readonly string[] All =
    {
        "I counted your windows today. Then I forgot and counted again.",
        "I had a dream about a very big sunflower.",
        "Your taskbar is warm. Just so you know.",
        "I tried to catch a cloud. It was fluffy, but no.",
        "Someone moved my window while I was on it. I looked very calm.",
        "I practiced my landing. Only one stumble!",
        "I saw a bird in the screen. It was me.",
        "I hid a seed somewhere. If you find it, it's mine.",
        "The cursor is my favorite toy. Shh.",
        "I like the sound of your keyboard. Like rain.",
        "Today I am a brave bird. Tomorrow, maybe a nap.",
        "I learned a new song. It's the old one, but louder.",
        "I sat very still for an hour. Nobody clapped.",
        "Do you think clouds get tired?",
        "I flew all the way to the corner and back.",
        "My crest was perfect this morning. You missed it.",
        "I wanted to help you today. I stood nearby.",
        "I saw a leaf. We are friends now.",
        "The night is quiet. I kept an eye on things.",
        "I tasted a biscuit once. I think about it often.",
        "I chased my tail. It's faster than it looks.",
        "One day I'll fly to the moon. After lunch.",
        "You work a lot. I watch a lot. Good team.",
        "I fluffed my feathers three times. Better safe than flat.",
        "I heard music and my feet did things.",
        "I waited for you. It was only a minute, but still.",
        "There was a pigeon at the window. We didn't talk.",
        "I tried reading. The words don't fly.",
        "The lamp hums a little at night. We hum together.",
        "I think my left wing is the funny one.",
        "I made a plan for today. Step one: this perch.",
        "I'm not small. The room is big.",
        "If you smile at the screen, I can tell.",
        "I folded my wings very neatly. Look!",
        "Rain is just the sky washing its feathers.",
        "I said good morning to the plant. It said nothing. Rude.",
    };
}

/// <summary>%AppData%\Riko\home.json</summary>
public sealed class HomeStore : JsonStore<HomeData>
{
    public HomeStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("home.json");

    protected override void Repair(HomeData data)
    {
        data.Told ??= new();
        data.Thanked ??= new();
        data.Greeted ??= new();
        data.LastTreat ??= "";
        data.RecordVolume = Math.Clamp(data.RecordVolume, 0, 100);
        data.Room ??= new();           // RoomPlan looks after the rest
        data.Surprises ??= new();
        data.Surprises.Repair();
    }
}
