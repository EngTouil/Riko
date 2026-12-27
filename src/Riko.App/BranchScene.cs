using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>
/// The Flock page: the branch outside where Riko and his friend live. The better friends they are, the more they
/// do together. The art is 196 x 74 small pixels; positions here are in small pixels.
/// </summary>
public sealed class BranchScene : Canvas
{
    private const int ArtW = 196, ArtH = 74;
    private const double BranchY = 55, FirstX = 28, LastX = 146, BushX = 168, LanternX = 128;
    private const int Together = 17;                 // side by side: the pictures of preening and bumping need exactly this

    private readonly OutsideView _outside = new("big_", ArtW, ArtH);
    private readonly Canvas _things = new() { Width = ArtW * U, Height = ArtH * U };
    private readonly Canvas _branch = new() { RenderTransform = new TranslateTransform() };     // everything on it swings along
    private readonly Canvas _air = new() { IsHitTestVisible = false }, _top = new() { IsHitTestVisible = false };
    private readonly Image _wood, _trunk, _bush, _lantern, _bug, _berry;
    private readonly RoomLight _light;
    private readonly BranchBird _riko, _friend;
    private readonly Random _rng = new();
    private readonly FlockTiming _timing;
    private readonly LightsOut _lights = new();
    private readonly FrameTimer _frames = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _slow = new() { Interval = TimeSpan.FromMilliseconds(90) };     // falling leaves, the ladybug
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    private FlockFriend _who = new();
    private Action<FlockMoment> _together = _ => { };
    private CancellationTokenSource _stop = new();
    private bool _busy;                               // the two are in the middle of something
    private RoomMood _now;
    private bool _asleep, _rikoAway, _lanternOff, _late;
    private FlockMoment? _last;
    private DateTime _nextMove, _nextFriendMove = DateTime.MaxValue, _nextMoment, _nextBug, _nextCheer, _nextLeaf, _nextYawn;
    private TimeSpan? _swinging;

    public BranchScene()
    {
        _timing = new FlockTiming(_rng);
        Width = ArtW * U;
        Height = ArtH * U;
        Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 18, 18);

        Children.Add(_outside);
        Children.Add(_things);
        _things.Children.Add(_branch);
        _wood = Put(_branch, "branch_spring", 0, 0);
        _branch.Children.Add(_decor);
        _lantern = Put(_branch, "lantern_on", LanternX, BranchY + 4);
        _bug = Put(_branch, "ladybug0", 0, BranchY - 4);
        _bug.Visibility = Visibility.Collapsed;
        _riko = new BranchBird("", 76, BranchY, () => _now.Night, _rng);
        _friend = new BranchBird("friend_", 102, BranchY, () => _now.Night, _rng);
        _friend.Body.Face(false);
        _riko.Body.Face(true);
        _branch.Children.Add(_friend.Picture);
        _branch.Children.Add(_riko.Picture);
        _berry = Put(_branch, "treat_berry", 0, 0);
        _berry.Visibility = Visibility.Collapsed;
        _berry.IsHitTestVisible = false;
        _bush = Put(_branch, "leaves_spring", 144, 26);
        _trunk = Put(_things, "trunk_spring", 0, 0);
        _things.Children.Add(_air);
        _light = new RoomLight("branch", ArtW, ArtH, _things, "lanternglow", LanternX - 30, BranchY - 20) { NightDarkness = 0.5, DarkModeDarkness = 0.18 };
        Children.Add(_light);
        _shine.RenderTransform = _branch.RenderTransform;      // lanterns shine in the dark, and swing with the branch
        Children.Add(_shine);
        Children.Add(_top);

