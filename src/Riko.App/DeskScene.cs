using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

public enum DeskWork { Free, Focusing, Paused, Break }

/// <summary>
/// Riko's desk inside the ring of the Focus page: he types, reads, stretches and has a cup of tea,
/// and a plant grows in the pot. The art is 96 x 61 small pixels; positions here are in small pixels.
/// </summary>
public sealed class DeskScene : Canvas
{
    public const int ArtW = 96, ArtH = 61;
    private const double BirdX = 50, DeskY = 56, PotX = 66, MugX = 27;

    private readonly OutsideView _outside = new();
    private readonly Image _lamp, _mug, _steam, _soil, _plant, _bird, _glow;
    private readonly System.Windows.Shapes.Rectangle _dark = new() { IsHitTestVisible = false, Width = ArtW * U, Height = ArtH * U };
    private readonly BirdAnimator _body;
    private readonly Random _rng = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly List<DateTime> _mugClicks = new();

    private DeskWork _work;
    private bool _night, _asleep;
    private string _doing = "";                  // "" = just sitting there
    private DateTime _doingUntil, _teaUntil, _spilledUntil;
    private bool? _lampByHand;
    private int _frame;
    private (PlantKind Kind, int Size, int Stage)? _shown;

    private bool LampOn => _lampByHand ?? _outside.Time is SkyTime.Night or SkyTime.Sunset;

    public DeskScene()
    {
        Width = ArtW * U;
        Height = ArtH * U;
        ClipToBounds = true;
        SetLeft(_outside, 28 * U);
        SetTop(_outside, 4 * U);
        Children.Add(_outside);
        Put(this, "desk", 0, 0).IsHitTestVisible = false;
        _lamp = Put(this, "desklamp_off", 9, 37);
        _soil = Put(this, "soil", PotX + 1, 49);
        _plant = new Image { Width = PlantW * U, Height = PlantH * U, Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 1), RenderTransform = new RotateTransform(), Visibility = Visibility.Hidden };
        RenderOptions.SetBitmapScalingMode(_plant, BitmapScalingMode.NearestNeighbor);
        Place(_plant, PotX - 4, 50 - PlantH);
        Children.Add(_plant);
        Put(this, "pot", PotX, 50).IsHitTestVisible = false;
        _mug = Put(this, "mug", MugX, DeskY - 4);
        _steam = Put(this, "steam0", MugX, DeskY - 9);
        _steam.IsHitTestVisible = false;
        _bird = new Image { Stretch = Stretch.Fill, Cursor = Cursors.Hand };
        RenderOptions.SetBitmapScalingMode(_bird, BitmapScalingMode.NearestNeighbor);
        Children.Add(_bird);
        Children.Add(_dark);
        _glow = Put(this, "deskglow", -4, 26);
        _glow.IsHitTestVisible = false;

        _body = new BirdAnimator(_bird, ForNow, LayoutBird, Rest, _rng);
        Rest();

