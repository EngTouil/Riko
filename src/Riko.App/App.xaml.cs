using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private bool _ownsMutex;
    private TrayIcon? _tray;
    private BirdWindow? _bird;
    private SettingsWindow? _settingsWindow;
    private SettingsStore _store = new(SettingsStore.DefaultPath);
    private RikoSettings _settings = new();
    private readonly TodoStore _todoStore = new(TodoStore.DefaultPath);
    private TodoList _todo = new();
    private TodoWindow? _todoWindow;
    private readonly FocusSession _focus = new();
    private readonly DispatcherTimer _focusTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Only one Riko at a time.
        _singleInstance = new Mutex(initiallyOwned: true, "Riko.DesktopPet.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            Shutdown();
            return;
        }

        _settings = _store.Load();
        _todo = _todoStore.Load();
        _focusTimer.Tick += (_, _) => OnFocusTick();

        var bird = new BirdWindow(_settings.Clone());
        _bird = bird;
        bird.Show();

        _tray = new TrayIcon(LoadIcon());
        _tray.SleepModeChanged += on => bird.SetSleepMode(on);
        _tray.SettingsRequested += () => ShowSettings(firstRun: false);
        _tray.FocusRequested += StartFocus;
        _tray.StopFocusRequested += StopFocus;
        _tray.TodoRequested += ShowTodo;
        _tray.QuitRequested += () => Shutdown();

        if (_settings.FirstRunDone)
            StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);   // keeps the path current
        else
            ShowSettings(firstRun: true);
    }

    private void ShowSettings(bool firstRun)
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings, firstRun);
        _settingsWindow.Saved += saved =>
        {
            _settings = saved;
            try
            {
                _store.Save(saved);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show($"Riko couldn't save its settings:\n{ex.Message}", "Riko",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            StartupRegistration.Apply(saved.StartWithWindows, Environment.ProcessPath);
            _bird?.ApplySettings(saved.Clone());
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    // ------------------------------------------------------------------ focus

    private void StartFocus(FocusPreset preset)
    {
        _focus.Start(preset, DateTime.Now);
        _bird?.StartFocus();
        _focusTimer.Start();
        UpdateFocusStatus();
    }

    private void StopFocus()
    {
        _focus.Stop();
        _focusTimer.Stop();
        _bird?.EndFocus(completed: false);
        UpdateFocusStatus();
    }

    private void OnFocusTick()
    {
        FocusEvent happened = _focus.Update(DateTime.Now);
        if (happened == FocusEvent.FocusEnded)
        {
            _bird?.EndFocus(completed: true);
            _tray?.Notify("Focus done!", $"Take a {_focus.Preset?.BreakMinutes ?? 5}-minute break. Riko is stretching too.");
        }
        else if (happened == FocusEvent.BreakEnded)
        {
            _focusTimer.Stop();
            _tray?.Notify("Break over", "Ready for another round? Tray icon → Focus.");
        }
        UpdateFocusStatus();
    }

    private void UpdateFocusStatus() =>
        _tray?.SetFocusStatus(_focus.Status(DateTime.Now), _focus.Phase != FocusPhase.Off);

    // ------------------------------------------------------------------ to-do

    private void ShowTodo()
    {
        if (_todoWindow is not null)
        {
            _todoWindow.Activate();
            return;
        }
        _todoWindow = new TodoWindow(_todo, SaveTodo);
        _todoWindow.Closed += (_, _) => _todoWindow = null;
        _todoWindow.Show();
        _todoWindow.Activate();
    }

    private void SaveTodo()
    {
        try
        {
            _todoStore.Save(_todo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Riko couldn't save your to-do list:\n{ex.Message}", "Riko",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        if (_singleInstance is not null)
        {
            if (_ownsMutex) _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }
        base.OnExit(e);
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var info = GetResourceStream(new Uri("pack://application:,,,/Assets/riko.ico"))
                   ?? throw new FileNotFoundException("riko.ico is missing from the app resources.");
        using Stream stream = info.Stream;
        return new System.Drawing.Icon(stream, 16, 16);
    }
}
