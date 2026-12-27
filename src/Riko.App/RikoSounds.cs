using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// The door to everything you hear, except the records. Silent when sounds are off, the volume is 0, a focus session or a
/// game is running, or Windows is in a do-not-disturb state. Call it from the app's own thread; it never waits for the
/// speakers. Remembers when a sound is playing, so Riko doesn't mistake his own chirps for music and start dancing.
/// </summary>
public static class RikoSounds
{
    private static RikoSettings _settings = new();
    private static readonly SoundMixer Mixer = new();
    private static readonly SoundPicker Picker = new(new Random());
    private static readonly QuietBird Alone = new(new Random(), DateTime.UtcNow);
    private static SoundOut? _out;
    private static IReadOnlyDictionary<string, SoundClip[]> _bank = new Dictionary<string, SoundClip[]>();
    private static bool _loaded, _closed;
    private static int _asked;                       // how many sounds were asked for: a button only clicks if nothing else did

    /// <summary>Set by the app: is a focus session running?</summary>
    public static Func<bool> IsFocusing { get; set; } = () => false;

    /// <summary>Until this moment, the speakers may be playing our own sound.</summary>
    public static DateTime PlayingUntil { get; private set; }

    /// <summary>How loud the sounds in his room are right now, 0 to 1. They go on for long, so music may play over them.</summary>
    public static float RoomPeak => _around.Count > 0 ? Mixer.Peak : 0;

    public static void Apply(RikoSettings settings)
    {
        _settings = settings.Clone();
        double volume = SoundRules.Loudness(_settings.Volume);
        Mixer.SetVolume(SoundGroup.Small, volume);
        Mixer.SetVolume(SoundGroup.Room, volume);
        Mixer.SetVolume(SoundGroup.Song, SoundRules.Loudness(_settings.SongVolume));
        if (!_settings.Sounds) Around(default);
        if (!_settings.Sounds && _settings.EndSound != true) Mixer.Stop(SoundGroup.Small);
        else Load();
        if (!_settings.ClickSound) StopSong();
    }

