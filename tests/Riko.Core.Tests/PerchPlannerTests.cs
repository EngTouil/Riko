using Riko.Core;

namespace Riko.Core.Tests;

public class PerchPlannerTests
{
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);

    [Fact]
    public void DropBelow_LandsOnTheClosestEdgeUnderTheDropPoint()
    {
        var edges = new List<PerchEdge>
        {
            new(Window: 1, Left: 100, Right: 900, Y: 700),
            new(Window: 2, Left: 100, Right: 900, Y: 400),
            new(Window: 3, Left: 100, Right: 900, Y: 200),   // above the drop point: ignored
        };

        var target = PerchPlanner.DropBelow(new PixelPoint(500, 300), edges, Work, margin: 36);

        Assert.Equal((nint)2, target.Window);
        Assert.Equal(new PixelPoint(500, 400), target.Point);
    }

    [Fact]
    public void DropBelow_FallsBackToTheTaskbar()
    {
        var edges = new List<PerchEdge> { new(1, 1000, 1500, 700) };   // not under x = 500

        var target = PerchPlanner.DropBelow(new PixelPoint(500, 300), edges, Work, margin: 36);

        Assert.Equal((nint)0, target.Window);
        Assert.Equal(new PixelPoint(500, 1040), target.Point);
    }

    [Fact]
    public void OnTaskbar_KeepsRikoAwayFromTheScreenEdges()
    {
        var target = PerchPlanner.OnTaskbar(5000, Work, margin: 36);
        Assert.Equal(1920 - 36, target.X);
    }

    [Fact]
    public void Choose_NeverPicksAnEdgeOutOfRange()
    {
        var planner = new PerchPlanner(new Random(42)) { TaskbarChance = 0 };
        var far = new PerchEdge(7, 1700, 1900, 100);

        for (int i = 0; i < 50; i++)
        {
            var target = planner.Choose(new PixelPoint(100, 1040), new[] { far }, Work, margin: 36, maxDistance: 300);
            Assert.Equal((nint)0, target.Window);   // too far, so the taskbar
        }
    }
}
