using System;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Riko's mischief: carrying the cursor off in its claws, peekaboo from the screen edge,
/// staring at you with big eyes, and tapping on the inside of your screen.
/// </summary>
public partial class BirdWindow
{
    private enum TrickPhase { Hesitate, FlyIn, Hold, Tug, Hidden, PeekIn, Peeking, PeekOut }

    /// <summary>One trick in progress (cursor theft or peekaboo).</summary>
    private sealed class Trick
    {
        public MischiefKind Kind;
        public TrickPhase Phase;
        public double PhaseStart;              // seconds on the flight clock
        public double PhaseSeconds;
        public FlightPath? Path;               // flying to the cursor or the screen edge
        // cursor theft
        public PixelPoint CursorStart;
        public PixelPoint Placed;              // where Riko last put the cursor
        public CursorCarry Carry;
        public double[] Looks = Array.Empty<double>();   // hesitation: when Riko turns its head
        public int NextLook;
        public double DecideAt;                // hesitation ends: off it goes
        // peekaboo
        public PixelPoint HiddenAt, PeekAt;
        public int Peeks;
        public int Edge;                       // +1 right edge, -1 left edge
    }

    private MischiefPlanner? _mischiefPlanner;
    private readonly AwayThief _thief = new(new Random());
    private Trick? _trick;
    private DateTime _stareUntil;
    private bool _giggleOnLanding;

    /// <summary>A cursor theft or a peekaboo just ended (the friend giggles).</summary>
    public event Action? MischiefDone;

    /// <summary>Riko is away stealing the cursor or playing peekaboo.</summary>
    public bool IsUpToMischief => _trick is not null;

    private bool IsStaring => DateTime.UtcNow < _stareUntil;

    /// <summary>Starts a trick when one is due. True if something started.</summary>
    private bool TryMischief()
    {
        if (_player.IsPlayingOnce || _trick is not null) return false;
        _mischiefPlanner ??= new MischiefPlanner(new Random(), DateTime.Now);
        DateTime now = DateTime.Now;
        bool bored = Mood?.IsBored == true;

        // Every time you step away for 15 seconds (then only now and then while you stay away).
        // Only when your desktop is in front: never while a game or any other app has focus.
        if (_settings.CursorThief && MayMoveCursor() && _thief.ShouldSteal(now, DesktopSensors.IdleTime()))
        {
            StartCursorTheft();
            return true;
        }

        if (!_settings.Playful) return false;

        if (_mischiefPlanner.IsDue(MischiefKind.Stare, now, bored, Pace == Pace.Playful))
        {
            _mischiefPlanner.Done(MischiefKind.Stare, now);
            if (bored && _rng.Next(2) == 0)
            {
                StartBoredVisit();          // fly over and stare from up close
                return true;
            }
            _stareUntil = DateTime.UtcNow.AddSeconds(5 + _rng.NextDouble() * 4);
            _body.TurnTo(DesktopSensors.CursorPosition().X > _anchor.X);
            RefreshMood();
            return true;
        }
        if (_mischiefPlanner.IsDue(MischiefKind.Tap, now, bored, Pace == Pace.Playful))
        {
            _mischiefPlanner.Done(MischiefKind.Tap, now);
            Face(_rng.Next(2) == 0);
            _body.PlayOnce("tap");   // silent
            return true;
        }
        if (_mischiefPlanner.IsDue(MischiefKind.Peekaboo, now, bored, Pace == Pace.Playful))
        {
            _mischiefPlanner.Done(MischiefKind.Peekaboo, now);
            StartPeekaboo();
            return true;
        }
        return false;
    }

    /// <summary>While staring, keep looking at the cursor.</summary>
    private void KeepStaring()
    {
        if (!IsStaring) return;
        PixelPoint cursor = DesktopSensors.CursorPosition();
        if (Math.Abs(cursor.X - _anchor.X) > 6 * _scale) _body.TurnTo(cursor.X > _anchor.X);
    }

    // ------------------------------------------------------------------ cursor thief

    private void StartCursorTheft()
    {
        PixelPoint cursor = DesktopSensors.CursorPosition();
        var trick = new Trick
        {
            Kind = MischiefKind.CursorThief,
            Phase = TrickPhase.FlyIn,
            CursorStart = cursor,
            Placed = cursor,
        };
        BeginHesitation(trick);
    }

