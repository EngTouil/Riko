using System;
using System.Windows.Media;

namespace Riko.App;

/// <summary>
/// Ticks once per screen refresh, in step with what you see. Replaces a 16 ms DispatcherTimer:
/// Windows timers tick in ~15.6 ms steps, so that timer sometimes skipped a frame (31 ms),
/// which made movement look uneven ("crunchy"). Only listens while started, so it costs
/// nothing when the bird sits still.
/// </summary>
public sealed class FrameTimer
{
    private bool _running;
    private TimeSpan _lastFrame;

    /// <summary>Called once per displayed frame while running.</summary>
    public event EventHandler? Tick;

    public bool IsEnabled => _running;

    public void Start()
    {
        if (_running) return;
        _running = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnRendering;
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // WPF can raise Rendering more than once for the same frame: tick only once per frame.
        TimeSpan frame = e is RenderingEventArgs r ? r.RenderingTime : TimeSpan.Zero;
        if (frame == _lastFrame && frame != TimeSpan.Zero) return;
        _lastFrame = frame;
        Tick?.Invoke(this, EventArgs.Empty);
    }
}
