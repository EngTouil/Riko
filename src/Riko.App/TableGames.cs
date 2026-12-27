using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>
/// One of the four games on the table. A game is one story from top to bottom: "show the cups, mix them, wait for
/// your choice...". What happened is saved before it is shown, so closing the window never loses or repeats it.
/// </summary>
internal abstract class TableGame
{
    protected const int TableY = GameTable.TableY;

    protected GameTable Table { get; }
    protected GamesData Data { get; }
    protected Action Save { get; }
    protected Random Rng => Table.Rng;
    protected string Name { get; }
    protected BranchBird Bird => Table.Rival;

    /// <summary>The line under the table, or the score above it, changed.</summary>
    public event Action? Changed;

    public string Status { get; private set; } = "";
    public abstract GameKind Kind { get; }
    public abstract SavedGame State { get; }
    public virtual string ScoreLine => $"You {State.You}  ·  {Name} {State.Them}";

    protected TableGame(GameTable table, GamesData data, Action save, string name) => (Table, Data, Save, Name) = (table, data, save, name);

    /// <summary>Plays to the end (or until the page is closed).</summary>
    public abstract Task Run();

    protected void Tell(string status)
    {
        Status = status;
        Changed?.Invoke();
    }

    // ---- your clicks
    private TaskCompletionSource<int>? _waiting;
    private Func<int, bool> _may = _ => true;

    protected bool IsYours(int choice) => _waiting is not null && _may(choice);

    /// <summary>Waits until you click something that is allowed now.</summary>
    protected async Task<int> YourChoice(Func<int, bool>? may = null)
    {
        _may = may ?? (_ => true);
        var waiting = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting = waiting;
        System.Threading.CancellationToken stop = Table.Stop;
        using var off = stop.Register(() => waiting.TrySetCanceled(stop));
        try
        {
            int choice = await waiting.Task;
            stop.ThrowIfCancellationRequested();
            return choice;
        }
        finally { if (_waiting == waiting) _waiting = null; }
    }

    protected void Choose(int choice)
    {
        if (!IsYours(choice)) return;
        TaskCompletionSource<int> waiting = _waiting!;
        _waiting = null;
        RikoSounds.Play(RikoSound.Click);
        waiting.TrySetResult(choice);
    }

    /// <summary>A picture you can choose. It rises a little under the mouse, if it is your turn.</summary>
    protected void Choosable(FrameworkElement picture, int choice, double rise)
    {
        var up = new TranslateTransform();
        void Lift(bool on) => up.BeginAnimation(TranslateTransform.YProperty, Motion.To(on ? -rise * U : 0, 0.12));
        picture.MouseEnter += (_, _) =>
        {
            bool yours = IsYours(choice);
            picture.Cursor = yours ? Cursors.Hand : Cursors.Arrow;
            if (!yours || picture.RenderTransform is ScaleTransform) return;
            picture.RenderTransform = up;
            Lift(true);
        };
        picture.MouseMove += (_, _) => picture.Cursor = IsYours(choice) ? Cursors.Hand : Cursors.Arrow;
        picture.MouseLeave += (_, _) => Lift(false);
        picture.MouseLeftButtonUp += (_, _) => { if (IsYours(choice)) { Lift(false); Choose(choice); } };
    }
}

/// <summary>Rock, paper, scissors: the first to win twice. The bird holds its choice up behind a card before you pick.</summary>
internal sealed class HandsPlay : TableGame
{
    private readonly HandsMatch _match;
    public override GameKind Kind => GameKind.Hands;
    public override SavedGame State => _match;

    public HandsPlay(GameTable table, GamesData data, Action save, string name, HandsMatch match) : base(table, data, save, name) => _match = match;

    private static string Picture(Hand hand) => "hand_" + hand.ToString().ToLowerInvariant();
    private static string Why(Hand winner) => winner switch { Hand.Rock => "Rock breaks scissors", Hand.Paper => "Paper wraps rock", _ => "Scissors cut paper" };

