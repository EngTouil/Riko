using System.Text.Json.Serialization;

namespace Riko.Core;

public enum GameKind { Hands, Four, Cups, Memory }

public enum GameLevel { Easy, Normal, Hard, Extreme }

/// <summary>Who you play against. Alone is only for the memory game.</summary>
public enum Rival { Riko, Friend, Alone }

public sealed class GameScore
{
    public int You { get; set; }
    public int Rival { get; set; }
}

/// <summary>A game that waits for you when you close the window. It keeps the level it was started with.</summary>
public abstract class SavedGame
{
    [JsonConverter(typeof(JsonStringEnumConverter<GameLevel>))]
    public GameLevel Level { get; set; } = GameLevel.Normal;
    [JsonConverter(typeof(JsonStringEnumConverter<Rival>))]
    public Rival Rival { get; set; }
    public int You { get; set; }
    public int Them { get; set; }

    [JsonIgnore] public abstract bool IsOver { get; }
    /// <summary>1: you won, -1: the bird won, 0: nobody.</summary>
    [JsonIgnore] public virtual int Result => Math.Sign(You - Them);
}

/// <summary>What the Games page remembers. Saved as games.json.</summary>
public sealed class GamesData
{
    public const int HandsRemembered = 150;

    [JsonConverter(typeof(JsonStringEnumConverter<GameLevel>))]
    public GameLevel Level { get; set; } = GameLevel.Normal;
    [JsonConverter(typeof(JsonStringEnumConverter<Rival>))]
    public Rival Rival { get; set; }
    /// <summary>"Four-Riko" and so on.</summary>
    public Dictionary<string, GameScore> Scores { get; set; } = new();
    /// <summary>Fewest tries in the memory game on your own, per level.</summary>
    public Dictionary<string, int> FewestTries { get; set; } = new();
    /// <summary>Most cups found in a row.</summary>
    public int CupStreak { get; set; }
    public int CupBest { get; set; }
    /// <summary>What you and the bird showed in rock-paper-scissors ("r", "p", "s"), oldest first.</summary>
    public string YourHands { get; set; } = "";
    public string TheirHands { get; set; } = "";
    public DateTime LastInvite { get; set; }

    public HandsMatch? Hands { get; set; }
    public FourMatch? Four { get; set; }
    public CupsMatch? Cups { get; set; }
    public MemoryMatch? Memory { get; set; }

    public GameScore ScoreOf(GameKind game, Rival rival)
    {
        string key = $"{game}-{rival}";
        if (!Scores.TryGetValue(key, out GameScore? score)) Scores[key] = score = new GameScore();
        return score;
    }

    /// <summary>A finished game goes into the score. A draw counts for nobody.</summary>
    public void Count(GameKind game, Rival rival, int result)
    {
        if (result > 0) ScoreOf(game, rival).You++;
        else if (result < 0) ScoreOf(game, rival).Rival++;
    }

    /// <summary>True: a new record.</summary>
    public bool CountTries(GameLevel level, int tries)
    {
        if (FewestTries.TryGetValue(level.ToString(), out int best) && best <= tries) return false;
        FewestTries[level.ToString()] = tries;
        return true;
    }

    public void CountCup(bool found)
    {
        CupStreak = found ? CupStreak + 1 : 0;
        CupBest = Math.Max(CupBest, CupStreak);
    }

    public void RememberHands(Hand yours, Hand theirs)
    {
        static string Add(string all, Hand hand)
        {
            all += HandGame.Letter(hand);
            return all.Length > HandsRemembered ? all[^HandsRemembered..] : all;
        }
        YourHands = Add(YourHands, yours);
        TheirHands = Add(TheirHands, theirs);
    }

