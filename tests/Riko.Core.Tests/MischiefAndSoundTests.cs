using Riko.Core;

namespace Riko.Core.Tests;

public class ChiptuneTests
{
    [Theory]
    [InlineData(RikoSound.LandingChirp)]
    [InlineData(RikoSound.WingFlaps)]
    [InlineData(RikoSound.Giggle)]
    [InlineData(RikoSound.HappyTrill)]
    [InlineData(RikoSound.SleepyPeep)]
    [InlineData(RikoSound.Pop)]
    [InlineData(RikoSound.Fanfare)]
    [InlineData(RikoSound.Bell)]
    public void EverySoundIsAValidShortWav(RikoSound sound)
    {
        byte[] wav = Chiptune.Wav(sound, 50);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        int dataBytes = BitConverter.ToInt32(wav, 40);
        Assert.Equal(wav.Length - 44, dataBytes);
        Assert.InRange(Chiptune.Length(sound).TotalSeconds, 0.04, 1.0);
    }

    [Fact]
    public void VolumeZeroIsSilent()
    {
        byte[] wav = Chiptune.Wav(RikoSound.Fanfare, 0);
        Assert.All(wav.Skip(44), b => Assert.Equal(0, b));
    }

    [Fact]
    public void HigherPitchIsNotLonger()
    {
        Assert.True(Chiptune.Length(RikoSound.Giggle, 1.3) <= Chiptune.Length(RikoSound.Giggle, 1.0));
    }

    [Fact]
    public void QuietDuringFocusAndWindowsQuietTime()
    {
        var on = new RikoSettings { Sounds = true, Volume = 20 };
        Assert.True(SoundRules.MayPlay(on, focusing: false, windowsQuiet: false));
        Assert.False(SoundRules.MayPlay(on, focusing: true, windowsQuiet: false));
        Assert.False(SoundRules.MayPlay(on, focusing: false, windowsQuiet: true));
        Assert.False(SoundRules.MayPlay(new RikoSettings { Sounds = false }, false, false));
        Assert.False(SoundRules.MayPlay(new RikoSettings { Volume = 0 }, false, false));
    }
}

public class MischiefTests
{
    private static readonly DateTime T0 = new(2026, 12, 20, 9, 0, 0);

    [Fact]
    public void PlayfulTricksHappenAFewTimesAnHour()
    {
        var plan = new MischiefPlanner(new Random(2), T0);
        Assert.False(plan.IsDue(MischiefKind.Peekaboo, T0.AddMinutes(5), false));
        Assert.True(plan.IsDue(MischiefKind.Peekaboo, T0.AddMinutes(26), false));
        Assert.False(plan.IsDue(MischiefKind.Peekaboo, T0.AddMinutes(23), false, playful: false));   // left alone: half as often
        Assert.True(plan.IsDue(MischiefKind.Peekaboo, T0.AddMinutes(51), false, playful: false));
    }

    [Fact]
    public void BoredomBringsStaringForward()
    {
        var plan = new MischiefPlanner(new Random(3), T0);
        Assert.True(plan.IsDue(MischiefKind.Stare, T0.AddMinutes(9), bored: true));
    }

    [Fact]
    public void CarryStartsAndEndsWhereItShould()
    {
        var carry = new CursorCarry(new PixelPoint(100, 100), new PixelPoint(200, 80), 2);
        Assert.Equal(new PixelPoint(100, 100), carry.At(0));
        Assert.Equal(new PixelPoint(200, 80), carry.At(2));
        Assert.True(carry.At(1).Y < 90);   // lifted in the middle
    }

    [Fact]
    public void PullingIsNoticed()
    {
        Assert.False(TugOfWar.IsPulling(new PixelPoint(10, 10), new PixelPoint(12, 11)));
        Assert.True(TugOfWar.IsPulling(new PixelPoint(10, 10), new PixelPoint(30, 10)));
    }
}

public class AwayThiefTests
{
    private static readonly DateTime T0 = new(2026, 12, 20, 13, 0, 0);

    [Fact]
    public void StealsAfter10To15SecondsAway()
    {
        var thief = new AwayThief(new Random(1));
        Assert.InRange(thief.StillFor.TotalSeconds, 10, 15);
        Assert.False(thief.ShouldSteal(T0, TimeSpan.FromSeconds(9)));
        Assert.True(thief.ShouldSteal(T0, TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public void TheWaitIsDifferentEachTime()
    {
        var thief = new AwayThief(new Random(5));
        var waits = new HashSet<double>();
        for (int i = 0; i < 10; i++)
        {
            waits.Add(Math.Round(thief.StillFor.TotalSeconds, 2));
            thief.Rethink();
        }
        Assert.True(waits.Count > 5);
        Assert.All(waits, w => Assert.InRange(w, 10, 15));
    }

    [Fact]
    public void StillAwayMeansOnlyOnceInAWhile()
    {
        var thief = new AwayThief(new Random(1));
        thief.Stole(T0);
        // You haven't touched anything since (idle keeps growing): wait minutes, not seconds.
        Assert.False(thief.ShouldSteal(T0.AddSeconds(30), TimeSpan.FromSeconds(50)));
        Assert.False(thief.ShouldSteal(T0.AddMinutes(3), TimeSpan.FromMinutes(3.3)));
        Assert.True(thief.ShouldSteal(T0.AddMinutes(9), TimeSpan.FromMinutes(9.3)));
    }

    [Fact]
    public void RikoMovingTheCursorIsNotYouComingBack()
    {
        var thief = new AwayThief(new Random(1));
        thief.Stole(T0);
        // Even if Windows counts the cursor move as input (idle reset right at the theft):
        Assert.False(thief.ShouldSteal(T0.AddSeconds(20), TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void ComingBackThenLeavingAgainStealsAgain()
    {
        var thief = new AwayThief(new Random(1));
        thief.Stole(T0);
        // You used the PC at T0+60s, then left again for 15 s.
        Assert.False(thief.ShouldSteal(T0.AddSeconds(65), TimeSpan.FromSeconds(5)));
        Assert.True(thief.ShouldSteal(T0.AddSeconds(75), TimeSpan.FromSeconds(15)));
    }
}
