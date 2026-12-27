using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>What desktop Riko is doing, so the Riko in the room does the same kind of thing.</summary>
public readonly record struct RoomMood(bool Asleep, bool Focusing, bool Dancing, bool Night);

/// <summary>
/// Riko's room on the Home page. The art is 196 x 74 small pixels, shown 4 times bigger; all positions
/// here are in small pixels. Everything stops while you don't see the page. What stands where is up to you:
/// see RikoRoom.Decorate.cs.
/// </summary>
public sealed partial class RikoRoom : Grid
{
    private const int RoomW = 196, RoomH = 74;
    private const int GlassX = 26, GlassY = 10, GlassW = OutsideView.GlassW, GlassH = OutsideView.GlassH;
    private const double FloorY = 68, WalkSpeed = 12.5, HopSpeed = 17, FlySpeed = 62;

    /// <summary>A place where Riko can be. Thing: what he uses there. Right: he looks to the right there.</summary>
    private sealed record Spot(string Name, double X, double Y, string Thing = "", bool? Right = null);

    private readonly Canvas _stage = new(), _things = new() { Width = RoomW * U, Height = RoomH * U }, _top = new();
    private readonly OutsideView _outside = new();
    private readonly Image _wall, _boards, _curtains, _pigeon, _grown, _treat, _nestFront, _bird;
    private readonly RoomLight _light;
    private readonly BirdAnimator _body;
    private readonly Random _rng = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _petTick = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly FrameTimer _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly PetDetector _pet = new(minStroke: 10, tooMuchAfter: TimeSpan.FromSeconds(20), hoverFirst: TimeSpan.FromSeconds(0.7));

    private RikoMood _mood = new();
    private HomeData _home = new();
    private GardenData _garden = new();
    private Action _save = () => { };
    private RoomMood _now;

    private double _x = 100, _y = 36;            // where the feet are
    private Spot _spot = new("perch", 100, 36, RoomCatalog.OldPerch);
    private FlightPath? _flight;
    private Spot? _flyingTo;
    private double _leavesAt;                    // the crouch before a flight
    private double? _walkTo;
    private double _walkFrom, _walkSeconds;
    private TimeSpan _moveStart;
    private Action? _onArrive;
    private readonly LightsOut _lights = new();
    private bool _sleepy, _lightsAsleep;
    private DateTime _nextYawn;
    private DateTime _nextMove = DateTime.UtcNow.AddSeconds(6);

    public RikoRoom()
    {
        Width = RoomW * U;
        Height = RoomH * U;
        Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 16, 16);

