using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>What stands in the room, what it does, and you moving it around.</summary>
public sealed partial class RikoRoom
{
    private RoomPlan _plan = new(new RoomLayout(), thing => thing.Sold is null && thing.Gift is null && thing.Id is not (RoomCatalog.Garden or RoomCatalog.LetterBox));
    private WalletData _wallet = new();
    private readonly Dictionary<string, FrameworkElement> _views = new();
    private readonly Dictionary<string, bool> _switched = new();          // lamps you switched; the others come on in the evening
    private WriteableBitmap? _hands;
    private int _minute = -1;

    /// <summary>The room, or what is in the box, changed.</summary>
    public event Action? Rearranged;

    public RoomPlan Plan => _plan;

    /// <summary>His from the start, a gift he already got, or bought.</summary>
    public bool IsYours(Furniture thing) =>
        thing.Id == RoomCatalog.Garden ? _garden.Latest is not null :
        thing.Id == RoomCatalog.LetterBox ? _home.Surprises.Letters.Count > 0 :
        thing.Gift is { } gift ? RoomGifts.Has(gift, _mood.Bond) :
        thing.Sold is null || _wallet.Owned.Contains(thing.Id);

    /// <summary>Something new since the last look: a gift, a plant, or something you bought.</summary>
    private void NewThings()
    {
        if (_plan.MeetNewThings()) _save();
        Arrange();
    }

    // ------------------------------------------------------------------ pictures

    /// <summary>Everything in its place, from behind to in front.</summary>
    private void Arrange()
    {
        Show(_wall, _plan.Wall.Picture);
        Show(_boards, _plan.Boards.Picture);
        Show(_curtains, _plan.Curtains.Picture);
        Show((Image)View(RoomCatalog.Find(RoomCatalog.Bowl)!), _plan.Bowl.Picture);
        if (RecordPlayer.IsPlaying && _plan.Where("f_player") is null) RecordPlayer.Stop();
        if (_garden.Latest is { } latest) _grown.Source = Plant(latest.Kind, latest.Size);
        _things.Children.Clear();
        _things.Children.Add(_decor);
        foreach (var (place, thing) in _plan.Shown)
        {
            FrameworkElement view = View(thing);
            Place(view, place.X, place.Y);
            _things.Children.Add(view);
        }
        _things.Children.Add(_table);                 // for a day it stands in front, so you can reach the cake
        PlaceGift();
        _things.Children.Add(_treat);
        _things.Children.Add(_bird);
        _things.Children.Add(_nestFront);
        PlaceTreat();
        if (_spot.Thing.Length > 0 && Sitting && !IsDecorating && (Spots().FirstOrDefault(s => s.Name == _spot.Name && s.Thing == _spot.Thing) is not { } now || now != _spot))
            Sit(SpotNamed("perch"));          // what he sat on is gone
        ShowNest();
        DrawLight();
    }

    private void PlaceTreat()
    {
        PlacedThing bowl = _plan.Where(RoomCatalog.Bowl)!;
        Place(_treat, bowl.X + 3, bowl.Y - 3);
    }

    /// <summary>The front edge of the nest, or of the bird bath, hides his feet while he is in it.</summary>
    private void ShowNest()
    {
        PlacedThing? around = Sitting && _spot.Thing is "f_nest" or "f_bath" ? _plan.Where(_spot.Thing) : null;
        _nestFront.Visibility = around is null ? Visibility.Hidden : Visibility.Visible;
        if (around is null) return;
        Show(_nestFront, around.Id + "_front");
        Place(_nestFront, around.X, around.Y);
    }

    public static string LampPicture(Furniture lamp, bool on) => lamp.Picture + (!on ? "_off" : IsAlive(lamp) ? "_on0" : "_on");

    /// <summary>A light that moves: three pictures.</summary>
    private static bool IsAlive(Furniture lamp) => lamp.Use is RoomUse.Fire or RoomUse.Tv;

    /// <summary>The first picture of a thing, also for the shop and the box.</summary>
    public static string PictureOf(Furniture thing) =>
        thing.Lamp is not null ? LampPicture(thing, on: false) : thing.Use is RoomUse.Tank or RoomUse.Music ? thing.Picture + "0" : thing.Picture;

