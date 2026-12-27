namespace Riko.Core;

/// <summary>Where a thing in Riko's room belongs. Small things may also stand on top of a shelf, a wardrobe or a fireplace.</summary>
public enum Zone { Wallpaper, Boards, Curtains, Bowl, Rug, Wall, Ceiling, Floor, Small }

/// <summary>What Riko does with it.</summary>
public enum RoomUse { Nothing, Perch, Bed, Swing, Horse, Mirror, Bowl, Ball, Bell, Light, Fire, Wardrobe, Clock, Picture, Plant, Bath, Tank, Tv, Train, Stars, Music, Letters }

/// <summary>A light. The numbers are in small pixels, from the left top corner of its thing.</summary>
/// <param name="Near">How dark it stays right at the lamp (0: bright, 1: as dark as without it).</param>
/// <param name="Far">How dark it stays where its light ends.</param>
public sealed record LampSpec(double X, double Y, double Reach, double Near, double Far, string Glow, int GlowX, int GlowY);

/// <summary>One thing for Riko's room. The art is in assets/furniture and assets/room.</summary>
public sealed record Furniture(string Id, string Name, Zone Zone, int W, int H, string Picture)
{
    /// <summary>How it is sold, or null: Riko had it from the start, or it comes with your friendship.</summary>
    public ShopItem? Sold { get; init; }
    public RoomGift? Gift { get; init; }
    public RoomUse Use { get; init; }
    /// <summary>Where his feet are when he sits on it.</summary>
    public (int X, int Y) Seat { get; init; }
    /// <summary>Small things can stand here: from X to X, at this height. (0, 0, 0): nowhere.</summary>
    public (int From, int To, int Y) Top { get; init; }
    public LampSpec? Lamp { get; init; }
    /// <summary>Where it stands at first.</summary>
    public (int X, int Y) Home { get; init; }
}

/// <summary>Everything that can be in the room.</summary>
public static class RoomCatalog
{
    public const string PlainWall = "room_wall", PlainFloor = "room_floor", PlainCurtains = "room_curtains", PlainBowl = "bowl_blue", Bowl = "bowl", Garden = "garden", Player = "f_player", LetterBox = "s_letterbox", OldPerch = "perch";