    public override async Task Run()
    {
        const double signX = GameTable.RivalX - 13, signY = 14, cardY = TableY - 33;
        while (true)
        {
            Table.Play.Children.Clear();
            Hand theirs = HandGame.Choose(_match.Level, Data.YourHands, Data.TheirHands, Rng);     // before you choose
            Image stick = Put(Table.Play, "stick", signX + 11, TableY), sign = Put(Table.Play, "hand_back", signX, TableY);
            stick.IsHitTestVisible = sign.IsHitTestVisible = false;
            stick.Opacity = sign.Opacity = 0;
            var cards = new List<Image>();
            for (int i = 0; i < 3; i++)
            {
                Image card = Put(Table.Play, Picture((Hand)i), 53 + i * 32, cardY);
                Choosable(card, i, 2);
                cards.Add(card);
            }
            Tell("I picked mine. What do you show?");
            Table.Meanwhile(() => Table.Slide(stick, signX + 11, signY + 32, 0.35));
            Table.Meanwhile(() => Table.Tween(0.2, t => stick.Opacity = sign.Opacity = t));
            await Table.Slide(sign, signX, signY, 0.35);

            Hand yours = (Hand)await YourChoice();
            for (int i = 0; i < 3; i++)
                if (i != (int)yours) { Image other = cards[i]; other.IsHitTestVisible = false; Table.Meanwhile(() => Table.Fade(other, 0, 0.2)); }
            Image mine = cards[(int)yours];
            mine.RenderTransform = Transform.Identity;
            await Table.Slide(mine, 85, signY + 10, 0.3);
            foreach (string count in new[] { "One...", "One... two...", "One... two... three!" })
            {
                Tell(count);
                RikoSounds.Play(RikoSound.Piece);
                Table.Meanwhile(() => Table.Slide(mine, 85, signY + 10, 0.3, lift: 3));
                await Table.Slide(sign, signX, signY, 0.3, lift: 3);
            }
            int result = HandGame.Compare(yours, theirs);
            Data.RememberHands(yours, theirs);
            if (result > 0) _match.You++;
            if (result < 0) _match.Them++;
            Save();
            await Table.Flip(sign, Picture(theirs));
            Tell(result == 0 ? "The same! Again..." : $"{Why(result > 0 ? yours : theirs)}. {(result > 0 ? "Point for you!" : $"Point for {Name}!")}");
            RikoSounds.Play(result > 0 ? RikoSound.Success : RikoSound.Card);
            if (result != 0)
            {
                Image loser = result > 0 ? sign : mine, winner = result > 0 ? mine : sign;
                double x = Canvas.GetLeft(winner) / U, y = Canvas.GetTop(winner) / U;
                Table.Meanwhile(() => Table.Fade(loser, 0.35, 0.3));
                await Table.Slide(winner, x, y, 0.4, lift: 5);
            }
            if (_match.IsOver) return;
            if (result != 0) Table.Meanwhile(() => Table.Act(stop => Bird.Do(result < 0 ? "giggle" : "head_tilt", stop)));
            await Table.Wait(1.3);
        }
    }
}

/// <summary>Four in a row: your berries against its seeds.</summary>
internal sealed class FourPlay : TableGame
{
    private const double BoardX = 60, BoardY = 10;
    private readonly FourMatch _match;
    private readonly FourPlayer _brain;
    private readonly Canvas _pieces = new() { IsHitTestVisible = false }, _marks = new() { IsHitTestVisible = false };
    private Image _ghost = new();

    public override GameKind Kind => GameKind.Four;
    public override SavedGame State => _match;
    public override string ScoreLine => $"You: berries  ·  {Name}: seeds";

    public FourPlay(GameTable table, GamesData data, Action save, string name, FourMatch match) : base(table, data, save, name)
    {
        _match = match;
        _brain = new FourPlayer(Rng);
    }

    private static double X(int column) => BoardX + 4 + column * 10;
    private static double Y(int row) => BoardY + 3 + (FourBoard.Rows - 1 - row) * 10;

