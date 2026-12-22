using Riko.Core;

namespace Riko.Core.Tests;

public class FlightPathTests
{
    [Fact]
    public void StartsAndEndsExactlyOnTheEndpoints()
    {
        var from = new PixelPoint(100, 500);
        var to = new PixelPoint(700, 300);
        var path = new FlightPath(from, to, speed: 200);

        Assert.Equal(from, path.PositionAt(0));
        Assert.Equal(to, path.PositionAt(path.DurationSeconds));
        Assert.True(path.IsFinished(path.DurationSeconds));
    }

    [Fact]
    public void ArcsUpwardInTheMiddle()
    {
        var path = new FlightPath(new PixelPoint(0, 500), new PixelPoint(800, 500), speed: 400);
        Assert.True(path.PositionAt(path.DurationSeconds / 2).Y < 500);
    }

    [Fact]
    public void ShortHopsStillTakeTheMinimumTime()
    {
        var path = new FlightPath(new PixelPoint(0, 0), new PixelPoint(5, 0), speed: 1000, minSeconds: 0.5);
        Assert.Equal(0.5, path.DurationSeconds);
    }
}

public class SpriteManifestTests
{
    [Fact]
    public void FrameRuns_CollapseRepeatedFrames()
    {
        var runs = FrameRuns.From(new[] { 0, 0, 0, 1, 1, 0 }, new[] { 80, 80, 80, 50, 50, 100 }, 12);
        Assert.Equal(new[] { new FrameRun(0, 240), new FrameRun(1, 100), new FrameRun(0, 100) }, runs.ToArray());
        Assert.Equal(new[] { new FrameRun(0, 166) }, FrameRuns.From(new[] { 0, 0 }, null, 12).ToArray());
    }

    [Fact]
    public void RunAt_FindsThePlaceInTheLoop()
    {
        var runs = new[] { new FrameRun(0, 100), new FrameRun(1, 50) };
        Assert.Equal(0, FrameRuns.RunAt(runs, 99));
        Assert.Equal(1, FrameRuns.RunAt(runs, 100));
        Assert.Equal(0, FrameRuns.RunAt(runs, 150));
    }

    [Fact]
    public void Parse_ReadsTheSnakeCaseJson()
    {
        const string json = """
        {
          "fps": 12,
          "animations": {
            "idle": { "sheet": "riko_idle_1x.png", "frame_width": 20, "frame_height": 24,
                      "frames": 3, "order": [0, 0, 1], "anchor_x": 10, "anchor_y": 21 }
          }
        }
        """;

        var manifest = SpriteManifest.Parse(json);
        var idle = manifest.Animations["idle"];

        Assert.Equal(12, manifest.Fps);
        Assert.Equal("riko_idle_1x.png", idle.Sheet);
        Assert.Equal(20, idle.FrameWidth);
        Assert.Equal(21, idle.AnchorY);
        Assert.Equal(new List<int> { 0, 0, 1 }, idle.Order);
    }
}

public class FreeFlightTests
{
    [Fact]
    public void AlwaysLandsExactlyOnThePerchAndStaysOnScreen()
    {
        var bounds = new PixelRect(36, 72, 1884, 1016);
        for (int seed = 0; seed < 200; seed++)
        {
            var rng = new Random(seed);
            var start = new PixelPoint(rng.Next(100, 1800), rng.Next(100, 900));
            var target = new PerchTarget(0, rng.Next(60, 1860), 1040);
            var flight = new FreeFlight(start, target, bounds, unit: 3, rng);

            double seconds = 0;
            while (!flight.IsFinished && seconds < 20)
            {
                flight.Step(1 / 60.0);
                seconds += 1 / 60.0;
                Assert.InRange(flight.Position.X, bounds.Left, bounds.Right);
            }

            Assert.True(flight.IsFinished, $"seed {seed} did not land");
            Assert.Equal(target.Point, flight.Position);
        }
    }
}

public class ThrowTests
{
    [Fact]
    public void AThrowKeepsGoingInItsDirectionBeforeLanding()
    {
        var bounds = new PixelRect(36, 72, 1884, 1016);
        var start = new PixelPoint(900, 500);
        var target = new PerchTarget(0, 1500, 1040);
        var flight = new FreeFlight(start, target, bounds, unit: 3, new Random(1),
                                    throwVelocityX: 1500, throwVelocityY: 0);

        for (int i = 0; i < 12; i++) flight.Step(1 / 60.0);   // 0.2 s: still coasting

        Assert.True(flight.Position.X > start.X + 150, "Riko should still be carried to the right");
        Assert.True(flight.VelocityX > 0);
    }

    [Fact]
    public void ASlowReleaseIsNotAThrow()
    {
        Assert.False(FreeFlight.IsThrow(50, 50, unit: 3));
        Assert.True(FreeFlight.IsThrow(800, 0, unit: 3));
    }

    [Fact]
    public void ThrownBirdsStillLandOnThePerch()
    {
        var bounds = new PixelRect(36, 72, 1884, 1016);
        for (int seed = 0; seed < 200; seed++)
        {
            var rng = new Random(seed);
            var start = new PixelPoint(rng.Next(100, 1800), rng.Next(100, 900));
            double vx = rng.Next(-4000, 4000), vy = rng.Next(-4000, 4000);
            PixelPoint aim = FreeFlight.PredictCoastEnd(start, vx, vy, 3, bounds);
            var target = new PerchTarget(0, aim.X, 1040);
            var flight = new FreeFlight(start, target, bounds, 3, rng, null, vx, vy);

            for (double t = 0; t < 20 && !flight.IsFinished; t += 1 / 60.0) flight.Step(1 / 60.0);

            Assert.True(flight.IsFinished, $"seed {seed} did not land");
            Assert.Equal(target.Point, flight.Position);
        }
    }
}
