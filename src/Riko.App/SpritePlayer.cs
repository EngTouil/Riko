using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// Plays sprite-sheet animations on an Image. The timer only wakes up when the picture changes
/// (for the idle loop that is about 5 times every 2 seconds), which keeps CPU use near zero.
/// </summary>
public sealed class SpritePlayer
{
    private sealed record Clip(AnimationInfo Info, BitmapSource[] Frames, IReadOnlyList<FrameRun> Runs);

    private readonly Image _image;
    private readonly Dictionary<string, Clip> _clips = new();
    private readonly DispatcherTimer _timer;
    private readonly TimeSpan _tick;
    private Clip? _current;
    private int _run;
    private Action? _onFinished;   // set for animations that play once instead of looping

    public string? CurrentName { get; private set; }
    public AnimationInfo Current => _current?.Info ?? throw new InvalidOperationException("Nothing is playing.");

    public SpritePlayer(Image image, SpriteManifest manifest, Func<string, BitmapSource> loadSheet)
    {
        _image = image;
        _tick = TimeSpan.FromSeconds(1.0 / Math.Max(1, manifest.Fps));

        foreach (var (name, info) in manifest.Animations)
        {
            BitmapSource sheet = loadSheet(info.Sheet);
            var frames = new BitmapSource[info.Frames];
            for (int i = 0; i < info.Frames; i++)
            {
                var frame = new CroppedBitmap(sheet, new Int32Rect(i * info.FrameWidth, 0, info.FrameWidth, info.FrameHeight));
                frame.Freeze();
                frames[i] = frame;
            }
            _clips[name] = new Clip(info, frames, FrameRuns.FromOrder(info.Order));
        }

        _timer = new DispatcherTimer(DispatcherPriority.Render);
        _timer.Tick += (_, _) => Advance();
    }

    public bool Has(string name) => _clips.ContainsKey(name);

    /// <summary>True while a play-once animation (touchdown, stretch) is running.</summary>
    public bool IsPlayingOnce => _onFinished is not null;

    /// <summary>
    /// Starts an animation from its first frame. Loops, unless <paramref name="onFinished"/> is given:
    /// then it plays once and calls it. A looping animation that is already playing is left alone.
    /// </summary>
    public void Play(string name, Action? onFinished = null)
    {
        if (CurrentName == name && onFinished is null && _onFinished is null) return;
        if (!_clips.TryGetValue(name, out var clip))
            throw new ArgumentException($"No animation named '{name}' in riko_sprites.json.", nameof(name));
        CurrentName = name;
        _current = clip;
        _onFinished = onFinished;
        _run = 0;
        ShowRun();
    }

    public void Pause() => _timer.Stop();

    public void Resume()
    {
        if (_current is not null) ShowRun();
    }

    private void Advance()
    {
        if (_current is null) return;
        if (_onFinished is not null && _run == _current.Runs.Count - 1)
        {
            Action done = _onFinished;
            _onFinished = null;
            _timer.Stop();
            done();
            return;
        }
        _run = (_run + 1) % _current.Runs.Count;
        ShowRun();
    }

    private void ShowRun()
    {
        var clip = _current!;
        FrameRun run = clip.Runs[_run];
        _image.Source = clip.Frames[run.Frame];

        _timer.Stop();
        if (clip.Runs.Count > 1 || _onFinished is not null)
        {
            _timer.Interval = _tick * run.Ticks;
            _timer.Start();
        }
    }
}