    public override async Task Run()
    {
        Put(Table.Play, "four_back", BoardX, BoardY);
        Table.Play.Children.Add(_pieces);
        Put(Table.Play, "four_front", BoardX, BoardY).IsHitTestVisible = false;
        Table.Play.Children.Add(_marks);
        _ghost = Put(_marks, "berry", 0, 0);
        _ghost.Visibility = Visibility.Hidden;
        _ghost.Opacity = 0.9;
        for (int c = 0; c < FourBoard.Columns; c++)
        {
            int column = c;
            var place = new Rectangle { Width = 10 * U, Height = 74 * U, Fill = Brushes.Transparent };
            Place(place, X(c) - 1, 0);
            Table.Play.Children.Add(place);
            void Aim()
            {
                bool yours = IsYours(column);
                place.Cursor = yours ? Cursors.Hand : Cursors.Arrow;
                _ghost.Visibility = yours ? Visibility.Visible : Visibility.Hidden;
                Place(_ghost, X(column), 1);
            }
            place.MouseEnter += (_, _) => Aim();
            place.MouseMove += (_, _) => Aim();
            place.MouseLeave += (_, _) => _ghost.Visibility = Visibility.Hidden;
            place.MouseLeftButtonUp += (_, _) => Choose(column);
        }
        // The pieces that are already there.
        for (int i = 0; i < _match.Moves.Length; i++)
        {
            int column = _match.Moves[i] - '0', row = _match.Moves[..i].Count(m => m == _match.Moves[i]);
            Put(_pieces, i % 2 == 0 == _match.YouStart ? "berry" : "seed", X(column), Y(row));
        }
        if (_match.Moves.Length == 0) await TossCoin();

        while (!_match.IsOver)
        {
            FourBoard board = _match.Board;
            if (_match.YourTurn)
            {
                Tell("Your turn. Drop a berry!");
                int column = await YourChoice(board.CanPlay);
                _ghost.Visibility = Visibility.Hidden;
                Play(column);
                Image berry = Put(_pieces, "berry", X(column), 1);
                await Drop(berry, column, board.HeightOf(column));
                continue;
            }
            Tell($"{Name} is thinking...");
            if (Rng.Next(3) == 0) Table.Meanwhile(() => Table.Act(stop => Bird.Do("head_tilt", stop)));
            GameLevel level = _match.Level;
            Task pause = Table.Wait(0.6 + Rng.NextDouble() * 0.5);
            int choice = await Task.Run(() => _brain.Choose(board, level));
            await pause;
            Play(choice);
            Table.Meanwhile(() => Table.Act(stop => Bird.Do("peck", stop)));
            await Table.Wait(0.15);
            Image seed = Put(_marks, "seed", Bird.X - 15, TableY - 20);
            await Table.Slide(seed, X(choice), 1, 0.45, lift: 6);
            _marks.Children.Remove(seed);
            _pieces.Children.Add(seed);
            await Drop(seed, choice, board.HeightOf(choice));
        }
        foreach (var (column, row) in _match.Board.WinningCells()) Put(_marks, "four_ring", X(column) - 2, Y(row) - 2);
        Tell(_match.Result > 0 ? "Four berries in a row!" : _match.Result < 0 ? "Four seeds in a row!" : "The board is full!");
        await Table.Tween(1.2, t => { foreach (UIElement ring in _marks.Children) if (ring != _ghost) ring.Opacity = Math.Cos(t * Math.PI * 6) > -0.2 ? 1 : 0.15; });
    }

    private void Play(int column)
    {
        _match.Moves += column;
        Save();
    }

    private async Task Drop(Image piece, int column, int row)
    {
        double from = 1, to = Y(row), seconds = 0.11 + Math.Sqrt(to - from) * 0.035;
        await Table.Tween(seconds + 0.16, t =>
        {
            double s = t * (seconds + 0.16);
            double y = s < seconds ? from + (to - from) * (s / seconds) * (s / seconds) : to - Math.Sin((s - seconds) / 0.16 * Math.PI) * 2.2;     // one little bounce
            Canvas.SetTop(piece, y * U);
        });
        RikoSounds.Play(RikoSound.Piece);
    }

    private async Task TossCoin()
    {
        Tell("Who starts? Berry side: you!");
        Image coin = Put(_marks, "coin_berry", 91, 30);
        string last = _match.YouStart ? "coin_berry" : "coin_seed";
        string[] sides = { "coin_berry", "coin_side", "coin_seed", "coin_side" };
        await Table.Tween(1.3, t =>
        {
            int turn = (int)(t * 19);
            Show(coin, t >= 0.97 ? last : sides[turn % 4]);
            Place(coin, 91 + (14 - coin.Width / U) / 2, 44 - Math.Sin(t * Math.PI) * 34);
        });
        RikoSounds.Play(RikoSound.Seeds);
        Tell(_match.YouStart ? "A berry: you start!" : $"A seed: {Name} starts!");
        await Table.Wait(1.1);
        await Table.Fade(coin, 0, 0.2);
        _marks.Children.Remove(coin);
    }
}

/// <summary>Which cup? You look for the berry, then you hide it for the bird.</summary>
internal sealed class CupsPlay : TableGame
{
    private const double CupY = TableY - 16, BerryY = TableY - 6;
    private readonly CupsMatch _match;
    private readonly int _count;
    private readonly double _apart;
    private Image[] _cups = Array.Empty<Image>(), _shadows = Array.Empty<Image>();     // by place, from the left
    private Image _berry = new();

    public override GameKind Kind => GameKind.Cups;
    public override SavedGame State => _match;

    public CupsPlay(GameTable table, GamesData data, Action save, string name, CupsMatch match) : base(table, data, save, name)
    {
        _match = match;
        _count = CupGame.Cups(match.Level);
        _apart = _count switch { 3 => 32, 4 => 27, _ => 24 };
    }