    /// <summary>Repairs a file somebody edited by hand.</summary>
    public void Repair()
    {
        if (!Enum.IsDefined(Level)) Level = GameLevel.Normal;
        if (!Enum.IsDefined(Rival)) Rival = Rival.Riko;
        Scores ??= new();
        foreach (string empty in Scores.Where(s => s.Value is null).Select(s => s.Key).ToList()) Scores.Remove(empty);
        FewestTries ??= new();
        bool right = YourHands is not null && TheirHands is not null && YourHands.Length == TheirHands.Length
                     && (YourHands + TheirHands).All(c => c is 'r' or 'p' or 's');
        if (!right) YourHands = TheirHands = "";
        if (Hands is { } h && (!Fine(h) || h.IsOver)) Hands = null;
        if (Four is { } f && (!Fine(f) || !f.IsValid || f.IsOver)) Four = null;
        if (Cups is { } c && (!Fine(c) || c.Turn < 0 || c.IsOver)) Cups = null;
        if (Memory is { } m && (!Fine(m) || !m.IsValid || m.IsOver)) Memory = null;

        static bool Fine(SavedGame g) => Enum.IsDefined(g.Level) && Enum.IsDefined(g.Rival) && g.You >= 0 && g.Them >= 0;
    }
}

/// <summary>%AppData%\Riko\games.json</summary>
public sealed class GamesStore : JsonStore<GamesData>
{
    public GamesStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("games.json");
    protected override void Repair(GamesData data) => data.Repair();
}

/// <summary>Riko asks if you want to play: only when he is bored, once a day at most, and not every time.</summary>
public static class GameInvites
{
    private static readonly string[] Words =
    {
        "Rock, paper, scissors? I'm ready.",
        "I put a berry under a cup. Want to look for it?",
        "Four in a row? I'll let you win. Maybe.",
        "My games are so quiet today...",
        "Want to play something? I'm good at memory. I think.",
    };

    /// <summary>Asked about once a second.</summary>
    public static string? Next(GamesData data, RikoMood mood, DateTime now, Random rng)
    {
        if (!mood.IsBored || data.LastInvite.Date >= now.Date || rng.Next(600) > 0) return null;
        data.LastInvite = now;
        return Words[rng.Next(Words.Length)];
    }
}

// ---------------------------------------------------------------------- rock, paper, scissors

public enum Hand { Rock, Paper, Scissors }

/// <summary>First to two wins.</summary>
public sealed class HandsMatch : SavedGame
{
    public const int Needed = 2;
    [JsonIgnore] public override bool IsOver => You >= Needed || Them >= Needed;
}

public static class HandGame
{
    private static readonly Hand[] All = Enum.GetValues<Hand>();

    public static char Letter(Hand hand) => "rps"[(int)hand];
    public static Hand Beats(Hand hand) => (Hand)(((int)hand + 1) % 3);        // paper beats rock, and so on

    /// <summary>1: yours wins, -1: theirs wins, 0: the same.</summary>
    public static int Compare(Hand yours, Hand theirs) => yours == theirs ? 0 : yours == Beats(theirs) ? 1 : -1;

    /// <summary>
    /// What the bird will show. It decides before you do, from the rounds you already played: no cheating.
    /// Easy often guesses wrong on purpose, Normal just picks something, Hard uses your habits half of the
    /// time and Extreme always.
    /// </summary>
    public static Hand Choose(GameLevel level, string yours, string theirs, Random rng)
    {
        Hand any = All[rng.Next(3)];
        double uses = level switch { GameLevel.Easy => 0.4, GameLevel.Normal => 0, GameLevel.Hard => 0.55, _ => 1 };
        if (rng.NextDouble() >= uses || Predict(yours, theirs) is not { } next) return any;
        return level == GameLevel.Easy ? Beats(Beats(next)) : Beats(next);
    }

    /// <summary>
    /// What you will probably show next, or null when there is no habit to see. Six simple ideas (your favorite,
    /// what you show after this, after losing...) each guess every past round; the one that was right most often
    /// lately is believed.
    /// </summary>
    public static Hand? Predict(string yours, string theirs)
    {
        int n = Math.Min(yours.Length, theirs.Length);
        if (n < 3) return null;
        double best = 0.6;
        Hand? answer = null;
        for (int idea = 0; idea < 6; idea++)
        {
            double trust = 0;
            for (int i = 2; i < n; i++)
            {
                Hand? guess = Guess(idea, yours, theirs, i);
                trust = trust * 0.92 + (guess is null ? 0 : Letter(guess.Value) == yours[i] ? 1 : -0.6);
            }
            if (trust <= best || Guess(idea, yours, theirs, n) is not { } next) continue;
            best = trust;
            answer = next;
        }
        return answer;
    }

