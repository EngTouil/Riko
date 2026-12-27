using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Riko's window and behavior. The window is a small transparent square that always sits so that
/// Riko's feet (the "anchor") are at <see cref="_anchor"/>. All screen math is in physical pixels.
/// </summary>
public partial class BirdWindow : Window
{
    private enum State { Perched, Flying, Dragging }

    // The window is a fixed canvas measured in sprite pixels ("units").
    // Riko's feet are always drawn at the same point inside it.
    private const int CanvasUnitsW = 56, CanvasUnitsH = 42;
    private const int AnchorUnitsX = 28, AnchorUnitsY = 35;

    // Behavior tuning
    private static readonly TimeSpan BehaviorTick = TimeSpan.FromMilliseconds(250);
    private const int MinSecondsBetweenFlights = 60, MaxSecondsBetweenFlights = 180;   // playful; longer when left alone or on Quiet
    private const double FlightSpeedUnitsPerSecond = 80;   // sprite pixels per second
    private const double NightSpeed = 0.7;                 // flights are slower at night

    private readonly BirdAnimator _body;
    private readonly SpritePlayer _player;
    private readonly PerchPlanner _planner = new(new Random());
    private readonly Random _rng = new();
    private readonly DispatcherTimer _behaviorTimer;
    private readonly FrameTimer _motionTimer = new();   // one tick per screen refresh, only while moving
    private readonly Stopwatch _flightClock = new();

    private IntPtr _hwnd;
    private int _scale = 3;                 // physical pixels per sprite pixel (always a whole number)
    private double _dipsPerPixel = 1.0;     // WPF units per physical pixel

    private RikoSettings _settings;
    private readonly BreakTracker _breaks;
    private readonly AudioMeter _audio = new();
    private readonly MusicDetector _music = new();
    private readonly DanceChoreographer _choreographer = new(new Random());
    private DateTime _danceMoveEndsAt;      // when to pick the next dance move
    private bool _danceFast;                // current move is the fast groove
    private DanceMotion? _danceMotion;      // a hop or loop in progress
    private ChasePath? _chase;              // chasing (or being chased by) the friend
    private readonly PcHealth _pc = new();
    private readonly LoadTracker _cpu = new();
    private bool _lowBattery;

    private State _state = State.Perched;
    private bool _sleepMode;                // asleep because the user chose Sleep mode
    private bool _idleAsleep;               // asleep because the user is away from the PC
    private bool _isNight;
    private bool _breakDue;                 // a break reminder is waiting for a good moment
    private bool _remindOnLanding;          // this flight goes to the cursor for a break reminder
    private bool _focusing;                 // a focus session is running: Riko works quietly by your window
    private bool _quiet;
    private int _ticks;

    private PixelPoint _anchor;             // Riko's feet on screen
    private nint _perchWindow;              // window Riko stands on (0 = taskbar)
    private int _perchOffsetX;              // where on that window's edge, from its left end
    private FlightPath? _flight;
    private PerchTarget _flightTarget;
    private PixelPoint _grabOffset;
    private PixelPoint _pressAt;            // where the mouse button went down on Riko
    private bool _grabPending;              // pressed, but not yet sure if it's a click or a drag
    private const int ClickSlop = 5;        // pixels the mouse may move and still be a click
    private static readonly TimeSpan ClickTime = TimeSpan.FromMilliseconds(350);
    private FreeFlight? _freeFlight;        // wandering flight after Riko is dropped or thrown
    private readonly List<(TimeSpan Time, PixelPoint Point)> _dragTrail = new();   // recent cursor positions
    private TimeSpan _lastMotionTime;
    private bool _perchRechosen;            // the free flight picked its final perch when heading home
    private Task<IReadOnlyList<PerchEdge>>? _edgeScan;   // that perch search, running on a background thread
    private DateTime _nextFlightAt;

    public BirdWindow(RikoSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        _breaks = new BreakTracker(TimeSpan.FromMinutes(settings.BreakMinutes));
        _isNight = IsNightNow();

        _body = new BirdAnimator(Sprite, Anim, LayoutSprite, () => { if (_state == State.Perched) PlayRestingAnimation(); }, _rng) { OnDesktop = true };
        _player = _body.Player;

        _behaviorTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = BehaviorTick };
        _behaviorTimer.Tick += (_, _) => OnBehaviorTick();

        _motionTimer.Tick += (_, _) => OnMotionTick();
        _followTimer.Tick += (_, _) => OnFollowFrame();

