using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

public enum MainPage { Home, Focus, Todo, Flock, Games, Settings }

/// <summary>
/// Riko's main window: Home · Focus · To-do · Flock · Games · Settings. Closing it only hides it;
/// Riko keeps living on the desktop.
/// </summary>
public partial class MainWindow : Window
{
    private readonly FocusSession _focus;
    private readonly Func<BirdWindow?> _bird;
    private readonly RikoMood _mood;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private MainPage _page = MainPage.Home;
    private bool _hiding;

    public event Action<FocusPreset, TodoItem?>? StartFocusRequested;
    public event Action? PauseFocusRequested;
    public event Action? ResumeFocusRequested;
    public event Action? StopFocusRequested;
    public event Action<RikoSettings>? SettingsChanged;
    /// <summary>The tour is over. True: went through to the end.</summary>
    public event Action<bool>? TourDone;
    /// <summary>You changed a setting.</summary>
    public event Action? SettingTouched;
    public event Action<string>? BackupRequested;
    public event Action<System.Collections.Generic.IReadOnlyDictionary<string, string>>? RestoreRequested;
    /// <summary>A to-do was checked off.</summary>
    public event Action? TaskCompleted;
    /// <summary>A game was played to the end: against whom, and did you win (1), lose (-1) or neither (0)?</summary>
    public event Action<Rival, int>? GamePlayed;
    public event Action<string>? RenameFriendRequested;
    public event Action<PixelPoint?>? FriendToDesktopRequested;
    public event Action? FriendToBranchRequested;

