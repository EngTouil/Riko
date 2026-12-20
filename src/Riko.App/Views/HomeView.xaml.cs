using System;
using System.Windows;
using System.Windows.Controls;
using Riko.Core;

namespace Riko.App;

/// <summary>Home: Riko live, what it's up to, and how it feels.</summary>
public partial class HomeView : UserControl
{
    private SpritePlayer? _live;
    private RikoMood? _mood;
    private string _lastActivity = "";

    public HomeView()
    {
        InitializeComponent();
        // Bars need the track width; redraw them (without animation) when it is known or changes.
        HappyTrack.SizeChanged += (_, _) => DrawBars(animate: false);
        EnergyTrack.SizeChanged += (_, _) => DrawBars(animate: false);
        BoredTrack.SizeChanged += (_, _) => DrawBars(animate: false);
    }

    public void Attach(RikoMood mood)
    {
        _mood = mood;
        _live = new SpritePlayer(LiveRiko, SpriteAssets.Manifest, SpriteAssets.LoadSheet);
        _live.Play("idle");
    }

    /// <summary>Called a few times a second while the window is open.</summary>
    public void Refresh(string activity, string animation, string? focusLine)
    {
        if (activity != _lastActivity)
        {
            _lastActivity = activity;
            ActivityText.Text = activity;
            if (IsVisible) Motion.FadeIn(ActivityText, fromY: 6, seconds: 0.25);
        }

        FocusStatusText.Text = focusLine ?? "";
        FocusStatusText.Visibility = focusLine is null ? Visibility.Collapsed : Visibility.Visible;
        if (_live is not null && _live.Has(animation)) _live.Play(animation);
        DrawBars(animate: true);
    }

    private void DrawBars(bool animate)
    {
        if (_mood is null) return;
        SetBar(HappyBar, HappyTrack, _mood.Happiness, animate);
        SetBar(EnergyBar, EnergyTrack, _mood.Energy, animate);
        SetBar(BoredBar, BoredTrack, _mood.Boredom, animate);
        HappyWord.Text = _mood.HappinessWord;
        EnergyWord.Text = _mood.EnergyWord;
        BoredWord.Text = _mood.BoredomWord;
    }

    private static void SetBar(FrameworkElement bar, FrameworkElement track, double value, bool animate)
    {
        if (track.ActualWidth <= 0) return;
        double width = Math.Max(10, track.ActualWidth * value / 100);   // never thinner than a dot
        if (animate && bar.Tag is double last && Math.Abs(last - width) < 0.5) return;   // already heading there
        bar.Tag = width;
        Motion.AnimateWidth(bar, width, animate);
    }

    /// <summary>Stops the live animation while the window is hidden, to save CPU.</summary>
    public void SetRunning(bool running)
    {
        if (_live is null) return;
        if (running) _live.Resume(); else _live.Pause();
    }
}
