namespace Riko.Core;

/// <summary>Something a bird can wear. Its pictures are look_{Id}.png and .json (art/pixel/bird_looks.py).</summary>
/// <param name="ForFriend">Riko's friend wears it, not Riko.</param>
/// <param name="Price">In seeds. 0: not for sale.</param>
/// <param name="Days">Not for sale: a present after this many days together.</param>
public sealed record ShopItem(string Id, string Name, bool ForFriend, int Price, string About, int Days = 0);

/// <summary>What the shop sells, and the rules for buying and wearing.</summary>
public static class Shop
{
    public const int Small = 300, Nice = 1000, Special = 3000;

    public static readonly IReadOnlyList<ShopItem> Items =
    [
        new("beanie", "Beanie", false, Small, "Warm ears, if he had any."),
        new("cap", "Cap", false, Small, "For very sporty naps."),
        new("round", "Round glasses", false, Small, "He looks twice as clever."),
        new("straw", "Straw hat", false, Nice, "Smells like summer."),
        new("sun", "Sunglasses", false, Nice, "Too cool to chirp."),
        new("grad", "Graduation cap", false, Special, "He studied hard. Next to you."),
        new("wizard", "Wizard hat", false, Special, "He can make snacks disappear."),
        new("crown", "Crown", false, 0, "Only time together can buy it.", Days: 30),

        new("flower", "Flower", true, Small, "Picked this morning."),
        new("bow", "Bow", true, Small, "Tied without any help."),
        new("rose", "Pink glasses", true, Small, "Everything looks a bit nicer."),
        new("beret", "Beret", true, Nice, "Time to paint something."),
        new("heart", "Heart glasses", true, Nice, "Somebody is in love."),
        new("sunhat", "Sun hat", true, Nice, "With a ribbon for the wind."),
        new("flowercrown", "Flower crown", true, Special, "A whole garden to go."),
        new("tiara", "Tiara", true, Special, "Royal from the start."),
    ];

    /// <summary>Things for his room (<see cref="RoomCatalog"/>), in the order of the shelves.</summary>
    public static IReadOnlyList<ShopItem> ForRoom => _forRoom ??= RoomCatalog.All.Where(f => f.Sold is not null).Select(f => f.Sold!).ToList();
    private static IReadOnlyList<ShopItem>? _forRoom;

    /// <summary>New feather colors, six for each bird. Id: feather_ or friend_feather_ and the color in <see cref="Feathers"/>.</summary>
    public static readonly IReadOnlyList<ShopItem> Colors =
    [
        new("feather_white", "White", false, Nice, "Like fresh snow."),
        new("feather_yellow", "Yellow", false, Nice, "A little sun with wings."),
        new("feather_cinnamon", "Cinnamon", false, Nice, "Warm like a cup of tea."),
        new("feather_pink", "Pink", false, Special, "He says it's salmon."),
        new("feather_mint", "Mint", false, Special, "Fresh. Very fresh."),
        new("feather_sky", "Sky blue", false, Special, "Hard to find in good weather."),

        new("friend_feather_gray", "Gray", true, Nice, "Now they match."),
        new("friend_feather_yellow", "Yellow", true, Nice, "Bright like a lemon."),
        new("friend_feather_cinnamon", "Cinnamon", true, Nice, "Cozy from beak to tail."),
        new("friend_feather_pink", "Pink", true, Special, "Her best mood, as a color."),
        new("friend_feather_mint", "Mint", true, Special, "Like the first leaves in spring."),
        new("friend_feather_sky", "Sky blue", true, Special, "The sky lent it to her."),
    ];

    /// <summary>The color of a bird's feathers for <see cref="Feathers"/>, or empty: its own.</summary>
    public static string ColorOf(ShopItem? item) => item?.Id[(item.Id.LastIndexOf('_') + 1)..] ?? "";

    public static ShopItem? Colored(WalletData wallet, bool friend) => Colors.FirstOrDefault(i => i.Id == (friend ? wallet.FriendFeathers : wallet.RikoFeathers));

    /// <summary>New feathers (only if they are yours and made for that bird), or its own again with null.</summary>
    public static bool Color(WalletData wallet, bool friend, ShopItem? item)
    {
        if (item is not null && (!Colors.Contains(item) || item.ForFriend != friend || !Owns(wallet, item))) return false;
        if (friend) wallet.FriendFeathers = item?.Id ?? "";
        else wallet.RikoFeathers = item?.Id ?? "";
        return true;
    }

    /// <summary>Something to wear.</summary>
    public static ShopItem? Find(string? id) => Items.FirstOrDefault(i => i.Id == id);

    /// <summary>The first day you met counts as day 1.</summary>
    public static int DaysTogether(DateTime firstMet, DateTime now) => Math.Max(1, (now.Date - firstMet.Date).Days + 1);

    public static bool Owns(WalletData wallet, ShopItem item) => wallet.Owned.Contains(item.Id);

    public static bool CanBuy(WalletData wallet, ShopItem item) => item.Price > 0 && !Owns(wallet, item) && wallet.Seeds >= item.Price;

    /// <summary>Pays, and it is yours for good. False: nothing happened.</summary>
    public static bool Buy(WalletData wallet, ShopItem item)
    {
        if (!CanBuy(wallet, item)) return false;
        wallet.Seeds -= item.Price;
        wallet.Owned.Add(item.Id);
        return true;
    }

    /// <summary>Presents you earned with time together and don't have yet. They are yours from now on.</summary>
    public static IReadOnlyList<ShopItem> TakePresents(WalletData wallet, int days)
    {
        var earned = Items.Concat(ForRoom).Where(i => i.Days > 0 && days >= i.Days && !Owns(wallet, i)).ToList();
        foreach (ShopItem item in earned) wallet.Owned.Add(item.Id);
        return earned;
    }

    /// <summary>What a bird wears, or null. One thing at a time.</summary>
    public static ShopItem? Wears(WalletData wallet, bool friend) => Find(friend ? wallet.FriendWears : wallet.RikoWears);

    /// <summary>Puts it on (only if it is yours and made for that bird), or takes everything off with null.</summary>
    public static bool Wear(WalletData wallet, bool friend, ShopItem? item)
    {
        if (item is not null && (!Items.Contains(item) || item.ForFriend != friend || !Owns(wallet, item))) return false;
        if (friend) wallet.FriendWears = item?.Id ?? "";
        else wallet.RikoWears = item?.Id ?? "";
        return true;
    }

    /// <summary>After reading the file: unknown things and clothes that aren't yours are taken off.</summary>
    public static void Repair(WalletData wallet)
    {
        wallet.Owned = (wallet.Owned ?? new()).Where(id => id is not null).Distinct().ToList();      // things from a newer Riko stay
        // For one evening the record player was in the shop. Now everybody has it: you get your seeds back.
        if (wallet.Owned.Remove(RoomCatalog.Player)) wallet.Seeds += Nice;
        if (Wears(wallet, false) is not { ForFriend: false } hat || !Owns(wallet, hat)) wallet.RikoWears = "";
        if (Wears(wallet, true) is not { ForFriend: true } bow || !Owns(wallet, bow)) wallet.FriendWears = "";
        if (Colored(wallet, false) is not { ForFriend: false } own || !Owns(wallet, own)) wallet.RikoFeathers = "";
        if (Colored(wallet, true) is not { ForFriend: true } hers || !Owns(wallet, hers)) wallet.FriendFeathers = "";
    }
}
