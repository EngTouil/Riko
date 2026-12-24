using System;
using System.Windows.Controls;
using Riko.Core;

namespace Riko.App;

/// <summary>Home: Riko's room, how close you two are, and how he feels.</summary>
public partial class HomeView : UserControl
{
    private RikoMood? _mood;

    public HomeView() => InitializeComponent();

    public void Attach(RikoMood mood, HomeData home, GardenData garden, Action save)
    {
        _mood = mood;
        Room.Attach(mood, home, garden, save);
    }

    /// <summary>Called a few times a second while the window is open.</summary>
    public void Refresh(RoomMood now, string? focusLine)
    {
        Room.Refresh(now);
        if (_mood is null) return;
        Feelings.Show(_mood);
        int days = Math.Max(1, (DateTime.Today - _mood.FirstMet.Date).Days + 1);
        string together = days == 1 ? "Your first day together" : $"{days} days together";
        // While you focus, the timer is more useful than the next gift.
        Bond.Show(_mood.Hearts, _mood.Bond, _mood.BondWord,
                  focusLine ?? (RoomGifts.Next(_mood.Bond) is { } gift ? $"{together}  ·  Next: {RoomGifts.Name(gift)}" : together));
    }

    /// <summary>You blew out the candle on a birthday cake.</summary>
    public event Action? CandleBlown { add => Room.CandleBlown += value; remove => Room.CandleBlown -= value; }

    /// <summary>The window opened: Riko has something to say.</summary>
    public void Welcome() => Room.Welcome();

    /// <summary>Stops the live animation while the window is hidden, to save CPU.</summary>
    public void SetRunning(bool running) => Room.SetRunning(running);
}
