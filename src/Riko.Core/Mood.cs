using System.Text.Json;

namespace Riko.Core;

/// <summary>What Riko is busy with, for the mood clock.</summary>
public enum MoodActivity { Awake, Sleeping, Dancing, Focusing }

/// <summary>
/// Riko's feelings: happiness, energy and boredom, each 0 to 100.
/// They drift slowly with time and jump a little when something nice happens.
/// Saved as mood.json next to settings.json.
/// </summary>
public sealed class RikoMood
{
    public double Happiness { get; set; } = 70;
    public double Energy { get; set; } = 80;
    public double Boredom { get; set; } = 20;
    public DateTime LastUpdate { get; set; } = DateTime.Now;

    // ---- bond: how close you two are. Grows a little every day you're together and with petting.
    // About a week of days together (plus some petting) makes best friends.
    public double Bond { get; set; }
    public DateTime FirstMet { get; set; } = DateTime.Now;
    public DateTime LastVisitDay { get; set; }
    public DateTime PetBondDay { get; set; }
    public double PetBondToday { get; set; }

    public const double BondPerDay = 9, PetBondPerSession = 1, PetBondPerDayMax = 5;
    /// <summary>From here Riko sometimes rides on your cursor.</summary>
    public const double BuddiesBond = 50, BestFriendsBond = 80;

    // Changes per minute.
    private const double AwakeEnergyDrain = 0.15;     // full to empty in about 11 hours awake
    private const double DanceEnergyDrain = 0.4;
    private const double FocusEnergyDrain = 0.2;
    private const double SleepEnergyGain = 2.0;       // empty to full in under an hour of napping
    private const double AwakeBoredomGain = 0.4;      // calm to very bored in about 4 hours alone
    private const double DanceBoredomDrop = 3.0;
    private const double FocusBoredomDrop = 1.0;
    private const double DanceHappinessGain = 0.8;
    private const double BoredSadness = 0.3;
    private const double TiredSadness = 0.1;

    /// <summary>Below this, Riko looks tired and naps more.</summary>
    public const double LowEnergy = 15;
    /// <summary>Above this, Riko is bored.</summary>
    public const double HighBoredom = 70;

    public bool IsExhausted => Energy < LowEnergy;
    public bool IsBored => Boredom > HighBoredom;

    /// <summary>Moves the mood forward by <paramref name="elapsed"/> of <paramref name="activity"/>.</summary>
    public void Update(TimeSpan elapsed, MoodActivity activity)
    {
        double m = Math.Max(0, elapsed.TotalMinutes);
        switch (activity)
        {
            case MoodActivity.Sleeping:
                Energy += SleepEnergyGain * m;
                break;
            case MoodActivity.Dancing:
                Energy -= DanceEnergyDrain * m;
                Boredom -= DanceBoredomDrop * m;
                Happiness += DanceHappinessGain * m;
                break;
            case MoodActivity.Focusing:
                Energy -= FocusEnergyDrain * m;
                Boredom -= FocusBoredomDrop * m;
                break;
            default:
                Energy -= AwakeEnergyDrain * m;
                Boredom += AwakeBoredomGain * m;
                break;
        }
        if (Boredom > HighBoredom) Happiness -= BoredSadness * m;
        if (Energy < LowEnergy) Happiness -= TiredSadness * m;
        Clamp();
    }

    /// <summary>The PC was off or Riko was closed: that time counts as a nap, at most 12 hours.</summary>
    public void CatchUp(DateTime now)
    {
        TimeSpan away = now - LastUpdate;
        if (away > TimeSpan.Zero)
            Update(away > TimeSpan.FromHours(12) ? TimeSpan.FromHours(12) : away, MoodActivity.Sleeping);
        LastUpdate = now;
    }

    /// <summary>You picked Riko up or threw it.</summary>
    public void Played()
    {
        Happiness += 3;
        Boredom -= 15;
        Clamp();
    }

    /// <summary>A whole focus session finished.</summary>
    public void FocusCompleted()
    {
        Happiness += 15;
        Energy -= 5;
        Clamp();
    }

    /// <summary>A moment with the other bird: preening, a head bump or a chase.</summary>
    public void Socialized()
    {
        Happiness += 3;
        Boredom -= 10;
        Clamp();
    }

    /// <summary>You checked off a task.</summary>
    public void TaskDone()
    {
        Happiness += 4;
        Clamp();
    }

    /// <summary>A day you used the PC together. Counts once per day.</summary>
    public void Visit(DateTime now)
    {
        if (LastVisitDay.Date == now.Date) return;
        LastVisitDay = now.Date;
        Bond = Math.Min(100, Bond + BondPerDay);
    }

    /// <summary>A petting session: happier, less bored, a bit closer (bond from petting is capped per day).</summary>
    public void Petted(DateTime now)
    {
        Happiness += 6;
        Boredom -= 15;
        if (PetBondDay.Date != now.Date)
        {
            PetBondDay = now.Date;
            PetBondToday = 0;
        }
        if (PetBondToday < PetBondPerDayMax)
        {
            PetBondToday += PetBondPerSession;
            Bond = Math.Min(100, Bond + PetBondPerSession);
        }
        Clamp();
    }

    /// <summary>0 to 5 hearts for the Home page.</summary>
    public int Hearts => (int)Math.Ceiling(Math.Clamp(Bond, 0, 100) / 20);

    public string BondWord =>
        Bond >= BestFriendsBond ? "Best friends" :
        Bond >= BuddiesBond ? "Buddies" :
        Bond >= 25 ? "Getting close" : "New friends";

    public string HappinessWord =>
        Happiness >= 80 ? "Over the moon" :
        Happiness >= 55 ? "Happy" :
        Happiness >= 30 ? "Okay-ish" : "A bit sad";

    public string EnergyWord =>
        Energy >= 75 ? "Full of beans" :
        Energy >= 45 ? "Feeling fresh" :
        Energy >= LowEnergy ? "Getting sleepy" : "Can't keep eyes open";

    public string BoredomWord =>
        Boredom > HighBoredom ? "Sooo bored" :
        Boredom >= 45 ? "A little bored" :
        Boredom >= 20 ? "Content" : "Having fun";

    private void Clamp()
    {
        Happiness = Math.Clamp(Happiness, 0, 100);
        Energy = Math.Clamp(Energy, 0, 100);
        Boredom = Math.Clamp(Boredom, 0, 100);
    }
}

public sealed class MoodStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; }

    public MoodStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\mood.json</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", "mood.json");

    public RikoMood Load()
    {
        try
        {
            if (!File.Exists(Path)) return new RikoMood();
            return JsonSerializer.Deserialize<RikoMood>(File.ReadAllText(Path), Options) ?? new RikoMood();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new RikoMood();
        }
    }

    public void Save(RikoMood mood)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(mood, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
