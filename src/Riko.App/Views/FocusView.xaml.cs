using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Focus page: a countdown ring, preset choice, Start / Pause / Resume / Stop.</summary>
public partial class FocusView : UserControl
{
    private const double RingSize = 260, RingInset = 8;

    public event Action<FocusPreset>? StartRequested;
    public event Action? PauseRequested;
    public event Action? ResumeRequested;
    public event Action? StopRequested;

    private bool _paused;

    public FocusView()
    {
        InitializeComponent();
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

    /// <summary>Called every half second while the window is open.</summary>
    public void Update(FocusSession session, DateTime now)
    {
        if (session.Phase == FocusPhase.Off)
        {
            ShowIdle();
            return;
        }

        _paused = session.IsPaused;
        TimeSpan left = session.Remaining(now);
        TimeText.Text = Format(left);
        string phase = session.Phase == FocusPhase.Focus ? "Focus" : "Break";
        PhaseText.Text = _paused ? $"{phase} · paused" : phase;
        double fraction = session.PhaseLength.TotalSeconds > 0 ? left.TotalSeconds / session.PhaseLength.TotalSeconds : 0;
        ProgressArc.Data = Arc(fraction);
        ProgressArc.Stroke = (Brush)FindResource(session.Phase == FocusPhase.Focus ? "Accent" : "Muted");

        StartButton.Visibility = Visibility.Collapsed;
        RunningButtons.Visibility = Visibility.Visible;
        PauseButton.Content = _paused ? "Resume" : "Pause";
        PresetPanel.IsEnabled = false;
    }

    private void ShowIdle()
    {
        _paused = false;
        TimeText.Text = Format(TimeSpan.FromMinutes(SelectedPreset.FocusMinutes));
        PhaseText.Text = "Ready";
        ProgressArc.Data = Arc(1);
        ProgressArc.Stroke = (Brush)FindResource("Accent");
        StartButton.Visibility = Visibility.Visible;
        RunningButtons.Visibility = Visibility.Collapsed;
        PresetPanel.IsEnabled = true;
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    /// <summary>The green arc: the part of the time that is left, starting at the top, going clockwise.</summary>
    private static Geometry Arc(double fraction)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        double r = RingSize / 2 - RingInset, c = RingSize / 2;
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
