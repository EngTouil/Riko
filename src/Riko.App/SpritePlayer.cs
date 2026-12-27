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
/// (for the breathing loop that is about 8 times every 2.4 seconds), which keeps CPU use near zero.
/// </summary>
public sealed class SpritePlayer
{
    private sealed record Clip(AnimationInfo Info, BitmapSource[] Frames, IReadOnlyList<FrameRun> Runs);

    private readonly Image _image;
    private readonly SpriteManifest _manifest;
    private readonly Func<string, BitmapSource[]> _frames;
    private readonly Dictionary<string, Clip> _clips = new();   // built the first time each animation plays
    private readonly DispatcherTimer _timer;
    private int _version;
    private Clip? _current;
    private int _run;
    private readonly System.Diagnostics.Stopwatch _shown = new();   // how long the current picture has been up
    private bool _quietly;
    private int _late;             // milliseconds the pictures are behind; the next ones catch up, so singing stays on the music
    /// <summary>A picture is shown: which animation, from which moment to which (milliseconds from its start).</summary>
    public event Action<string, int, int>? Shown;

    private Action? _onFinished;   // set for animations that play once instead of looping

    public string? CurrentName { get; private set; }
    public AnimationInfo Current => _current?.Info ?? throw new InvalidOperationException("Nothing is playing.");

    /// <param name="frames">Gives the (shared, cached) frames of an animation by name.</param>
    public SpritePlayer(Image image, SpriteManifest manifest, Func<string, BitmapSource[]> frames)
    {
        _image = image;
        _manifest = manifest;
        _frames = frames;
        _timer = new DispatcherTimer(DispatcherPriority.Render);
        _timer.Tick += (_, _) => Advance();
    }

    public bool Has(string name) => _manifest.Animations.ContainsKey(name);

    /// <summary>True while a play-once animation (touchdown, stretch) is running.</summary>
    public bool IsPlayingOnce => _onFinished is not null;

    /// <summary>
    /// Starts an animation from its first frame. Loops, unless <paramref name="onFinished"/> is given:
    /// then it plays once and calls it. A looping animation that is already playing is left alone.
    /// </summary>
    /// <param name="keepPlace">Continue at the same moment of the loop (the head moves, the breathing goes on).</param>
    public void Play(string name, Action? onFinished = null, bool keepPlace = false)
    {
        if (CurrentName == name && onFinished is null && _onFinished is null) return;
        Clip clip = GetClip(name);
        int start = 0;
        if (keepPlace && _current is not null && _onFinished is null && onFinished is null)
        {
            int elapsed = (int)_shown.ElapsedMilliseconds;
            for (int i = 0; i < _run; i++) elapsed += _current.Runs[i].Ms;
            start = FrameRuns.RunAt(clip.Runs, elapsed);
        }
        CurrentName = name;
        _current = clip;
        _onFinished = onFinished;
        _run = start;
        _late = 0;
        _quietly = start > 0;            // the loop only goes on in another position
        ShowRun();
        _quietly = false;
    }

    /// <summary>How long an animation takes, in milliseconds.</summary>
    public int LengthMs(string name)
    {
        int total = 0;
        foreach (FrameRun run in GetClip(name).Runs) total += run.Ms;
        return total;
    }

    private Clip GetClip(string name)
    {
        if (_version != SpriteAssets.Version)      // some clothes were put away: don't keep their pictures alive
        {
            _version = SpriteAssets.Version;
            _clips.Clear();
        }
        if (_clips.TryGetValue(name, out var clip)) return clip;
        if (!_manifest.Animations.TryGetValue(name, out var info))
            throw new ArgumentException($"No animation named '{name}' in birds.json.", nameof(name));
        clip = new Clip(info, _frames(name), FrameRuns.From(info.Order, info.Ms, _manifest.Fps));
        _clips[name] = clip;
        return clip;
    }

    public void Pause() => _timer.Stop();

    /// <summary>A play-once animation ends right now, as if it had played to its last picture.</summary>
    public void Finish()
    {
        if (_onFinished is not { } done) return;
        _onFinished = null;
        _timer.Stop();
        done();
    }

    public void Resume()
    {
        if (_current is null) return;
        _quietly = true;                 // the same picture again
        ShowRun();
        _quietly = false;
    }

    private void Advance()
    {
        if (_current is null) return;
        _late = Math.Clamp(_late + (int)_shown.ElapsedMilliseconds - _current.Runs[_run].Ms, 0, 500);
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
        _shown.Restart();

        _timer.Stop();
        if (clip.Runs.Count > 1 || _onFinished is not null)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, run.Ms - _late));
            _timer.Start();
        }
        if (Shown is not { } shown || _quietly) return;
        int from = 0;
        for (int i = 0; i < _run; i++) from += clip.Runs[i].Ms;
        shown(CurrentName!, from, from + run.Ms);
    }
}
