using System.Text;
using Riko.Core;

namespace Riko.Core.Tests;

public class SoundTests
{
    private const int Piece = 661;       // 15 ms, like the real player

    /// <summary>A soft tone, loud from its first to its last sample: the hardest case for clicks.</summary>
    private static SoundClip Tone(string name = "tone", double seconds = 0.5, int size = 8000, int rate = SoundMixer.Rate, bool loops = false) =>
        new(name, Enumerable.Range(0, (int)(seconds * rate)).Select(i => (short)(size * Math.Cos(i * 2 * Math.PI * 200 / rate))).ToArray(), rate, loops);

    private static short[] Record(SoundMixer mixer, double seconds, Action<int>? each = null)
    {
        var all = new List<short>();
        var piece = new short[Piece];
        for (int i = 0; all.Count < seconds * SoundMixer.Rate; i++)
        {
            each?.Invoke(i);
            mixer.Mix(piece);
            all.AddRange(piece);
        }
        return all.ToArray();
    }

    private static int BiggestJump(short[] s) => Enumerable.Range(1, s.Length - 1).Max(i => Math.Abs(s[i] - s[i - 1]));

    [Fact]
    public void ANewSoundDoesNotCutTheOldOne()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone("a"), SoundGroup.Small);
        Record(mixer, 0.1);
        mixer.Play(Tone("b"), SoundGroup.Small);
        Assert.Equal(2, mixer.Count(SoundGroup.Small));
        Record(mixer, 0.6);
        Assert.True(mixer.IsSilent);
    }

    [Fact]
    public void TheSameSoundOverAndOver_StaysFew_AndNeverClicks()
    {
        var mixer = new SoundMixer();
        short[] all = Record(mixer, 3, i => { mixer.Play(Tone(size: 4000), SoundGroup.Small, copies: 2, fadeIn: 0.005); Assert.InRange(mixer.Count(SoundGroup.Small), 1, 2); });
        Assert.InRange(BiggestJump(all), 0, 1500);
    }

    [Fact]
    public void FiftyDifferentSoundsAtOnce_StayInsideTheLimits()
    {
        var mixer = new SoundMixer();
        for (int i = 0; i < 50; i++) mixer.Play(Tone("s" + i, size: 30000), SoundGroup.Small);
        Assert.Equal(SoundMixer.MaxVoices, mixer.Count(SoundGroup.Small));
        short[] all = Record(mixer, 1);
        Assert.InRange(all.Max(s => Math.Abs((int)s)), 20000, 32000);
        Assert.True(mixer.IsSilent);
    }

    [Fact]
    public void ManySmallSounds_NeverPushTheSongOut()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone("song", 5), SoundGroup.Song);
        for (int i = 0; i < 60; i++) mixer.Play(Tone("s" + i), SoundGroup.Small);
        Record(mixer, 1);
        Assert.Equal(1, mixer.Count(SoundGroup.Song));
    }

    [Fact]
    public void Stopping_FadesOut_WithoutAClick()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone(seconds: 5), SoundGroup.Song, fadeIn: 0.01);
        short[] all = Record(mixer, 1, i => { if (i == 20) mixer.Stop(SoundGroup.Song, 0.1); });
        Assert.InRange(BiggestJump(all), 0, 400);          // the tone itself moves by 230
        Assert.True(mixer.IsSilent);
        Assert.Equal(0, all[^1]);
    }

    [Fact]
    public void AVolumeSliderInTheMiddle_IsHeard_AndDoesNotClick()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone(seconds: 5), SoundGroup.Song, fadeIn: 0.01);
        short[] all = Record(mixer, 1, i => mixer.SetVolume(SoundGroup.Song, i % 2 == 0 ? 0.2 : 1));
        Assert.InRange(BiggestJump(all), 0, 400);
        mixer.SetVolume(SoundGroup.Song, 0);
        Record(mixer, 0.02);
        Assert.All(Record(mixer, 0.05), s => Assert.Equal(0, s));
    }

    [Fact]
    public void ALoop_GoesOnWithoutAHole_UntilItIsStopped()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone("rain", 0.5, rate: 22050, loops: true), SoundGroup.Room, copies: 1);
        short[] all = Record(mixer, 3);
        Assert.InRange(BiggestJump(all), 0, 400);
        Assert.False(mixer.IsSilent);
        mixer.Stop(SoundGroup.Room, 0.2, "fire");          // another one
        Assert.Equal(1, mixer.Count(SoundGroup.Room));
        mixer.Stop(SoundGroup.Room, 0.2, "rain");
        Record(mixer, 0.3);
        Assert.True(mixer.IsSilent);
    }

    [Fact]
    public void HigherPitch_IsShorter_AndTheRateOfTheFileDoesNotMatter()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone(rate: 22050), SoundGroup.Small, pitch: 2);
        Record(mixer, 0.2);
        Assert.False(mixer.IsSilent);
        Record(mixer, 0.08);
        Assert.True(mixer.IsSilent);
    }

    [Fact]
    public void WithoutSpeakers_NothingWaitsToComeOutLater()
    {
        var mixer = new SoundMixer();
        mixer.Play(Tone(), SoundGroup.Small);
        mixer.Forget();
        Assert.True(mixer.IsSilent);
        Assert.All(Record(mixer, 0.05), s => Assert.Equal(0, s));
    }

    [Fact]
    public async Task TwoThreads_AtTheSameTime_NoCrash()
    {
        var mixer = new SoundMixer();
        bool stop = false;
        var player = Task.Run(() => { var piece = new short[Piece]; while (!Volatile.Read(ref stop)) mixer.Mix(piece); });
        var clips = Enumerable.Range(0, 12).Select(i => Tone("s" + i, 0.02)).ToArray();
        for (int i = 0; i < 20000; i++)
        {
            mixer.Play(clips[i % 12], (SoundGroup)(i % 3));
            if (i % 50 == 0) mixer.StopAll();
            if (i % 70 == 0) mixer.SetVolume(SoundGroup.Small, i % 100 / 100.0);
        }
        Volatile.Write(ref stop, true);
        await player;
    }

    // ------------------------------------------------------------------ which one, and when

    [Fact]
    public void ADoubleClick_IsOneSound()
    {
        var picker = new SoundPicker(new Random(1));
        Assert.True(picker.MayPlay("click", 45, 1000));
        Assert.False(picker.MayPlay("click", 45, 1010));
        Assert.True(picker.MayPlay("page", 45, 1010));      // another sound may
        Assert.True(picker.MayPlay("click", 45, 1046));
        Assert.True(picker.MayPlay("click", 45, 5));        // the clock jumped back: not silent for hours
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NeverTheSameTakeTwiceInARow_AndEveryTakeComes(int takes)
    {
        var picker = new SoundPicker(new Random(4));
        var all = Enumerable.Range(0, 200).Select(_ => picker.Take("chirp", takes)).ToList();
        Assert.All(all.Zip(all.Skip(1)), p => Assert.NotEqual(p.First, p.Second));
        Assert.Equal(takes, all.Distinct().Count());
        Assert.Equal(0, picker.Take("bell", 1));
    }

    [Fact]
    public void EverySound_HasItsPlaceInTheList()
    {
        foreach (RikoSound sound in Enum.GetValues<RikoSound>())
        {
            SoundInfo info = SoundList.Of(sound);
            Assert.InRange(info.Db, -30, -5);
            Assert.InRange(info.Rest, 40, 4000);
            Assert.InRange(info.Copies, 1, 3);
        }
        Assert.True(SoundList.Of(RikoSound.Step).Gain < SoundList.Of(RikoSound.Click).Gain / 4);        // steps are hardly there
    }

    [Fact]
    public void OnlyTheBirdsAreQuietWhileYouFocus()
    {
        Assert.All(new[] { RikoSound.Chirp, RikoSound.Coo, RikoSound.Wings, RikoSound.Step, RikoSound.Crunch }, s => Assert.True(SoundList.IsBird(s)));
        Assert.All(new[] { RikoSound.Click, RikoSound.Page, RikoSound.Calm, RikoSound.Clock, RikoSound.Letter, RikoSound.Card }, s => Assert.False(SoundList.IsBird(s)));
    }

    [Fact]
    public void EveryMoveWithASound_IsARealAnimation_AndTheSoundIsInsideIt()
    {
        var manifest = SpriteManifest.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "assets", "birds", "birds.json")));
        static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
        int found = 0;
        foreach (var (name, info) in manifest.Animations)
            foreach (var (ms, _) in SoundList.OfMove(name))
            {
                found++;
                Assert.InRange(ms, 0, FrameRuns.From(info.Order, info.Ms, manifest.Fps).Sum(r => r.Ms) - 1);
            }
        Assert.True(found >= 30);
    }

    [Fact]
    public void OnTheDesktop_HeIsRarelyHeard_UntilYouPlayWithHim()
    {
        DateTime now = new(2026, 12, 27, 9, 0, 0);
        var bird = new QuietBird(new Random(3), now);
        int heard = 0;
        for (int s = 0; s < 3600; s++) if (bird.MayPlay(now.AddSeconds(s))) heard++;
        Assert.InRange(heard, 10, 90);                       // a few seconds, some times an hour
        now = now.AddHours(1);
        bird.Touched(now);
        Assert.True(bird.MayPlay(now.AddSeconds(8)));
    }

    [Fact]
    public void QuietDuringFocusAndWindowsQuietTime()
    {
        var on = new RikoSettings { Sounds = true, Volume = 20 };
        Assert.True(SoundRules.MayPlay(on, focusing: false, windowsQuiet: false));
        Assert.False(SoundRules.MayPlay(on, focusing: true, windowsQuiet: false));
        Assert.False(SoundRules.MayPlay(on, focusing: false, windowsQuiet: true));
        Assert.False(SoundRules.MayPlay(new RikoSettings(), false, false));                      // off until you switch it on
        Assert.False(SoundRules.MayPlay(new RikoSettings { Sounds = true, Volume = 0 }, false, false));
        Assert.Equal((0, 1), (SoundRules.Loudness(0), SoundRules.Loudness(100)));
    }

    // ------------------------------------------------------------------ files

    [Fact]
    public void TheSoundFile_IsRead_AndABrokenOneIsNoProblem()
    {
        var file = new MemoryStream();
        var w = new BinaryWriter(file);
        w.Write("RIKOSND1"u8.ToArray());
        w.Write(3);
        foreach (var (name, loop) in new[] { ("click", 0), ("click", 0), ("rain", 1) })
        {
            w.Write((byte)name.Length);
            w.Write(Encoding.ASCII.GetBytes(name));
            w.Write((byte)loop);
            w.Write(44100);
            w.Write(3);
            foreach (short s in new short[] { 1, -2, 3 }) w.Write(s);
        }
        byte[] bytes = file.ToArray();
        var bank = SoundBank.Read(new MemoryStream(bytes));
        Assert.Equal((2, true), (bank["click"].Length, bank["rain"][0].Loops));
        Assert.Equal(new short[] { 1, -2, 3 }, bank["click"][1].Samples);
        for (int cut = 0; cut < bytes.Length; cut++) SoundBank.Read(new MemoryStream(bytes[..cut]));         // never an error
        Assert.Single(SoundBank.Read(new MemoryStream(bytes[..^2])));
        Assert.Empty(SoundBank.Read(new MemoryStream(Encoding.ASCII.GetBytes("something else entirely"))));
    }

    [Fact]
    public void AWavFile_IsRead()
    {
        var file = new MemoryStream();
        var w = new BinaryWriter(file);
        w.Write("RIFF"u8.ToArray()); w.Write(0); w.Write("WAVEfmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)2);
        w.Write(22050); w.Write(88200); w.Write((short)4); w.Write((short)16);
        w.Write("LIST"u8.ToArray()); w.Write(3); w.Write(new byte[4]);          // something else first, of an odd size
        w.Write("data"u8.ToArray()); w.Write(8); foreach (short s in new short[] { 5, 0, 7, 0 }) w.Write(s);
        SoundClip clip = SoundClip.FromWav("song", file.ToArray())!;
        Assert.Equal(22050, clip.Rate);
        Assert.Equal(new short[] { 5, 7 }, clip.Samples);                    // the left ear
        Assert.Null(SoundClip.FromWav("x", new byte[100]));
    }
}
