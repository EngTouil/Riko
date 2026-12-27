using System.Text;

namespace Riko.Core;

/// <summary>One recording: mono, 16 bit. Loops: it plays round and round until it is stopped.</summary>
public sealed record SoundClip(string Name, short[] Samples, int Rate, bool Loops = false)
{
    public double Seconds => Samples.Length / (double)Rate;

    /// <summary>Reads a plain 16-bit WAV file. Null: it isn't one.</summary>
    public static SoundClip? FromWav(string name, byte[] wav)
    {
        if (wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE") return null;
        int channels = 0, rate = 0, bits = 0;
        for (long at = 12; at + 8 <= wav.Length;)
        {
            string part = Encoding.ASCII.GetString(wav, (int)at, 4);
            long size = BitConverter.ToUInt32(wav, (int)at + 4), body = at + 8;
            if (part == "fmt " && body + 16 <= wav.Length)
            {
                channels = BitConverter.ToInt16(wav, (int)body + 2);
                rate = BitConverter.ToInt32(wav, (int)body + 4);
                bits = BitConverter.ToInt16(wav, (int)body + 14);
            }
            else if (part == "data")
            {
                if (bits != 16 || channels is < 1 or > 2 || rate <= 0) return null;
                int count = (int)(Math.Min(size, wav.Length - body) / 2 / channels);
                var samples = new short[count];
                for (int i = 0; i < count; i++) samples[i] = BitConverter.ToInt16(wav, (int)body + i * 2 * channels);
                return new SoundClip(name, samples, rate);
            }
            at = body + size + (size & 1);
        }
        return null;
    }
}

/// <summary>All the small sounds, in one file inside the app (made by art/sound/make_sounds.py).</summary>
public static class SoundBank
{
    private const string Mark = "RIKOSND1";

    /// <summary>Name to its variations. Anything wrong with the file: what could be read so far, never an error.</summary>
    public static IReadOnlyDictionary<string, SoundClip[]> Read(Stream file)
    {
        var found = new Dictionary<string, List<SoundClip>>();
        try
        {
            using var r = new BinaryReader(file, Encoding.ASCII);
            if (Encoding.ASCII.GetString(r.ReadBytes(Mark.Length)) == Mark)
            {
                for (int left = r.ReadInt32(); left > 0; left--)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                    bool loops = r.ReadByte() != 0;
                    int rate = r.ReadInt32(), count = r.ReadInt32();
                    if (rate is < 8000 or > 96000 || count is < 1 or > 10_000_000) break;
                    byte[] bytes = r.ReadBytes(count * 2);
                    if (bytes.Length < count * 2) break;
                    var samples = new short[count];
                    Buffer.BlockCopy(bytes, 0, samples, 0, bytes.Length);
                    if (!found.TryGetValue(name, out var list)) found[name] = list = new();
                    list.Add(new SoundClip(name, samples, rate, loops));
                }
            }
        }
        catch (Exception e) when (e is IOException or ArgumentException) { }
        return found.ToDictionary(p => p.Key, p => p.Value.ToArray());
    }
}

/// <summary>What a sound belongs to. Each has its own volume, and can be stopped alone.</summary>
public enum SoundGroup { Small, Song, Room }

/// <summary>
/// Adds the playing sounds together, so a new one never cuts off the one before. Only numbers: no speakers in here.
/// The app adds sounds from its own thread, the player asks for the next piece from another one.
/// Nothing starts or stops with a click: whatever has to go fades out in a few milliseconds.
/// </summary>
public sealed class SoundMixer
{
    public const int Rate = 44100;
    /// <summary>More than this at once is only noise: then the oldest makes room.</summary>
    public const int MaxVoices = 8;
    private const double QuickFade = 0.012, Knee = 0.6;

    private sealed class Voice
    {
        public required SoundClip Clip;
        public required SoundGroup Group;
        public required double Step, Gain;
        public double At, Level, LevelStep;     // Level goes from 0 to 1 and back
        public bool Leaving;
    }

    private readonly object _lock = new();
    private readonly List<Voice> _voices = new();
    private readonly double[] _volume = { 1, 1, 1 }, _heard = { 1, 1, 1 };   // chosen, and where it is now
    private float[] _sum = Array.Empty<float>();
    private float _peak;

    public bool IsSilent { get { lock (_lock) return _voices.Count == 0; } }
    /// <summary>Playing now, without what is fading out.</summary>
    public int Count(SoundGroup group) { lock (_lock) return _voices.Count(v => v.Group == group && !v.Leaving); }
    /// <summary>How loud the last piece was, 0 to 1.</summary>
    public float Peak { get { lock (_lock) return _peak; } }

