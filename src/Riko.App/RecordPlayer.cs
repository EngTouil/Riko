using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Threading;

namespace Riko.App;

/// <summary>One record. Id: its file in the "music" folder and its pictures (f_record_...).</summary>
public sealed record MusicRecord(string Id, string Name, string About);

/// <summary>
/// The record player in Riko's room: soft music that repeats until you stop it, also with the window closed. It never
/// starts by itself, and it stops when a game starts. The records are files in the "music" folder next to Riko.exe
/// (they come with the installer and are not in the source code).
/// Nothing starts or stops suddenly: a record comes in slowly, another one takes over while the first gets quiet, and
/// near its end a record fades into its own beginning.
/// </summary>
public static class RecordPlayer
{
    private const double FirstFade = 5, NextFade = 3, StopFade = 1.5;
    public static readonly IReadOnlyList<MusicRecord> All =
    [
        new("evening", "Evening", "Warm piano"),
        new("sunny", "Sunny", "Guitar and kalimba"),
        new("sleepy", "Sleepy", "For quiet nights"),
    ];

    /// <summary>One playing file. While a record changes there are two.</summary>
    private sealed class Deck
    {
        public required MediaPlayer Player;
        public required double Seconds;                // how long it takes to fade in, or out
        public double Level;                           // 0 silent, 1 as loud as you chose
        public bool Leaving;
    }

    private static readonly List<Deck> Decks = new();
    private static readonly DispatcherTimer Watch = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) };
    private static readonly Stopwatch Clock = new();
    private static double _volume = 0.13;
    private static bool _ready;

    /// <summary>The record that plays, or null.</summary>
    public static MusicRecord? Now { get; private set; }
    public static bool IsPlaying => Now is not null;
    /// <summary>Also while the last one is still getting quiet.</summary>
    public static bool IsHeard => Decks.Count > 0;

    /// <summary>This Windows can't play the record.</summary>
    public static event Action? Broken;

    private static string PathOf(MusicRecord record) => Path.Combine(AppContext.BaseDirectory, "music", record.Id + ".mp3");

    /// <summary>The records that are really there.</summary>
    public static IReadOnlyList<MusicRecord> Records => All.Where(r => File.Exists(PathOf(r))).ToList();

    /// <param name="percent">0 to 100. You hear it at once, also while you drag.</param>
    public static void SetVolume(int percent)
    {
        _volume = percent / 100.0;
        foreach (Deck deck in Decks) Mix(deck);
    }

    public static void Play(MusicRecord record)
    {
        if (record == Now || !File.Exists(PathOf(record)) || GameGuard.IsGameRunning) return;
        if (!_ready)
        {
            _ready = true;
            Watch.Tick += (_, _) => Turn();
            GameGuard.Changed += () => { if (GameGuard.IsGameRunning) StopNow(); };
        }
        bool first = Decks.Count == 0;
        Now = record;
        Leave(NextFade);
        Put(first ? FirstFade : NextFade);
    }

    /// <summary>It gets quiet, then it stops.</summary>
    public static void Stop()
    {
        Now = null;
        Leave(StopFade);
    }

    /// <summary>A game starts: silence at once.</summary>
    private static void StopNow()
    {
        Now = null;
        foreach (Deck deck in Decks) deck.Player.Close();
        Decks.Clear();
        Watch.Stop();
    }

    private static void Leave(double seconds)
    {
        foreach (Deck deck in Decks) (deck.Leaving, deck.Seconds) = (true, deck.Leaving ? Math.Min(deck.Seconds, seconds) : seconds);
    }

    private static void Put(double fade)
    {
        var deck = new Deck { Player = new MediaPlayer { Volume = 0 }, Seconds = fade };
        Decks.Add(deck);
        deck.Player.MediaFailed += (_, _) => { if (!Decks.Contains(deck)) return; StopNow(); Broken?.Invoke(); };      // a Windows without media parts
        deck.Player.MediaOpened += (_, _) => Mix(deck);
        deck.Player.MediaEnded += (_, _) =>
        {
            // Normally it has already faded into its own beginning.
            if (deck.Leaving) return;
            deck.Player.Position = TimeSpan.Zero;
            deck.Player.Play();
        };
        deck.Player.Open(new Uri(PathOf(Now!)));
        Mix(deck);
        deck.Player.Play();
        Clock.Restart();
        Watch.Start();
    }

    private static void Turn()
    {
        double passed = Math.Min(0.2, Clock.Elapsed.TotalSeconds);
        Clock.Restart();
        foreach (Deck deck in Decks.ToList())
        {
            if (!deck.Leaving && deck.Player.Position <= TimeSpan.Zero) continue;          // still opening: the fade starts with the first sound
            deck.Level = Math.Clamp(deck.Level + (deck.Leaving ? -passed : passed) / deck.Seconds, 0, 1);
            Mix(deck);
            if (!deck.Leaving || deck.Level > 0) continue;
            deck.Player.Close();
            Decks.Remove(deck);
        }
        if (Decks.Count == 0) { Watch.Stop(); return; }
        if (Now is null || Decks[^1] is not { Leaving: false, Level: >= 1, Player.NaturalDuration.HasTimeSpan: true } now) return;
        double length = now.Player.NaturalDuration.TimeSpan.TotalSeconds;
        if (length < NextFade * 3 || length - now.Player.Position.TotalSeconds > NextFade + 0.2) return;
        Leave(NextFade);
        Put(NextFade);
    }

    /// <summary>The curve makes two records together as loud as one while they change.</summary>
    private static void Mix(Deck deck) => deck.Player.Volume = _volume * Math.Sin(deck.Level * Math.PI / 2);
}