        Sprite.MouseLeftButtonDown += OnGrab;
        Sprite.MouseLeftButtonUp += (_, _) => Release();
        Sprite.LostMouseCapture += (_, _) => Release();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        SpecialDay.Changed += ChangeHat;
        Closed += (_, _) =>
        {
            SpecialDay.Changed -= ChangeHat;
            _audio.Dispose();
            _bubble?.Close();
        };
    }

    private void ChangeHat()
    {
        if (_state == State.Perched && !_player.IsPlayingOnce) PlayRestingAnimation();
    }

    /// <summary>Called from the tray menu.</summary>
    public void SetSleepMode(bool on)
    {
        if (on && !_sleepMode && !_idleAsleep) RikoSounds.Play(RikoSound.Sleepy);
        _sleepMode = on;
        if (on)
        {
            _breaks.Reset();              // sleeping Riko doesn't nag
            _breakDue = false;
        }
        if (_state != State.Perched || _quiet) return;
        if (on && !_idleAsleep) _body.PlayOnce("fall_asleep");
        else if (!on && !_idleAsleep) _body.PlayOnce("wake");
    }

    /// <summary>Called when the user saves the settings window.</summary>
    public void ApplySettings(RikoSettings settings)
    {
        bool moved = settings.Screen != _settings.Screen;
        _settings = settings;
        _breaks.Interval = TimeSpan.FromMinutes(settings.BreakMinutes);
        if (!settings.BreakReminder) _breakDue = false;
        if (!settings.IdleSleep) _idleAsleep = false;
        if (!settings.MusicReaction) _music.Reset();
        if (!settings.Wandering) _body.LookAhead();
        if (!settings.PcReactions)
        {
            _cpu.Reset();
            _lowBattery = false;
        }
        _isNight = IsNightNow();
        if (_state != State.Perched || _quiet) return;
        if (moved)
        {
            PixelRect work = DesktopSensors.WorkArea();        // his new home: he flies over
            StartFlight(PerchPlanner.OnTaskbar((work.Left + work.Right) / 2, work, EdgeMargin));
        }
        else if (settings.TaskbarOnly && _perchWindow != 0) StartFlight(ChooseNewPerch());   // down from that window
        else if (!_player.IsPlayingOnce) PlayRestingAnimation();
    }

    // ------------------------------------------------------------------ reacting to the app

    /// <summary>Sitting and free to answer you.</summary>
    private bool CanReact => _state == State.Perched && !_quiet && !_sleepMode && !_player.IsPlayingOnce;

    /// <summary>You changed something in Settings: a small happy move.</summary>
    public void Nod()
    {
        if (!CanReact || _focusing) return;
        Hush();
        _body.PlayOnce("giggle");
    }

    /// <summary>Lights on, lights off, lights on...</summary>
    public void GetDizzy()
    {
        if (!CanReact) return;
        Hush();
        _body.PlayOnce("dizzy");
    }

    private static readonly string[] ShowMoves = { "click_puff", "dance_spin", "dance_jump", "dance_wave", "click_spin", "dance_step", "dance_jump", "dizzy", "click_bow" };

    /// <summary>The secret show: everything Riko can do, one after the other, and a bow.</summary>
    public void CrazyShow() => Perform(ShowMoves, RikoSound.Done);

    /// <summary>You wrote his name in your to-do list: a little dance.</summary>
    public void DanceForYou() => Perform(new[] { "dance_step", "dance_spin", "dance_jump", "dance_wave" }, RikoSound.Giggle);

    /// <summary>If he is busy with something small (or in the air), he finishes that first.</summary>
    private void Perform(string[] moves, RikoSound sound, int tries = 40)
    {
        if (!CanReact)
        {
            if (tries > 0 && !_quiet && !_sleepMode) Pixels.After(0.25, () => Perform(moves, sound, tries - 1));
            return;
        }
        Hush();
        RikoSounds.Play(sound);
        int next = 0;
        void Go()
        {
            if (_state != State.Perched) return;
            if (next < moves.Length) _body.Play(Anim(moves[next++]), Go);
            else PlayRestingAnimation();
        }
        Go();
    }

    private bool Asleep => _sleepMode || _idleAsleep;

    /// <summary>Riko's feelings. The app loads and saves them; Riko updates them every second.</summary>
    public RikoMood? Mood { get; set; }

    /// <summary>What Riko is up to, in its own words, for the Home page.</summary>
    public string Activity =>
        _state == State.Dragging ? "Wheee! Carry me gently" :
        _ride is not null ? "Riding your cursor, wheee!" :
        _petting ? "Mmm... that's the spot" :
        IsAnnoyed ? "Hmph! That's enough petting" :
        _state == State.Flying ? "Flap flap flap!" :
        _quiet ? (GameGuard.IsGameRunning ? "Hiding while you play. Good luck!" : "Shh, hiding behind your big window") :
        Asleep ? "Zzz... sweet dreams" :
        _focusing ? "Typing away with you" :
        _music.IsPlaying ? "Dancing to your music!" :
        _cpu.IsBusy ? "Phew, your PC is working hard" :
        _lowBattery ? "Sleepy... the battery is low" :
        Mood?.IsExhausted == true ? "So sleepy... nap soon?" :
        IsSulking ? "Hmph... you forgot about me" :
        Mood?.IsBored == true ? "Bored... play with me?" :
        "Just chilling on my spot";


    // ------------------------------------------------------------------ sitting on the app

    private nint _appWindow;            // Riko's own window
    private int _visit;                 // counts the visits, so only the newest one keeps trying

    /// <summary>On top of its own window while you are using it: it stays there with you.</summary>
    private bool IsVisitingApp => _appWindow != 0 && _perchWindow == _appWindow && DesktopSensors.ForegroundWindow() == _appWindow;

    /// <summary>Its window opened: Riko flies over and sits on top of it.</summary>
    public void VisitApp(nint window)
    {
        _appWindow = window;
        TryVisit(++_visit, tries: 24);
    }

    /// <summary>If he is busy (in the air, singing, being petted), he comes a moment later. After a few seconds he stays where he is.</summary>
    private void TryVisit(int visit, int tries)
    {
        Pixels.After(0.35, () =>
        {
            if (visit != _visit || _quiet || _perchWindow == _appWindow || !_settings.Wandering || _settings.TaskbarOnly) return;
            if (Asleep || _focusing) return;                    // let him sleep, or work
            bool free = _state == State.Perched && !_motionTimer.IsEnabled && !_player.IsPlayingOnce && !_petting && !IsAnnoyed && !_body.IsSinging;
            if (!free || !DesktopSensors.TryGetTopEdge(_appWindow, _hwnd, DesktopSensors.WorkArea(), EdgeMargin * 2, Headroom, out PerchEdge edge))
            {
                if (tries > 0) TryVisit(visit, tries - 1);
                return;
            }
            // On the side he comes from, with room for a friend next to him.
            int left = edge.Left + 60 * _scale, right = edge.Right - 60 * _scale;
            int x = left >= right ? (edge.Left + edge.Right) / 2 : Math.Clamp(_anchor.X, left, right);
            StartFlight(new PerchTarget(_appWindow, x, edge.Y));
        });
    }

    // ------------------------------------------------------------------ focus sessions

    /// <summary>A focus session starts: Riko flies next to the window you're using and works with you.</summary>
    public void StartFocus()
    {
        _focusing = true;
        _breaks.Reset();                  // the focus timer takes over break reminders
        _breakDue = false;
        _remindOnLanding = false;
        if (_state == State.Dragging || _quiet) return;   // it starts working after landing
        StartFlight(FocusPerch());
    }

    /// <summary>The focus part ends (completed) or the user stops it. Completed: Riko stretches.</summary>
    public void EndFocus(bool completed)
    {
        _focusing = false;
        _breaks.Reset();
        if (_state != State.Perched || _quiet) return;
        if (completed)
            _body.PlayOnce("stretch");
        else
            PlayRestingAnimation();
    }

    /// <summary>On top of the window you're using, near its right side but clear of the close button.</summary>
    private PerchTarget FocusPerch()
    {
        PixelRect work = DesktopSensors.WorkArea();
        IntPtr front = DesktopSensors.ForegroundWindow();
        if (!_settings.TaskbarOnly && front != IntPtr.Zero && front != _hwnd &&
            DesktopSensors.TryGetTopEdge(front, _hwnd, work, EdgeMargin * 2, Headroom, out var edge))
        {
            int x = Math.Max(edge.Left + EdgeMargin, edge.Right - 60 * _scale);
            return new PerchTarget(edge.Window, x, edge.Y);
        }
        // Maximized windows have no room above them: work from the taskbar instead.
        return PerchPlanner.OnTaskbar(work.Right - 80 * _scale, work, EdgeMargin);
    }

    private bool IsNightNow() => _settings.NightMode && NightClock.IsNight(TimeOnly.FromDateTime(DateTime.Now), _settings.NightFrom, _settings.NightTo);

    /// <summary>The animation with the right hat: nightcap at night, party hat on a birthday.</summary>
    private string Anim(string name) => SpecialDay.Dress(name, _isNight);

    // ------------------------------------------------------------------ setup

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        WindowTools.MakeQuietOverlay(_hwnd);
        DesktopSensors.OwnWindows.Add(_hwnd);
        UpdateScale(WindowTools.Dpi(_hwnd));
        HwndSource.FromHwnd(_hwnd)?.AddHook(LetClicksThrough);
    }

    /// <summary>On his way to the top of the app window he flies over its buttons: a click is meant for them, not for him.</summary>
    private IntPtr LetClicksThrough(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        const int HitTest = 0x84, Transparent = -1;
        if (message != HitTest || _appWindow == 0 || _state != State.Flying || _flight is null || Destination.Window != _appWindow) return IntPtr.Zero;
        handled = true;
        return Transparent;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        GameGuard.Changed += CheckQuiet;
        Closed += (_, _) => GameGuard.Changed -= CheckQuiet;
        _behaviorTimer.Start();
        if (GameGuard.IsGameRunning || _fullscreen.Update(DesktopSensors.IsFullscreenOnScreen(_hwnd, _settings.HideInFullscreen), DateTime.UtcNow))
        {
            // A game is already running: stay hidden until it closes, then fly in.
            PixelRect off = DesktopSensors.WorkArea();
            MoveTo(new PixelPoint(off.Right + 30 * _scale, off.Bottom - 60 * _scale));
            GoQuiet();
            _quietMidAir = true;   // it never landed: fly in when it comes back
            return;
        }

        // First launch: Riko flies in from the right edge of the screen and lands on the taskbar.
        PixelRect work = DesktopSensors.WorkArea();
        MoveTo(new PixelPoint(work.Right + 30 * _scale, work.Bottom - 60 * _scale));
        StartFlight(PerchPlanner.OnTaskbar(work.Right - 60 * _scale, work, EdgeMargin));
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateScale((int)Math.Round(newDpi.PixelsPerInchX));
        MoveTo(_anchor);
        LayoutSprite();
    }

    private void UpdateScale(int dpi)
    {
        _dipsPerPixel = 96.0 / dpi;
        // 3 physical pixels per sprite pixel at 100% scaling, more on high-DPI screens. Whole numbers only.
        _scale = ScaleAt(dpi);
        _sizedForScale = 0;   // the next move sets the size again
        Width = CanvasUnitsW * _scale * _dipsPerPixel;
        Height = CanvasUnitsH * _scale * _dipsPerPixel;
    }

    private int EdgeMargin => 12 * _scale; // keep Riko this far from the ends of an edge
    private int Headroom => 24 * _scale;   // space Riko needs above an edge
    private static int ScaleAt(int dpi) => Math.Clamp((int)Math.Round(3 * dpi / 96.0), 2, 8);
    public static int HeadroomAt(int dpi) => 24 * ScaleAt(dpi);

    // ------------------------------------------------------------------ drawing and moving

    /// <summary>Sizes and places the current frame so Riko's feet land on the window's anchor point.</summary>
    private void LayoutSprite()
    {
        if (_player.CurrentName is null) return;
        AnimationInfo info = _player.Current;
        double unit = _scale * _dipsPerPixel;
        int anchorX = _body.FacingRight ? info.FrameWidth - info.AnchorX : info.AnchorX;

        Sprite.Width = info.FrameWidth * unit;
        Sprite.Height = info.FrameHeight * unit;
        Canvas.SetLeft(Sprite, (AnchorUnitsX - anchorX) * unit);
        Canvas.SetTop(Sprite, (AnchorUnitsY - info.AnchorY) * unit);
        // The art faces left; mirror it to face right.
        Sprite.RenderTransform = new ScaleTransform(_body.FacingRight ? -1 : 1, 1);
    }

    private void MoveTo(PixelPoint anchor)
    {
        _anchor = anchor;
        if (_hwnd == IntPtr.Zero) return;
        int x = anchor.X - AnchorUnitsX * _scale, y = anchor.Y - AnchorUnitsY * _scale;
        if (_sizedForScale != _scale)
        {
            // First time, or the scale changed (another monitor or DPI): set the size too.
            WindowTools.Place(_hwnd, x, y, CanvasUnitsW * _scale, CanvasUnitsH * _scale);
            _sizedForScale = _scale;
        }
        else
        {
            WindowTools.Move(_hwnd, x, y);   // just move: cheap enough for every frame
        }
    }

    private int _sizedForScale;

    private void Face(bool right) => _body.Face(right);

    private void Play(string animation) => _body.Play(animation);

    private void PlayRestingAnimation()
    {
        if (!_quiet) Play(Anim(RestingAnimation()));   // hidden: nothing moves, so nothing uses the CPU
    }

    /// <summary>What Riko does while perched, most important first.</summary>
    private string RestingAnimation()
    {
        if (Asleep) return "sleep";
        if (_focusing) return "focus";
        if (IsAnnoyed) return "huff";
        if (_petting)
        {
            // It melts more the longer you go on: calm, then fluffy, then hearts.
            double seconds = (DateTime.UtcNow - _pettingSince).TotalSeconds;
            return seconds < 1.5 ? "pet" : seconds < 4 ? "pet2" : "pet3";
        }
        if (_music.IsPlaying) return _danceFast ? "dance_fast" : "dance";
        if (_cpu.IsBusy) return "tired";
        if (_lowBattery) return "droopy";
        if (Mood?.IsExhausted == true) return "tired";
        if (IsSulking) return "sulk";
        if (IsStaring) return "stare";
        return _body.IdleAnimation;    // breathing, with the head turned to your cursor
    }

    /// <summary>Switches to the right resting animation when the mood changes (music starts, CPU calms down...).</summary>
    private void RefreshMood()
    {
        if (_state != State.Perched || _quiet || _player.IsPlayingOnce) return;
        if (_player.CurrentName != Anim(RestingAnimation())) PlayRestingAnimation();
    }

    private void UpdateMood()
    {
        if (Mood is null) return;
        MoodActivity doing =
            Asleep ? MoodActivity.Sleeping :
            _focusing ? MoodActivity.Focusing :
            _music.IsPlaying && !_quiet ? MoodActivity.Dancing :
            MoodActivity.Awake;
        Mood.Update(TimeSpan.FromSeconds(1), doing);
        Mood.LastUpdate = DateTime.Now;
    }

    // ------------------------------------------------------------------ flock: what the friend can see and ask

    /// <summary>Riko landed on a (possibly new) perch.</summary>
    public event Action? Landed;
    /// <summary>You picked Riko up.</summary>
    public event Action? Grabbed;

    public PixelPoint Anchor => _anchor;
    public nint PerchWindow => _perchWindow;
    /// <summary>Where Riko sits, or where it is flying to.</summary>
    public PerchTarget Destination => _state == State.Flying && _flight is not null ? _flightTarget : new PerchTarget(_perchWindow, _anchor.X, _anchor.Y);
    public bool IsPerched => _state == State.Perched && !_quiet;
    public bool IsBeingCarried => _state == State.Dragging;
    public bool IsHidden => _quiet;
    public bool IsAsleep => Asleep;
    public bool IsFocusing => _focusing;
    public bool IsDancing => _music.IsPlaying && !_quiet;
    public bool IsNight => _isNight;
    public bool TaskbarOnly => _settings.TaskbarOnly;
    public Pace Pace => _playfulness.PaceAt(DateTime.UtcNow, _settings.Temper);
    private readonly Playfulness _playfulness = new();

    /// <summary>You clicked, carried or petted a bird: Riko feels like playing for a few minutes.</summary>
    public void PlayedWith()
    {
        _playfulness.PlayedWith(DateTime.UtcNow);
        RikoSounds.Touched();
        if (Pace != Pace.Playful) return;
        DateTime walk = DateTime.UtcNow.AddSeconds(_rng.Next(8, 20)), fly = DateTime.UtcNow.AddSeconds(_rng.Next(45, 120));
        if (_nextWalkAt > walk) _nextWalkAt = walk;
        if (_nextFlightAt > fly) _nextFlightAt = fly;
    }

    /// <summary>Perched, awake and not busy: ready for a moment with the friend.</summary>
    public bool IsFree => IsPerched && !Asleep && !_focusing && !_music.IsPlaying && !IsStaring && _trick is null && _walk is null &&
                          _ride is null && !_petting && !IsTalking &&
                          !_player.IsPlayingOnce && !_remindOnLanding && !_breakDue;

    /// <summary>Plays a shared moment (preen, bump) facing the friend. False if Riko is busy.</summary>
    public bool TryPlayMoment(string animation, bool faceRight)
    {
        if (!IsFree || !_player.Has(Anim(animation))) return false;
        Face(faceRight);
        _body.PlayOnce(animation);
        RikoSounds.PlayAlone(RikoSound.Trill);
        Mood?.Socialized();
        return true;
    }

    /// <summary>Takes off for a chase along <paramref name="path"/>. False if Riko is busy.</summary>
    public bool TryStartChase(ChasePath path)
    {
        if (!IsFree) return false;
        _chase = path;
        _state = State.Flying;
        RikoSounds.PlayAlone(RikoSound.Trill);
        Play(Anim("fly"));
        _flightClock.Restart();
        _motionTimer.Start();
        Mood?.Socialized();
        return true;
    }

    private void FinishChase()
    {
        ChasePath chase = _chase!;
        _chase = null;
        _motionTimer.Stop();
        MoveTo(chase.End);
        _state = State.Perched;
        _body.PlayOnce("touchdown");
        ScheduleNextFlight();   // rest a while before wandering off
    }

    // ------------------------------------------------------------------ flying

    /// <summary>A purposeful flight to a new perch along a single arc.</summary>
    /// <param name="fell">The window under its feet is gone: no time to crouch and jump.</param>
    private void StartFlight(PerchTarget target, bool flaps = true, bool fell = false)
    {
        bool fromPerch = IsOnFoot && !fell;
        Hush();
        DropCurrentMove();
        _freeFlight = null;
        _state = State.Flying;
        _flightTarget = target;
        double speed = FlightSpeedUnitsPerSecond * _scale * (_isNight ? NightSpeed : 1);
        _flight = new FlightPath(_anchor, target.Point, speed);
        _hasLeft = false;
        // From a perch: look, crouch, jump. Already in the air: just fly on.
        _leavesAt = fromPerch ? _body.TakeOff(_flight.GoesRight) : 0;
        _flapWhenLeaving = flaps;
        if (!fromPerch)
        {
            _body.Fly(_flight.GoesRight);
            LeavePerch();
        }
        _flightClock.Restart();
        _motionTimer.Start();
    }

    private double _leavesAt;            // seconds on the flight clock when the feet leave the perch
    private bool _flapWhenLeaving;
    private bool _hasLeft = true;

    /// <summary>Getting ready to fly: still standing on the perch.</summary>
    private bool IsTakingOff => _state == State.Flying && _flight is not null && !_hasLeft;

    private void LeavePerch()
    {
        _hasLeft = true;
        if (_flapWhenLeaving) RikoSounds.PlayAlone(RikoSound.Wings);
    }

    /// <summary>
    /// Forgets a walk, dance, chase, trick or ride in progress. Without this, a flight that starts in the
    /// middle of one (you press "Let's focus!" while Riko walks) would be swallowed by it.
    /// </summary>
    private void DropCurrentMove()
    {
        if (_trick?.Kind == MischiefKind.CursorThief) _thief.Stole(DateTime.Now);   // no second try right after
        StopWalking();
        _trick = null;
        _ride = null;
        _danceMotion = null;
        _chase = null;
    }

    /// <summary>A wandering flight with random curves that ends on the perch (used after a drop).</summary>
    private void StartFreeFlight(PerchTarget target, bool wander, double throwVx = 0, double throwVy = 0)
    {
        PixelRect work = DesktopSensors.WorkArea();
        int top = work.Top + Headroom;
        var bounds = new PixelRect(
            work.Left + EdgeMargin,
            top,
            Math.Max(work.Left + EdgeMargin, work.Right - EdgeMargin),
            Math.Max(top + 40 * _scale, target.Y - 8 * _scale));   // wander above the perch, not below it

        RikoSounds.PlayAlone(RikoSound.Wings);
        _flight = null;
        _state = State.Flying;
        _flightTarget = target;
        _freeFlight = new FreeFlight(_anchor, target, bounds, _scale, _rng, wander ? null : 0, throwVx, throwVy);
        _body.LetGo();
        _flightClock.Restart();
        _lastMotionTime = TimeSpan.Zero;
        _perchRechosen = false;
        _edgeScan = null;   // forget a search from an earlier flight
        _motionTimer.Start();
    }

    private void Land()
    {
        _motionTimer.Stop();
        _flight = null;
        _freeFlight = null;
        MoveTo(_flightTarget.Point);
        _state = State.Perched;

        _perchWindow = _flightTarget.Window;
        _perchOffsetX = 0;
        _coverCheckTicks = 0;
        if (_perchWindow != 0 && DesktopSensors.TryGetPerchFrame(_perchWindow, out var frame))
            _perchOffsetX = _anchor.X - EdgeLeft(frame);

        AfterLanding();
        if (_remindOnLanding)
        {
            // Break reminder: face the cursor and stretch (twice), then rest.
            _remindOnLanding = false;
            Face(DesktopSensors.CursorPosition().X > _anchor.X);
            _body.PlayOnce("stretch");
        }
        else if (_helloOnLanding)
        {
            // Back after a game: a happy giggle.
            _helloOnLanding = false;
            _body.PlayOnce("giggle");
        }
        else if (_giggleOnLanding)
        {
            // Back from mischief: a proud little giggle.
            _giggleOnLanding = false;
            _body.PlayOnce("giggle");
        }
        else
        {
            // Touchdown: knees bend, a little wobble, wings fold. Once in a while it trips
            // and acts like nothing happened.
            _body.PlayOnce(_rng.Next(14) == 0 && !_focusing && !Asleep ? "stumble" : "touchdown");
        }
        ScheduleNextFlight();
        Landed?.Invoke();
    }

    private void ScheduleNextFlight() =>
        _nextFlightAt = DateTime.UtcNow.AddSeconds(_rng.Next(MinSecondsBetweenFlights, MaxSecondsBetweenFlights + 1) * (Pace switch { Pace.Playful => 1, Pace.Normal => 2, _ => 4 }));

    /// <summary>The window edges Riko may sit on right now: none if it has to stay on the taskbar.</summary>
    public IReadOnlyList<PerchEdge> PerchEdges(PixelRect work) =>
        _settings.TaskbarOnly ? Array.Empty<PerchEdge>() : DesktopSensors.FindWindowEdges(_hwnd, work, EdgeMargin * 2, Headroom);

    private PerchTarget ChooseNewPerch()
    {
        PixelRect work = DesktopSensors.WorkArea();
        var edges = PerchEdges(work);
        return _planner.Choose(_anchor, edges, work, EdgeMargin, maxDistance: 300 * _scale);
    }

    private void OnMotionTick()
    {
        if (_state == State.Dragging)
        {
            PixelPoint cursor = DesktopSensors.CursorPosition();
            if (_grabPending)
            {
                // Moved a few pixels, or held the button down: that's a pick-up after all.
                bool moved = Math.Abs(cursor.X - _pressAt.X) > ClickSlop || Math.Abs(cursor.Y - _pressAt.Y) > ClickSlop;
                if (!moved && _flightClock.Elapsed < ClickTime) return;
                CommitGrab();
            }
            MoveTo(new PixelPoint(cursor.X - _grabOffset.X, cursor.Y - _grabOffset.Y));
            RecordDrag(cursor);
            var (vx, vy) = ThrowVelocity();
            _body.Held(vx, vy, _scale);              // swings behind your hand, flaps when you go fast
            return;
        }

        if (_trick is not null)
        {
            StepTrick();
            return;
        }

        if (_walk is not null)
        {
            StepWalk();
            return;
        }

        if (_ride is not null)
        {
            StepRide();
            return;
        }

        if (_state == State.Flying && _chase is not null)
        {
            double t = _flightClock.Elapsed.TotalSeconds;
            MoveTo(_chase.PositionAt(t));
            int direction = _chase.HorizontalDirectionAt(t);
            if (direction != 0) _body.TurnInAir(direction > 0);
            _body.InAir(t, _anchor.Y, _scale);
            if (_chase.IsLanding(t)) Play(Anim("land"));
            if (_chase.IsFinished(t)) FinishChase();
            return;
        }

        if (_state == State.Flying && _danceMotion is not null)
        {
            double t = _flightClock.Elapsed.TotalSeconds;
            MoveTo(_danceMotion.PositionAt(t));
            int direction = _danceMotion.HorizontalDirectionAt(t);
            if (direction != 0) _body.TurnInAir(direction > 0);
            if (_danceMotion.DurationSeconds - t < 0.3) Play(Anim("land"));
            if (_danceMotion.IsFinished(t)) FinishDanceMotion();
            return;
        }

        if (_state == State.Flying && _freeFlight is not null)
        {
            TimeSpan now = _flightClock.Elapsed;
            _freeFlight.Step((now - _lastMotionTime).TotalSeconds);
            _lastMotionTime = now;

            // Done wandering: pick the perch below where Riko is now (windows may have moved meanwhile).
            if (_freeFlight.IsHeadingHome && !_perchRechosen)
            {
                // Look for the perch below on a background thread, so the flight never stutters.
                _perchRechosen = true;
                PixelRect work = DesktopSensors.WorkArea();
                IntPtr self = _hwnd;
                int minWidth = EdgeMargin * 2, headroom = Headroom;
                _edgeScan = _settings.TaskbarOnly ? Task.FromResult<IReadOnlyList<PerchEdge>>(Array.Empty<PerchEdge>()) : Task.Run(() => DesktopSensors.FindWindowEdges(self, work, minWidth, headroom));
            }
            if (_edgeScan is { IsCompleted: true } scan)
            {
                _edgeScan = null;
                if (scan.Status == TaskStatus.RanToCompletion && !_freeFlight.IsOnFinalApproach)
                {
                    PerchTarget perch = PerchPlanner.DropBelow(_freeFlight.Position, scan.Result, DesktopSensors.WorkArea(), EdgeMargin);
                    _freeFlight.Retarget(perch);
                    _flightTarget = perch;
                }
            }

            MoveTo(_freeFlight.Position);
            _body.InAir(now.TotalSeconds, _anchor.Y, _scale);
            if (_freeFlight.IsOnFinalApproach) Play(Anim("land"));
            // Turn to face the way Riko is flying, ignoring tiny sideways drift.
            if (Math.Abs(_freeFlight.VelocityX) > 10 * _scale) _body.TurnInAir(_freeFlight.VelocityX > 0);
            if (_freeFlight.IsFinished) Land();
            return;
        }

        if (_state == State.Flying && _flight is not null)
        {
            double t = _flightClock.Elapsed.TotalSeconds - _leavesAt;
            if (t < 0) return;                       // still crouching
            if (!_hasLeft) LeavePerch();
            MoveTo(_flight.PositionAt(t));
            _body.InAir(t, _anchor.Y, _scale);
            if (_flight.DurationSeconds - t < 0.35) Play(Anim("land"));   // brake for the last moment
            if (_flight.IsFinished(t)) Land();
        }
    }

    // ------------------------------------------------------------------ drag and drop

    private void OnGrab(object sender, MouseButtonEventArgs e)
    {
        if (_quiet) return;
        bool onFoot = IsOnFoot;
        _motionTimer.Stop();
        DropCurrentMove();
        _flight = null;
        _freeFlight = null;
        _stareOnLanding = false;
        _petting = false;
        PetSensor.Reset();
        _attention.Noticed();
        _giggleOnLanding = false;
        _remindOnLanding = false;
        // Sitting or walking Riko: wait to see if this is a click (sound) or the start of a drag.
        // Flying Riko: it's a catch, pick it up right away.
        _grabPending = onFoot;
        _state = State.Dragging;

        PixelPoint cursor = DesktopSensors.CursorPosition();
        _grabOffset = new PixelPoint(cursor.X - _anchor.X, cursor.Y - _anchor.Y);
        _pressAt = cursor;
        if (!_grabPending) CommitGrab();
        _flightClock.Restart();            // also times the drag, to measure the throw
        _dragTrail.Clear();
        RecordDrag(cursor);
        Sprite.CaptureMouse();
        _motionTimer.Start();
        e.Handled = true;
    }

    /// <summary>It really is a pick-up: flap nervously and tell the friend.</summary>
    private void CommitGrab()
    {
        _grabPending = false;
        Hush();
        _body.StartHeld();
        Grabbed?.Invoke();
        Mood?.Played();
        PlayedWith();
    }

    /// <summary>A quick click on Riko (no drag): your sound, a happy reaction, and Riko stays put.</summary>
    private void OnClicked()
    {
        MoveTo(_anchor);
        Hush();
        Mood?.Played();
        PlayedWith();
        if (Asleep) _body.PlayOnce("startled");       // you woke it up! Too sleepy to sing
        else if (RikoSounds.HasSong)
        {
            _body.Sing();                             // beak and body follow the notes
            RikoSounds.PlayClick();
        }
        else _body.ReactToClick();
        if (DateTime.UtcNow >= _nextFlightAt) ScheduleNextFlight();   // it was about to leave: stay a bit
    }

    private void Release()
    {
        if (_state != State.Dragging) return;
        _state = State.Perched;            // set first: ReleaseMouseCapture raises LostMouseCapture
        Sprite.ReleaseMouseCapture();

        if (_grabPending)
        {
            _grabPending = false;
            _motionTimer.Stop();
            OnClicked();
            return;
        }

        // Measure the throw first: scanning the windows below takes a few milliseconds.
        RecordDrag(DesktopSensors.CursorPosition());
        var (throwVx, throwVy) = ThrowVelocity();

        PixelRect work = DesktopSensors.WorkArea();
        var edges = PerchEdges(work);

        // Pick the perch below where the throw will carry Riko, not below where it was let go.
        var screen = new PixelRect(work.Left + EdgeMargin, work.Top + Headroom,
                                   Math.Max(work.Left + EdgeMargin, work.Right - EdgeMargin), work.Bottom);
        PixelPoint aim = FreeFlight.PredictCoastEnd(_anchor, throwVx, throwVy, _scale, screen);
        PerchTarget perch = PerchPlanner.DropBelow(aim, edges, work, EdgeMargin);

        // After every release Riko flies around freely for 5 to 10 seconds, then lands.
        StartFreeFlight(perch, wander: true, throwVx, throwVy);
    }

    private void RecordDrag(PixelPoint cursor)
    {
        TimeSpan now = _flightClock.Elapsed;
        _dragTrail.Add((now, cursor));
        // Only the last moment of the drag matters for the throw.
        _dragTrail.RemoveAll(sample => now - sample.Time > TimeSpan.FromMilliseconds(150));
    }

    /// <summary>
    /// The mouse's speed over the last ~100 ms of the drag, in physical pixels per second.
    /// Zero if the mouse was held still before letting go.
    /// </summary>
    private (double Vx, double Vy) ThrowVelocity()
    {
        if (_dragTrail.Count < 2) return (0, 0);
        var latest = _dragTrail[^1];
        var oldest = _dragTrail[0];
        foreach (var sample in _dragTrail)
        {
            if (latest.Time - sample.Time <= TimeSpan.FromMilliseconds(100)) { oldest = sample; break; }
        }
        double seconds = (latest.Time - oldest.Time).TotalSeconds;
        if (seconds < 0.01) return (0, 0);
        return ((latest.Point.X - oldest.Point.X) / seconds, (latest.Point.Y - oldest.Point.Y) / seconds);
    }

    // ------------------------------------------------------------------ behavior (4 times a second)

    private void OnBehaviorTick()
    {
        _ticks++;
        if (_ticks % 4 == 0) CheckQuiet();           // every 1 s
        if (_quiet)
        {
            // A game is on: do nothing at all. Behind a big window: only count the time until your next break.
            if (_ticks % 4 == 0 && !_quietForGame) CountBreak(DesktopSensors.IdleTime());
            return;
        }
        BondTick();                                  // petting watch
        if (_ticks % 4 == 0) EverySecond();
        if (_ticks % 8 == 0) CheckPcHealth();        // every 2 s
        ListenForMusic();                            // every 0.25 s
        RefreshMood();
        if (_quiet || _state != State.Perched) return;

        FollowPerch();                               // every 0.25 s, so Riko moves with its window
        if (_state != State.Perched || Asleep) return;
        if (_focusing) return;                       // focus: stay still, no dancing, no wandering

        if (_breakDue)
        {
            _breakDue = false;
            StartBreakReminder();
            return;
        }

        if (_music.IsPlaying)
        {
            Dance();
            return;
        }

        if (_body.IsSinging) return;                 // let it finish its song

        // Being petted, huffy, talking, or your cursor is resting on Riko: stay put.
        if (_petting || IsAnnoyed || IsTalking || CursorOnMe()) return;

        if (TryMischief()) return;
        if (TryRide()) return;

        // Little acts while it just sits: a blink, preening, a yawn, or playing alone when bored.
        if (_body.TryIdleAct(Pace, Mood?.IsBored == true)) return;

        if (!_settings.Wandering) return;
        if (!IsStaring && !IsSulking && TryWalk()) return;   // sulking: no happy little walks
        if (!IsStaring && !IsSulking) _body.LookAt(DesktopSensors.CursorPosition(), _anchor, _scale);   // sometimes, after a click
        if (!_player.IsPlayingOnce && DateTime.UtcNow >= _nextFlightAt && !IsVisitingApp) StartFlight(ChooseNewPerch());
    }

    /// <summary>Night, idle sleep and break timing. Runs even while Riko is hidden or flying.</summary>
    private void EverySecond()
    {
        TimeSpan idle = DesktopSensors.IdleTime();
        if (_hwnd != IntPtr.Zero && !_quiet) WindowTools.StayOnTop(_hwnd);   // e.g. above the taskbar after you click it
        UpdateMood();
        BondEverySecond(idle);

        bool night = IsNightNow();
        if (night != _isNight)
        {
            _isNight = night;
            if (_state == State.Perched && !_player.IsPlayingOnce) PlayRestingAnimation();   // put the nightcap on (or take it off)
        }

        // Idle sleep: away for a few minutes (you choose how many), Riko falls asleep. Back: it opens one eye, stretches and shakes.
        // A worn-out Riko dozes off sooner.
        TimeSpan napAfter = Mood?.IsExhausted == true ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(_settings.NapMinutes);
        if (!_idleAsleep && _settings.IdleSleep && idle >= napAfter && _state == State.Perched)
        {
            _idleAsleep = true;
            if (!_sleepMode)
            {
                _body.PlayOnce("fall_asleep");
            }
        }
        else if (_idleAsleep && (idle < TimeSpan.FromSeconds(2) || !_settings.IdleSleep))
        {
            _idleAsleep = false;
            if (_state == State.Perched && !_sleepMode && !_player.IsPlayingOnce)
                _body.PlayOnce("wake");
        }

        CountBreak(idle);
    }

    /// <summary>Once a second: is it time for a break?</summary>
    private void CountBreak(TimeSpan idle)
    {
        if (_focusing)
        {
            _breaks.Reset();
            _breakDue = false;
        }

        // Break reminder: due after the chosen minutes of work; shown at the next calm moment.
        if (_breaks.Update(TimeSpan.FromSeconds(1), idle) && _settings.BreakReminder && !_sleepMode)
            _breakDue = true;
        if (idle >= BreakTracker.RealBreak) _breakDue = false;   // they took a break on their own
    }

    // ------------------------------------------------------------------ dancing

    /// <summary>While music plays: perform the current move, and pick a new random one when it ends.</summary>
    private void Dance()
    {
        if (_player.IsPlayingOnce || DateTime.UtcNow < _danceMoveEndsAt) return;
        StartDanceMove(_choreographer.Next());
    }

    private void StartDanceMove(DanceMove move)
    {
        _danceFast = move.Kind == DanceMoveKind.FastGroove;
        _danceMoveEndsAt = DateTime.UtcNow.AddSeconds(move.Seconds);

        switch (move.Kind)
        {
            case DanceMoveKind.Hop:
                StartHop();
                break;
            case DanceMoveKind.Loop:
                if (!StartLoop()) StartHop();                    // no room above: hop instead
                break;
            default:
                if (DanceChoreographer.Animation(move.Kind) is { } picture) _body.PlayOnce(picture);
                else RefreshMood();                               // groove or fast groove
                break;
        }
    }

    /// <summary>A little jump sideways, staying on the same perch.</summary>
    private void StartHop()
    {
        var (lo, hi) = PerchSpan();
        int dx = _rng.Next(6, 17) * _scale * (_rng.Next(2) == 0 ? -1 : 1);
        if (_anchor.X + dx < lo || _anchor.X + dx > hi) dx = -dx;   // no room on that side: hop the other way
        dx = Math.Clamp(_anchor.X + dx, lo, Math.Max(lo, hi)) - _anchor.X;
        StartDanceMotion(DanceMotion.Hop(_anchor, dx, 10 * _scale, 0.45), "land");
    }

    /// <summary>A loop-the-loop above the perch. False if there is no room above.</summary>
    private bool StartLoop()
    {
        int radius = _rng.Next(16, 27) * _scale;
        if (_anchor.Y - 2 * radius - Headroom < DesktopSensors.WorkArea().Top) return false;
        StartDanceMotion(DanceMotion.Loop(_anchor, radius, _rng.Next(2) == 0 ? -1 : 1, 1.6), "fly");
        return true;
    }

    private void StartDanceMotion(DanceMotion motion, string animation)
    {
        Hush();
        _danceMotion = motion;
        _state = State.Flying;
        Play(Anim(animation));
        _flightClock.Restart();
        _motionTimer.Start();
    }

    /// <summary>Where along its current perch Riko can stand (physical pixels).</summary>
    private (int Lo, int Hi) PerchSpan()
    {
        PixelRect work = DesktopSensors.WorkArea();
        if (_perchWindow != 0 && DesktopSensors.TryGetPerchFrame(_perchWindow, out var frame))
            return (EdgeLeft(frame) + EdgeMargin, Math.Min(frame.Right, work.Right) - EdgeMargin);
        return (work.Left + EdgeMargin, work.Right - EdgeMargin);
    }

    private void FinishDanceMotion()
    {
        DanceMotion motion = _danceMotion!;
        _danceMotion = null;
        _motionTimer.Stop();
        MoveTo(motion.End);
        _perchOffsetX += motion.Dx;
        _state = State.Perched;
        _body.PlayOnce("touchdown");
    }

    /// <summary>Reads the speaker level (volume only) to know if music is playing.</summary>
    private void ListenForMusic()
    {
        if (!_settings.MusicReaction || _quiet || RecordPlayer.IsHeard)           // to his own records he only listens
        {
            if (_music.IsPlaying) _music.Reset();
            return;
        }
        if (DateTime.UtcNow < RikoSounds.PlayingUntil) return;   // that's Riko's own chirp, not music
        bool wasPlaying = _music.IsPlaying;
        float peak = _audio.Peak();
        _music.Update(peak > RikoSounds.RoomPeak * 2.5f ? peak : 0, BehaviorTick);      // rain in his room is no music
        if (wasPlaying != _music.IsPlaying)
        {
            // A new song starts with a plain groove; when the music stops, so do the moves.
            _choreographer.Reset();
            _danceFast = false;
            _danceMoveEndsAt = DateTime.UtcNow.AddSeconds(2);
        }
    }

    /// <summary>CPU every 2 s; battery every 30 s.</summary>
    private void CheckPcHealth()
    {
        if (!_settings.PcReactions) return;
        if (_pc.CpuLoad() is double load) _cpu.Update(load);
        if (_ticks % 120 == 0 || _ticks == 8)
        {
            var (onBattery, percent) = PcHealth.Battery();
            _lowBattery = BatteryRule.IsLow(onBattery, percent);
        }
    }

    /// <summary>Riko flies to a perch next to the cursor and stretches its wings.</summary>
    private void StartBreakReminder()
    {
        PixelRect work = DesktopSensors.WorkArea();
        var edges = PerchEdges(work);
        PixelPoint cursor = DesktopSensors.CursorPosition();

        // Land beside the cursor, never under it: on the side with more room.
        int side = cursor.X > (work.Left + work.Right) / 2 ? -1 : 1;
        var beside = new PixelPoint(cursor.X + side * 40 * _scale, cursor.Y);
        PerchTarget perch = PerchPlanner.DropBelow(beside, edges, work, EdgeMargin);

        StartFlight(perch);
        _remindOnLanding = true;
    }

    /// <summary>Keeps Riko on its window when the window moves; flies away if it closes or gets covered.</summary>
    private void FollowPerch()
    {
        PixelRect work = DesktopSensors.WorkArea();

        if (_perchWindow == 0)
        {
            // On the taskbar: stay on it even if the taskbar moves or resizes.
            PerchTarget spot = PerchPlanner.OnTaskbar(_anchor.X, work, EdgeMargin);
            if (spot.Point != _anchor) MoveTo(spot.Point);
            return;
        }

        // Cheap every tick: is the window still there, and where is it? The expensive check
        // (is another window covering Riko's spot?) runs every 2 seconds.
        bool closed = !DesktopSensors.TryGetPerchFrame(_perchWindow, out var frame);
        bool gone = closed || !CanStandOn(frame, work);
        if (!gone && ++_coverCheckTicks % 8 == 0)
            gone = !DesktopSensors.TryGetTopEdge(_perchWindow, _hwnd, work, EdgeMargin * 2, Headroom, out _) ||
                   DesktopSensors.IsSpotCovered(_perchWindow, _hwnd, _anchor.X, frame.Top, 10 * _scale);
        if (gone)
        {
            StartFlight(ChooseNewPerch(), fell: closed);
            return;
        }

        if (_motionTimer.IsEnabled) return;   // mid-hop or mid-dance: that motion places Riko itself
        if (StickToFrame(frame, work))
        {
            // The window is moving: follow it every frame for a moment, so Riko rides it smoothly.
            _followUntil = DateTime.UtcNow.AddSeconds(1);
            _followTimer.Start();
        }
    }

    /// <summary>False when the window got maximized, or dragged so high that Riko wouldn't fit above it.</summary>
    private bool CanStandOn(PixelRect frame, PixelRect work) =>
        PerchPlanner.CanStandOn(frame, work, EdgeMargin * 2, Headroom);

    /// <summary>Puts Riko back on its spot on the window. True if it had to move.</summary>
    private bool StickToFrame(PixelRect frame, PixelRect work)
    {
        int left = EdgeLeft(frame), right = Math.Min(frame.Right, work.Right);
        int x = Math.Clamp(left + _perchOffsetX, left + EdgeMargin, Math.Max(left + EdgeMargin, right - EdgeMargin));
        var point = new PixelPoint(x, frame.Top);
        if (point == _anchor) return false;
        var delta = new PixelPoint(point.X - _anchor.X, point.Y - _anchor.Y);
        MoveTo(point);
        _perchOffsetX = x - left;
        _bubble?.MoveBy(delta);
        PerchMoved?.Invoke(delta);
        return true;
    }

    /// <summary>Where Riko's spot is measured from: the window's left side, inside the screen.</summary>
    private static int EdgeLeft(PixelRect frame) => Math.Max(frame.Left, DesktopSensors.WorkArea().Left);

    /// <summary>While the window moves: every frame, keep Riko on it.</summary>
    private void OnFollowFrame()
    {
        if (DateTime.UtcNow > _followUntil || _state != State.Perched || _perchWindow == 0 || _quiet ||
            !DesktopSensors.TryGetPerchFrame(_perchWindow, out var frame))
        {
            _followTimer.Stop();
            return;
        }
        PixelRect work = DesktopSensors.WorkArea();
        if (_motionTimer.IsEnabled || !CanStandOn(frame, work)) return;   // no room: the next behavior tick flies off
        if (StickToFrame(frame, work)) _followUntil = DateTime.UtcNow.AddSeconds(1);
    }

    /// <summary>Riko's window moved and Riko moved with it (the friend sitting beside moves along).</summary>
    public event Action<PixelPoint>? PerchMoved;

    private readonly FrameTimer _followTimer = new();
    private DateTime _followUntil;
    private int _coverCheckTicks;

    // ------------------------------------------------------------------ quiet for games

    private bool _helloOnLanding;   // back from a game: giggle when landing
    private bool _quietForGame;     // quiet because of a game (not just a fullscreen video or window)
    private PixelPoint _quietSpot;  // where Riko sat when it hid
    private bool _quietMidAir;      // it hid while flying (or before its first landing)

    /// <summary>True when Riko's last hiding was for a game (the friend flies back in too).</summary>
    public bool LastQuietWasGame { get; private set; }

    private readonly QuietHold _fullscreen = new(TimeSpan.FromSeconds(3));

    /// <summary>
    /// Quiet while a game runs (any anti-cheat, a known game, one from your list) or anything
    /// fills the screen. Quiet means hidden and doing nothing: no cursor reading, no sound meter, no tricks.
    /// </summary>
    private void CheckQuiet()
    {
        if (_hwnd == IntPtr.Zero || _state == State.Dragging) return;
        bool game = GameGuard.IsGameRunning;
        // While a game runs, don't even look at the screen: the game's name was enough.
        bool quiet = game || _fullscreen.Update(DesktopSensors.IsFullscreenOnScreen(_hwnd, _settings.HideInFullscreen), DateTime.UtcNow, DesktopSensors.IsSwitchingWindows());
        if (game) _quietForGame = true;   // a game during a fullscreen moment still counts as a game
        if (quiet && !_quiet) GoQuiet();
        else if (!quiet && _quiet) ComeBack();
    }

    private void GoQuiet()
    {
        _quiet = true;
        _quietMidAir = !IsOnFoot;
        DropCurrentMove();
        _flight = null;
        _freeFlight = null;
        _edgeScan = null;
        _remindOnLanding = false;
        _giggleOnLanding = false;
        _helloOnLanding = false;
        _stareOnLanding = false;
        _motionTimer.Stop();
        _followTimer.Stop();
        _state = State.Perched;
        _quietSpot = _anchor;
        PetSensor.Reset();
        _music.Reset();
        _bubble?.FadeAway();
        _body.Stop();
        Hide();
        if (_hwnd != IntPtr.Zero) WindowTools.StepBack(_hwnd);
    }

    /// <summary>
    /// Fullscreen ended: Riko quietly reappears where it was. A game closed: it flies back in
    /// from the edge of the screen with a happy giggle.
    /// </summary>
    private void ComeBack()
    {
        _quiet = false;
        LastQuietWasGame = _quietForGame;
        if (!_quietForGame)
        {
            MoveTo(_quietSpot);
            Show();
            WindowTools.StayOnTop(_hwnd);
            _player.Resume();
            if (_quietMidAir) StartFlight(_focusing ? FocusPerch() : ChooseNewPerch());   // finish landing somewhere
            else PlayRestingAnimation();
            return;
        }

        _quietForGame = false;
        _perchWindow = 0;
        PixelRect work = DesktopSensors.WorkArea();
        MoveTo(new PixelPoint(work.Right + 30 * _scale, work.Top + (work.Bottom - work.Top) / 3));
        Show();
        WindowTools.StayOnTop(_hwnd);
        _player.Resume();
        _helloOnLanding = true;
        StartFlight(_focusing ? FocusPerch() : ChooseNewPerch());
    }
}
