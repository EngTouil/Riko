using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Riko.Core;

namespace Riko.App;

/// <summary>Focus page: Riko's desk with the time on his chalkboard, what you work on, Start / Pause / Stop, and the garden.</summary>
public partial class FocusView : UserControl
{
    /// <summary>The session length, and the task you picked (or null).</summary>
    public event Action<FocusPreset, TodoItem?>? StartRequested;
    public event Action? PauseRequested;
    public event Action? ResumeRequested;
    public event Action? StopRequested;
    /// <summary>Go on with the focus that was cut off when Riko closed.</summary>
    public event Action? ContinueRequested;
    /// <summary>"Did we finish it?" Yes.</summary>
    public event Action<TodoItem>? TaskFinished;

    private TodoList _todo = new();
    private GardenData _garden = new();
    private Action _saveGarden = () => { };
    private Guid? _taskId;
    private bool _paused;
    private bool _running;
    private Window? _window;
    private bool _listBelow;

    public FocusView()
    {
        InitializeComponent();
        SlidingTabs.Attach(PresetPill, PresetPanel);

        StartButton.Click += (_, _) => StartRequested?.Invoke(SelectedPreset, Task);
        PauseButton.Click += (_, _) =>
        {
            if (_paused) ResumeRequested?.Invoke(); else PauseRequested?.Invoke();
        };
        Hold.Attach(StopButton, "Hold to stop", () => StopRequested?.Invoke());
        ShortChoice.Checked += (_, _) => ShowIdle();
        LongChoice.Checked += (_, _) => ShowIdle();
        DeepChoice.Checked += (_, _) => ShowIdle();
        // Placed by hand: some PCs have menus set to open to the left, and then it would hang out of the window.
        TaskPopup.CustomPopupPlacementCallback = (list, button, _) => new[]
        {
            new CustomPopupPlacement(new Point(0, _listBelow ? button.Height + 4 : -list.Height - 4), PopupPrimaryAxis.Vertical),
        };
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
        Desk.GardenRequested += () => ShowGarden(true);
        BoardText.Margin = new Thickness(DeskScene.Board.X, DeskScene.Board.Y, 0, 0);
        BoardText.Width = DeskScene.Board.Width;
        Garden.BackRequested += () => ShowGarden(false);
        ShowIdle();
    }

