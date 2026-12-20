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
    private MainWindow? _main;

    private readonly SettingsStore _store = new(SettingsStore.DefaultPath);
    private RikoSettings _settings = new();
    private readonly TodoStore _todoStore = new(TodoStore.DefaultPath);
    private TodoList _todo = new();
    private readonly MoodStore _moodStore = new(MoodStore.DefaultPath);
    private RikoMood _mood = new();
    private readonly DispatcherTimer _moodSaver = new() { Interval = TimeSpan.FromMinutes(1) };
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
        _mood = _moodStore.Load();
        _mood.CatchUp(DateTime.Now);         // time Riko was closed counts as a nap
        _focusTimer.Tick += (_, _) => OnFocusTick();
        _moodSaver.Tick += (_, _) => SaveMood();
        _moodSaver.Start();

        var bird = new BirdWindow(_settings.Clone()) { Mood = _mood };
        _bird = bird;
        bird.Show();

        var main = new MainWindow(_focus, _todo, SaveTodo, _mood, () => _bird);
        _main = main;
        main.LoadSettings(_settings, firstRun: !_settings.FirstRunDone);
        main.StartFocusRequested += StartFocus;
        main.PauseFocusRequested += PauseFocus;
        main.ResumeFocusRequested += ResumeFocus;
        main.StopFocusRequested += StopFocus;
        main.SettingsChanged += ApplySettings;
        main.TaskCompleted += () => _mood.TaskDone();
        main.WelcomeDone += () =>
        {
            _settings.FirstRunDone = true;
            SaveSettings();
            StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);
            main.Open(MainPage.Home);
        };

        _tray = new TrayIcon(LoadIcon());
        _tray.OpenRequested += () => main.Open();
        _tray.SleepModeChanged += on => bird.SetSleepMode(on);
        _tray.QuitRequested += () =>
        {
            main.AllowClose = true;   // the main window normally only hides when closed
            Shutdown();
        };
        SessionEnding += (_, _) => main.AllowClose = true;   // Windows is logging off or shutting down

        if (_settings.FirstRunDone)
            StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);   // keeps the path current
        else
            main.Open(MainPage.Settings);   // first launch: the welcome banner
    }

    // ------------------------------------------------------------------ settings

    private void ApplySettings(RikoSettings changed)
    {
        changed.FirstRunDone = _settings.FirstRunDone;
        _settings = changed;
        SaveSettings();
        if (_settings.FirstRunDone) StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);
        _bird?.ApplySettings(_settings.Clone());
    }

    private void SaveSettings()
    {
        try
        {
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Oops, I couldn't save my settings:\n{ex.Message}", "Riko",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ------------------------------------------------------------------ focus

    private void StartFocus(FocusPreset preset)
    {
        _focus.Start(preset, DateTime.Now);
        _bird?.StartFocus();
        _focusTimer.Start();
        FocusChanged();
    }

    private void PauseFocus()
    {
        _focus.Pause(DateTime.Now);
        FocusChanged();
    }

    private void ResumeFocus()
    {
        _focus.Resume(DateTime.Now);
        FocusChanged();
    }

    private void StopFocus()
    {
        _focus.Stop();
        _focusTimer.Stop();
        _bird?.EndFocus(completed: false);
        FocusChanged();
    }

    private void OnFocusTick()
    {
        FocusEvent happened = _focus.Update(DateTime.Now);
        if (happened == FocusEvent.FocusEnded)
        {
            _bird?.EndFocus(completed: true);
            _mood.FocusCompleted();
            SaveMood();
            _tray?.Notify("You did it!", $"Time for a {_focus.Preset?.BreakMinutes ?? 5}-minute break. I'm stretching too!");
        }
        else if (happened == FocusEvent.BreakEnded)
        {
            _focusTimer.Stop();
            _tray?.Notify("Break's over!", "Ready for another round? Click me!");
        }
        FocusChanged();
    }

    private void FocusChanged()
    {
        _tray?.SetFocusStatus(_focus.Status(DateTime.Now), _focus.Phase != FocusPhase.Off);
        _main?.RefreshNow();
    }

    // ------------------------------------------------------------------ mood

    private void SaveMood()
    {
        try
        {
            _moodStore.Save(_mood);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: Riko just forgets a little of its mood.
        }
    }

    // ------------------------------------------------------------------ to-do

    private void SaveTodo()
    {
        try
        {
            _todoStore.Save(_todo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Oops, I couldn't save your to-do list:\n{ex.Message}", "Riko",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ------------------------------------------------------------------ exit

    protected override void OnExit(ExitEventArgs e)
    {
        if (_main is not null) _main.AllowClose = true;
        if (_ownsMutex) SaveMood();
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
