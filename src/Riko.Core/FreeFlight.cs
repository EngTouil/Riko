namespace Riko.Core;

/// <summary>
/// A natural-looking free flight in up to three phases:
/// 1. Coast (only when thrown): Riko keeps the throw's speed and direction, slows down, bounces off screen edges.
/// 2. Wander: a smooth random path with curves and loops.
/// 3. Home: heads to its perch with a gentle side-to-side sway, slows down and lands.
/// Works like a tiny physics simulation: call <see cref="Step"/> every frame.
/// Speeds are in sprite pixels per second and get multiplied by the pixel scale.
/// </summary>
public sealed class FreeFlight
{
    private const double Cruise = 70;          // wandering speed
    private const double ApproachBoost = 2.2;  // the trip home is faster than the wandering
    private const double MaxForce = 260;       // how quickly Riko can change speed or direction
    private const double EdgeZone = 50;        // turn back when this close to the edge of the bounds
    private const double SlowRadius = 40;      // start slowing down this close to the perch
    private const double SwayFade = 150;       // the sway fades out within this distance of the perch
    private const double SafetySeconds = 10;   // give up and land after this long heading home
    private const double FinalApproach = 30;   // closer than this to the perch, Riko brakes to land
    private const double MinThrow = 40;        // slower releases count as a drop, not a throw
    private const double MaxThrow = 450;       // throws faster than this are capped
    private const double CoastFriction = 4.5;  // how fast a throw slows down (per second); higher = shorter throws
    private const double Bounce = 0.6;         // speed kept when bouncing off a screen edge

    private readonly Random _rng;
    private readonly PixelRect _bounds;
    private readonly double _unit;
    private readonly double _coastSeconds;
    private readonly double _wanderSeconds;
    private readonly double _swaySpeed;

    private double _x, _y, _vx, _vy;
    private double _heading, _turn, _swayPhase, _elapsed;

    public PerchTarget Target { get; private set; }
    public bool IsFinished { get; private set; }
    public PixelPoint Position => new((int)Math.Round(_x), (int)Math.Round(_y));
    public double VelocityX => _vx;
    /// <summary>True once the coasting and wandering are over and Riko flies to its perch.</summary>
    public bool IsHeadingHome => _elapsed >= _coastSeconds + _wanderSeconds;

    /// <summary>Changes the perch mid-flight, for example because the old one moved or closed.</summary>
    public void Retarget(PerchTarget target) => Target = target;

    /// <summary>True once Riko is close to its perch and braking to land.</summary>
    public bool IsOnFinalApproach { get; private set; }
    private double Speed => Math.Sqrt(_vx * _vx + _vy * _vy);

    /// <param name="bounds">Where Riko may wander (positions of its feet).</param>
    /// <param name="unit">Physical pixels per sprite pixel.</param>
    /// <param name="wanderSeconds">Time spent wandering before heading home; random 5 to 10 s if null.</param>
    /// <param name="throwVelocityX">Mouse speed at release, in physical pixels per second.</param>
    /// <param name="throwVelocityY">Mouse speed at release, in physical pixels per second.</param>
    public FreeFlight(PixelPoint start, PerchTarget target, PixelRect bounds, double unit, Random rng,
                      double? wanderSeconds = null, double throwVelocityX = 0, double throwVelocityY = 0)
    {
        _rng = rng;
        _bounds = bounds;
        _unit = unit;
        Target = target;
        _x = start.X;
        _y = start.Y;

        _swayPhase = rng.NextDouble() * 2 * Math.PI;
        _swaySpeed = 2.0 + rng.NextDouble() * 1.5;

        if (IsThrow(throwVelocityX, throwVelocityY, unit))
        {
            // Thrown: keep the mouse's momentum first.
            var (coastVx, coastVy, coastSeconds) = CoastStart(throwVelocityX, throwVelocityY, unit);
            _vx = coastVx;
            _vy = coastVy;
            _coastSeconds = coastSeconds;
            _heading = Math.Atan2(_vy, _vx);
            _wanderSeconds = wanderSeconds ?? 5 + rng.NextDouble() * 5;
        }
        else
        {
            // Dropped: first flap upward, in a slightly random direction.
            _coastSeconds = 0;
            _wanderSeconds = wanderSeconds ?? 5 + rng.NextDouble() * 5;
            _heading = -Math.PI / 2 + (rng.NextDouble() * 2 - 1) * 0.8;
            _vx = Math.Cos(_heading) * Cruise * unit * 0.5;
            _vy = Math.Sin(_heading) * Cruise * unit * 0.5;
        }
    }

    /// <summary>True if the release was fast enough to count as a throw.</summary>
    public static bool IsThrow(double vx, double vy, double unit) =>
        Math.Sqrt(vx * vx + vy * vy) > MinThrow * unit;

    /// <summary>
    /// Roughly where a throw stops coasting (ignoring bounces), so the caller can pick a perch near there.
    /// </summary>
    public static PixelPoint PredictCoastEnd(PixelPoint start, double vx, double vy, double unit, PixelRect bounds)
    {
        if (!IsThrow(vx, vy, unit)) return start;
        var (cvx, cvy, seconds) = CoastStart(vx, vy, unit);
        double travel = (1 - Math.Exp(-CoastFriction * seconds)) / CoastFriction;   // integral of the slowdown
        int x = (int)Math.Round(Math.Clamp(start.X + cvx * travel, bounds.Left, bounds.Right));
        int y = (int)Math.Round(Math.Clamp(start.Y + cvy * travel, bounds.Top, bounds.Bottom));
        return new PixelPoint(x, y);
    }

