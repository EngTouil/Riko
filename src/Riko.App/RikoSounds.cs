using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Plays the birds' 8-bit sounds. Silent when sounds are off, the volume is 0, a focus session is
/// running, or Windows is in a do-not-disturb state. Remembers when a sound is playing, so Riko
/// doesn't mistake its own chirps for music and start dancing.
/// </summary>
public static class RikoSounds
{
    public const double FriendPitch = 1.3;    // the friend has a higher voice

    private static RikoSettings _settings = new();
    private static readonly Dictionary<(RikoSound, int, double), byte[]> Cache = new();
    private static SoundPlayer? _player;
    private static MemoryStream? _stream;

    /// <summary>Set by the app: is a focus session running?</summary>
    public static Func<bool> IsFocusing { get; set; } = () => false;

    /// <summary>Until this moment, the speakers may be playing our own sound.</summary>
    public static DateTime PlayingUntil { get; private set; }

    public static void Apply(RikoSettings settings) => _settings = settings.Clone();

    /// <summary>Plays a sound if Riko is allowed to make noise right now.</summary>
    public static void Play(RikoSound sound, double pitch = 1.0, bool evenWhenFocusing = false)
    {
        if (DateTime.UtcNow < _songUntil) return;      // one voice at a time: don't talk over the song
        bool focusing = !evenWhenFocusing && IsFocusing();
        if (!SoundRules.MayPlay(_settings, focusing, DesktopSensors.IsQuietTime())) return;
        PlayNow(sound, pitch);
    }

    private static byte[]? _clickWav, _songAtVolume;
    private static int _songVolume = -1;
    private static DateTime _songUntil;

    /// <summary>
    /// Your sound when you click Riko. It plays whenever you click (you asked for it), even if the
    /// 8-bit chirps are off; it has its own switch in Settings.
    /// </summary>
    public static void PlayClick()
    {
        if (!HasSong) return;
        _previewStarted = default;
        try
        {
            _clickWav ??= LoadResource("pack://application:,,,/Assets/riko_click.wav");
            if (_songAtVolume is null || _songVolume != _settings.SongVolume)
            {
                _songVolume = _settings.SongVolume;
                _songAtVolume = Chiptune.AtVolume(_clickWav, _songVolume);
            }
            PlayBytes(_songAtVolume, TimeSpan.FromSeconds(7.2));
            _songUntil = DateTime.UtcNow.AddSeconds(7);
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException)
        {
            // No sound device: stay quiet.
        }
    }

    public static bool HasSong => _settings.ClickSound && _settings.SongVolume > 0;

    /// <summary>Riko stopped singing halfway.</summary>
    public static void StopSong()
    {
        _previewStarted = default;
        _player?.Stop();
        _songUntil = default;
        PlayingUntil = DateTime.UtcNow.AddMilliseconds(400);
    }

    private static byte[] LoadResource(string uri)
    {
        var info = System.Windows.Application.GetResourceStream(new Uri(uri))
                   ?? throw new IOException("The click sound is missing from the app.");
        using Stream stream = info.Stream;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static void PlayBytes(byte[] wav, TimeSpan length)
    {
        _player?.Stop();
        _player?.Dispose();
        _stream?.Dispose();
        _stream = new MemoryStream(wav, writable: false);
        _player = new SoundPlayer(_stream);
        _player.Play();
        PlayingUntil = DateTime.UtcNow + length + TimeSpan.FromMilliseconds(400);
    }

    /// <summary>The ta-da at the end of a focus session. It has its own switch, so it also plays when the chirps are off.</summary>
    public static void PlaySessionEnd()
    {
        if (_settings.EndSound != true || _settings.Volume <= 0 || DesktopSensors.IsQuietTime()) return;
        PlayNow(RikoSound.Fanfare, 1.0);
    }

    /// <summary>The song's volume slider: a second of the song at the new volume.</summary>
    public static void PreviewSong()
    {
        PlayClick();
        DateTime started = DateTime.UtcNow;
        _previewStarted = started;
        var stop = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        stop.Tick += (_, _) =>
        {
            stop.Stop();
            if (_previewStarted == started) StopSong();
        };
        stop.Start();
    }

    private static DateTime _previewStarted;

    /// <summary>Plays a sound ignoring focus and quiet time (the volume slider's preview).</summary>
    public static void Preview(RikoSound sound)
    {
        if (!_settings.Sounds || _settings.Volume <= 0) return;
        PlayNow(sound, 1.0);
    }

    private static void PlayNow(RikoSound sound, double pitch)
    {
        try
        {
            var key = (sound, _settings.Volume, pitch);
            if (!Cache.TryGetValue(key, out byte[]? wav))
            {
                if (Cache.Count > 64) Cache.Clear();   // the volume changed many times
                wav = Chiptune.Wav(sound, _settings.Volume, pitch);
                Cache[key] = wav;
            }

            // One sound at a time; a new one replaces the old one.
            PlayBytes(wav, Chiptune.Length(sound, pitch));
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException)
        {
            // No sound device, or Windows audio is busy: stay quiet.
        }
    }
}