    public static readonly IReadOnlyList<Furniture> All =
    [
        // What was always here.
        new(PlainWall, "First wallpaper", Zone.Wallpaper, 196, 58, "room_wall"),
        new(PlainFloor, "First floor", Zone.Boards, 196, 16, "room_floor"),
        new(PlainCurtains, "First curtains", Zone.Curtains, 88, 58, "room_curtains"),
        new(PlainBowl, "First bowl", Zone.Bowl, 14, 6, "bowl"),
        new("rug", "Pink rug", Zone.Rug, 63, 11, "room_rug") { Home = (74, 62) },
        new("shelf", "Book shelf", Zone.Wall, 33, 15, "room_shelf") { Top = (11, 32, 9), Seat = (19, 9), Home = (158, 22) },
        new("picture", "Riko's portrait", Zone.Wall, 15, 12, "room_picture") { Use = RoomUse.Picture, Home = (74, 12) },
        new("mirror", "Mirror", Zone.Floor, 13, 27, "mirror") { Use = RoomUse.Mirror, Gift = RoomGift.Mirror, Home = (68, 41) },
        new("plant", "House plant", Zone.Small, 16, 21, "plant") { Use = RoomUse.Plant, Home = (3, 46) },
        new(Garden, "Garden plant", Zone.Small, 20, 37, "pot") { Use = RoomUse.Plant, Home = (169, -6) },
        new("wardrobe", "Wardrobe", Zone.Floor, 17, 29, "wardrobe") { Use = RoomUse.Wardrobe, Top = (0, 16, 0), Home = (152, 39) },
        new(OldPerch, "Perch", Zone.Floor, 28, 32, "perch") { Use = RoomUse.Perch, Seat = (14, 0), Home = (86, 36) },
        new("lamp", "Floor lamp", Zone.Floor, 20, 54, "lamp") { Use = RoomUse.Light, Lamp = new(10, 11, 105, 8 / 255.0, 168 / 255.0, "glow", -32, -13), Home = (138, 13) },
        new("swing", "Swing", Zone.Ceiling, 18, 33, "swing") { Use = RoomUse.Swing, Seat = (9, 29), Gift = RoomGift.Swing, Home = (116, 0) },
        new("cushion", "Cushion", Zone.Floor, 18, 6, "cushion") { Use = RoomUse.Bed, Seat = (9, 2), Gift = RoomGift.Cushion, Home = (170, 62) },
        new(Bowl, "Bowl", Zone.Floor, 14, 6, "bowl") { Use = RoomUse.Bowl, Home = (120, 62) },

        new(Player, "Record player", Zone.Floor, 26, 30, "f_player") { Use = RoomUse.Music, Home = (40, 38) },
        // It comes with the first letter.
        new(LetterBox, "Letter box", Zone.Small, 14, 11, "s_letterbox") { Use = RoomUse.Letters, Home = (153, 28) },

        // The shop. Walls and floors:
        Sell("f_wall_sage", "Green stripes", Zone.Wallpaper, 196, 58, Shop.Small, "Calm, like a garden in the morning."),
        Sell("f_floor_light", "Light boards", Zone.Boards, 196, 16, Shop.Small, "Bright and a little bit creaky."),
        Sell("f_floor_dark", "Dark boards", Zone.Boards, 196, 16, Shop.Small, "Hides every crumb."),
        Sell("f_wall_leaves", "Little flowers", Zone.Wallpaper, 196, 58, Shop.Nice, "He counted them. Twice."),
        Sell("f_wall_panels", "Wooden panels", Zone.Wallpaper, 196, 58, Shop.Nice, "Smells like a forest."),
        Sell("f_floor_herring", "Zigzag floor", Zone.Boards, 196, 16, Shop.Nice, "Walking on it feels fancy."),
        Sell("f_wall_logs", "Log cabin", Zone.Wallpaper, 196, 58, Shop.Special, "All that's missing is snow."),
        Sell("f_floor_parquet", "Old parquet", Zone.Boards, 196, 16, Shop.Special, "Like in a tiny castle."),

        Sell("f_curtain_cream", "Cream curtains", Zone.Curtains, 88, 58, Shop.Small, "The morning light likes them."),
        Sell("f_curtain_rose", "Rose curtains", Zone.Curtains, 88, 58, Shop.Nice, "A bit fancy. He approves."),
        Sell("f_curtain_checks", "Picnic curtains", Zone.Curtains, 88, 58, Shop.Nice, "Now he is always hungry."),

        // Big things:
        Sell("f_lantern", "Lantern", Zone.Small, 11, 15, Shop.Small, "A small light for small nights.") with { Use = RoomUse.Light, Lamp = new(5, 9, 52, 0.16, 0.94, "f_glow_lantern", -23, -15), Home = (24, 53) },
        Sell("f_nest", "Woven nest", Zone.Floor, 26, 11, Shop.Small, "He says it's perfect inside.") with { Use = RoomUse.Bed, Seat = (13, 7), Home = (30, 57) },
        Sell("f_pendant", "Hanging lamp", Zone.Ceiling, 25, 29, Shop.Nice, "Warm light from above.") with { Use = RoomUse.Light, Lamp = new(12, 25, 100, 0.05, 0.72, "f_glow_pendant", -36, 2), Home = (91, 0) },
        Sell("f_perch_branch", "Branch perch", Zone.Floor, 32, 36, Shop.Nice, "It still grows leaves.") with { Use = RoomUse.Perch, Seat = (14, 0), Home = (100, 32) },
        Sell("f_swing_ring", "Ring swing", Zone.Ceiling, 25, 36, Shop.Nice, "Round and round. Well, back and forth.") with { Use = RoomUse.Swing, Seat = (12, 29), Home = (80, 0) },
        Sell("f_bed", "Wooden bed", Zone.Floor, 38, 22, Shop.Special, "With a real blanket.") with { Use = RoomUse.Bed, Seat = (20, 10), Home = (24, 46) },
        Sell("f_fire", "Fireplace", Zone.Floor, 40, 38, Shop.Special, "Crackles, and lights the room.") with { Use = RoomUse.Fire, Top = (0, 39, 2), Lamp = new(20, 26, 88, 0.06, 0.82, "f_glow_fire", -32, -14), Home = (76, 30) },
        Sell("f_perch_gold", "Golden perch", Zone.Floor, 28, 34, 0, "Only time together can buy it.", days: 60) with { Use = RoomUse.Perch, Seat = (14, 2), Home = (100, 34) },

        Sell("f_hangplant", "Hanging plant", Zone.Ceiling, 15, 21, Shop.Small, "It grows down. He looked twice.") with { Use = RoomUse.Plant, Home = (96, 0) },
        Sell("f_sunflower", "Sunflower", Zone.Floor, 15, 29, Shop.Nice, "The seeds are not for eating. Yet.") with { Use = RoomUse.Plant, Home = (22, 39) },
        Sell("f_bath", "Bird bath", Zone.Floor, 30, 24, Shop.Nice, "Splish, splash, clean bird.") with { Use = RoomUse.Bath, Seat = (15, 6), Home = (30, 44) },
        Sell("f_train", "Toy train", Zone.Floor, 30, 11, Shop.Nice, "Next stop: the other wall.") with { Use = RoomUse.Train, Home = (40, 58) },
        Sell("f_telescope", "Telescope", Zone.Floor, 24, 30, Shop.Special, "For birds who dream of the moon.") with { Use = RoomUse.Stars, Home = (76, 38) },

        // Little things:
        Sell("f_bowl_wood", "Wooden bowl", Zone.Bowl, 14, 6, Shop.Small, "Snacks taste like a forest."),
        Sell("f_bowl_flower", "Flower bowl", Zone.Bowl, 14, 6, Shop.Nice, "Dinner in the garden."),
        Sell("f_bowl_gold", "Golden bowl", Zone.Bowl, 14, 6, Shop.Special, "Same seeds. Better seeds."),
        Sell("f_ball", "Ball", Zone.Small, 9, 9, Shop.Small, "It always rolls away.") with { Use = RoomUse.Ball, Home = (60, 60) },
        Sell("f_rug_braid", "Round rug", Zone.Rug, 48, 11, Shop.Small, "Warm feet, happy bird.") with { Home = (18, 62) },
        Sell("f_pic_hills", "Mountains", Zone.Wall, 23, 17, Shop.Small, "One day he will fly there.") with { Use = RoomUse.Picture, Home = (92, 10) },
        Sell("f_bell", "Bell", Zone.Small, 11, 15, Shop.Nice, "Ding! He is very proud of it.") with { Use = RoomUse.Bell, Home = (110, 53) },
        Sell("f_rug_stripes", "Striped rug", Zone.Rug, 84, 12, Shop.Nice, "Somebody wove it by hand.") with { Home = (62, 61) },
        Sell("f_pic_friends", "Best friends", Zone.Wall, 21, 24, Shop.Nice, "Two birds, one branch.") with { Use = RoomUse.Picture, Home = (118, 10) },
        Sell("f_cactus", "Cactus", Zone.Small, 12, 19, Shop.Small, "No hugs, please.") with { Use = RoomUse.Plant, Home = (46, 49) },
        Sell("f_wallshelf", "Wall shelf", Zone.Wall, 38, 8, Shop.Small, "Room for more little things.") with { Top = (0, 37, 0), Seat = (19, 0), Home = (92, 32) },
        Sell("f_tank", "Fish tank", Zone.Small, 26, 20, Shop.Special, "Two fish. They never blink.") with { Use = RoomUse.Tank, Home = (30, 48) },
        Sell("f_tv", "Tiny TV", Zone.Small, 20, 20, Shop.Special, "One channel: a worm.") with { Use = RoomUse.Tv, Lamp = new(8, 11, 40, 0.3, 0.97, "f_glow_tv", -14, -6), Home = (34, 48) },
        Sell("f_horse", "Rocking horse", Zone.Floor, 23, 18, Shop.Special, "Giddy up!") with { Use = RoomUse.Horse, Seat = (12, 8), Home = (60, 50) },
        Sell("f_clock", "Cuckoo clock", Zone.Wall, 17, 27, Shop.Special, "Shows the real time.") with { Use = RoomUse.Clock, Home = (96, 8) },
    ];

