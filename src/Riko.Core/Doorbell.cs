namespace Riko.Core;

/// <summary>
/// Riko was started a second time: that one rings, and the Riko who is here opens his window. Only a signal with a name,
/// inside your own Windows session: nothing is read or sent.
/// </summary>
public sealed class Doorbell : IDisposable
{
    public const string Name = "Riko.DesktopPet.Open";

    private readonly EventWaitHandle _bell;
    private readonly RegisteredWaitHandle _listening;

    /// <param name="rang">Comes on another thread.</param>
    public Doorbell(EventWaitHandle bell, Action rang)
    {
        _bell = bell;
        _listening = ThreadPool.RegisterWaitForSingleObject(bell, (_, _) => rang(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Rings. He may still be starting, so it tries for a while. False: nobody is there to hear it.</summary>
    public static bool Ring(TimeSpan patience, Func<EventWaitHandle?> find)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            if (find() is { } bell)
            {
                using (bell) return bell.Set();
            }
            if (waited.Elapsed >= patience) return false;
            Thread.Sleep(100);
        }
    }

    public void Dispose()
    {
        _listening.Unregister(null);
        _bell.Dispose();
    }
}
