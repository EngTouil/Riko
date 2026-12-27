namespace Riko.Core;

/// <summary>What can lie on the floor of Riko's room.</summary>
public enum SurpriseKind { Letter, Seeds, Treasure }

/// <summary>Something that waits until you open it. Id: which letter or which treasure.</summary>
public sealed class Surprise
{
    public SurpriseKind Kind { get; set; }
    public string Id { get; set; } = "";
    public int Seeds { get; set; }
    public DateTime Day { get; set; }
}

/// <summary>A letter you opened, or a treasure you got, and when.</summary>
public sealed class Kept
{
    public string Id { get; set; } = "";
    public DateTime Day { get; set; }
}

/// <summary>Letters, little gifts and rare moments. Saved inside home.json.</summary>
public sealed class SurpriseData
{
    /// <summary>Not before this moment. Not set: this Riko is new here.</summary>
    public DateTime Next { get; set; }
    public DateTime Last { get; set; }
    public SurpriseKind? LastKind { get; set; }
    public Surprise? Waiting { get; set; }
    /// <summary>In the letter box, the oldest first.</summary>
    public List<Kept> Letters { get; set; } = new();
    public List<Kept> Treasures { get; set; } = new();
    /// <summary>The next rare moment in his room, and the next dance on the branch.</summary>
    public DateTime NextMoment { get; set; }
    public DateTime NextDance { get; set; }
    public RareMoment? LastMoment { get; set; }
    /// <summary>The last day he showed you a rainbow.</summary>
    public DateTime RainbowDay { get; set; }

    public bool Has(string treasure) => Treasures.Exists(t => t.Id == treasure);

    public void Repair()
    {
        Letters ??= new();
        Treasures ??= new();
        var seen = new HashSet<string>();
        Letters.RemoveAll(k => k is null || Riko.Core.Letters.Find(k.Id) is null || !seen.Add(k.Id));
        Treasures.RemoveAll(k => k is null || Riko.Core.Treasures.Find(k.Id) is null || !seen.Add(k.Id));
        bool good = Waiting switch
        {
            null => true,
            { Kind: SurpriseKind.Letter } w => Riko.Core.Letters.Find(w.Id) is not null && !seen.Contains(w.Id),
            { Kind: SurpriseKind.Treasure } w => Riko.Core.Treasures.Find(w.Id) is not null && !seen.Contains(w.Id),
            { Kind: SurpriseKind.Seeds } w => w.Seeds is >= Surprises.FewestSeeds and <= Surprises.MostSeeds,
            _ => false,
        };
        if (!good) Waiting = null;
    }
}

/// <summary>What the surprises need to know about you two.</summary>
public readonly record struct SurpriseNews(int DaysTogether, int FocusMinutesThisWeek);

/// <summary>
/// About twice a week something lies on the floor of his room: a letter, some seeds or a little treasure.
/// Never two on one day, and nothing new while one still waits.
/// </summary>
public static class Surprises
{
    public const int FewestSeeds = 20, MostSeeds = 100, HardWeek = 150;

    /// <summary>True: something new came.</summary>
    public static bool Look(SurpriseData data, DateTime now, SurpriseNews news, Random rng)
    {
        if (data.Next == default)
        {
            data.Next = At(now.Date.AddDays(1), rng);
            return false;
        }
        // The clock of the PC was wrong for a while: don't wait for years.
        if (data.Next > now.AddDays(10)) data.Next = At(now.Date.AddDays(1), rng);
        if (data.Last > now.AddDays(1)) data.Last = default;
        if (data.Waiting is not null || data.Last.Date == now.Date) return false;

        Surprise? next = SpecialDay(data, news.DaysTogether);
        if (next is null && now < data.Next) return false;
        next ??= Choose(data, now, news, rng);
        next.Day = now;
        data.Waiting = next;
        data.Last = now;
        data.LastKind = next.Kind;
        data.Next = At(now.Date.AddDays(rng.Next(2, 6)), rng);       // 2 to 5 days: about twice a week
        return true;
    }

    private static DateTime At(DateTime day, Random rng) => day.AddMinutes(rng.Next(8 * 60, 21 * 60));

