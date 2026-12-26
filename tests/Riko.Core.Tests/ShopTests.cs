using System.Text.Json;
using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class ShopTests
{
    private static ShopItem Item(string id) => Shop.Find(id)!;

    [Fact]
    public void Eight_things_for_each_bird_and_no_name_twice()
    {
        Assert.Equal(8, Shop.Items.Count(i => i.ForFriend));
        Assert.Equal(8, Shop.Items.Count(i => !i.ForFriend));
        Assert.Equal(16, Shop.Items.Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void Only_the_crown_is_not_for_sale() => Assert.Equal("crown", Assert.Single(Shop.Items, i => i.Price == 0).Id);

    [Fact]
    public void Buying_costs_seeds_once()
    {
        var wallet = new WalletData { Seeds = 700 };
        Assert.True(Shop.Buy(wallet, Item("beanie")));
        Assert.Equal(400, wallet.Seeds);
        Assert.False(Shop.Buy(wallet, Item("beanie")));       // already yours
        Assert.False(Shop.Buy(wallet, Item("straw")));        // too expensive
        Assert.False(Shop.Buy(wallet, Item("crown")));        // not for sale, whatever you have
        Assert.Equal(400, wallet.Seeds);
        Assert.Equal(["beanie"], wallet.Owned);
    }

    [Fact]
    public void The_exact_price_is_enough()
    {
        var wallet = new WalletData { Seeds = 300 };
        Assert.True(Shop.Buy(wallet, Item("flower")));
        Assert.Equal(0, wallet.Seeds);
    }

    [Fact]
    public void The_crown_comes_after_30_days_and_only_once()
    {
        var wallet = new WalletData();
        DateTime met = new(2026, 12, 1, 22, 0, 0);
        Assert.Empty(Shop.TakePresents(wallet, Shop.DaysTogether(met, new(2026, 12, 29, 23, 0, 0))));
        Assert.Equal("crown", Assert.Single(Shop.TakePresents(wallet, Shop.DaysTogether(met, new(2026, 12, 30, 0, 5, 0)))).Id);
        Assert.Empty(Shop.TakePresents(wallet, 59));
        Assert.Equal("f_perch_gold", Assert.Single(Shop.TakePresents(wallet, 60)).Id);       // for his room
        Assert.Empty(Shop.TakePresents(wallet, 400));
        Assert.True(Shop.Wear(wallet, false, Item("crown")));
    }

    [Fact]
    public void A_bird_wears_one_thing_and_only_its_own()
    {
        var wallet = new WalletData { Seeds = 5000 };
        Shop.Buy(wallet, Item("beanie"));
        Shop.Buy(wallet, Item("round"));
        Shop.Buy(wallet, Item("bow"));
        Assert.True(Shop.Wear(wallet, false, Item("beanie")));
        Assert.True(Shop.Wear(wallet, false, Item("round")));
        Assert.Equal("round", Shop.Wears(wallet, false)!.Id);
        Assert.False(Shop.Wear(wallet, false, Item("bow")));       // hers
        Assert.False(Shop.Wear(wallet, false, Item("wizard")));    // not yours yet
        Assert.True(Shop.Wear(wallet, true, Item("bow")));
        Assert.True(Shop.Wear(wallet, false, null));
        Assert.Null(Shop.Wears(wallet, false));
        Assert.Equal("bow", Shop.Wears(wallet, true)!.Id);
    }

    [Fact]
    public void Seeds_from_before_the_shop_still_open()
    {
        var wallet = JsonSerializer.Deserialize<WalletData>("""{ "Seeds": 640, "EarnedToday": 12, "UsedCodes": ["x"] }""")!;
        wallet.Repair();
        Assert.Equal(640, wallet.Seeds);
        Assert.Empty(wallet.Owned);
        Assert.Null(Shop.Wears(wallet, false));
    }

    [Fact]
    public void A_broken_file_never_dresses_a_bird_in_something_wrong()
    {
        var wallet = new WalletData { Owned = ["beanie", "beanie", null!, "from-the-future"], RikoWears = "crown", FriendWears = "beanie" };
        wallet.Repair();
        Assert.Equal(["beanie", "from-the-future"], wallet.Owned);
        Assert.Equal(("", ""), (wallet.RikoWears, wallet.FriendWears));
        wallet = new WalletData { Owned = null!, RikoWears = null!, FriendWears = null! };
        wallet.Repair();
        Assert.Empty(wallet.Owned);
    }

    [Fact]
    public void Every_thing_has_its_pictures_for_every_pose()
    {
        string assets = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(assets, "assets", "birds"))) assets = Path.GetDirectoryName(assets) ?? throw new InvalidOperationException("no assets folder");
        assets = Path.Combine(assets, "assets");
        using FileStream birds = File.OpenRead(Path.Combine(assets, "birds", "birds.json"));
        var poses = SpriteManifest.Load(birds).Animations.Keys.Where(n => !n.EndsWith("_night") && !n.EndsWith("_party")).ToList();
        foreach (ShopItem item in Shop.Items)
        {
            string file = Path.Combine(assets, "looks", $"look_{item.Id}");
            Assert.True(File.Exists(file + ".png"), item.Id);
            using FileStream look = File.OpenRead(file + ".json");
            var names = SpriteManifest.Load(look).Animations.Keys.ToHashSet();
            foreach (string pose in poses.Where(p => p.StartsWith("friend_") == item.ForFriend)) Assert.Contains($"{pose}_{item.Id}", names);
            Assert.Equal(poses.Count(p => p.StartsWith("friend_") == item.ForFriend), names.Count);
        }
    }

    [Fact]
    public void Feathers_are_bought_like_clothes_and_worn_next_to_them()
    {
        var wallet = new WalletData { Seeds = 5000 };
        ShopItem pink = Shop.Colors.Single(i => i.Id == "feather_pink"), hers = Shop.Colors.Single(i => i.Id == "friend_feather_gray");
        Assert.False(Shop.Color(wallet, false, pink));                    // not yours yet
        Assert.True(Shop.Buy(wallet, pink) && Shop.Buy(wallet, hers) && Shop.Buy(wallet, Item("beanie")));
        Assert.False(Shop.Color(wallet, true, pink));                     // not hers
        Assert.False(Shop.Wear(wallet, false, pink));                     // not a hat
        Assert.True(Shop.Color(wallet, false, pink) && Shop.Color(wallet, true, hers) && Shop.Wear(wallet, false, Item("beanie")));
        wallet.Repair();
        Assert.Equal(("pink", "gray", "beanie"), (Shop.ColorOf(Shop.Colored(wallet, false)), Shop.ColorOf(Shop.Colored(wallet, true)), wallet.RikoWears));
        Assert.True(Shop.Color(wallet, false, null));
        Assert.Null(Shop.Colored(wallet, false));
        wallet.RikoFeathers = "friend_feather_gray";
        wallet.FriendFeathers = "nonsense";
        wallet.Repair();
        Assert.Equal(("", ""), (wallet.RikoFeathers, wallet.FriendFeathers));
    }

    [Fact]
    public void Every_color_exists_and_changes_only_feathers()
    {
        Assert.Equal(12, Shop.Colors.Count);
        foreach (ShopItem item in Shop.Colors)
        {
            var map = Feathers.Map(item.ForFriend, Shop.ColorOf(item));
            Assert.All(map.Values, c => Assert.InRange(c, 0u, 0xFFFFFFu));
            foreach (uint kept in new uint[] { 0xFFD628, 0xFFD629, 0xEE6838, 0xF6E8A8, 0x24242C, 0xF49C4A }) Assert.False(map.ContainsKey(kept));
        }
        Assert.Equal(0xFDE5EBu, Feathers.Map(false, "pink")[0xE4E4EA]);
    }
}