    private static Furniture Sell(string id, string name, Zone zone, int w, int h, int price, string about, int days = 0) =>
        new(id, name, zone, w, h, id) { Sold = new ShopItem(id, name, false, price, about, days) };

    /// <summary>On which shelf of the shop: 0 the room itself, 1 big things, 2 little things.</summary>
    public static int ShelfOf(Furniture thing) => thing.Zone switch { Zone.Wallpaper or Zone.Boards or Zone.Curtains => 0, Zone.Floor or Zone.Ceiling => 1, _ => 2 };

    private static readonly Dictionary<string, Furniture> ById = All.ToDictionary(f => f.Id);

    public static Furniture? Find(string? id) => id is not null && ById.TryGetValue(id, out Furniture? thing) ? thing : null;
}

/// <summary>A thing and its place: the left top corner, in small pixels.</summary>
public sealed class PlacedThing
{
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}

/// <summary>How you arranged the room. Saved in home.json.</summary>
public sealed class RoomLayout
{
    /// <summary>From behind to in front.</summary>
    public List<PlacedThing> Things { get; set; } = new();
    /// <summary>Put away in the box.</summary>
    public List<string> Box { get; set; } = new();
    public string Wall { get; set; } = RoomCatalog.PlainWall;
    public string Floor { get; set; } = RoomCatalog.PlainFloor;
    public string Curtains { get; set; } = RoomCatalog.PlainCurtains;
    /// <summary>How his bowl looks. It is always the same bowl, in the same place.</summary>
    public string Bowl { get; set; } = RoomCatalog.PlainBowl;
}

