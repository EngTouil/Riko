using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>What desktop Riko is doing, so the Riko in the room does the same kind of thing.</summary>
public readonly record struct RoomMood(bool Asleep, bool Focusing, bool Dancing, bool Night);

/// <summary>
/// Riko's room on the Home page. The art is 196 x 74 small pixels, shown 4 times bigger; all positions
/// here are in small pixels. Everything stops while you don't see the page.
/// </summary>
public sealed class RikoRoom : Grid
{
    private const int U = 4, RoomW = 196, RoomH = 74;
    private const int GlassX = 26, GlassY = 10, GlassW = 40, GlassH = 27;
    private const double FloorY = 68, WalkSpeed = 12.5, HopSpeed = 17, FlySpeed = 62;

    private sealed record Spot(string Name, double X, double Y, RoomGift? Needs = null);

    private static readonly Spot[] Spots =
    {
        new("perch", 100, 36), new("sill", 38, 40), new("shelf", 177, 31), new("floor", 60, FloorY), new("floor", 150, FloorY),
        new("cushion", 179, 64, RoomGift.Cushion), new("swing", 125, 29, RoomGift.Swing), new("mirror", 90, FloorY, RoomGift.Mirror),
    };
    private static readonly Spot BowlSpot = new("bowl", 141, FloorY);

    private readonly Canvas _stage = new(), _glass = new(), _top = new();
    private readonly Image _sky, _sun, _hills, _cloud1, _cloud2, _falling, _pigeon, _lamp, _plant, _bowl, _treat, _cushion, _swing, _mirror, _bird, _glow;
    private readonly System.Windows.Shapes.Rectangle _dark = new() { IsHitTestVisible = false };
    private readonly BirdAnimator _body;
    private readonly Random _rng = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _weatherTick = new() { Interval = TimeSpan.FromMilliseconds(130) };
    private readonly DispatcherTimer _petTick = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly FrameTimer _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly PetDetector _pet = new(minStroke: 10, tooMuchAfter: TimeSpan.FromSeconds(20), hoverFirst: TimeSpan.FromSeconds(0.7));

    private RikoMood _mood = new();
    private HomeData _home = new();
    private Action _save = () => { };
    private RoomMood _now;

    private double _x = 100, _y = 36;            // where the feet are
    private Spot _spot = Spots[0];
    private FlightPath? _flight;
    private Spot? _flyingTo;
    private double _leavesAt;                    // the crouch before a flight
    private double? _walkTo;
    private double _walkFrom, _walkSeconds;
    private TimeSpan _moveStart;
    private Action? _onArrive;
    private DateTime _nextMove = DateTime.UtcNow.AddSeconds(6);

    public RikoRoom()
    {
        Width = RoomW * U;
        Height = RoomH * U;
        Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 16, 16);

