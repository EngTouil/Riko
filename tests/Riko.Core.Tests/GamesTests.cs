using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class GamesTests
{
    [Fact]
    public void Paper_beats_rock_and_so_on()
    {
        Assert.Equal(1, HandGame.Compare(Hand.Paper, Hand.Rock));
        Assert.Equal(1, HandGame.Compare(Hand.Scissors, Hand.Paper));
        Assert.Equal(-1, HandGame.Compare(Hand.Scissors, Hand.Rock));
        Assert.Equal(0, HandGame.Compare(Hand.Rock, Hand.Rock));
    }

    [Theory]
    [InlineData("rrrrrrrrrr")]
    [InlineData("rpsrpsrpsrps")]
    [InlineData("rrpprrpprrpp")]
    public void Extreme_learns_a_habit(string habit)
    {
        var rng = new Random(5);
        string yours = "", theirs = "";
        int won = 0;
        for (int i = 0; i < 60; i++)
        {
            Hand bird = HandGame.Choose(GameLevel.Extreme, yours, theirs, rng);
            Hand you = (Hand)"rps".IndexOf(habit[i % habit.Length]);
            if (i >= 20 && HandGame.Compare(you, bird) < 0) won++;
            yours += HandGame.Letter(you);
            theirs += HandGame.Letter(bird);
        }
        Assert.True(won >= 32, $"{won} of 40");
    }

    [Fact]
    public void Extreme_is_fair_when_you_have_no_habit()
    {
        var rng = new Random(9);
        string yours = "", theirs = "";
        int sum = 0;
        for (int i = 0; i < 1500; i++)
        {
            Hand bird = HandGame.Choose(GameLevel.Extreme, yours, theirs, rng), you = (Hand)rng.Next(3);
            sum += HandGame.Compare(you, bird);
            yours = (yours + HandGame.Letter(you))[^Math.Min(100, yours.Length + 1)..];
            theirs = (theirs + HandGame.Letter(bird))[^Math.Min(100, theirs.Length + 1)..];
        }
        Assert.InRange(sum, -130, 130);
    }

    [Theory]
    [InlineData("01010101", null)]            // the game was over after 0101010
    [InlineData("0101010", true)]             // up
    [InlineData("0011223", true)]             // along
    [InlineData("01122323363", true)]         // slanted
    [InlineData("0000000", null)]             // seven don't fit
    [InlineData("33", false)]
    public void Four_in_a_row_sees_a_win(string moves, bool? won) => Assert.Equal(won, FourBoard.After(moves)?.LastMoveWon);

    [Fact]
    public void Four_knows_the_winning_cells()
    {
        FourBoard board = FourBoard.After("0011223")!.Value;
        Assert.Equal(new[] { (0, 0), (1, 0), (2, 0), (3, 0) }, board.WinningCells());
        Assert.Equal(2, board.HeightOf(0));
    }

    [Theory]
    [InlineData(GameLevel.Hard)]
    [InlineData(GameLevel.Extreme)]
    public void Good_players_win_or_stop_you(GameLevel level)
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var bird = new FourPlayer(new Random(seed), TimeSpan.FromMilliseconds(60));
            Assert.Equal(0, bird.Choose(FourBoard.After("010101")!.Value, level));          // win
            Assert.Equal(0, bird.Choose(FourBoard.After("01010")!.Value, level));           // stop
        }
    }

    [Fact]
    public void Harder_levels_play_better()
    {
        int Points(GameLevel strong, GameLevel weak, int thinks = 120)
        {
            int points = 0;
            for (int game = 0; game < 10; game++)
            {
                var player = new FourPlayer(new Random(game), TimeSpan.FromMilliseconds(thinks));
                var board = new FourBoard();
                bool strongsTurn = game % 2 == 0;
                while (!board.LastMoveWon && !board.IsFull)
                {
                    board = board.Play(player.Choose(board, strongsTurn ? strong : weak));
                    strongsTurn = !strongsTurn;
                }
                if (board.LastMoveWon) points += strongsTurn ? -1 : 1;
            }
            return points;
        }
        Assert.True(Points(GameLevel.Normal, GameLevel.Easy) >= 4);
        Assert.True(Points(GameLevel.Hard, GameLevel.Normal) >= 4);
        Assert.True(Points(GameLevel.Extreme, GameLevel.Hard, thinks: 500) >= 1);          // a slow or busy computer needs more time to see as much
    }

    [Fact]
    public void A_match_knows_whose_turn_it_is_and_who_won()
    {
        var match = new FourMatch { Moves = "0101010", YouStart = false };
        Assert.True(match.IsOver);
        Assert.Equal(-1, match.Result);
        match.YouStart = true;
        Assert.Equal(1, match.Result);
        Assert.True(new FourMatch { Moves = "3", YouStart = false }.YourTurn);
    }

    [Theory]
    [InlineData(GameLevel.Easy, 0.25, 0.75)]
    [InlineData(GameLevel.Extreme, 0.85, 1.0)]
    public void The_bird_follows_the_cup_as_well_as_its_level(GameLevel level, double from, double to)
    {
        var rng = new Random(3);
        int right = 0;
        for (int i = 0; i < 2000; i++)
        {
            var swaps = CupGame.Shuffle(level, rng);
            Assert.All(swaps, s => Assert.True(s.A < s.B && s.B < CupGame.Cups(level)));
            if (CupGame.BirdGuess(level, 1, swaps, rng) == CupGame.Follow(1, swaps)) right++;
        }
        Assert.InRange(right / 2000.0, from, to);
    }

    [Fact]
    public void Cups_go_on_until_somebody_is_ahead()
    {
        var match = new CupsMatch();
        for (int i = 0; i < 6; i++) match.Found(true);
        Assert.False(match.IsOver);               // 3 : 3
        match.Found(true);
        Assert.False(match.IsOver);               // the bird may still answer
        match.Found(false);
        Assert.True(match.IsOver);
        Assert.Equal(1, match.Result);
    }

    [Theory]
    [InlineData(GameLevel.Easy)]
    [InlineData(GameLevel.Extreme)]
    public void Two_birds_can_finish_a_memory_game(GameLevel level)
    {
        var rng = new Random(2);
        MemoryMatch match = MemoryMatch.Deal(level, Rival.Riko, rng);
        Assert.True(match.IsValid);
        for (int i = 0; i < 2000 && !match.IsOver; i++)
        {
            int a = match.BirdFirst(rng), b = match.BirdSecond(a, rng);
            Assert.True(a != b && !match.Gone[a] && !match.Gone[b]);
            match.Shown(a, rng);
            match.Shown(b, rng);
            match.Turned(a, b);
            Assert.True(match.IsValid);
        }
        Assert.True(match.IsOver);
        Assert.Equal(match.Cards.Length / 2, match.You + match.Them);
    }

    [Fact]
    public void A_better_memory_needs_fewer_tries()
    {
        double Tries(GameLevel remembers)
        {
            var rng = new Random(8);
            int tries = 0;
            for (int i = 0; i < 60; i++)
            {
                MemoryMatch match = MemoryMatch.Deal(GameLevel.Easy, Rival.Alone, rng);
                match.Level = remembers;
                while (!match.IsOver)
                {
                    int a = match.BirdFirst(rng);
                    match.Shown(a, rng);
                    int b = match.BirdSecond(a, rng);
                    match.Shown(b, rng);
                    match.Turned(a, b);
                }
                tries += match.Tries;
            }
            return tries / 60.0;
        }
        Assert.True(Tries(GameLevel.Extreme) < Tries(GameLevel.Easy) - 1.5);
    }

    [Fact]
    public void Games_wait_for_you_in_the_file()
    {
        string path = Path.Combine(Path.GetTempPath(), $"riko-games-{Guid.NewGuid():N}.json");
        try
        {
            var store = new GamesStore(path);
            var data = new GamesData { Level = GameLevel.Extreme, Four = new FourMatch { Moves = "334", Level = GameLevel.Hard }, Memory = MemoryMatch.Deal(GameLevel.Hard, Rival.Friend, new Random(1)) };
            data.Count(GameKind.Four, Rival.Riko, 1);
            data.RememberHands(Hand.Rock, Hand.Paper);
            store.Save(data);
            GamesData back = store.Load();
            Assert.Equal(GameLevel.Extreme, back.Level);
            Assert.Equal("334", back.Four!.Moves);
            Assert.Equal(data.Memory.Cards, back.Memory!.Cards);
            Assert.Equal(1, back.ScoreOf(GameKind.Four, Rival.Riko).You);
            Assert.Equal("r", back.YourHands);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Broken_saved_games_are_dropped()
    {
        var data = new GamesData { YourHands = "rx", TheirHands = "r", Four = new FourMatch { Moves = "9" }, Memory = new MemoryMatch { Cards = new[] { 1, 2 }, Gone = new bool[2] }, Cups = new CupsMatch { Turn = -4 } };
        data.Repair();
        Assert.Null(data.Four);
        Assert.Null(data.Memory);
        Assert.Null(data.Cups);
        Assert.Equal("", data.YourHands);
    }

    [Fact]
    public void Riko_invites_only_when_bored_and_once_a_day()
    {
        var data = new GamesData();
        var rng = new Random(4);
        DateTime now = new(2026, 12, 25, 10, 0, 0);
        int Asked(RikoMood mood, DateTime day) => Enumerable.Range(0, 8000).Count(i => GameInvites.Next(data, mood, day.AddSeconds(i), rng) is not null);
        Assert.Equal(0, Asked(new RikoMood { Boredom = 30 }, now));
        Assert.Equal(1, Asked(new RikoMood { Boredom = 90 }, now));
        Assert.Equal(1, Asked(new RikoMood { Boredom = 90 }, now.AddDays(1)));
    }

    [Fact]
    public void Playing_brings_you_a_little_closer_but_not_without_end()
    {
        var mood = new RikoMood { Bond = 10, Boredom = 80 };
        for (int i = 0; i < 30; i++) mood.PlayedGame(new DateTime(2026, 12, 25));
        Assert.Equal(10 + RikoMood.GameBondPerDayMax, mood.Bond);
        Assert.Equal(0, mood.Boredom);
    }

    [Fact]
    public void Records_only_get_better()
    {
        var data = new GamesData();
        Assert.True(data.CountTries(GameLevel.Easy, 12));
        Assert.False(data.CountTries(GameLevel.Easy, 14));
        Assert.True(data.CountTries(GameLevel.Easy, 9));
        data.CountCup(true); data.CountCup(true); data.CountCup(false); data.CountCup(true);
        Assert.Equal(2, data.CupBest);
    }
}
