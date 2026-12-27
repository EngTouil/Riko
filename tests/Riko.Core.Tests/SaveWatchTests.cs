using Riko.Core;

namespace Riko.Core.Tests;

public class SaveWatchTests
{
    private static readonly DateTime T0 = new(2026, 12, 27, 9, 0, 0);

    [Fact]
    public void AllFine_SaysNothing()
    {
        var watch = new SaveWatch();
        watch.Report("seeds", saved: true);
        Assert.Null(watch.News(T0));
    }

    [Fact]
    public void TellsOnce_ThenAgainAfterAnHour()
    {
        var watch = new SaveWatch();
        for (int minute = 0; minute < 60; minute++)
        {
            watch.Report("seeds", saved: false);
            Assert.Equal(minute == 0, watch.News(T0.AddMinutes(minute)) is not null);
        }
        Assert.Contains("save seeds right now", watch.News(T0.AddMinutes(61)));
    }

    [Fact]
    public void SomethingElseFailsToo_IsNews()
    {
        var watch = new SaveWatch();
        watch.Report("seeds", saved: false);
        Assert.NotNull(watch.News(T0));
        watch.Report("plants", saved: false);
        watch.Report("game scores", saved: false);
        Assert.Contains("save game scores, plants and seeds right now", watch.News(T0.AddMinutes(1)));
        Assert.Null(watch.News(T0.AddMinutes(2)));
    }

    [Fact]
    public void ItWorksAgain_AndFailsLater_IsNews()
    {
        var watch = new SaveWatch();
        watch.Report("seeds", saved: false);
        watch.News(T0);
        watch.Report("seeds", saved: true);
        Assert.Null(watch.News(T0.AddMinutes(1)));
        watch.Report("seeds", saved: false);
        Assert.NotNull(watch.News(T0.AddMinutes(2)));
    }
}