/// <summary>
/// The rules of the room. You put things where you like, but sensibly: rugs lie on the floor, pictures hang on the
/// wall, swings hang from the ceiling, and small things fall down until something holds them.
/// </summary>
public sealed class RoomPlan
{
    public const int Width = 196, Height = 74, Floor = 58;
    private const int HighFeet = 64, LowFeet = 70;                      // where things stand on the floor
    private const double MostCovered = 0.5;                             // half of every thing stays visible
    public static readonly (int X, int Y, int W, int H) Window = (19, 2, 54, 42);

    private readonly RoomLayout _layout;
    private readonly Func<Furniture, bool> _has;

    /// <param name="has">Is it Riko's? (bought, or a gift he already got)</param>
    public RoomPlan(RoomLayout layout, Func<Furniture, bool> has)
    {
        _layout = layout;
        _has = has;
        Repair();
        foreach (var (p, thing) in Shown.ToList())
            if (Lost(p, thing) && Put(p.Id, p.X, p.Y) is null) { _layout.Things.Remove(p); _layout.Box.Add(p.Id); }
        MeetNewThings();
    }

    /// <summary>In the air, or over the window: that only comes from a broken file, or from a shelf that is gone.</summary>
    private bool Lost(PlacedThing p, Furniture thing) => thing.Zone switch
    {
        Zone.Small => p.Y + thing.H is < HighFeet or > LowFeet && !Shown.Any(o => Holds(o.Place, o.Thing, p.X, p.Y + thing.H, thing)),
        Zone.Wall => Shared(p.X, thing.W, Window.X, Window.W) > 0 && Shared(p.Y, thing.H, Window.Y, Window.H) > 0,
        _ => false,
    };

    public RoomLayout Layout => _layout;

    /// <summary>Everything you see, in the order it is drawn.</summary>
    public IEnumerable<(PlacedThing Place, Furniture Thing)> Shown =>
        _layout.Things.Select(p => (Place: p, Thing: RoomCatalog.Find(p.Id)!)).Where(t => _has(t.Thing)).OrderBy(t => Layer(t.Thing));

    /// <summary>What waits in the box.</summary>
    public IEnumerable<Furniture> InBox => _layout.Box.Select(id => RoomCatalog.Find(id)!).Where(_has);

    public Furniture Wall => RoomCatalog.Find(_layout.Wall)!;
    public Furniture Boards => RoomCatalog.Find(_layout.Floor)!;
    public Furniture Curtains => RoomCatalog.Find(_layout.Curtains)!;
    public Furniture Bowl => RoomCatalog.Find(_layout.Bowl)!;

    /// <summary>The wallpaper, floor, curtains or bowl in use.</summary>
    public Furniture InUse(Zone paint) => paint switch { Zone.Wallpaper => Wall, Zone.Boards => Boards, Zone.Curtains => Curtains, _ => Bowl };
    public PlacedThing? Where(string id) => _layout.Things.Find(p => p.Id == id && _has(RoomCatalog.Find(id)!));

