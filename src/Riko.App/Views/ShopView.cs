using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// The shop: a click on your seeds opens it. Click something and the bird tries it on; hold the button to buy it. "My
/// things" is the wardrobe: only what is yours.
/// </summary>
public sealed class ShopView : UserControl
{
    private const double Wide = 784, Side = 428, BarWide = 190;

    private readonly ShopScene _scene = new();
    private readonly RadioButton _shopTab, _mineTab, _rikoTab, _friendTab, _roomTab, _wallsTab, _bigTab, _littleTab, _clothesTab, _colorsTab;
    private readonly Border _shelves, _sorts;
    private readonly ScrollViewer _shelfRoom;
    private readonly UniformGrid _shelf = new() { Columns = 4, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _empty = Soft.Text("Nothing here yet.", "Muted", 14);
    private readonly TextBlock _name = Soft.Text("", size: 14, bold: true), _about = Soft.Text("", "Muted", 12.5);
    private readonly Button _buy, _wear;
    private readonly TextBlock _today = Soft.Text("", size: 13, bold: true), _how = Soft.Text("", "Muted", 12.5);
    private readonly Border _bar = new() { Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBox _code;
    private readonly Button _use;
    private readonly Dictionary<ShopItem, Card> _cards = new();
    private readonly Random _rng = new();
    private readonly SurprisePanel _panel = new();
    private readonly Image _chest = ChestPicture();
    private readonly TextBlock _found = Soft.Text("", "Muted", 12);
    private readonly Button _treasures;

    private WalletData _wallet = new();
    private FlockFriend _bird = new();
    private Func<int> _days = () => 1;
    private ShopItem? _picked;
    private bool _filling, _running, _checking, _night, _opening;
    private DateTime _answerUntil;

    /// <summary>Seeds, things or clothes changed: save them, and dress the birds.</summary>
    public event Action? Changed;
    /// <summary>Something for the room: show it there, so you can choose its place.</summary>
    public event Action<string>? Placed;
    /// <summary>Is it in the room now?</summary>
    public Func<string, bool> IsInRoom { get; set; } = _ => false;
    /// <summary>What Riko found for you: the button on the counter opens it.</summary>
    public Func<SurpriseData> Treasures { get; set; } = () => new();
    /// <summary>Something to celebrate.</summary>
    public event Action? Party;

    public ShopView()
    {
        Border who = Pill("ShopBird", 219, "Riko", "Rika", "Room"), what = Pill("ShopSide", 199, "Shop", "My things");
        _shelves = Pill("ShopShelf", ShopScene.ArtW * Pixels.U, "Walls & floors", "Big things", "Little things");
        (_rikoTab, _friendTab, _roomTab) = (Tab(who, 0), Tab(who, 1), Tab(who, 2));
        (_shopTab, _mineTab) = (Tab(what, 0), Tab(what, 1));
        (_wallsTab, _bigTab, _littleTab) = (Tab(_shelves, 0), Tab(_shelves, 1), Tab(_shelves, 2));
        _sorts = Pill("ShopSort", ShopScene.ArtW * Pixels.U, "Hats & glasses", "Feathers");
        (_clothesTab, _colorsTab) = (Tab(_sorts, 0), Tab(_sorts, 1));
        _shelves.HorizontalAlignment = _sorts.HorizontalAlignment = HorizontalAlignment.Left;
        _shelves.Visibility = Visibility.Collapsed;
        what.HorizontalAlignment = HorizontalAlignment.Right;
        who.HorizontalAlignment = HorizontalAlignment.Left;
        who.Margin = new Thickness(Wide - Side, 0, 0, 0);
        var top = new Grid { Height = 40, Children = { _sorts, _shelves, who, what } };
        _shopTab.IsChecked = _rikoTab.IsChecked = _wallsTab.IsChecked = _clothesTab.IsChecked = true;
        foreach (RadioButton tab in new[] { _shopTab, _mineTab, _rikoTab, _friendTab, _roomTab, _wallsTab, _bigTab, _littleTab, _clothesTab, _colorsTab }) tab.Checked += (_, _) => Turned();

        _buy = Soft.Button("Hold to buy", "BuyButton", () => { });
        Hold.Attach(_buy, "Hold to buy", Buy);
        _wear = Soft.Button("", "SoftButton", Wear);
        _buy.Width = _wear.Width = 132;
        _buy.VerticalAlignment = _wear.VerticalAlignment = VerticalAlignment.Center;
        _name.TextWrapping = _about.TextWrapping = TextWrapping.NoWrap;
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _name, _about } };
        var line = new DockPanel();
        DockPanel.SetDock(_buy, Dock.Right);
        DockPanel.SetDock(_wear, Dock.Right);
        line.Children.Add(_buy);
        line.Children.Add(_wear);
        line.Children.Add(words);
        Border act = Box(new Thickness(16, 0, 8, 0), line);
        act.Height = 54;
        act.VerticalAlignment = VerticalAlignment.Bottom;

        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.TextAlignment = TextAlignment.Center;
        _empty.Margin = new Thickness(0, 130, 0, 0);
        _scene.HorizontalAlignment = HorizontalAlignment.Left;
        _shelfRoom = new ScrollViewer { Content = _shelf, Height = 312, Margin = new Thickness(0, 0, -20, 0), VerticalAlignment = VerticalAlignment.Top, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _shelfRoom.Resources.Add(typeof(ScrollBar), Application.Current.FindResource("SlimScrollBar"));
        SmoothScroll.SetIsEnabled(_shelfRoom, true);
        _shelf.Width = Side + 10;                        // the same with and without a scroll bar
        _shelf.HorizontalAlignment = HorizontalAlignment.Left;
        var right = new Grid { Width = Side, HorizontalAlignment = HorizontalAlignment.Right, Children = { _shelfRoom, _empty, act } };
        // The treasures are one more choice, on the front of the counter.
        TextBlock treasures = Soft.Text("Treasures", size: 13, bold: true);
        treasures.TextWrapping = _found.TextWrapping = TextWrapping.NoWrap;
        _treasures = Soft.Button("", "SoftButton", OpenTreasures);
        _treasures.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _chest, new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { treasures, _found } } } };
        _treasures.ToolTip = "What Riko found for you";
        (_treasures.Width, _treasures.Height, _treasures.Padding) = (144, 56, new Thickness(8, 0, 8, 0));
        _treasures.HorizontalAlignment = HorizontalAlignment.Left;
        _treasures.VerticalAlignment = VerticalAlignment.Top;
        _treasures.Margin = new Thickness(186, 292, 0, 0);
        var middle = new Grid { Height = _scene.Height, Margin = new Thickness(0, 6, 0, 0), Children = { _scene, _treasures, right } };

        // Your seeds today, and a place for a promo code.
        var track = new Border { Width = BarWide, Height = 6, CornerRadius = new CornerRadius(3), Child = _bar, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 14, 0) };
        track.SetResourceReference(Border.BackgroundProperty, "Soft");
        _bar.SetResourceReference(Border.BackgroundProperty, "EnergyColor");
        _today.VerticalAlignment = _how.VerticalAlignment = VerticalAlignment.Center;
        _today.TextWrapping = _how.TextWrapping = TextWrapping.NoWrap;
        Border input = Soft.Input(out _code, "Got a code?", 196, max: 40);
        input.Height = 34;
        _code.CharacterCasing = CharacterCasing.Upper;
        _code.FontSize = 12.5;
        _use = Soft.Button("Use", "SoftButton", Use);
        _use.Margin = new Thickness(8, 0, 0, 0);
        _use.VerticalAlignment = input.VerticalAlignment = VerticalAlignment.Center;
        _use.IsEnabled = false;
        _code.TextChanged += (_, _) => _use.IsEnabled = _code.Text.Trim().Length > 0 && !_checking;
        _code.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Use(); e.Handled = true; } };
        var codes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { input, _use } };
        var seeds = new StackPanel { Orientation = Orientation.Horizontal, Children = { SeedPurse.Icon(1.5), _today, track, _how } };
        _today.Margin = new Thickness(9, 0, 0, 0);
        Border bottom = Box(new Thickness(16, 0, 6, 0), new Grid { Children = { seeds, codes } });
        bottom.Height = 50;
        bottom.Margin = new Thickness(0, 10, 0, 0);

        foreach (ShopItem item in Shop.Items.Concat(Shop.ForRoom).Concat(Shop.Colors)) _cards[item] = new Card(item, () => Pick(item));
        var page = new StackPanel { Width = Wide, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Children = { top, middle, bottom } };
        Content = new Grid { Children = { page, _panel } };
    }

    private static Image ChestPicture()
    {
        BitmapSource closed = SpriteAssets.Picture("s_chest0.png");
        var chest = new Image { Source = closed, Width = closed.PixelWidth * 3, Height = closed.PixelHeight * 3, Stretch = Stretch.Fill, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(chest, BitmapScalingMode.NearestNeighbor);
        return chest;
    }

    /// <summary>First you see the lid open, then what is in it.</summary>
    private void OpenTreasures()
    {
        if (_opening || _panel.IsOpen) return;
        _opening = true;
        _chest.Source = SpriteAssets.Picture("s_chest1.png");
        RikoSounds.Play(RikoSound.Chest);
        Pixels.After(0.3, () =>
        {
            _opening = false;
            if (_running) _panel.ShowTreasures(Treasures(), CloseLid);
            else CloseLid();
        });

        void CloseLid() => _chest.Source = SpriteAssets.Picture("s_chest0.png");
    }

    private static Border Box(Thickness padding, UIElement child)
    {
        var box = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Padding = padding, Child = child };
        box.SetResourceReference(Border.BackgroundProperty, "Card");
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        return box;
    }

    /// <summary>A few choices next to each other, with the gliding pill.</summary>
    private static Border Pill(string group, double width, params string[] names)
    {
        var pill = new Border { CornerRadius = new CornerRadius(17) };
        pill.SetResourceReference(Border.BackgroundProperty, "TabPill");
        var tabs = new UniformGrid { Rows = 1 };
        foreach (string name in names) tabs.Children.Add(new RadioButton { GroupName = group, Style = (Style)Application.Current.FindResource("Tab"), Content = name });
        var box = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(3), Width = width, VerticalAlignment = VerticalAlignment.Center, Child = new Grid { Children = { pill, tabs } } };
        box.SetResourceReference(Border.BackgroundProperty, "Soft");
        SlidingTabs.Attach(pill, tabs);
        return box;
    }

    private static RadioButton Tab(Border pill, int which) => ((Grid)pill.Child).Children.OfType<UniformGrid>().First().Children.OfType<RadioButton>().ElementAt(which);

    public void Attach(WalletData wallet, FlockFriend friend, Func<int> days)
    {
        _wallet = wallet;
        _bird = friend;
        _days = days;
        Fill();
    }

    private bool ForFriend => _friendTab.IsChecked == true;
    private bool ForRoom => _roomTab.IsChecked == true;
    private bool Feathering => !ForRoom && _colorsTab.IsChecked == true;
    /// <summary>What the bird wears, or the color it has, whichever this shelf is about.</summary>
    private ShopItem? InUse => ForRoom ? null : Feathering ? Shop.Colored(_wallet, ForFriend) : Shop.Wears(_wallet, ForFriend);
    private bool Use(ShopItem? item) => Feathering ? Shop.Color(_wallet, ForFriend, item) : Shop.Wear(_wallet, ForFriend, item);
    private bool Mine => _mineTab.IsChecked == true;

    /// <summary>The page opens: the shop, or your own things.</summary>
    public void Open(bool mine)
    {
        _friendTab.Content = _bird.Name;
        _filling = true;
        (mine ? _mineTab : _shopTab).IsChecked = true;
        if (mine) _rikoTab.IsChecked = true;             // it is Riko's wardrobe
        _filling = false;
        _picked = null;
        Fill();
        ShowBird();
    }

    /// <summary>The bird that wants something new, without anything it only tries on. For the room: Riko.</summary>
    private void ShowBird()
    {
        _scene.ShowThing(null);
        _scene.Serve(ForFriend, Wardrobe.Of(ForFriend));
    }

    public void SetRunning(bool running)
    {
        if (running == _running) return;
        _running = running;
        _scene.SetRunning(running);
        if (running)
        {
            if (!Mine) Pixels.After(0.5, () => { if (_running && _picked is null) _scene.Say(ForRoom ? OneOf("Welcome! Look around.", "Something for the room?") : OneOf("Welcome! Look around.", "Hello! Try something on.", "Oh, a customer!")); });
            return;
        }
        _picked = null;
        _scene.ShowThing(null);
        _scene.TryOn(Wardrobe.Of(ForFriend), hop: false);        // what he only tried on stays in the shop
        _panel.Close();
        _code.Clear();
        _answerUntil = default;
    }

    private string OneOf(params string[] words) => words[_rng.Next(words.Length)];

    private void Turned()
    {
        if (_filling) return;
        _picked = null;
        RikoSounds.Play(RikoSound.Page);
        Fill();
        ShowBird();
        Motion.FadeIn(_shelf, 6, 0.2);
    }

    // ------------------------------------------------------------------ the shelf

    private IEnumerable<ShopItem> Shown => (ForRoom ? Shop.ForRoom.Where(i => RoomCatalog.ShelfOf(RoomCatalog.Find(i.Id)!) == (_wallsTab.IsChecked == true ? 0 : _bigTab.IsChecked == true ? 1 : 2)).OrderBy(i => i.Price == 0 ? int.MaxValue : i.Price) : (Feathering ? Shop.Colors : Shop.Items).Where(i => i.ForFriend == ForFriend))
        .Where(i => !Mine || Shop.Owns(_wallet, i));

    private void Fill()
    {
        _shelves.Visibility = ForRoom ? Visibility.Visible : Visibility.Collapsed;
        _sorts.Visibility = ForRoom ? Visibility.Collapsed : Visibility.Visible;
        SmoothScroll.Stop(_shelfRoom);
        _shelfRoom.ScrollToTop();
        _shelf.Children.Clear();
        foreach (ShopItem item in Shown) _shelf.Children.Add(_cards[item]);
        _empty.Visibility = _shelf.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Text = ForRoom ? "Nothing of this for his room yet.\nHave a look in the shop." : Feathering ? "No new colors yet.\nHave a look in the shop." : ForFriend ? $"{_bird.Name} has nothing to wear yet.\nHave a look in the shop." : "Riko has nothing to wear yet.\nHave a look in the shop.";
        Draw();
    }

    /// <summary>Prices, what is yours, the words under the shelf and your seeds.</summary>
    private void Draw()
    {
        ShopItem? worn = InUse;
        int days = _days();
        foreach (ShopItem item in Shown) _cards[item].Show(item == _picked, Shop.Owns(_wallet, item), ForRoom ? IsInRoom(item.Id) ? "In the room" : null : item == worn ? Feathering ? "Now" : "Wearing it" : null, _wallet.Seeds >= item.Price, days);

        ShopItem? now = _picked ?? worn;
        bool yours = now is not null && Shop.Owns(_wallet, now);
        _buy.Visibility = now is not null && !yours && now.Price > 0 ? Visibility.Visible : Visibility.Collapsed;
        _wear.Visibility = yours ? Visibility.Visible : Visibility.Collapsed;
        _wear.Content = ForRoom ? "Place it" : Feathering ? now == worn ? "Back to normal" : "Change" : now == worn ? "Take it off" : "Put it on";
        if (now is null)
        {
            _name.Text = ForRoom ? Mine ? "Pick something to place" : "Something new for his room?" : Feathering ? Mine ? "Pick a color" : "Click a color to try it" : Mine ? "Pick something to wear" : "Click something to try it on";
            _about.Text = ForRoom ? "You choose where it goes." : Feathering ? "Crest and cheeks stay the same." : Mine ? "One thing at a time." : "It costs nothing to look.";
        }
        else
        {
            _name.Text = now.Name;
            long missing = now.Price - _wallet.Seeds;
            _buy.IsEnabled = missing <= 0;
            _about.Text =
                yours ? now == worn && !Feathering && (_night || SpecialDay.Birthday != Birthday.None) ? (_night ? "The nightcap is on. Back in the morning." : "Today is for party hats!") : now.About :
                now.Days > 0 ? $"A present after {now.Days} days together." :
                missing > 0 ? $"{SeedPurse.Words(missing)} more {(missing == 1 ? "seed" : "seeds")} to go." : now.About;
        }

        _found.Text = $"{Treasures().Treasures.Count} of {Riko.Core.Treasures.All.Count}";
        int today = _wallet.Today(Clock.Now);
        _today.Text = today >= WalletData.PerDay ? $"All {WalletData.PerDay} for today" : $"{today} of {WalletData.PerDay} today";
        _bar.Width = BarWide * today / WalletData.PerDay;
        if (DateTime.UtcNow >= _answerUntil) Tell(today >= WalletData.PerDay ? "More tomorrow!" : "One every minute", "Muted");
    }

    private void Tell(string words, string color)
    {
        _how.Text = words;
        _how.SetResourceReference(TextBlock.ForegroundProperty, color);
    }

    /// <summary>Called a few times a second while you see the page.</summary>
    public void Refresh(RoomMood now)
    {
        _night = now.Night;
        Draw();
    }

    private void Pick(ShopItem item)
    {
        bool again = item == _picked;
        _picked = again ? null : item;
        RikoSounds.Play(ForRoom || again || Feathering ? RikoSound.Click : RikoSound.Cloth);
        if (ForRoom) _scene.ShowThing(_picked?.Id);
        else _scene.TryOn(Wardrobe.Outfit(_wallet, ForFriend, _picked), hop: !again);
        Draw();
    }

    private void Buy()
    {
        if (_picked is not { } item || !Shop.Buy(_wallet, item)) return;
        if (!ForRoom) Use(item);
        Changed?.Invoke();
        RikoSounds.Play(RikoSound.Seeds);
        if (item.Price >= Shop.Special) Party?.Invoke();
        if (!ForRoom) _scene.TryOn(Wardrobe.Outfit(_wallet, ForFriend), hop: true);
        _scene.Say(ForRoom ? OneOf("Good choice!", "Where will it stand?", "His room will love it!", "Careful, it's new!") : OneOf("Good choice!", "It fits perfectly!", "Ooh, look at you!", "Thank you! Come again!"));
        Draw();
    }

    private void Wear()
    {
        if (ForRoom)
        {
            if (_picked is { } thing) Placed?.Invoke(thing.Id);
            return;
        }
        ShopItem? worn = InUse;
        if ((_picked ?? worn) is not { } item) return;
        bool off = item == worn;
        if (!Use(off ? null : item)) return;
        if (off) _picked = null;
        Changed?.Invoke();
        RikoSounds.Play(RikoSound.Cloth);
        _scene.TryOn(Wardrobe.Outfit(_wallet, ForFriend), hop: true);
        Draw();
    }

    // ------------------------------------------------------------------ promo codes

    private async void Use()
    {
        string typed = _code.Text;
        if (_checking || typed.Trim().Length == 0) return;
        _checking = true;
        _use.IsEnabled = false;
        string? print = await Task.Run(() => PromoCodes.Fingerprint(typed));       // slow on purpose
        _checking = false;
        CodeResult result = PromoCodes.Use(print, _wallet, out int seeds);
        if (result == CodeResult.Yes) _code.Clear();
        _use.IsEnabled = _code.Text.Trim().Length > 0;
        _answerUntil = DateTime.UtcNow.AddSeconds(5);
        Tell(result switch
        {
            CodeResult.Yes => $"{SeedPurse.Words(seeds)} seeds for you!",
            CodeResult.AlreadyUsed => "Already used here.",
            _ => "I don't know this code.",
        }, result == CodeResult.Yes ? "Accent" : "Danger");
        Motion.FadeIn(_how, 4, 0.2);
        if (result != CodeResult.Yes) return;
        Changed?.Invoke();
        RikoSounds.Play(RikoSound.Seeds);
        RikoSounds.Play(RikoSound.Success);
        Party?.Invoke();
        Draw();
    }

    // ------------------------------------------------------------------ one thing on the shelf

    private sealed class Card : Border
    {
        private const int Bust = 14, Big = 6;      // the head, 6 times bigger
        private readonly ShopItem _item;
        private readonly TextBlock _price = Soft.Text("", "Muted", 12.5);
        private readonly Image _seed = SeedPurse.Icon(1);
        private readonly Border _hover = new() { CornerRadius = new CornerRadius(12), Opacity = 0, IsHitTestVisible = false };
        private string _shown = "";

        public Card(ShopItem item, Action click)
        {
            _item = item;
            Margin = new Thickness(0, 0, 10, 10);
            Height = 146;
            CornerRadius = new CornerRadius(14);
            BorderThickness = new Thickness(1.5, 1.5, 1.5, 3);
            Cursor = Cursors.Hand;
            SetResourceReference(BackgroundProperty, "Card");
            FrameworkElement picture = RoomCatalog.Find(item.Id) is { } thing ? ThingPicture.Of(thing, 88, Bust * Big, 3) : Shop.Colors.Contains(item) ? Whole(item) : Head(item);
            picture.Margin = new Thickness(0, 10, 0, 0);
            TextBlock name = Soft.Text(item.Name, size: 12.5, bold: true);
            name.TextWrapping = _price.TextWrapping = TextWrapping.NoWrap;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 5, 0, 2);
            _seed.Margin = new Thickness(0, 0, 5, 0);
            var price = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _seed, _price } };
            _hover.SetResourceReference(BackgroundProperty, "HoverInk");
            Child = new Grid { Children = { new StackPanel { Children = { picture, name, price } }, _hover } };
            MouseEnter += (_, _) => _hover.BeginAnimation(OpacityProperty, Motion.To(0.04, 0.15));
            MouseLeave += (_, _) => _hover.BeginAnimation(OpacityProperty, Motion.To(0, 0.25));
            MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        }

        /// <summary>The whole bird in this color.</summary>
        private static FrameworkElement Whole(ShopItem item)
        {
            BitmapSource bird = SpriteAssets.Frames(SpriteAssets.Dye(item.ForFriend ? "friend_portrait" : "portrait", Shop.ColorOf(item)))[0];
            var picture = new Image { Source = bird, Width = bird.PixelWidth * 3, Height = bird.PixelHeight * 3, Stretch = Stretch.Fill, VerticalAlignment = VerticalAlignment.Bottom };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
            return new Grid { Height = Bust * Big, Children = { picture } };
        }

        private static Image Head(ShopItem item)
        {
            var same = Shop.Items.Where(i => i.ForFriend == item.ForFriend).ToList();
            var bust = new CroppedBitmap(SpriteAssets.Picture("busts.png"), new Int32Rect(same.IndexOf(item) * Bust, item.ForFriend ? Bust : 0, Bust, Bust));
            bust.Freeze();
            var picture = new Image { Source = bust, Width = Bust * Big, Height = Bust * Big, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
            return picture;
        }

        /// <param name="inUse">"Wearing it" or "In the room"; null: not now.</param>
        public void Show(bool picked, bool yours, string? inUse, bool enough, int days)
        {
            bool worn = inUse is not null;
            string words = inUse ?? (yours ? "Yours" : _item.Days > 0 ? $"Day {Math.Min(days, _item.Days)} of {_item.Days}" : SeedPurse.Words(_item.Price));
            string look = $"{picked} {words} {enough}";
            if (look == _shown) return;
            _shown = look;
            _price.Text = words;
            _price.FontWeight = worn ? FontWeights.SemiBold : FontWeights.Normal;
            _price.SetResourceReference(TextBlock.ForegroundProperty, worn ? "Accent" : !yours && _item.Price > 0 && enough ? "Ink" : "Muted");
            _seed.Visibility = yours || _item.Days > 0 ? Visibility.Collapsed : Visibility.Visible;
            _seed.Opacity = enough ? 1 : 0.55;
            SetResourceReference(BorderBrushProperty, picked ? "Accent" : "Line");
        }
    }
}
