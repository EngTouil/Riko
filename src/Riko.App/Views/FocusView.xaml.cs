using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Focus page: the ring with Riko's desk, what you work on, Start / Pause / Stop, and the way to the garden.</summary>
public partial class FocusView : UserControl
{
    private const double RingSize = 430, RingRadius = 204;

    /// <summary>The session length, and the task you picked (or null).</summary>
    public event Action<FocusPreset, TodoItem?>? StartRequested;
    public event Action? PauseRequested;
    public event Action? ResumeRequested;
    public event Action? StopRequested;
    /// <summary>"Did we finish it?" Yes.</summary>
    public event Action<TodoItem>? TaskFinished;

    private TodoList _todo = new();
    private GardenData _garden = new();
    private Guid? _taskId;
    private bool _paused;
    private bool _running;
    private Window? _window;

    public FocusView()
    {
        InitializeComponent();
        SlidingTabs.Attach(PresetPill, PresetPanel);

        StartButton.Click += (_, _) => StartRequested?.Invoke(SelectedPreset, Task);
        PauseButton.Click += (_, _) =>
        {
            if (_paused) ResumeRequested?.Invoke(); else PauseRequested?.Invoke();
        };
        TwoStep.Attach(StopButton, "Stop", () => StopRequested?.Invoke(), "Really stop?");
        ShortChoice.Checked += (_, _) => ShowIdle();
        LongChoice.Checked += (_, _) => ShowIdle();
        DeepChoice.Checked += (_, _) => ShowIdle();
        // The list closes when you click the button again, pick something, or click anywhere else.
        TaskButton.Click += (_, _) =>
        {
            if (TaskPopup.IsOpen) TaskPopup.IsOpen = false;
            else OpenChoices();
        };
        Loaded += (_, _) =>
        {
            if (_window is not null || Window.GetWindow(this) is not { } window) return;
            _window = window;
            window.PreviewMouseDown += (_, _) => { if (!TaskButton.IsMouseOver && !TaskPopup.Child.IsMouseOver) TaskPopup.IsOpen = false; };
            window.Deactivated += (_, _) => { if (!TaskPopup.Child.IsMouseOver) TaskPopup.IsOpen = false; };
        };
        YesButton.Click += (_, _) => Answer(finished: true);
        NotYetButton.Click += (_, _) => Answer(finished: false);
        GardenButton.Click += (_, _) => ShowGarden(true);
        Garden.BackRequested += () => ShowGarden(false);
        ShowIdle();
    }

    public void Attach(TodoList todo, GardenData garden, Action saveGarden)
    {
        _todo = todo;
        _garden = garden;
        Garden.Attach(garden, saveGarden);
    }

    /// <summary>Only the page you see moves.</summary>
    public void SetRunning(bool running)
    {
        Desk.SetRunning(running && TimerPage.Visibility == Visibility.Visible);
        if (!running) TaskPopup.IsOpen = false;
    }

    /// <summary>The page was opened: always the timer, with Short selected.</summary>
    public void Opened()
    {
        if (!_running) ShortChoice.IsChecked = true;
        if (Garden.Visibility == Visibility.Visible) ShowGarden(false);
    }

    private void ShowGarden(bool garden)
    {
        TimerPage.Visibility = garden ? Visibility.Collapsed : Visibility.Visible;
        Garden.Visibility = garden ? Visibility.Visible : Visibility.Collapsed;
        Desk.SetRunning(!garden);
        if (garden) Garden.Render();
        Motion.FadeIn(garden ? Garden : TimerPage, fromY: 14, seconds: 0.3);
        RikoSounds.Play(RikoSound.Tab);
    }

    // ------------------------------------------------------------------ the task

    private TodoItem? Task => _todo.Items.Find(i => i.Id == _taskId && !i.Done);

    /// <summary>"Focus on this" on the To-do page. A session that is already running keeps its task.</summary>
    public void Choose(TodoItem item)
    {
        if (_running) return;
        _garden.AskAbout = null;
        _taskId = item.Id;
        ShowTask();
    }