        Canvas.SetLeft(_outside, GlassX * U);
        Canvas.SetTop(_outside, GlassY * U);
        _stage.Children.Add(_outside);
        _pigeon = Put(_outside.Visitors, "pigeon_sit", 25, 19);
        _pigeon.Visibility = Visibility.Collapsed;
        _wall = Put(_stage, RoomCatalog.PlainWall, 0, 0);
        _boards = Put(_stage, RoomCatalog.PlainFloor, 0, RoomPlan.Floor);
        Image window = Put(_stage, "room_window", 0, 0);
        _curtains = Put(_stage, RoomCatalog.PlainCurtains, 0, 0);
        _curtains.IsHitTestVisible = false;
        _stage.Children.Add(_things);
        _grown = new Image { Width = PlantW * U, Height = PlantH * U, Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 1), RenderTransform = new RotateTransform() };
        RenderOptions.SetBitmapScalingMode(_grown, BitmapScalingMode.NearestNeighbor);
        _nestFront = Put(_things, "f_nest_front", 0, 0);
        _nestFront.IsHitTestVisible = false;
        _treat = Put(_things, "treat_seed", 123, 59);
        _treat.Visibility = Visibility.Collapsed;
        _bird = new Image { Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 0.5), Cursor = Cursors.Hand };
        RenderOptions.SetBitmapScalingMode(_bird, BitmapScalingMode.NearestNeighbor);
        _light = new RoomLight("room", RoomW, RoomH, _things);
        _stage.Children.Add(_light);
        _stage.Children.Add(_shine);
        Children.Add(_stage);
        Children.Add(_top);
        BuildHands();
        BuildRecords();

        _body = new BirdAnimator(_bird, name => SpecialDay.Dress(name, _now.Night), LayoutBird, Rest, _rng);
        Rest();

        _tick.Tick += (_, _) => Live();
        _outside.Looked += DrawLight;
        _petTick.Tick += (_, _) => WatchPetting();
        _frames.Tick += (_, _) => OnFrame();

        _bird.MouseLeftButtonUp += (_, _) => ClickBird();
        _bird.MouseMove += (_, _) => _petTick.Start();
        // The window: its glass is a hole in the room picture, so listen on both.
        window.MouseLeftButtonUp += (_, e) =>
        {
            Point p = e.GetPosition(_stage);
            if (p.X is > (GlassX - 6) * U and < (GlassX + GlassW + 6) * U && p.Y < (GlassY + GlassH + 6) * U) ClickWindow();
        };
        _outside.MouseLeftButtonUp += (_, _) => ClickWindow();
        _outside.Cursor = Cursors.Hand;
        Theme.Changed += DrawLight;
        RecordPlayer.Broken += () => { if (CanMove) Say("Oh no, the record is stuck. This Windows can't play it.", 4); };
        SpecialDay.Changed += Decorate;
    }

    public void Attach(RikoMood mood, HomeData home, GardenData garden, WalletData wallet, Action save)
    {
        _wallet = wallet;
        _mood = mood;
        _home = home;
        _garden = garden;
        _save = save;
        _plan = new RoomPlan(home.Room, IsYours);
        Arrange();
        Sit(SpotNamed("perch"));
        Decorate();
        _outside.Look();
    }

    /// <summary>Everything stands still while you can't see it.</summary>
    public void SetRunning(bool running)
    {
        if (running == _tick.IsEnabled) return;
        if (running)
        {
            _outside.SetRunning(true);
            NewThings();
            _seenSince = DateTime.UtcNow;
            _tick.Start();
            if (_flight is not null || _walkTo is not null || Swings) _frames.Start();
            _body.Resume();
            if (!_body.Player.IsPlayingOnce) Rest();
        }
        else
        {
            if (IsDecorating) StopDecorating();
            _records.Close();
            _tick.Stop();
            RikoSounds.Around(default);
            _surprise.Close();
            EndMoment();
            _outside.SetRunning(false);
            _petTick.Stop();
            _pet.Reset();
            EndPetting();       // the page was left in the middle of it
            _frames.Stop();
            _body.Stop();
        }
    }

    // ------------------------------------------------------------------ pictures

    private void LayoutBird()
    {
        AnimationInfo info = _body.Player.Current;
        _bird.Width = info.FrameWidth * U;
        _bird.Height = info.FrameHeight * U;
        Canvas.SetLeft(_bird, _x * U - (_body.FacingRight ? info.FrameWidth - info.AnchorX : info.AnchorX) * U);
        Canvas.SetTop(_bird, (_y - info.AnchorY) * U);
        _bird.RenderTransform = new ScaleTransform(_body.FacingRight ? -1 : 1, 1);
    }

    private void MoveBird(double x, double y)
    {
        _x = x;
        _y = y;
        LayoutBird();
    }

    // ------------------------------------------------------------------ outside, light, gifts

    private readonly Canvas _decor = new(), _table = new(), _shine = new() { IsHitTestVisible = false };     // _shine: lights, never in the dark
    private Image? _flame;
    private int _flicker;

    /// <summary>A table stands under the window today: with a cake, or with sweets.</summary>
    private bool HasTable => SpecialDay.Birthday != Birthday.None || SpecialDay.Holiday is Holiday.EidFitr or Holiday.EidAdha;

    /// <summary>You want to see what he can wear.</summary>
    public event Action? WardrobeOpened;

    /// <summary>You blew out the candle: time for confetti.</summary>
    public event Action? CandleBlown;

    private void Decorate()
    {
        _decor.Children.Clear();
        _table.Children.Clear();
        _shine.Children.Clear();
        _flame = null;
        bool birthday = SpecialDay.Birthday != Birthday.None;
        switch (SpecialDay.Holiday)
        {
            case Holiday.Ramadan or Holiday.EidFitr or Holiday.EidAdha:
                Put(_decor, "moons", 0, 0);
                foreach (var (name, x) in new[] { ("fanous_red", 6), ("fanous_teal", 92), ("fanous_red", 158) }) Put(_shine, name, x, 2);
                break;
            case Holiday.NewYear:
                Put(_decor, "flags", 0, 0);
                break;
            default:
                if (birthday) Put(_decor, "flags", 0, 0);
                break;
        }
        if (!HasTable) return;
        Put(_table, "table", 38, 55);
        if (birthday)
        {
            Clickable(Put(_table, "cake", 44, 42), ClickCake);
            if (_home.CandleOut.Date != Clock.Now.Date) _flame = Put(_shine, "flame0", 49, 38);
        }
        else
        {
            Clickable(Put(_table, "sweets", 43, 47), () => Say(new[] { "Take one! Take two!", "I only tasted three. Or four.", "The honey ones are the best." }[_rng.Next(3)], 3));
        }
    }

    private void ClickCake()
    {
        if (_flame is null) { if (CanMove) Say(new[] { "Cake for breakfast? Yes.", "Save me a slice!", "So... what did you wish for?" }[_rng.Next(3)], 3); return; }
        Image smoke = _flame;
        _flame = null;
        _home.CandleOut = Clock.Now.Date;
        _save();
        HideBubble();
        for (int i = 0; i < 6; i++) { int frame = i; After(0.16 * i, () => { Show(smoke, $"smoke{frame % 2}"); Place(smoke, 49, 38 - frame); smoke.Opacity = 1 - frame * 0.16; }); }
        After(1, () => _shine.Children.Remove(smoke));
        CandleBlown?.Invoke();
        RikoSounds.Play(RikoSound.Done);
        _mood.Played();
        After(0.3, () => { if (CanMove && !_body.Player.IsPlayingOnce) _body.PlayOnce("dance_jump"); });
        After(2, () => { if (!_now.Asleep) Say(SpecialDay.Birthday == Birthday.Rikos ? "Thank you! I wished for one more year with you." : "Yay! I won't ask what you wished for. (What was it?)", 5); });
    }

    // ------------------------------------------------------------------ Riko's life

    private bool Sitting => _flight is null && _walkTo is null;
    private bool CanMove => Sitting && !_now.Asleep && !_petting && !IsDecorating;

    /// <summary>What Riko does when nothing special is going on.</summary>
    private void Rest()
    {
        if (!Sitting) return;
        string name =
            _petting ? (_clock.Elapsed - _petStart).TotalSeconds switch { < 1.5 => "pet", < 4 => "pet2", _ => "pet3" } :
            _now.Asleep ? "sleep" :
            _now.Focusing ? "read" :
            _now.Dancing ? "dance" :
            _sleepy || _mood.IsExhausted ? "tired" :
            _body.IdleAnimation;
        _body.PlayLoop(name);
    }

    /// <summary>Called a few times a second with what desktop Riko is doing.</summary>
    public void Refresh(RoomMood now)
    {
        // Lamp off at night: he gets sleepy, then he sleeps. Music, work and petting keep him up.
        bool dark = _outside.Time == SkyTime.Night && !AnyLampOn && _moment is null && !now.Focusing && !now.Dancing && !_petting;
        Drowsiness drowsy = _lights.Update(dark, DateTime.UtcNow);
        if (drowsy == Drowsiness.Sleepy && !_sleepy) _nextYawn = DateTime.UtcNow;
        _sleepy = drowsy == Drowsiness.Sleepy;
        _lightsAsleep = drowsy == Drowsiness.Asleep;
        if (_lightsAsleep) now = now with { Asleep = true };

        if (now == _now) return;
        if (now.Asleep != _now.Asleep && (!Sitting || _body.Player.IsPlayingOnce)) return;      // first he finishes what he is doing
        bool slept = _now.Asleep, focused = _now.Focusing;
        _now = now;
        if (!Sitting || _body.Player.IsPlayingOnce) return;
        if (now.Asleep && !slept)
        {
            HideBubble();
            if (_spot.Name != "bed" && !IsDecorating && SomeSpot("bed") is { } bed) FlyTo(bed);
            else _body.PlayOnce("fall_asleep");
        }
        else if (!now.Asleep && slept)
        {
            _body.PlayOnce("wake");
            if (AnyLampOn && _outside.Time == SkyTime.Night && _rng.Next(2) == 0)
                After(1.6, () => { if (!_now.Asleep) Say(new[] { "Good morning! Wait... it's still night.", "I wasn't sleeping. I was resting my eyes.", "Five more minutes..." }[_rng.Next(3)], 3.5); });
        }
        else if (now.Focusing && !focused && _spot.Name != "perch" && !IsDecorating) FlyTo(SpotNamed("perch"));
        else Rest();
    }

    /// <summary>Four times a second: small acts, looking at your cursor, and going somewhere else now and then.</summary>
    private void Live()
    {
        MindTheBubble();
        _flicker++;
        bool looking = Window.GetWindow(this)?.IsActive == true;          // working in another window: quiet
        RikoSounds.Around(!looking ? default : new(_outside.Weather == Weather.Rain, _plan.Shown.Any(t => t.Thing.Use == RoomUse.Fire && IsOn(t.Thing.Id)), _plan.Shown.Any(t => t.Thing.Use == RoomUse.Tank)));
        if (_flame is not null) Show(_flame, $"flame{_flicker % 2}");
        Burn();
        MoveThings();
        ShowTime();
        MindTheGift();
        if (_moment is not null && (_now.Asleep || _now.Focusing)) EndMoment();
        if (!Sitting) return;
        if (!_body.Player.IsPlayingOnce) Rest();
        if (_now.Asleep || _now.Focusing || _petting || _body.Player.IsPlayingOnce) return;

        if (_now.Dancing)
        {
            if (DateTime.UtcNow < _nextMove) return;
            _nextMove = DateTime.UtcNow.AddSeconds(1.5 + _rng.NextDouble() * 2);
            string[] moves = { "dance_spin", "dance_wave", "dance_step", "dance_sway", "dance_jump" };
            _body.PlayOnce(moves[_rng.Next(moves.Length)]);
            return;
        }

        if (_sleepy)
        {
            if (DateTime.UtcNow < _nextYawn) return;
            _nextYawn = DateTime.UtcNow.AddSeconds(6 + _rng.NextDouble() * 5);
            _body.PlayOnce("yawn");
            return;
        }

        Point mouse = Mouse.GetPosition(_stage);
        if (new Rect(0, 0, Width, Height).Contains(mouse)) _body.LookAt(new PixelPoint((int)mouse.X, (int)mouse.Y), new PixelPoint((int)(_x * U), (int)(_y * U)), U);
        else _body.LookAhead();
        if (_bubble is not null || IsDecorating || _moment is not null) return;
        if (TryMoment()) return;
        if (_body.TryIdleAct(Pace.Normal, _mood.IsBored)) return;
        if (DateTime.UtcNow < _nextMove) return;
        _nextMove = DateTime.UtcNow.AddSeconds(7 + _rng.NextDouble() * 12);
        if (_y == FloorY && _rng.Next(5) < 3) WalkSomewhere();
        else FlyTo(PickSpot());
    }

    private void WalkSomewhere()
    {
        double to = Math.Clamp(_x + (_rng.Next(2) == 0 ? -1 : 1) * _rng.Next(10, 34), HasTable ? 74 : 28, 184);
        if (Math.Abs(to - _x) >= 6) WalkTo(to, null);
    }

    private void WalkTo(double x, Action? then)
    {
        _body.TurnTo(x > _x, () =>
        {
            bool hops = _rng.Next(4) == 0;
            _spot = new Spot("floor", x, FloorY);
            _walkFrom = _x;
            _walkTo = x;
            _walkSeconds = Math.Max(0.2, Math.Abs(x - _x) / (hops ? HopSpeed : WalkSpeed));
            _onArrive = then;
            _moveStart = _clock.Elapsed;
            _body.PlayLoop(hops ? "hop" : "walk");
            _frames.Start();
        });
    }

    private void FlyTo(Spot spot, Action? then = null)
    {
        HideBubble();
        StopSwing();
        _flight = new FlightPath(new PixelPoint((int)(_x * U), (int)(_y * U)), new PixelPoint((int)(spot.X * U), (int)(spot.Y * U)), FlySpeed * U);
        _flyingTo = spot;
        _onArrive = then;
        _leavesAt = _body.TakeOff(spot.X > _x);
        _moveStart = _clock.Elapsed;
        _frames.Start();
    }

    private void OnFrame()
    {
        double t = (_clock.Elapsed - _moveStart).TotalSeconds;
        if (_flight is { } flight)
        {
            t -= _leavesAt;
            if (t < 0) return;
            PixelPoint p = flight.PositionAt(t);
            MoveBird(p.X / (double)U, Math.Max(24, p.Y / (double)U));
            _body.InAir(t, (int)(_y * U), U);
            if (flight.DurationSeconds - t < 0.35) _body.PlayLoop("land");
            if (!flight.IsFinished(t)) return;
            _flight = null;
            _frames.Stop();
            Sit(_flyingTo!);
            _flyingTo = null;
            _body.PlayOnce("touchdown");
            Arrived();
        }
        else if (_walkTo is { } to)
        {
            double u = Math.Min(1, t / _walkSeconds);
            MoveBird(_walkFrom + (to - _walkFrom) * u, FloorY);
            if (u < 1) return;
            _walkTo = null;
            _frames.Stop();
            Rest();
            Arrived();
        }
        else if (Swings)
        {
            // Back and forth, bigger at first, then calm. A swing hangs from above, a horse rocks on the floor.
            Furniture thing = RoomCatalog.Find(_spot.Thing)!;
            bool horse = thing.Use == RoomUse.Horse;
            double s = (_clock.Elapsed - _swingStart).TotalSeconds;
            double angle = horse ? (3 + 6 * Math.Exp(-s / 7)) * Math.Sin(s * 3.6) * Math.Min(1, s) : (3 + 9 * Math.Exp(-s / 9)) * Math.Sin(s * 2.1) * Math.Min(1, s);
            Turning(_spot.Thing).Angle = horse ? angle : -angle;
            double r = angle * Math.PI / 180, arm = horse ? thing.Seat.Y - thing.H : thing.Seat.Y;
            MoveBird(_spot.X + Math.Sin(r) * Math.Abs(arm), _spot.Y - (1 - Math.Cos(r)) * arm);
        }
        else
        {
            _frames.Stop();
        }
    }

    private TimeSpan _swingStart;
    private bool Swings => _spot.Name is "swing" or "horse" && Sitting;

    private void Arrived()
    {
        Action? then = _onArrive;
        _onArrive = null;
        if (_spot.Name is "swing" or "horse")
        {
            if (_spot.Name == "horse") RikoSounds.Play(RikoSound.Horse);
            _swingStart = _clock.Elapsed;
            _frames.Start();
            _nextMove = DateTime.UtcNow.AddSeconds(12 + _rng.NextDouble() * 10);     // enjoys it for a while
        }
        else if (then is null) UseIt();
        then?.Invoke();
    }

    private void StopSwing()
    {
        if (_spot.Name is not ("swing" or "horse") || !_views.ContainsKey(_spot.Thing)) return;
        RotateTransform swing = Turning(_spot.Thing);
        double from = swing.Angle;
        swing.Angle = 0;
        swing.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(from, 0, TimeSpan.FromSeconds(1.2)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 }, FillBehavior = FillBehavior.Stop });
    }

    // ------------------------------------------------------------------ you: clicks, petting, treats

    private readonly List<DateTime> _clicks = new(), _windowClicks = new();
    private bool _petting;
    private TimeSpan _petStart;

    private static bool Often(List<DateTime> clicks, int times, double seconds)
    {
        DateTime now = DateTime.UtcNow;
        clicks.RemoveAll(c => now - c > TimeSpan.FromSeconds(seconds));
        clicks.Add(now);
        if (clicks.Count < times) return false;
        clicks.Clear();
        return true;
    }

    private void ClickBird()
    {
        if (!Sitting || _petting) return;
        _mood.Played();
        HideBubble();
        _lights.Disturb(DateTime.UtcNow);
        if (_now.Asleep) { _body.PlayOnce("startled"); return; }
        if (Often(_clicks, 10, 9))
        {
            _body.PlayOnce("dizzy");
            Say("Whoa... everything is spinning...", 3);
            return;
        }
        _body.ReactToClick();
    }

    private void WatchPetting()
    {
        Point p = Mouse.GetPosition(_stage);
        bool inside = Sitting && !_now.Asleep && new Rect((_x - 9) * U, (_y - 22) * U, 18 * U, 22 * U).Contains(p);
        switch (_pet.Update(_clock.Elapsed, inside, p.X, p.Y))
        {
            case PetEvent.Started:
                _petting = true;
                _petStart = _clock.Elapsed;
                HideBubble();
                Rest();
                break;
            case PetEvent.Stopped or PetEvent.TooMuch:
                EndPetting();
                Rest();
                break;
        }
        if (!_pet.IsWatching) _petTick.Stop();
    }

    private void EndPetting()
    {
        if (!_petting) return;
        _petting = false;
        _mood.Petted(DateTime.Now);
        NewThings();
    }

    private void ClickWindow()
    {
        if (_starFlies) { Wish(); return; }
        RikoSounds.Play(RikoSound.Piece);              // knock knock
        if (Often(_windowClicks, 3, 5) && _pigeon.Visibility != Visibility.Visible)
        {
            // Knock knock knock: somebody comes to look.
            _pigeon.Visibility = Visibility.Visible;
            Motion.FadeIn(_pigeon, 14, 0.4);
            After(1, () => { if (CanMove) Say("Oh! Hello, pigeon.", 3); });
            After(7, () => _pigeon.Visibility = Visibility.Collapsed);
            return;
        }
        if (CanMove && !_now.Focusing && _spot.Name != "sill") FlyTo(Sill);
    }

    private void ClickBowl()
    {
        if (_treat.Visibility == Visibility.Visible) return;       // one is waiting already
        if (_now.Asleep) { Say("Zzz... later... zzz", 3); return; }
        _lights.Disturb(DateTime.UtcNow);
        if (_home.GiveTreat(DateTime.Now, _rng) is not { } treat)
        {
            Say(_rng.Next(2) == 0 ? "I'm full! Thank you." : "No more room in my belly. Tomorrow!", 3.5);
            return;
        }
        _save();
        HideBubble();
        Show(_treat, "treat_" + treat);
        PlaceTreat();
        _treat.Visibility = Visibility.Visible;
        _treat.RenderTransform = new TranslateTransform();
        _treat.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(-60, 0, TimeSpan.FromSeconds(0.5)) { EasingFunction = new BounceEase { Bounces = 2, Bounciness = 3 } });
        RikoSounds.Play(RikoSound.Bowl);
        After(0.6, GoEat);
    }

    private bool TreatWaits => _treat.Visibility == Visibility.Visible;

    private void GoEat()
    {
        if (!TreatWaits || IsDecorating) return;               // after decorating he comes back for it
        if (!Sitting || _petting || _body.Player.IsPlayingOnce) { After(0.6, GoEat); return; }
        Spot bowl = SpotNamed("bowl");
        if (Math.Abs(_x - bowl.X) < 1 && _y == FloorY) Eat();
        else if (_y == FloorY && Math.Abs(_x - bowl.X) < 40) WalkTo(bowl.X, Eat);
        else FlyTo(bowl, Eat);
    }

    private void Eat()
    {
        bool right = SpotNamed("bowl").Right == true;
        void Bite()
        {
            if (!TreatWaits || IsDecorating) return;
            if (_body.Player.IsPlayingOnce) { After(0.2, Bite); return; }      // still landing or turning
            if (_body.FacingRight != right) { _body.TurnTo(right, () => After(0.05, Bite)); return; }
            _body.PlayOnce("peck");
            After(1.1, () =>
            {
                _treat.Visibility = Visibility.Collapsed;
                _mood.Ate();
                RikoSounds.Play(RikoSound.Crunch);
                After(0.5, () => RikoSounds.Play(RikoSound.Trill));
                if (_home.TreatsLeft(DateTime.Now) == 0) After(1.2, () => Say("Mmm. That was the last one for me today!", 3.5));
                else if (_rng.Next(2) == 0) After(1.2, () => Say(new[] { "Yum!", "Crunchy!", "My favorite!", "Mmm, thank you!" }[_rng.Next(4)], 2.5));
            });
        }
        _nextMove = DateTime.UtcNow.AddSeconds(8);
        Bite();
    }

    // ------------------------------------------------------------------ talking

    private FrameworkElement? _bubble;
    private DateTime _bubbleUntil;
    private string? _waiting;            // a story for the next calm moment
    private DateTime _waitingUntil;

    /// <summary>The window just opened: a gift to say thank you for, or a little story.</summary>
    public void Welcome()
    {
        _waiting = SpecialDay.Greeting(_home, inRoom: true);
        if (_waiting is null && _garden.Plants is [{ Gift: true }] && _home.Greet("first-plant")) _waiting = "I got you a little plant! It's in my room. Focus with me and we grow more.";
        if (_waiting is null) foreach (RoomGift gift in Enum.GetValues<RoomGift>())
        {
            if (!RoomGifts.Has(gift, _mood.Bond) || _home.Thanked.Contains(gift.ToString())) continue;
            _home.Thanked.Add(gift.ToString());
            _waiting = RoomGifts.Thanks(gift);
            break;
        }
        if (_waiting is null && _giftShown is not null) _waiting = GiftWords();
        if (_waiting is null && SpecialDay.Name.Length > 0 && _rng.Next(4) == 0) _waiting = Hello.For(SpecialDay.Name, Clock.Now, _rng);
        _waiting ??= _home.NextStory(_rng);
        _waitingUntil = DateTime.UtcNow.AddSeconds(25);
        _nextMove = DateTime.UtcNow.AddSeconds(9);
        _save();
        After(1.4, () => { if (_waiting is not null) MindTheBubble(); });
    }

    private void MindTheBubble()
    {
        bool calm = Sitting && !_now.Asleep && !_now.Dancing && !_petting;
        if (_bubble is not null && (DateTime.UtcNow > _bubbleUntil || !calm)) HideBubble();
        if (_waiting is null || _bubble is not null || !calm || _now.Focusing || _body.Player.IsPlayingOnce) return;
        if (DateTime.UtcNow < _waitingUntil) Say(_waiting, 6.5);
        _waiting = null;
    }

    /// <param name="above">Leaves room for something on his head.</param>
    private void Say(string text, double seconds, int above = 0)
    {
        HideBubble();
        _bubble = SceneBubble.Show(_top, text, _x * U, (_y - 25 - above) * U, Width);
        _bubbleUntil = DateTime.UtcNow.AddSeconds(seconds);
    }

    private void HideBubble()
    {
        if (_bubble is not { } box) return;
        _bubble = null;
        Motion.FadeOut(box, 0.2, () => _top.Children.Remove(box));
    }
}