    /// <summary>
    /// Curious, a bit unsure: Riko looks around two to four times (is anyone watching?),
    /// then stares at the cursor for a moment, then goes for it.
    /// </summary>
    private void BeginHesitation(Trick trick)
    {
        trick.Phase = TrickPhase.Hesitate;
        int looks = _rng.Next(2, 5);
        var times = new double[looks];
        double t = 0.2 + _rng.NextDouble() * 0.3;
        for (int i = 0; i < looks; i++)
        {
            times[i] = t;
            t += 0.35 + _rng.NextDouble() * 0.45;       // uneven, like real head turns
        }
        trick.Looks = times;
        trick.NextLook = 0;
        trick.DecideAt = t + 0.8 + _rng.NextDouble() * 0.8;   // the final stare

        _trick = trick;
        _flight = null;
        _freeFlight = null;
        _state = State.Flying;          // busy: no wandering or perch-following meanwhile
        PlayRestingAnimation();
        _flightClock.Restart();
        _motionTimer.Start();
    }

    private void StepHesitation(Trick trick, double t)
    {
        // You came back (moved the mouse or typed): Riko changes its mind.
        if (DesktopSensors.IdleTime() < TimeSpan.FromSeconds(1))
        {
            _trick = null;
            _motionTimer.Stop();
            _state = State.Perched;
            _thief.Rethink();
            Face(DesktopSensors.CursorPosition().X > _anchor.X);   // "who, me? I wasn't doing anything"
            PlayRestingAnimation();
            return;
        }

        bool cursorRight = trick.CursorStart.X > _anchor.X;
        if (trick.NextLook < trick.Looks.Length && t >= trick.Looks[trick.NextLook])
        {
            // Alternate: look away, look at the cursor, look away...
            bool lookAtCursor = trick.NextLook % 2 == 1;
            Face(lookAtCursor ? cursorRight : !cursorRight);
            trick.NextLook++;
            if (trick.NextLook == trick.Looks.Length)
            {
                Face(cursorRight);
                Play(Anim("stare"));     // big eyes on the prize
            }
        }

        if (t < trick.DecideAt) return;
        BeginTrick(trick, trick.CursorStart);   // claws on the cursor's tip
    }

    private void StepCursorTheft(Trick trick, double t)
    {
        PixelPoint actual = DesktopSensors.CursorPosition();
        double inPhase = t - trick.PhaseStart;

        switch (trick.Phase)
        {
            case TrickPhase.Hesitate:
                StepHesitation(trick, t);
                return;

            case TrickPhase.FlyIn:
                // You moved the mouse before Riko got there: never mind.
                if (TugOfWar.IsPulling(trick.CursorStart, actual, 6))
                {
                    EndTrick(giggle: false);
                    return;
                }
                FlyAlong(trick.Path!, t);
                // Legs down and claws out for the grab.
                if (trick.Path!.DurationSeconds - t < 0.35 && _player.CurrentName != Anim("carry"))
                    Play(Anim("carry"));
                if (!trick.Path!.IsFinished(t)) return;
                StartHolding(trick, t);
                return;

            case TrickPhase.Hold:
                if (TugOfWar.IsPulling(trick.Placed, actual))
                {
                    // You're pulling back: a short tug-of-war, then Riko lets go.
                    trick.Phase = TrickPhase.Tug;   // keeps its claws on it while you tug
                    trick.PhaseStart = t;
                    return;
                }
                if (!MayMoveCursor())
                {
                    // You opened a game or an app meanwhile: let go of the cursor right away.
                    EndTrick(giggle: false);
                    return;
                }
                PixelPoint at = trick.Carry.At(inPhase);
                DesktopSensors.SetCursor(at);
                trick.Placed = at;
                MoveTo(at);
                if (trick.Carry.IsFinished(inPhase)) EndTrick(giggle: true);
                return;

            case TrickPhase.Tug:
                // Riko clings to the cursor for half a second while you pull.
                MoveTo(actual);
                if (inPhase >= 0.5) EndTrick(giggle: true);
                return;
        }
    }

    private void StartHolding(Trick trick, double t)
    {
        PixelRect work = DesktopSensors.WorkArea();
        PixelPoint from = trick.CursorStart;
        // Carried off in its claws for 5 to 7 seconds, up and to one side.
        int dx = _rng.Next(40, 101) * _scale * (_rng.Next(2) == 0 ? -1 : 1);
        int dy = -_rng.Next(10, 41) * _scale;
        var to = new PixelPoint(Math.Clamp(from.X + dx, work.Left + 4, work.Right - 4),
                                Math.Clamp(from.Y + dy, work.Top + 4, work.Bottom - 4));
        double seconds = _mischiefPlanner!.HoldTime().TotalSeconds;
        Face(dx > 0);
        Play(Anim("carry"));
        trick.Carry = new CursorCarry(from, to, seconds, 2 * _scale);
        trick.Phase = TrickPhase.Hold;
        trick.PhaseStart = t;
    }