    public void Attach(TodoList todo, GardenData garden, Action saveGarden)
    {
        _todo = todo;
        _garden = garden;
        _saveGarden = saveGarden;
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
        RikoSounds.Play(RikoSound.Page);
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
        foreach (TodoItem item in _todo.Open()) AddChoice(item.Text, item.Id);
        if (TaskChoices.Children.Count == 0)
        {
            var hint = new TextBlock { Text = "No tasks yet. Add one in To-do!", Margin = new Thickness(12, 3, 12, 4) };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            TaskChoices.Children.Add(hint);
        }
        else AddChoice("Nothing special", null, at: 0);
        // Below the button if there is room in the window, above it otherwise.
        var box = (FrameworkElement)TaskPopup.Child;
        box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _listBelow = TaskButton.TranslatePoint(new Point(0, TaskButton.ActualHeight), this).Y + 4 + box.DesiredSize.Height < ActualHeight + 18;      // the window has a 24 wide edge below the page
        TaskPopup.IsOpen = true;

        void AddChoice(string text, Guid? id, int? at = null)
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
            TaskChoices.Children.Insert(at ?? TaskChoices.Children.Count, row);
        }
    }

    private void Answer(bool finished)
    {
        if (_garden.AskAbout is null && _garden.Unfinished is not null)
        {
            if (finished) ContinueRequested?.Invoke();
            else
            {
                _garden.Unfinished = null;       // the minutes you did are counted already
                _saveGarden();
                ShowTask();
            }
            return;
        }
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
        UnfinishedFocus? cut = ask is null && !_running && _garden.CanContinue(DateTime.Now) ? _garden.Unfinished : null;
        bool asking = ask is not null || cut is not null;
        if (ask is not null) QuestionText.Text = $"Did we finish “{ask.Text}”?";
        else if (cut is not null) QuestionText.Text = $"We stopped at {(int)cut.Worked.TotalMinutes} of {cut.Plant.Minutes} min. Go on?";
        YesButton.Content = cut is null ? "Yes!" : "Go on";
        NotYetButton.Content = cut is null ? "Not yet" : "No thanks";
        Show(QuestionRow, asking);
        Show(TaskRow, !asking && !_running);         // while it runs, the board says it
        Show(TodayText, !asking && !_running);
        string text = Task?.Text ?? "Nothing special";
        TaskText.Text = text;
        TaskButton.ToolTip = text.Length > 40 ? text : null;
    }

    private static void Show(UIElement part, bool visible) => part.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    // ------------------------------------------------------------------ the timer

    private FocusPreset SelectedPreset =>
        LongChoice.IsChecked == true ? FocusPreset.Long :
        DeepChoice.IsChecked == true ? FocusPreset.Deep : FocusPreset.Short;

    /// <summary>Called a few times a second while the page is open.</summary>
    public void Update(FocusSession session, RoomMood riko)
    {
        DateTime now = session.Time.Now;
        TodayText.Text = _garden.TodayLine(DateTime.Now);
        ShowTask();
        int plants = _garden.Plants.Count;
        Desk.ShowShelf(plants > 0 ? _garden.Plants[^1] : null, plants > 1 ? _garden.Plants[^2] : null);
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
        PhaseText.Text = _paused ? "Paused, take your time" : !focus ? "Tea time!" : _garden.Growing?.Task ?? "Focusing together";
        TimeBar.Width = TimeTrack.Width * Math.Clamp(1 - done, 0, 1);
        TimeText.Opacity = TimeTrack.Opacity = _paused ? 0.55 : 1;

        if (justStarted)
        {
            StartButton.Visibility = Visibility.Collapsed;
            Motion.FadeOut(PresetBox, 0.15, () => { if (_running) PresetBox.Visibility = Visibility.Collapsed; });
            Bar.Start(fromButton: focus && session.Worked(now) < TimeSpan.FromSeconds(3), done);
            RunningButtons.Visibility = Visibility.Visible;
            RunningButtons.BeginAnimation(OpacityProperty, new DoubleAnimationUsingKeyFrames      // after the button has left that place
            {
                KeyFrames = { new DiscreteDoubleKeyFrame(0, TimeSpan.Zero), new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(0.24)), new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(0.5)) },
            });
        }
        int length = (int)Math.Round(session.PhaseLength.TotalMinutes), left = (int)Math.Ceiling(session.Remaining(now).TotalMinutes);
        Bar.Show(done, focus ? $"{Math.Clamp(length - left, 0, length)} of {length} min" : left <= 1 ? "Break: the last minute" : $"Break: {left} min left", _paused);
        PauseButton.Content = _paused ? "Resume" : "Pause";
    }

    private void ShowIdle()
    {
        bool wasRunning = _running;
        _running = false;
        _paused = false;
        TimeText.Text = Format(TimeSpan.FromMinutes(SelectedPreset.FocusMinutes));
        PhaseText.Text = "Ready when you are";
        TimeBar.Width = TimeTrack.Width;
        TimeText.Opacity = TimeTrack.Opacity = 1;
        RunningButtons.Visibility = Visibility.Collapsed;
        PresetBox.BeginAnimation(OpacityProperty, null);
        PresetBox.Visibility = Visibility.Visible;
        if (wasRunning)
        {
            Motion.FadeIn(PresetBox, fromY: 0, seconds: 0.4);
            Bar.Leave(() => { if (!_running) StartButton.Visibility = Visibility.Visible; });
        }
        else if (Bar.Visibility != Visibility.Visible) StartButton.Visibility = Visibility.Visible;
        ShowTask();
    }

    private static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
}