    private void OpenChoices()
    {
        if (_running) return;
        TaskChoices.Children.Clear();
        AddChoice("Nothing special", null);
        foreach (TodoItem item in _todo.Open()) AddChoice(item.Text, item.Id);
        TaskPopup.IsOpen = true;

        void AddChoice(string text, Guid? id)
        {
            var words = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
            words.SetResourceReference(TextBlock.ForegroundProperty, id is null ? "Muted" : "Ink");
            if (id == Task?.Id) words.FontWeight = FontWeights.SemiBold;
            var row = new Border { Child = words, Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
            row.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "Soft");
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (_, _) =>
            {
                _taskId = id;
                TaskPopup.IsOpen = false;
                ShowTask();
            };
            TaskChoices.Children.Add(row);
        }
    }

    private void Answer(bool finished)
    {
        TodoItem? item = _todo.Items.Find(i => i.Id == _garden.AskAbout);
        _garden.AskAbout = null;
        if (finished)
        {
            _taskId = null;
            if (item is { Done: false }) TaskFinished?.Invoke(item);
        }
        ShowTask();
    }

    private void ShowTask()
    {
        TodoItem? ask = _garden.AskAbout is { } id ? _todo.Items.Find(i => i.Id == id && !i.Done) : null;
        bool asking = ask is not null;
        TaskTitle.Text = asking ? "Did we finish it?" : "Working on";
        QuestionText.Text = ask?.Text ?? "";
        QuestionText.Visibility = AnswerButtons.Visibility = asking ? Visibility.Visible : Visibility.Collapsed;
        TaskButton.Visibility = asking ? Visibility.Collapsed : Visibility.Visible;
        string text = Task?.Text ?? "Nothing special";
        TaskText.Text = text;
        TaskButton.ToolTip = text.Length > 30 ? text : null;
        TaskButton.IsHitTestVisible = !_running;
        TaskArrow.Visibility = _running ? Visibility.Hidden : Visibility.Visible;
    }

    // ------------------------------------------------------------------ the timer

    private FocusPreset SelectedPreset =>
        LongChoice.IsChecked == true ? FocusPreset.Long :
        DeepChoice.IsChecked == true ? FocusPreset.Deep : FocusPreset.Short;

    /// <summary>Called a few times a second while the page is open.</summary>
    public void Update(FocusSession session, RoomMood riko, DateTime now)
    {
        TodayText.Text = _garden.TodayLine(now);
        ShowTask();
        double done = session.PhaseLength > TimeSpan.Zero ? session.Worked(now) / session.PhaseLength : 0;
        if (_garden.Growing is { } growing) Desk.ShowPlant(growing.Kind, growing.Size, Plants.Stage(done));
        else if (_garden.InPot is { } grown) Desk.ShowPlant(grown.Kind, grown.Size, Plants.Stages - 1);
        else Desk.ShowPlant(PlantKind.Fern, 0, _garden.Sprout ? 0 : -1);
        Desk.Refresh(session.Phase == FocusPhase.Off ? DeskWork.Free : session.IsPaused ? DeskWork.Paused :
                     session.Phase == FocusPhase.Focus ? DeskWork.Focusing : DeskWork.Break, riko);

        if (session.Phase == FocusPhase.Off)
        {
            if (_running) ShowIdle();
            return;
        }

        bool justStarted = !_running;
        _running = true;
        _paused = session.IsPaused;
        TimeText.Text = Format(session.Remaining(now));
        bool focus = session.Phase == FocusPhase.Focus;
        PhaseText.Text = _paused ? "Paused, take your time" : focus ? "Focusing together" : "Tea time!";
        ProgressArc.Data = Arc(1 - done);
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
        ShowTask();
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    /// <summary>The colored arc: the part of the time that is left, starting at the top, going clockwise.</summary>
    private static Geometry Arc(double fraction)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        const double r = RingRadius, c = RingSize / 2;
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
