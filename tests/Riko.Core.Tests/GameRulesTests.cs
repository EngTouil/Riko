using Riko.Core;

namespace Riko.Core.Tests;

public class GameRulesTests
{
    private static readonly IReadOnlyList<string> None = Array.Empty<string>();

    [Fact]
    public void NoGame_NoReason()
    {
        Assert.Null(GameRules.QuietReason(new[] { "explorer.exe", "chrome.exe", "Code.exe" }, None));
    }

    [Theory]
    [InlineData("BEService.exe", "BattlEye")]
    [InlineData("BEService_x64.exe", "BattlEye")]
    [InlineData("EasyAntiCheat.exe", "Easy Anti-Cheat")]
    [InlineData("EasyAntiCheat_EOS.exe", "Easy Anti-Cheat")]
    [InlineData("sen_service.exe", "Ubisoft Anti-Cheat")]
    [InlineData("sen_launcher.exe", "Ubisoft Anti-Cheat")]
    public void AntiCheat_MakesRikoQuiet(string program, string reason)
    {
        Assert.Equal(reason, GameRules.QuietReason(new[] { "explorer.exe", program }, None));
    }

    [Theory]
    [InlineData("RainbowSix.exe")]
    [InlineData("RainbowSix_BE.exe")]
    [InlineData("RainbowSix_Vulkan.exe")]
    [InlineData("rainbowsix.EXE")]
    [InlineData("RainbowSixHelper.exe")]
    public void RainbowSix_IsKnown_EvenWithoutBattlEye(string program)
    {
        Assert.Equal("Rainbow Six Siege", GameRules.QuietReason(new[] { program }, None));
    }

    [Fact]
    public void Vanguard_Alone_DoesNotHideRiko_ButValorantDoes()
    {
        // Vanguard can run all day, so it isn't a sign that you're playing.
        Assert.Null(GameRules.QuietReason(new[] { "vgc.exe" }, None));
        Assert.Equal("Valorant", GameRules.QuietReason(new[] { "vgc.exe", "VALORANT-Win64-Shipping.exe" }, None));
    }

    [Fact]
    public void AntiCheat_WinsOverAGameName()
    {
        Assert.Equal("BattlEye", GameRules.QuietReason(new[] { "RainbowSix.exe", "BEService.exe" }, None));
    }

    [Fact]
    public void MyGames_Match_IgnoringCase()
    {
        var mine = GameRules.ParseList("minecraft");
        Assert.Equal("Minecraft.exe", GameRules.QuietReason(new[] { "Minecraft.exe" }, mine));
    }

    [Fact]
    public void ParseList_CleansWhatYouType()
    {
        var names = GameRules.ParseList(" RocketLeague.exe, cs2 ;\r\n\"C:\\Games\\Fortnite\\FortniteClient-Win64-Shipping.exe\"\n\n cs2.exe ");
        Assert.Equal(new[] { "RocketLeague.exe", "cs2.exe", "FortniteClient-Win64-Shipping.exe" }, names);
    }

    [Fact]
    public void QuietHold_HidesAtOnce_AndComesBackOnlyWhenItsReallyOver()
    {
        var hold = new QuietHold(TimeSpan.FromSeconds(3));
        var t = new DateTime(2026, 12, 22, 14, 0, 0);
        Assert.False(hold.Update(false, t));
        Assert.True(hold.Update(true, t.AddSeconds(1)));
        Assert.True(hold.Update(false, t.AddSeconds(2)));                  // just closed: wait
        Assert.True(hold.Update(true, t.AddSeconds(4)));                   // it restarted
        Assert.True(hold.Update(false, t.AddSeconds(5)));
        Assert.True(hold.Update(false, t.AddSeconds(7), unsure: true));    // Alt+Tab: start counting again
        Assert.True(hold.Update(false, t.AddSeconds(9)));
        Assert.False(hold.Update(false, t.AddSeconds(12.5)));
        Assert.False(hold.Update(false, t.AddSeconds(13), unsure: true));  // Alt+Tab on a normal desktop: nothing changes
    }

    [Fact]
    public void ScreenCover_LooksNearEveryEdge()
    {
        var points = ScreenCover.Points(new PixelRect(0, 0, 1920, 1080)).ToList();
        // Windows Settings in the middle doesn't hide the fullscreen window behind it.
        Assert.Contains(points, p => p.X < 100 && p.Y < 100);
        Assert.Contains(points, p => p.X > 1820 && p.Y > 980);
        Assert.All(points, p => Assert.True(p.X is >= 0 and < 1920 && p.Y is >= 0 and < 1080));
        Assert.True(ScreenCover.Covers(new PixelRect(-8, -8, 1928, 1088), new PixelRect(0, 0, 1920, 1080)));
        Assert.False(ScreenCover.Covers(new PixelRect(-8, -8, 1928, 1040), new PixelRect(0, 0, 1920, 1080)));   // maximized: the taskbar shows
    }

    [Fact]
    public void ScreenCover_MaximizedWindowFillsTheWorkArea()
    {
        var work = new PixelRect(0, 0, 1920, 1032);
        Assert.True(ScreenCover.Fills(new PixelRect(-8, -8, 1928, 1040), work));
        Assert.True(ScreenCover.Fills(work, work));
        Assert.False(ScreenCover.Fills(new PixelRect(0, 0, 960, 1032), work));          // half of the screen
        Assert.False(ScreenCover.Fills(new PixelRect(1912, -8, 3848, 1040), work));     // maximized on the second screen
    }

    [Fact]
    public void ParseList_Empty()
    {
        Assert.Empty(GameRules.ParseList(""));
        Assert.Empty(GameRules.ParseList(null));
        Assert.Empty(GameRules.ParseList(" , ;\n"));
    }
}
