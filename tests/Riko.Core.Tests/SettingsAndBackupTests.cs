using System.Text.Json;
using Riko.Core;

namespace Riko.Core.Tests;

public class SettingsAndBackupTests
{
    [Fact]
    public void Quiet_SwitchesOffTricksSoundsAndTalking_ButKeepsTheSwitches()
    {
        var s = new RikoSettings { Temper = Temper.Quiet, Sounds = true, EndSound = true };
        RikoSettings real = s.Effective();
        Assert.False(real.CursorThief || real.Playful || real.RideCursor || real.Quotes || real.Sounds || real.ClickSound || real.EndSound == true);
        Assert.True(real.Wandering && real.MusicReaction && real.BreakReminder);   // still walks, flies and dances
        Assert.True(s.CursorThief && s.Sounds && s.Quotes);                         // your own choices wait for Normal
        s.Temper = Temper.Normal;
        Assert.True(s.Effective().CursorThief);
    }

    [Fact]
    public void OldLivelySwitch_BecomesATemper()
    {
        RikoSettings off = JsonSerializer.Deserialize<RikoSettings>("{\"Lively\":false,\"Sounds\":true}")!;
        off.Normalize();
        Assert.Equal(Temper.Quiet, off.Temper);
        Assert.True(off.EndSound);                       // had sounds on, so keeps the ta-da
        Assert.DoesNotContain("Lively", JsonSerializer.Serialize(off));

        RikoSettings on = JsonSerializer.Deserialize<RikoSettings>("{\"Lively\":true}")!;
        on.Normalize();
        Assert.Equal(Temper.Normal, on.Temper);
        Assert.False(on.EndSound);
    }

    [Fact]
    public void Settings_SurviveSavingAndStrangeValues()
    {
        var s = new RikoSettings { Temper = Temper.Playful, QuotesHowOften = HowOften.Often, NightFrom = 23, DarkMode = true };
        RikoSettings back = JsonSerializer.Deserialize<RikoSettings>(JsonSerializer.Serialize(s))!;
        Assert.Equal((Temper.Playful, HowOften.Often, 23, true), (back.Temper, back.QuotesHowOften, back.NightFrom, back.DarkMode));
        var odd = new RikoSettings { NapMinutes = 7, SongVolume = 900, NightTo = -4, Temper = (Temper)9 };
        odd.Normalize();
        Assert.Equal((5, 100, 0, Temper.Normal), (odd.NapMinutes, odd.SongVolume, odd.NightTo, odd.Temper));
    }

    [Fact]
    public void Night_WithTheSameStartAndEnd_NeverComes()
    {
        Assert.False(NightClock.IsNight(new TimeOnly(3, 0), 5, 5));
        Assert.True(NightClock.IsNight(new TimeOnly(3, 0), 23, 7));
    }

    [Fact]
    public void AtVolume_ChangesOnlyTheSound()
    {
        byte[] wav = Chiptune.ToWav(new[] { 0.5f, -0.5f, 1f }, 1);
        byte[] half = Chiptune.AtVolume(wav, 50);
        Assert.Equal(wav[..44], half[..44]);
        Assert.InRange(BitConverter.ToInt16(half, 44), 1, BitConverter.ToInt16(wav, 44) / 2);
        Assert.Equal(0, BitConverter.ToInt16(Chiptune.AtVolume(wav, 0), 48));
        Assert.Same(wav, Chiptune.AtVolume(wav, 100));
    }

    [Fact]
    public void Backup_ThereAndBack()
    {
        string old = NewFolder(), fresh = NewFolder();
        File.WriteAllText(Path.Combine(old, "todo.json"), "{\"Items\":[1,2]}");
        File.WriteAllText(Path.Combine(old, "mood.json"), "{ broken");
        File.WriteAllText(Path.Combine(old, "secret.txt"), "not Riko's");
        string file = Path.Combine(old, "my.riko");
        File.WriteAllText(file, Backup.Create(old, new DateTime(2026, 12, 22)));

        Assert.True(Backup.TryRead(file, out var files));
        Assert.Equal(new[] { "todo.json" }, files.Keys);
        File.WriteAllText(Path.Combine(fresh, "todo.json"), "{\"Items\":[]}");
        Backup.Restore(fresh, files);
        Assert.Contains("1", File.ReadAllText(Path.Combine(fresh, "todo.json")));
        Assert.Contains("[]", File.ReadAllText(Path.Combine(fresh, "todo.json.before-restore")));
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("[]")]
    [InlineData("{\"app\":\"Other\",\"files\":{\"todo.json\":{}}}")]
    [InlineData("{\"app\":\"Riko\",\"files\":{\"..\\\\evil.json\":{}}}")]
    [InlineData("{\"app\":5}")]
    public void Backup_RefusesAnythingElse(string content)
    {
        string file = Path.Combine(NewFolder(), "x.riko");
        File.WriteAllText(file, content);
        Assert.False(Backup.TryRead(file, out _));
    }

    [Fact]
    public void Changelog_GivesTheNewestVersion()
    {
        var (title, points) = Changelog.Latest("# Changelog\r\n\r\nHi.\r\n\r\n## 1.3.0: New\r\n- **One**\r\n- Two\r\n\r\n## 1.2.0: Old\r\n- Three\r\n");
        Assert.Equal("1.3.0: New", title);
        Assert.Equal(new[] { "One", "Two" }, points);
    }

    private static string NewFolder() => Directory.CreateTempSubdirectory("riko").FullName;
}