    /// <summary>One idea's guess for round <paramref name="at"/>, seeing only the rounds before it.</summary>
    private static Hand? Guess(int idea, string yours, string theirs, int at)
    {
        Span<double> seen = stackalloc double[3];
        for (int i = Math.Max(1, at - 60); i < at; i++)
        {
            bool same = idea switch
            {
                0 => i >= at - 8,                                                              // your favorite lately
                1 => yours[i - 1] == yours[at - 1],                                            // after this one
                2 => i >= 2 && yours[i - 1] == yours[at - 1] && yours[i - 2] == yours[at - 2], // after these two
                3 => theirs[i - 1] == theirs[at - 1],                                          // after what the bird showed
                4 => yours[i - 1] == yours[at - 1] && theirs[i - 1] == theirs[at - 1],
                _ => i >= 3 && at >= 3 && yours[i - 1] == yours[at - 1] && yours[i - 2] == yours[at - 2] && yours[i - 3] == yours[at - 3],
            };
            if (same) seen["rps".IndexOf(yours[i])] += 1 + i * 0.01;                            // newer counts a bit more
        }
        int top = seen[1] > seen[0] ? 1 : 0;
        if (seen[2] > seen[top]) top = 2;
        return seen[top] > 0 ? (Hand)top : null;
    }
}

// ---------------------------------------------------------------------- which cup

/// <summary>You and the bird take turns finding the berry, three times each; a draw goes on until somebody misses.</summary>
public sealed class CupsMatch : SavedGame
{
    public const int TurnsEach = 3;
    /// <summary>Even: the bird hides and you look. Odd: you hide.</summary>
    public int Turn { get; set; }

    [JsonIgnore] public bool YouLook => Turn % 2 == 0;
    [JsonIgnore] public override bool IsOver => Turn >= TurnsEach * 2 && Turn % 2 == 0 && You != Them;

    public void Found(bool yes)
    {
        if (yes && YouLook) You++;
        else if (yes) Them++;
        Turn++;
    }
}

public static class CupGame
{
    public static int Cups(GameLevel level) => level switch { GameLevel.Hard => 4, GameLevel.Extreme => 5, _ => 3 };
    public static int Swaps(GameLevel level) => level switch { GameLevel.Easy => 4, GameLevel.Normal => 6, GameLevel.Hard => 9, _ => 13 };
    public static double Seconds(GameLevel level) => level switch { GameLevel.Easy => 0.62, GameLevel.Normal => 0.42, GameLevel.Hard => 0.29, _ => 0.2 };

    /// <summary>Which places change with each other, never the same two twice in a row.</summary>
    public static List<(int A, int B)> Shuffle(GameLevel level, Random rng)
    {
        int cups = Cups(level);
        var swaps = new List<(int A, int B)>();
        while (swaps.Count < Swaps(level))
        {
            int a = rng.Next(cups), b = rng.Next(cups);
            if (a >= b || swaps.Count > 0 && swaps[^1] == (a, b)) continue;
            swaps.Add((a, b));
        }
        return swaps;
    }

    /// <summary>Where something that started at <paramref name="place"/> is after the swaps.</summary>
    public static int Follow(int place, IEnumerable<(int A, int B)> swaps)
    {
        foreach (var (a, b) in swaps) place = place == a ? b : place == b ? a : place;
        return place;
    }

    /// <summary>
    /// Where the bird thinks it is. It really follows the cup it saw, but its eyes slip now and then when that cup
    /// moves; then it follows the wrong one.
    /// </summary>
    public static int BirdGuess(GameLevel level, int start, IEnumerable<(int A, int B)> swaps, Random rng)
    {
        double slips = level switch { GameLevel.Easy => 0.3, GameLevel.Normal => 0.13, GameLevel.Hard => 0.055, _ => 0.012 };
        int place = start;
        foreach (var (a, b) in swaps)
            if ((place == a || place == b) && rng.NextDouble() >= slips) place = place == a ? b : a;
        return place;
    }
}

