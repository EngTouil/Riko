using System;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Riko and you: petting (with a huff when it's too much), sulking when ignored for a long time,
/// riding your resting cursor once you're close friends, and a little thought in a speech bubble
/// whenever you go back to the desktop.
/// </summary>
public partial class BirdWindow
{
    private PetSensor? _petSensor;
    private readonly AttentionTracker _attention = new();
    private bool _petting;
    private DateTime _pettingSince;
    private DateTime _annoyedUntil;

    private QuoteBag? _quotes;
    private SpeechBubble? _bubble;
    private bool _wasOnDesktop = true;     // don't talk the moment Riko starts
    private DateTime _talkingUntil;

    private bool _stareOnLanding;          // bored: fly next to the cursor, then stare up close

    /// <summary>Riko just said something in a speech bubble (the friend sometimes agrees).</summary>
    public event Action<string>? QuoteSaid;

    private bool IsAnnoyed => DateTime.UtcNow < _annoyedUntil;
    private bool IsTalking => DateTime.UtcNow < _talkingUntil;
    private bool IsSulking => _attention.IsSulking;

    /// <summary>You paid attention to Riko (a focus session, a finished task): no more sulking.</summary>
    public void NoticeMe()
    {
        bool was = _attention.IsSulking;
        _attention.Noticed();
        if (was && _state == State.Perched) PlayRestingAnimation();
    }

    // ------------------------------------------------------------------ petting

    private PetSensor PetSensor => _petSensor ??= CreatePetSensor();

    private PetSensor CreatePetSensor()
    {
        var sensor = new PetSensor(PettableBody, minStroke: 3 * _scale, tooMuchAfter: TimeSpan.FromSeconds(10));
        sensor.Started += () =>
        {
            _petting = true;
            Hush();
            _pettingSince = DateTime.UtcNow;
            Face(DesktopSensors.CursorPosition().X > _anchor.X);   // lean into your hand
            PlayRestingAnimation();
        };
        sensor.Stopped += () =>
        {
            if (!_petting) return;
            _petting = false;
            Mood?.Petted(DateTime.Now);
            PlayedWith();
            _attention.Noticed();
            if (_state == State.Perched) PlayRestingAnimation();
        };
        sensor.TooMuch += OnPettedTooMuch;
        return sensor;
    }

    /// <summary>Where Riko's body is, when it can be petted (perched, awake, not busy).</summary>
    private PixelRect? PettableBody()
    {
        if (_state != State.Perched || _quiet || Asleep || _focusing || _trick is not null || _body.IsSinging) return null;
        return BodyBox();
    }

    private PixelRect BodyBox() =>
        new(_anchor.X - 8 * _scale, _anchor.Y - 20 * _scale, _anchor.X + 8 * _scale, _anchor.Y);

    /// <summary>The cursor is resting on Riko (maybe about to pet): don't wander off.</summary>
    private bool CursorOnMe() => BodyBox().Contains(DesktopSensors.CursorPosition());

    /// <summary>Ten seconds of nonstop rubbing: a "!", a hop away, and Riko turns its back for a bit.</summary>
    private void OnPettedTooMuch()
    {
        _petting = false;
        Mood?.Petted(DateTime.Now);
        _attention.Noticed();
        _annoyedUntil = DateTime.UtcNow.AddSeconds(3 + _rng.NextDouble() * 2);

        PixelPoint cursor = DesktopSensors.CursorPosition();
        int away = cursor.X > _anchor.X ? -1 : 1;
        var (lo, hi) = PerchSpan();
        int dx = away * _rng.Next(10, 15) * _scale;
        if (_anchor.X + dx < lo || _anchor.X + dx > hi) dx = -dx;
        dx = Math.Clamp(_anchor.X + dx, lo, Math.Max(lo, hi)) - _anchor.X;
        Face(away > 0);                     // back to you
        if (Math.Abs(dx) >= 2 * _scale)
            StartDanceMotion(DanceMotion.Hop(_anchor, dx, 8 * _scale, 0.4), "land");
        else
            PlayRestingAnimation();
    }

    // ------------------------------------------------------------------ every tick / every second

    /// <summary>Petting watch; called 4 times a second.</summary>
    private void BondTick()
    {
        if (_quiet) return;
        PetSensor.Check();
        MindTheBubble();
        // While annoyed or sulking, keep the back turned to the cursor.
        if (_state == State.Perched && (IsAnnoyed || IsSulking) && !_petting && !_player.IsPlayingOnce)
        {
            PixelPoint cursor = DesktopSensors.CursorPosition();
            if (Math.Abs(cursor.X - _anchor.X) > 6 * _scale) _body.TurnTo(cursor.X < _anchor.X);
        }
    }

    /// <summary>Attention and desktop quotes; called once a second.</summary>
    private void BondEverySecond(TimeSpan idle)
    {
        bool sulkingBefore = _attention.IsSulking;
        _attention.Update(TimeSpan.FromSeconds(1), idle);
        if (_attention.IsSulking != sulkingBefore && _state == State.Perched && !_player.IsPlayingOnce) PlayRestingAnimation();

        if (_settings.GameInvites && _bubble is null && CanTalk && idle < TimeSpan.FromSeconds(30) && Invite?.Invoke() is { } invite) Say(invite, 8);
        if (!_settings.Quotes) return;
        // Something special today? He tells you, once, when you're there and he is calm.
        if (_bubble is null && CanTalk && idle < TimeSpan.FromSeconds(30) && News?.Invoke() is { } news) Say(news, 9);
        bool onDesktop = DesktopSensors.IsDesktopForeground();
        if (onDesktop && !_wasOnDesktop && _rng.NextDouble() < QuoteChance) _quoteDueUntil = DateTime.UtcNow.AddSeconds(20);
        if (!onDesktop) _quoteDueUntil = default;   // too late, you moved on
        _wasOnDesktop = onDesktop;
    }

    // ------------------------------------------------------------------ quotes

    private double QuoteChance => _settings.QuotesHowOften switch { HowOften.Rarely => 0.2, HowOften.Often => 0.9, _ => 0.5 };

    private DateTime _quoteDueUntil;     // a thought is waiting for a calm moment, until then

    /// <summary>Just sitting there. In the middle of anything else (singing, dancing, flying, an act), Riko doesn't talk.</summary>
    private bool CanTalk =>
        _state == State.Perched && !_quiet && !Asleep && !_focusing && !_petting && !IsAnnoyed && !IsStaring &&
        !_music.IsPlaying && !_player.IsPlayingOnce;

    /// <summary>Says a waiting thought once Riko is calm; closes the bubble if something else started.</summary>
    private void MindTheBubble()
    {
        if (!CanTalk) Hush();
        else if (_bubble is null && DateTime.UtcNow < _quoteDueUntil) SayQuote();
    }

    /// <summary>Something is starting: the bubble goes away.</summary>
    private void Hush()
    {
        _bubble?.FadeAway();
        _talkingUntil = default;
    }

    private void SayQuote()
    {
        _quoteDueUntil = default;
        _quotes ??= QuoteBag.Default(new Random());
        string quote = SpecialDay.Name.Length > 0 && _rng.Next(8) == 0 ? Hello.For(SpecialDay.Name, DateTime.Now, _rng) : _quotes.Next();
        Say(quote, 6);
        QuoteSaid?.Invoke(quote);
    }

    /// <summary>Asked now and then: words for a special day that Riko didn't say yet, or null.</summary>
    public Func<string?>? News { get; set; }

    /// <summary>Asked now and then: does he want to play a game with you? His words, or null.</summary>
    public Func<string?>? Invite { get; set; }

    /// <summary>Shows a speech bubble above Riko's head.</summary>
    public void Say(string text, double seconds)
    {
        _bubble?.FadeAway();
        var bubble = new SpeechBubble(text, new PixelPoint(_anchor.X, _anchor.Y - 27 * _scale), seconds);
        bubble.Closed += (_, _) => { if (_bubble == bubble) _bubble = null; };   // an older bubble closing must not forget a newer one
        _bubble = bubble;
        bubble.Show();
        _talkingUntil = DateTime.UtcNow.AddSeconds(seconds + 0.5);   // stay put while talking
    }

    // ------------------------------------------------------------------ bored: a visit to the cursor

    /// <summary>Bored: fly to a perch right next to your cursor and stare at you from up close.</summary>
    private void StartBoredVisit()
    {
        PixelRect work = DesktopSensors.WorkArea();
        var edges = PerchEdges(work);
        PixelPoint cursor = DesktopSensors.CursorPosition();
        int side = cursor.X > (work.Left + work.Right) / 2 ? -1 : 1;
        PerchTarget perch = PerchPlanner.DropBelow(new PixelPoint(cursor.X + side * 25 * _scale, cursor.Y), edges, work, EdgeMargin);
        _stareOnLanding = true;
        StartFlight(perch);
    }

    /// <summary>Called from Land(): after a bored visit, stare at the cursor for a while.</summary>
    private void AfterLanding()
    {
        if (!_stareOnLanding) return;
        _stareOnLanding = false;
        _stareUntil = DateTime.UtcNow.AddSeconds(6 + _rng.NextDouble() * 4);
        Face(DesktopSensors.CursorPosition().X > _anchor.X);
    }

    // ------------------------------------------------------------------ riding the cursor

    private sealed class Ride
    {
        public bool Arrived;
        public FlightPath? Path;
        public PixelPoint Last;
        public double Speed;                // smoothed cursor speed, pixels per second
        public double LastTime;
        public double EndsAt;               // gets off by itself after a while
    }

    private Ride? _ride;
    private DateTime _nextRideCheck = DateTime.UtcNow.AddMinutes(2);
    private PixelPoint _cursorSeen;
    private DateTime _cursorStillSince = DateTime.UtcNow;
    private double _rideRestSeconds = 5;

    /// <summary>
    /// Close friends only: when your cursor rests for 3–8 seconds, Riko may land on it and ride
    /// along while you move slowly. A quick move sends it flying off. True if it took off.
    /// </summary>
    private bool TryRide()
    {
        PixelPoint cursor = DesktopSensors.CursorPosition();
        if (Math.Abs(cursor.X - _cursorSeen.X) > 3 || Math.Abs(cursor.Y - _cursorSeen.Y) > 3)
        {
            _cursorSeen = cursor;
            _cursorStillSince = DateTime.UtcNow;
            _rideRestSeconds = 3 + _rng.NextDouble() * 5;
            return false;
        }
        if (!_settings.RideCursor || Mood is null || Mood.Bond < RikoMood.BuddiesBond) return false;
        if (DateTime.UtcNow < _nextRideCheck) return false;
        if ((DateTime.UtcNow - _cursorStillSince).TotalSeconds < _rideRestSeconds) return false;
        if (DesktopSensors.IdleTime() >= TimeSpan.FromSeconds(AwayThief.MinStillSeconds)) return false;   // away: that's the thief's job
        if (BodyBox().Contains(cursor)) return false;

        double chance = Mood.Bond >= RikoMood.BestFriendsBond ? 0.35 : 0.15;
        if (_rng.NextDouble() > chance)
        {
            _nextRideCheck = DateTime.UtcNow.AddMinutes(1 + _rng.NextDouble());
            return false;
        }
        _nextRideCheck = DateTime.UtcNow.AddMinutes(5 + _rng.NextDouble() * 5);

        var ride = new Ride { Last = cursor };
        double speed = FlightSpeedUnitsPerSecond * _scale * (_isNight ? NightSpeed : 1);
        ride.Path = new FlightPath(_anchor, RideSpot(cursor), speed);
        _ride = ride;
        _flight = null;
        _freeFlight = null;
        _state = State.Flying;
        _body.Fly(ride.Path.GoesRight);
        RikoSounds.Play(RikoSound.WingFlaps);
        _flightClock.Restart();
        _motionTimer.Start();
        return true;
    }

    /// <summary>Where Riko's feet go: standing on the cursor arrow, just right of its tip.</summary>
    private PixelPoint RideSpot(PixelPoint cursor) => new(cursor.X + 2 * _scale, cursor.Y + 1 * _scale);

    private void StepRide()
    {
        Ride ride = _ride!;
        double t = _flightClock.Elapsed.TotalSeconds;
        PixelPoint cursor = DesktopSensors.CursorPosition();

        if (!ride.Arrived)
        {
            // You moved the cursor away before Riko landed: never mind.
            if (Math.Abs(cursor.X - ride.Last.X) > 6 || Math.Abs(cursor.Y - ride.Last.Y) > 6)
            {
                GetOffCursor();
                return;
            }
            MoveTo(ride.Path!.PositionAt(t));
            _body.InAir(t, _anchor.Y, _scale);
            if (!ride.Path.IsFinished(t)) return;
            ride.Arrived = true;
            ride.LastTime = t;
            ride.EndsAt = t + 45 + _rng.NextDouble() * 45;
            RikoSounds.Play(RikoSound.LandingChirp);
            Play(Anim("idle"));
            return;
        }

        double dt = Math.Max(t - ride.LastTime, 0.001);
        double dx = cursor.X - ride.Last.X, dy = cursor.Y - ride.Last.Y;
        double speed = Math.Sqrt(dx * dx + dy * dy) / dt;
        ride.Speed = ride.Speed * 0.7 + speed * 0.3;              // smoothed
        ride.Last = cursor;
        ride.LastTime = t;

        double fast = 300.0 * _scale;                              // about 900 px/s at 100% scaling
        if (ride.Speed > fast || t > ride.EndsAt)
        {
            GetOffCursor();
            return;
        }
        MoveTo(RideSpot(cursor));
        if (Math.Abs(dx) > 1) Face(dx > 0);
        string anim = ride.Speed > 20 * _scale ? Anim("walk") : Anim("idle");   // little steps while you move
        if (_player.CurrentName != anim) Play(anim);
    }

    /// <summary>Hops off the cursor and flies down to a perch below.</summary>
    private void GetOffCursor()
    {
        _ride = null;
        PixelRect work = DesktopSensors.WorkArea();
        var edges = PerchEdges(work);
        var from = new PixelPoint(Math.Clamp(_anchor.X, work.Left + EdgeMargin, work.Right - EdgeMargin), _anchor.Y);
        StartFlight(PerchPlanner.DropBelow(from, edges, work, EdgeMargin));
    }
}
