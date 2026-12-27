using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Games page: the toy shelf, and the table with the game you chose.</summary>
public sealed class GamesView : UserControl
{
    private static readonly (GameKind Kind, string Box, string Name)[] Toys =
    {
        (GameKind.Hands, "box_hands", "Rock paper scissors"),
        (GameKind.Four, "box_four", "Four in a row"),
        (GameKind.Cups, "box_cups", "Which cup?"),
        (GameKind.Memory, "box_memory", "Memory"),
    };

    private readonly GameTable _table = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _title = Soft.Text("", size: 19, bold: true), _score = Soft.Text("", size: 15, bold: true), _status = Soft.Text("", size: 16);
    private readonly Button _back, _level, _rival, _again, _toShelf;
    private readonly StackPanel _choices = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }, _after = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Border _levels = new() { CornerRadius = new CornerRadius(23), Padding = new Thickness(4), Width = 440, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly List<RadioButton> _levelTabs = new();
    private readonly List<Image> _boxes = new();

    private GamesData _data = new();
    private FlockFriend _friend = new();
    private Action _save = () => { };
    private CancellationTokenSource _stop = new();
    private TableGame? _game;
    private bool _running, _over, _filling;
    private RoomMood _now;

    /// <summary>A game was played to the end: against whom, and did you win (1), lose (-1) or neither (0)?</summary>
    public event Action<Rival, int>? Played;

    public GamesView()
    {
        _title.VerticalAlignment = _score.VerticalAlignment = _status.VerticalAlignment = VerticalAlignment.Center;
        _title.TextWrapping = _score.TextWrapping = TextWrapping.NoWrap;
        _score.HorizontalAlignment = HorizontalAlignment.Center;
        _back = Soft.Button("", "Round", ToShelf);
        TodoView.SetIcon(_back, "M9,2 L4,7 L9,12", filled: false);
        _back.ToolTip = "Back to the shelf";
        _back.Margin = new Thickness(0, 0, 10, 0);
        _level = Soft.Button("", "TextButton", ChooseLevel);
        _rival = Soft.Button("", "TextButton", ChooseRival);
        _choices.Children.Add(_rival);
        _choices.Children.Add(_level);
        _again = Soft.Button("Play again", "Primary", () => { if (_game is { } g) Start(g.Kind, fresh: true); });
        _again.Width = 150;
        _toShelf = Soft.Button("Other game", "SoftButton", ToShelf);
        _toShelf.Width = 140;
        _toShelf.Margin = new Thickness(0, 0, 12, 0);
        _after.Children.Add(_toShelf);
        _after.Children.Add(_again);

        _levels.SetResourceReference(Border.BackgroundProperty, "Soft");
        var pill = new Border { CornerRadius = new CornerRadius(19) };
        pill.SetResourceReference(Border.BackgroundProperty, "TabPill");
        var tabs = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        foreach (GameLevel level in Enum.GetValues<GameLevel>())
        {
            var tab = new RadioButton { GroupName = "GameLevel", Style = (Style)Application.Current.FindResource("Tab"), Content = level.ToString() };
            tab.Checked += (_, _) => { if (_filling) return; _data.Level = level; _save(); };
            _levelTabs.Add(tab);
            tabs.Children.Add(tab);
        }
        _levels.Child = new Grid { Children = { pill, tabs } };
        SlidingTabs.Attach(pill, tabs);

        var top = new Grid { Height = 40, Children = { new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Children = { _back, _title } }, _score, _choices } };
        var bottom = new Grid { Height = 46, Margin = new Thickness(0, 12, 0, 0), Children = { _status, _after, _levels } };
        Content = new StackPanel { Width = _table.Width, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Children = { top, _table, bottom } };
    }

    public void Attach(GamesData data, FlockFriend friend, Action save)
    {
        _data = data;
        _friend = friend;
        _save = save;
        ToShelf();
    }

    private bool IsLocked => _now.Asleep || _now.Focusing;
    private bool FriendHome => _friend.Away;       // not on your desktop: then it lives in the app
    private string NameOf(Rival rival) => rival switch { Rival.Friend => _friend.Name, Rival.Alone => "On my own", _ => "Riko" };

    public void SetRunning(bool running)
    {
        if (running == _running) return;
        _running = running;
        if (!running)
        {
            _stop.Cancel();
            _table.SetRunning(false, _stop.Token);
            return;
        }
        // Back again: the game goes on where it was. A finished one is put away.
        _stop = new CancellationTokenSource();
        _table.SetRunning(true, _stop.Token);
        if (_game is { } game && !_over && !IsLocked) Start(game.Kind, fresh: false);
        else ToShelf();
    }

    /// <summary>Called a few times a second while the page is open.</summary>
    public void Refresh(RoomMood now)
    {
        bool was = IsLocked, asleep = _now.Asleep;
        _now = now;
        if (IsLocked && _game is not null) ToShelf();         // the game waits
        _table.SetMood(now.Night, now.Asleep, now.Focusing);
        if (_game is null && (was != IsLocked || asleep != now.Asleep)) ShowLock();
    }

    // ------------------------------------------------------------------ the shelf

    private const double FirstBox = 14, BoxStep = 44;
    private int _rikoOn;

    private void ToShelf()
    {
        _stop.Cancel();
        _stop = new CancellationTokenSource();
        _game = null;
        _over = false;
        _table.Clear("play_shelf", _stop.Token);
        _boxes.Clear();
        _title.Text = "What shall we play?";
        _score.Text = "";
        _back.Visibility = _choices.Visibility = _after.Visibility = Visibility.Collapsed;
        _filling = true;
        _levelTabs[(int)_data.Level].IsChecked = true;
        _filling = false;
        for (int i = 0; i < Toys.Length; i++)
        {
            var (kind, box, name) = Toys[i];
            int at = i;
            double x = FirstBox + i * BoxStep;
            Image picture = Pixels.Put(_table.Play, box, x, GameTable.BoxY);
            _boxes.Add(picture);
            FrameworkElement label = Label(kind, name);
            Canvas.SetLeft(label, (x + 18) * Pixels.U - label.Width / 2);
            Canvas.SetTop(label, 69 * Pixels.U);
            _table.Labels.Children.Add(label);
            foreach (FrameworkElement part in new[] { picture, label })
            {
                part.MouseEnter += (_, _) => Visit(at);
                Pixels.Clickable(part, () => Open(kind));
            }
        }
        _table.SeatOnBoxes(BoxSpot(_rikoOn), FirstBox + 3 * BoxStep + 27, FriendHome);
        ShowLock();
    }

    private static double BoxSpot(int box) => FirstBox + box * BoxStep + 10;

    /// <summary>The name of a game and how it stands between you.</summary>
    private FrameworkElement Label(GameKind kind, string name)
    {
        TextBlock title = Soft.Text(name, size: 13.5, bold: true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var lines = new StackPanel { Children = { title } };
        string score = Waiting(kind) is not null ? "Go on playing" : Standing(kind);
        TextBlock words = Soft.Text(score, "Muted", 12.5);
        words.HorizontalAlignment = HorizontalAlignment.Center;
        words.Margin = new Thickness(0, 2, 0, 0);
        lines.Children.Add(words);
        var label = new Border { Width = 160, Height = 54, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Padding = new Thickness(4, 6, 4, 0), Child = lines };
        label.SetResourceReference(Border.BackgroundProperty, "Card");
        label.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        return label;
    }

    /// <summary>The score with the bird you play this most with.</summary>
    private string Standing(GameKind kind)
    {
        GameScore riko = _data.ScoreOf(kind, Rival.Riko), friend = _data.ScoreOf(kind, Rival.Friend);
        int withRiko = riko.You + riko.Rival, withFriend = friend.You + friend.Rival;
        if (withFriend > withRiko) return $"You {friend.You}  ·  {_friend.Name} {friend.Rival}";
        if (withRiko > 0) return $"You {riko.You}  ·  Riko {riko.Rival}";
        if (kind == GameKind.Memory && _data.FewestTries.Count > 0) return "Played on your own";
        return "Not played yet";
    }

    private SavedGame? Waiting(GameKind kind)
    {
        SavedGame? game = kind switch { GameKind.Hands => _data.Hands, GameKind.Four => _data.Four, GameKind.Cups => _data.Cups, _ => _data.Memory };
        bool begun = game switch { FourMatch f => f.Moves.Length > 0, CupsMatch c => c.Turn > 0, MemoryMatch m => m.Tries > 0, HandsMatch h => h.You + h.Them > 0, _ => false };
        return begun ? game : null;
    }

    private void ShowLock()
    {
        foreach (Image box in _boxes) box.Opacity = IsLocked ? 0.55 : 1;
        _levels.Visibility = IsLocked ? Visibility.Collapsed : Visibility.Visible;
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.Text = _now.Asleep ? "Shh... Riko is asleep." : _now.Focusing ? "Focus first. We play in the break!" : "";
    }

    /// <summary>Riko hops over to the box you point at.</summary>
    private void Visit(int box)
    {
        if (_game is not null || IsLocked || box == _rikoOn || _table.Riko.IsBusy) return;
        _rikoOn = box;
        _table.Hush();
        _table.Meanwhile(() => _table.Act(stop => _table.Riko.FlyTo(BoxSpot(box), GameTable.BoxY, stop)));
    }

    private void Open(GameKind kind)
    {
        if (_game is not null) return;
        if (!IsLocked) { Start(kind, fresh: false); return; }
        if (!_now.Asleep) _table.Say(_table.Riko, "Focus first, then we play!");
    }

    // ------------------------------------------------------------------ a game

    private void Start(GameKind kind, bool fresh)
    {
        _stop.Cancel();
        _stop = new CancellationTokenSource();
        _over = false;
        if (kind != GameKind.Memory && _data.Rival == Rival.Alone) _data.Rival = Rival.Riko;
        GameLevel level = _data.Level;
        Rival rival = _data.Rival;
        T New<T>() where T : SavedGame, new() => new() { Level = level, Rival = rival };
        TableGame game;
        string Name(SavedGame saved) => NameOf(saved.Rival);
        // A game that waits keeps its own level.
        switch (kind)
        {
            case GameKind.Hands:
                HandsMatch hands = _data.Hands = fresh ? New<HandsMatch>() : _data.Hands ?? New<HandsMatch>();
                game = new HandsPlay(_table, _data, _save, Name(hands), hands);
                break;
            case GameKind.Four:
                FourMatch four = _data.Four = !fresh && _data.Four is { Moves.Length: > 0 } going ? going : New<FourMatch>();
                if (four.Moves.Length == 0) four.YouStart = _table.Rng.Next(2) == 0;
                game = new FourPlay(_table, _data, _save, Name(four), four);
                break;
            case GameKind.Cups:
                CupsMatch cups = _data.Cups = fresh ? New<CupsMatch>() : _data.Cups ?? New<CupsMatch>();
                game = new CupsPlay(_table, _data, _save, Name(cups), cups);
                break;
            default:
                MemoryMatch memory = _data.Memory = !fresh && _data.Memory is { } open ? open : MemoryMatch.Deal(level, rival, _table.Rng);
                game = new MemoryPlay(_table, _data, _save, Name(memory), memory);
                break;
        }
        // Nothing happened yet in the old one? Then it follows the level you chose on the shelf.
        if (!fresh && Waiting(kind) is null && (game.State.Level != level || game.State.Rival != rival)) { Start(kind, fresh: true); return; }

        _game = game;
        _table.Clear("play_table", _stop.Token);
        _table.Seat(game.State.Rival == Rival.Friend, FriendHome);
        _levels.Visibility = _after.Visibility = Visibility.Collapsed;
        _back.Visibility = _choices.Visibility = Visibility.Visible;
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _title.Text = Toys.First(t => t.Kind == kind).Name;
        _level.Content = WithArrow(game.State.Level.ToString());
        _rival.Content = WithArrow(game.State.Rival == Rival.Alone ? "On my own" : "vs " + NameOf(game.State.Rival));
        game.Changed += () => { if (_game == game) ShowGame(game); };
        ShowGame(game);
        Motion.FadeIn(_table.Play, 8, 0.25);
        Run(game);
    }

    /// <summary>Words with a small arrow: there is a menu behind it.</summary>
    private static StackPanel WithArrow(string text)
    {
        var arrow = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M0,0 L4.5,4.5 L9,0"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 2, 0, 0),
        };
        arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Muted");
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = text }, arrow } };
    }

    private void ShowGame(TableGame game)
    {
        _status.Text = game.Status;
        _score.Text = game.ScoreLine;
    }

    private async void Run(TableGame game)
    {
        try
        {
            await game.Run();
            if (_game != game) return;
            await Finish(game);
        }
        catch (OperationCanceledException) { }        // you left: the game waits
    }

    private static readonly string[] BirdWins = { "Yes! One more?", "Seeds for everyone!", "I practiced at night.", "That was close. For you." };

    private async Task Finish(TableGame game)
    {
        _over = true;
        int result = game.State.Result;
        Rival rival = game.State.Rival;
        bool record = false;
        if (rival == Rival.Alone) record = _data.CountTries(game.State.Level, ((MemoryMatch)game.State).Tries);
        else _data.Count(game.Kind, rival, result);
        switch (game.Kind)
        {
            case GameKind.Hands: _data.Hands = null; break;
            case GameKind.Four: _data.Four = null; break;
            case GameKind.Cups: _data.Cups = null; break;
            default: _data.Memory = null; break;
        }
        _save();
        Played?.Invoke(rival, result);
        _score.Text = game.ScoreLine;
        string all = rival == Rival.Alone ? "" : $"  ·  All games: {_data.ScoreOf(game.Kind, rival).You} to {_data.ScoreOf(game.Kind, rival).Rival}";
        _status.HorizontalAlignment = HorizontalAlignment.Left;
        _status.Text = rival == Rival.Alone ? record ? "Your best game ever!" : "All pairs found!" : (result > 0 ? "You won!" : result < 0 ? $"{NameOf(rival)} won!" : "Nobody won.") + all;
        _after.Visibility = Visibility.Visible;
        Motion.FadeIn(_after, 6, 0.25);

        if (rival == Rival.Alone || result != 0) RikoSounds.Play(rival == Rival.Alone || result > 0 ? RikoSound.Success : RikoSound.Lose);
        BranchBird bird = _table.Rival, other = _table.Watcher;
        bool friend = rival == Rival.Friend;
        if (other.Picture.Visibility == Visibility.Visible) _table.Meanwhile(() => _table.Act(stop => other.Do(_table.Rng.Next(2) == 0 ? "dance_jump" : "click_puff", stop)));
        if (rival == Rival.Alone || result < 0)
        {
            Pixels.After(0.6, () => RikoSounds.Play(RikoSound.Trill, friend));
            if (rival == Rival.Alone) _table.Say(bird, record ? "Wow! A record!" : "Nice! I would have needed more.", 4);
            else _table.Say(bird, BirdWins[_table.Rng.Next(BirdWins.Length)], 4);
            await _table.Act(stop => bird.Do("dance_jump", stop));
            return;
        }
        if (result == 0)
        {
            _table.Say(bird, "We're both that good.", 4);
            await _table.Act(stop => bird.Do("click_bow", stop));
            return;
        }
        // It lost: a little sad, a good sport, or a bad joke.
        switch (_table.Rng.Next(3))
        {
            case 0:
                _table.Say(bird, "Hmpf.", 3);
                await _table.Act(async stop => { await bird.Do("huff", stop); await bird.Do("sulk", stop); });
                break;
            case 1:
                _table.Say(bird, "Well played!", 4);
                await _table.Act(stop => bird.Do("click_bow", stop));
                break;
            default:
                _table.Say(bird, "You cheated! ...Just kidding.", 4);
                await _table.Act(async stop => { await bird.Do("startled", stop); await bird.Do("giggle", stop); });
                break;
        }
    }

    private void ChooseLevel()
    {
        if (_game is not { } game) return;
        var choices = Enum.GetValues<GameLevel>().Select(level => new MenuChoice(level.ToString(), () =>
        {
            _data.Level = level;
            Start(game.Kind, fresh: true);
        }, On: level != game.State.Level)).ToList();
        choices.Add(new MenuChoice("Start again", () => { _data.Level = game.State.Level; _data.Rival = game.State.Rival; Start(game.Kind, fresh: true); }));
        SoftMenu.Show(_level, atMouse: false, choices);
    }

    private void ChooseRival()
    {
        if (_game is not { } game) return;
        Rival[] rivals = game.Kind == GameKind.Memory ? new[] { Rival.Riko, Rival.Friend, Rival.Alone } : new[] { Rival.Riko, Rival.Friend };
        SoftMenu.Show(_rival, atMouse: false, rivals.Select(rival => new MenuChoice(NameOf(rival), () =>
        {
            _data.Rival = rival;
            Start(game.Kind, fresh: true);
        }, On: rival != game.State.Rival)));
    }
}