    private static int Layer(Furniture thing) => thing.Zone switch { Zone.Rug => 0, Zone.Wall => 1, Zone.Ceiling => 2, _ => 3 };

    // ------------------------------------------------------------------ changing it

    /// <summary>
    /// Puts it as near as possible to this place, and takes along what stands on it. Null: there is no room for it, and
    /// nothing changed.
    /// </summary>
    public PlacedThing? Put(string id, int x, int y)
    {
        if (RoomCatalog.Find(id) is not { } thing || !_has(thing) || IsPaint(thing)) return null;
        PlacedThing? old = Where(id);
        var riders = old is null ? new() : RidersOf(old, thing);
        if (Fit(thing, x, y, riders) is not { } spot) return null;
        PlacedThing place = old ?? new PlacedThing { Id = id };
        int dx = spot.X - place.X, dy = spot.Y - place.Y;
        (place.X, place.Y) = spot;
        if (old is null)
        {
            _layout.Box.Remove(id);
            _layout.Things.Add(place);
        }
        foreach (PlacedThing rider in riders)
        {
            rider.X = Math.Clamp(rider.X + dx, 0, Width - RoomCatalog.Find(rider.Id)!.W);
            rider.Y += dy;
        }
        return place;
    }

    /// <summary>There is always a perch, and the bowl.</summary>
    public bool CanPutAway(string id) =>
        Where(id) is not null && id != RoomCatalog.Bowl &&
        (RoomCatalog.Find(id)!.Use != RoomUse.Perch || Shown.Count(t => t.Thing.Use == RoomUse.Perch) > 1);

    /// <summary>Into the box. What stood on it falls down.</summary>
    public bool PutAway(string id)
    {
        if (!CanPutAway(id)) return false;
        PlacedThing place = Where(id)!;
        var riders = RidersOf(place, RoomCatalog.Find(id)!);
        _layout.Things.Remove(place);
        _layout.Box.Add(id);
        foreach (PlacedThing rider in riders)
            if (Put(rider.Id, rider.X, rider.Y) is null)
            {
                _layout.Things.Remove(rider);
                _layout.Box.Add(rider.Id);
            }
        return true;
    }

    /// <summary>In front of its neighbors, or behind them.</summary>
    public void Move(string id, bool front)
    {
        if (Where(id) is not { } place) return;
        _layout.Things.Remove(place);
        if (front) _layout.Things.Add(place);
        else _layout.Things.Insert(0, place);
    }

    /// <summary>A new wallpaper, floor, curtains or bowl.</summary>
    public bool Paint(string id)
    {
        if (RoomCatalog.Find(id) is not { } thing || !_has(thing) || !IsPaint(thing)) return false;
        switch (thing.Zone)
        {
            case Zone.Wallpaper: _layout.Wall = id; break;
            case Zone.Boards: _layout.Floor = id; break;
            case Zone.Curtains: _layout.Curtains = id; break;
            default: _layout.Bowl = id; break;
        }
        return true;
    }

    /// <summary>The room of the first day again. What you bought goes into the box.</summary>
    public void StartAgain()
    {
        _layout.Things.Clear();
        _layout.Box.Clear();
        _layout.Wall = RoomCatalog.PlainWall;
        _layout.Floor = RoomCatalog.PlainFloor;
        _layout.Curtains = RoomCatalog.PlainCurtains;
        _layout.Bowl = RoomCatalog.PlainBowl;
        MeetNewThings();
    }

    public static bool IsPaint(Furniture thing) => thing.Zone is Zone.Wallpaper or Zone.Boards or Zone.Curtains or Zone.Bowl;

    // ------------------------------------------------------------------ the rules

    /// <summary>Things standing on top of this one.</summary>
    public IReadOnlyList<PlacedThing> RidersOn(string id) => Where(id) is { } place ? RidersOf(place, RoomCatalog.Find(id)!) : [];

    private List<PlacedThing> RidersOf(PlacedThing place, Furniture thing)
    {
        if (thing.Top == default) return new();
        return _layout.Things.Where(p => p != place && RoomCatalog.Find(p.Id) is { Zone: Zone.Small } small && Holds(place, thing, p.X, p.Y + small.H, small)).ToList();
    }

