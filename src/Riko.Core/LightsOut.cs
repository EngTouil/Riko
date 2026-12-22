namespace Riko.Core;

public enum Drowsiness { Awake, Sleepy, Asleep }

/// <summary>You switched the lamp off at night: soon he gets sleepy, and after half a minute he sleeps. Light wakes him.</summary>
public sealed class LightsOut
{
    public static readonly TimeSpan UntilSleepy = TimeSpan.FromSeconds(6), UntilAsleep = TimeSpan.FromSeconds(30);

    private DateTime? _since;

    /// <param name="dark">Dark, and nothing keeps him up.</param>
    public Drowsiness Update(bool dark, DateTime now)
    {
        if (!dark)
        {
            _since = null;
            return Drowsiness.Awake;
        }
        _since ??= now;
        TimeSpan time = now - _since.Value;
        return time >= UntilAsleep ? Drowsiness.Asleep : time >= UntilSleepy ? Drowsiness.Sleepy : Drowsiness.Awake;
    }

    /// <summary>You clicked, petted or fed him: he is awake again for a while.</summary>
    public void Disturb(DateTime now)
    {
        if (_since is not null) _since = now;
    }
}
