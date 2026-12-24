using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>
/// The play corner: the toy shelf, or the table with a game on it, and the two birds. The art is 196 x 92 small
/// pixels; positions here are in small pixels. Everything stops while you can't see it.
/// </summary>
internal sealed class GameTable : Canvas
{
    public const int ArtW = 196, ArtH = 92, TableY = 76, BoxY = 32, RivalX = 174, WatcherX = 22;

    private readonly Image _back, _evening;
    private readonly Canvas _birds = new(), _bubbles = new() { IsHitTestVisible = false };
    private readonly BranchBird _riko, _friend;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly FrameTimer _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<(TimeSpan From, double Seconds, Action<double> At, TaskCompletionSource Done)> _tweens = new();
    private FrameworkElement? _bubble;
    private DateTime _hushAt;
    private int _acting;
    private bool _night;

    public Random Rng { get; } = new();
    /// <summary>The game's own things. Empty between games.</summary>
    public Canvas Play { get; } = new();
    /// <summary>Above the evening light: labels.</summary>
    public Canvas Labels { get; } = new();
    /// <summary>Stops everything that goes on in the current game.</summary>
    public CancellationToken Stop { get; private set; }

    public BranchBird Riko => _riko;
    public BranchBird Friend => _friend;
    public BranchBird Rival { get; private set; }
    public BranchBird Watcher => Rival == _riko ? _friend : _riko;

