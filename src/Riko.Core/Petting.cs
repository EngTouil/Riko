namespace Riko.Core;

public enum PetEvent { None, Started, Stopped, TooMuch }

/// <summary>
/// Recognizes petting from the cursor alone (no clicks, no hooks): rest the cursor on the bird for
/// 2 seconds, then rub it back and forth. Resting alone does nothing; a click is a grab and is
/// handled by the window. Rubbing for too long gives <see cref="PetEvent.TooMuch"/>.
/// </summary>
public sealed class PetDetector
{
    private enum Phase { Away, Hovering, Ready, Petting, Done }

    public static readonly TimeSpan HoverBeforePetting = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RubTimeout = TimeSpan.FromSeconds(0.8);   // no stroke this long: stopped

    private readonly double _minStroke;
    private readonly TimeSpan _tooMuchAfter;

    private Phase _phase = Phase.Away;
    private TimeSpan _hoverStart, _petStart, _lastReversal;
    private double _lastX, _stroke;
    private int _direction, _reversals;

    /// <param name="minStroke">How far (pixels) one stroke must go before it counts.</param>
    /// <param name="tooMuchAfter">Continuous petting longer than this is too much.</param>
    public PetDetector(double minStroke, TimeSpan tooMuchAfter)
    {
        _minStroke = minStroke;
        _tooMuchAfter = tooMuchAfter;
    }

    public bool IsPetting => _phase == Phase.Petting;

    /// <summary>Starts over (the bird was grabbed, flew off, ...).</summary>
    public void Reset() => _phase = Phase.Away;

    /// <summary>
    /// Feed it often (every ~30 ms). <paramref name="now"/>: a running clock;
    /// <paramref name="inside"/>: the cursor is over the bird; <paramref name="x"/>: the cursor's X.
    /// </summary>
    public PetEvent Update(TimeSpan now, bool inside, double x)
    {
        if (!inside)
        {
            bool wasPetting = _phase == Phase.Petting;
            _phase = Phase.Away;
            return wasPetting ? PetEvent.Stopped : PetEvent.None;
        }

        switch (_phase)
        {
            case Phase.Away:
                _phase = Phase.Hovering;
                _hoverStart = now;
                StartStrokes(x);
                return PetEvent.None;

            case Phase.Hovering:
                if (now - _hoverStart >= HoverBeforePetting)
                {
                    _phase = Phase.Ready;
                    StartStrokes(x);
                }
                else
                {
                    _lastX = x;
                }
                return PetEvent.None;

            case Phase.Ready:
                if (Stroke(now, x) && _reversals >= 2)
                {
                    _phase = Phase.Petting;
                    _petStart = now;
                    return PetEvent.Started;
                }
                return PetEvent.None;

            case Phase.Petting:
                Stroke(now, x);
                if (now - _petStart >= _tooMuchAfter)
                {
                    _phase = Phase.Done;      // until the cursor leaves
                    return PetEvent.TooMuch;
                }
                if (now - _lastReversal > RubTimeout)
                {
                    _phase = Phase.Ready;     // still resting there: rubbing again restarts petting
                    StartStrokes(x);
                    return PetEvent.Stopped;
                }
                return PetEvent.None;

            default:
                return PetEvent.None;
        }
    }

    private void StartStrokes(double x)
    {
        _lastX = x;
        _stroke = 0;
        _direction = 0;
        _reversals = 0;
    }

    /// <summary>Follows the back-and-forth. True when a stroke just turned around.</summary>
    private bool Stroke(TimeSpan now, double x)
    {
        double dx = x - _lastX;
        _lastX = x;
        if (Math.Abs(dx) < 0.5) return false;
        int dir = Math.Sign(dx);
        if (dir == _direction)
        {
            _stroke += Math.Abs(dx);
            return false;
        }
        bool counted = _direction != 0 && _stroke >= _minStroke;
        _direction = dir;
        _stroke = Math.Abs(dx);
        if (!counted) return false;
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
