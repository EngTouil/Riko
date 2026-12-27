using System.Security.Cryptography;
using System.Text;

namespace Riko.Core;

/// <summary>Your seeds: Riko's play money, and what you bought with them. Saved as seeds.json.</summary>
public sealed class WalletData
{
    public const int PerDay = 200;

    public long Seeds { get; set; }
    /// <summary>The newest day that gave seeds. It never goes back, so an older date on the clock of the PC gives nothing new.</summary>
    public DateTime Day { get; set; }
    public int EarnedToday { get; set; }
    /// <summary>Minutes Riko was here since that day began. A whole day of them is a new day, whatever the clock says.</summary>
    public int RanToday { get; set; }
    /// <summary>Fingerprints of the promo codes used on this PC.</summary>
    public List<string> UsedCodes { get; set; } = new();
    /// <summary>What you bought or got as a present (<see cref="ShopItem.Id"/>).</summary>
    public List<string> Owned { get; set; } = new();
    /// <summary>What they wear now. Empty: nothing.</summary>
    public string RikoWears { get; set; } = "";
    public string FriendWears { get; set; } = "";
    /// <summary>The color of their feathers (<see cref="Shop.Colors"/>). Empty: their own.</summary>
    public string RikoFeathers { get; set; } = "";
    public string FriendFeathers { get; set; } = "";

    /// <summary>Riko was here for one more minute: one seed, up to 200 a day.</summary>
    public bool Minute(DateTime now)
    {
        if (now.Date > Day.Date || RanToday >= 24 * 60)
        {
            Day = now.Date;
            EarnedToday = RanToday = 0;
        }
        RanToday++;
        if (EarnedToday >= PerDay) return false;
        EarnedToday++;
        Seeds++;
        return true;
    }

    public int Today(DateTime now) => now.Date > Day.Date ? 0 : EarnedToday;

    public void Repair()
    {
        Seeds = Math.Clamp(Seeds, 0, 1_000_000_000);
        EarnedToday = Math.Clamp(EarnedToday, 0, PerDay);
        RanToday = Math.Clamp(RanToday, 0, 24 * 60);
        UsedCodes ??= new();
        UsedCodes.RemoveAll(code => code is null);
        Shop.Repair(this);
    }
}

/// <summary>%AppData%\Riko\seeds.json</summary>
public sealed class WalletStore : JsonStore<WalletData>
{
    public WalletStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("seeds.json");
    protected override void Repair(WalletData data) => data.Repair();
}

public enum CodeResult { NotACode, AlreadyUsed, Yes }

/// <summary>
/// Promo codes that give seeds. The app only knows a slow fingerprint of each code, so reading the source doesn't
/// help: a code has 80 random bits. Riko never goes online, so "once" means once on this PC.
/// </summary>
public static partial class PromoCodes
{
    private const int Letters = 16;

    /// <summary>What you typed as the plain 16 letters, or null. Small letters, spaces and O for 0 are fine.</summary>
    public static string? Clean(string typed)
    {
        string all = new(typed.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
        if (all.Length == Letters + 4 && all.StartsWith("RIKO")) all = all[4..];
        all = all.Replace('O', '0').Replace('I', '1').Replace('L', '1');
        return all.Length == Letters ? all : null;
    }

    /// <summary>Takes a moment on purpose: call it away from the window.</summary>
    public static string? Fingerprint(string typed) => Clean(typed) is { } code ? Slow(Encoding.ASCII.GetBytes(code)) : null;

    /// <summary>PBKDF2 with 100 000 rounds of HMAC-SHA256: guessing codes one by one would take longer than anybody lives.</summary>
    private static string Slow(byte[] code)
    {
        using var mac = new HMACSHA256(code);
        byte[] round = mac.ComputeHash([.. "Riko promo codes"u8, 0, 0, 0, 1]), sum = (byte[])round.Clone();
        for (int i = 1; i < 100_000; i++)
        {
            mac.TryComputeHash(round, round, out _);
            for (int b = 0; b < sum.Length; b++) sum[b] ^= round[b];
        }
        return Convert.ToHexString(sum, 0, 16).ToLowerInvariant();
    }

    public static CodeResult Use(string? fingerprint, WalletData wallet, out int seeds) => Use(fingerprint, wallet, Real, out seeds);

    public static CodeResult Use(string? fingerprint, WalletData wallet, IReadOnlyDictionary<string, int> real, out int seeds)
    {
        seeds = 0;
        if (fingerprint is null || !real.TryGetValue(fingerprint, out int worth)) return CodeResult.NotACode;
        if (wallet.UsedCodes.Contains(fingerprint)) return CodeResult.AlreadyUsed;
        wallet.UsedCodes.Add(fingerprint);
        wallet.Seeds += seeds = worth;
        return CodeResult.Yes;
    }

    /// <summary>How many codes there are, and their worth together.</summary>
    public static (int Codes, int Seeds) All => (Real.Count, Real.Values.Sum());
}