    private double X(int place) => 98 + (place - (_count - 1) / 2.0) * _apart;

    public override async Task Run()
    {
        while (true)
        {
            Table.Play.Children.Clear();
            _shadows = Enumerable.Range(0, _count).Select(i => Put(Table.Play, "cup_shadow", X(i) - 9, TableY)).ToArray();
            _berry = Put(Table.Play, "berry", 0, BerryY);
            _berry.IsHitTestVisible = false;
            _berry.Visibility = Visibility.Hidden;
            _cups = Enumerable.Range(0, _count).Select(i => Put(Table.Play, "cup", X(i) - 9, CupY)).ToArray();
            for (int i = 0; i < _count; i++)
            {
                Image cup = _cups[i];
                Choosable(cup, i, 1);          // the number is the cup; its place is looked up when you click
            }
            Image[] byNumber = _cups.ToArray();
            bool you = _match.YouLook;
            if (_match.Turn >= CupsMatch.TurnsEach * 2 && you) { Tell("A draw! One more each..."); await Table.Wait(1.4); }

            int start;
            if (you)
            {
                Tell("Look where the berry goes...");
                start = Rng.Next(_count);
                Table.Meanwhile(() => Table.Act(stop => Bird.Do("peck", stop)));
                await Lift(start, 14);
                PutBerry(start);
                await Table.Wait(0.7);
            }
            else
            {
                Tell($"Now you hide it. {Name} is watching: pick a cup!");
                start = Array.IndexOf(_cups, byNumber[await YourChoice()]);
                await Lift(start, 14);
                PutBerry(start);
                await Table.Wait(0.45);
            }
            await Lower(start);
            _berry.Visibility = Visibility.Hidden;
            await Table.Wait(0.2);

            Tell(you ? "Don't lose it!" : "Round and round...");
            List<(int A, int B)> swaps = CupGame.Shuffle(_match.Level, Rng);
            foreach (var (a, b) in swaps) await Swap(a, b, CupGame.Seconds(_match.Level));
            int there = CupGame.Follow(start, swaps), guess;
            if (you)
            {
                Tell("Where is the berry?");
                guess = Array.IndexOf(_cups, byNumber[await YourChoice()]);
            }
            else
            {
                Tell($"{Name} is thinking...");
                guess = CupGame.BirdGuess(_match.Level, start, swaps, Rng);
                Table.Meanwhile(() => Table.Act(stop => Bird.Do("head_tilt", stop)));
                await Table.Wait(1.1);
                Table.Meanwhile(() => Table.Act(stop => Bird.Do("peck", stop)));
            }

            bool found = guess == there;
            _match.Found(found);
            if (you) Data.CountCup(found);
            Save();
            PutBerry(there);
            await Lift(guess, 14);
            RikoSounds.Play(found ? RikoSound.Success : RikoSound.Nope);
            Tell(found ? you ? "You found it!" : $"{Name} found it!" : you ? "Nothing there..." : $"Ha! {Name} looked in the wrong cup.");
            if (!found)
            {
                await Table.Wait(0.5);
                await Lift(there, 14);
            }
            if (_match.IsOver) { await Table.Wait(0.8); return; }
            if (found != you) Table.Meanwhile(() => Table.Act(stop => Bird.Do("giggle", stop)));
            await Table.Wait(1.5);
        }
    }

    private void PutBerry(int place)
    {
        Place(_berry, X(place) - 4, BerryY);
        _berry.Visibility = Visibility.Visible;
    }

    private Task Lift(int place, double height)
    {
        _cups[place].RenderTransform = Transform.Identity;
        return Table.Slide(_cups[place], X(place) - 9, CupY - height, 0.3);
    }

    private Task Lower(int place)
    {
        RikoSounds.Play(RikoSound.Piece);
        return Table.Slide(_cups[place], X(place) - 9, CupY, 0.22);
    }