    /// <summary>Caps the throw speed and decides how long the coast lasts (harder throws coast longer).</summary>
    private static (double Vx, double Vy, double Seconds) CoastStart(double vx, double vy, double unit)
    {
        double speed = Math.Sqrt(vx * vx + vy * vy);
        double cap = MaxThrow * unit;
        if (speed > cap)
        {
            vx *= cap / speed;
            vy *= cap / speed;
            speed = cap;
        }
        return (vx, vy, Math.Clamp(speed / cap * 0.6, 0.2, 0.6));
    }

    /// <summary>Advances the flight by <paramref name="dt"/> seconds.</summary>
    public void Step(double dt)
    {
        if (IsFinished) return;
        dt = Math.Clamp(dt, 0, 0.05);
        _elapsed += dt;

        if (_elapsed < _coastSeconds)
        {
            Coast(dt);
            return;
        }

        double cruise = Cruise * _unit;
        double desiredX, desiredY;

        if (_elapsed < _coastSeconds + _wanderSeconds)
        {
            // Wander: the turning rate drifts randomly, which gives smooth curves and loops.
            _turn = Math.Clamp(_turn + (_rng.NextDouble() * 2 - 1) * 10 * dt, -2.5, 2.5);
            _heading += _turn * dt;

            double zone = EdgeZone * _unit;
            if (_x < _bounds.Left + zone || _x > _bounds.Right - zone ||
                _y < _bounds.Top + zone || _y > _bounds.Bottom - zone)
            {
                double toCenter = Math.Atan2((_bounds.Top + _bounds.Bottom) / 2.0 - _y,
                                             (_bounds.Left + _bounds.Right) / 2.0 - _x);
                _heading = TurnToward(_heading, toCenter, 6.0 * dt);
                _turn *= 0.9;
            }
            desiredX = Math.Cos(_heading) * cruise;
            desiredY = Math.Sin(_heading) * cruise;
        }
        else
        {
            // Head home: aim at the perch with a fading sway, and slow down on arrival.
            double toX = Target.X - _x, toY = Target.Y - _y;
            double distance = Math.Sqrt(toX * toX + toY * toY);
            if (distance < FinalApproach * _unit) IsOnFinalApproach = true;
            if (distance < _unit && Speed < 30 * _unit)
            {
                Finish();
                return;
            }
            double speed = cruise * ApproachBoost * Math.Min(1, distance / (SlowRadius * _unit));
            _swayPhase += _swaySpeed * dt;
            double angle = Math.Atan2(toY, toX) +
                           0.6 * Math.Min(1, distance / (SwayFade * _unit)) * Math.Sin(_swayPhase);
            desiredX = Math.Cos(angle) * speed;
            desiredY = Math.Sin(angle) * speed;
        }

        // Steer: change velocity toward the desired velocity, but only so fast.
        double steerX = desiredX - _vx, steerY = desiredY - _vy;
        double steer = Math.Sqrt(steerX * steerX + steerY * steerY);
        double maxSteer = MaxForce * _unit * dt;
        if (steer > maxSteer)
        {
            steerX *= maxSteer / steer;
            steerY *= maxSteer / steer;
        }
        _vx += steerX;
        _vy += steerY;
        _x = Math.Clamp(_x + _vx * dt, _bounds.Left, _bounds.Right);
        _y = Math.Clamp(_y + _vy * dt, _bounds.Top - 20 * _unit, Math.Max(_bounds.Bottom, Target.Y));

        if (_elapsed > _coastSeconds + _wanderSeconds + SafetySeconds) Finish();
    }

    /// <summary>Thrown: no flapping yet, just momentum slowing down, bouncing off the edges.</summary>
    private void Coast(double dt)
    {
        double decay = Math.Exp(-CoastFriction * dt);
        _vx *= decay;
        _vy *= decay;
        _x += _vx * dt;
        _y += _vy * dt;

        if (_x < _bounds.Left) { _x = _bounds.Left; _vx = Math.Abs(_vx) * Bounce; }
        if (_x > _bounds.Right) { _x = _bounds.Right; _vx = -Math.Abs(_vx) * Bounce; }
        if (_y < _bounds.Top) { _y = _bounds.Top; _vy = Math.Abs(_vy) * Bounce; }
        if (_y > _bounds.Bottom) { _y = _bounds.Bottom; _vy = -Math.Abs(_vy) * Bounce; }

        _heading = Math.Atan2(_vy, _vx);   // wandering continues the way Riko was going
    }

    private void Finish()
    {
        _x = Target.X;
        _y = Target.Y;
        _vx = _vy = 0;
        IsFinished = true;
    }

    private static double TurnToward(double heading, double target, double maxStep)
    {
        double diff = Math.IEEERemainder(target - heading, 2 * Math.PI);   // shortest way round, -pi..pi
        return heading + Math.Clamp(diff, -maxStep, maxStep);
    }
}
