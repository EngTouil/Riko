namespace Riko.Core;

/// <summary>Riko's little sounds. All of them are made in code; there are no sound files.</summary>
public enum RikoSound { LandingChirp, WingFlaps, Giggle, HappyTrill, SleepyPeep, Pop, Fanfare, Tick, Tab, Bell }

/// <summary>
/// An 8-bit style synthesizer: square waves and noise, like an old game console.
/// Produces small WAV files in memory.
/// </summary>
public static class Chiptune
{
    public const int SampleRate = 22050;
    private const double Loudest = 0.32;      // square waves are loud: even 100% volume stays gentle

    /// <summary>
    /// A ready-to-play WAV file. <paramref name="volume"/> is 0–100, <paramref name="pitch"/>
    /// multiplies every note (the friend uses a higher voice).
    /// </summary>
    public static byte[] Wav(RikoSound sound, int volume, double pitch = 1.0)
    {
        float[] samples = Render(sound, pitch);
        double gain = Math.Clamp(volume, 0, 100) / 100.0 * Loudest;
        return ToWav(samples, gain);
    }

    /// <summary>How long a sound lasts.</summary>
    public static TimeSpan Length(RikoSound sound, double pitch = 1.0) =>
        TimeSpan.FromSeconds(Render(sound, pitch).Length / (double)SampleRate);

    private static float[] Render(RikoSound sound, double p)
    {
        var s = new List<float>();
        switch (sound)
        {
            case RikoSound.LandingChirp:            // a quick rising "chirp-chip"
                Sweep(s, 1800 * p, 2500 * p, 0.06, 0.5);
                Rest(s, 0.02);
                Tone(s, 2700 * p, 0.04, 0.5);
                break;
            case RikoSound.WingFlaps:               // three soft fluttery puffs
                for (int i = 0; i < 3; i++)
                {
                    Noise(s, 0.03, 0.55, seed: i);
                    Rest(s, 0.045);
                }
                break;
            case RikoSound.Giggle:                  // "hee-hee-hee-hee", a little lower each time
                for (int i = 0; i < 4; i++)
                {
                    Tone(s, (1750 - i * 90) * p, 0.05, 0.25);
                    Rest(s, 0.035);
                }
                break;
            case RikoSound.HappyTrill:              // fast warble that ends going up
                for (int i = 0; i < 6; i++) Tone(s, (i % 2 == 0 ? 2000 : 2600) * p, 0.03, 0.5);
                Sweep(s, 2200 * p, 3000 * p, 0.07, 0.5);
                break;
            case RikoSound.SleepyPeep:              // a soft yawning "peeeep" sliding down
                Sweep(s, 950 * p, 480 * p, 0.28, 0.25, softness: 0.6);
                break;
            case RikoSound.Tick:                    // a tiny soft click (switches)
                Sweep(s, 1100 * p, 700 * p, 0.018, 0.5, softness: 0.8);
                break;
            case RikoSound.Tab:                     // a short "chip" (another page)
                Sweep(s, 1500 * p, 2100 * p, 0.04, 0.4, softness: 0.5);
                break;
            case RikoSound.Pop:                     // a bubbly pop
                Sweep(s, 650 * p, 160 * p, 0.05, 0.5);
                break;
            case RikoSound.Bell:                    // ding, ding... each one fades away
                foreach (double loud in new[] { 1.0, 0.6 })
                {
                    int start = s.Count;
                    Sweep(s, 2350 * p, 2340 * p, 0.22, 0.5, softness: 0.85);
                    for (int i = start; i < s.Count; i++) s[i] *= (float)(loud * Math.Exp(-(i - start) / (SampleRate * 0.07)));
                }
                break;
            case RikoSound.Fanfare:                 // ta-da: C E G C
                Tone(s, 1047 * p, 0.09, 0.5);
                Tone(s, 1319 * p, 0.09, 0.5);
                Tone(s, 1568 * p, 0.09, 0.5);
                Rest(s, 0.03);
                Tone(s, 2093 * p, 0.24, 0.5);
                break;
        }
        return s.ToArray();
    }

    // ---------------------------------------------------------------- building blocks

    private static void Tone(List<float> s, double freq, double seconds, double duty) =>
        Sweep(s, freq, freq, seconds, duty);

