using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// Moves a bird's body: which way it faces, real turns (head first, then the body), taking off,
/// wings in the air, swinging in your hand, the head, and little idle acts.
/// Riko and the friend both use it; each window decides what its bird is doing.
/// </summary>
public sealed class BirdAnimator
{
    /// <summary>The end of the takeoff picture, from the push on: the bird leaves the perch here.</summary>
    private const int PushMs = 300;

    private readonly SpritePlayer _player;
    private readonly Func<string, string> _name;      // plain name -> this bird's version (friend, night)
    private readonly Action _layout;
    private readonly Action _rest;                    // back to the resting animation, if the bird is still sitting
    private readonly Random _rng;
    private readonly AirPose _air = new();
    private readonly HeldPose _held = new();
    private readonly Stopwatch _heldClock = new();
    private DateTime _turnedInAirAt;
    private readonly IdleActs _acts;
    private readonly DispatcherTimer _headTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(90) };

    private bool? _turningTo;
    private Look _look, _lookGoal;
    private DateTime? _behindSince;

    public bool FacingRight { get; private set; }
    public SpritePlayer Player => _player;

    public BirdAnimator(Image image, Func<string, string> name, Action layout, Action rest, Random rng)
    {
        _player = new SpritePlayer(image, SpriteAssets.Manifest, SpriteAssets.Frames);
        _name = name;
        _layout = layout;
        _rest = rest;
        _rng = rng;
        _acts = new IdleActs(rng, DateTime.UtcNow);
        _headTimer.Tick += (_, _) => StepHead();
        _player.Shown += Hear;
    }

    /// <summary>Set for the birds on the desktop: on their own they are quiet (see <see cref="QuietBird"/>).</summary>
    public bool OnDesktop { get; init; }

    /// <summary>The wings, the feet, a yawn: every sound belongs to a picture, so it always fits.</summary>
    private void Hear(string fullName, int from, int to)
    {
        bool friend = fullName.StartsWith("friend_");
        string move = (friend ? fullName[7..] : fullName).Split('~')[0];                  // "walk~pink": the color makes no sound
        for (int cut = move.Length; cut > 0; cut = move.LastIndexOf('_', cut - 1))         // "yawn_night" sounds like "yawn"
        {
            var sounds = SoundList.OfMove(move[..cut]);
            if (sounds.Count == 0) continue;
            foreach (var (ms, sound) in sounds)
            {
                if (ms < from || ms >= to) continue;
                if (OnDesktop) RikoSounds.PlayAlone(sound, friend);
                else RikoSounds.Play(sound, friend);
            }
            return;
        }
    }

    private int _clothes = Wardrobe.Changes;

    public void Stop()
    {
        _headTimer.Stop();
        _player.Pause();
        _clothes = Wardrobe.Changes;
    }

    /// <summary>You see the bird again. In other clothes? Then it doesn't finish what it did in the old ones.</summary>
    public void Resume()
    {
        if (_clothes != Wardrobe.Changes) _player.Finish();
        _player.Resume();
    }

    // ------------------------------------------------------------------ playing

    public void Play(string fullName, Action? then = null)
    {
        if (then is null && !_player.IsPlayingOnce && _player.CurrentName == fullName) return;   // already doing it
        if (IsSinging) RikoSounds.StopSong();      // something came up: no song without the singer
        FinishTurn();
        _player.Play(fullName, then, keepPlace: SameLoop(fullName, "idle") || SameLoop(fullName, "held"));
        _layout();
    }

    /// <summary>Loops until something else comes.</summary>
    public void PlayLoop(string name) => Play(_name(name));

    /// <summary>Breathing or hanging in another position: carry on where the loop was, don't start over.</summary>
    private bool SameLoop(string next, string kind) => next.Contains(kind) && _player.CurrentName?.Contains(kind) == true;

    /// <summary>Plays once, then goes back to resting.</summary>
    public void PlayOnce(string name) => Play(_name(name), _rest);

    // ------------------------------------------------------------------ facing and turning

    /// <summary>Faces a side at once (in the air, or when something else starts right away).</summary>
    public void Face(bool right)
    {
        if (_turningTo == right) return;
        FinishTurn();
        if (FacingRight == right) return;
        FacingRight = right;
        _layout();
    }

    /// <summary>A sitting bird turns around for real: the head first, then two little steps. Then <paramref name="then"/>.</summary>
    public void TurnTo(bool right, Action? then = null)
    {
        if (FacingRight == right || _player.IsPlayingOnce)
        {
            Face(right);
            then?.Invoke();
            return;
        }
        Turn("turn", right, () =>
        {
            _rest();
            then?.Invoke();
        });
    }

    /// <summary>In the air: a quick bank to the other side, always seen from the side.</summary>
    public void TurnInAir(bool right)
    {
        if (_turningTo == right || FacingRight == right) return;
        if (DateTime.UtcNow - _turnedInAirAt < TimeSpan.FromSeconds(0.45)) return;   // no nervous flipping
        _turnedInAirAt = DateTime.UtcNow;
        if (_player.IsPlayingOnce || !IsAirPose) { Face(right); return; }
        Turn("air_turn", right, () => Play(_name("fly")));
    }

    private void Turn(string animation, bool right, Action done)
    {
        _look = _lookGoal = Look.Level;
        _player.Play(_name(animation), () =>
        {
            FinishTurn();
            done();
        });
        _layout();
        _turningTo = right;     // the picture turns by itself; FacingRight changes when it ends
    }

    private void FinishTurn()
    {
        if (_turningTo is not bool right) return;
        _turningTo = null;
        FacingRight = right;
    }

    // ------------------------------------------------------------------ flying

    private bool IsAirPose => _player.CurrentName == _name("fly") || _player.CurrentName == _name("glide") || _player.CurrentName == _name("cruise");

    /// <summary>
    /// Looks where it's going (turning around first if needed), crouches and jumps.
    /// Returns how many seconds the bird stays on its perch before it leaves.
    /// </summary>
    public double TakeOff(bool right)
    {
        _air.Reset();
        int ms = _player.LengthMs(_name("takeoff")) - PushMs;
        void Jump() => Play(_name("takeoff"), () => Play(_name("fly")));
        if (FacingRight == right || _player.IsPlayingOnce && _turningTo is null)
        {
            Face(right);
            Jump();
        }
        else
        {
            ms += _player.LengthMs(_name("turn"));
            Turn("turn", right, Jump);
        }
        return ms / 1000.0;
    }

    /// <summary>Already in the air: just start flapping.</summary>
    public void Fly(bool right)
    {
        _air.Reset();
        Play(_name("fly"));
        Face(right);
    }

    /// <summary>Every frame of a flight: flap going up, glide going down.</summary>
    public void InAir(double seconds, double y, int scale)
    {
        string pose = _air.Update(seconds, y / scale);
        if (_player.IsPlayingOnce || !IsAirPose) return;
        if (_player.CurrentName != _name(pose)) Play(_name(pose));
    }

    /// <summary>You let go: a small surprised flutter, then it flies.</summary>
    public void LetGo()
    {
        _air.Reset();
        Play(_name("release"), () => Play(_name("fly")));
    }

    public void StartHeld()
    {
        _held.Reset(FacingRight);
        _heldClock.Restart();
        Play(_name($"held_{HeldPose.Middle}"));                                     // this also ends his song
        RikoSounds.Play(RikoSound.Squeak, _name("idle").StartsWith("friend_"));
    }

    /// <summary>While you carry the bird. Speeds in physical pixels per second.</summary>
    public void Held(double vx, double vy, int scale)
    {
        double seconds = _heldClock.Elapsed.TotalSeconds;
        _heldClock.Restart();
        string pose = _held.Update(seconds, vx / scale, vy / scale);
        Face(_held.FacingRight);
        Play(_name(pose));
    }

    // ------------------------------------------------------------------ sitting: the head, and little acts

    /// <summary>The breathing loop for where the head points now.</summary>
    public string IdleAnimation => HeadLook.Animation(_look);

    private bool IsIdle => !_player.IsPlayingOnce && _player.CurrentName == _name(IdleAnimation);

    /// <summary>
    /// Only after you clicked the bird, and not every time: it gets curious and watches the cursor for a few
    /// seconds, then goes back to its own life. (Call it a few times a second; the head moves in small steps.)
    /// If the cursor stays behind the bird for a while, the bird turns around.
    /// </summary>
    public void LookAt(PixelPoint cursor, PixelPoint feet, int scale)
    {
        if (_curious && !_player.IsPlayingOnce)       // its reaction to the click is over: now it looks up at you
        {
            _curious = false;
            _watchUntil = DateTime.UtcNow.AddSeconds(3 + _rng.NextDouble() * 3);
        }
        if (DateTime.UtcNow > _watchUntil)
        {
            LookAhead();
            return;
        }

        double ahead = (cursor.X - feet.X) / (double)scale * (FacingRight ? 1 : -1);
        double below = (cursor.Y - (feet.Y - 13 * scale)) / (double)scale;
        _lookGoal = HeadLook.Toward(ahead, below);

        if (_lookGoal == Look.Back && IsIdle)
        {
            _behindSince ??= DateTime.UtcNow;
            if (DateTime.UtcNow - _behindSince > TimeSpan.FromSeconds(1.4))
            {
                _behindSince = null;
                TurnTo(!FacingRight);
                return;
            }
        }
        else
        {
            _behindSince = null;
        }
        if (_look != _lookGoal && !_headTimer.IsEnabled) _headTimer.Start();
    }

    public void LookAhead()
    {
        _lookGoal = Look.Level;
        _behindSince = null;
        if (_look != _lookGoal && !_headTimer.IsEnabled) _headTimer.Start();
    }

    private void StepHead()
    {
        if (_look == _lookGoal || !IsIdle)
        {
            _headTimer.Stop();
            if (!IsIdle) _look = _lookGoal = Look.Level;   // busy with something else: start fresh afterwards
            return;
        }
        _look = HeadLook.Step(_look, _lookGoal);
        Play(_name(IdleAnimation));
    }

    /// <summary>Now and then, a little act (a blink, preening, a yawn...). True if one started.</summary>
    public bool TryIdleAct(Pace pace, bool bored, params string[] extra)
    {
        if (!IsIdle || _look != Look.Level) return false;
        if (_acts.Next(DateTime.UtcNow, pace, bored, extra) is not { } act || !_player.Has(_name(act))) return false;
        PlayOnce(act);
        return true;
    }

    private static readonly string[] Clicks = { "giggle", "click_spin", "click_puff", "click_bow" };
    private int _lastClick = -1;

    public bool IsSinging => _player.IsPlayingOnce && _player.CurrentName?.StartsWith("sing") == true;

    /// <summary>Sings the click song: every note has its own picture. Start the sound right after this.</summary>
    public void Sing()
    {
        MaybeWatch();
        PlayOnce(_rng.Next(2) == 0 ? "sing" : "sing_show");
    }

    private bool _curious;
    private DateTime _watchUntil;

    private void MaybeWatch() => _curious = _rng.Next(2) == 0;

    /// <summary>You clicked the bird: a different reaction each time.</summary>
    public void ReactToClick()
    {
        int pick = _rng.Next(Clicks.Length - (_lastClick < 0 ? 0 : 1));
        if (_lastClick >= 0 && pick >= _lastClick) pick++;
        _lastClick = pick;
        MaybeWatch();
        PlayOnce(Clicks[pick]);
    }
}
