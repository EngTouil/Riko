namespace Riko.Core;

public enum PetEvent { None, Started, Stopped, TooMuch }

/// <summary>
/// Recognizes petting from the cursor alone (no clicks, no hooks): rest the cursor on the bird for
/// 2 seconds, then rub it back and forth, left-right or up-down (or both). Resting alone does nothing; a click is a grab and is
/// handled by the window. Rubbing for too long gives <see cref="PetEvent.TooMuch"/>.
/// </summary>
public sealed class PetDetector
{
    private enum Phase { Away, Hovering, Ready, Petting, Done }

    public static readonly TimeSpan HoverBeforePetting = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RubTimeout = TimeSpan.FromSeconds(1.3);   // no stroke this long: stopped
    /// <summary>During petting, the cursor may wander off the bird this long (a big stroke) and come back.</summary>
    public static readonly TimeSpan LeaveGrace = TimeSpan.FromSeconds(1.3);

    private readonly double _minStroke;
    private readonly TimeSpan _tooMuchAfter, _hoverFirst;

    private Phase _phase = Phase.Away;
    private TimeSpan _hoverStart, _petStart, _lastReversal;
    private TimeSpan? _outsideSince;    // ready or petting, but the cursor is off the bird right now
    private readonly Axis _x = new(), _y = new();
    private int _reversals;

    /// <summary>Follows strokes along one direction (left-right or up-down).</summary>
    private sealed class Axis
    {
        public double Last, Stroke;
        public int Direction;

        public void Start(double value)
        {
            Last = value;
            Stroke = 0;
            Direction = 0;
        }

        /// <summary>True when a long-enough stroke just turned around.</summary>
        public bool Move(double value, double minStroke)
        {
            double d = value - Last;
            Last = value;
            if (Math.Abs(d) < 0.5) return false;
            int dir = Math.Sign(d);
            if (dir == Direction)
            {
                Stroke += Math.Abs(d);
                return false;
            }
            bool counted = Direction != 0 && Stroke >= minStroke;
            Direction = dir;
            Stroke = Math.Abs(d);
            return counted;
        }
    }

    /// <param name="minStroke">How far (pixels) one stroke must go before it counts.</param>
    /// <param name="tooMuchAfter">Continuous petting longer than this is too much.</param>
    /// <param name="hoverFirst">How long to rest on the bird first; <see cref="HoverBeforePetting"/> if not given.</param>
    public PetDetector(double minStroke, TimeSpan tooMuchAfter, TimeSpan? hoverFirst = null)
    {
        _hoverFirst = hoverFirst ?? HoverBeforePetting;
        _minStroke = minStroke;
        _tooMuchAfter = tooMuchAfter;
    }

    public bool IsPetting => _phase == Phase.Petting;

    /// <summary>Still watching (the cursor is on the bird, or only just left it).</summary>
    public bool IsWatching => _phase != Phase.Away;

    /// <summary>Starts over (the bird was grabbed, flew off, ...).</summary>
    public void Reset()
    {
        _phase = Phase.Away;
        _outsideSince = null;
    }

    /// <summary>
    /// Feed it often (every ~30 ms). <paramref name="now"/>: a running clock;
    /// <paramref name="inside"/>: the cursor is over the bird; <paramref name="x"/>: the cursor's X.
    /// </summary>
    public PetEvent Update(TimeSpan now, bool inside, double x) => Update(now, inside, x, 0);

    /// <summary>Same, with the cursor's Y too, so up-down rubbing counts.</summary>
    public PetEvent Update(TimeSpan now, bool inside, double x, double y)
    {
        if (!inside)
        {
            // Ready or petting: a short trip off the bird is part of a big stroke.
            if (_phase is Phase.Ready or Phase.Petting)
            {
                _outsideSince ??= now;
                if (now - _outsideSince.Value <= LeaveGrace)
                {
                    if (_phase == Phase.Petting) Stroke(now, x, y);
                    return PetEvent.None;
                }
            }
            bool wasPetting = _phase == Phase.Petting;
            _phase = Phase.Away;
            _outsideSince = null;
            return wasPetting ? PetEvent.Stopped : PetEvent.None;
        }
        _outsideSince = null;

        switch (_phase)
        {
            case Phase.Away:
                _phase = Phase.Hovering;
                _hoverStart = now;
                StartStrokes(x, y);
                return PetEvent.None;

            case Phase.Hovering:
                if (now - _hoverStart >= _hoverFirst)
                {
                    _phase = Phase.Ready;
                    StartStrokes(x, y);
                }
                else
                {
                    _x.Last = x;
                    _y.Last = y;
                }
                return PetEvent.None;

            case Phase.Ready:
                if (Stroke(now, x, y) && _reversals >= 2)
                {
                    _phase = Phase.Petting;
                    _petStart = now;
                    return PetEvent.Started;
                }
                return PetEvent.None;

            case Phase.Petting:
                Stroke(now, x, y);
                if (now - _petStart >= _tooMuchAfter)
                {
                    _phase = Phase.Done;      // until the cursor leaves
                    return PetEvent.TooMuch;
                }
                if (now - _lastReversal > RubTimeout)
                {
                    _phase = Phase.Ready;     // still resting there: rubbing again restarts petting
                    StartStrokes(x, y);
                    return PetEvent.Stopped;
                }
                return PetEvent.None;

            default:
                return PetEvent.None;
        }
    }

    private void StartStrokes(double x, double y)
    {
        _x.Start(x);
        _y.Start(y);
        _reversals = 0;
    }

    /// <summary>Follows the rubbing on both axes. True when a stroke just turned around.</summary>
    private bool Stroke(TimeSpan now, double x, double y)
    {
        bool turned = _x.Move(x, _minStroke) | _y.Move(y, _minStroke);   // both axes always update
        if (!turned) return false;
        _reversals++;
        _lastReversal = now;
        return true;
    }
}

/// <summary>
/// Notices when Riko has been ignored: 2 hours of you actively using the PC with no petting,
/// grabbing, focus session or finished task. Time away from the PC doesn't count.
/// </summary>
public sealed class AttentionTracker
{
    public static readonly TimeSpan SulkAfter = TimeSpan.FromHours(2);
    private static readonly TimeSpan Active = TimeSpan.FromSeconds(60);

    public TimeSpan IgnoredFor { get; private set; }
    public bool IsSulking => IgnoredFor >= SulkAfter;

    /// <summary>Call regularly. Only time you're at the PC (input within a minute) counts.</summary>
    public void Update(TimeSpan elapsed, TimeSpan idle)
    {
        if (idle < Active) IgnoredFor += elapsed;
    }

    /// <summary>You paid Riko some attention.</summary>
    public void Noticed() => IgnoredFor = TimeSpan.Zero;
}