    /// <summary>A square wave gliding from one pitch to another, with a short fade in and out.</summary>
    private static void Sweep(List<float> s, double from, double to, double seconds, double duty, double softness = 0)
    {
        int n = (int)(seconds * SampleRate);
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double u = (double)i / n;
            double freq = from + (to - from) * u;
            phase += freq / SampleRate;
            double square = (phase % 1.0) < duty ? 1.0 : -1.0;
            // A softer sound blends in a triangle wave.
            double triangle = 4 * Math.Abs((phase % 1.0) - 0.5) - 1;
            double value = square * (1 - softness) + triangle * softness;
            s.Add((float)(value * Envelope(i, n)));
        }
    }

    /// <summary>A puff of smoothed noise (wing flaps).</summary>
    private static void Noise(List<float> s, double seconds, double level, int seed)
    {
        var rng = new Random(1234 + seed);   // the same puff every time
        int n = (int)(seconds * SampleRate);
        double smooth = 0;
        for (int i = 0; i < n; i++)
        {
            smooth = smooth * 0.7 + (rng.NextDouble() * 2 - 1) * 0.3;   // takes the hiss out
            s.Add((float)(smooth * 2.2 * level * Envelope(i, n)));
        }
    }

    private static void Rest(List<float> s, double seconds) => s.AddRange(new float[(int)(seconds * SampleRate)]);

    /// <summary>Fades the first and last few milliseconds, so notes don't click.</summary>
    private static double Envelope(int i, int n)
    {
        int edge = Math.Min(n / 4, SampleRate / 250);   // 4 ms
        if (edge == 0) return 1;
        if (i < edge) return (double)i / edge;
        if (i > n - edge) return (double)(n - i) / edge;
        return 1;
    }

    /// <summary>A copy of a 16-bit WAV file at another volume (0–100).</summary>
    public static byte[] AtVolume(byte[] wav, int volume)
    {
        if (volume >= 100) return wav;
        byte[] copy = (byte[])wav.Clone();
        double gain = Math.Pow(Math.Clamp(volume, 0, 100) / 100.0, 1.6);   // ears hear loudness, not numbers: half way feels like half
        // Find the "data" part; everything before it is the description of the sound.
        int at = 12;
        while (at + 8 <= copy.Length)
        {
            int size = BitConverter.ToInt32(copy, at + 4);
            if (copy[at] == 'd' && copy[at + 1] == 'a' && copy[at + 2] == 't' && copy[at + 3] == 'a')
            {
                int end = (int)Math.Min(copy.Length, at + 8L + size);
                for (int i = at + 8; i + 1 < end; i += 2)
                    BitConverter.TryWriteBytes(copy.AsSpan(i, 2), (short)(BitConverter.ToInt16(copy, i) * gain));
                break;
            }
            if (size < 0) break;
            at += 8 + size + (size & 1);
        }
        return copy;
    }

    /// <summary>16-bit mono PCM in a standard WAV container.</summary>
    public static byte[] ToWav(float[] samples, double gain)
    {
        int dataBytes = samples.Length * 2;
        using var stream = new MemoryStream(44 + dataBytes);
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray());
        w.Write(16);                    // format chunk size
        w.Write((short)1);              // PCM
        w.Write((short)1);              // mono
        w.Write(SampleRate);
        w.Write(SampleRate * 2);        // bytes per second
        w.Write((short)2);              // bytes per sample
        w.Write((short)16);             // bits per sample
        w.Write("data"u8.ToArray());
        w.Write(dataBytes);
        foreach (float sample in samples)
            w.Write((short)Math.Round(Math.Clamp(sample * gain, -1, 1) * short.MaxValue));
        w.Flush();
        return stream.ToArray();
    }
}

/// <summary>When Riko is allowed to make a sound.</summary>
public static class SoundRules
{
    /// <summary>
    /// Sounds are on and audible, no focus session is running, and Windows isn't in a
    /// do-not-disturb state (presentation, fullscreen, quiet hours).
    /// </summary>
    public static bool MayPlay(RikoSettings settings, bool focusing, bool windowsQuiet) =>
        settings.Sounds && settings.Volume > 0 && !focusing && !windowsQuiet;
}