    private static bool Holds(PlacedThing place, Furniture thing, int x, int feet, Furniture small) =>
        thing.Top != default && feet == place.Y + thing.Top.Y && Above(place, thing, x, small);

    private static bool Above(PlacedThing place, Furniture thing, int x, Furniture small)
    {
        int middle = x + small.W / 2;
        return middle >= place.X + thing.Top.From + 2 && middle <= place.X + thing.Top.To - 2;
    }

    /// <summary>The nearest good place, or null.</summary>
    private (int X, int Y)? Fit(Furniture thing, int x, int y, List<PlacedThing> with)
    {
        x = Math.Clamp(x, 0, Width - thing.W);
        var others = Shown.Where(t => t.Thing != thing && !with.Contains(t.Place)).ToList();
        if (thing.Zone == Zone.Small) return FitSmall(thing, x, y, others);
        var (top, low) = Heights(thing);
        y = Math.Clamp(y, top, low);
        if (thing.Zone != Zone.Wall) return Slide(thing, x, y, others.Where(o => Same(thing, o)));

        // On the wall it may slide in every direction, but never over the window.
        var near = others.Where(o => o.Thing.Zone == Zone.Wall).ToList();
        (int X, int Y)? best = null;
        int shortest = int.MaxValue;
        for (int cy = top; cy <= low; cy++)
            for (int cx = 0; cx <= Width - thing.W; cx++)
            {
                int far = (cx - x) * (cx - x) + (cy - y) * (cy - y);
                if (far >= shortest || Shared(cx, thing.W, Window.X, Window.W) > 0 && Shared(cy, thing.H, Window.Y, Window.H) > 0) continue;
                if (near.Any(o => Covers(cx, cy, thing, o.Place, o.Thing))) continue;
                (best, shortest) = ((cx, cy), far);
            }
        return best;
    }

    /// <summary>How high it may be: its top edge, from and to.</summary>
    private static (int Top, int Low) Heights(Furniture thing) => thing.Zone switch
    {
        Zone.Ceiling => (0, 0),
        Zone.Wall => (0, Floor - 1 - thing.H),
        Zone.Rug => (Floor + 1, Height - thing.H),
        _ => (HighFeet - thing.H, LowFeet - thing.H),
    };

    /// <summary>It falls down from where you let go, onto a shelf, a wardrobe, a fireplace or the floor.</summary>
    private static (int X, int Y)? FitSmall(Furniture thing, int x, int y, List<(PlacedThing Place, Furniture Thing)> others)
    {
        int feet = y + thing.H;
        var holds = others.Where(o => o.Thing.Top != default && Above(o.Place, o.Thing, x, thing) && o.Place.Y + o.Thing.Top.Y >= feet - 7)
                          .OrderBy(o => o.Place.Y + o.Thing.Top.Y);
        foreach (var (place, under) in holds)
        {
            int at = place.Y + under.Top.Y - thing.H;
            var beside = others.Where(o => o.Thing.Zone == Zone.Small && o.Place.Y + o.Thing.H == at + thing.H).ToList();
            for (int step = 0; step < 40; step++)
                foreach (int cx in new[] { x - step, x + step })
                    if (cx >= 0 && cx <= Width - thing.W && Above(place, under, cx, thing) && !beside.Any(o => Covers(cx, at, thing, o.Place, o.Thing))) return (cx, at);
        }
        return Slide(thing, x, Math.Clamp(y, HighFeet - thing.H, LowFeet - thing.H), others.Where(o => Same(thing, o)));
    }

    /// <summary>Neighbors that matter: on the same floor, or hanging from the same ceiling.</summary>
    private static bool Same(Furniture thing, (PlacedThing Place, Furniture Thing) other) =>
        Layer(other.Thing) == Layer(thing) && (other.Thing.Zone != Zone.Small || other.Place.Y + other.Thing.H >= HighFeet);

    private static (int X, int Y)? Slide(Furniture thing, int x, int y, IEnumerable<(PlacedThing Place, Furniture Thing)> others)
    {
        var near = others.ToList();
        for (int step = 0; step < Width; step++)
            foreach (int cx in new[] { x - step, x + step })
                if (cx >= 0 && cx <= Width - thing.W && !near.Any(o => Covers(cx, y, thing, o.Place, o.Thing))) return (cx, y);
        return null;
    }

