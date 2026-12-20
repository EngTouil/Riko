using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

public enum MainPage { Home, Focus, Todo, Settings }

/// <summary>
/// Riko's main window: Home · Focus · To-do · Settings. Closing it only hides it;
/// Riko keeps living on the desktop.
/// </summary>
public partial class MainWindow : Window
{
    private readonly FocusSession _focus;
    private readonly Func<BirdWindow?> _bird;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public event Action<FocusPreset>? StartFocusRequested;
    public event Action? PauseFocusRequested;
    public event Action? ResumeFocusRequested;
    public event Action? StopFocusRequested;
    public event Action<RikoSettings>? SettingsChanged;
    public event Action? WelcomeDone;

    public MainWindow(FocusSession focus, TodoList todo, Action saveTodo, Func<BirdWindow?> bird)
    {
        InitializeComponent();
        _focus = focus;
        _bird = bird;

        Logo.Source = SpriteAssets.Portrait("idle");
        HomePage.Attach(todo, saveTodo);
        TodoPage.Attach(todo, saveTodo);

        HomeTab.Checked += (_, _) => ShowPage(MainPage.Home);
        FocusTab.Checked += (_, _) => ShowPage(MainPage.Focus);
        TodoTab.Checked += (_, _) => ShowPage(MainPage.Todo);
        SettingsTab.Checked += (_, _) => ShowPage(MainPage.Settings);

        HomePage.StartFocusRequested += preset =>
        {
            StartFocusRequested?.Invoke(preset);
            FocusTab.IsChecked = true;
        };
        HomePage.SeeAllTodosRequested += () => TodoTab.IsChecked = true;
        TodoPage.Changed += () => HomePage.RenderTodos();

        FocusPage.StartRequested += preset => StartFocusRequested?.Invoke(preset);
        FocusPage.PauseRequested += () => PauseFocusRequested?.Invoke();
        FocusPage.ResumeRequested += () => ResumeFocusRequested?.Invoke();
        FocusPage.StopRequested += () => StopFocusRequested?.Invoke();

        SettingsPage.SettingsChanged += s => SettingsChanged?.Invoke(s);
        SettingsPage.WelcomeDone += () => WelcomeDone?.Invoke();

        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseButton.Click += (_, _) => Hide();
        Header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Hide();
        };

        _refresh.Tick += (_, _) => RefreshNow();
        IsVisibleChanged += (_, _) =>
        {
            // Only refresh (and animate Riko on the Home page) while the window is visible.
            if (IsVisible) { RefreshNow(); _refresh.Start(); HomePage.SetRunning(true); }
            else { _refresh.Stop(); HomePage.SetRunning(false); }
        };
    }

    public void LoadSettings(RikoSettings settings, bool firstRun) => SettingsPage.Load(settings, firstRun);

    /// <summary>Opens the window (or brings it to the front) on a page.</summary>
    public void Open(MainPage? page = null)
    {
        if (page is { } p)
        {
            RadioButton tab = p switch
            {
                MainPage.Focus => FocusTab,
                MainPage.Todo => TodoTab,
                MainPage.Settings => SettingsTab,
                _ => HomeTab,
            };
            tab.IsChecked = true;
        }
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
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
        HomePage.Visibility = page == MainPage.Home ? Visibility.Visible : Visibility.Collapsed;
        FocusPage.Visibility = page == MainPage.Focus ? Visibility.Visible : Visibility.Collapsed;
        TodoPage.Visibility = page == MainPage.Todo ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == MainPage.Settings ? Visibility.Visible : Visibility.Collapsed;
        if (page == MainPage.Home) HomePage.RenderTodos();
        if (page == MainPage.Todo) { TodoPage.Render(); TodoPage.FocusInput(); }
        RefreshNow();
    }

    public void RefreshNow()
    {
        if (!IsVisible) return;
        DateTime now = DateTime.Now;
        BirdWindow? bird = _bird();
        HomePage.Refresh(bird?.Activity ?? "Riko is resting", bird?.CurrentAnimation ?? "idle", _focus.Status(now));
        FocusPage.Update(_focus, now);
    }
}
