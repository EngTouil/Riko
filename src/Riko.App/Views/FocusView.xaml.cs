using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Focus page: a countdown ring, preset choice, Start / Pause / Resume / Stop.</summary>
public partial class FocusView : UserControl
{
    private const double RingSize = 260, RingInset = 9;

    public event Action<FocusPreset>? StartRequested;
    public event Action? PauseRequested;
    public event Action? ResumeRequested;
    public event Action? StopRequested;

    private bool _paused;
    private bool _running;

    public FocusView()
    {
        InitializeComponent();
        SlidingTabs.Attach(PresetPill, PresetPanel);
        FocusRiko.Source = SpriteAssets.Portrait("portrait_focus");

        StartButton.Click += (_, _) => StartRequested?.Invoke(SelectedPreset);
        PauseButton.Click += (_, _) =>
        {
            if (_paused) ResumeRequested?.Invoke(); else PauseRequested?.Invoke();
        };
        StopButton.Click += (_, _) => StopRequested?.Invoke();
        ShortChoice.Checked += (_, _) => ShowIdle();
        LongChoice.Checked += (_, _) => ShowIdle();
        DeepChoice.Checked += (_, _) => ShowIdle();
        ShowIdle();
    }

    private FocusPreset SelectedPreset =>
        LongChoice.IsChecked == true ? FocusPreset.Long :
        DeepChoice.IsChecked == true ? FocusPreset.Deep : FocusPreset.Short;

    /// <summary>Called a few times a second while the window is open.</summary>
    public void Update(FocusSession session, DateTime now)
    {
        if (session.Phase == FocusPhase.Off)
        {
            if (_running) ShowIdle();
            return;
        }

        bool justStarted = !_running;
        _running = true;
        _paused = session.IsPaused;
        TimeSpan left = session.Remaining(now);
        TimeText.Text = Format(left);
        bool focus = session.Phase == FocusPhase.Focus;
        PhaseText.Text = _paused ? "Paused, take your time" : focus ? "Focusing together" : "Stretch time!";
        double fraction = session.PhaseLength.TotalSeconds > 0 ? left.TotalSeconds / session.PhaseLength.TotalSeconds : 0;
        ProgressArc.Data = Arc(fraction);
        ProgressArc.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, focus ? "Accent" : "EnergyColor");
        ProgressArc.Opacity = _paused ? 0.45 : 1;

        StartButton.Visibility = Visibility.Collapsed;
        RunningButtons.Visibility = Visibility.Visible;
        if (justStarted) Motion.FadeIn(RunningButtons, fromY: 8, seconds: 0.25);
        PauseButton.Content = _paused ? "Resume" : "Pause";
        PresetBox.IsEnabled = false;
    }

    private void ShowIdle()
    {
        bool wasRunning = _running;
        _running = false;
        _paused = false;
        TimeText.Text = Format(TimeSpan.FromMinutes(SelectedPreset.FocusMinutes));
        PhaseText.Text = "Ready when you are";
        ProgressArc.Data = Arc(1);
        ProgressArc.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
        ProgressArc.Opacity = 1;
        StartButton.Visibility = Visibility.Visible;
        RunningButtons.Visibility = Visibility.Collapsed;
        if (wasRunning) Motion.FadeIn(StartButton, fromY: 8, seconds: 0.25);
        PresetBox.IsEnabled = true;
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    /// <summary>The colored arc: the part of the time that is left, starting at the top, going clockwise.</summary>
    private static Geometry Arc(double fraction)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        double r = RingSize / 2 - RingInset - 6, c = RingSize / 2;   // the middle of the 14 px stroke
        if (fraction <= 0.0001) return Geometry.Empty;
        if (fraction >= 0.9999) return new EllipseGeometry(new Point(c, c), r, r);

        double angle = fraction * 2 * Math.PI;
        var start = new Point(c, c - r);
        var end = new Point(c + r * Math.Sin(angle), c - r * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(end, new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
