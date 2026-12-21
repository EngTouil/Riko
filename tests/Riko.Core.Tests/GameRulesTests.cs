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
    public void AntiCheat_MakesRikoQuiet(string program, string reason)
    {
        Assert.Equal(reason, GameRules.QuietReason(new[] { "explorer.exe", program }, None));
    }

    [Theory]
    [InlineData("RainbowSix.exe")]
    [InlineData("RainbowSix_BE.exe")]
    [InlineData("RainbowSix_Vulkan.exe")]
    [InlineData("rainbowsix.EXE")]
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
    public void ParseList_Empty()
    {
        Assert.Empty(GameRules.ParseList(""));
        Assert.Empty(GameRules.ParseList(null));
        Assert.Empty(GameRules.ParseList(" , ;\n"));
    }
}
