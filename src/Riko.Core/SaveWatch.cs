namespace Riko.Core;

/// <summary>
/// Saving can fail: the disk is full, or a program blocks the folder. Riko says so, but not every minute:
/// again after an hour, or when something else can't be saved either.
/// </summary>
public sealed class SaveWatch
{
    private static readonly TimeSpan Again = TimeSpan.FromHours(1);
    private readonly HashSet<string> _failing = [];
    private readonly HashSet<string> _told = [];
    private DateTime _lastTold;

    /// <param name="what">For the message, like "your plants".</param>
    public void Report(string what, bool saved)
    {
        if (!saved) _failing.Add(what);
        else if (_failing.Remove(what) && _failing.Count == 0) _told.Clear();
    }

    /// <summary>What to tell now, or null.</summary>
    public string? News(DateTime now)
    {
        if (_failing.Count == 0 || _failing.IsSubsetOf(_told) && (now - _lastTold).Duration() < Again) return null;
        _told.UnionWith(_failing);
        _lastTold = now;
        string[] all = [.. _failing.Order()];
        string list = all.Length == 1 ? all[0] : $"{string.Join(", ", all[..^1])} and {all[^1]}";
        return $"I can't save {list} right now. Is the disk full? I keep trying, but don't quit me before it works.";
    }
}
