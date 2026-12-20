using System;
using System.Diagnostics;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Watches the cursor over a bird to notice petting (rest 2 s, then rub). It only samples
/// quickly while the cursor is close to the bird, so it costs nothing the rest of the time.
/// </summary>
public sealed class PetSensor
{
    private readonly PetDetector _detector;
    private readonly Func<PixelRect?> _body;          // the bird's body on screen, or null when it can't be petted
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public event Action? Started;
    public event Action? Stopped;
    public event Action? TooMuch;

    public bool IsPetting => _detector.IsPetting;

    public PetSensor(Func<PixelRect?> body, double minStroke, TimeSpan tooMuchAfter)
    {
        _body = body;
        _detector = new PetDetector(minStroke, tooMuchAfter);
        _timer.Tick += (_, _) => Sample();
    }

    /// <summary>Call from the bird's slow behavior tick: wakes the fast sampling when the cursor is near.</summary>
    public void Check()
    {
        if (_timer.IsEnabled) return;
        if (_body() is { } body && body.Contains(DesktopSensors.CursorPosition())) _timer.Start();
    }

    /// <summary>The bird was grabbed or flew off: forget any petting in progress.</summary>
    public void Reset()
    {
        bool was = _detector.IsPetting;
        _detector.Reset();
        _timer.Stop();
        if (was) Stopped?.Invoke();
    }

    private void Sample()
    {
        PixelPoint cursor = DesktopSensors.CursorPosition();
        PixelRect? body = _body();
        bool inside = body is { } b && b.Contains(cursor);
        switch (_detector.Update(_clock.Elapsed, inside, cursor.X, cursor.Y))
        {
            case PetEvent.Started: Started?.Invoke(); break;
            case PetEvent.Stopped: Stopped?.Invoke(); break;
            case PetEvent.TooMuch: TooMuch?.Invoke(); break;
        }
        if (!_detector.IsWatching) _timer.Stop();   // keeps watching during a short trip off the bird
    }
}