    /// <summary>Two cups change places: one passes in front, the other one behind.</summary>
    private async Task Swap(int a, int b, double seconds)
    {
        Image one = _cups[a], two = _cups[b];
        one.RenderTransform = two.RenderTransform = Transform.Identity;
        if (Rng.Next(2) == 0) (one, two, a, b) = (two, one, b, a);
        Panel.SetZIndex(one, 2);
        Panel.SetZIndex(two, -1);
        double from = X(a), to = X(b);
        RikoSounds.Play(RikoSound.Cup);
        await Table.Tween(seconds, t =>
        {
            double e = t * t * (3 - 2 * t), arc = Math.Sin(t * Math.PI);
            Canvas.SetLeft(one, (from + (to - from) * e - 9) * U);
            Canvas.SetTop(one, (CupY + arc * 3) * U);
            Canvas.SetLeft(two, (to + (from - to) * e - 9) * U);
            Canvas.SetTop(two, (CupY - arc * 4) * U);
            Canvas.SetLeft(_shadows[a], (from + (to - from) * e - 9) * U);
            Canvas.SetLeft(_shadows[b], (to + (from - to) * e - 9) * U);
        });
        Place(_shadows[a], X(a) - 9, TableY);
        Place(_shadows[b], X(b) - 9, TableY);
        Panel.SetZIndex(one, 0);
        Panel.SetZIndex(two, 0);
        _cups[b] = one;
        _cups[a] = two;
    }
}

/// <summary>Memory: find the pairs, on your own or against a bird that really remembers (some of) what it saw.</summary>
internal sealed class MemoryPlay : TableGame
{
    private readonly MemoryMatch _match;
    private Image[] _cards = Array.Empty<Image>();
    public override GameKind Kind => GameKind.Memory;
    public override SavedGame State => _match;
    public override string ScoreLine => _match.Rival != Rival.Alone ? base.ScoreLine
        : Data.FewestTries.TryGetValue(_match.Level.ToString(), out int best) ? $"Tries {_match.Tries}  ·  Best {best}" : $"Tries {_match.Tries}";

    public MemoryPlay(GameTable table, GamesData data, Action save, string name, MemoryMatch match) : base(table, data, save, name) => _match = match;

    public override async Task Run()
    {
        var (columns, rows) = MemoryMatch.Size(_match.Level);
        double left = (GameTable.ArtW - (columns * 16 + 4)) / 2, top = TableY - (rows * 16 + 3);
        Put(Table.Play, $"mat_{columns}x{rows}", left, top).IsHitTestVisible = false;
        _cards = new Image[_match.Cards.Length];
        for (int i = 0; i < _cards.Length; i++)
        {
            Image card = _cards[i] = Put(Table.Play, "card_back", left + 3 + i % columns * 16, top + 2 + i / columns * 16);
            Choosable(card, i, 1);
            if (_match.Gone[i]) card.Visibility = Visibility.Hidden;
        }
        while (!_match.IsOver)
        {
            bool theirs = _match.TheirTurn;
            int first, second;
            if (theirs)
            {
                Tell($"{Name}'s turn...");
                await Table.Wait(0.7);
                first = _match.BirdFirst(Rng);
                Table.Meanwhile(() => Table.Act(stop => Bird.Do("peck", stop)));
                await Open(first);
                await Table.Wait(0.7);
                second = _match.BirdSecond(first, Rng);
                Table.Meanwhile(() => Table.Act(stop => Bird.Do("peck", stop)));
                await Open(second);
            }
            else
            {
                Tell(_match.Rival == Rival.Alone ? "Find the pairs!" : "Your turn. Find a pair!");
                first = await YourChoice(i => !_match.Gone[i]);
                await Open(first);
                second = await YourChoice(i => !_match.Gone[i] && i != first);
                await Open(second);
            }
            bool pair = _match.Turned(first, second);
            Save();
            Tell(pair ? theirs ? $"{Name} found a pair!" : "A pair!" : "Not a pair...");
            Image a = _cards[first], b = _cards[second];
            if (pair)
            {
                RikoSounds.Play(RikoSound.Success);
                double ax = Canvas.GetLeft(a) / U, ay = Canvas.GetTop(a) / U, bx = Canvas.GetLeft(b) / U, by = Canvas.GetTop(b) / U;
                Table.Meanwhile(() => Table.Slide(a, ax, ay, 0.3, lift: 3));
                await Table.Slide(b, bx, by, 0.3, lift: 3);
                Table.Meanwhile(() => Table.Fade(a, 0, 0.3));
                await Table.Fade(b, 0, 0.3);
                a.Visibility = b.Visibility = Visibility.Hidden;
                continue;
            }
            await Table.Wait(_match.Level == GameLevel.Extreme ? 0.8 : 1.1);
            RikoSounds.Play(RikoSound.Card);
            Table.Meanwhile(() => Table.Flip(a, "card_back"));
            await Table.Flip(b, "card_back");
            a.RenderTransform = b.RenderTransform = Transform.Identity;
        }
    }

    private async Task Open(int card)
    {
        _match.Shown(card, Rng);
        RikoSounds.Play(RikoSound.Card);
        await Table.Flip(_cards[card], $"card{_match.Cards[card]}");
    }
}