    /// <summary>30 days, 100 days and every year. If the PC was off that day, it still comes in the two weeks after it.</summary>
    private static Surprise? SpecialDay(SurpriseData data, int days)
    {
        foreach (Letter letter in Letters.All)
            if (letter.Days > 0 && days >= letter.Days && days < letter.Days + 14 && !data.Letters.Exists(k => k.Id == letter.Id))
                return new Surprise { Kind = SurpriseKind.Letter, Id = letter.Id };
        return null;
    }

    private static Surprise Choose(SurpriseData data, DateTime now, SurpriseNews news, Random rng)
    {
        bool cheeredLately = data.Letters.Exists(k => Letters.Find(k.Id)!.About == LetterAbout.Work && now - k.Day < TimeSpan.FromDays(9));
        if (news.FocusMinutesThisWeek >= HardWeek && !cheeredLately && Letter(LetterAbout.Work) is { } kind) return kind;

        var treasures = Treasures.All.Where(t => !data.Has(t.Id)).ToList();
        Surprise? story = Letter(LetterAbout.Story);
        double roll = rng.NextDouble();
        if (story is not null && (roll < 0.45 || data.LastKind != SurpriseKind.Letter && roll < 0.6)) return story;
        if (treasures.Count > 0 && (roll < 0.85 || data.LastKind == SurpriseKind.Seeds)) return new Surprise { Kind = SurpriseKind.Treasure, Id = treasures[rng.Next(treasures.Count)].Id };
        if (story is not null && data.LastKind == SurpriseKind.Seeds) return story;
        return new Surprise { Kind = SurpriseKind.Seeds, Seeds = rng.Next(FewestSeeds / 5, MostSeeds / 5 + 1) * 5 };

        Surprise? Letter(LetterAbout about)
        {
            var open = Letters.All.Where(l => l.About == about && !data.Letters.Exists(k => k.Id == l.Id)).ToList();
            return open.Count == 0 ? null : new Surprise { Kind = SurpriseKind.Letter, Id = open[rng.Next(open.Count)].Id };
        }
    }

    /// <summary>You opened it: a letter goes into the letter box, a treasure into the chest in the shop, seeds into your purse.</summary>
    public static Surprise? Open(SurpriseData data, WalletData wallet, DateTime now)
    {
        if (data.Waiting is not { } gift) return null;
        data.Waiting = null;
        switch (gift.Kind)
        {
            case SurpriseKind.Letter: data.Letters.Add(new Kept { Id = gift.Id, Day = gift.Day }); break;
            case SurpriseKind.Treasure: data.Treasures.Add(new Kept { Id = gift.Id, Day = now }); break;
            default: wallet.Seeds += gift.Seeds; break;
        }
        return gift;
    }

    /// <summary>A wish on a shooting star: the next surprise comes tomorrow.</summary>
    public static void Wish(SurpriseData data, DateTime now, Random rng)
    {
        DateTime tomorrow = At(now.Date.AddDays(1), rng);
        if (data.Next == default || data.Next > tomorrow) data.Next = tomorrow;
    }
}

// ---------------------------------------------------------------------- rare moments

public enum RareMoment { ShootingStar, Butterfly, PowerCut }

public static class RareMoments
{
    /// <summary>What can happen in his room right now, or null: not today, or nothing fits.</summary>
    /// <param name="electric">A lamp with a plug is on.</param>
    public static RareMoment? Pick(SurpriseData data, DateTime now, SkyTime time, Weather weather, bool electric, Random rng)
    {
        if (data.NextMoment == default || data.NextMoment > now.AddDays(10)) data.NextMoment = now.AddHours(rng.Next(12, 40));
        if (now < data.NextMoment) return null;
        var fits = new List<RareMoment>();
        if (time == SkyTime.Night && weather is (Weather.Clear or Weather.Cloudy)) fits.Add(RareMoment.ShootingStar);
        if (time == SkyTime.Day) fits.Add(RareMoment.Butterfly);
        if (time == SkyTime.Night && electric) fits.Add(RareMoment.PowerCut);
        if (fits.Count > 1) fits.RemoveAll(m => m == data.LastMoment);
        return fits.Count == 0 ? null : fits[rng.Next(fits.Count)];
    }

    public static void Happened(SurpriseData data, RareMoment moment, DateTime now, Random rng)
    {
        data.LastMoment = moment;
        data.NextMoment = now.AddHours(rng.Next(24, 73));            // one to three days
    }

