using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>
/// The little shop: one bird tries things on in front of the mirror, the other one stands behind the counter. The art is
/// 85 x 92 small pixels. Everything stops while you can't see it.
/// </summary>
internal sealed class ShopScene : Canvas
{
    public const int ArtW = 85, ArtH = 92;
    private const double StandX = 28, StandY = 82, CounterX = 60, CounterY = 71;

    private readonly Canvas _behind = new(), _front = new(), _bubbles = new() { IsHitTestVisible = false };
    private readonly Image _evening, _chest;
    private readonly BranchBird _riko, _friend;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Random _rng = new();
    private FrameworkElement? _bubble;
    private DateTime _hushAt;
    private bool _friendShops;
    private string _look = "";

    public ShopScene()
    {
        Width = ArtW * U;
        Height = ArtH * U;
        Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 18, 18);
        Put(this, "shop_back", 0, 0);
        _chest = Put(this, "s_chest0", 58, 37);          // between the boxes on the lower shelf
        _chest.ToolTip = "Riko's treasures";
        _chest.Cursor = System.Windows.Input.Cursors.Hand;
        _chest.MouseLeftButtonUp += (_, _) => ChestClicked?.Invoke();
        Children.Add(_behind);
        Put(this, "shop_counter", 42, 64);
        Put(this, "shop_till", 72, 56);
        Put(this, "shop_stand", 12, 79);
        Children.Add(_front);
        _evening = Put(this, "shop_evening", 0, 0);
        _evening.IsHitTestVisible = false;
        Children.Add(_bubbles);
        _riko = new BranchBird("", StandX, StandY, () => false, _rng, name => SpriteAssets.Wear(name, _friendShops ? Wardrobe.Of(friend: false) : _look));
        _friend = new BranchBird("friend_", CounterX, CounterY, () => false, _rng, name => SpriteAssets.Wear(name, _friendShops ? _look : Wardrobe.Of(friend: true)));
        foreach (BranchBird bird in new[] { _riko, _friend })
        {
            bird.Picture.MouseLeftButtonUp += (_, _) =>
            {
                if (bird.IsBusy) return;
                bird.Body.ReactToClick();
                RikoSounds.Play(RikoSound.Giggle, bird == _friend ? RikoSounds.FriendPitch : 1);
            };
            bird.Body.Stop();
        }
        _tick.Tick += (_, _) => Live();
        Theme.Changed += DrawLight;
        DrawLight();
        Seat();
    }

    /// <summary>You clicked the treasure chest.</summary>
    public event Action? ChestClicked;

    /// <summary>The lid of the treasure chest.</summary>
    public void OpenChest(bool open) => Show(_chest, open ? "s_chest1" : "s_chest0");

    private BranchBird Customer => _friendShops ? _friend : _riko;
    private BranchBird Keeper => _friendShops ? _riko : _friend;

    /// <summary>The birds change places: whoever isn't shopping minds the shop.</summary>
    public void Serve(bool friend, string look)
    {
        bool changed = friend != _friendShops;
        TryOn(look, hop: false);
        if (!changed) return;
        _friendShops = friend;
        Hush();
        Seat();
        if (!_tick.IsEnabled) return;
        Motion.FadeIn(Customer.Picture, 0, 0.25);
        Motion.FadeIn(Keeper.Picture, 0, 0.25);
    }

    private void Seat()
    {
        _behind.Children.Clear();
        _front.Children.Clear();
        _front.Children.Add(Customer.Picture);
        _behind.Children.Add(Keeper.Picture);
        Customer.PlaceAt(StandX, StandY);
        Keeper.PlaceAt(CounterX, CounterY);
        Customer.Body.Face(false);
        Keeper.Body.Face(false);
        if (_tick.IsEnabled) return;
        _riko.Body.Stop();
        _friend.Body.Stop();
    }

    /// <summary>Something for the room stands on the round rug, in place of the bird. Null: the bird again.</summary>
    public void ShowThing(string? id)
    {
        _front.Children.Clear();
        if (RoomCatalog.Find(id) is not { } thing)
        {
            _front.Children.Add(Customer.Picture);
            return;
        }
        FrameworkElement picture = ThingPicture.Of(thing, 46 * U, 62 * U, U, lit: true);
        double h = picture.Height;
        SetLeft(picture, Math.Max(2, Math.Round(StandX * U - picture.Width / 2)));
        SetTop(picture, (StandY + 2) * U - h);
        _front.Children.Add(picture);
        if (_tick.IsEnabled) Motion.FadeIn(picture, -14, 0.25);
    }

    /// <summary>Something else on (empty: nothing), with a small happy hop if you like.</summary>
    public void TryOn(string look, bool hop)
    {
        string before = _look;
        _look = look;
        if (look != before)
        {
            if (Customer.Body.Player.IsPlayingOnce) Customer.PlaceAt(StandX, StandY);
            Customer.Rest();
            SpriteAssets.PutAway((false, Wardrobe.Of(friend: false)), (true, Wardrobe.Of(friend: true)), (_friendShops, look));
        }
        if (hop && _tick.IsEnabled) Customer.Body.PlayOnce("hop");
        if (!_tick.IsEnabled) Customer.Body.Stop();
    }

    public void SetRunning(bool running)
    {
        if (running == _tick.IsEnabled) return;
        if (running)
        {
            DrawLight();
            _tick.Start();
            _riko.Body.Resume();
            _friend.Body.Resume();
            _riko.Rest();
            _friend.Rest();
            return;
        }
        _tick.Stop();
        Hush();
        _riko.Body.Stop();
        _friend.Body.Stop();
    }

    /// <summary>The bird behind the counter has something to say.</summary>
    public void Say(string words, double seconds = 3.5)
    {
        Hush();
        if (!_tick.IsEnabled) return;
        _bubble = SceneBubble.Show(_bubbles, words, CounterX * U, (CounterY - 27) * U, Width);
        _hushAt = DateTime.UtcNow.AddSeconds(seconds);
    }

    private void Hush()
    {
        if (_bubble is null) return;
        _bubbles.Children.Remove(_bubble);
        _bubble = null;
    }

    private void Live()
    {
        if (_bubble is not null && DateTime.UtcNow >= _hushAt)
        {
            FrameworkElement old = _bubble;
            _bubble = null;
            Motion.FadeOut(old, 0.2, () => _bubbles.Children.Remove(old));
        }
        Customer.Body.TryIdleAct(Pace.Normal, false);
        Keeper.Body.TryIdleAct(Pace.Normal, false);
    }

    private void DrawLight()
    {
        SkyTime time = Outside.TimeOf(Clock.Now);
        _evening.Opacity = Math.Max(time == SkyTime.Night ? 0.8 : time == SkyTime.Day ? 0 : 0.35, Theme.IsDark ? 0.7 : 0);
    }
}
