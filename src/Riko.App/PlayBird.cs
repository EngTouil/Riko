using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>A Riko on a perch to practice with, in the tour: pet him, pick him up, let him go.</summary>
public sealed class PlayBird : Canvas
{
    private const double PerchW = 28, PerchH = 32;
    private readonly double _homeX, _homeY;          // his feet on the perch, in small pixels
    private readonly Image _bird = new() { Stretch = Stretch.Fill, RenderTransformOrigin = new Point(0.5, 0.5), Cursor = Cursors.Hand };
    private readonly BirdAnimator _body;
    private readonly PetDetector _pet = new(minStroke: 8, tooMuchAfter: TimeSpan.FromSeconds(30), hoverFirst: TimeSpan.FromSeconds(0.3));
    private readonly DispatcherTimer _petTick = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly FrameTimer _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _x, _y;
    private bool _held, _petting;
    private Point _grabbedAt, _last;
    private TimeSpan _lastTime, _start;
    private double _vx, _vy;
    private FlightPath? _flight;

    /// <summary>You did it right.</summary>
    public event Action? Petted, Carried;

    public PlayBird(int width, int height)
    {
        Width = width;
        Height = height;
        ClipToBounds = true;
        Background = Brushes.Transparent;
        (_homeX, _homeY) = (Math.Round(width / 2.0 / U), Math.Round(height / (double)U - PerchH));
        Put(this, "perch", _homeX - PerchW / 2, _homeY).IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(_bird, BitmapScalingMode.NearestNeighbor);
        Children.Add(_bird);
        (_x, _y) = (_homeX, _homeY);
        _body = new BirdAnimator(_bird, name => SpecialDay.Dress(name, false), Layout, Rest, new Random());
        Rest();

        _petTick.Tick += (_, _) => WatchPetting();
        _frames.Tick += (_, _) => Frame();
        _bird.MouseMove += (_, _) => { if (!_held) _petTick.Start(); };
        _bird.MouseLeftButtonDown += (_, e) => Grab(e);
        _bird.MouseLeftButtonUp += (_, _) => _bird.ReleaseMouseCapture();
        _bird.LostMouseCapture += (_, _) => LetGo();
        IsVisibleChanged += (_, _) => { if (IsVisible) _body.Player.Resume(); else { _bird.ReleaseMouseCapture(); _petTick.Stop(); _body.Stop(); } };
    }

    private void Layout()
    {
        AnimationInfo info = _body.Player.Current;
        _bird.Width = info.FrameWidth * U;
        _bird.Height = info.FrameHeight * U;
        SetLeft(_bird, _x * U - (_body.FacingRight ? info.FrameWidth - info.AnchorX : info.AnchorX) * U);
        SetTop(_bird, (_y - info.AnchorY) * U);
        _bird.RenderTransform = new ScaleTransform(_body.FacingRight ? -1 : 1, 1);
    }

    private void Rest()
    {
        if (!_held && _flight is null) _body.PlayLoop(_petting ? "pet2" : _body.IdleAnimation);
    }

    private void WatchPetting()
    {
        Point p = Mouse.GetPosition(this);
        bool inside = !_held && _flight is null && new Rect((_x - 9) * U, (_y - 22) * U, 18 * U, 22 * U).Contains(p);
        switch (_pet.Update(_clock.Elapsed, inside, p.X, p.Y))
        {
            case PetEvent.Started:
                _petting = true;
                Rest();
                Pixels.After(0.7, () => Petted?.Invoke());
                break;
            case PetEvent.Stopped or PetEvent.TooMuch:
                _petting = false;
                Rest();
                break;
        }
        if (!_pet.IsWatching) _petTick.Stop();
    }

    private void Grab(MouseButtonEventArgs e)
    {
        if (!_bird.CaptureMouse()) return;
        _pet.Reset();
        _petting = false;
        _flight = null;
        _held = true;
        _grabbedAt = _last = e.GetPosition(this);
        _lastTime = _clock.Elapsed;
        _vx = _vy = 0;
        _body.StartHeld();
        _frames.Start();
    }

    private void LetGo()
    {
        if (!_held) return;
        _held = false;
        bool far = Math.Abs(_last.X - _grabbedAt.X) + Math.Abs(_last.Y - _grabbedAt.Y) > 60;
        _flight = new FlightPath(new PixelPoint((int)(_x * U), (int)(_y * U)), new PixelPoint((int)(_homeX * U), (int)(_homeY * U)), 62 * U);
        _start = _clock.Elapsed;
        _body.LetGo();
        _frames.Start();
        if (far) Carried?.Invoke();
    }

    private void Frame()
    {
        if (_held)
        {
            Point p = Mouse.GetPosition(this);
            double dt = Math.Max(0.001, (_clock.Elapsed - _lastTime).TotalSeconds);
            _lastTime = _clock.Elapsed;
            _vx = _vx * 0.7 + (p.X - _last.X) / dt * 0.3;
            _vy = _vy * 0.7 + (p.Y - _last.Y) / dt * 0.3;
            _x = Math.Clamp(_x + (p.X - _last.X) / U, 10, Width / U - 10);
            _y = Math.Clamp(_y + (p.Y - _last.Y) / U, 26, Height / U - 2);
            _last = p;
            _body.Held(_vx, _vy, U);
            Layout();
            return;
        }
        if (_flight is not { } flight) { _frames.Stop(); return; }
        double t = (_clock.Elapsed - _start).TotalSeconds;
        PixelPoint at = flight.PositionAt(t);
        _x = at.X / (double)U;
        _y = Math.Max(24, at.Y / (double)U);
        _body.InAir(t, (int)(_y * U), U);
        if (flight.DurationSeconds - t < 0.35) _body.PlayLoop("land");
        if (flight.IsFinished(t))
        {
            _flight = null;
            _frames.Stop();
            (_x, _y) = (_homeX, _homeY);
            _body.PlayOnce("touchdown");
        }
        Layout();
    }
}
