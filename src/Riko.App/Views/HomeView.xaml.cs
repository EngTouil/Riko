using System;
using System.Windows;
using System.Windows.Controls;
using Riko.Core;

namespace Riko.App;

/// <summary>Home: Riko's room, how close you two are, and how he feels.</summary>
public partial class HomeView : UserControl
{
    private RikoMood? _mood;

    public HomeView()
    {
        InitializeComponent();
        Decor.Attach(Room);
        Decor.Done += StopDecorating;
        DecorateButton.MouseLeftButtonUp += (_, _) => Decorate();
        DecorateButton.MouseEnter += (_, _) => DecorateButton.BeginAnimation(OpacityProperty, Motion.To(0.8, 0.12));
        DecorateButton.MouseLeave += (_, _) => DecorateButton.BeginAnimation(OpacityProperty, Motion.To(1, 0.2));
    }

    public void Attach(RikoMood mood, HomeData home, GardenData garden, WalletData wallet, Action save)
    {
        _mood = mood;
        Room.Attach(mood, home, garden, wallet, save);
    }

    /// <summary>The buttons for decorating come in place of the hearts and the cards.</summary>
    /// <param name="thing">Something from the shop that goes into the room now.</param>
    public void Decorate(string? thing = null)
    {
        Room.StartDecorating();
        Decor.Open(thing);
        if (Decor.IsVisible) return;
        Life.Visibility = Visibility.Hidden;             // keeps its place, so the room doesn't jump
        Decor.Visibility = Visibility.Visible;
        Motion.FadeIn(Decor, 8, 0.25);
        RikoSounds.Play(RikoSound.Page);
    }

    private void StopDecorating()
    {
        Room.StopDecorating();
        if (Life.Visibility == Visibility.Visible) return;
        Decor.Visibility = Visibility.Collapsed;
        Life.Visibility = Visibility.Visible;
        Motion.FadeIn(Life, 8, 0.25);
    }

    /// <summary>It stands in the room, or hangs on the wall.</summary>
    public bool IsInRoom(string thing) => Room.Plan.Where(thing) is not null || RoomCatalog.Find(thing) is { } paint && RoomPlan.IsPaint(paint) && Room.Plan.InUse(paint.Zone).Id == thing;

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

    /// <summary>Seeds were in the parcel.</summary>
    public event Action? SeedsFound { add => Room.SeedsFound += value; remove => Room.SeedsFound -= value; }

    /// <param name="friend">The name of Riko's friend, for the letters.</param>
    public void KnowFriend(Func<string> friend) => Room.FriendName = friend;

    /// <summary>Letters, gifts and rare moments: the switch in Settings.</summary>
    public void UseSurprises(bool on) => Room.SurprisesOn = on;

    /// <summary>You clicked the wardrobe in his room.</summary>
    public event Action? WardrobeOpened { add => Room.WardrobeOpened += value; remove => Room.WardrobeOpened -= value; }

    /// <summary>The window opened: Riko has something to say.</summary>
    public void Welcome() => Room.Welcome();

    /// <summary>Stops the live animation while the window is hidden, to save CPU.</summary>
    public void SetRunning(bool running)
    {
        if (!running) StopDecorating();
        Room.SetRunning(running);
    }
}