        _tick.Tick += (_, _) => Live();
        _outside.Looked += DrawLight;
        Theme.Changed += DrawLight;
        _bird.MouseLeftButtonUp += (_, _) => { if (!_body.Player.IsPlayingOnce) { _body.ReactToClick(); RikoSounds.Play(RikoSound.Giggle); } };
        Clickable(_plant, () => { Wiggle(_plant); RikoSounds.Play(RikoSound.Tick); });
        Clickable(_lamp, () => { _lampByHand = !LampOn; RikoSounds.Play(RikoSound.Tick); DrawLight(); });
        Clickable(_mug, ClickMug);
        _outside.Look();
    }

    private string ForNow(string name) => _night && SpriteAssets.Manifest.Animations.ContainsKey(name + "_night") ? name + "_night" : name;

    private void LayoutBird()
    {
        AnimationInfo info = _body.Player.Current;
        _bird.Width = info.FrameWidth * U;
        _bird.Height = info.FrameHeight * U;
        SetLeft(_bird, (BirdX - info.AnchorX) * U);
        SetTop(_bird, (DeskY - info.AnchorY) * U);
    }

    /// <summary>Everything stands still while you can't see it.</summary>
    public void SetRunning(bool running)
    {
        if (running == _tick.IsEnabled) return;
        _outside.SetRunning(running);
        if (running)
        {
            _tick.Start();
            _body.Player.Resume();
            if (!_body.Player.IsPlayingOnce) Rest();
        }
        else
        {
            _tick.Stop();
            _body.Stop();
        }
    }

    // ------------------------------------------------------------------ Riko at work

    /// <summary>Called a few times a second with what's going on.</summary>
    public void Refresh(DeskWork work, RoomMood now)
    {
        bool asleep = now.Asleep && work == DeskWork.Free;
        if (work == _work && now.Night == _night && asleep == _asleep) return;
        // Stopped: a sip of tea first, then back to normal.
        if (work == DeskWork.Free && _work != DeskWork.Free) _teaUntil = DateTime.UtcNow.AddSeconds(22);
        _work = work;
        _night = now.Night;
        _asleep = asleep;
        _doingUntil = DateTime.MinValue;
        if (!_body.Player.IsPlayingOnce) ChooseWork();
    }

    private void Live()
    {
        _frame++;
        if (_frame % 2 == 0) Show(_steam, $"steam{_frame / 2 % 3}");
        bool spilled = DateTime.UtcNow < _spilledUntil, away = _doing == "tea";     // he has it in his hands
        Show(_mug, spilled ? "mug_spilled" : "mug");
        _mug.Visibility = away ? Visibility.Hidden : Visibility.Visible;
        _steam.Visibility = away || spilled ? Visibility.Hidden : Visibility.Visible;
        if (_body.Player.IsPlayingOnce) return;
        if (DateTime.UtcNow >= _doingUntil) ChooseWork();
        else if (_doing.Length == 0 && !_asleep) _body.TryIdleAct(Pace.Normal, false);
    }

    private void ChooseWork()
    {
        string before = _doing;
        double seconds;
        bool canStretch = before is "focus" or "read";
        switch (_work)
        {
            case DeskWork.Focusing when before == "focus" && _rng.Next(5) == 0:
                (_doing, seconds) = ("tea", 12);
                break;
            case DeskWork.Focusing when before == "focus":
                (_doing, seconds) = ("read", 25 + _rng.Next(25));
                break;
            case DeskWork.Focusing:
                (_doing, seconds) = ("focus", 35 + _rng.Next(45));
                break;
            case DeskWork.Paused:
                (_doing, seconds) = ("tea", 3600);
                break;
            case DeskWork.Break:
                (_doing, seconds) = before == "tea" ? ("", 10 + _rng.Next(10)) : ("tea", 25 + _rng.Next(20));
                canStretch = before == "tea";
                break;
            default:
                double tea = (_teaUntil - DateTime.UtcNow).TotalSeconds;
                (_doing, seconds) = tea > 0 && !_asleep ? ("tea", tea) : ("", 3600);
                canStretch = false;
                break;
        }
        _doingUntil = DateTime.UtcNow.AddSeconds(seconds);
        if (canStretch && _rng.Next(2) == 0) _body.PlayOnce("stretch");     // then on with it
        else Rest();
    }

    private void Rest() => _body.PlayLoop(_asleep ? "sleep" : _doing.Length > 0 ? _doing : _body.IdleAnimation);

    private void ClickMug()
    {
        if (DateTime.UtcNow < _spilledUntil) return;
        DateTime now = DateTime.UtcNow;
        _mugClicks.RemoveAll(c => now - c > TimeSpan.FromSeconds(4));
        _mugClicks.Add(now);
        RikoSounds.Play(RikoSound.Tick);
        _mug.RenderTransformOrigin = new Point(0.5, 1);
        _mug.RenderTransform = new RotateTransform();
        Wiggle(_mug);
        if (_mugClicks.Count < 5) return;
        _mugClicks.Clear();
        _spilledUntil = now.AddSeconds(9);          // oops
        _body.PlayOnce("startled");
        RikoSounds.Play(RikoSound.Pop);
    }

    // ------------------------------------------------------------------ the pot, the light

    /// <summary>Shows a plant in the pot. Stage -1: only earth, a seed is sleeping in it. No plant: an empty pot.</summary>
    public void ShowPlant(PlantKind kind, int size, int stage)
    {
        if (_shown == (kind, size, stage)) return;
        bool grew = _shown is { } old && stage > old.Stage && stage >= 0;
        _shown = (kind, size, stage);
        _plant.Visibility = stage < 0 ? Visibility.Hidden : Visibility.Visible;
        if (stage < 0) return;
        _plant.Source = Plant(kind, size, stage);
        if (!grew) return;
        var up = new DoubleAnimation(0.75, 1, TimeSpan.FromSeconds(0.7)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4 }, FillBehavior = FillBehavior.Stop };
        var grow = new ScaleTransform();
        _plant.RenderTransform = grow;
        up.Completed += (_, _) => { if (ReferenceEquals(_plant.RenderTransform, grow)) _plant.RenderTransform = new RotateTransform(); };
        grow.BeginAnimation(ScaleTransform.ScaleYProperty, up);
    }

    private void DrawLight()
    {
        var (color, dark) = _outside.Shade(LampOn);
        _dark.Fill = new SolidColorBrush(color);
        _dark.Opacity = dark;
        Show(_lamp, LampOn ? "desklamp_on" : "desklamp_off");
        _glow.Visibility = LampOn ? Visibility.Visible : Visibility.Collapsed;
    }
}