        _glass.Width = GlassW * U;
        _glass.Height = GlassH * U;
        _glass.ClipToBounds = true;
        Canvas.SetLeft(_glass, GlassX * U);
        Canvas.SetTop(_glass, GlassY * U);
        _stage.Children.Add(_glass);
        _sky = Put(_glass, "sky_day", 0, 0);
        _sun = Put(_glass, "sun", 28, 2);
        _cloud1 = Put(_glass, "cloud", 3, 3);
        _cloud2 = Put(_glass, "cloud", 24, 9);
        _hills = Put(_glass, "hills_spring", 0, 0);
        _pigeon = Put(_glass, "pigeon_sit", 25, 19);
        _pigeon.Visibility = Visibility.Collapsed;
        _falling = Put(_glass, "rain0", 0, 0);
        Image room = Put(_stage, "room", 0, 0);
        _mirror = Put(_stage, "mirror", 68, 41);
        _plant = Put(_stage, "plant", 3, 46);
        Put(_stage, "perch", 86, 36);
        _lamp = Put(_stage, "lamp_off", 138, 13);
        _swing = Put(_stage, "swing", 116, 0);
        _cushion = Put(_stage, "cushion", 170, 62);
        _bowl = Put(_stage, "bowl", 120, 62);
        _treat = Put(_stage, "treat_seed", 123, 59);
        _treat.Visibility = Visibility.Collapsed;
        _bird = new Image { Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 0.5), Cursor = Cursors.Hand };
        RenderOptions.SetBitmapScalingMode(_bird, BitmapScalingMode.NearestNeighbor);
        _stage.Children.Add(_bird);
        _dark.Width = Width;
        _dark.Height = Height;
        _stage.Children.Add(_dark);
        _glow = Put(_stage, "glow", 106, 0);
        _glow.IsHitTestVisible = false;
        Children.Add(_stage);
        Children.Add(_top);

        _swing.RenderTransformOrigin = new Point(0.5, 0);
        _swing.RenderTransform = new RotateTransform();
        _plant.RenderTransformOrigin = new Point(0.5, 1);
        _plant.RenderTransform = new RotateTransform();

        _body = new BirdAnimator(_bird, name => _now.Night && SpriteAssets.Manifest.Animations.ContainsKey(name + "_night") ? name + "_night" : name,
                                 LayoutBird, Rest, _rng);
        Rest();

        _tick.Tick += (_, _) => Live();
        _weatherTick.Tick += (_, _) => MoveWeather();
        _petTick.Tick += (_, _) => WatchPetting();
        _frames.Tick += (_, _) => OnFrame();

        _bird.MouseLeftButtonUp += (_, _) => ClickBird();
        _bird.MouseMove += (_, _) => _petTick.Start();
        Clickable(_plant, ClickPlant);
        Clickable(_lamp, ClickLamp);
        Clickable(_bowl, ClickBowl);
        _bowl.ToolTip = "Give Riko a treat";
        Clickable(_swing, () => { if (CanMove) FlyTo(SpotNamed("swing")); });
        Clickable(_cushion, () => { if (CanMove) FlyTo(SpotNamed("cushion")); });
        Clickable(_mirror, () => { if (CanMove) FlyTo(SpotNamed("mirror")); });
        // The window: its glass is a hole in the room picture, so listen on both.
        room.MouseLeftButtonUp += (_, e) =>
        {
            Point p = e.GetPosition(_stage);
            if (p.X is > (GlassX - 6) * U and < (GlassX + GlassW + 6) * U && p.Y < (GlassY + GlassH + 6) * U) ClickWindow();
        };
        _glass.MouseLeftButtonUp += (_, _) => ClickWindow();
        _glass.Cursor = Cursors.Hand;
        Theme.Changed += DrawLight;
    }

    public void Attach(RikoMood mood, HomeData home, Action save)
    {
        _mood = mood;
        _home = home;
        _save = save;
        ShowGifts();
        LookOutside();
    }

    /// <summary>Everything stands still while you can't see it.</summary>
    public void SetRunning(bool running)
    {
        if (running == _tick.IsEnabled) return;
        if (running)
        {
            LookOutside();
            ShowGifts();
            _tick.Start();
            _weatherTick.Start();
            if (_flight is not null || _walkTo is not null || _spot.Name == "swing") _frames.Start();
            _body.Player.Resume();
            if (!_body.Player.IsPlayingOnce) Rest();
        }
        else
        {
            _tick.Stop();
            _weatherTick.Stop();
            _petTick.Stop();
            _pet.Reset();
            EndPetting();       // the page was left in the middle of it
            _frames.Stop();
            _body.Stop();
        }
    }

    // ------------------------------------------------------------------ pictures

    private static Image Put(Canvas on, string name, double x, double y)
    {
        var image = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        Show(image, name);
        Place(image, x, y);
        on.Children.Add(image);
        return image;
    }

    private static void Show(Image image, string name)
    {
        if (image.Tag as string == name) return;
        image.Tag = name;
        BitmapSource picture = SpriteAssets.Picture(name + ".png");
        image.Source = picture;
        image.Width = picture.PixelWidth * U;
        image.Height = picture.PixelHeight * U;
    }

    private static void Place(UIElement image, double x, double y)
    {
        Canvas.SetLeft(image, Math.Round(x) * U);
        Canvas.SetTop(image, Math.Round(y) * U);
    }

    private static void Clickable(Image image, Action click)
    {
        image.Cursor = Cursors.Hand;
        image.MouseLeftButtonUp += (_, _) => click();
    }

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

    private DateTime _nextLookOutside;
    private Weather _weather;
    private SkyTime _sky24;
    private bool? _lampByHand;      // you switched it; otherwise it comes on by itself in the evening
    private double _cloudX;
    private int _frame;

    private bool LampOn => _lampByHand ?? _sky24 is SkyTime.Night or SkyTime.Sunset;

    private void LookOutside()
    {
        DateTime now = DateTime.Now;
        _nextLookOutside = DateTime.UtcNow.AddSeconds(30);
        _weather = Outside.WeatherAt(now);
        _sky24 = Outside.TimeOf(now);
        bool night = _sky24 == SkyTime.Night, gray = _weather is Weather.Rain or Weather.Snow;
        Show(_sky, gray ? (night ? "sky_graynight" : "sky_gray") : _sky24 switch
        {
            SkyTime.Dawn => "sky_dawn",
            SkyTime.Sunset => "sky_sunset",
            SkyTime.Night => "sky_night",
            _ => "sky_day",
        });
        Show(_hills, "hills_" + Outside.SeasonOf(now).ToString().ToLowerInvariant());
        Show(_sun, night ? "moon" : "sun");
        Place(_sun, night ? 28 : 28, _sky24 switch { SkyTime.Dawn => 11, SkyTime.Sunset => 12, _ => 2 });
        _sun.Visibility = gray ? Visibility.Collapsed : Visibility.Visible;
        string cloud = gray ? "cloud_dark" : "cloud";
        Show(_cloud1, cloud);
        Show(_cloud2, cloud);
        _cloud1.Opacity = _cloud2.Opacity = night ? 0.35 : 1;
        _cloud1.Visibility = _weather == Weather.Clear && night ? Visibility.Collapsed : Visibility.Visible;
        _cloud2.Visibility = _weather == Weather.Clear ? Visibility.Collapsed : Visibility.Visible;
        _falling.Visibility = gray ? Visibility.Visible : Visibility.Collapsed;
        DrawLight();
    }

    private void MoveWeather()
    {
        _frame++;
        _cloudX = (_cloudX + 0.12) % 58;
        Place(_cloud1, (3 + _cloudX + 17) % 58 - 17, 3);
        Place(_cloud2, (24 + _cloudX * 0.999 + 17) % 58 - 17, 9);
        if (_weather == Weather.Rain) Show(_falling, $"rain{_frame % 4}");
        else if (_weather == Weather.Snow && _frame % 2 == 0) Show(_falling, $"snow{_frame / 2 % 8}");
    }

    private void DrawLight()
    {
        bool night = _sky24 == SkyTime.Night, low = _sky24 is SkyTime.Dawn or SkyTime.Sunset;
        double dark = night ? (LampOn ? 0.24 : 0.46) : low ? 0.12 : _weather is Weather.Rain or Weather.Snow ? 0.08 : 0;
        if (Theme.IsDark) dark = Math.Max(dark, 0.14);
        _dark.Fill = new SolidColorBrush(low ? Color.FromRgb(0x5A, 0x2E, 0x4C) : Color.FromRgb(0x14, 0x16, 0x38));
        _dark.Opacity = dark;
        Show(_lamp, LampOn ? "lamp_on" : "lamp_off");
        _glow.Visibility = LampOn ? Visibility.Visible : Visibility.Collapsed;
        _glow.Opacity = night ? 1 : 0.6;
    }

    private void ShowGifts()
    {
        _cushion.Visibility = Has(RoomGift.Cushion);
        _swing.Visibility = Has(RoomGift.Swing);
        _mirror.Visibility = Has(RoomGift.Mirror);
        Visibility Has(RoomGift gift) => RoomGifts.Has(gift, _mood.Bond) ? Visibility.Visible : Visibility.Collapsed;
    }

    // ------------------------------------------------------------------ Riko's life

    private bool Sitting => _flight is null && _walkTo is null;
    private bool CanMove => Sitting && !_now.Asleep && !_petting;
    private static Spot SpotNamed(string name) => Array.Find(Spots, s => s.Name == name)!;

    /// <summary>What Riko does when nothing special is going on.</summary>
    private void Rest()
    {
        if (!Sitting) return;
        string name =
            _petting ? (_clock.Elapsed - _petStart).TotalSeconds switch { < 1.5 => "pet", < 4 => "pet2", _ => "pet3" } :
            _now.Asleep ? "sleep" :
            _now.Focusing ? "read" :
            _now.Dancing ? "dance" :
            _mood.IsExhausted ? "tired" :
            _body.IdleAnimation;
        _body.Play(_now.Night && SpriteAssets.Manifest.Animations.ContainsKey(name + "_night") ? name + "_night" : name);
    }

    /// <summary>Called a few times a second with what desktop Riko is doing.</summary>
    public void Refresh(RoomMood now)
    {
        if (now == _now) return;
        bool slept = _now.Asleep, focused = _now.Focusing;
        _now = now;
        if (!Sitting || _body.Player.IsPlayingOnce) return;
        if (now.Asleep && !slept)
        {
            HideBubble();
            Spot bed = SpotNamed("cushion");
            if (RoomGifts.Has(RoomGift.Cushion, _mood.Bond) && _spot != bed) FlyTo(bed);
            else _body.PlayOnce("fall_asleep");
        }
        else if (!now.Asleep && slept) _body.PlayOnce("wake");
        else if (now.Focusing && !focused && _spot.Name != "perch") FlyTo(SpotNamed("perch"));
        else Rest();
    }

    /// <summary>Four times a second: small acts, looking at your cursor, and going somewhere else now and then.</summary>
    private void Live()
    {
        if (DateTime.UtcNow >= _nextLookOutside) LookOutside();
        MindTheBubble();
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

        Point mouse = Mouse.GetPosition(_stage);
        if (new Rect(0, 0, Width, Height).Contains(mouse)) _body.LookAt(new PixelPoint((int)mouse.X, (int)mouse.Y), new PixelPoint((int)(_x * U), (int)(_y * U)), U);
        else _body.LookAhead();
        if (_bubble is not null) return;
        if (_body.TryIdleAct(Pace.Normal, _mood.IsBored)) return;
        if (DateTime.UtcNow < _nextMove) return;
        _nextMove = DateTime.UtcNow.AddSeconds(7 + _rng.NextDouble() * 12);
        if (_y == FloorY && _rng.Next(5) < 3) WalkSomewhere();
        else FlyTo(PickSpot());
    }

    private Spot PickSpot()
    {
        var open = new List<Spot>();
        foreach (Spot s in Spots)
            if (s != _spot && Math.Abs(s.X - _x) > 8 && (s.Needs is not { } gift || RoomGifts.Has(gift, _mood.Bond))) open.Add(s);
        return open[_rng.Next(open.Count)];
    }

    private void WalkSomewhere()
    {
        double to = Math.Clamp(_x + (_rng.Next(2) == 0 ? -1 : 1) * _rng.Next(10, 34), 28, 184);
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
            _spot = _flyingTo!;
            _flight = null;
            _flyingTo = null;
            _frames.Stop();
            MoveBird(_spot.X, _spot.Y);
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
        else if (_spot.Name == "swing")
        {
            // Back and forth, bigger at first, then calm.
            double s = (_clock.Elapsed - _swingStart).TotalSeconds;
            double angle = (3 + 9 * Math.Exp(-s / 9)) * Math.Sin(s * 2.1) * Math.Min(1, s);
            ((RotateTransform)_swing.RenderTransform).Angle = -angle;
            double r = angle * Math.PI / 180;
            MoveBird(_spot.X + Math.Sin(r) * 29, _spot.Y - (1 - Math.Cos(r)) * 29);
        }
        else
        {
            _frames.Stop();
        }
    }

    private TimeSpan _swingStart;

    private void Arrived()
    {
        Action? then = _onArrive;
        _onArrive = null;
        if (_spot.Name == "swing")
        {
            _swingStart = _clock.Elapsed;
            _frames.Start();
            _nextMove = DateTime.UtcNow.AddSeconds(12 + _rng.NextDouble() * 10);     // enjoys it for a while
        }
        else if (_spot.Name == "mirror" && then is null)
        {
            _body.TurnTo(false);
            After(1.6, () => { if (_spot.Name == "mirror" && CanMove && !_body.Player.IsPlayingOnce) _body.PlayOnce(_rng.Next(2) == 0 ? "click_puff" : "giggle"); });
        }
        then?.Invoke();
    }

    private void StopSwing()
    {
        if (_spot.Name == "swing") _swing.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, null);
        if (_swing.RenderTransform is RotateTransform { Angle: not 0 } swing)
        {
            var calm = new DoubleAnimation(0, TimeSpan.FromSeconds(1.2)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 }, FillBehavior = FillBehavior.Stop };
            calm.Completed += (_, _) => { if (_spot.Name != "swing" || _flight is not null) swing.Angle = 0; };
            swing.BeginAnimation(RotateTransform.AngleProperty, calm);
        }
    }

    private static void After(double seconds, Action what)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => { timer.Stop(); what(); };
        timer.Start();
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
        if (_now.Asleep) { _body.PlayOnce("startled"); return; }
        if (Often(_clicks, 10, 9))
        {
            _body.PlayOnce("dizzy");
            Say("Whoa... everything is spinning...", 3);
            return;
        }
        _body.ReactToClick();
        RikoSounds.Play(RikoSound.Giggle);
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
        ShowGifts();
    }

    private void ClickPlant()
    {
        var wiggle = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        double[] angles = { 7, -6, 4, -3, 1, 0 };
        for (int i = 0; i < angles.Length; i++) wiggle.KeyFrames.Add(new EasingDoubleKeyFrame(angles[i], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.11 * (i + 1)))));
        _plant.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, wiggle);
        RikoSounds.Play(RikoSound.Tick);
    }

    private void ClickLamp()
    {
        _lampByHand = !LampOn;
        RikoSounds.Play(RikoSound.Tick);
        DrawLight();
    }

    private void ClickWindow()
    {
        if (Often(_windowClicks, 3, 5) && _pigeon.Visibility != Visibility.Visible)
        {
            // Knock knock knock: somebody comes to look.
            _pigeon.Visibility = Visibility.Visible;
            Motion.FadeIn(_pigeon, 14, 0.4);
            After(1, () => { if (CanMove) Say("Oh! Hello, pigeon.", 3); });
            After(7, () => _pigeon.Visibility = Visibility.Collapsed);
            return;
        }
        if (CanMove && !_now.Focusing && _spot.Name != "sill") FlyTo(SpotNamed("sill"));
    }

    private void ClickBowl()
    {
        if (_treat.Visibility == Visibility.Visible) return;       // one is waiting already
        if (_now.Asleep) { Say("Zzz... later... zzz", 3); return; }
        if (_home.GiveTreat(DateTime.Now, _rng) is not { } treat)
        {
            Say(_rng.Next(2) == 0 ? "I'm full! Thank you." : "No more room in my belly. Tomorrow!", 3.5);
            return;
        }
        _save();
        HideBubble();
        Show(_treat, "treat_" + treat);
        Place(_treat, 123, 59);
        _treat.Visibility = Visibility.Visible;
        _treat.RenderTransform = new TranslateTransform();
        _treat.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(-60, 0, TimeSpan.FromSeconds(0.5)) { EasingFunction = new BounceEase { Bounces = 2, Bounciness = 3 } });
        RikoSounds.Play(RikoSound.Pop);
        After(0.6, GoEat);
    }

    private void GoEat()
    {
        if (!Sitting || _petting || _body.Player.IsPlayingOnce) { After(0.6, GoEat); return; }
        if (Math.Abs(_x - BowlSpot.X) < 1 && _y == FloorY) Eat();
        else if (_y == FloorY && Math.Abs(_x - BowlSpot.X) < 40) WalkTo(BowlSpot.X, Eat);
        else FlyTo(BowlSpot, Eat);
    }

    private void Eat()
    {
        void Bite()
        {
            if (_body.Player.IsPlayingOnce) { After(0.2, Bite); return; }      // still landing or turning
            if (_body.FacingRight) { _body.TurnTo(false, () => After(0.05, Bite)); return; }
            _body.PlayOnce("peck");
            After(1.1, () =>
            {
                _treat.Visibility = Visibility.Collapsed;
                _mood.Ate();
                RikoSounds.Play(RikoSound.HappyTrill);
                if (_home.TreatsLeft(DateTime.Now) == 0) After(1.2, () => Say("Mmm. That was the last one for me today!", 3.5));
                else if (_rng.Next(2) == 0) After(1.2, () => Say(new[] { "Yum!", "Crunchy!", "My favorite!", "Mmm, thank you!" }[_rng.Next(4)], 2.5));
            });
        }
        _nextMove = DateTime.UtcNow.AddSeconds(8);
        Bite();
    }

    // ------------------------------------------------------------------ talking

    private Border? _bubble;
    private DateTime _bubbleUntil;
    private string? _waiting;            // a story for the next calm moment
    private DateTime _waitingUntil;

    /// <summary>The window just opened: a gift to say thank you for, or a little story.</summary>
    public void Welcome()
    {
        _waiting = null;
        foreach (RoomGift gift in Enum.GetValues<RoomGift>())
        {
            if (!RoomGifts.Has(gift, _mood.Bond) || _home.Thanked.Contains(gift.ToString())) continue;
            _home.Thanked.Add(gift.ToString());
            _waiting = RoomGifts.Thanks(gift);
            break;
        }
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

    private void Say(string text, double seconds)
    {
        HideBubble();
        var words = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 210, FontSize = 13, TextAlignment = TextAlignment.Center };
        words.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        var box = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 7, 12, 8), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Child = words, IsHitTestVisible = false };
        box.SetResourceReference(Border.BackgroundProperty, "Card");
        box.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        _top.Children.Add(box);
        box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = box.DesiredSize.Width, high = box.DesiredSize.Height;
        double top = (_y - 25) * U - high;
        bool beside = top < 6;                       // no room above: next to his head
        Canvas.SetLeft(box, Math.Clamp(beside ? (_x < RoomW / 2.0 ? _x * U + 46 : _x * U - 46 - w) : _x * U - w / 2, 8, Width - w - 8));
        Canvas.SetTop(box, beside ? Math.Max(8, (_y - 22) * U) : top);
        _bubble = box;
        _bubbleUntil = DateTime.UtcNow.AddSeconds(seconds);
        Motion.FadeIn(box, 6, 0.25);
    }

    private void HideBubble()
    {
        if (_bubble is not { } box) return;
        _bubble = null;
        Motion.FadeOut(box, 0.2, () => _top.Children.Remove(box));
    }
}