    private FrameworkElement View(Furniture thing)
    {
        if (_views.TryGetValue(thing.Id, out FrameworkElement? ready)) return ready;
        FrameworkElement view;
        if (thing.Id == RoomCatalog.Garden)
        {
            var both = new Canvas { Width = thing.W * U, Height = thing.H * U };
            both.Children.Add(_grown);
            Place(_grown, 0, 1);
            Put(both, "pot", 4, 30);
            view = both;
        }
        else if (thing.Use == RoomUse.Clock)
        {
            var both = new Canvas { Width = thing.W * U, Height = thing.H * U };
            Put(both, thing.Picture, 0, 0);
            _hands = new WriteableBitmap(9, 9, 96, 96, PixelFormats.Bgra32, null);
            var face = new Image { Source = _hands, Width = 9 * U, Height = 9 * U, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.NearestNeighbor);
            Place(face, 4, 10);
            both.Children.Add(face);
            _minute = -1;
            view = both;
        }
        else
        {
            var image = new Image { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            Show(image, PictureOf(thing));
            view = image;
        }
        if (thing.Id != RoomCatalog.Garden)
        {
            view.RenderTransformOrigin = new Point(0.5, thing.Zone == Zone.Ceiling ? 0 : thing.Use == RoomUse.Ball ? 0.5 : 1);
            view.RenderTransform = new RotateTransform();
        }
        if (thing.Use != RoomUse.Nothing) Clickable(view, () => Click(thing));
        if (thing.Use == RoomUse.Wardrobe) view.ToolTip = "Riko's wardrobe";
        if (thing.Use == RoomUse.Bowl) view.ToolTip = "Give Riko a treat";
        if (thing.Use == RoomUse.Music) view.ToolTip = "Choose a record";
        if (thing.Use == RoomUse.Letters) view.ToolTip = "Read the letters again";
        return _views[thing.Id] = view;
    }

    private RotateTransform Turning(string id) => (RotateTransform)_views[id].RenderTransform;

    /// <summary>The cuckoo clock shows the real time.</summary>
    private void ShowTime()
    {
        DateTime now = Clock.Now;
        if (_hands is null || _minute == now.Hour * 60 + now.Minute) return;
        _minute = now.Hour * 60 + now.Minute;
        var pixels = new byte[9 * 9 * 4];
        Hand(now.Minute / 60.0, 3.4, 0x7A, 0x5A, 0x48);
        Hand((now.Hour % 12 + now.Minute / 60.0) / 12, 2.1, 0x3A, 0x2A, 0x24);
        _hands.WritePixels(new Int32Rect(0, 0, 9, 9), pixels, 9 * 4, 0);

        void Hand(double turn, double length, byte r, byte g, byte b)
        {
            for (double d = 0; d <= length; d += 0.25)
            {
                int x = 4 + (int)Math.Round(Math.Sin(turn * 2 * Math.PI) * d), y = 4 - (int)Math.Round(Math.Cos(turn * 2 * Math.PI) * d), at = (y * 9 + x) * 4;
                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (b, g, r, 255);
            }
        }
    }

    // ------------------------------------------------------------------ light

    private bool Evening => _outside.Time is SkyTime.Night or SkyTime.Sunset;
    private bool IsOn(string id) => (!_powerOut || !IsElectric(id)) && IsSwitchedOn(id);
    private bool IsSwitchedOn(string id) => _switched.TryGetValue(id, out bool on) ? on : Evening && id != "f_tv";        // nobody leaves the TV on
    private bool AnyLampOn => _plan.Shown.Any(t => t.Thing.Lamp is not null && IsOn(t.Thing.Id));

    private void DrawLight() => DrawLight(now: false);

    private void DrawLight(bool now)
    {
        var lamps = new List<RoomLamp>();
        foreach (var (place, thing) in _plan.Shown)
        {
            if (thing.Lamp is not { } lamp) continue;
            bool on = IsOn(thing.Id);
            // While you carry it, its light comes along.
            Point at = _carried == thing.Id ? _carriedAt : new Point(place.X, place.Y);
            if (_carriedRiders.TryGetValue(thing.Id, out Vector beside)) at = _carriedAt + beside;
            lamps.Add(new RoomLamp(thing.Id, Math.Round(at.X) + lamp.X, Math.Round(at.Y) + lamp.Y, lamp, on));
            if (!IsAlive(thing) || !on || View(thing).Tag as string == thing.Picture + "_off") Show((Image)View(thing), LampPicture(thing, on));
        }
        _light.SetLamps(lamps);
        _light.Look(_outside, now);
    }

    /// <summary>Four times a second: the flames dance, and their light with them. The same for the worm on TV.</summary>
    private void Burn()
    {
        if (_plan.Where("f_fire") is not null && IsOn("f_fire"))
        {
            Show((Image)_views["f_fire"], $"f_fire_on{_rng.Next(3)}");
            _light.Flicker("f_fire", 0.82 + _rng.NextDouble() * 0.18);
        }
        if (_flicker % 2 == 0 && _plan.Where("f_tv") is not null && IsOn("f_tv"))
        {
            Show((Image)_views["f_tv"], $"f_tv_on{_flicker / 2 % 3}");
            _light.Flicker("f_tv", 0.75 + _rng.NextDouble() * 0.25);
        }
    }

    /// <summary>Four times a second: the fish swim, the record turns, and notes fly out of it.</summary>
    private void MoveThings()
    {
        if (_flicker % 2 == 0 && _plan.Where("f_tank") is not null) Show((Image)_views["f_tank"], $"f_tank{_flicker / 2 % 4}");
        if (!RecordPlayer.IsPlaying) return;
        if (_plan.Where("f_player") is not { } player) return;
        Show((Image)_views["f_player"], $"f_player{_flicker % 4}");
        if (_flicker % 6 != 0) return;
        Image note = Put(_shine, $"f_note{_rng.Next(2)}", player.X + 6 + _rng.Next(10), player.Y + 1);
        var away = new TranslateTransform();
        note.RenderTransform = away;
        away.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -64, TimeSpan.FromSeconds(2.6)));
        away.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-7, 7, TimeSpan.FromSeconds(0.65)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(2.6)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        fade.Completed += (_, _) => _shine.Children.Remove(note);
        note.BeginAnimation(OpacityProperty, fade);
    }

    // ------------------------------------------------------------------ places for Riko

    /// <summary>On the window sill, at a side where nothing tall stands in front of it.</summary>
    private Spot Sill
    {
        get
        {
            foreach (double x in new[] { 38.0, 55, 26, 65 })
                if (!_plan.Shown.Any(t => t.Thing.Zone is Zone.Floor or Zone.Small && t.Place.Y < 42 && t.Place.X < x + 7 && t.Place.X + t.Thing.W > x - 7)) return new Spot("sill", x, 40);
            return new Spot("sill", 38, 40);
        }
    }

    /// <summary>Every place he can go to in the room as it is now.</summary>
    private List<Spot> Spots()
    {
        var spots = new List<Spot> { Sill, new("floor", 150, FloorY) };
        if (!HasTable) spots.Add(new Spot("floor", 60, FloorY));
        foreach (var (place, thing) in _plan.Shown)
        {
            double x = place.X + thing.Seat.X, y = place.Y + thing.Seat.Y;
            bool onFloor = place.Y + thing.H > RoomPlan.Floor;
            switch (thing.Use)
            {
                case RoomUse.Perch: spots.Add(new Spot("perch", x, y, thing.Id)); break;
                case RoomUse.Bed: spots.Add(new Spot("bed", x, y, thing.Id)); break;
                case RoomUse.Swing: spots.Add(new Spot("swing", x, y, thing.Id)); break;
                case RoomUse.Horse: spots.Add(new Spot("horse", x, y, thing.Id)); break;
                case RoomUse.Mirror: spots.Add(Beside("mirror", 9)); break;
                case RoomUse.Bowl: spots.Add(Beside("bowl", 7)); break;
                case RoomUse.Ball when onFloor: spots.Add(Beside("ball", 8)); break;
                case RoomUse.Bell when onFloor: spots.Add(Beside("bell", 8)); break;
                case RoomUse.Fire: spots.Add(new Spot("fire", Math.Clamp(place.X + thing.W + 6, 12, 184), FloorY, thing.Id, Right: false)); break;
                case RoomUse.Bath: spots.Add(new Spot("bath", x, y, thing.Id)); break;
                case RoomUse.Tank when onFloor: spots.Add(Beside("tank", 7)); break;
                case RoomUse.Tv when onFloor: spots.Add(Beside("tv", 9)); break;
                case RoomUse.Train: spots.Add(Beside("train", 8)); break;
                case RoomUse.Stars: spots.Add(Beside("stars", 5)); break;
                case RoomUse.Music: spots.Add(Beside("music", 7)); break;
                case RoomUse.Nothing when thing.Zone == Zone.Wall && thing.Top != default && y >= 26 && _plan.RidersOn(thing.Id).Count == 0: spots.Add(new Spot("shelf", x, y, thing.Id)); break;
            }

            Spot Beside(string name, int gap)
            {
                bool left = place.X + thing.W + gap > 184;                 // no room at its right side
                return new Spot(name, left ? place.X - gap : place.X + thing.W + gap, FloorY, thing.Id, Right: left);
            }
        }
        return spots;
    }

    /// <summary>The nearest one, if there are more.</summary>
    private Spot SpotNamed(string name) => Spots().Where(s => s.Name == name).OrderBy(s => Math.Abs(s.X - _x)).First();
    private Spot? SomeSpot(string name) => Spots().Where(s => s.Name == name).OrderBy(_ => _rng.Next()).FirstOrDefault();
    private Spot? SpotAt(string thing) => Spots().FirstOrDefault(s => s.Thing == thing);

    private Spot PickSpot()
    {
        var open = Spots().Where(s => s.Name != "bowl" && s != _spot && Math.Abs(s.X - _x) > 8).ToList();
        return open.Count > 0 ? open[_rng.Next(open.Count)] : Sill;
    }

    private void Sit(Spot spot)
    {
        _spot = spot;
        MoveBird(spot.X, spot.Y);
        ShowNest();
    }

    /// <summary>He came to something he can play with.</summary>
    private void UseIt()
    {
        Spot spot = _spot;
        if (spot.Right is { } right) _body.TurnTo(right);
        if (spot.Name is not ("mirror" or "ball" or "bell" or "fire" or "bath" or "tank" or "tv" or "train" or "stars")) return;
        After(1.6, () =>
        {
            if (_spot != spot || !CanMove || _body.Player.IsPlayingOnce) return;
            if (spot.Right is { } side) _body.Face(side);
            switch (spot.Name)
            {
                case "ball": _body.PlayOnce("peck"); After(0.45, () => Roll(away: spot.Right == true)); break;
                case "bell": _body.PlayOnce("peck"); After(0.45, Ring); break;
                case "bath":
                    _body.PlayOnce("shake");
                    After(0.3, Splash);
                    After(0.9, Splash);
                    if (_rng.Next(3) == 0) After(2.2, () => { if (CanMove) Say(new[] { "Splish splash!", "Don't look. Okay, you can look.", "Clean from beak to tail." }[_rng.Next(3)], 3); });
                    break;
                case "train": _body.PlayOnce("peck"); After(0.45, Drive); break;
                case "tank": _body.PlayOnce("head_tilt"); if (_rng.Next(3) == 0) Say(new[] { "Hello, fish.", "They never blink. I tried.", "Do they know it's wet?" }[_rng.Next(3)], 3); break;
                case "tv": _body.PlayOnce(IsOn("f_tv") ? "giggle" : "head_tilt"); if (_rng.Next(3) == 0) Say(IsOn("f_tv") ? "I've seen this one. The worm wins." : "A black window. Boring.", 3); break;
                case "stars":
                    _body.PlayOnce("glance_up");
                    if (_rng.Next(2) == 0) Say(_outside.Time == SkyTime.Night ? new[] { "I can see the moon's feathers!", "That star winked at me.", "So many lamps up there." }[_rng.Next(3)] : "Too bright for stars. I'll count clouds.", 3);
                    break;
                case "fire" when !IsOn("f_fire"): break;
                case "fire": _body.PlayOnce("click_puff"); if (_rng.Next(3) == 0) Say(new[] { "So warm...", "My feathers are toasty.", "I could stay here all day." }[_rng.Next(3)], 3); break;
                default: _body.PlayOnce(_rng.Next(2) == 0 ? "click_puff" : "giggle"); break;
            }
        });
    }

    // ------------------------------------------------------------------ clicks on things

    private void Click(Furniture thing)
    {
        switch (thing.Use)
        {
            case RoomUse.Light or RoomUse.Fire or RoomUse.Tv:
                _switched[thing.Id] = !IsSwitchedOn(thing.Id);
                RikoSounds.Play(RikoSound.Lamp);
                DrawLight();
                break;
            case RoomUse.Plant:
                Wiggle(thing.Id == RoomCatalog.Garden ? _grown : _views[thing.Id]);
                RikoSounds.Play(RikoSound.Leaves);
                break;
            case RoomUse.Wardrobe: WardrobeOpened?.Invoke(); break;
            case RoomUse.Music: ChooseRecord(); break;
            case RoomUse.Letters: OpenLetterBox(); break;
            case RoomUse.Bowl: ClickBowl(); break;
            case RoomUse.Clock:
                Wiggle(_views[thing.Id]);
                RikoSounds.Play(RikoSound.Clock);
                if (CanMove) Say($"Cuckoo! It's {Clock.Now:t}.", 3);
                break;
            case RoomUse.Picture:
                Wiggle(_views[thing.Id]);
                RikoSounds.Play(RikoSound.Piece);
                if (CanMove && _rng.Next(2) == 0) Say(thing.Id switch { "f_pic_hills" => "One day I'll fly there.", "f_pic_friends" => "That's us! I'm the handsome one.", _ => "That's me. Great artist, wasn't it?" }, 3);
                break;
            default:
                if (thing.Use == RoomUse.Ball) Roll(away: _rng.Next(2) == 0);
                if (thing.Use == RoomUse.Bell) Ring();
                if (thing.Use == RoomUse.Train) Drive();
                if (thing.Use == RoomUse.Tank) RikoSounds.Play(RikoSound.Bubbles);
                if (CanMove && !_now.Focusing && _spot.Thing != thing.Id && SpotAt(thing.Id) is { } spot) FlyTo(spot);
                break;
        }
    }

    /// <summary>The records, and how loud. It only plays when you ask for it.</summary>
    private void ChooseRecord()
    {
        RikoSounds.Play(RikoSound.Click);
        if (RecordPlayer.Records.Count == 0) { if (CanMove) Say("My records are missing! They come with the installer.", 4); return; }
        HideBubble();
        RecordPlayer.SetVolume(_home.RecordVolume);
        _records.Open(_home.RecordVolume, percent =>
        {
            _home.RecordVolume = percent;
            RecordPlayer.SetVolume(percent);
            _volumeSaver.Stop();                     // written once, when you let go
            _volumeSaver.Start();
        });
    }

    private readonly RecordPanel _records = new();
    private readonly System.Windows.Threading.DispatcherTimer _volumeSaver = new() { Interval = TimeSpan.FromSeconds(0.6) };

    private void BuildRecords()
    {
        Children.Add(_records);
        Children.Add(_surprise);
        _volumeSaver.Tick += (_, _) => { _volumeSaver.Stop(); _save(); };
        // A small reaction when the music starts, no dancing: he listens.
        _records.Chosen += () => After(1.6, () =>
        {
            if (!RecordPlayer.IsPlaying || !CanMove || _body.Player.IsPlayingOnce) return;
            _body.PlayOnce("head_tilt");
            if (!_records.IsOpen && _rng.Next(2) == 0) Say(new[] { "Ooh, I like this one.", "Nice and soft.", "Good choice." }[_rng.Next(3)], 3);
        });
    }

    private void Splash()
    {
        if (_spot.Name != "bath" || !Sitting || _plan.Where(_spot.Thing) is not { } bath) return;
        Image drops = Put(_shine, "f_splash0", bath.X, bath.Y - 14);
        RikoSounds.Play(RikoSound.Splash);
        After(0.12, () => Show(drops, "f_splash1"));
        After(0.26, () => Show(drops, "f_splash2"));
        After(0.42, () => _shine.Children.Remove(drops));
    }

    private bool _driving;

    /// <summary>The train goes to the farther wall and comes back.</summary>
    private void Drive()
    {
        if (_plan.Where("f_train") is not { } train || _driving || IsDecorating) return;
        double right = RoomW - 30 - train.X, far = right >= train.X ? Math.Min(70, right) : -Math.Min(70, train.X);
        _driving = true;
        var there = new DoubleAnimation(train.X * U, (train.X + far) * U, TimeSpan.FromSeconds(1 + Math.Abs(far) / 32)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, AutoReverse = true, FillBehavior = FillBehavior.Stop };
        there.Completed += (_, _) => _driving = false;
        _views["f_train"].BeginAnimation(Canvas.LeftProperty, there);
        RikoSounds.Play(RikoSound.Train);
    }

    private void Ring()
    {
        if (_plan.Where("f_bell") is null) return;
        Wiggle(_views["f_bell"]);
        RikoSounds.Play(RikoSound.Bell);
    }

    /// <summary>The ball rolls away a bit, and back.</summary>
    /// <param name="away">To the right.</param>
    private void Roll(bool away)
    {
        if (_plan.Where("f_ball") is not { } ball || _rolling || IsDecorating) return;
        double far = away ? Math.Min(30, RoomW - 9 - ball.X) : -Math.Min(30, ball.X);
        if (ball.Y + 9 < RoomPlan.Floor) far = Math.Clamp(far, -3, 3);            // it lies on something: only a little
        _rolling = true;
        var there = new DoubleAnimation(ball.X * U, (ball.X + far) * U, TimeSpan.FromSeconds(0.9)) { EasingFunction = Motion.EaseOut, AutoReverse = true, FillBehavior = FillBehavior.Stop };
        there.Completed += (_, _) => _rolling = false;
        _views["f_ball"].BeginAnimation(Canvas.LeftProperty, there);
        Turning("f_ball").BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, far / 28.3 * 360, TimeSpan.FromSeconds(0.9)) { EasingFunction = Motion.EaseOut, AutoReverse = true, FillBehavior = FillBehavior.Stop });
        RikoSounds.Play(RikoSound.Ball);
    }

    private bool _rolling;

    // ------------------------------------------------------------------ decorating

    private readonly Canvas _handsOn = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private readonly System.Windows.Shapes.Rectangle _frame = new() { RadiusX = 7, RadiusY = 7, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 }, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private readonly Dictionary<string, byte[]> _shapes = new();
    private readonly Dictionary<string, Vector> _carriedRiders = new();
    private string? _carried, _picked, _lastMoved;
    private Point _carriedAt;                    // its left top corner, in small pixels
    private Vector _grip;                        // where you hold it
    private Point _pressedAt;
    private bool _moved;

    public bool IsDecorating { get; private set; }

    /// <summary>The thing you picked, or null.</summary>
    public Furniture? Picked => RoomCatalog.Find(_picked);

    private void BuildHands()
    {
        _frame.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
        _handsOn.Children.Add(_frame);
        Children.Add(_handsOn);
        _handsOn.MouseLeftButtonDown += (_, e) =>
        {
            Point p = Small(e);
            string? thing = ThingAt(p);
            Pick(thing);
            if (thing is not null) Grab(thing, p, e.GetPosition(this));
            e.Handled = true;
        };
        _handsOn.MouseMove += (_, e) =>
        {
            if (_carried is null) _handsOn.Cursor = ThingAt(Small(e)) is null ? Cursors.Arrow : Cursors.Hand;
            else if (_moved || (e.GetPosition(this) - _pressedAt).Length > 3) Carry(Small(e));
        };
        _handsOn.MouseLeftButtonUp += (_, e) => LetGo(e.GetPosition(this).Y > Height + 12);
        _handsOn.LostMouseCapture += (_, _) => LetGo(outside: false);
    }

    private Point Small(MouseEventArgs e)
    {
        Point p = e.GetPosition(_things);
        return new Point(p.X / U, p.Y / U);
    }

    /// <summary>Riko flies to the window sill and watches while you move his things.</summary>
    public void StartDecorating()
    {
        if (IsDecorating) return;
        NewThings();
        _records.Close();
        _surprise.Close();
        EndMoment();
        HideBubble();
        EndPetting();
        _petTick.Stop();
        _pet.Reset();
        _onArrive = null;
        Spot sill = Sill;
        bool flies = CanMove && _spot.Name != "sill";
        IsDecorating = true;
        if (flies) FlyTo(sill);
        else if (_spot.Name != "sill" || !Sitting)
        {
            StopSwing();
            _frames.Stop();
            _flight = null;
            _flyingTo = null;
            _walkTo = null;
            Sit(sill);
            _body.Stop();
            _body.Resume();
            Rest();
            Motion.FadeIn(_bird, 0, 0.3);
        }
        ShowNest();
        _lastMoved = null;
        _handsOn.Visibility = Visibility.Visible;
    }

    public void StopDecorating()
    {
        if (!IsDecorating) return;
        LetGo(outside: false);
        Pick(null);
        IsDecorating = false;
        _handsOn.Visibility = Visibility.Collapsed;
        _save();
        Rearranged?.Invoke();
        if (TreatWaits) { After(0.8, GoEat); return; }
        // He tries what you moved last.
        string? tried = _lastMoved;
        if (_tick.IsEnabled && tried is not null) After(0.7, () => { if (CanMove && !_now.Focusing && SpotAt(tried) is { } spot) FlyTo(spot); });
        else if (_now.Asleep && _tick.IsEnabled) After(0.7, () => { if (Sitting && _now.Asleep && !IsDecorating && _spot.Name != "bed" && SomeSpot("bed") is { } bed) FlyTo(bed); });
    }

    public void Pick(string? id)
    {
        _picked = id is not null && _plan.Where(id) is not null ? id : null;
        ShowFrame();
        Rearranged?.Invoke();
    }

    private void ShowFrame()
    {
        _frame.Visibility = _picked is null ? Visibility.Collapsed : Visibility.Visible;
        if (_picked is null) return;
        Furniture thing = RoomCatalog.Find(_picked)!;
        PlacedThing place = _plan.Where(_picked)!;
        Point at = _carried == _picked ? _carriedAt : new Point(place.X, place.Y);
        double top = Math.Max(at.Y, 0.5);
        _frame.Width = thing.W * U + 8;
        _frame.Height = Math.Max(10, (at.Y + thing.H - top) * U + 8);
        Canvas.SetLeft(_frame, Math.Round(at.X) * U - 4);
        Canvas.SetTop(_frame, Math.Round(top * U) - 4);
    }

    /// <summary>The thing in front at this place. Small holes don't matter, but you can take hold of what you see behind a lamp's foot.</summary>
    private string? ThingAt(Point p)
    {
        string? near = null;
        foreach (var (place, thing) in _plan.Shown.Reverse())
        {
            int x = (int)Math.Floor(p.X) - place.X, y = (int)Math.Floor(p.Y) - place.Y;
            if (x < 0 || y < 0 || x >= thing.W || y >= thing.H) continue;
            if (IsSolid(thing, x, y)) return thing.Id;
            near ??= thing.Id;
        }
        return near;
    }

    private bool IsSolid(Furniture thing, int x, int y)
    {
        if (thing.Id == RoomCatalog.Garden) return y >= 7 && x is >= 3 and < 17;
        if (!_shapes.TryGetValue(thing.Id, out byte[]? shape)) _shapes[thing.Id] = shape = RoomLight.Alpha(PictureOf(thing), out _, out _);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (x + dx >= 0 && x + dx < thing.W && y + dy >= 0 && y + dy < thing.H && shape[(y + dy) * thing.W + x + dx] > 0) return true;
        return false;
    }

    private void Grab(string id, Point p, Point pressed)
    {
        PlacedThing place = _plan.Where(id)!;
        _carried = id;
        _moved = false;
        _pressedAt = pressed;
        _carriedAt = new Point(place.X, place.Y);
        _grip = p - _carriedAt;
        _carriedRiders.Clear();
        foreach (PlacedThing rider in _plan.RidersOn(id)) _carriedRiders[rider.Id] = new Vector(rider.X - place.X, rider.Y - place.Y);
        _handsOn.CaptureMouse();
        _handsOn.Cursor = Cursors.SizeAll;
    }

    /// <summary>It follows your mouse, a bit lifted, with everything that stands on it.</summary>
    private void Carry(Point p)
    {
        Furniture thing = RoomCatalog.Find(_carried)!;
        if (!_moved)
        {
            _moved = true;
            _views[thing.Id].BeginAnimation(Canvas.LeftProperty, null);
            _views[thing.Id].BeginAnimation(Canvas.TopProperty, null);
            RikoSounds.Play(RikoSound.Cup);
        }
        Point at = p - _grip;
        _carriedAt = new Point(Math.Clamp(at.X, 0, RoomW - thing.W), thing.Zone == Zone.Ceiling ? 0 : Math.Clamp(at.Y, Math.Min(0, 4 - thing.H), RoomH - thing.H));
        MoveView(thing.Id, _carriedAt);
        foreach (var (rider, beside) in _carriedRiders) MoveView(rider, _carriedAt + beside);
        if (thing.Id == RoomCatalog.Bowl) Place(_treat, _carriedAt.X + 3, _carriedAt.Y - 3);
        ShowFrame();
        if (thing.Lamp is not null || _carriedRiders.Keys.Any(r => RoomCatalog.Find(r)!.Lamp is not null)) DrawLight(now: true);
    }

    private void MoveView(string id, Point at) => Place(_views[id], at.X, at.Y);

    private void LetGo(bool outside)
    {
        if (_carried is not { } id) return;
        bool moved = _moved;
        Point from = _carriedAt;
        var riders = _carriedRiders.ToDictionary(r => r.Key, r => from + r.Value);
        _carried = null;
        _moved = false;
        _carriedRiders.Clear();
        if (_handsOn.IsMouseCaptured) _handsOn.ReleaseMouseCapture();
        _handsOn.Cursor = Cursors.Hand;
        if (!moved) return;
        if (outside && _plan.CanPutAway(id)) { PutAway(); return; }
        _plan.Put(id, (int)Math.Round(from.X), (int)Math.Round(from.Y));       // no room at all: it goes back
        _lastMoved = id;
        Settled(id, from);
        foreach (var (rider, was) in riders) Fall(rider, was);
    }

    private void Settled(string id, Point from)
    {
        _save();
        Arrange();
        Fall(id, from);
        ShowFrame();
        Rearranged?.Invoke();
    }

    /// <summary>From your hand to its place: down like something that falls, with a small bounce.</summary>
    private void Fall(string id, Point from)
    {
        if (_plan.Where(id) is not { } place) return;
        double down = place.Y - from.Y;
        FrameworkElement view = _views[id];
        if (Math.Abs(place.X - from.X) >= 1) view.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(from.X * U, place.X * U, TimeSpan.FromSeconds(0.22)) { EasingFunction = Motion.EaseOut, FillBehavior = FillBehavior.Stop });
        if (Math.Abs(down) >= 1)
            view.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(from.Y * U, place.Y * U, TimeSpan.FromSeconds(down > 6 ? 0.2 + Math.Sqrt(down) * 0.045 : 0.18))
            { EasingFunction = down > 6 ? new BounceEase { Bounces = 2, Bounciness = 4 } : Motion.EaseOut, FillBehavior = FillBehavior.Stop });
        if (down > 1) RikoSounds.Play(RikoSound.Put);
    }

    // ------------------------------------------------------------------ the buttons under the room

    /// <summary>Out of the box and into the room. False: there is no free place for it.</summary>
    public bool TakeOut(string id)
    {
        Furniture thing = RoomCatalog.Find(id)!;
        if (_plan.Put(id, thing.Home.X, thing.Home.Y) is not { } place) return false;
        _lastMoved = id;
        _picked = id;
        RikoSounds.Play(RikoSound.Put);
        Settled(id, new Point(place.X, thing.Zone is Zone.Floor or Zone.Small ? place.Y - 10 : place.Y));
        return true;
    }

    /// <summary>The same, but you pulled it out with the mouse and still hold it.</summary>
    public void PullOut(string id, MouseEventArgs e)
    {
        Furniture thing = RoomCatalog.Find(id)!;
        Point p = Small(e);
        if (_plan.Put(id, (int)p.X - thing.W / 2, (int)p.Y - thing.H / 2) is null) return;
        Arrange();
        _picked = id;
        Rearranged?.Invoke();
        Grab(id, p, e.GetPosition(this));
        _grip = new Vector(thing.W / 2.0, thing.H / 2.0);
        Carry(p);
    }

    public void PutAway()
    {
        if (_picked is not { } id) return;
        var riders = _plan.RidersOn(id).ToDictionary(r => r.Id, r => new Point(r.X, r.Y));
        if (!_plan.PutAway(id)) return;
        _picked = null;
        if (_lastMoved == id) _lastMoved = null;
        RikoSounds.Play(RikoSound.Crumple);
        _save();
        Arrange();
        foreach (var (rider, was) in riders) Fall(rider, was);
        ShowFrame();
        Rearranged?.Invoke();
    }

    public void MovePicked(bool front)
    {
        if (_picked is not { } id) return;
        _plan.Move(id, front);
        RikoSounds.Play(RikoSound.Cup);
        _save();
        Arrange();
    }

    public void Paint(string id)
    {
        if (!_plan.Paint(id)) return;
        RikoSounds.Play(RikoSound.Page);
        _save();
        Arrange();
        Motion.FadeIn(RoomCatalog.Find(id)!.Zone switch { Zone.Wallpaper => _wall, Zone.Boards => _boards, Zone.Curtains => _curtains, _ => _views[RoomCatalog.Bowl] }, 0, 0.35);
        Rearranged?.Invoke();
    }

    public void StartAgain()
    {
        _plan.StartAgain();
        _picked = _lastMoved = null;
        RikoSounds.Play(RikoSound.Success);
        _save();
        Arrange();
        ShowFrame();
        Rearranged?.Invoke();
    }
}