    public MainWindow(FocusSession focus, TodoList todo, Action saveTodo, RikoMood mood, HomeData home, Action saveHome, GardenData garden, Action saveGarden, Func<BirdWindow?> bird,
                      FlockFriend friend, Action<FlockMoment> together, GamesData games, Action saveGames)
    {
        InitializeComponent();
        _focus = focus;
        _bird = bird;

        _mood = mood;
        Logo.Source = SpriteAssets.Portrait();
        PlantLeft.Source = SpriteAssets.Picture("plant_fern.png");
        PlantRight.Source = SpriteAssets.Picture("plant_flowers.png");
        LogoArea.MouseLeftButtonUp += (_, _) => LogoGiggle();
        HomePage.Attach(mood, home, garden, saveHome);
        FocusPage.Attach(todo, garden, saveGarden);
        FocusPage.TaskFinished += item =>
        {
            todo.Toggle(item.Id);
            saveTodo();
            TaskCompleted?.Invoke();
        };
        SettingsPage.FirstMet = mood.FirstMet;
        void SoftPlants() => PlantLeft.Opacity = PlantRight.Opacity = Theme.IsDark ? 0.8 : 1;
        SoftPlants();
        Theme.Changed += () =>
        {
            SoftPlants();
            if (_page == MainPage.Todo) TodoPage.Render();
        };
        TodoPage.Attach(todo, saveTodo);
        TodoPage.TaskCompleted += () => TaskCompleted?.Invoke();
        TodoPage.RikoCalled += () => _bird()?.DanceForYou();
        TodoPage.FocusRequested += item =>
        {
            FocusPage.Choose(item);
            FocusTab.IsChecked = true;
        };
        SlidingTabs.Attach(TabPill, TabPanel);
        ShowPage(MainPage.Home);

        HomeTab.Checked += (_, _) => ShowPage(MainPage.Home);
        FocusTab.Checked += (_, _) => ShowPage(MainPage.Focus);
        TodoTab.Checked += (_, _) => ShowPage(MainPage.Todo);
        FlockTab.Checked += (_, _) => ShowPage(MainPage.Flock);

        GamesTab.Checked += (_, _) => ShowPage(MainPage.Games);
        GamesPage.Attach(games, friend, saveGames);
        GamesPage.Played += (rival, result) => GamePlayed?.Invoke(rival, result);

        FlockPage.Attach(friend, together);
        FlockPage.RenameRequested += name => RenameFriendRequested?.Invoke(name);
        FlockPage.DesktopRequested += from => FriendToDesktopRequested?.Invoke(from);
        FlockPage.BranchRequested += () => FriendToBranchRequested?.Invoke();
        SettingsTab.Checked += (_, _) => ShowPage(MainPage.Settings);

        FocusPage.StartRequested += (preset, task) => StartFocusRequested?.Invoke(preset, task);
        FocusPage.PauseRequested += () => PauseFocusRequested?.Invoke();
        FocusPage.ResumeRequested += () => ResumeFocusRequested?.Invoke();
        FocusPage.StopRequested += () => StopFocusRequested?.Invoke();

        SettingsPage.SettingsChanged += s => SettingsChanged?.Invoke(s);
        SettingsPage.TourRequested += () => TourRequested?.Invoke();
        Tour.SettingsChanged += s => SettingsChanged?.Invoke(s);
        Tour.Finished += toTheEnd =>
        {
            TabBar.Visibility = LogoArea.Visibility = Visibility.Visible;
            Tour.Visibility = Visibility.Collapsed;
            TourDone?.Invoke(toTheEnd);
        };
        _home = home;
        _saveHome = saveHome;
        HomePage.CandleBlown += () => Confetti.Throw(Party);
        SettingsPage.Touched += () => SettingTouched?.Invoke();
        SettingsPage.BackupRequested += path => BackupRequested?.Invoke(path);
        SettingsPage.RestoreRequested += files => RestoreRequested?.Invoke(files);
        SettingsPage.ShowRequested += () => _bird()?.CrazyShow();
        SettingsPage.DizzyRequested += () => _bird()?.GetDizzy();

        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseButton.Click += (_, _) => HideSmooth();
        Header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && !LogoArea.IsMouseOver) DragMove();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) HideSmooth();
        };

        _refresh.Tick += (_, _) => RefreshNow();
        SourceInitialized += (_, _) =>
        {
            Thickness edge = Root.Margin;
            DesktopSensors.SetAppWindow(Handle, new PixelRect((int)edge.Left, (int)edge.Top, (int)edge.Right, (int)edge.Bottom));
        };
        Loaded += (_, _) => MakeRoomAbove();
        IsVisibleChanged += (_, _) => UpdateRunning();
        StateChanged += (_, _) => UpdateRunning();
    }

    /// <summary>Only refresh while you can see the window, and only animate Riko while you see Home.</summary>
    private void UpdateRunning()
    {
        bool seen = IsVisible && WindowState != WindowState.Minimized;
        HomePage.SetRunning(seen && _page == MainPage.Home && !IsTouring);
        FocusPage.SetRunning(seen && _page == MainPage.Focus);
        FlockPage.SetRunning(seen && _page == MainPage.Flock);
        GamesPage.SetRunning(seen && _page == MainPage.Games);
        if (seen) { RefreshNow(); _refresh.Start(); }
        else _refresh.Stop();
        if (seen && !_seen) Appeared?.Invoke(Handle);
        _seen = seen;
    }

    private bool _seen;

    /// <summary>The window just opened, or came back after being minimized.</summary>
    public event Action<nint>? Appeared;

    private nint Handle => new WindowInteropHelper(this).Handle;

    /// <summary>The first time it opens: a bit lower if there is no room for Riko above it (small or zoomed screens).</summary>
    private void MakeRoomAbove()
    {
        int dpi = WindowTools.Dpi(Handle);
        double needed = (BirdWindow.HeadroomAt(dpi) + 2) * 96.0 / dpi;
        Rect work = SystemParameters.WorkArea;
        double lowest = work.Bottom - (ActualHeight - Root.Margin.Bottom);
        double top = work.Top + needed - Root.Margin.Top;
        if (Top < top && top <= lowest) Top = top;
    }

    public void LoadSettings(RikoSettings settings) => SettingsPage.Load(settings);

    private readonly HomeData _home;
    private readonly Action _saveHome;

    /// <summary>"Show the tour again" in Settings.</summary>
    public event Action? TourRequested;

    private bool IsTouring => Tour.Visibility == Visibility.Visible;

    /// <summary>The 3 steps. Until they are done (or skipped) there are no pages.</summary>
    public void StartTour(RikoSettings settings)
    {
        TabBar.Visibility = Visibility.Hidden;
        LogoArea.Visibility = Visibility.Hidden;
        ShowPage(MainPage.Home);
        HomePage.Visibility = PlantLeft.Visibility = PlantRight.Visibility = Visibility.Collapsed;
        Tour.Visibility = Visibility.Visible;
        Tour.Start(settings);
        UpdateRunning();
    }

    /// <summary>After the tour: Home, as if the window just opened.</summary>
    public void ShowHome()
    {
        HomeTab.IsChecked = true;
        ShowPage(MainPage.Home);
        Greet();
    }

    private void Greet()
    {
        HomePage.Welcome();
        if (!SpecialDay.WantsConfetti(_home)) return;
        _saveHome();
        Pixels.After(0.6, () => Confetti.Throw(Party));
    }

    /// <summary>A task came from the tray menu.</summary>
    public void TasksChanged()
    {
        if (_page == MainPage.Todo && IsVisible) TodoPage.Render();
    }

    /// <summary>Opens the window (or brings it to the front) on a page.</summary>
    public void Open(MainPage? page = null)
    {
        if (page is { } p && !IsTouring)
        {
            RadioButton tab = p switch
            {
                MainPage.Focus => FocusTab,
                MainPage.Todo => TodoTab,
                MainPage.Flock => FlockTab,
                MainPage.Games => GamesTab,
                MainPage.Settings => SettingsTab,
                _ => HomeTab,
            };
            tab.IsChecked = true;
        }
        bool wasHidden = !IsVisible || _hiding;
        if (wasHidden && page is null && !IsTouring) HomeTab.IsChecked = true;   // it always opens on Home
        _hiding = false;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (!wasHidden) return;
        PopIn();
        if (!IsTouring) Greet();
    }

    /// <summary>The window fades in and grows a little, with a soft bounce.</summary>
    private void PopIn()
    {
        var scale = (ScaleTransform)Root.RenderTransform;
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.22)) { EasingFunction = Motion.EaseOut });
        var grow = new DoubleAnimation(0.94, 1, TimeSpan.FromSeconds(0.35)) { EasingFunction = Motion.Springy };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    /// <summary>The window shrinks a little and fades out, then hides.</summary>
    private void HideSmooth()
    {
        if (_hiding || !IsVisible) return;
        _hiding = true;
        var scale = (ScaleTransform)Root.RenderTransform;
        var shrink = Motion.To(0.96, 0.15);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
        var fade = Motion.To(0, 0.15);
        fade.Completed += (_, _) =>
        {
            if (_hiding) Hide();   // not if the tray icon reopened it meanwhile
            _hiding = false;
        };
        Root.BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>The ✕ (and Alt+F4) only hide the window. App.Shutdown closes it for real.</summary>
    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private void ShowPage(MainPage page)
    {
        bool changed = page != _page;
        _page = page;
        HomePage.Visibility = page == MainPage.Home ? Visibility.Visible : Visibility.Collapsed;
        FocusPage.Visibility = page == MainPage.Focus ? Visibility.Visible : Visibility.Collapsed;
        TodoPage.Visibility = page == MainPage.Todo ? Visibility.Visible : Visibility.Collapsed;
        FlockPage.Visibility = page == MainPage.Flock ? Visibility.Visible : Visibility.Collapsed;
        GamesPage.Visibility = page == MainPage.Games ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == MainPage.Settings ? Visibility.Visible : Visibility.Collapsed;
        PlantRight.Visibility = page is not MainPage.Todo ? Visibility.Collapsed : Visibility.Visible;   // no empty corner there
        PlantLeft.Visibility = page is MainPage.Home or MainPage.Focus or MainPage.Flock or MainPage.Games ? Visibility.Collapsed : Visibility.Visible;
        if (page == MainPage.Focus) FocusPage.Opened();
        if (page == MainPage.Todo) { TodoPage.Render(); TodoPage.FocusInput(); }
        UpdateRunning();

        // The new page slides up softly.
        UIElement shown = page switch
        {
            MainPage.Focus => FocusPage,
            MainPage.Todo => TodoPage,
            MainPage.Flock => FlockPage,
            MainPage.Games => GamesPage,
            MainPage.Settings => SettingsPage,
            _ => HomePage,
        };
        if (!changed || !IsVisible) return;
        Motion.FadeIn(shown, fromY: 14, seconds: 0.32);
        RikoSounds.Play(RikoSound.Tab);
    }

    /// <summary>Click the logo: it wiggles and giggles.</summary>
    private void LogoGiggle()
    {
        var both = (TransformGroup)Logo.RenderTransform;
        var wiggle = new DoubleAnimationUsingKeyFrames();
        double[] angles = { -12, 11, -8, 6, -3, 0 };
        for (int i = 0; i < angles.Length; i++)
            wiggle.KeyFrames.Add(new EasingDoubleKeyFrame(angles[i], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.09 * (i + 1)))));
        both.Children[0].BeginAnimation(RotateTransform.AngleProperty, wiggle);
        both.Children[1].BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(0, -5, TimeSpan.FromSeconds(0.12)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
        RikoSounds.Play(RikoSound.Giggle);
    }

    private (string Color, string Words) MoodNow =>
        _mood.IsExhausted ? ("EnergyColor", "Riko is sleepy") :
        _mood.IsBored ? ("BoredColor", "Riko is bored") :
        _mood.Happiness < 30 ? ("HappyColor", "Riko is a bit sad") : ("Accent", "Riko is happy");

    /// <summary>"Riko is happy", for the tray menu.</summary>
    public string MoodWords => MoodNow.Words;

    private void ShowMoodDot()
    {
        var (color, words) = MoodNow;
        MoodDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, color);
        LogoArea.ToolTip = _bird() is { } bird ? $"{words}\n{bird.Activity}" : words;
    }

    /// <summary>A cute line about the focus session for the Home page, or null when there is none.</summary>
    public string? FocusLine(DateTime now)
    {
        if (_focus.Phase == FocusPhase.Off) return null;
        int minutes = (int)Math.Ceiling(_focus.Remaining(now).TotalMinutes);
        string left = minutes <= 1 ? "less than a minute left" : $"{minutes} min left";
        if (_focus.IsPaused) return $"Focus on pause · {left}";
        return _focus.Phase == FocusPhase.Focus ? $"Focusing together · {left}" : $"Break time! · {left}";
    }

    public void RefreshNow()
    {
        if (!IsVisible) return;
        DateTime now = DateTime.Now;
        BirdWindow? bird = _bird();
        ShowMoodDot();
        var riko = new RoomMood(bird?.IsAsleep == true, bird?.IsFocusing == true, bird?.IsDancing == true, bird?.IsNight == true);
        if (_page == MainPage.Home) HomePage.Refresh(riko, FocusLine(now));
        else if (_page == MainPage.Focus) FocusPage.Update(_focus, riko, now);   // only the page you see is refreshed
        else if (_page == MainPage.Flock) FlockPage.Refresh(riko);
        else if (_page == MainPage.Games) GamesPage.Refresh(riko);
    }
}