    /// <summary>Riko and his friend dance under the lantern.</summary>
    public static bool DanceIsDue(SurpriseData data, DateTime now, Random rng)
    {
        if (data.NextDance == default || data.NextDance > now.AddDays(10)) data.NextDance = now.AddHours(rng.Next(12, 40));
        return now >= data.NextDance;
    }

    public static void Danced(SurpriseData data, DateTime now, Random rng) => data.NextDance = now.AddHours(rng.Next(48, 121));
}

// ---------------------------------------------------------------------- treasures

public sealed record Treasure(string Id, string Name, string About);

/// <summary>Twelve little things Riko found. The art is in assets/surprises, in this order in the chest.</summary>
public static class Treasures
{
    public static readonly IReadOnlyList<Treasure> All =
    [
        new("button", "Shiny button", "From a coat I never met."),
        new("feather", "Blue feather", "Not mine. I asked around."),
        new("shell", "Sea shell", "You can hear the sea in it. Or my tummy."),
        new("stone", "Blue stone", "I looked at forty stones. This one looked back."),
        new("key", "Tiny key", "I don't know what it opens yet. Exciting!"),
        new("coin", "Old coin", "It buys nothing. It's just very round."),
        new("marble", "Glass marble", "There is a whole sky in it."),
        new("acorn", "Acorn", "A tree, but for later."),
        new("star", "Paper star", "Somebody folded it with small hands."),
        new("leaf", "Golden leaf", "The last one on the tree. It waited for me."),
        new("cap", "Bottle cap", "My hat for important days."),
        new("moon", "Moon pebble", "It glows a little when you don't look."),
    ];

    public static Treasure? Find(string? id) => All.FirstOrDefault(t => t.Id == id);
}

// ---------------------------------------------------------------------- letters

public enum LetterAbout { Story, Work, Day }

/// <param name="ByFriend">Written by Riko's friend. {friend} in a text is the name you gave it.</param>
/// <param name="Days">Comes when you two are together this long.</param>
public sealed record Letter(string Id, LetterAbout About, string Title, string Text, bool ByFriend = false, int Days = 0)
{
    public string Words(string friend) => Text.Replace("{friend}", friend);
}

public static class Letters
{
    public static Letter? Find(string? id) => All.FirstOrDefault(l => l.Id == id);

    private static Letter Story(string id, string title, string text) => new(id, LetterAbout.Story, title, text);
    private static Letter Friend(string id, string title, string text) => new(id, LetterAbout.Story, title, text, ByFriend: true);
    private static Letter Work(string id, string title, string text, bool friend = false) => new(id, LetterAbout.Work, title, text, friend);
    private static Letter Day(string id, int days, string title, string text) => new(id, LetterAbout.Day, title, text, Days: days);

