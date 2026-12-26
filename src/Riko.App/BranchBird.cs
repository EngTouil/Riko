using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>
/// One of the two birds on the branch. What it does takes time, so the moves are tasks: the scene can write
/// "fly there, then turn, then peck" line by line. Positions are in small pixels (the feet).
/// </summary>
internal sealed class BranchBird
{
    private const double FlySpeed = 62, WalkSpeed = 13;

    private readonly string _prefix;
    private readonly Func<bool> _night;
    private readonly Func<string, string>? _dress;
    private Func<double, bool>? _move;               // one frame of the current move; true when it is finished
    private Action? _arrived;
    private readonly System.Diagnostics.Stopwatch _clock = new();

    public Image Picture { get; } = new() { Stretch = Stretch.Fill, Cursor = Cursors.Hand };
    public BirdAnimator Body { get; }
    public double X { get; private set; }
    public double Y { get; private set; }

    /// <summary>What it shows when nothing else happens. Empty: just sitting and breathing.</summary>
    public string Resting { get; set; } = "";
    public bool IsMoving => _move is not null;
    public bool IsBusy => IsMoving || Body.Player.IsPlayingOnce;

    public BranchBird(string prefix, double x, double y, Func<bool> night, Random rng, Func<string, string>? dress = null)
    {
        _prefix = prefix;
        _night = night;
        _dress = dress;                   // the shop decides itself what it wears
        X = x;
        Y = y;
        RenderOptions.SetBitmapScalingMode(Picture, BitmapScalingMode.NearestNeighbor);
        Body = new BirdAnimator(Picture, Name, Layout, Rest, rng);
        Rest();
    }

    private string Name(string name) => _dress is { } dress ? dress(_prefix + name) : SpecialDay.Dress(_prefix + name, _night());

    private void Layout()
    {
        AnimationInfo info = Body.Player.Current;
        Picture.Width = info.FrameWidth * U;
        Picture.Height = info.FrameHeight * U;
        Canvas.SetLeft(Picture, Math.Round(X * U) - (Body.FacingRight ? info.FrameWidth - info.AnchorX : info.AnchorX) * U);
        Canvas.SetTop(Picture, Math.Round(Y * U) - info.AnchorY * U);
        Picture.RenderTransformOrigin = new Point(0.5, 0.5);
        Picture.RenderTransform = new ScaleTransform(Body.FacingRight ? -1 : 1, 1);
    }

    public void Rest()
    {
        if (!IsMoving) Body.PlayLoop(Resting.Length > 0 ? Resting : Body.IdleAnimation);
    }

    /// <summary>Is the mouse (in small pixels) on it?</summary>
    public bool Contains(double x, double y) => Math.Abs(x - X) < 9 && y > Y - 22 && y < Y + 1;

    /// <summary>Puts it somewhere at once, and forgets what it was doing.</summary>
    public void PlaceAt(double x, double y)
    {
        _move = null;
        _arrived = null;
        X = x;
        Y = y;
        Rest();
        Layout();
    }

    /// <summary>Every screen frame while something moves.</summary>
    public void Frame()
    {
        if (_move is not { } move) return;
        if (move(_clock.Elapsed.TotalSeconds))
        {
            _move = null;
            Action? arrived = _arrived;
            _arrived = null;
            Rest();
            arrived?.Invoke();
        }
        Layout();
    }

    private Task Moving(Func<double, bool> move, CancellationToken stop)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenRegistration off = stop.Register(() => done.TrySetCanceled(stop));
        _arrived = () => { off.Dispose(); done.TrySetResult(); };
        _clock.Restart();
        _move = move;
        return done.Task;
    }

    /// <summary>Looks, jumps, flies there and lands.</summary>
    public async Task FlyTo(double x, double y, CancellationToken stop, bool land = true)
    {
        var path = new FlightPath(new PixelPoint((int)(X * U), (int)(Y * U)), new PixelPoint((int)(x * U), (int)(y * U)), FlySpeed * U);
        double leaves = Body.TakeOff(x > X);
        await Moving(t =>
        {
            t -= leaves;
            if (t < 0) return false;
            if (path.IsFinished(t))
            {
                X = x;
                Y = y;
                return true;
            }
            PixelPoint p = path.PositionAt(t);
            X = p.X / (double)U;
            Y = land ? Math.Max(24, p.Y / (double)U) : p.Y / (double)U;
            Body.InAir(t, (int)(Y * U), U);
            if (land && path.DurationSeconds - t < 0.35) Body.PlayLoop("land");
            return false;
        }, stop);
        if (land) await Do("touchdown", stop);
    }

    public async Task WalkTo(double x, CancellationToken stop, bool hop = false)
    {
        if (Math.Abs(x - X) < 1) return;
        await TurnTo(x > X, stop);
        double from = X, seconds = Math.Max(0.2, Math.Abs(x - X) / (hop ? WalkSpeed * 1.5 : WalkSpeed));
        Task walk = Moving(t =>
        {
            X = from + (x - from) * Math.Min(1, t / seconds);
            return t >= seconds;
        }, stop);
        Body.PlayLoop(hop ? "hop" : "walk");
        await walk;
    }

    /// <summary>Its part of a chase: a wild loop above the branch, and back.</summary>
    public async Task Chase(ChasePath path, CancellationToken stop)
    {
        Body.Fly(path.HorizontalDirectionAt(0.6) >= 0);
        double home = Y;
        await Moving(t =>
        {
            if (path.IsFinished(t))
            {
                Y = home;
                return true;
            }
            PixelPoint p = path.PositionAt(t);
            X = p.X / (double)U;
            Y = Math.Max(23, p.Y / (double)U);
            int way = path.HorizontalDirectionAt(t);
            if (way != 0 && way > 0 != Body.FacingRight) Body.TurnInAir(way > 0);
            Body.InAir(t, (int)(Y * U), U);
            if (path.IsLanding(t)) Body.PlayLoop("land");
            return false;
        }, stop);
        await Do("touchdown", stop);
    }

    /// <summary>Plays one animation and waits for it.</summary>
    public async Task Do(string animation, CancellationToken stop)
    {
        string name = Name(animation);
        if (!Body.Player.Has(name)) return;
        Body.PlayOnce(animation);
        // By the clock: a click may put another animation in its place, and then this one never "ends".
        await Task.Delay(Body.Player.LengthMs(name) + 40, stop);
    }

    public async Task TurnTo(bool right, CancellationToken stop)
    {
        if (Body.FacingRight == right) return;
        int ms = Body.Player.LengthMs(Name("turn"));
        Body.TurnTo(right);
        await Task.Delay(ms + 40, stop);
    }
}