    /// <param name="copies">How many times this sound may play at the same time. One more: the oldest leaves.</param>
    /// <param name="fadeIn">Seconds until it is as loud as it should be.</param>
    public void Play(SoundClip clip, SoundGroup group, double gain = 1, double pitch = 1, int copies = 2, double fadeIn = 0)
    {
        if (clip.Samples.Length == 0 || gain <= 0 || pitch <= 0) return;
        lock (_lock)
        {
            var same = _voices.Where(v => !v.Leaving && v.Clip.Name == clip.Name).ToList();
            for (int i = 0; i <= same.Count - copies; i++) Leave(same[i], QuickFade);
            var all = _voices.Where(v => !v.Leaving && v.Group == SoundGroup.Small).ToList();
            for (int i = 0; i <= all.Count - MaxVoices; i++) Leave(all[i], QuickFade);
            if (_voices.Count >= MaxVoices * 3 && _voices.FindIndex(v => v.Leaving) is >= 0 and int gone) _voices.RemoveAt(gone);
            if (_voices.All(v => v.Group != group)) _heard[(int)group] = _volume[(int)group];
            _voices.Add(new Voice
            {
                Clip = clip, Group = group, Gain = gain, Step = pitch * clip.Rate / Rate,
                Level = fadeIn > 0 ? 0 : 1, LevelStep = fadeIn > 0 ? 1 / (fadeIn * Rate) : 0,
            });
        }
    }

    private static void Leave(Voice voice, double seconds)
    {
        double step = -1 / (Math.Max(QuickFade, seconds) * Rate);
        if (voice.Leaving && voice.LevelStep <= step) return;       // already leaving faster
        voice.Leaving = true;
        voice.LevelStep = step;
    }

    public void Stop(SoundGroup group, double seconds = QuickFade, string? name = null)
    {
        lock (_lock)
            foreach (Voice v in _voices)
                if (v.Group == group && (name is null || v.Clip.Name == name)) Leave(v, seconds);
    }

    public void StopAll()
    {
        lock (_lock) foreach (Voice v in _voices) Leave(v, QuickFade);
    }

    /// <summary>Nobody is listening (no speakers): forget them, so they don't all come out later.</summary>
    public void Forget()
    {
        lock (_lock) { _voices.Clear(); _peak = 0; }
    }

    /// <summary>You hear it at once, also in the middle of a sound.</summary>
    public void SetVolume(SoundGroup group, double volume)
    {
        lock (_lock) _volume[(int)group] = Math.Clamp(volume, 0, 1);
    }

    /// <summary>The next piece of sound.</summary>
    public void Mix(Span<short> output)
    {
        lock (_lock)
        {
            int n = output.Length;
            if (_sum.Length < n) _sum = new float[n];
            Array.Clear(_sum, 0, n);
            Span<double> from = stackalloc double[3];
            for (int g = 0; g < 3; g++) { from[g] = _heard[g]; _heard[g] = _volume[g]; }
            foreach (Voice v in _voices) Add(v, n, from[(int)v.Group], _heard[(int)v.Group]);
            _voices.RemoveAll(v => v.Leaving && v.Level <= 0 || !v.Clip.Loops && v.At >= v.Clip.Samples.Length);

            float peak = 0;
            for (int i = 0; i < n; i++)
            {
                double x = _sum[i], size = Math.Abs(x);
                if (size > Knee) x = Math.Sign(x) * (Knee + (1 - Knee) * Math.Tanh((size - Knee) / (1 - Knee)));   // many at once: rounder, never broken
                output[i] = (short)(x * 32000);
                peak = Math.Max(peak, (float)Math.Abs(x));
            }
            _peak = peak;
        }
    }

    private void Add(Voice v, int n, double volumeFrom, double volumeTo)
    {
        short[] s = v.Clip.Samples;
        int length = s.Length;
        double each = (volumeTo - volumeFrom) / n, volume = volumeFrom;
        for (int i = 0; i < n; i++)
        {
            if (v.At >= length)
            {
                if (!v.Clip.Loops) return;
                v.At -= length;
            }
            int a = (int)v.At, b = a + 1 < length ? a + 1 : v.Clip.Loops ? 0 : a;
            double part = v.At - a, sample = s[a] + (s[b] - s[a]) * part;
            _sum[i] += (float)(sample / 32768 * v.Gain * v.Level * volume);
            volume += each;
            v.At += v.Step;
            if (v.LevelStep == 0) continue;
            v.Level += v.LevelStep;
            if (v.Level >= 1) (v.Level, v.LevelStep) = (1, 0);
            else if (v.Level <= 0) { v.Level = 0; return; }
        }
    }
}