// ---------------------------------------------------------------------- memory

public sealed class MemoryMatch : SavedGame
{
    /// <summary>The picture on every card, each one twice.</summary>
    public int[] Cards { get; set; } = Array.Empty<int>();
    public bool[] Gone { get; set; } = Array.Empty<bool>();
    /// <summary>Cards the bird saw and still remembers.</summary>
    public List<int> Remembered { get; set; } = new();
    public bool TheirTurn { get; set; }
    /// <summary>How many times two cards were turned (on your own).</summary>
    public int Tries { get; set; }

    public const int Pictures = 14;

    [JsonIgnore] public override bool IsOver => Cards.Length > 0 && Gone.All(g => g);
    [JsonIgnore] public override int Result => Rival == Rival.Alone ? 1 : base.Result;

    [JsonIgnore]
    public bool IsValid => Cards is not null && Gone is not null && Remembered is not null && Cards.Length == Gone.Length
                           && Cards.Length == Size(Level).Columns * Size(Level).Rows
                           && Cards.All(c => c is >= 0 and < Pictures) && Cards.GroupBy(c => c).All(g => g.Count() == 2)
                           && Remembered.All(c => c >= 0 && c < Cards.Length)
                           && Enumerable.Range(0, Cards.Length).All(i => Gone[i] == Gone[Partner(i)]);

    private int Partner(int card) => Enumerable.Range(0, Cards.Length).First(i => i != card && Cards[i] == Cards[card]);

    public static (int Columns, int Rows) Size(GameLevel level) => level switch
    {
        GameLevel.Easy => (4, 3),
        GameLevel.Normal => (6, 3),
        GameLevel.Hard => (6, 4),
        _ => (7, 4),
    };

    public static MemoryMatch Deal(GameLevel level, Rival rival, Random rng)
    {
        var (columns, rows) = Size(level);
        int[] pictures = Enumerable.Range(0, Pictures).ToArray();
        rng.Shuffle(pictures);
        int[] cards = pictures.Take(columns * rows / 2).SelectMany(p => new[] { p, p }).ToArray();
        rng.Shuffle(cards);
        return new MemoryMatch { Level = level, Rival = rival, Cards = cards, Gone = new bool[cards.Length] };
    }

    /// <summary>Somebody turned a card: the bird looks too, and may remember it.</summary>
    public void Shown(int card, Random rng)
    {
        double keeps = Level switch { GameLevel.Easy => 0.2, GameLevel.Normal => 0.5, GameLevel.Hard => 0.8, _ => 0.97 };
        if (!Remembered.Contains(card) && rng.NextDouble() < keeps) Remembered.Add(card);
    }

    /// <summary>Two cards were turned. True: a pair, and the same player goes on.</summary>
    public bool Turned(int first, int second)
    {
        Tries++;
        if (Cards[first] != Cards[second])
        {
            if (Rival != Rival.Alone) TheirTurn = !TheirTurn;
            return false;
        }
        Gone[first] = Gone[second] = true;
        Remembered.RemoveAll(c => Gone[c]);
        if (TheirTurn) Them++; else You++;
        return true;
    }

    /// <summary>The bird's first card: half of a pair it remembers, or one it doesn't know.</summary>
    public int BirdFirst(Random rng)
    {
        foreach (int a in Remembered)
            if (Remembered.Any(b => b != a && Cards[b] == Cards[a])) return a;
        return Unknown(-1, rng);
    }

    /// <summary>The second one: the partner if it remembers where that is.</summary>
    public int BirdSecond(int first, Random rng)
    {
        foreach (int b in Remembered)
            if (b != first && Cards[b] == Cards[first]) return b;
        return Unknown(first, rng);
    }

    private int Unknown(int but, Random rng)
    {
        int[] there = Enumerable.Range(0, Cards.Length).Where(i => !Gone[i] && i != but).ToArray();
        int[] fresh = there.Where(i => !Remembered.Contains(i)).ToArray();
        int[] from = fresh.Length > 0 ? fresh : there;
        return from[rng.Next(from.Length)];
    }
}
