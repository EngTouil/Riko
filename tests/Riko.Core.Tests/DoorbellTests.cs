using Riko.Core;

namespace Riko.Core.Tests;

public class DoorbellTests
{
    [Fact]
    public void EveryRing_OpensTheWindow()
    {
        var bell = new EventWaitHandle(false, EventResetMode.AutoReset);
        using var rang = new SemaphoreSlim(0);
        using (new Doorbell(bell, () => rang.Release()))
            for (int i = 0; i < 3; i++)
            {
                bell.Set();
                Assert.True(rang.Wait(5000));
            }
        Assert.False(rang.Wait(100));
    }

    [Fact]
    public void HeIsStillStarting_ItWaitsForHim()
    {
        int asked = 0;
        var bell = new EventWaitHandle(false, EventResetMode.ManualReset);
        Assert.True(Doorbell.Ring(TimeSpan.FromSeconds(5), () => ++asked < 3 ? null : bell));
        Assert.Equal(3, asked);
    }

    [Fact]
    public void NobodyThere_IsTold() => Assert.False(Doorbell.Ring(TimeSpan.FromMilliseconds(150), () => null));
}
