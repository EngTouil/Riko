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
        bool focusing = !evenWhenFocusing && IsFocusing();
        if (!SoundRules.MayPlay(_settings, focusing, DesktopSensors.IsQuietTime())) return;
        PlayNow(sound, pitch);
    }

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
            _player?.Stop();
            _player?.Dispose();
            _stream?.Dispose();
            _stream = new MemoryStream(wav, writable: false);
            _player = new SoundPlayer(_stream);
            _player.Play();   // asynchronous
            PlayingUntil = DateTime.UtcNow + Chiptune.Length(sound, pitch) + TimeSpan.FromMilliseconds(400);
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException)
        {
            // No sound device, or Windows audio is busy: stay quiet.
        }
    }
}
