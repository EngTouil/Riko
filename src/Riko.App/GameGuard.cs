using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Watches for games every 2 seconds by reading the names of running programs (never the
/// programs themselves). While a game or anti-cheat is running, Riko and its friend hide and
/// do nothing at all: no cursor, no sound meter, no tricks.
/// </summary>
public static class GameGuard
{
    private static readonly DispatcherTimer Timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    // Games start in several steps (launcher, anti-cheat, game) and some restart themselves:
    // the coast is clear only after 12 seconds without any of them.
    private static readonly QuietHold Hold = new(TimeSpan.FromSeconds(12));
    private static Func<string> _myGames = () => "";
    private static bool _scanning;

    /// <summary>Why Riko is quiet ("BattlEye", "Rainbow Six Siege"…), or null when no game runs.</summary>
    public static string? Reason { get; private set; }

    public static bool IsGameRunning => Reason is not null;

    /// <summary>Raised when a game starts or stops.</summary>
    public static event Action? Changed;

    /// <param name="myGames">Your own list from Settings (program names, comma separated).</param>
    public static void Start(Func<string> myGames)
    {
        _myGames = myGames;
        // First look right away, so Riko doesn't pop up over a game that is already running.
        Apply(GameRules.QuietReason(RunningPrograms.Names(), GameRules.ParseList(_myGames())));
        Timer.Tick += (_, _) => ScanInBackground();
        Timer.Start();
    }

    /// <summary>Look again now (e.g. after you edit your game list).</summary>
    public static void ScanInBackground()
    {
        if (_scanning) return;
        _scanning = true;
        IReadOnlyList<string> mine = GameRules.ParseList(_myGames());
        Task.Run(() => GameRules.QuietReason(RunningPrograms.Names(), mine))
            .ContinueWith(t =>
            {
                _scanning = false;
                if (t.Status == TaskStatus.RanToCompletion) Apply(t.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private static void Apply(string? reason)
    {
        if (Hold.Update(reason is not null, DateTime.UtcNow)) reason ??= Reason;
        if (reason == Reason) return;
        Reason = reason;
        Changed?.Invoke();
    }
}