    public GameTable()
    {
        Width = ArtW * U;
        Height = ArtH * U;
        Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 18, 18);
        _back = Put(this, "play_shelf", 0, 0);
        _back.IsHitTestVisible = false;
        Children.Add(Play);
        Children.Add(_birds);
        _evening = Put(this, "play_evening", 0, 0);
        _evening.IsHitTestVisible = false;
        Children.Add(Labels);
        Children.Add(_bubbles);
        _riko = new BranchBird("", 24, BoxY, () => _night, Rng);
        _friend = new BranchBird("friend_", 172, BoxY, () => _night, Rng);
        _birds.Children.Add(_friend.Picture);
        _birds.Children.Add(_riko.Picture);
        Rival = _riko;
        foreach (BranchBird bird in new[] { _riko, _friend })
            bird.Picture.MouseLeftButtonUp += (_, _) =>
            {
                if (bird.IsBusy || Asleep) return;
                bird.Body.ReactToClick();
                RikoSounds.Play(RikoSound.Giggle, bird == _friend ? RikoSounds.FriendPitch : 1);
            };
        _tick.Tick += (_, _) => Live();
        _frames.Tick += (_, _) => Frame();
        Theme.Changed += DrawLight;
        SpecialDay.Changed += () => { if (!_riko.IsBusy) _riko.Rest(); if (!_friend.IsBusy) _friend.Rest(); };
        DrawLight();
    }

    public bool Asleep { get; private set; }

    public void SetRunning(bool running, CancellationToken stop)
    {
        Stop = stop;
        if (running)
        {
            DrawLight();
            _tick.Start();
            _riko.Body.Player.Resume();
            _friend.Body.Player.Resume();
            return;
        }
        _tick.Stop();
        _frames.Stop();
        _tweens.Clear();
        _acting = 0;
        Hush();
        _riko.PlaceAt(_riko.X, _riko.Y);
        _friend.PlaceAt(_friend.X, _friend.Y);
        _riko.Body.Stop();
        _friend.Body.Stop();
    }

    /// <summary>A new scene: the old things go, and whatever was moving is forgotten.</summary>
    public void Clear(string background, CancellationToken stop)
    {
        Stop = stop;
        Play.Children.Clear();
        Labels.Children.Clear();
        _tweens.Clear();
        _acting = 0;
        Hush();
        Show(_back, background);
    }

    /// <summary>Who sits across the table, and who only watches (if it is at home).</summary>
    public void Seat(bool friendPlays, bool friendHome)
    {
        Rival = friendPlays ? _friend : _riko;
        _friend.Picture.Visibility = friendPlays || friendHome ? Visibility.Visible : Visibility.Collapsed;
        Watcher.PlaceAt(WatcherX, TableY);
        Watcher.Body.Face(true);
        Rival.PlaceAt(RivalX, TableY);
        Rival.Body.Face(false);
    }

    public void SeatOnBoxes(double riko, double friend, bool friendHome)
    {
        _friend.Picture.Visibility = friendHome ? Visibility.Visible : Visibility.Collapsed;
        _riko.PlaceAt(riko, BoxY);
        _riko.Body.Face(true);
        _friend.PlaceAt(friend, BoxY);
        _friend.Body.Face(false);
    }

    public void SetMood(bool night, bool asleep, bool focusing)
    {
        string rest = asleep ? "sleep" : focusing ? "read" : "";
        bool changed = night != _night || rest != _riko.Resting;
        if (night != _night) { _night = night; DrawLight(); }
        Asleep = asleep;
        _riko.Resting = rest;
        if (!changed) return;
        if (!_riko.IsBusy) _riko.Rest();
        if (!_friend.IsBusy) _friend.Rest();
    }

    private void DrawLight()
    {
        SkyTime time = Outside.TimeOf(Clock.Now);
        _evening.Opacity = Math.Max(time == SkyTime.Night ? 0.85 : time == SkyTime.Day ? 0 : 0.35, Theme.IsDark ? 0.75 : 0);
    }

    // ------------------------------------------------------------------ moving things

    private void Frame()
    {
        _riko.Frame();
        _friend.Frame();
        foreach (var tween in _tweens.ToArray())
        {
            double t = Math.Min(1, (_clock.Elapsed - tween.From).TotalSeconds / tween.Seconds);
            tween.At(t);
            if (t < 1) continue;
            _tweens.Remove(tween);
            tween.Done.TrySetResult();
        }
        if (_tweens.Count == 0 && _acting == 0) _frames.Stop();
    }

    /// <summary>Calls <paramref name="at"/> with 0 to 1 on every screen frame.</summary>
    public async Task Tween(double seconds, Action<double> at)
    {
        CancellationToken stop = Stop;
        stop.ThrowIfCancellationRequested();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration off = stop.Register(() => done.TrySetCanceled(stop));
        at(0);
        _tweens.Add((_clock.Elapsed, seconds, at, done));
        _frames.Start();
        await done.Task;
        stop.ThrowIfCancellationRequested();
    }

    public async Task Wait(double seconds)
    {
        CancellationToken stop = Stop;
        await Task.Delay(TimeSpan.FromSeconds(seconds), stop);
        stop.ThrowIfCancellationRequested();
    }

    /// <summary>Slides a picture to a place, over a little hill if <paramref name="lift"/> is above 0.</summary>
    public Task Slide(UIElement what, double x, double y, double seconds, double lift = 0)
    {
        double x0 = GetLeft(what) / U, y0 = GetTop(what) / U;
        return Tween(seconds, t =>
        {
            double e = 1 - Math.Pow(1 - t, 3);
            if (lift > 0) e = t;
            SetLeft(what, (x0 + (x - x0) * e) * U);
            SetTop(what, (y0 + (y - y0) * e - lift * 4 * t * (1 - t)) * U);
        });
    }

    /// <summary>Turns a card around: it gets narrow, shows its other side and gets wide again.</summary>
    public async Task Flip(Image card, string side)
    {
        card.RenderTransformOrigin = new Point(0.5, 0.5);
        var narrow = new ScaleTransform();
        card.RenderTransform = narrow;
        bool turned = false;
        await Tween(0.24, t =>
        {
            if (t >= 0.5 && !turned) { turned = true; Show(card, side); }
            narrow.ScaleX = Math.Max(0.04, Math.Abs(1 - 2 * t));
        });
    }

    public Task Fade(UIElement what, double to, double seconds)
    {
        double from = what.Opacity;
        return Tween(seconds, t => what.Opacity = from + (to - from) * t);
    }

    // ------------------------------------------------------------------ the birds

    /// <summary>A bird does something that moves it.</summary>
    public async Task Act(Func<CancellationToken, Task> what)
    {
        CancellationToken stop = Stop;
        _acting++;
        _frames.Start();
        try { await what(stop); }
        finally { if (!stop.IsCancellationRequested) _acting = Math.Max(0, _acting - 1); }
    }

    /// <summary>The same, without waiting for it.</summary>
    public async void Meanwhile(Func<Task> what)
    {
        try { await what(); }
        catch (OperationCanceledException) { }        // you closed the page
    }

    public void Say(BranchBird who, string text, double seconds = 3)
    {
        Hush();
        if (who.Picture.Visibility != Visibility.Visible) return;
        _bubble = SceneBubble.Show(_bubbles, text, who.X * U, (who.Y - 25) * U, Width);
        _hushAt = DateTime.UtcNow.AddSeconds(seconds);
    }

    public void Hush()
    {
        if (_bubble is { } old) _bubbles.Children.Remove(old);
        _bubble = null;
    }

    private void Live()
    {
        if (_bubble is not null && DateTime.UtcNow > _hushAt) Hush();
        if (Asleep) return;
        foreach (BranchBird bird in new[] { _riko, _friend })
            if (!bird.IsBusy && bird.Resting.Length == 0 && bird.Picture.Visibility == Visibility.Visible) bird.Body.TryIdleAct(Pace.Normal, false);
    }
}
