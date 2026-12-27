using Riko.Core;

namespace Riko.Core.Tests;

public class ScreenTests
{
    private static ScreenInfo At(string name, int left, int top, int width, int height, bool main = false) =>
        new(name, new PixelRect(left, top, left + width, top + height), new PixelRect(left, top, left + width, top + height - 48), main);

    private static readonly ScreenInfo Main = At("D1", 0, 0, 1920, 1080, main: true), Right = At("D2", 1920, -200, 2560, 1440), Left = At("D3", -1280, 100, 1280, 1024);
    private static readonly ScreenInfo[] All = [Right, Main, Left];

    [Fact]
    public void TheChosenOne_OrTheMainOne()
    {
        Assert.Equal(Main, Screens.Pick(All, ""));
        Assert.Equal(Left, Screens.Pick(All, "D3"));
        Assert.Equal(Main, Screens.Pick([Main, Right], "D3"));      // unplugged
        Assert.Null(Screens.Pick([], "D3"));
    }

    [Fact]
    public void Choices_MainFirst_ThenFromLeftToRight() =>
        Assert.Equal(new[] { ("Main", ""), ("Screen 2", "D3"), ("Screen 3", "D2") }, Screens.Choices(All));

    [Fact]
    public void HeOnlyHides_WhereNoOtherScreenIs()
    {
        Assert.True(Screens.HasNeighbour(All, Main, 1));
        Assert.True(Screens.HasNeighbour(All, Main, -1));
        Assert.False(Screens.HasNeighbour(All, Right, 1));
        Assert.False(Screens.HasNeighbour(All, Left, -1));
        Assert.False(Screens.HasNeighbour([Main, At("D4", 0, 1080, 1920, 1080)], Main, 1));      // that one is below
    }

    /// <summary>A film on the other screen, or a big window there, is not on his.</summary>
    [Fact]
    public void Fullscreen_IsAboutHisOwnScreen()
    {
        Assert.True(ScreenCover.Covers(Right.Bounds, Right.Bounds));
        Assert.False(ScreenCover.Covers(Main.Bounds, Right.Bounds));
        Assert.False(ScreenCover.Covers(Right.Bounds, Main.Bounds));
        Assert.False(ScreenCover.Fills(Main.Work, Left.Work));
        Assert.All(ScreenCover.Points(Left.Bounds), p => Assert.True(Left.Bounds.Contains(p)));
    }

    [Fact]
    public void HisPlaces_AreOnHisScreen()
    {
        Assert.Equal(new PerchTarget(0, 1920 + 36, 1192), PerchPlanner.OnTaskbar(500, Right.Work, 36));
        Assert.Equal(new PerchTarget(0, -36, 1076), PerchPlanner.OnTaskbar(500, Left.Work, 36));
        Assert.False(PerchPlanner.CanStandOn(new PixelRect(300, 200, 1100, 800), Right.Work, 72, 72));
        Assert.True(PerchPlanner.CanStandOn(new PixelRect(2000, 0, 2800, 800), Right.Work, 72, 72));      // higher than the main screen
    }

    [Theory]
    [InlineData("""{"FirstRunDone":true}""", "")]
    [InlineData("""{"Screen":null}""", "")]
    [InlineData("""{"Screen":"D2"}""", "D2")]
    public void TheSetting_IsNew_AndEmptyInOldFiles(string file, string expected)
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<RikoSettings>(file)!;
        settings.Normalize();
        Assert.Equal(expected, settings.Screen);
    }
}