    /// <summary>Reads the sounds in the background, the first time they are switched on.</summary>
    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        Dispatcher app = Dispatcher.CurrentDispatcher;
        Task.Run(() =>
        {
            var bank = Resource("riko-sounds.bin") is { } bytes ? SoundBank.Read(new MemoryStream(bytes)) : _bank;
            app.BeginInvoke(() => _bank = bank);
        });
    }

    /// <summary>A file inside the app. Null: it isn't there (the sounds are not in the source code on GitHub, see README).</summary>
    private static byte[]? Resource(string name)
    {
        try
        {
            if (Application.GetResourceStream(new Uri("pack://application:,,,/Assets/" + name)) is not { } info) return null;
            using Stream stream = info.Stream;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
        catch (IOException) { return null; }
    }

    private static bool MayPlay(bool focusing) => !_closed && !GameGuard.IsGameRunning && SoundRules.MayPlay(_settings, focusing, IsQuietTime);

    private static bool _quietTime;
    private static long _quietAsked = -5000;

    /// <summary>Windows is asked once a second at most: footsteps come much faster.</summary>
    private static bool IsQuietTime
    {
        get
        {
            if (Environment.TickCount64 - _quietAsked < 1000) return _quietTime;
            _quietAsked = Environment.TickCount64;
            return _quietTime = DesktopSensors.IsQuietTime();
        }
    }

    // ------------------------------------------------------------------ small sounds

    /// <summary>Plays a sound if Riko is allowed to make noise right now.</summary>
    /// <param name="friend">From the friend's beak: her own, higher voice.</param>
    public static void Play(RikoSound sound, bool friend = false)
    {
        _asked++;
        if (MayPlay(IsFocusing() && (SoundList.IsBird(sound) || !JustPressed))) PlayNow(sound, friend);
    }

    /// <summary>What a bird on the desktop does by itself: rarely heard, unless you just played with it.</summary>
    public static void PlayAlone(RikoSound sound, bool friend = false)
    {
        if (MayPlay(IsFocusing()) && Alone.MayPlay(DateTime.UtcNow)) PlayNow(sound, friend);
    }

    /// <summary>You clicked, carried or petted a bird on the desktop: for a moment you hear what it does.</summary>
    public static void Touched() => Alone.Touched(DateTime.UtcNow);

    private static void PlayNow(RikoSound sound, bool friend = false)
    {
        SoundInfo info = SoundList.Of(sound);
        if (info.Voice && DateTime.UtcNow < _songUntil) return;         // he has only one beak
        string name = friend && _bank.ContainsKey("friend" + info.Clip) ? "friend" + info.Clip : info.Clip;
        double pitch = friend && info.Voice && name == info.Clip ? 1.25 : 1;
        if (!_bank.TryGetValue(name, out SoundClip[]? takes) || !Picker.MayPlay(name, info.Rest, Environment.TickCount64)) return;
        SoundClip clip = takes[Picker.Take(name, takes.Length)];
        pitch *= Picker.Pitch(info.Wobble);
        Mixer.Play(clip, SoundGroup.Small, info.Gain, pitch, info.Copies);
        Hear(clip.Seconds / pitch);
    }

    private static void Hear(double seconds)
    {
        if (_closed) return;
        DateTime end = DateTime.UtcNow.AddSeconds(seconds + 0.5);
        if (end > PlayingUntil) PlayingUntil = end;
        _out ??= new SoundOut(SoundMixer.Rate, piece => Mixer.Mix(piece), () => Mixer.IsSilent, Mixer.Forget);
        _out.Wake();
    }

    /// <summary>The music box at the end of a focus session. It has its own switch, so it also plays when the sounds are off.</summary>
    public static void PlaySessionEnd()
    {
        if (_settings.EndSound == true && _settings.Volume > 0 && !IsQuietTime && !GameGuard.IsGameRunning) PlayNow(RikoSound.Done);
    }

    /// <summary>The volume slider: also while you focus.</summary>
    public static void Preview()
    {
        _asked++;
        if (_settings.Volume > 0 && (_settings.Sounds || _settings.EndSound == true)) PlayNow(_settings.Sounds ? RikoSound.Chirp : RikoSound.Success);
    }

    // ------------------------------------------------------------------ his song

    private static SoundClip? _song;
    private static DateTime _songUntil;
    private static int _songNumber;

    public static bool HasSong => _settings.ClickSound && _settings.SongVolume > 0;

    /// <summary>
    /// Your sound when you click Riko. It plays whenever you click (you asked for it), even if the other sounds are off;
    /// it has its own switch in Settings.
    /// </summary>
    public static void PlayClick()
    {
        _asked++;
        if (!HasSong || _closed || GameGuard.IsGameRunning) return;
        _song ??= Resource("riko_click.wav") is { } wav ? SoundClip.FromWav("song", wav) : null;
        if (_song is null) return;
        _songNumber++;
        _songUntil = DateTime.UtcNow.AddSeconds(_song.Seconds);
        Mixer.Play(_song, SoundGroup.Song, copies: 1);
        Hear(_song.Seconds);
    }

    /// <summary>Riko stopped singing halfway.</summary>
    public static void StopSong()
    {
        _songNumber++;
        if (_songUntil == default) return;
        _songUntil = default;
        Mixer.Stop(SoundGroup.Song, 0.12);
        PlayingUntil = DateTime.UtcNow.AddMilliseconds(500);
    }

    /// <summary>The song's volume slider: two seconds of the song at the new volume.</summary>
    public static void PreviewSong()
    {
        PlayClick();
        int mine = _songNumber;
        Pixels.After(2.2, () => { if (_songNumber == mine) StopSong(); });
    }

    // ------------------------------------------------------------------ in his room: rain, the fire, the fish tank

    /// <summary>What goes on in the room you look at.</summary>
    public readonly record struct RoomNoise(bool Rain, bool Fire, bool Tank);

    private static readonly List<string> _around = new();

    /// <summary>Call it again and again while you see the room, with <c>default</c> when you don't. Slowly in, slowly out.</summary>
    public static void Around(RoomNoise now)
    {
        bool may = now != default && _settings.RoomSounds && MayPlay(IsFocusing()) && _bank.Count > 0 && DesktopSensors.IdleTime() < TimeSpan.FromMinutes(2);
        Turn("rain", may && now.Rain, 0.40);
        Turn("fire", may && now.Fire, 0.36);
        Turn("tank", may && now.Tank, 0.22);

        static void Turn(string name, bool on, double gain)
        {
            if (on == _around.Contains(name)) return;
            if (!on)
            {
                _around.Remove(name);
                Mixer.Stop(SoundGroup.Room, 1.2, name);
            }
            else if (_bank.TryGetValue(name, out SoundClip[]? takes))
            {
                _around.Add(name);
                Mixer.Play(takes[0], SoundGroup.Room, gain, copies: 1, fadeIn: 2);
                Hear(0);
            }
        }
    }

    // ------------------------------------------------------------------ every button

    private static object? _justChosen;
    private static long _pressedAt = -5000;
    private static int? _askedAtPress;             // a tab turns its page before it says that it was clicked

    /// <summary>You are pressing something right now. What you press answers, also while you focus; only the birds are quiet then.</summary>
    private static bool JustPressed => Environment.TickCount64 - _pressedAt < 600 || Mouse.LeftButton == MouseButtonState.Pressed;

    /// <summary>
    /// Every button, tab, switch and slider of the app gets a sound here, once. If what the button does has a sound of its
    /// own (buying, a letter, a game piece), you hear that one instead. Anything else with a hand cursor clicks too.
    /// </summary>
    public static void ListenToButtons()
    {
        EventManager.RegisterClassHandler(typeof(ToggleButton), ToggleButton.CheckedEvent, new RoutedEventHandler((s, _) => _justChosen = s));
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is RepeatButton) return;
            _pressedAt = Environment.TickCount64;
            RikoSound sound = s switch
            {
                RadioButton choice => ReferenceEquals(_justChosen, choice) ? RikoSound.SwitchOn : RikoSound.Click,      // chosen now, or it already was
                ToggleButton { IsChecked: true } => RikoSound.SwitchOn,
                ToggleButton => RikoSound.SwitchOff,
                _ => RikoSound.Click,
            };
            _justChosen = null;
            Unless(sound, (DispatcherObject)s);
        }));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) => (_pressedAt, _askedAtPress) = (Environment.TickCount64, _asked)), true);
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) => _pressedAt = Environment.TickCount64), true);
        EventManager.RegisterClassHandler(typeof(MainWindow), UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            for (var at = e.OriginalSource as DependencyObject; at is not null and not Window; at = at is Visual ? VisualTreeHelper.GetParent(at) ?? LogicalTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
            {
                if (at is ButtonBase) return;                       // it has its own click
                if (at is not FrameworkElement { Cursor: { } cursor }) continue;
                if (cursor == Cursors.Hand) Unless(RikoSound.Click, at);
                return;
            }
        }), true);
        EventManager.RegisterClassHandler(typeof(Slider), Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, _) => Unless(RikoSound.Click, (DispatcherObject)s)));
    }

    /// <summary>This sound, unless the click brings one of its own.</summary>
    private static void Unless(RikoSound sound, DispatcherObject from)
    {
        int before = _askedAtPress ?? _asked;
        _askedAtPress = null;
        from.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (_asked == before) Play(sound); });
    }

    /// <summary>A game starts or Riko goes away: everything stops at once.</summary>
    public static void Hush()
    {
        _around.Clear();
        _songUntil = default;
        Mixer.StopAll();
    }

    /// <summary>The app closes.</summary>
    public static void Close()
    {
        _closed = true;
        Mixer.StopAll();
        _out?.Dispose();
        _out = null;
    }
}
