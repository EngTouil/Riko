using System.Text.Json;
using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class FurnitureTests
{
    private static readonly Func<Furniture, bool> Everything = _ => true, FirstDay = f => f.Sold is null && f.Gift is null && f.Id is not (RoomCatalog.Garden or RoomCatalog.LetterBox);

    private static void AllGood(RoomPlan plan)
    {
        foreach (var (p, f) in plan.Shown)
        {
            Assert.InRange(p.X, 0, RoomPlan.Width - f.W);
            Assert.True(p.Y + f.H <= RoomPlan.Height, f.Id);
            int feet = p.Y + f.H;
            switch (f.Zone)
            {
                case Zone.Rug: Assert.True(p.Y > RoomPlan.Floor, f.Id); break;
                case Zone.Wall:
                    Assert.True(p.Y >= 0 && feet < RoomPlan.Floor, f.Id);
                    var w = RoomPlan.Window;
                    Assert.False(p.X < w.X + w.W && p.X + f.W > w.X && p.Y < w.Y + w.H && feet > w.Y, f.Id + " over the window");
                    break;
                case Zone.Ceiling: Assert.Equal(0, p.Y); break;
                case Zone.Floor: Assert.InRange(feet, 64, 70); break;
                case Zone.Small:
                    bool held = plan.Shown.Any(o => o.Thing.Top != default && plan.RidersOn(o.Thing.Id).Contains(p));
                    Assert.True(held || feet is >= 64 and <= 70, f.Id + " floats");
                    break;
            }
        }
        Assert.Contains(plan.Shown, t => t.Thing.Use == RoomUse.Perch);
        Assert.NotNull(plan.Where(RoomCatalog.Bowl));
        var all = plan.Layout.Things.Select(t => t.Id).Concat(plan.Layout.Box).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void Thirty_nine_things_on_three_shelves()
    {
        Assert.Equal(39, Shop.ForRoom.Count);
        Assert.Equal([11, 13, 15], Shop.ForRoom.GroupBy(i => RoomCatalog.ShelfOf(RoomCatalog.Find(i.Id)!)).OrderBy(g => g.Key).Select(g => g.Count()));
        Assert.Equal("f_perch_gold", Assert.Single(Shop.ForRoom, i => i.Price == 0).Id);
        Assert.Equal(60, Shop.ForRoom.Single(i => i.Price == 0).Days);
        Assert.All(Shop.ForRoom.Take(8), i => Assert.True(RoomPlan.IsPaint(RoomCatalog.Find(i.Id)!)));
        Assert.Empty(Shop.ForRoom.Select(i => i.Id).Intersect(Shop.Items.Select(i => i.Id)));
        Assert.False(Shop.Wear(new WalletData { Owned = ["f_ball"] }, false, RoomCatalog.Find("f_ball")!.Sold));      // not a hat
    }

    [Fact]
    public void The_first_room_looks_like_before()
    {
        var plan = new RoomPlan(new RoomLayout(), f => f.Sold is null);
        Assert.Empty(plan.InBox);
        foreach (var (p, f) in plan.Shown) Assert.Equal((f.Id, f.Home.X, f.Home.Y), (p.Id, p.X, p.Y));
        AllGood(plan);
    }

    [Fact]
    public void Everybody_has_a_record_player_and_a_bought_one_is_paid_back()
    {
        Assert.NotNull(new RoomPlan(new RoomLayout(), FirstDay).Where(RoomCatalog.Player));
        Assert.Equal(13, new HomeData().RecordVolume);                   // quiet, so nobody jumps
        var wallet = new WalletData { Seeds = 50, Owned = ["f_player", "f_ball"] };
        wallet.Repair();
        wallet.Repair();
        Assert.Equal(1050, wallet.Seeds);
        Assert.Equal(["f_ball"], wallet.Owned);
        // One that already stands somewhere stays there.
        var layout = new RoomLayout();
        new RoomPlan(layout, Everything).Put("f_player", 3, 40);
        int x = layout.Things.Find(p => p.Id == "f_player")!.X;
        Assert.Equal(x, new RoomPlan(layout, FirstDay).Where("f_player")!.X);
    }

    [Fact]
    public void Bought_things_wait_in_the_box_and_gifts_come_by_themselves()
    {
        var layout = new RoomLayout();
        _ = new RoomPlan(layout, FirstDay);
        var later = new RoomPlan(layout, f => FirstDay(f) || f.Id is "f_ball" or "cushion");
        Assert.Equal("f_ball", Assert.Single(later.InBox).Id);
        Assert.NotNull(later.Where("cushion"));
    }

    [Fact]
    public void Small_things_fall_until_something_holds_them()
    {
        var plan = new RoomPlan(new RoomLayout(), f => FirstDay(f) || f.Id == "f_ball");
        Assert.Equal(31 - 9, plan.Put("f_ball", 172, 3)!.Y);             // the shelf
        Assert.Equal(39 - 9, plan.Put("f_ball", 155, 30)!.Y);            // the wardrobe
        Assert.InRange(plan.Put("f_ball", 60, 5)!.Y + 9, 64, 70);        // the floor
    }

    [Fact]
    public void What_stands_on_the_shelf_moves_with_it_and_falls_without_it()
    {
        var plan = new RoomPlan(new RoomLayout(), f => FirstDay(f) || f.Id == "f_ball");
        PlacedThing ball = plan.Put("f_ball", 172, 10)!, shelf = plan.Where("shelf")!;
        int dx = ball.X - shelf.X, dy = ball.Y - shelf.Y;
        plan.Put("shelf", 110, 20);
        Assert.Equal((dx, dy), (ball.X - shelf.X, ball.Y - shelf.Y));
        Assert.True(plan.PutAway("shelf"));
        Assert.InRange(ball.Y + 9, 64, 70);
        AllGood(plan);
    }

    [Fact]
    public void One_perch_and_the_bowl_always_stay()
    {
        var plan = new RoomPlan(new RoomLayout(), f => FirstDay(f) || f.Id == "f_perch_branch");
        Assert.False(plan.PutAway("bowl"));
        Assert.False(plan.PutAway("perch"));
        Assert.NotNull(plan.Put("f_perch_branch", 10, 40));
        Assert.True(plan.PutAway("perch"));
        Assert.False(plan.PutAway("f_perch_branch"));
    }

    [Fact]
    public void Nothing_hides_more_than_half_of_something_else()
    {
        var plan = new RoomPlan(new RoomLayout(), FirstDay);
        plan.PutAway(RoomCatalog.Player);                                // it stands there on the first day
        plan.Put("wardrobe", 40, 40);
        PlacedThing perch = plan.Put("perch", 40, 40)!, wardrobe = plan.Where("wardrobe")!;
        int shared = Math.Min(perch.X + 28, wardrobe.X + 17) - Math.Max(perch.X, wardrobe.X);
        Assert.InRange(shared, 0, 8);
        Assert.InRange(Math.Abs(perch.X - 40), 1, 20);                   // and it stays near where you let go
    }

    [Fact]
    public void In_front_and_behind()
    {
        var plan = new RoomPlan(new RoomLayout(), FirstDay);
        plan.Move("lamp", front: true);
        Assert.Equal("lamp", plan.Shown.Last().Thing.Id);
        plan.Move("lamp", front: false);
        Assert.Equal("lamp", plan.Shown.First(t => t.Thing.Zone is Zone.Floor or Zone.Small).Thing.Id);
        plan.Move("rug", front: true);
        Assert.Equal("rug", plan.Shown.First().Thing.Id);                // a rug never lies on a lamp
    }

    [Fact]
    public void Walls_and_floors_only_when_they_are_yours()
    {
        var plan = new RoomPlan(new RoomLayout(), f => FirstDay(f) || f.Id == "f_wall_logs");
        Assert.True(plan.Paint("f_wall_logs"));
        Assert.False(plan.Paint("f_floor_dark"));
        Assert.False(plan.Paint("lamp"));
        Assert.Equal(("f_wall_logs", "room_floor"), (plan.Wall.Id, plan.Boards.Id));
        Assert.False(plan.Paint("f_bowl_gold"));
        var rich = new RoomPlan(new RoomLayout(), Everything);
        Assert.True(rich.Paint("f_bowl_gold") && rich.Paint("f_curtain_rose"));
        Assert.Equal(("f_bowl_gold", "f_curtain_rose", "room_wall"), (rich.Bowl.Id, rich.Curtains.Id, rich.Wall.Id));
        Assert.NotNull(rich.Where("bowl"));                              // still the same bowl in the same place
        plan.StartAgain();
        Assert.Equal("room_wall", plan.Wall.Id);
    }

    [Fact]
    public void Ten_thousand_wild_moves_never_break_the_room()
    {
        var rng = new Random(7);
        var plan = new RoomPlan(new RoomLayout(), Everything);
        var movable = RoomCatalog.All.Where(f => !RoomPlan.IsPaint(f)).ToList();
        for (int i = 0; i < 10_000; i++)
        {
            Furniture thing = movable[rng.Next(movable.Count)];
            switch (rng.Next(6))
            {
                case 0: plan.PutAway(thing.Id); break;
                case 1: plan.Move(thing.Id, rng.Next(2) == 0); break;
                default: plan.Put(thing.Id, rng.Next(-50, 250), rng.Next(-50, 120)); break;
            }
            if (i % 20 == 0) AllGood(plan);
        }
        AllGood(plan);
        Assert.Equal(movable.Count, plan.Layout.Things.Count + plan.Layout.Box.Count);
    }

    [Fact]
    public void A_broken_file_becomes_a_good_room()
    {
        string json = """{"Room":{"Things":[null,{"Id":"nonsense"},{"Id":"lamp","X":999999,"Y":-7},{"Id":"lamp"},{"Id":"f_wall_logs"}],"Box":["bowl","perch","lamp",null,"x"],"Wall":"lamp","Floor":null}}""";
        HomeData home = JsonSerializer.Deserialize<HomeData>(json)!;
        var plan = new RoomPlan(home.Room, FirstDay);
        AllGood(plan);
        Assert.Equal("room_wall", plan.Wall.Id);
        Assert.NotNull(plan.Where("perch"));
        Assert.Equal(RoomPlan.Width - 20, plan.Where("lamp")!.X);
    }

    [Fact]
    public void Two_lamps_are_brighter_than_one_and_far_away_it_stays_darker()
    {
        LampSpec lamp = RoomCatalog.Find("lamp")!.Lamp!, lantern = RoomCatalog.Find("f_lantern")!.Lamp!;
        var one = new float[196 * 74];
        var two = new float[196 * 74];
        LampLight.Fill(one, 196, 74, [(148, 24, lamp)]);
        LampLight.Fill(two, 196, 74, [(148, 24, lamp), (30, 60, lantern)]);
        for (int i = 0; i < one.Length; i++) Assert.InRange(two[i], 0f, one[i]);
        Assert.True(one[24 * 196 + 148] < 0.05 && one[24 * 196 + 30] > 0.6);
        Assert.True(two[60 * 196 + 30] < one[60 * 196 + 30] * 0.3);
        LampLight.Fill(one, 196, 74, []);
        Assert.All(one, left => Assert.Equal(1f, left));
    }
}