    /// <summary>More than half of one of the two would be behind (or in front of) the other.</summary>
    private static bool Covers(int x, int y, Furniture thing, PlacedThing place, Furniture other)
    {
        int wide = Shared(x, thing.W, place.X, other.W), high = Shared(y, thing.H, place.Y, other.H);
        return wide > 0 && high > 0 && wide > MostCovered * Math.Min(thing.W, other.W);
    }

    private static int Shared(int a, int wide, int b, int wideB) => Math.Min(a + wide, b + wideB) - Math.Max(a, b);

    /// <summary>Things from the first day and gifts go to their first place; what you bought waits in the box.</summary>
    public bool MeetNewThings()
    {
        bool any = false;
        foreach (Furniture thing in RoomCatalog.All)
        {
            if (IsPaint(thing) || !_has(thing) || _layout.Box.Contains(thing.Id) || _layout.Things.Exists(p => p.Id == thing.Id)) continue;
            any = true;
            if (thing.Sold is not null || Put(thing.Id, thing.Home.X, thing.Home.Y) is null) _layout.Box.Add(thing.Id);
        }
        return any;
    }

    /// <summary>After reading the file: nothing unknown, nothing twice, nothing outside, and always a perch and a bowl.</summary>
    private void Repair()
    {
        _layout.Things ??= new();
        _layout.Box ??= new();
        var seen = new HashSet<string>();
        _layout.Things.RemoveAll(p => p is null || RoomCatalog.Find(p.Id) is not { } thing || IsPaint(thing) || !seen.Add(p.Id));
        _layout.Box.RemoveAll(id => RoomCatalog.Find(id) is not { } thing || IsPaint(thing) || !seen.Add(id));
        if (RoomCatalog.Find(_layout.Wall) is not { Zone: Zone.Wallpaper } wall || !_has(wall)) _layout.Wall = RoomCatalog.PlainWall;
        if (RoomCatalog.Find(_layout.Floor) is not { Zone: Zone.Boards } floor || !_has(floor)) _layout.Floor = RoomCatalog.PlainFloor;
        if (RoomCatalog.Find(_layout.Curtains) is not { Zone: Zone.Curtains } curtains || !_has(curtains)) _layout.Curtains = RoomCatalog.PlainCurtains;
        if (RoomCatalog.Find(_layout.Bowl) is not { Zone: Zone.Bowl } bowl || !_has(bowl)) _layout.Bowl = RoomCatalog.PlainBowl;
        foreach (PlacedThing p in _layout.Things)
        {
            Furniture thing = RoomCatalog.Find(p.Id)!;
            p.X = Math.Clamp(p.X, 0, Width - thing.W);
            var (top, low) = Heights(thing);
            p.Y = Math.Clamp(p.Y, thing.Zone == Zone.Small ? -thing.H : top, low);
        }
        _layout.Box.Remove(RoomCatalog.Bowl);                                    // comes back to its first place
        if (!_layout.Things.Exists(p => RoomCatalog.Find(p.Id) is { Use: RoomUse.Perch } perch && _has(perch))) _layout.Box.Remove(RoomCatalog.OldPerch);
    }
}

/// <summary>
/// The light of lamps in a dark room. Every lamp takes away a part of the darkness that is left, so two lamps are
/// brighter than one, but never brighter than the day.
/// </summary>
public static class LampLight
{
    /// <param name="left">For every small pixel: how much of the darkness stays (0 to 1).</param>
    public static void Fill(float[] left, int width, int height, IReadOnlyList<(double X, double Y, LampSpec Lamp)> lamps)
    {
        Array.Fill(left, 1f);
        foreach (var (lx, ly, lamp) in lamps)
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    left[y * width + x] *= (float)At(x - lx, y - ly, lamp);
    }

    /// <summary>One lamp, in small steps like the rest of the art. Its light reaches a bit further to the sides.</summary>
    public static double At(double dx, double dy, LampSpec lamp)
    {
        double far = Math.Min(1, Math.Sqrt(dx * dx / (lamp.Reach * lamp.Reach) + dy * dy / (lamp.Reach * lamp.Reach * 0.64)));
        return lamp.Near + (lamp.Far - lamp.Near) * Math.Floor(far * 20) / 20;
    }
}