    // ------------------------------------------------------------------ peekaboo

    private void StartPeekaboo()
    {
        PixelRect work = DesktopSensors.WorkArea();
        int edge = _rng.Next(2) == 0 ? -1 : 1;
        var trick = new Trick { Kind = MischiefKind.Peekaboo, Phase = TrickPhase.FlyIn, Edge = edge };
        PickPeekSpot(trick, work);
        BeginTrick(trick, trick.HiddenAt);
    }

    /// <summary>A spot just past the screen edge (hidden) and one where only the face shows (peeking).</summary>
    private void PickPeekSpot(Trick trick, PixelRect work)
    {
        int height = work.Bottom - work.Top;
        int y = work.Top + (int)(height * (0.25 + _rng.NextDouble() * 0.4));
        int hiddenX = trick.Edge > 0 ? work.Right + 22 * _scale : work.Left - 22 * _scale;
        int peekX = trick.Edge > 0 ? work.Right + _scale : work.Left - _scale;
        trick.HiddenAt = new PixelPoint(hiddenX, y);
        trick.PeekAt = new PixelPoint(peekX, y);
    }

    private void StepPeekaboo(Trick trick, double t)
    {
        double inPhase = t - trick.PhaseStart;
        switch (trick.Phase)
        {
            case TrickPhase.FlyIn:
                FlyAlong(trick.Path!, t);
                if (trick.Path!.IsFinished(t)) NextPeekPhase(trick, TrickPhase.Hidden, t, 0.6 + _rng.NextDouble() * 0.6);
                return;
            case TrickPhase.Hidden:
                MoveTo(trick.HiddenAt);
                if (inPhase >= trick.PhaseSeconds) NextPeekPhase(trick, TrickPhase.PeekIn, t, 0.35);
                return;
            case TrickPhase.PeekIn:
                MoveTo(Lerp(trick.HiddenAt, trick.PeekAt, inPhase / trick.PhaseSeconds));
                if (inPhase >= trick.PhaseSeconds) NextPeekPhase(trick, TrickPhase.Peeking, t, 1.5 + _rng.NextDouble());
                return;
            case TrickPhase.Peeking:
                MoveTo(trick.PeekAt);
                if (inPhase >= trick.PhaseSeconds) NextPeekPhase(trick, TrickPhase.PeekOut, t, 0.3);
                return;
            case TrickPhase.PeekOut:
                MoveTo(Lerp(trick.PeekAt, trick.HiddenAt, inPhase / trick.PhaseSeconds));
                if (inPhase < trick.PhaseSeconds) return;
                trick.Peeks++;
                if (trick.Peeks < 2)
                {
                    // Once more, from a different height. Boo!
                    PickPeekSpot(trick, DesktopSensors.WorkArea());
                    NextPeekPhase(trick, TrickPhase.Hidden, t, 0.8 + _rng.NextDouble() * 0.8);
                }
                else
                {
                    EndTrick(giggle: true);
                }
                return;
        }
    }

    private void NextPeekPhase(Trick trick, TrickPhase phase, double t, double seconds)
    {
        trick.Phase = phase;
        trick.PhaseStart = t;
        trick.PhaseSeconds = seconds;
        if (phase == TrickPhase.Hidden)
        {
            Face(trick.Edge < 0);        // look into the screen
            Play(Anim("stare"));         // big eyes, ready to peek
        }
    }

    private static PixelPoint Lerp(PixelPoint a, PixelPoint b, double u)
    {
        u = Math.Clamp(u, 0, 1);
        u = u * u * (3 - 2 * u);
        return new PixelPoint((int)Math.Round(a.X + (b.X - a.X) * u), (int)Math.Round(a.Y + (b.Y - a.Y) * u));
    }

    // ------------------------------------------------------------------ walking

    private DanceMotion? _walk;
    private DateTime _nextWalkAt = DateTime.UtcNow.AddSeconds(10);
    private const double WalkUnitsPerSecond = 12.5;   // one pixel per picture, so the feet don't slide
    private const double HopUnitsPerSecond = 17;

