using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private bool _ownsMutex;
    private Doorbell? _doorbell;
    private TrayIcon? _tray;
    private BirdWindow? _bird;
    private MainWindow? _main;

    private readonly SettingsStore _store = new(SettingsStore.DefaultPath);
    private RikoSettings _settings = new();
    private readonly TodoStore _todoStore = new(TodoStore.DefaultPath);
    private TodoList _todo = new();
    private readonly MoodStore _moodStore = new(MoodStore.DefaultPath);
    private RikoMood _mood = new();
    private readonly HomeStore _homeStore = new(HomeStore.DefaultPath);
    private HomeData _home = new();
    private readonly GardenStore _gardenStore = new(GardenStore.DefaultPath);
    private GardenData _garden = new();
    private readonly GamesStore _gamesStore = new(GamesStore.DefaultPath);
    private GamesData _games = new();
    private readonly WalletStore _walletStore = new(WalletStore.DefaultPath);
    private WalletData _wallet = new();
    private readonly DispatcherTimer _moodSaver = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly FocusSession _focus = new();
    private readonly FlockStore _flockStore = new(FlockStore.DefaultPath);
    private FlockData _flock = new();
    private FriendWindow? _friendWindow;
    private readonly Random _rng = new();
    private readonly DispatcherTimer _focusTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _startedWith = e.Args;
        DispatcherUnhandledException += (_, x) => { x.Handled = true; Crashed(x.Exception, onUiThread: true); };
        AppDomain.CurrentDomain.UnhandledException += (_, x) => { if (x.ExceptionObject is Exception error) Crashed(error, onUiThread: false); };
        TaskScheduler.UnobservedTaskException += (_, x) => { x.SetObserved(); NoteDown(x.Exception); };      // something small in the background: Riko goes on

        if (e.Args is ["--speed-test", var report])
        {
            Theme.Apply(dark: true);
            Dispatcher.BeginInvoke(async () => { await SpeedTest.Run(report); Shutdown(); });
            return;
        }

        // Only one Riko at a time.
        _singleInstance = new Mutex(initiallyOwned: true, "Riko.DesktopPet.SingleInstance", out _ownsMutex);
        if (!_ownsMutex && !CrashRule.ComesBack(e.Args))
        {
            // Back after a crash: the crashed one is still closing.
            try { _ownsMutex = _singleInstance.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { _ownsMutex = true; }
        }
        if (!_ownsMutex)
        {
            // He is here already: he opens his window for you.
            WindowTools.LetOthersComeForward();
            if (!Doorbell.Ring(TimeSpan.FromSeconds(5), () => EventWaitHandle.TryOpenExisting(Doorbell.Name, out EventWaitHandle? bell) ? bell : null))
                MessageBox.Show("Riko is already running.\n\nQuit it first (right-click Riko's icon near the clock → Quit), then start Riko again.",      // an older Riko
                                "Riko", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settings = _store.Load();
        _settings.Normalize();              // a brand new file too
        Theme.Apply(_settings.DarkMode);
        _todo = _todoStore.Load();
        _mood = _moodStore.Load();
        _mood.CatchUp(DateTime.Now);         // time Riko was closed counts as a nap
        _home = _homeStore.Load();
        if (e.Args is ["--surprises"])       // try-surprises.bat: don't wait for days
        {
            _home.Surprises.Next = _home.Surprises.NextMoment = _home.Surprises.NextDance = Clock.Now.AddMinutes(-1);
            _home.Surprises.Last = default;
        }
        _garden = _gardenStore.Load();
        RecoverFocus();
        _games = _gamesStore.Load();
        _wallet = _walletStore.Load();
        _flock = _flockStore.Load();
        _loaded = true;
        if (DamagedFiles.Words(Memories) is { } trouble) MessageBox.Show(trouble, "Riko", MessageBoxButton.OK, MessageBoxImage.Warning);
        KeepCopies();
        FlockFriend friend = _flock.Ensure(_rng, DateTime.Now);      // everybody has a friend from the start
        friend.OpenUp(DateTime.Now, _rng);
        friend.Mood.CatchUp(DateTime.Now);
        _focusTimer.Tick += (_, _) => OnFocusTick();
        SpecialDay.Apply(_settings, _mood.FirstMet);
        TakePresents();
        Wardrobe.Apply(_wallet);
        RikoSounds.Apply(_settings.Effective());
        RikoSounds.ListenToButtons();
        RikoSounds.IsFocusing = () => _focus.Phase == FocusPhase.Focus;
        _moodSaver.Tick += (_, _) =>
        {
            // A day you're at the PC together brings you closer (counted once a day).
            if (DesktopSensors.IdleTime() < TimeSpan.FromMinutes(1)) _mood.Visit(DateTime.Now);
            if (friend.Away)
            {
                friend.LiveOnBranch(_moodSaver.Interval, _bird?.IsAsleep == true || _focus.Phase == FocusPhase.Focus);
                friend.Mood.LastUpdate = DateTime.Now;
            }
            friend.OpenUp(DateTime.Now, _rng);
            SpecialDay.Look();
            if (_wallet.Minute(Clock.Now) || _wallet.RanToday % 30 == 0) SaveWallet();
            TakePresents();
            LookForSurprises();
            KeepCopies();
            SaveMood();
            SaveFlock();
        };
        _moodSaver.Start();

        GameGuard.Start(() => _settings.MyGames);   // before Riko appears, so it never pops up over a game
        var bird = new BirdWindow(_settings.Effective()) { Mood = _mood };
        bird.News = () =>
        {
            if (_present is { } present) { _present = null; return present; }
            if (!_settings.FirstRunDone || SpecialDay.Greeting(_home, inRoom: false) is not { } words) return null;
            SaveHome();
            return words;
        };
        bird.Invite = () =>
        {
            if (!_settings.FirstRunDone || _main?.IsVisible == true || GameInvites.Next(_games, _mood, DateTime.Now, _rng) is not { } words) return null;
            SaveGames();
            return words;
        };
        GameGuard.Changed += OnGameChanged;
        _bird = bird;
        // The friend comes along once Riko has landed for the first time.
        void FirstLanding()
        {
            bird.Landed -= FirstLanding;
            if (_flock.Friend is { Away: false } && _friendWindow is null) ShowFriend();
        }
        bird.Landed += FirstLanding;
        bird.Show();
        var (look, feathers) = SpriteAssets.Split(Wardrobe.Of(friend: false));
        if (bird.IsNight) look = "";
        SpriteAssets.WarmUpWhenIdle(name => !name.StartsWith("friend_") && !name.EndsWith("_party") && name.EndsWith("_night") == bird.IsNight && (look.Length == 0 || name.EndsWith("_" + look)), feathers);

        global::Riko.App.MainWindow.Kind = _settings.OldWindow ? WindowKind.Copied : WindowKind.Smooth;
        var main = new MainWindow(_focus, _todo, SaveTodo, _mood, _home, SaveHome, _garden, SaveGarden, () => _bird, friend, Together, _games, SaveGames, _wallet, SaveWallet);
        _main = main;
        main.LoadSettings(_settings);
        main.UseSurprises(_settings.Surprises);
        LookForSurprises();
        main.Appeared += window => _bird?.VisitApp(window);
        main.StartFocusRequested += StartFocus;
        main.PauseFocusRequested += PauseFocus;
        main.ResumeFocusRequested += ResumeFocus;
        main.StopFocusRequested += StopFocus;
        main.ContinueFocusRequested += ContinueFocus;
        main.SettingsChanged += ApplySettings;
        main.SettingTouched += () => _bird?.Nod();
        main.BackupRequested += SaveBackup;
        main.RestoreRequested += RestoreBackup;
        main.TaskCompleted += () =>
        {
            _mood.TaskDone();
            _bird?.NoticeMe();
        };
        main.GamePlayed += (rival, _) =>
        {
            (rival == Rival.Friend ? friend.Mood : _mood).PlayedGame(DateTime.Now);
            SaveMood();
            SaveFlock();
        };
        main.RenameFriendRequested += name =>
        {
            friend.Name = name;
            SaveFlock();
            main.RefreshNow();
        };
        main.FriendToDesktopRequested += from => { if (!main.AllowClose) FriendToDesktop(from); };     // not while Riko is quitting
        main.FriendToBranchRequested += FriendToBranch;
        main.TourRequested += () => main.StartTour(_settings);
        main.TourDone += toTheEnd =>
        {
            if (!_settings.FirstRunDone)
            {
                _settings.FirstRunDone = true;
                StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);
                if (_garden.GiveFirstPlant(DateTime.Now)) SaveGarden();
            }
            SaveSettings();
            main.LoadSettings(_settings);
            main.ShowHome();
            if (toTheEnd) bird.DanceForYou();
        };

        _tray = new TrayIcon(LoadIcon());
        _tray.OpenRequested += () => main.Open();
        bool sleeping = false;
        _tray.MenuRequested += () => TrayMenu.Open(new TrayActions
        {
            Mood = sleeping ? "Riko is asleep" : main.MoodWords,
            Focus = main.FocusLine(_focus.Time.Now),
            Paused = _focus.IsPaused,
            Sleeping = sleeping,
            Open = () => main.Open(),
            StartFocus = preset => StartFocus(preset, null),
            PauseOrResume = () => { if (_focus.IsPaused) ResumeFocus(); else PauseFocus(); },
            StopFocus = StopFocus,
            AddTask = text =>
            {
                if (_todo.Add(text) is null) return false;
                SaveTodo();
                main.TasksChanged();
                return true;
            },
            Sleep = on => { sleeping = on; bird.SetSleepMode(on); },
            Quit = () =>
            {
                RikoSounds.Close();       // silent at once, also in the middle of his song
                SaveOnTheWayOut();
                main.AllowClose = true;   // the main window normally only hides when closed
                Shutdown();
            },
        });
        _doorbell = new Doorbell(new EventWaitHandle(false, EventResetMode.AutoReset, Doorbell.Name), () => Dispatcher.BeginInvoke(() => { if (!main.AllowClose) main.Open(); }));
        SessionEnding += (_, _) =>
        {
            SaveOnTheWayOut();            // Windows is logging off or shutting down, and doesn't wait long
            main.AllowClose = true;
        };
        if (!CrashRule.ComesBack(e.Args))
            _tray.Notify("Oops, I fell off my branch", "Something went wrong, but I'm back and your things are saved. A small note about it stays on this PC.");
        else if (_garden.CanContinue(DateTime.Now) && _garden.Unfinished is { Preset: { } half } cut)
            _tray.Notify("We were in the middle of a focus", $"{(int)cut.Worked.TotalMinutes} of {half.FocusMinutes} min are done and saved. Open me if you want to go on.");

        if (_settings.FirstRunDone)
            StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);   // keeps the path current
        else
        {
            main.StartTour(_settings);      // first launch
            main.Open();
        }
    }

    // ------------------------------------------------------------------ settings

    private void ApplySettings(RikoSettings changed)
    {
        changed.FirstRunDone = _settings.FirstRunDone;
        bool startupChanged = changed.StartWithWindows != _settings.StartWithWindows;
        bool gamesChanged = changed.MyGames != _settings.MyGames;
        _settings = changed;
        // Changes apply right away; the file is written once things settle (dragging the volume
        // slider used to write settings.json and the registry dozens of times a second).
        SaveSoon();
        if (startupChanged && _settings.FirstRunDone) StartupRegistration.Apply(_settings.StartWithWindows, Environment.ProcessPath);
        RikoSounds.Apply(_settings.Effective());
        SpecialDay.Apply(_settings, _mood.FirstMet);
        _bird?.ApplySettings(_settings.Effective());
        _main?.UseSurprises(_settings.Surprises);
        if (gamesChanged) GameGuard.ScanInBackground();
    }

    // ------------------------------------------------------------------ backup

    private (string What, IMemoryFile File)[] Memories =>
    [
        ("Settings", _store), ("To-do list", _todoStore), ("Plants and focus minutes", _gardenStore), ("Seeds and what you bought", _walletStore),
        ("Riko's room, letters and treasures", _homeStore), ("Game scores", _gamesStore), ("Riko's mood and your friendship", _moodStore), ("Riko's friend", _flockStore),
    ];

    private DateTime _copiesFrom;

    /// <summary>Once a day a copy of every memory file, for when one gets damaged.</summary>
    private void KeepCopies()
    {
        if (_copiesFrom == DateTime.Today) return;
        _copiesFrom = DateTime.Today;
        foreach (var (_, file) in Memories) file.KeepCopy(_copiesFrom);
    }

    private static string MemoryFolder => Path.GetDirectoryName(SettingsStore.DefaultPath)!;
    private bool _loaded;       // before that there is nothing to save: an empty memory must never replace yours
    private bool _restored;     // the files were just replaced: don't write the old memories over them

    private void SaveBackup(string path)
    {
        try
        {
            SaveSettings();
            SaveTodo();
            SaveMood();
            SaveFlock();
            SaveHome();
            SaveGarden();
            SaveGames();
            SaveWallet();
            File.WriteAllText(path, Backup.Create(MemoryFolder, DateTime.Now));
            _bird?.Nod();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Oops, I couldn't save the copy:\n{ex.Message}", "Riko", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RestoreBackup(IReadOnlyDictionary<string, string> files)
    {
        try
        {
            Backup.Restore(MemoryFolder, files);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Oops, I couldn't restore everything:\n{ex.Message}", "Riko", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _saveTimer?.Stop();
        _restored = true;
        foreach (var (_, file) in Memories) file.Close();       // nothing writes the old memories over it, not even the minute timer
        if (_main is not null) _main.AllowClose = true;
        Shutdown();
    }

    private bool _focusPausedForGame;

    /// <summary>
    /// A game started or closed: a running focus session waits for it. Only for games: working in a
    /// maximized or fullscreen app must not stop your focus timer.
    /// </summary>
    private void OnGameChanged()
    {
        if (GameGuard.IsGameRunning) RikoSounds.Hush();
        if (GameGuard.IsGameRunning && _settings.CloseForGames)
        {
            // Extra safe: not even in the list of running programs.
            SaveOnTheWayOut();
            if (_main is not null) _main.AllowClose = true;
            Shutdown();
            return;
        }
        if (GameGuard.IsGameRunning)
        {
            if (_focus.Phase == FocusPhase.Off || _focus.IsPaused) return;
            PauseFocus();
            _focusPausedForGame = true;
        }
        else if (_focusPausedForGame)
        {
            _focusPausedForGame = false;
            if (_focus.Phase != FocusPhase.Off && _focus.IsPaused) ResumeFocus();
        }
    }

    private DispatcherTimer? _saveTimer;

    private void SaveSoon()
    {
        if (_saveTimer is null)
        {
            _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(0.6) };
            _saveTimer.Tick += (_, _) => FlushSettings();
        }
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Writes settings now if a save is waiting (also on quit).</summary>
    private void FlushSettings()
    {
        if (_saveTimer is not { IsEnabled: true }) return;
        _saveTimer.Stop();
        SaveSettings();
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

    private void StartFocus(FocusPreset preset, TodoItem? task)
    {
        RikoSounds.Play(RikoSound.Calm);
        _focusPausedForGame = false;
        _focusTask = task;
        _keptAt = 0;
        _garden.Begin(preset, DateTime.Now, _rng, task);
        _focus.Time.Restart();
        _focus.Start(preset, _focus.Time.Now);
        _bird?.NoticeMe();
        _bird?.StartFocus();
        _focusTimer.Start();
        FocusChanged();
    }

    /// <summary>Riko was closed in the middle of a focus: the minutes you worked count, today and for the task.</summary>
    private void RecoverFocus()
    {
        if (_garden.Unfinished is not { } cut) return;
        int minutes = _garden.Recover(DateTime.Now);
        _focusTask = _todo.Items.Find(i => i.Id == cut.TaskId);
        WorkedOnTask(minutes);
        SaveGarden();
    }

    /// <summary>"Go on?" Yes: the rest of the same focus.</summary>
    private void ContinueFocus()
    {
        if (_garden.Continue() is not { Preset: { } preset } cut) return;
        RikoSounds.Play(RikoSound.Calm);
        _focusPausedForGame = false;
        _focusTask = _todo.Items.Find(i => i.Id == cut.TaskId);
        _focus.Time.Restart();
        _focus.Start(preset, _focus.Time.Now, cut.Worked);
        KeepFocus();
        _bird?.NoticeMe();
        _bird?.StartFocus();
        _focusTimer.Start();
        FocusChanged();
    }

    private int _keptAt = -1;      // the minute of the focus that is already in the file

    private void KeepFocus()
    {
        if (_focus.Phase != FocusPhase.Focus) return;
        TimeSpan worked = _focus.Worked(_focus.Time.Now);
        _keptAt = (int)worked.TotalMinutes;
        _garden.Keep(worked, DateTime.Now);
        SaveGarden();
    }

    private TodoItem? _focusTask;

    /// <summary>The task remembers how long you focused on it.</summary>
    private void WorkedOnTask(int minutes)
    {
        if (_focusTask is not { } task || minutes <= 0) return;
        task.FocusMinutes += minutes;
        SaveTodo();
    }

    private void PauseFocus()
    {
        _focus.Pause(_focus.Time.Now);
        FocusChanged();
    }

    private void ResumeFocus()
    {
        _focus.Resume(_focus.Time.Now);
        FocusChanged();
    }

    private void StopFocus()
    {
        WorkedOnTask(_garden.StopEarly(_focus.Worked(_focus.Time.Now), DateTime.Now));
        SaveGarden();
        _focus.Stop();
        _focusTimer.Stop();
        _bird?.EndFocus(completed: false);
        FocusChanged();
    }

    private void OnFocusTick()
    {
        TimeSpan slept = _focus.Time.Tick();
        if (_focus.Slept(slept, _focus.Time.Now))
            _tray?.Notify("Your PC took a nap", "So I paused your focus. Open me and press Resume when you're ready.");
        FocusEvent happened = _focus.Update(_focus.Time.Now);
        if (happened == FocusEvent.FocusEnded)
        {
            _bird?.EndFocus(completed: true);
            if (_garden.Finish(DateTime.Now) is { } plant) WorkedOnTask(plant.Minutes - _garden.CountedBefore);
            SaveGarden();
            _mood.FocusCompleted();
            SaveMood();
            RikoSounds.PlaySessionEnd();
            _tray?.Notify("You did it!", $"Time for a {_focus.Preset?.BreakMinutes ?? 5}-minute break. I'm stretching too!");
        }
        else if (_focus.Phase == FocusPhase.Focus && (int)_focus.Worked(_focus.Time.Now).TotalMinutes != _keptAt) KeepFocus();
        else if (happened == FocusEvent.BreakEnded)
        {
            _focusTimer.Stop();
            _tray?.Notify("Break's over!", "Ready for another round? Click me!");
        }
        FocusChanged();
    }

    private void FocusChanged()
    {
        _tray?.SetFocusStatus(_focus.Status(_focus.Time.Now), _focus.Phase != FocusPhase.Off);
        _main?.RefreshNow();
    }

    // ------------------------------------------------------------------ flock

    /// <summary>The two birds did something together, on the desktop or on the branch.</summary>
    private void Together(FlockMoment moment)
    {
        _flock.Friend?.Together(moment, DateTime.Now);
        SaveFlock();
    }

    /// <summary>It flew out of the window: from there it comes to Riko.</summary>
    private void FriendToDesktop(PixelPoint? from)
    {
        if (_flock.Friend is not { Away: true } friend) return;
        friend.Away = false;
        SaveFlock();
        ShowFriend(from);
    }

    private void FriendToBranch()
    {
        if (_flock.Friend is not { Away: false } friend) return;
        friend.Away = true;
        SaveFlock();
        if (_friendWindow is { } window) window.FlyAway();
    }

    /// <summary>Opens the friend's window; it flies in from the edge of the screen, or from where it left the app window.</summary>
    private void ShowFriend(PixelPoint? from = null)
    {
        if (_bird is null || _flock.Friend is not { } friend) return;
        if (_friendWindow is { } old)
        {
            // Still flying off from before: let it go and send a fresh one in.
            old.FlewAway -= OnFriendLeft;
            old.Close();
        }
        var window = new FriendWindow(_bird, friend, Together, from);
        window.FlewAway += OnFriendLeft;
        _friendWindow = window;
        window.Show();
    }

    private void OnFriendLeft()
    {
        _friendWindow?.Close();
        _friendWindow = null;
    }

    private void SaveFlock()
    {
        try
        {
            _flockStore.Save(_flock);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: the friend just forgets a little.
        }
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

    private void SaveGarden()
    {
        try
        {
            _gardenStore.Save(_garden);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: the next session saves it again.
        }
    }

    private void SaveGames()
    {
        try
        {
            _gamesStore.Save(_games);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: the next move saves it again.
        }
    }

    private string? _present;

    /// <summary>Enough days together: there is something new in the wardrobe, and Riko tells you when it's quiet.</summary>
    private void TakePresents()
    {
        var presents = Shop.TakePresents(_wallet, Shop.DaysTogether(_mood.FirstMet, Clock.Now));
        if (presents.Count == 0) return;
        SaveWallet();
        _present = $"{presents.Max(p => p.Days)} days together! I got {string.Join(" and ", presents.Select(p => "a " + p.Name.ToLowerInvariant()))}. Look in my things!";
    }

    /// <summary>About twice a week a letter or a little gift lies in his room. He doesn't tell you on the desktop: you find it.</summary>
    private void LookForSurprises()
    {
        if (!_settings.Surprises || !_settings.FirstRunDone) return;
        DateTime now = Clock.Now, before = _home.Surprises.Next;
        int week = _garden.Plants.Concat(_garden.Waiting).Where(p => !p.Gift && now - p.PlantedAt < TimeSpan.FromDays(7)).Sum(p => p.Minutes);
        bool came = Surprises.Look(_home.Surprises, now, new SurpriseNews(Shop.DaysTogether(_mood.FirstMet, now), week), _rng);
        if (came || _home.Surprises.Next != before) SaveHome();
    }

    private void SaveWallet()
    {
        try
        {
            _walletStore.Save(_wallet);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: the next seed saves it again.
        }
    }

    private void SaveHome()
    {
        try
        {
            _homeStore.Save(_home);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not worth a popup: Riko just forgets which stories he told.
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

    // ------------------------------------------------------------------ a crash

    private string[] _startedWith = [];
    private int _crashed;

    private static string CrashFile => CrashLog.PathIn(MemoryFolder);

    private static void NoteDown(Exception error) =>
        CrashLog.Add(CrashFile, CrashLog.Note(error, typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?", Environment.OSVersion.Version.ToString(), DateTime.Now));

    /// <summary>A small note, save what can be saved, and Riko comes back. Only once: see <see cref="CrashRule"/>.</summary>
    private void Crashed(Exception error, bool onUiThread)
    {
        if (Interlocked.Exchange(ref _crashed, 1) != 0) return;
        NoteDown(error);
        bool back = CrashRule.ComesBack(_startedWith);
        if (onUiThread)      // on another thread the memories can be in use right now
        {
            Quietly(SaveOnTheWayOut);
            Quietly(RikoSounds.Close);
            Quietly(() => _tray?.Dispose());
            Quietly(() => { if (_ownsMutex) _singleInstance?.ReleaseMutex(); });
        }
        if (back && Environment.ProcessPath is { } self)
            Quietly(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(self, CrashRule.AfterCrash) { UseShellExecute = false }));
        else
            MessageBox.Show($"Oops, something went wrong again, so I stay closed for now. You can start me again whenever you like.\n\nA small note about it is in:\n{CrashFile}\n\nIt stays on this PC, without your tasks or your name.",
                            "Riko", MessageBoxButton.OK, MessageBoxImage.Warning);
        System.Diagnostics.Process.GetCurrentProcess().Kill();      // right away: nothing half broken goes on

        static void Quietly(Action what)
        {
            try { what(); }
            catch (Exception) { }
        }
    }

    // ------------------------------------------------------------------ exit

    /// <summary>What isn't written at every change. First of all when closing: the windows can take a moment.</summary>
    private void SaveOnTheWayOut()
    {
        if (!_ownsMutex || !_loaded || _restored) return;
        FlushSettings();
        KeepFocus();            // a focus is running: next time you can go on
        SaveMood();
        SaveFlock();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SaveOnTheWayOut();
        if (_main is not null) _main.AllowClose = true;
        RikoSounds.Close();
        _doorbell?.Dispose();
        _tray?.Dispose();
        if (_singleInstance is not null)
        {
            if (_ownsMutex) _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }
        if (_restored && Environment.ProcessPath is { } self)
        {
            // Come back with the restored memories.
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(self) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { }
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