        _outside.Looked += LookOutside;
        Theme.Changed += LookOutside;
        SpecialDay.Changed += () => { Decorate(); if (!_busy) { _riko.Rest(); _friend.Rest(); } };
        _tick.Tick += (_, _) => Live();
        _slow.Tick += (_, _) => { LeavesFall(); BugWalks(); };
        _frames.Tick += (_, _) => Frame();
        _petTick.Tick += (_, _) => WatchPetting();
        foreach (BranchBird bird in new[] { _riko, _friend })
        {
            bird.Picture.MouseLeftButtonUp += (_, _) => Click(bird);
            bird.Picture.MouseMove += (_, _) => { if (_petted is null && !_busy) { _maybe = bird; _petTick.Start(); } };
        }
        Clickable(_lantern, () =>
        {
            _lanternOff = !_lanternOff;
            RikoSounds.Play(RikoSound.Lamp);
            LookOutside();
        });
        Clickable(_bush, ClickBush);
        // The tree picture is as big as the scene: only the trunk itself may catch clicks, not the air around it.
        _trunk.IsHitTestVisible = false;
        var trunk = new System.Windows.Shapes.Rectangle { Width = 15 * U, Height = ArtH * U, Fill = Brushes.Transparent };
        _things.Children.Add(trunk);
        Clickable(trunk, () => DropLeaves(7));
        Schedule();
        Decorate();
        _outside.Look();
    }

    public void Attach(FlockFriend friend, Action<FlockMoment> together)
    {
        _who = friend;
        _together = together;
    }

    private void Schedule()
    {
        DateTime now = DateTime.UtcNow;
        _nextMove = now.AddSeconds(8);
        _nextMoment = now.AddSeconds(6 + _rng.NextDouble() * 6);
        _nextBug = now.AddSeconds(60 + _rng.Next(120));
        _nextFriendMove = DateTime.MaxValue;
    }

    /// <summary>Everything stands still while you can't see it.</summary>
    public void SetRunning(bool running)
    {
        if (running == _tick.IsEnabled) return;
        _outside.SetRunning(running);
        if (running)
        {
            _stop = new CancellationTokenSource();
            _tick.Start();
            _slow.Start();
            _riko.Body.Resume();
            _friend.Body.Resume();
            _snap = true;                            // no story about how he left: it already happened
            Schedule();
            return;
        }
        _tick.Stop();
        _slow.Stop();
        _petTick.Stop();
        EndPetting();
        _stop.Cancel();
        _frames.Stop();
        _swinging = null;
        ((TranslateTransform)_branch.RenderTransform).Y = 0;
        _berry.Visibility = _bug.Visibility = Visibility.Collapsed;
        _bugX = null;
        _bugCaught = false;
        HideBubble();
        // Whatever they were doing: next time they sit on the branch again.
        _riko.PlaceAt(Math.Clamp(_riko.X, FirstX, LastX), BranchY);
        double x = Math.Clamp(_friend.X, FirstX, LastX);
        if (Math.Abs(x - _riko.X) < Together) x = _riko.X > 90 ? _riko.X - Together : _riko.X + Together;
        _friend.PlaceAt(x, BranchY);
        _friend.Picture.Visibility = Visibility.Visible;
        _hiding = _wantsToHide = false;
        Place(_bush, 144, 26);
        _busy = false;
        _riko.Body.Stop();
        _friend.Body.Stop();
        if (!_leaving) return;
        _leaving = false;                            // you closed the page first: it leaves without the show
        FlewOut?.Invoke(null);
    }

    // ------------------------------------------------------------------ outside

    private void LookOutside()
    {
        DateTime now = Clock.Now;
        string season = Outside.SeasonOf(now).ToString().ToLowerInvariant();
        Show(_wood, "branch_" + season);
        Show(_trunk, "trunk_" + season);
        Show(_bush, "leaves_" + season);
        _late = _outside.Time == SkyTime.Night && now.Hour is >= 22 or < 5;
        if (!_late) _lanternOff = false;
        _lantern.Visibility = _late ? Visibility.Visible : Visibility.Collapsed;        // somebody hangs it there late at night
        Show(_lantern, _lanternOff ? "lantern_off" : "lantern_on");
        _light.Set(_outside, _late && !_lanternOff);
    }

    private readonly Canvas _decor = new() { IsHitTestVisible = false }, _shine = new() { IsHitTestVisible = false };

    /// <summary>Under the branch: little flags, or moons and lanterns.</summary>
    private void Decorate()
    {
        _decor.Children.Clear();
        _shine.Children.Clear();
        if (SpecialDay.Holiday is Holiday.Ramadan or Holiday.EidFitr or Holiday.EidAdha)
        {
            Put(_decor, "branch_moons", 28, BranchY + 4);
            Put(_shine, "fanous_red", 34, BranchY + 4);
            Put(_shine, "fanous_teal", 76, BranchY + 4);
        }
        else if (SpecialDay.Holiday == Holiday.NewYear || SpecialDay.Birthday != Birthday.None)
        {
            Put(_decor, "branch_flags", 28, BranchY + 4);
        }
    }

    private sealed class Leaf
    {
        public required Image Picture;
        public double X, Y, Phase;
    }

    private readonly List<Leaf> _leaves = new();

    private void DropLeaves(int count)
    {
        if (count > 1) RikoSounds.Play(RikoSound.Leaves);         // one leaf falls without a sound
        string season = Outside.SeasonOf(Clock.Now).ToString().ToLowerInvariant();
        for (int i = 0; i < count && _leaves.Count < 24; i++)
        {
            double x = _rng.Next(4) == 0 ? _rng.Next(160, 194) : _rng.Next(4, 62);
            var leaf = new Leaf { Picture = Put(_air, "petal_" + season, x, 6), X = x, Y = 4 + _rng.Next(8), Phase = _rng.NextDouble() * 6 };
            _leaves.Add(leaf);
        }
    }

    private void LeavesFall()
    {
        if (DateTime.UtcNow >= _nextLeaf)
        {
            Season season = Outside.SeasonOf(Clock.Now);
            _nextLeaf = DateTime.UtcNow.AddSeconds(season switch { Season.Autumn => 1.2, Season.Spring => 2.2, _ => 9 } * (0.6 + _rng.NextDouble()));
            DropLeaves(1);
        }
        for (int i = _leaves.Count - 1; i >= 0; i--)
        {
            Leaf leaf = _leaves[i];
            leaf.Phase += 0.22;
            leaf.Y += 0.75;
            leaf.X += 0.35 + Math.Sin(leaf.Phase) * 0.7;
            Place(leaf.Picture, Math.Round(leaf.X), Math.Round(leaf.Y));
            if (leaf.Y < ArtH) continue;
            _air.Children.Remove(leaf.Picture);
            _leaves.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------ their life

    private bool _snap;

    /// <summary>Called a few times a second with what the Riko on your desktop is doing.</summary>
    public void Refresh(RoomMood now)
    {
        bool night = now.Night != _now.Night;
        _now = now;
        if (night && !_busy) { _riko.Rest(); _friend.Rest(); }
    }

    private void Live()
    {
        MindTheBubble();
        if (_busy || _petted is not null) return;
        if (_leaving) { Run(FlyOut); return; }
        if (_wantsToHide) { _wantsToHide = false; if (!_rikoAway && !_asleep) { Run(HideBehindLeaves); return; } }

        // Riko works at his desk: his spot is empty, and the friend naps next to it.
        if (_snap)
        {
            _snap = false;
            _rikoAway = _now.Focusing;
            _riko.Picture.Visibility = _rikoAway ? Visibility.Hidden : Visibility.Visible;
            _asleep = _now.Asleep && !_rikoAway;
            _riko.Resting = _asleep ? "sleep" : "";
            _friend.Resting = _asleep || _rikoAway ? "sleep" : "";
            _riko.Rest();
            _friend.Rest();
        }
        if (_now.Focusing != _rikoAway) { Run(_rikoAway ? BackFromWork : OffToWork); return; }
        if (_rikoAway) return;

        // Late at night without the lantern they get sleepy too.
        Drowsiness drowsy = _lights.Update(_late && _lanternOff && !_now.Dancing, DateTime.UtcNow);
        bool sleeps = _now.Asleep || drowsy == Drowsiness.Asleep;
        if (sleeps != _asleep) { Run(sleeps ? FallAsleep : WakeUp); return; }
        if (_asleep) return;

        string rest = _now.Dancing ? "dance" : drowsy == Drowsiness.Sleepy ? "tired" : "";
        foreach (BranchBird bird in new[] { _riko, _friend })
        {
            string own = bird == _friend && rest.Length == 0 && _who.Mood.IsExhausted ? "tired" : rest;
            if (bird.Resting == own) continue;
            bird.Resting = own;
            if (!bird.IsBusy) bird.Rest();
        }
        if (_riko.IsBusy || _friend.IsBusy) return;
        DateTime now = DateTime.UtcNow;
        if (_now.Dancing)
        {
            if (now < _nextMove) return;
            _nextMove = now.AddSeconds(1.5 + _rng.NextDouble() * 2);
            string[] moves = { "dance_spin", "dance_wave", "dance_step", "dance_sway", "dance_jump" };
            (_rng.Next(2) == 0 ? _riko : _friend).Body.PlayOnce(moves[_rng.Next(moves.Length)]);
            return;
        }
        if (drowsy == Drowsiness.Sleepy)
        {
            if (now < _nextYawn) return;
            _nextYawn = now.AddSeconds(4 + _rng.NextDouble() * 4);
            (_rng.Next(2) == 0 ? _riko : _friend).Body.PlayOnce("yawn");
            return;
        }
        if (_bubble is not null) return;

        if (_late && !_lanternOff && SurprisesOn && _surprises is { } data && RareMoments.DanceIsDue(data, Clock.Now, _rng))
        {
            RareMoments.Danced(data, Clock.Now, _rng);
            _saveSurprises();
            Run(DanceUnderLantern);
            return;
        }
        if ((_who.Mood.IsBored || _who.Mood.Happiness < 45) && now >= _nextCheer) { _nextCheer = now.AddSeconds(90); Run(Cheer); return; }
        if (now >= _nextMoment)
        {
            _nextMoment = now.AddSeconds(16 + _rng.NextDouble() * 16);
            FlockMoment moment = FriendshipSteps.Pick(_who.Friendship, _last, _rng);
            _last = moment;
            Run(moment switch
            {
                FlockMoment.Berry => ShareBerry,
                FlockMoment.Chase => PlayChase,
                FlockMoment.Cuddle => Cuddle,
                FlockMoment.Swing => SwingBranch,
                FlockMoment.Bump => stop => FaceToFace("bump", FlockMoment.Bump, stop),
                _ => stop => FaceToFace("preen", FlockMoment.Preen, stop),
            });
            return;
        }
        if (now >= _nextBug && _bugX is null)
        {
            _nextBug = now.AddSeconds(150 + _rng.Next(200));
            if (_outside.Time == SkyTime.Day && !_outside.IsGray) { _bugX = 158; _bug.Visibility = Visibility.Visible; }
        }
        if (now >= _nextFriendMove) { _nextFriendMove = DateTime.MaxValue; Run(FriendMoves); return; }
        if (now >= _nextMove)
        {
            _nextMove = now.AddSeconds(9 + _rng.NextDouble() * 12);
            if (_rng.Next(3) == 0) _nextFriendMove = now;
            else Run(RikoMoves);
            return;
        }

        // Little acts, each in its own way. A sleepy friend dozes off in the middle of things.
        _riko.Body.TryIdleAct(Pace.Normal, false);
        if (_who.Personality == Personality.Sleepy && _rng.Next(140) == 0) { Run(Doze); return; }
        string? act = _who.Personality switch { Personality.Shy => "shy_hide", Personality.Clingy => "beg", Personality.Sleepy => "yawn", _ => null };
        if (act is null) _friend.Body.TryIdleAct(Pace.Normal, _who.Mood.IsBored);
        else _friend.Body.TryIdleAct(Pace.Normal, _who.Mood.IsBored, act, act);
    }

    /// <summary>One thing they do together, from start to end. Leaving the page stops it.</summary>
    private async void Run(Func<CancellationToken, Task> story)
    {
        if (_busy) return;
        _busy = true;
        CancellationToken stop = _stop.Token;
        _frames.Start();
        try
        {
            while (_riko.IsBusy || _friend.IsBusy) await Task.Delay(80, stop);        // first they finish what they are doing
            await story(stop);
        }
        catch (OperationCanceledException)
        {
            return;                                  // SetRunning put everything back in place
        }
        _busy = false;
        if (_swinging is null) _frames.Stop();
    }

    // ------------------------------------------------------------------ moving along the branch

    /// <summary>Walks if it's near and the way is free, flies otherwise.</summary>
    private async Task Go(BranchBird bird, double x, CancellationToken stop)
    {
        BranchBird other = bird == _riko ? _friend : _riko;
        bool blocked = (other.X - bird.X) * (other.X - x) < 0;
        if (Math.Abs(x - bird.X) < 1) return;
        if (blocked || Math.Abs(x - bird.X) > 32) await bird.FlyTo(x, BranchY, stop);
        else await bird.WalkTo(x, stop, hop: _rng.Next(4) == 0);
    }

    private async Task RikoMoves(CancellationToken stop)
    {
        double x = _riko.X;
        for (int i = 0; i < 12 && (Math.Abs(x - _riko.X) < 10 || Math.Abs(x - _friend.X) < Together); i++) x = _rng.Next((int)FirstX, (int)LastX);
        if (Math.Abs(x - _friend.X) < Together) return;
        await Go(_riko, x, stop);
        double wait = Math.Min(9, _timing.FollowDelay(_who.Personality).TotalSeconds);
        _nextFriendMove = DateTime.UtcNow.AddSeconds(wait);
    }

    /// <summary>Its own favorite distance: clingy sits right beside him, shy keeps a little away.</summary>
    private async Task FriendMoves(CancellationToken stop)
    {
        double far = _who.Personality switch
        {
            Personality.Clingy => Together,
            Personality.Shy => 32 + _rng.Next(16),
            _ => 20 + _rng.Next(16),
        };
        int side = _friend.X >= _riko.X ? 1 : -1;
        double x = _riko.X + side * far;
        if (x < FirstX || x > LastX) x = _riko.X - side * far;
        await Go(_friend, Math.Clamp(x, FirstX, LastX), stop);
        if (_rng.Next(2) == 0) await _friend.TurnTo(_riko.X > _friend.X, stop);
    }

    /// <summary>The friend comes to Riko and they look at each other.</summary>
    private async Task Meet(int distance, CancellationToken stop)
    {
        int side = _friend.X >= _riko.X ? 1 : -1;
        if (_riko.X + side * distance is < FirstX or > LastX) side = -side;
        await Go(_friend, _riko.X + side * distance, stop);
        await Task.WhenAll(_riko.TurnTo(side > 0, stop), _friend.TurnTo(side < 0, stop));
    }

    // ------------------------------------------------------------------ what they do together

    private void Did(FlockMoment moment)
    {
        _who.Mood.Socialized();
        _together(moment);
    }

    private async Task FaceToFace(string animation, FlockMoment moment, CancellationToken stop)
    {
        await Meet(Together, stop);
        await Task.WhenAll(_riko.Do(animation, stop), _friend.Do(animation, stop));
        Did(moment);
    }

    private async Task ShareBerry(CancellationToken stop)
    {
        await Meet(Together, stop);
        int way = _friend.X > _riko.X ? 1 : -1;
        double beak = _riko.X + way * 7 - 2, ground = BranchY - 4, up = BranchY - 17;
        _berry.Visibility = Visibility.Visible;                    // a berry falls out of the leaves
        for (double y = 4; y < ground; y += 2.4) { Place(_berry, beak, Math.Round(y)); await Task.Delay(30, stop); }
        Place(_berry, beak, ground);
        await _riko.Do("glance_up", stop);
        Task peck = _riko.Do("peck", stop);
        await Task.Delay(420, stop);
        Place(_berry, beak, up);                                   // he picks it up...
        await peck;
        if (_rng.Next(2) == 0) Say(_riko, new[] { "For you!", "Half for you. The big half.", "I saved you the good one." }[_rng.Next(3)], 2.6);
        double to = _friend.X - way * 7 - 2;
        for (int i = 1; i <= 8; i++)                               // ...and passes it over
        {
            Place(_berry, Math.Round(beak + (to - beak) * i / 8), Math.Round(up - 4 * Math.Sin(Math.PI * i / 8)));
            await Task.Delay(55, stop);
        }
        await Task.Delay(500, stop);
        _berry.Visibility = Visibility.Collapsed;
        await _friend.Do("peck", stop);
        Heart(_friend);
        await _friend.Do("giggle", stop);
        Did(FlockMoment.Berry);
    }

    private async Task PlayChase(CancellationToken stop)
    {
        await _friend.Do("beg", stop);
        bool friendLeads = _rng.Next(2) == 0;
        BranchBird first = friendLeads ? _friend : _riko, second = friendLeads ? _riko : _friend;
        double middle = (_riko.X + _friend.X) / 2, room = Math.Min(54, Math.Min(middle - 16, 184 - middle) - 6);
        var (a, b) = ChasePath.Pair(new PixelPoint((int)(first.X * U), (int)(BranchY * U)), new PixelPoint((int)(second.X * U), (int)(BranchY * U)),
                                    Math.Max(24, room) * U, 24 * U, _rng.Next(2) == 0 ? -1 : 1, 5.2);
        await Task.WhenAll(first.Chase(a, stop), second.Chase(b, stop));
        await Task.WhenAll(first.Do("giggle", stop), second.Do("click_puff", stop));
        Did(FlockMoment.Chase);
    }

    private async Task Cuddle(CancellationToken stop)
    {
        await Meet(13, stop);
        Task lean = _friend.Do("cuddle", stop);
        _riko.Resting = "pet2";
        _riko.Rest();
        Heart(_friend);
        await lean;
        await Task.Delay(1500, stop);
        _riko.Resting = "";
        _riko.Rest();
        Did(FlockMoment.Cuddle);
    }

    private async Task SwingBranch(CancellationToken stop)
    {
        await Task.WhenAll(_riko.Do("dance_jump", stop), _friend.Do("dance_jump", stop));
        _swinging = _clock.Elapsed;
        DropLeaves(8);
        RikoSounds.Play(RikoSound.Giggle);
        await Task.Delay(2600, stop);
        await Task.WhenAll(_riko.Do("giggle", stop), _friend.Do("giggle", stop));
        while (_swinging is not null) await Task.Delay(100, stop);
        Did(FlockMoment.Swing);
    }

    /// <summary>The friend is bored or a bit sad: Riko makes a show just for it.</summary>
    private async Task Cheer(CancellationToken stop)
    {
        await Meet(24, stop);
        await _riko.Do("dance_wave", stop);
        await _riko.Do("dance_spin", stop);
        await _riko.Do("click_bow", stop);
        _who.CheeredUp();
        Heart(_friend);
        await _friend.Do("giggle", stop);
        Did(FlockMoment.Cheer);
    }

    private SurpriseData? _surprises;
    private Action _saveSurprises = () => { };
    public bool SurprisesOn { get; set; } = true;

    public void Dances(SurpriseData data, Action save) => (_surprises, _saveSurprises) = (data, save);

    /// <summary>Rare, late at night: a slow dance in the light of the lantern, both the same steps.</summary>
    private async Task DanceUnderLantern(CancellationToken stop)
    {
        const double left = LanternX - 6, right = left + Together;
        await Go(_friend, right, stop);
        await Go(_riko, left, stop);
        await Task.WhenAll(_riko.TurnTo(true, stop), _friend.TurnTo(false, stop));
        await _riko.Do("click_bow", stop);
        await _friend.Do("click_bow", stop);
        foreach (string step in new[] { "dance_sway", "dance_step", "dance_sway", "dance_spin", "dance_wave", "dance_sway", "dance_spin" })
        {
            Note(_rng.Next(2) == 0 ? _riko : _friend);
            await Task.WhenAll(_riko.Do(step, stop), _friend.Do(step, stop));
        }
        Heart(_riko);
        Heart(_friend);
        await FaceToFace("preen", FlockMoment.Preen, stop);
        Say(_rng.Next(2) == 0 ? _riko : _friend, new[] { "One more?", "Only when the lantern is on.", "You were watching? Oh no." }[_rng.Next(3)], 3.5);
        await Task.Delay(2000, stop);
    }

    private void Note(BranchBird bird)
    {
        Image note = Put(_top, $"f_note{_rng.Next(2)}", Math.Round(bird.X) - 2, BranchY - 30);
        Motion.FadeIn(note, fromY: 16, seconds: 0.7);
        After(1.2, () => Motion.FadeOut(note, 0.5, () => _top.Children.Remove(note)));
    }

    private async Task Doze(CancellationToken stop)
    {
        await _friend.Do("fall_asleep", stop);
        _friend.Resting = "sleep";
        _friend.Rest();
        await Task.Delay(TimeSpan.FromSeconds(7 + _rng.NextDouble() * 6), stop);
        _friend.Resting = "";
        await _friend.Do(_rng.Next(2) == 0 ? "startled" : "wake", stop);
    }

    private async Task FallAsleep(CancellationToken stop)
    {
        _riko.Resting = _friend.Resting = "";
        // Good friends sleep close together.
        int side = _friend.X >= _riko.X ? 1 : -1, near = FriendshipSteps.Can(FlockMoment.Cuddle, _who.Friendship) ? 13 : 20;
        if (_riko.X + side * near is < FirstX or > LastX) side = -side;
        await Go(_friend, _riko.X + side * near, stop);
        await Task.WhenAll(_riko.Do("fall_asleep", stop), _friend.Do("fall_asleep", stop));
        _riko.Resting = _friend.Resting = "sleep";
        _riko.Rest();
        _friend.Rest();
        _asleep = true;
    }

    private async Task WakeUp(CancellationToken stop)
    {
        _asleep = false;
        _riko.Resting = "";
        await _riko.Do("wake", stop);
        _friend.Resting = "";
        await _friend.Do("wake", stop);
    }

    private async Task OffToWork(CancellationToken stop)
    {
        _rikoAway = true;
        _asleep = false;
        _riko.Resting = _friend.Resting = "";
        await _friend.TurnTo(_riko.X > _friend.X, stop);
        _home = _riko.X;
        await _riko.FlyTo(-14, 12, stop, land: false);
        _riko.Picture.Visibility = Visibility.Hidden;
        await _friend.Do("fall_asleep", stop);
        _friend.Resting = "sleep";
        _friend.Rest();
    }

    private double _home = 76;

    private async Task BackFromWork(CancellationToken stop)
    {
        _riko.PlaceAt(-14, 12);
        _riko.Picture.Visibility = Visibility.Visible;
        double x = Math.Abs(_home - _friend.X) >= Together ? _home : _friend.X > 90 ? _friend.X - 22 : _friend.X + 22;
        await _riko.FlyTo(Math.Clamp(x, FirstX, LastX), BranchY, stop);
        _friend.Resting = "";
        await _friend.Do("wake", stop);
        await _friend.TurnTo(_riko.X > _friend.X, stop);
        Heart(_friend);
        await Task.WhenAll(_riko.Do("dance_jump", stop), _friend.Do("dance_jump", stop));
        _rikoAway = false;
    }

    // ------------------------------------------------------------------ off to your desktop

    /// <summary>The friend flew out of the picture. Where (on the screen, in real pixels), or null if nobody was looking.</summary>
    public event Action<PixelPoint?>? FlewOut;

    private bool _leaving;

    /// <summary>"Bring to my desktop": as soon as it has finished what it is doing, it flies out of the window.</summary>
    public void SendToDesktop() => _leaving = true;

    /// <summary>Out of the window. A moment later it is back on its branch too.</summary>
    private async Task FlyOut(CancellationToken stop)
    {
        bool slept = _asleep || _rikoAway;
        _friend.Resting = "";
        if (slept) await _friend.Do("wake", stop);
        await _friend.Do("click_puff", stop);
        double home = _friend.X;
        await _friend.FlyTo(186, 4, stop, land: false);
        _friend.Picture.Visibility = Visibility.Hidden;
        Point at = PointToScreen(new Point(Width - 30, 20));
        _leaving = false;
        FlewOut?.Invoke(new PixelPoint((int)at.X, (int)at.Y));
        await Task.Delay(5000, stop);
        _friend.PlaceAt(206, 6);
        _friend.Picture.Visibility = Visibility.Visible;
        await _friend.FlyTo(home, BranchY, stop);
        if (slept) { _friend.Resting = "sleep"; _friend.Rest(); }
    }

    // ------------------------------------------------------------------ the ladybug

    private double? _bugX;
    private bool _bugCaught;                  // somebody has seen it...
    private int _bugStep;

    private void BugWalks()
    {
        if (_bugX is not { } x || _bugCaught) return;
        _bugX = x -= 0.45;
        Place(_bug, Math.Round(x), BranchY - 4);
        if (++_bugStep % 3 == 0) Show(_bug, $"ladybug{_bugStep / 3 % 2}");
        if (x < 12) { _bugX = null; _bug.Visibility = Visibility.Collapsed; return; }       // it got away!
        if (_busy || _asleep || _rikoAway || _petted is not null) return;
        foreach (BranchBird bird in new[] { _riko, _friend })
            if (Math.Abs(x + 3 - bird.X) < 13 && x > bird.X) { _bugCaught = true; Run(stop => EatBug(bird, stop)); return; }
    }

    private async Task EatBug(BranchBird bird, CancellationToken stop)
    {
        double x = _bugX ?? bird.X + 10;
        await bird.TurnTo(x > bird.X, stop);
        await bird.Do("head_tilt", stop);
        Task peck = bird.Do("peck", stop);
        await Task.Delay(400, stop);
        _bugX = null;
        _bugCaught = false;
        _bug.Visibility = Visibility.Collapsed;
        RikoSounds.Play(RikoSound.Crunch);
        await peck;
        Say(bird, new[] { "Crunchy.", "Sorry, little one.", "Hm. Tastes like red.", "What ladybug?" }[_rng.Next(4)], 2.8);
        await (bird == _riko ? _friend : _riko).Do("startled", stop);
    }

    // ------------------------------------------------------------------ you: clicks, petting

    private readonly List<DateTime> _clicks = new();
    private bool _hiding, _wantsToHide;

    private void Click(BranchBird bird)
    {
        // Five quick clicks: too much attention. It hides (or does so as soon as it can).
        if (bird == _friend && !_asleep && !_rikoAway && !_hiding)
        {
            DateTime now = DateTime.UtcNow;
            _clicks.RemoveAll(c => now - c > TimeSpan.FromSeconds(6));
            _clicks.Add(now);
            if (_clicks.Count >= 5) { _clicks.Clear(); _wantsToHide = true; }
        }
        if (_busy || _petted is not null || bird.IsMoving) return;
        _lights.Disturb(DateTime.UtcNow);
        HideBubble();
        if (_rikoAway)
        {
            Say(_friend, _rng.Next(2) == 0 ? "Shh... Riko is working. I'm keeping his spot warm." : "Zzz... five more minutes... zzz", 3.5);
            return;
        }
        if (_asleep) { bird.Body.PlayOnce("startled"); return; }
        if (bird == _friend) _who.Mood.Played();
        bird.Body.ReactToClick();
    }

    private bool _found;

    private async Task HideBehindLeaves(CancellationToken stop)
    {
        double home = _friend.X;
        await _friend.FlyTo(BushX, BranchY, stop);
        _hiding = true;
        _found = false;
        DropLeaves(3);
        for (int i = 0; i < 60 && !_found; i++)
        {
            if (i is 14 or 15 or 38 or 39) Place(_bush, 144 + (i % 2 == 0 ? 1 : 0), 26);     // the leaves giggle
            await Task.Delay(100, stop);
        }
        _hiding = false;
        Place(_bush, 144, 26);
        if (_found) Say(_friend, "You found me!", 2);
        await _friend.FlyTo(home, BranchY, stop);
        await _friend.Do("giggle", stop);
    }

    private void ClickBush()
    {
        DropLeaves(3);
        if (_hiding) _found = true;
    }

    private readonly DispatcherTimer _petTick = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly PetDetector _pet = new(7, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(0.7));
    private BranchBird? _maybe, _petted;
    private TimeSpan _petStart;

    private void WatchPetting()
    {
        if (_maybe is not { } bird) { _petTick.Stop(); return; }
        Point p = Mouse.GetPosition(_branch);
        bool inside = !_busy && !_asleep && !_rikoAway && !bird.IsMoving && bird.Contains(p.X / U, p.Y / U);
        switch (_pet.Update(_clock.Elapsed, inside, p.X, p.Y))
        {
            case PetEvent.Started:
                _petted = bird;
                _petStart = _clock.Elapsed;
                HideBubble();
                break;
            case PetEvent.Stopped or PetEvent.TooMuch:
                EndPetting();
                break;
        }
        if (_petted is not null)
        {
            string pose = (_clock.Elapsed - _petStart).TotalSeconds switch { < 1.5 => "pet", < 4 => "pet2", _ => "pet3" };
            if (bird.Resting != pose) { bird.Resting = pose; bird.Rest(); }
        }
        if (!_pet.IsWatching) { _maybe = null; _petTick.Stop(); }
    }

    private void EndPetting()
    {
        _pet.Reset();
        if (_petted is not { } bird) return;
        _petted = null;
        bird.Resting = "";
        bird.Rest();
        if (bird != _friend) return;
        _who.Mood.Petted(DateTime.Now);
        Heart(bird);
    }

    // ------------------------------------------------------------------ frames, hearts, words

    private void Frame()
    {
        _riko.Frame();
        _friend.Frame();
        if (_swinging is not { } start) return;
        double s = (_clock.Elapsed - start).TotalSeconds;
        double y = 3.4 * Math.Exp(-s / 2.2) * Math.Sin(s * 5.2);
        bool over = s > 6;
        ((TranslateTransform)_branch.RenderTransform).Y = over ? 0 : Math.Round(y) * U;
        if (!over) return;
        _swinging = null;
        if (!_busy) _frames.Stop();
    }

    private void Heart(BranchBird bird)
    {
        Image heart = Put(_top, "heart", Math.Round(bird.X) - 3, Math.Round(bird.Y) - 28);
        Motion.FadeIn(heart, fromY: 14, seconds: 0.6);
        After(1.3, () => Motion.FadeOut(heart, 0.4, () => _top.Children.Remove(heart)));
    }

    private FrameworkElement? _bubble;
    private DateTime _bubbleUntil;

    private void MindTheBubble()
    {
        if (_bubble is not null && DateTime.UtcNow > _bubbleUntil) HideBubble();
    }

    private void Say(BranchBird bird, string text, double seconds)
    {
        HideBubble();
        _bubble = SceneBubble.Show(_top, text, bird.X * U, (bird.Y - 25) * U, Width);
        _bubbleUntil = DateTime.UtcNow.AddSeconds(seconds);
    }

    private void HideBubble()
    {
        if (_bubble is not { } box) return;
        _bubble = null;
        Motion.FadeOut(box, 0.2, () => _top.Children.Remove(box));
    }
}