    /// <summary>Now and then, a little waddle along the perch. True if Riko started walking.</summary>
    private bool TryWalk()
    {
        if (DateTime.UtcNow < _nextWalkAt || _player.IsPlayingOnce) return false;
        _nextWalkAt = DateTime.UtcNow.AddSeconds((12 + _rng.NextDouble() * 18) * (Pace == Pace.Playful ? 1 : 2.5));   // every 12–30 s, or 30–75 s when left alone

        var (lo, hi) = PerchSpan();
        int distance = _rng.Next(8, 31) * _scale;
        int dir = _rng.Next(2) == 0 ? -1 : 1;
        if (_anchor.X + dir * distance < lo || _anchor.X + dir * distance > hi) dir = -dir;
        int dx = Math.Clamp(_anchor.X + dir * distance, lo, Math.Max(lo, hi)) - _anchor.X;
        if (Math.Abs(dx) < 4 * _scale) return false;   // no room to walk

        _body.TurnTo(dx > 0, () => StartWalk(dx));
        return true;
    }

    /// <summary>Waddles <paramref name="dx"/> pixels along the perch; sometimes it hops instead.</summary>
    private void StartWalk(int dx)
    {
        if (_state != State.Perched || _quiet) return;    // something came up while it was turning
        bool hops = _rng.Next(4) == 0;
        double seconds = Math.Abs(dx) / ((hops ? HopUnitsPerSecond : WalkUnitsPerSecond) * _scale);
        _walk = DanceMotion.Hop(_anchor, dx, 0, seconds);   // a "hop" with no height is a walk
        _state = State.Flying;
        Play(Anim(hops ? "hop" : "walk"));
        _flightClock.Restart();
        _motionTimer.Start();
    }

    /// <summary>Standing on its perch: sitting, waddling along it, about to take off, or still thinking about stealing the cursor.</summary>
    private bool IsOnFoot => _state == State.Perched || _walk is not null || IsTakingOff || _trick is { Phase: TrickPhase.Hesitate };

    /// <summary>Stops a walk halfway and remembers the new spot on the window.</summary>
    private void StopWalking()
    {
        if (_walk is null) return;
        _perchOffsetX += _anchor.X - _walk.PositionAt(0).X;
        _walk = null;
    }

    private void StepWalk()
    {
        DanceMotion walk = _walk!;
        double t = _flightClock.Elapsed.TotalSeconds;
        MoveTo(walk.PositionAt(t));
        if (!walk.IsFinished(t)) return;

        _walk = null;
        _motionTimer.Stop();
        MoveTo(walk.End);
        _perchOffsetX += walk.Dx;
        _state = State.Perched;
        PlayRestingAnimation();
        if (_rng.Next(4) == 0) _body.TurnTo(!_body.FacingRight);   // sometimes looks back the way it came
    }

    // ------------------------------------------------------------------ shared

    private void BeginTrick(Trick trick, PixelPoint flyTo)
    {
        Hush();
        trick.Phase = TrickPhase.FlyIn;
        _trick = trick;
        _flight = null;
        _freeFlight = null;
        _state = State.Flying;
        double speed = FlightSpeedUnitsPerSecond * 1.3 * _scale * (_isNight ? NightSpeed : 1);
        trick.Path = new FlightPath(_anchor, flyTo, speed);
        _body.Fly(trick.Path.GoesRight);
        RikoSounds.Play(RikoSound.WingFlaps);
        _flightClock.Restart();
        _motionTimer.Start();
    }

    private void FlyAlong(FlightPath path, double t)
    {
        MoveTo(path.PositionAt(t));
        _body.InAir(t, _anchor.Y, _scale);
    }

    /// <summary>Called by the motion timer while a trick runs.</summary>
    private void StepTrick()
    {
        Trick trick = _trick!;
        double t = _flightClock.Elapsed.TotalSeconds;
        if (trick.Kind == MischiefKind.CursorThief) StepCursorTheft(trick, t);
        else StepPeekaboo(trick, t);
    }

    /// <summary>The trick is over: giggle and fly back down to a perch.</summary>
    private void EndTrick(bool giggle)
    {
        if (_trick?.Kind == MischiefKind.CursorThief) _thief.Stole(DateTime.Now);
        _trick = null;
        if (giggle) RikoSounds.Play(RikoSound.Giggle);
        _giggleOnLanding = giggle;
        MischiefDone?.Invoke();

        PixelRect work = DesktopSensors.WorkArea();
        var edges = DesktopSensors.FindWindowEdges(_hwnd, work, EdgeMargin * 2, Headroom);
        var from = new PixelPoint(Math.Clamp(_anchor.X, work.Left + EdgeMargin, work.Right - EdgeMargin), _anchor.Y);
        StartFlight(PerchPlanner.DropBelow(from, edges, work, EdgeMargin), flaps: false);   // keep the giggle audible
    }

    /// <summary>
    /// The only time Riko moves your cursor: your desktop is the active window and no game is running.
    /// </summary>
    private static bool MayMoveCursor() => DesktopSensors.IsDesktopForeground() && !GameGuard.IsGameRunning;
}
