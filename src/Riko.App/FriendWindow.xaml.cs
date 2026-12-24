using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Riko's white friend. It lives next to Riko and takes its cues from it: it follows Riko to new
/// perches (sometimes late), sleeps and dances when Riko does, naps while you focus, and now and
/// then preens Riko, bumps heads or starts a chase. Shy friends hop behind Riko when the cursor
/// comes close; clingy ones sometimes visit your cursor. You can grab and throw it like Riko.
/// </summary>
public partial class FriendWindow : Window
{
    private enum State { Perched, Flying, Dragging, Chasing, Walking }

    // Same canvas as Riko's window.
    private const int CanvasUnitsW = 56, CanvasUnitsH = 42;
    private const int AnchorUnitsX = 28, AnchorUnitsY = 35;
    private const int BesideUnits = 17;                    // distance from Riko when sitting together
    private const double FlightSpeedUnitsPerSecond = 85;
    private const double NightSpeed = 0.7;
    private static readonly TimeSpan BehaviorTick = TimeSpan.FromMilliseconds(250);

    private readonly BirdWindow _leader;
    private readonly FlockFriend _friend;
    private readonly Action<FlockMoment> _counted;          // tells the app a moment happened (log + save)
    private readonly Random _rng = new();
    private readonly FlockTiming _timing;
    private readonly BirdAnimator _body;
    private readonly SpritePlayer _player;
    private readonly DispatcherTimer _behaviorTimer;
    private readonly FrameTimer _motionTimer = new();   // one tick per screen refresh, only while moving
    private readonly Stopwatch _flightClock = new();

    private IntPtr _hwnd;
    private int _scale = 3;
    private double _dipsPerPixel = 1.0;

    private State _state = State.Flying;
    private PixelPoint _anchor;
    private int _side = 1;                  // +1: sits right of Riko, -1: left
    private bool _beside;                   // sitting next to Riko (moves along with it)
    private PixelPoint _offset;             // where it sits relative to Riko while beside
    private nint _perchWindow;              // the window it stands on when not beside Riko
    private DateTime? _followAt;            // when to fly back to Riko
    private bool _visitingCursor;           // a clingy visit to the cursor is under way

    private FlightPath? _flight;
    private FreeFlight? _freeFlight;
    private ChasePath? _chase;
    private DanceMotion? _walk;             // waddling after Riko along the perch
    private PerchTarget _flightTarget;
    private bool _flightGoesBeside;
    private Action? _onArrive;              // instead of landing (flying off-screen when saying goodbye)
    private TimeSpan _lastMotionTime;
    private TimeSpan _nextRetargetCheck;
    private bool _perchRechosen;
    private Task<IReadOnlyList<PerchEdge>>? _edgeScan;   // background perch search during a free flight

    private PixelPoint _grabOffset;
    private PixelPoint _pressAt;
    private bool _grabPending;              // pressed, not yet sure if it's a click or a drag
    private readonly List<(TimeSpan Time, PixelPoint Point)> _dragTrail = new();

    private bool _worried;                  // Riko is being carried
    private PetSensor? _petSensor;
    private bool _petting;
    private DateTime _pettingSince;
    private bool _asleep;                   // showing the sleeping animation
    private DateTime _nextDanceMoveAt;
    private readonly DanceChoreographer _choreographer;
    private SpeechBubble? _bubble;
    private bool _napping;                  // napping through your focus session
    private bool _hiddenWithLeader;         // Riko hid for a fullscreen app, so did we
    private DateTime _celebrateUntil;
    private DateTime _nextChaseAt, _nextMomentAt, _nextCursorVisitAt, _shyHopAllowedAt;
    private int _ticks;

    private PixelPoint? _from;              // comes out of the app window here, instead of the edge of the screen

    /// <summary>The friend has flown off-screen, back to its branch.</summary>
    public event Action? FlewAway;

    public FriendWindow(BirdWindow leader, FlockFriend friend, Action<FlockMoment> counted, PixelPoint? from = null)
    {
        _from = from;
        InitializeComponent();
        _leader = leader;
        _friend = friend;
        _counted = counted;
        _timing = new FlockTiming(_rng);
        _choreographer = new DanceChoreographer(_rng);
        _body = new BirdAnimator(Sprite, Anim, LayoutSprite, () => { if (_state == State.Perched) PlayResting(); }, _rng);
        _player = _body.Player;

        DateTime now = DateTime.UtcNow;
        _nextChaseAt = now + _timing.NextChase();
        _nextMomentAt = now + TimeSpan.FromSeconds(_rng.Next(40, 120));   // a first hello soon after arriving
        _nextCursorVisitAt = now + _timing.NextCursorVisit();

        _behaviorTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = BehaviorTick };
        _behaviorTimer.Tick += (_, _) => OnBehaviorTick();
        _motionTimer.Tick += (_, _) => OnMotionTick();

        Sprite.MouseLeftButtonDown += OnGrab;
        Sprite.MouseLeftButtonUp += (_, _) => Release();
        Sprite.LostMouseCapture += (_, _) => Release();