    public static readonly IReadOnlyList<Letter> All =
    [
        Story("clock", "The case of the clock", "Today I watched the clock in the corner of your screen for a full hour. It moved sixty times. I moved twice. I think I won."),
        Story("sock", "I have a plan", "I want to build a second nest. I need one sock, soft, any color. Please leave it near the keyboard and look away for a minute."),
        Story("cloud", "News from the window", "A cloud came by that looked like a potato. I told {friend}. {friend} said it looked like me. We are not talking about it any more."),
        Story("edge", "The edge of the world", "I walked to the very edge of your screen today and looked over it. There is a desk down there! And crumbs! Why did nobody tell me about the crumbs?"),
        Story("song", "My new song", "I wrote a new song. It has four notes and they are all the same note, but I sing each one with a different face. You have to see it."),
        Story("dream", "A strange dream", "I dreamed I was very big and you were very small, and you sat on my window. You were cute. You kept looking at my cursor."),
        Story("race", "The big race", "I raced your cursor from one side to the other. It says it wasn't racing. That is what everybody says when they lose."),
        Story("window", "A complaint", "Somebody closed a window while I was standing on it. I fell with a lot of style. If anybody asks, I was flying the whole time."),
        Story("letters", "Your keyboard", "I counted the letters on your keyboard. There is an R, an I, a K and an O. My whole name! You kept it there all this time."),
        Story("shadow", "Somebody followed me", "A dark bird followed me all evening. When I stopped, it stopped. When I danced, it danced. Then you switched off the lamp and it went home. Nice bird."),
        Story("diary", "From my diary", "8:00 woke up. 8:01 looked around. 8:02 nap. 11:00 snack. 11:05 very proud of the snack. The rest of the page is a drawing of you, but I sat on it."),
        Story("floor", "I tested the floor", "I dropped a seed to see if the floor still works. It does. I dropped six more to be sure. You're welcome."),
        Story("moon", "About the moon", "I asked the moon to come closer. It moved behind the hill. I think it's shy. I'll try again tomorrow, with a softer voice."),
        Story("wisdom", "Bird wisdom", "An old pigeon once told me something very wise. I forgot the words, but he had one leg up the whole time, so I do that now."),
        Story("fan", "The wind machine", "Sometimes your computer makes wind. I stood in front of it and closed my eyes, and for a moment I was over the sea. Then you closed a tab."),
        Story("button", "I pressed nothing", "I want to say this before you ask: I didn't press anything. I only looked at the button. For a long time. From very near."),
        Story("name", "I gave names", "I gave all your icons names. The bin is called Gerald. He doesn't say much, but he listens, and he is never full of himself."),
        Story("rain", "Rain", "It rained outside and I stayed in with you. I like it when it's gray there and yellow here. That's all. I didn't want anything."),

        Friend("hello", "Hello from the branch", "This is {friend}. Riko thinks he is the only one who can write letters, so I took his pencil. He is looking for it right now. It's very funny."),
        Friend("secret", "A secret about Riko", "Don't tell him I told you: when you go away he sits where your cursor was. He says it's warm. It isn't warm. He just misses you."),
        Friend("sleep", "He talks in his sleep", "Last night Riko said \"no, that's MY biscuit\" with his eyes closed. I ate the biscuit. It was only a dream one anyway."),
        Friend("berries", "I'm the good one", "I found two berries and gave him the big one. He gave me the big one back. We did that eleven times, and then a ladybug took it."),
        Friend("lantern", "The lantern", "Somebody hangs a lantern on our branch late at night. Is it you? Thank you. Riko says he does it himself, but he can't tie a knot."),

        Work("proud", "I saw that", "You worked a lot this week. I know because I was next to you the whole time. I'm only a small bird, but I'm proud like a big one."),
        Work("water", "A small order", "Please drink some water, look out of the window, and roll your shoulders. I did all three just now and I feel amazing. Your turn."),
        Work("slow", "It counts", "Some days go fast and some days are only one small step. The small steps count too. I walk with very small steps and I still get everywhere."),
        Work("rest", "Permission to rest", "This letter gives you permission to do nothing for ten minutes. It's official: I put my foot on it as a stamp."),
        Work("team", "Our team", "You do the thinking, I do the sitting. Together we got a lot done this week. I don't think you could have sat this well alone."),
        Work("hard", "When it's hard", "If something doesn't work today, it doesn't mean you can't do it. I missed the same landing nine times. Everybody clapped at number ten. It was me. I clapped."),
        Work("garden", "Look at the garden", "Every time you focus, something grows. I went to look at our plants today and thought: all of this was you, sitting still and trying."),
        Work("quiet", "From the quiet one", "Riko wanted to write you something about working hard, but he fell asleep on the paper. So, from both of us: well done. Go to bed on time.", friend: true),

        Day("days30", 30, "30 days together", "Thirty days! That is a whole month of you. On the first one I didn't know where to sit. Now I know every corner of your screen, and my favorite one is wherever you are."),
        Day("days100", 100, "100 days together", "One hundred days. I tried to count them on my feathers and had to start again, because I kept thinking about the good ones. There were too many good ones."),
        Day("year1", 365, "One year together", "A whole year! We had every season at the window: the leaves, the snow, the flowers and the sun. I looked at all of it, and then I looked back at you. Thank you for keeping me."),
        Day("year2", 730, "Two years together", "Two years. I'm still the same bird, and I still think you're the best thing on this screen. Let's do another one. I'll bring the seeds."),
        Day("year3", 1095, "Three years together", "Three years! I don't have new words for it, so I'll sit very close and say the old ones: I'm happy that you're here."),
    ];
}
