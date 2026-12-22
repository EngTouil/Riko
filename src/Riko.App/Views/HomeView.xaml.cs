using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Riko.Core;

namespace Riko.App;

/// <summary>Home: Riko live, what it's up to, and how it feels.</summary>
public partial class HomeView : UserControl
{
    private SpritePlayer? _live;
    private RikoMood? _mood;
    private string _lastActivity = "";
    private int _shownHearts = -1;
    private const string HeartShape = "M12,21 C5,15 2,12 2,8 A5,5 0 0 1 12,6 A5,5 0 0 1 22,8 C22,12 19,15 12,21 Z";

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
        _live = new SpritePlayer(LiveRiko, SpriteAssets.Manifest, SpriteAssets.Frames);
        _live.Play("idle");
        LayoutLive(facingRight: false);
    }

    /// <summary>Called a few times a second while the window is open.</summary>
    public void Refresh(string activity, string animation, bool facingRight, string? focusLine)
    {
        if (activity != _lastActivity)
        {
            _lastActivity = activity;
            ActivityText.Text = activity;
            if (IsVisible) Motion.FadeIn(ActivityText, fromY: 6, seconds: 0.25);
        }

        FocusStatusText.Text = focusLine ?? "";
        FocusStatusText.Visibility = focusLine is null ? Visibility.Collapsed : Visibility.Visible;
        // Turning and taking off are short steps between two poses: skip them here.
        if (_live is not null && _live.Has(animation) && !animation.Contains("turn") && !animation.StartsWith("takeoff"))
        {
            _live.Play(animation, keepPlace: animation.StartsWith("idle") && _live.CurrentName?.StartsWith("idle") == true);
            LayoutLive(facingRight);
        }
        DrawBars(animate: true);
        DrawHearts();
    }

    private const double LiveUnit = 6, FeetX = 114, FeetY = 178;   // size of one sprite pixel; where the feet stand in the circle

    private void LayoutLive(bool facingRight)
    {
        AnimationInfo info = _live!.Current;
        LiveRiko.Width = info.FrameWidth * LiveUnit;
        LiveRiko.Height = info.FrameHeight * LiveUnit;
        Canvas.SetLeft(LiveRiko, FeetX - (facingRight ? info.FrameWidth - info.AnchorX : info.AnchorX) * LiveUnit);
        Canvas.SetTop(LiveRiko, FeetY - info.AnchorY * LiveUnit);
        LiveRiko.RenderTransform = new ScaleTransform(facingRight ? -1 : 1, 1);
    }

    /// <summary>Five hearts: how close you and Riko are.</summary>
    private void DrawHearts()
    {
        if (_mood is null) return;
        BondText.Text = _mood.BondWord;
        if (_mood.Hearts == _shownHearts) return;
        bool grew = _shownHearts >= 0 && _mood.Hearts > _shownHearts;
        _shownHearts = _mood.Hearts;
        HeartRow.Children.Clear();
        for (int i = 0; i < 5; i++)
        {
            var heart = new Viewbox
            {
                Width = 16,
                Height = 16,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Child = new Path
                {
                    Data = Geometry.Parse(HeartShape),
                    Fill = (Brush)FindResource(i < _mood.Hearts ? "HappyColor" : "ToggleOff"),
                },
            };
            HeartRow.Children.Add(heart);
            if (grew && i == _mood.Hearts - 1) Motion.FadeIn(heart, fromY: 6, seconds: 0.5);   // the new heart pops in
        }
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