        _leader.Landed += OnLeaderLanded;
        _leader.Grabbed += OnLeaderGrabbed;
        _leader.MischiefDone += OnLeaderMischiefDone;
        _leader.QuoteSaid += OnLeaderQuote;
        _leader.PerchMoved += OnLeaderPerchMoved;
        SpecialDay.Changed += ChangeHat;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            WindowTools.MakeQuietOverlay(_hwnd);
            DesktopSensors.OwnWindows.Add(_hwnd);
            UpdateScale(WindowTools.Dpi(_hwnd));
        };
        Loaded += (_, _) =>
        {
            FlyIn();
            _behaviorTimer.Start();
        };
        Closed += (_, _) =>
        {
            _behaviorTimer.Stop();
            _motionTimer.Stop();
            _leader.Landed -= OnLeaderLanded;
            _leader.Grabbed -= OnLeaderGrabbed;
            _leader.MischiefDone -= OnLeaderMischiefDone;
            _leader.QuoteSaid -= OnLeaderQuote;
            _leader.PerchMoved -= OnLeaderPerchMoved;
            SpecialDay.Changed -= ChangeHat;
            PetSensor.Reset();
            _body.Stop();                       // or its timer would keep running after goodbye
            _bubble?.Close();
            DesktopSensors.OwnWindows.Remove(_hwnd);
        };
    }

    private string Anim(string name)
    {
        return SpecialDay.Dress("friend_" + name, _leader.IsNight);
    }

    private void ChangeHat()
    {
        if (_state == State.Perched && !_player.IsPlayingOnce) PlayResting();
    }

    // ------------------------------------------------------------------ arriving and leaving

    /// <summary>Flies in from the right edge of the screen (or out of the app window) and lands next to Riko.</summary>
    private void FlyIn()
    {
        PixelRect work = DesktopSensors.WorkArea();
        MoveTo(_from ?? new PixelPoint(work.Right + 30 * _scale, Math.Max(work.Top + 40 * _scale, _leader.Anchor.Y - 80 * _scale)));
        _from = null;
        StartFlight(SpotBesideLeader(), beside: true);
    }

    /// <summary>"Send back to the branch": flies off the right edge of the screen, then raises <see cref="FlewAway"/>.</summary>
    public void FlyAway()
    {
        if (_state == State.Dragging) Release();
        PixelRect work = DesktopSensors.WorkArea();
        var exit = new PerchTarget(0, work.Right + 40 * _scale, Math.Max(work.Top, _anchor.Y - 120 * _scale));
        _followAt = null;
        StartFlight(exit, beside: false);
        _onArrive = () =>
        {
            _behaviorTimer.Stop();
            Hide();
            FlewAway?.Invoke();
        };
    }

    // ------------------------------------------------------------------ drawing and moving

    private void UpdateScale(int dpi)
    {
        _dipsPerPixel = 96.0 / dpi;
        _scale = Math.Clamp((int)Math.Round(3 * dpi / 96.0), 2, 8);
        _sizedForScale = 0;   // the next move sets the size again
        Width = CanvasUnitsW * _scale * _dipsPerPixel;
        Height = CanvasUnitsH * _scale * _dipsPerPixel;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateScale((int)Math.Round(newDpi.PixelsPerInchX));
        MoveTo(_anchor);
        LayoutSprite();
    }

    private int EdgeMargin => 12 * _scale;
    private int Headroom => 24 * _scale;

    private void LayoutSprite()
    {
        if (_player.CurrentName is null) return;
        AnimationInfo info = _player.Current;
        double unit = _scale * _dipsPerPixel;
        int anchorX = _body.FacingRight ? info.FrameWidth - info.AnchorX : info.AnchorX;
        Sprite.Width = info.FrameWidth * unit;
        Sprite.Height = info.FrameHeight * unit;
        System.Windows.Controls.Canvas.SetLeft(Sprite, (AnchorUnitsX - anchorX) * unit);
        System.Windows.Controls.Canvas.SetTop(Sprite, (AnchorUnitsY - info.AnchorY) * unit);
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

    private void PlayOnce(string name) => _body.PlayOnce(name);

    private void PlayResting() => Play(Anim(RestingAnimation()));

    private string RestingAnimation()
    {
        if (_worried) return "land";                                 // flapping in place, worried
        if (_petting)
        {
            double seconds = (DateTime.UtcNow - _pettingSince).TotalSeconds;
            return seconds < 1.5 ? "pet" : seconds < 4 ? "pet2" : "pet3";
        }
        if (_napping || _leader.IsAsleep || DateTime.UtcNow < _dozeUntil) return "sleep";
        if (DateTime.UtcNow < _celebrateUntil || _leader.IsDancing) return "dance";
        if (_friend.Mood.IsExhausted) return "tired";
        return _body.IdleAnimation;
    }

    private DateTime _dozeUntil;            // sleepy: a little nap in the middle of things

    private bool IsFree => _state == State.Perched && DateTime.UtcNow >= _dozeUntil && !_player.IsPlayingOnce && !_worried && !_napping && !_petting &&
                           !_leader.IsAsleep && !_leader.IsDancing && !_hiddenWithLeader;

    // ------------------------------------------------------------------ where to sit

    /// <summary>A spot right next to Riko on Riko's perch, on the side with room.</summary>
    private PerchTarget SpotBesideLeader() => SpotBeside(new PerchTarget(_leader.PerchWindow, _leader.Anchor.X, _leader.Anchor.Y));

    private PerchTarget SpotBeside(PerchTarget riko)
    {
        PixelPoint l = riko.Point;
        PixelRect work = DesktopSensors.WorkArea();
        int lo = work.Left + EdgeMargin, hi = work.Right - EdgeMargin;
        if (riko.Window != 0 &&
            DesktopSensors.TryGetTopEdge(riko.Window, _hwnd, work, EdgeMargin * 2, Headroom, out var edge))
        {
            lo = Math.Max(lo, edge.Left + EdgeMargin / 2);      // never half off the screen
            hi = Math.Min(hi, edge.Right - EdgeMargin / 2);
        }
        int gap = BesideUnits * _scale;
        int x = l.X + _side * gap;
        if (x < lo || x > hi)
        {
            _side = -_side;   // no room on that side
            x = l.X + _side * gap;
        }
        x = Math.Clamp(x, lo, Math.Max(lo, hi));
        return new PerchTarget(riko.Window, x, l.Y);
    }

    // ------------------------------------------------------------------ flying

    private double _leavesAt;               // seconds on the flight clock when the feet leave the perch

    /// <param name="fell">The window under its feet is gone: no time to crouch and jump.</param>
    private void StartFlight(PerchTarget target, bool beside, bool fell = false)
    {
        bool fromPerch = _state is (State.Perched or State.Walking) && !fell;
        _bubble?.FadeAway();
        bool wasFlying = _state == State.Flying && _flight is not null;
        _freeFlight = null;
        _chase = null;
        _onArrive = null;
        _state = State.Flying;
        _beside = false;
        _flightGoesBeside = beside;
        _flightTarget = target;
        double speed = FlightSpeedUnitsPerSecond * _scale * (_leader.IsNight ? NightSpeed : 1);
        _flight = new FlightPath(_anchor, target.Point, speed);
        // From a perch: look, crouch, jump. Already in the air: just fly on.
        if (fromPerch) _leavesAt = _body.TakeOff(_flight.GoesRight);
        else
        {
            _leavesAt = 0;
            if (!wasFlying) _body.Fly(_flight.GoesRight);
            else _body.TurnInAir(_flight.GoesRight);
        }
        _flightClock.Restart();
        _nextRetargetCheck = TimeSpan.FromMilliseconds(250);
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

        if (_flightGoesBeside && _leader.IsPerched)
        {
            _beside = true;
            _visitingCursor = false;
            _followAt = null;
            _offset = new PixelPoint(_anchor.X - _leader.Anchor.X, _anchor.Y - _leader.Anchor.Y);
            _side = _offset.X >= 0 ? 1 : -1;
            Face(_leader.Anchor.X > _anchor.X);                      // say hi to Riko
        }
        else if (_visitingCursor)
        {
            _followAt = DateTime.UtcNow.AddSeconds(_rng.Next(10, 21)); // a short visit, then back to Riko
        }
        RikoSounds.Play(RikoSound.LandingChirp, RikoSounds.FriendPitch);
        PlayOnce("touchdown");
    }

    private void OnMotionTick()
    {
        if (_state == State.Dragging)
        {
            PixelPoint cursor = DesktopSensors.CursorPosition();
            if (_grabPending)
            {
                bool moved = Math.Abs(cursor.X - _pressAt.X) > 5 || Math.Abs(cursor.Y - _pressAt.Y) > 5;
                if (!moved && _flightClock.Elapsed < TimeSpan.FromMilliseconds(350)) return;
                CommitGrab();
            }
            MoveTo(new PixelPoint(cursor.X - _grabOffset.X, cursor.Y - _grabOffset.Y));
            RecordDrag(cursor);
            var (vx, vy) = ThrowVelocity();
            _body.Held(vx, vy, _scale);
            return;
        }

        double t = _flightClock.Elapsed.TotalSeconds;
        if (_state == State.Flying && _flight is not null)
        {
            t -= _leavesAt;
            if (t < 0) return;               // still crouching
        }

        if (_state == State.Walking && _walk is not null)
        {
            MoveTo(_walk.PositionAt(t));
            if (_walk.IsFinished(t))
            {
                MoveTo(_walk.End);
                _walk = null;
                _motionTimer.Stop();
                _state = State.Perched;
                Face(_leader.Anchor.X > _anchor.X);
                PlayResting();
            }
            return;
        }

        if (_state == State.Chasing && _chase is not null)
        {
            MoveTo(_chase.PositionAt(t));
            int direction = _chase.HorizontalDirectionAt(t);
            if (direction != 0) _body.TurnInAir(direction > 0);
            _body.InAir(t, _anchor.Y, _scale);
            if (_chase.IsLanding(t)) Play(Anim("land"));
            if (_chase.IsFinished(t))
            {
                _chase = null;
                _motionTimer.Stop();
                _state = State.Perched;
                _beside = true;
                Face(_leader.Anchor.X > _anchor.X);
                PlayOnce("touchdown");
            }
            return;
        }

        if (_state != State.Flying) return;

        if (_freeFlight is not null)
        {
            TimeSpan now = _flightClock.Elapsed;
            _freeFlight.Step((now - _lastMotionTime).TotalSeconds);
            _lastMotionTime = now;
            if (_freeFlight.IsHeadingHome && !_perchRechosen)
            {
                // Look for the perch below on a background thread, so the flight never stutters.
                _perchRechosen = true;
                PixelRect work = DesktopSensors.WorkArea();
                IntPtr self = _hwnd;
                int minWidth = EdgeMargin * 2, headroom = Headroom;
                _edgeScan = _leader.TaskbarOnly ? Task.FromResult<IReadOnlyList<PerchEdge>>(Array.Empty<PerchEdge>()) : Task.Run(() => DesktopSensors.FindWindowEdges(self, work, minWidth, headroom));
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
            if (Math.Abs(_freeFlight.VelocityX) > 10 * _scale) _body.TurnInAir(_freeFlight.VelocityX > 0);
            if (_freeFlight.IsFinished) Land();
            return;
        }

        if (_flight is not null)
        {
            // Riko may have moved while we were on the way: aim at its new side.
            if (_flightGoesBeside && _leader.IsPerched && _flightClock.Elapsed >= _nextRetargetCheck &&
                t < _flight.DurationSeconds - 0.4)
            {
                _nextRetargetCheck = _flightClock.Elapsed + TimeSpan.FromMilliseconds(250);
                PerchTarget now = SpotBesideLeader();
                if (Math.Abs(now.X - _flightTarget.X) > 6 * _scale || now.Y != _flightTarget.Y)
                {
                    StartFlight(now, beside: true);
                    return;
                }
            }
            MoveTo(_flight.PositionAt(t));
            _body.InAir(t, _anchor.Y, _scale);
            if (_onArrive is null && _flight.DurationSeconds - t < 0.35) Play(Anim("land"));
            if (_flight.IsFinished(t))
            {
                if (_onArrive is { } arrive)
                {
                    _motionTimer.Stop();
                    _flight = null;
                    _onArrive = null;
                    arrive();
                    return;
                }
                Land();
            }
        }
    }

    // ------------------------------------------------------------------ grab and throw (same as Riko)

    private void OnGrab(object sender, MouseButtonEventArgs e)
    {
        if (_hiddenWithLeader || _onArrive is not null) return;   // not while leaving
        _motionTimer.Stop();
        _flight = null;
        _freeFlight = null;
        _chase = null;
        _walk = null;
        _followAt = null;
        _petting = false;
        PetSensor.Reset();
        // Sitting or walking: maybe just a click (it stays "beside Riko" unless it turns into a real pick-up).
        _grabPending = _state is State.Perched or State.Walking;
        _state = State.Dragging;

        PixelPoint cursor = DesktopSensors.CursorPosition();
        _grabOffset = new PixelPoint(cursor.X - _anchor.X, cursor.Y - _anchor.Y);
        _pressAt = cursor;
        if (!_grabPending) CommitGrab();
        _flightClock.Restart();
        _dragTrail.Clear();
        RecordDrag(cursor);
        Sprite.CaptureMouse();
        _motionTimer.Start();
        e.Handled = true;
    }

    private void CommitGrab()
    {
        _grabPending = false;
        _beside = false;
        _body.StartHeld();
        _friend.Mood.Played();
            _leader.PlayedWith();
    }

    private void Release()
    {
        if (_state != State.Dragging) return;
        if (_grabPending)
        {
            // Just a click: a happy giggle and a chirp, and it stays where it is.
            _grabPending = false;
            _state = State.Perched;
            Sprite.ReleaseMouseCapture();
            _motionTimer.Stop();
            MoveTo(_anchor);
            _friend.Mood.Played();
            _leader.PlayedWith();
            RikoSounds.Play(RikoSound.HappyTrill, RikoSounds.FriendPitch);
            if (_asleep) PlayOnce("startled");
            else _body.ReactToClick();
            return;
        }
        _state = State.Flying;              // set first: ReleaseMouseCapture raises LostMouseCapture
        Sprite.ReleaseMouseCapture();

        RecordDrag(DesktopSensors.CursorPosition());
        var (vx, vy) = ThrowVelocity();
        PixelRect work = DesktopSensors.WorkArea();
        var edges = _leader.PerchEdges(work);
        var screen = new PixelRect(work.Left + EdgeMargin, work.Top + Headroom,
                                   Math.Max(work.Left + EdgeMargin, work.Right - EdgeMargin), work.Bottom);
        PixelPoint aim = FreeFlight.PredictCoastEnd(_anchor, vx, vy, _scale, screen);
        PerchTarget perch = PerchPlanner.DropBelow(aim, edges, work, EdgeMargin);

        int top = work.Top + Headroom;
        var bounds = new PixelRect(work.Left + EdgeMargin, top,
                                   Math.Max(work.Left + EdgeMargin, work.Right - EdgeMargin),
                                   Math.Max(top + 40 * _scale, perch.Y - 8 * _scale));
        _flight = null;
        _flightGoesBeside = false;
        _visitingCursor = false;
        _flightTarget = perch;
        _freeFlight = new FreeFlight(_anchor, perch, bounds, _scale, _rng, null, vx, vy);
        _body.LetGo();
        _flightClock.Restart();
        _lastMotionTime = TimeSpan.Zero;
        _perchRechosen = false;
        _edgeScan = null;   // forget a search from an earlier flight
        _motionTimer.Start();
    }

    private void RecordDrag(PixelPoint cursor)
    {
        TimeSpan now = _flightClock.Elapsed;
        _dragTrail.Add((now, cursor));
        _dragTrail.RemoveAll(s => now - s.Time > TimeSpan.FromMilliseconds(150));
    }

    private (double Vx, double Vy) ThrowVelocity()
    {
        if (_dragTrail.Count < 2) return (0, 0);
        var latest = _dragTrail[^1];
        var oldest = _dragTrail[0];
        foreach (var sample in _dragTrail)
            if (latest.Time - sample.Time <= TimeSpan.FromMilliseconds(100)) { oldest = sample; break; }
        double seconds = (latest.Time - oldest.Time).TotalSeconds;
        if (seconds < 0.01) return (0, 0);
        return ((latest.Point.X - oldest.Point.X) / seconds, (latest.Point.Y - oldest.Point.Y) / seconds);
    }

    // ------------------------------------------------------------------ reacting to Riko

    private void OnLeaderLanded()
    {
        if (_state == State.Dragging || _onArrive is not null) return;
        _beside = false;
        _followAt = DateTime.UtcNow + _timing.FollowDelay(_friend.Personality);
    }

    // ------------------------------------------------------------------ petting (by personality)

    private PetSensor PetSensor => _petSensor ??= CreatePetSensor();

    private PetSensor CreatePetSensor()
    {
        // Shy: only lets you for a moment. Clingy: loves it, could go on for ages.
        TimeSpan enough = _friend.Personality == Personality.Shy ? TimeSpan.FromSeconds(2.5) : TimeSpan.FromSeconds(25);
        var sensor = new PetSensor(PettableBody, minStroke: 3 * _scale, tooMuchAfter: enough);
        sensor.Started += () =>
        {
            _petting = true;
            _pettingSince = DateTime.UtcNow;
            Face(DesktopSensors.CursorPosition().X > _anchor.X);
            PlayResting();
        };
        sensor.Stopped += () =>
        {
            if (!_petting) return;
            _petting = false;
            _friend.Mood.Petted(DateTime.Now);
            if (_state == State.Perched) PlayResting();
        };
        sensor.TooMuch += () =>
        {
            _petting = false;
            _friend.Mood.Petted(DateTime.Now);
            if (_friend.Personality == Personality.Shy && _beside && _leader.IsPerched)
            {
                // Too shy for more: scoots to Riko's other side.
                _side = -_side;
                _shyHopAllowedAt = DateTime.UtcNow.AddSeconds(20);
                StartFlight(SpotBesideLeader(), beside: true);
            }
            else if (_state == State.Perched)
            {
                PlayResting();   // clingy: happily done
            }
        };
        return sensor;
    }

    private PixelRect? PettableBody()
    {
        if (_state != State.Perched || _hiddenWithLeader || _napping || _leader.IsAsleep) return null;
        return new PixelRect(_anchor.X - 8 * _scale, _anchor.Y - 20 * _scale, _anchor.X + 8 * _scale, _anchor.Y);
    }

    /// <summary>Just sitting there: no talking in the middle of an act, a dance or a flight.</summary>
    private bool CanTalk => _state == State.Perched && !_hiddenWithLeader && !_napping && !_worried && !_petting &&
                            !_leader.IsAsleep && !_leader.IsDancing && !_player.IsPlayingOnce && DateTime.UtcNow >= _celebrateUntil;

    /// <summary>Now and then, after Riko shares a thought, the friend chimes in.</summary>
    private void OnLeaderQuote(string quote)
    {
        if (_rng.NextDouble() > 0.15 || _state != State.Perched || _napping || _hiddenWithLeader) return;
        string reply = Quotes.FriendReplies[_rng.Next(Quotes.FriendReplies.Length)];
        var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        later.Tick += (_, _) =>
        {
            later.Stop();
            if (!CanTalk) return;                    // busy with something: the moment has passed
            Face(_leader.Anchor.X > _anchor.X);
            _bubble?.FadeAway();
            var bubble = new SpeechBubble(reply, new PixelPoint(_anchor.X, _anchor.Y - 27 * _scale), 2.5, small: true);
            bubble.Closed += (_, _) => { if (_bubble == bubble) _bubble = null; };
            _bubble = bubble;
            bubble.Show();
        };
        later.Start();
    }

    /// <summary>Riko just pulled off a trick: the friend giggles along (a moment after Riko).</summary>
    private void OnLeaderMischiefDone()
    {
        if (_state != State.Perched || _napping || _worried || _hiddenWithLeader) return;
        Face(_leader.Anchor.X > _anchor.X);
        PlayOnce("giggle");
        var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        later.Tick += (_, _) =>
        {
            later.Stop();
            if (!_hiddenWithLeader) RikoSounds.Play(RikoSound.Giggle, RikoSounds.FriendPitch);
        };
        later.Start();
    }

    private void OnLeaderGrabbed()
    {
        if (_state != State.Perched) return;
        _worried = true;
        Face(_leader.Anchor.X > _anchor.X);
        PlayResting();
    }

    // ------------------------------------------------------------------ behavior (4 times a second)

    private void OnBehaviorTick()
    {
        _ticks++;
        if (SyncHidden()) return;
        if (_bubble is not null && !CanTalk) _bubble.FadeAway();
        if (_ticks % 4 == 0)
        {
            UpdateMood();
            WindowTools.StayOnTop(_hwnd);
        }
        if (_state != State.Perched) return;

        // Riko being carried: flap worriedly until it's let go.
        if (_worried && !_leader.IsBeingCarried)
        {
            _worried = false;
            PlayResting();
        }
        if (_worried) return;

        PetSensor.Check();
        if (_petting) return;                     // enjoying it (or about to run away, if shy)

        // Riko is up to mischief: watch it closely.
        if (_leader.IsUpToMischief && !_player.IsPlayingOnce && Math.Abs(_leader.Anchor.X - _anchor.X) > 6 * _scale)
            _body.TurnTo(_leader.Anchor.X > _anchor.X);

        StickToRiko();
        if (_state != State.Perched) return;
        if (FollowWhenDue()) return;
        if (NapThroughFocus()) return;
        FallAsleepOrWake();

        if (!_player.IsPlayingOnce && _player.CurrentName != Anim(RestingAnimation())) PlayResting();
        if (!_leader.IsAsleep && (_leader.IsDancing || DateTime.UtcNow < _celebrateUntil)) { DanceAlong(); return; }
        if (!IsFree) return;

        if (_friend.Personality == Personality.Shy && ShyHop()) return;
        if (_friend.Personality == Personality.Clingy && VisitCursor()) return;
        if (TryMoment()) return;
        if (TryChase()) return;

        _body.LookAt(DesktopSensors.CursorPosition(), _anchor, _scale);      // sometimes, after a click
        if (_friend.Personality == Personality.Sleepy && _bubble is null && !_player.IsPlayingOnce && _rng.Next(500) == 0)
        {
            _dozeUntil = DateTime.UtcNow.AddSeconds(12 + _rng.Next(20));
            PlayOnce("fall_asleep");
            return;
        }
        // Little acts. Shy ones hide behind a wing, sleepy ones yawn, clingy ones ask for attention or cuddle up to Riko.
        string own = _friend.Personality switch
        {
            Personality.Shy => "shy_hide",
            Personality.Sleepy => "yawn",
            Personality.Calm => "preen_self",
            _ => _rng.Next(2) == 0 ? "beg" : "cuddle",
        };
        if (own == "cuddle" && (!_beside || _body.FacingRight != _leader.Anchor.X > _anchor.X)) own = "beg";
        if (_bubble is null) _body.TryIdleAct(_leader.Pace, _friend.Mood.IsBored, own, own);
    }

    /// <summary>Its own dance, with its own moves (not a copy of Riko's).</summary>
    private void DanceAlong()
    {
        if (_player.IsPlayingOnce || DateTime.UtcNow < _nextDanceMoveAt) return;
        DanceMove move = _choreographer.Next();
        _nextDanceMoveAt = DateTime.UtcNow.AddSeconds(move.Seconds);
        if (DanceChoreographer.Animation(move.Kind) is { } picture) PlayOnce(picture);
    }

    /// <summary>Slow blinks and a yawn before sleeping; one eye, a stretch and a shake when it wakes.</summary>
    private void FallAsleepOrWake()
    {
        bool sleeps = _leader.IsAsleep;
        if (sleeps == _asleep || _player.IsPlayingOnce) return;
        _asleep = sleeps;
        PlayOnce(sleeps ? "fall_asleep" : "wake");
    }

    /// <summary>Hides with Riko during games and fullscreen apps, and does nothing then. True while hidden.</summary>
    private bool SyncHidden()
    {
        if (_leader.IsHidden && !_hiddenWithLeader && _state != State.Dragging)
        {
            _hiddenWithLeader = true;
            _motionTimer.Stop();
            if (_state is State.Flying or State.Chasing or State.Walking)
            {
                // Finish the trip instantly: back next to Riko.
                _flight = null;
                _freeFlight = null;
                _chase = null;
                _walk = null;
                _state = State.Perched;
                if (_onArrive is { } arrive) { _onArrive = null; arrive(); return true; }
                MoveTo(SpotBesideLeader().Point);
                _beside = true;
                _offset = new PixelPoint(_anchor.X - _leader.Anchor.X, 0);
            }
            PetSensor.Reset();
            _bubble?.FadeAway();
            _body.Stop();
            Hide();
            WindowTools.StepBack(_hwnd);
        }
        else if (!_leader.IsHidden && _hiddenWithLeader && _leader.IsPerched)
        {
            _hiddenWithLeader = false;
            Show();
            WindowTools.StayOnTop(_hwnd);
            _player.Resume();
            if (_leader.LastQuietWasGame)
            {
                // The game closed and Riko has landed again: fly back in next to it.
                _beside = false;
                FlyIn();
            }
            else
            {
                MoveTo(_anchor);   // a fullscreen video ended: just reappear
            }
        }
        return _hiddenWithLeader;
    }

    private void UpdateMood()
    {
        MoodActivity doing =
            _napping || DateTime.UtcNow < _dozeUntil || _leader.IsAsleep ? MoodActivity.Sleeping :
            _leader.IsDancing || DateTime.UtcNow < _celebrateUntil ? MoodActivity.Dancing :
            MoodActivity.Awake;
        _friend.Mood.Update(TimeSpan.FromSeconds(1), doing);
        _friend.Mood.LastUpdate = DateTime.Now;
    }

    /// <summary>Riko's window is being moved: ride along in the same frame, so the two stay side by side.</summary>
    private void OnLeaderPerchMoved(PixelPoint delta)
    {
        if (!_beside || _state != State.Perched) return;
        MoveTo(new PixelPoint(_leader.Anchor.X + _offset.X, _leader.Anchor.Y + _offset.Y));
        _bubble?.MoveBy(delta);
    }

    private int _coverCheckTicks;

    /// <summary>While sitting next to Riko, move along when Riko's window moves (or Riko hops).</summary>
    private void StickToRiko()
    {
        if (_perchWindow != 0 && !DesktopSensors.TryGetPerchFrame(_perchWindow, out _))
        {
            // The window under its feet closed: off it goes, to where Riko is (or is going).
            PerchTarget riko = _leader.Destination;
            if (riko.Window != _perchWindow) StartFlight(SpotBeside(riko), beside: true, fell: true);
            else if (!_leader.IsPerched) StartFlight(PerchPlanner.OnTaskbar(_anchor.X, DesktopSensors.WorkArea(), EdgeMargin), beside: false, fell: true);
            return;                                       // (Riko sits there too: he notices in a blink, then it follows)
        }
        if (!_beside)
        {
            // Sitting somewhere else: if that window got covered, go back to Riko soon.
            // (looked at every 2 seconds)
            if (_perchWindow != 0 && _followAt is null && ++_coverCheckTicks % 8 == 0 &&
                !DesktopSensors.TryGetTopEdge(_perchWindow, _hwnd, DesktopSensors.WorkArea(), EdgeMargin * 2, Headroom, out _))
                _followAt = DateTime.UtcNow;
            if (_followAt is null && _leader.IsPerched) _followAt = DateTime.UtcNow + _timing.FollowDelay(_friend.Personality);
            return;
        }
        if (!_leader.IsPerched) return;   // Riko is flying or being carried: wait for it to land

        var want = new PixelPoint(_leader.Anchor.X + _offset.X, _leader.Anchor.Y + _offset.Y);
        PixelRect work = DesktopSensors.WorkArea();
        if ((want.X < work.Left + EdgeMargin || want.X > work.Right - EdgeMargin) && !_player.IsPlayingOnce)
        {
            StartFlight(SpotBesideLeader(), beside: true);      // Riko came close to the edge of the screen: hop to its other side
            return;
        }
        if (want == _anchor) return;
        int far = 60 * _scale;
        if (Math.Abs(want.X - _anchor.X) > far || Math.Abs(want.Y - _anchor.Y) > far)
        {
            _beside = false;              // Riko ended up far away (without a landing): follow it
            _followAt = DateTime.UtcNow + _timing.FollowDelay(_friend.Personality);
            return;
        }
        // Riko walked along the perch: waddle after it. Anything else (a moving window): just stay with it.
        if (want.Y == _anchor.Y && Math.Abs(want.X - _anchor.X) > 3 * _scale && !_player.IsPlayingOnce)
        {
            int dx = want.X - _anchor.X;
            _walk = DanceMotion.Hop(_anchor, dx, 0, Math.Abs(dx) / (12.5 * _scale));
            _state = State.Walking;
            Face(dx > 0);
            Play(Anim("walk"));
            _flightClock.Restart();
            _motionTimer.Start();
            return;
        }
        MoveTo(want);
    }

    /// <summary>Flies back to Riko when it's time. True if it took off.</summary>
    private bool FollowWhenDue()
    {
        if (_followAt is not { } at || DateTime.UtcNow < at || !_leader.IsPerched) return false;
        _followAt = null;
        StartFlight(SpotBesideLeader(), beside: true);
        return true;
    }

    /// <summary>Naps next to Riko's laptop while you focus, then celebrates when it ends. True while napping.</summary>
    private bool NapThroughFocus()
    {
        if (_leader.IsFocusing)
        {
            if (!_napping)
            {
                _napping = true;
                _counted(FlockMoment.FocusNap);
                _asleep = true;
                PlayOnce("fall_asleep");
            }
            return true;
        }
        if (_napping)
        {
            _napping = false;
            _asleep = false;
            _celebrateUntil = DateTime.UtcNow.AddSeconds(3.5);   // wakes up and dances for the break
            _friend.Mood.Socialized();
            PlayResting();
        }
        return false;
    }

    /// <summary>Shy: when the cursor comes close, hop to Riko's other side. True if it hopped.</summary>
    private bool ShyHop()
    {
        if (!_beside || DateTime.UtcNow < _shyHopAllowedAt || !_leader.IsPerched) return false;
        PixelPoint cursor = DesktopSensors.CursorPosition();
        if (PettableBody() is { } body && body.Contains(cursor)) return false;   // you caught it: it may let you pet, briefly
        int near = 45 * _scale;
        if (Math.Abs(cursor.X - _anchor.X) > near || Math.Abs(cursor.Y - (_anchor.Y - 10 * _scale)) > near) return false;
        // Only hide if Riko is between us and the cursor afterwards: go to the side away from the cursor.
        int awaySide = cursor.X > _leader.Anchor.X ? -1 : 1;
        if (awaySide == _side)
        {
            // Already behind Riko: hide behind a wing and peek instead.
            _shyHopAllowedAt = DateTime.UtcNow.AddSeconds(12);
            if (!_player.IsPlayingOnce) PlayOnce("shy_hide");
            return true;
        }
        _side = awaySide;
        _shyHopAllowedAt = DateTime.UtcNow.AddSeconds(20);
        StartFlight(SpotBesideLeader(), beside: true);
        return true;
    }

    /// <summary>Clingy: now and then, a short visit to wherever your cursor is. True if it took off.</summary>
    private bool VisitCursor()
    {
        if (!_beside || DateTime.UtcNow < _nextCursorVisitAt) return false;
        _nextCursorVisitAt = DateTime.UtcNow + _timing.NextCursorVisit();
        if (_rng.NextDouble() > 0.4) return false;

        PixelRect work = DesktopSensors.WorkArea();
        PixelPoint cursor = DesktopSensors.CursorPosition();
        if (Math.Abs(cursor.X - _anchor.X) < 80 * _scale && Math.Abs(cursor.Y - _anchor.Y) < 80 * _scale) return false;
        var edges = _leader.PerchEdges(work);
        int side = cursor.X > (work.Left + work.Right) / 2 ? -1 : 1;
        PerchTarget perch = PerchPlanner.DropBelow(new PixelPoint(cursor.X + side * 30 * _scale, cursor.Y), edges, work, EdgeMargin);
        _visitingCursor = true;
        StartFlight(perch, beside: false);
        return true;
    }

    /// <summary>Preening or a head bump, if both birds are free. True if it started.</summary>
    private bool TryMoment()
    {
        if (!_beside || DateTime.UtcNow < _nextMomentAt) return false;
        _nextMomentAt = DateTime.UtcNow + _timing.NextMoment() * (_leader.Pace == Pace.Playful ? 1 : 1.7);
        if (!_leader.IsFree) return false;

        FlockMoment moment = _timing.PickMoment();
        string anim = moment == FlockMoment.Preen ? "preen" : "bump";
        bool rikoFacesRight = _anchor.X > _leader.Anchor.X;
        if (!_leader.TryPlayMoment(anim, rikoFacesRight)) return false;

        Face(!rikoFacesRight);
        PlayOnce(anim);
        _friend.Mood.Socialized();
        _counted(moment);
        return true;
    }

    /// <summary>A chase around the screen, if both are free and there is room above. True if it started.</summary>
    private bool TryChase()
    {
        if (!_beside || DateTime.UtcNow < _nextChaseAt) return false;
        _nextChaseAt = DateTime.UtcNow + _timing.NextChase() * (_leader.Pace == Pace.Playful ? 1 : 1.7);
        if (!_leader.IsFree) return false;

        PixelRect work = DesktopSensors.WorkArea();
        int lowestTop = Math.Min(_anchor.Y, _leader.Anchor.Y);
        double ry = Math.Min(45 * _scale, (lowestTop - work.Top - Headroom) / 1.25);
        if (ry < 15 * _scale) return false;                          // no room above
        double rx = 70 * _scale;
        int direction = _rng.Next(2) == 0 ? -1 : 1;
        double seconds = 4.5 + _rng.NextDouble() * 1.5;

        // Either bird can be the one in front.
        bool friendLeads = _rng.Next(2) == 0;
        var (front, back) = friendLeads
            ? ChasePath.Pair(_anchor, _leader.Anchor, rx, ry, direction, seconds)
            : ChasePath.Pair(_leader.Anchor, _anchor, rx, ry, direction, seconds);
        ChasePath mine = friendLeads ? front : back;
        ChasePath rikos = friendLeads ? back : front;
        if (!_leader.TryStartChase(rikos)) return false;

        _chase = mine;
        _beside = false;   // StickToRiko waits until both have landed
        _state = State.Chasing;
        Play(Anim("fly"));
        _flightClock.Restart();
        _motionTimer.Start();
        _friend.Mood.Socialized();
        _counted(FlockMoment.Chase);
        return true;
    }
}
