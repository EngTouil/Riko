using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>How the window gets its round corners. Copied: WPF's own way, slow. Glass: only in the speed test.</summary>
public enum WindowKind { Smooth, Copied, Glass }

public enum MainPage { Home, Focus, Todo, Flock, Games, Settings, Shop }

/// <summary>
/// Riko's main window: Home · Focus · To-do · Flock · Games · Settings. Closing it only hides it;
/// Riko keeps living on the desktop.
/// </summary>
public partial class MainWindow : Window
{
    private readonly FocusSession _focus;
    private readonly Func<BirdWindow?> _bird;
    private readonly RikoMood _mood;
    private readonly WalletData _wallet;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private MainPage _page = MainPage.Home;
    private bool _hiding;

    public static WindowKind Kind { get; set; } = WindowKind.Smooth;

    public event Action<FocusPreset, TodoItem?>? StartFocusRequested;
    public event Action? PauseFocusRequested;
    public event Action? ResumeFocusRequested;
    public event Action? StopFocusRequested;
    public event Action? ContinueFocusRequested;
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
                      FlockFriend friend, Action<FlockMoment> together, GamesData games, Action saveGames, WalletData wallet, Action saveWallet)
    {
        InitializeComponent();
        AllowsTransparency = Kind == WindowKind.Copied;       // must be decided before the window exists
        _focus = focus;
        _bird = bird;

        _mood = mood;
        _wallet = wallet;
        Purse.Show(wallet.Seeds);
        Purse.MouseLeftButtonUp += (_, _) => { if (_page == MainPage.Shop) LeaveShop(); else OpenShop(mine: false); };
        ShopPage.Attach(wallet, friend, () => Shop.DaysTogether(mood.FirstMet, Clock.Now));
        ShopPage.Changed += () =>
        {
            saveWallet();
            Purse.Show(wallet.Seeds);
            Wardrobe.Apply(wallet);
            Logo.Source = SpriteAssets.Portrait();
        };
        ShopPage.Treasures = () => home.Surprises;
        ShopPage.IsInRoom = HomePage.IsInRoom;
        ShopPage.Placed += thing => { HomeTab.IsChecked = true; HomePage.Decorate(thing); };
        ShopPage.Party += () => Confetti.Throw(Party);
        HomePage.KnowFriend(() => friend.Name);
        HomePage.SeedsFound += () => { saveWallet(); Purse.Show(wallet.Seeds); };
        FlockPage.Dances(home.Surprises, saveHome);
        HomePage.WardrobeOpened += () => OpenShop(mine: true);
        Logo.Source = SpriteAssets.Portrait();
        PlantLeft.Source = SpriteAssets.Picture("plant_fern.png");
        PlantRight.Source = SpriteAssets.Picture("plant_flowers.png");
        LogoArea.MouseLeftButtonUp += (_, _) => LogoGiggle();
        HomePage.Attach(mood, home, garden, wallet, saveHome);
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
        Theme.Changing += FadeColors;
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
        FocusPage.ContinueRequested += () => ContinueFocusRequested?.Invoke();

        SettingsPage.SettingsChanged += s => SettingsChanged?.Invoke(s);
        SettingsPage.TourRequested += () => TourRequested?.Invoke();
        Tour.SettingsChanged += s => SettingsChanged?.Invoke(s);
        Tour.Finished += toTheEnd =>
        {
            TabBar.Visibility = LogoArea.Visibility = Purse.Visibility = Visibility.Visible;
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
        CloseButton.Click += (_, _) => { RikoSounds.Play(RikoSound.Close); HideSmooth(); };
        PreviewMouseLeftButtonDown += OnTopPressed;
        PreviewMouseMove += OnTopDragged;
        PreviewMouseLeftButtonUp += (_, _) => _grabbed = null;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (_page == MainPage.Shop) LeaveShop();
            else HideSmooth();
        };

        _refresh.Tick += (_, _) => RefreshNow();
        SourceInitialized += (_, _) =>
        {
            if (Kind != WindowKind.Copied && HwndSource.FromHwnd(Handle) is { CompositionTarget: { } target })
            {
                target.BackgroundColor = Colors.Transparent;
                _ = Kind == WindowKind.Smooth ? SmoothWindow.LetThrough(Handle) : SmoothWindow.Glass(Handle);
            }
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
        ShopPage.SetRunning(seen && _page == MainPage.Shop && !IsTouring);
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

    /// <summary>Letters, gifts and rare moments: the switch in Settings.</summary>
    public void UseSurprises(bool on)
    {
        OutsideView.Rainbows = on;
        HomePage.UseSurprises(on);
        FlockPage.UseSurprises(on);
    }

    private readonly HomeData _home;
    private readonly Action _saveHome;

    /// <summary>"Show the tour again" in Settings.</summary>
    public event Action? TourRequested;

    /// <summary>The new colors come slowly, so they never flash in your eyes. To light takes longer than to dark.</summary>
    private void FadeColors(bool toDark)
    {
        if (!IsVisible || WindowState == WindowState.Minimized || Body.ActualWidth < 1) return;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(Body.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(Body.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        picture.Render(Body);                  // a fade that still runs is in the picture too, so nothing jumps
        picture.Freeze();
        OldColors.Source = picture;
        OldColors.Visibility = Visibility.Visible;
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(toDark ? 0.9 : 1.3)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        fade.Completed += (_, _) =>
        {
            if (OldColors.Source != picture) return;
            OldColors.Visibility = Visibility.Collapsed;
            OldColors.Source = null;
        };
        OldColors.BeginAnimation(OpacityProperty, fade);
    }

    private bool IsTouring => Tour.Visibility == Visibility.Visible;

    /// <summary>The 3 steps. Until they are done (or skipped) there are no pages.</summary>
    public void StartTour(RikoSettings settings)
    {
        TabBar.Visibility = Visibility.Hidden;
        LogoArea.Visibility = Purse.Visibility = Visibility.Hidden;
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
        var ready = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.6) };        // after it has opened
        ready.Tick += (_, _) => { ready.Stop(); GetReady(); };
        ready.Start();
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

    // ------------------------------------------------------------------ moving the window

    private const double TopHeight = 32;       // from the edge to the middle of the tabs
    private Point? _grabbed;

    /// <summary>Hold the top strip, also right at the edge, and the window comes along. Below it nothing moves.</summary>
    private void OnTopPressed(object sender, MouseButtonEventArgs e)
    {
        _grabbed = null;
        Point at = e.GetPosition(Root);
        if (at.Y < 0 || at.Y > TopHeight || Hit(MinimizeButton) || Hit(CloseButton)) return;
        if (Hit(TabBar) || Hit(LogoArea) || Hit(Purse)) _grabbed = at;       // a click still opens the tab; a pull moves the window
        else MoveWindow();

        // Asks the click itself: right after opening, IsMouseOver can still be a moment behind.
        bool Hit(Visual part) => e.OriginalSource is Visual clicked && (clicked == part || clicked.IsDescendantOf(part));
    }

    private void OnTopDragged(object sender, MouseEventArgs e)
    {
        if (_grabbed is not { } from) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _grabbed = null; return; }
        if ((e.GetPosition(Root) - from).Length < 5) return;
        _grabbed = null;
        Mouse.Capture(null);                   // the tab lets go, so it isn't clicked
        MoveWindow();
        e.Handled = true;
    }

    private void MoveWindow()
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    // ------------------------------------------------------------------ the shop: a page without a tab

    private RadioButton? _cameFrom;

    /// <param name="mine">Riko's wardrobe: "My things" instead of the shelves.</param>
    private void OpenShop(bool mine)
    {
        if (IsTouring) return;
        _cameFrom = TabPanel.Children.OfType<RadioButton>().FirstOrDefault(t => t.IsChecked == true) ?? _cameFrom;
        if (_cameFrom is not null) _cameFrom.IsChecked = false;
        ShopPage.Open(mine);
        ShowPage(MainPage.Shop);
    }

    private void LeaveShop() => (_cameFrom ?? HomeTab).IsChecked = true;

    private int _switches;

    private void ShowPage(MainPage page)
    {
        bool changed = page != _page;
        _page = page;
        int mine = ++_switches;
        if (!changed || !IsVisible)
        {
            Shape.Visibility = Visibility.Collapsed;
            Reveal(page);
            return;
        }
        RikoSounds.Play(RikoSound.Page);
        bool ready = Pages.First(p => p.Page == page).View.Visibility == Visibility.Hidden;
        foreach (var (_, view) in Pages) view.Visibility = Away;
        Shape.Show(page);
        if (ready)
        {
            Motion.FadeInPage(Reveal(page), fromY: 4, seconds: 0.2);       // no waiting: it fades in over its shape right now
            Shape.Leave();
            return;
        }
        // Not built yet (you were very fast): first its shape, and the page a moment later. Building it at the same
        // time would make the tab stutter on its way.
        var soon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.1) };
        soon.Tick += (_, _) =>
        {
            soon.Stop();
            if (mine != _switches) return;     // you already went on to another tab
            Motion.FadeInPage(Reveal(page), fromY: 4, seconds: 0.22);
            Shape.Leave();
        };
        soon.Start();
    }

    private (MainPage Page, FrameworkElement View)[]? _pages;
    private (MainPage Page, FrameworkElement View)[] Pages => _pages ??= [(MainPage.Home, HomePage), (MainPage.Focus, FocusPage), (MainPage.Todo, TodoPage), (MainPage.Flock, FlockPage), (MainPage.Games, GamesPage), (MainPage.Settings, SettingsPage), (MainPage.Shop, ShopPage)];

    /// <summary>
    /// Pages you don't see. Collapsed: not built yet, so the window opens fast. Hidden: built and ready, so opening
    /// one costs nothing.
    /// </summary>
    private Visibility Away { get; set; } = Visibility.Collapsed;

    /// <summary>Builds the other pages one by one, in the moments when nothing else happens.</summary>
    private void GetReady()
    {
        if (Away == Visibility.Hidden) return;
        Away = Visibility.Hidden;
        foreach (var (page, view) in Pages)
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                if (page == _page || view.Visibility != Visibility.Collapsed || IsTouring) return;
                if (page == MainPage.Todo) TodoPage.Render();
                view.Visibility = Visibility.Hidden;
            });
    }

    private UIElement Reveal(MainPage page)
    {
        foreach (var (which, view) in Pages) view.Visibility = which == page ? Visibility.Visible : Away;
        PlantRight.Visibility = page is not MainPage.Todo ? Visibility.Collapsed : Visibility.Visible;   // no empty corner there
        PlantLeft.Visibility = page is MainPage.Home or MainPage.Focus or MainPage.Flock or MainPage.Games or MainPage.Shop ? Visibility.Collapsed : Visibility.Visible;
        if (page == MainPage.Focus) FocusPage.Opened();
        if (page == MainPage.Todo) { TodoPage.Refresh(); TodoPage.FocusInput(); }
        UpdateRunning();

        return Pages.First(p => p.Page == page).View;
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
        BirdWindow? bird = _bird();
        ShowMoodDot();
        Purse.Show(_wallet.Seeds);
        var riko = new RoomMood(bird?.IsAsleep == true, bird?.IsFocusing == true, bird?.IsDancing == true, bird?.IsNight == true);
        if (_page == MainPage.Home) HomePage.Refresh(riko, FocusLine(_focus.Time.Now));
        else if (_page == MainPage.Focus) FocusPage.Update(_focus, riko);   // only the page you see is refreshed
        else if (_page == MainPage.Flock) FlockPage.Refresh(riko);
        else if (_page == MainPage.Games) GamesPage.Refresh(riko);
        else if (_page == MainPage.Shop) ShopPage.Refresh(riko);
    }
}
