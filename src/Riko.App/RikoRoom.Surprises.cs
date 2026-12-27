using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Riko.Core;
using static Riko.App.Pixels;

namespace Riko.App;

/// <summary>Letters and gifts on the floor of the room, and the rare moments.</summary>
public sealed partial class RikoRoom
{
    private readonly SurprisePanel _surprise = new();
    private Image? _gift;                        // the envelope or the parcel on the floor
    private Surprise? _giftShown;
    private double _giftX;
    private bool _surprises = true;

    /// <summary>You found seeds: the purse must know.</summary>
    public event Action? SeedsFound;

    /// <summary>The name you gave to Riko's friend.</summary>
    public Func<string> FriendName { get; set; } = () => "Rika";

    /// <summary>The switch in Settings. Off: nothing new comes, but what you have stays.</summary>
    public bool SurprisesOn
    {
        get => _surprises;
        set
        {
            if (_surprises == value) return;
            _surprises = value;
            if (!value) EndMoment();
            Arrange();
        }
    }

    // ------------------------------------------------------------------ on the floor

    /// <summary>What waits lies in front, where nothing else stands.</summary>
    private void PlaceGift()
    {
        _giftShown = _surprises ? _home.Surprises.Waiting : null;
        if (_giftShown is not { } gift) { _gift = null; return; }
        bool friend = gift.Kind == SurpriseKind.Letter && Letters.Find(gift.Id)!.ByFriend;
        _gift = Put(_things, gift.Kind != SurpriseKind.Letter ? "s_parcel" : friend ? "s_letter_friend" : "s_letter", 0, 0);
        // The freest place on the floor, the nearest to the middle. A perch and a lamp are narrow down there.
        double least = double.MaxValue;
        for (double x = HasTable ? 76 : 6; x <= 176; x += 2)
        {
            double covered = _plan.Shown.Where(t => t.Thing.Zone is Zone.Floor or Zone.Small && t.Place.Y + t.Thing.H > RoomPlan.Floor)
                                        .Sum(t => t.Thing.Use == RoomUse.Perch || t.Thing.Id == "lamp" ? Shared(x, t.Place.X + t.Thing.W / 2 - 7, 14) : Shared(x, t.Place.X, t.Thing.W));
            double cost = covered * 1000 + Math.Abs(x - 92);
            if (cost >= least) continue;
            (least, _giftX) = (cost, x);
        }
        Place(_gift, _giftX, 71 - _gift.Height / U);
        _gift.ToolTip = gift.Kind == SurpriseKind.Letter ? "A letter for you" : "Something for you";
        Clickable(_gift, OpenGift);
    }

    private static double Shared(double gift, double thing, double wide) => Math.Max(0, Math.Min(gift + 16, thing + wide) - Math.Max(gift - 1, thing));

    /// <summary>Four times a second: did something new come? And a small sparkle now and then, so you find it.</summary>
    private void MindTheGift()
    {
        if (_home.Surprises.Waiting != _giftShown && _surprises && !IsDecorating)
        {
            Arrange();
            if (_gift is null) return;
            Motion.FadeIn(_gift, -26, 0.6);
            RikoSounds.Play(RikoSound.Pop);
            if (_waiting is null) (_waiting, _waitingUntil) = (GiftWords(), DateTime.UtcNow.AddSeconds(20));
        }
        if (_gift is null || _flicker % 14 != 0 || IsDecorating || _surprise.IsOpen) return;
        Image sparkle = Put(_shine, "s_sparkle1", _giftX + _rng.Next(-1, 12), 57 + _rng.Next(8));
        After(0.12, () => Show(sparkle, "s_sparkle0"));
        After(0.34, () => Show(sparkle, "s_sparkle1"));
        After(0.48, () => _shine.Children.Remove(sparkle));
    }

    private string GiftWords() => _giftShown switch
    {
        { Kind: SurpriseKind.Letter } w when Letters.Find(w.Id)!.ByFriend => $"{FriendName()} left a letter for you. I didn't read it. Much.",
        { Kind: SurpriseKind.Letter } => "I wrote you a letter! It's on the floor.",
        _ => "I found something for you. Look on the floor!",
    };

    private void OpenGift()
    {
        if (IsDecorating || Surprises.Open(_home.Surprises, _wallet, Clock.Now) is not { } gift) return;
        HideBubble();
        _waiting = null;
        _mood.Played();
        bool first = gift.Kind == SurpriseKind.Letter ? _home.Surprises.Letters.Count == 1 : gift.Kind == SurpriseKind.Treasure && _home.Surprises.Treasures.Count == 1;
        _plan.MeetNewThings();                    // the letter box comes with the first letter
        _save();
        Arrange();
        RikoSounds.Play(gift.Kind == SurpriseKind.Letter ? RikoSound.Tab : RikoSound.HappyTrill);
        switch (gift.Kind)
        {
            case SurpriseKind.Letter:
                _surprise.ShowLetters([_home.Surprises.Letters[^1]], 0, FriendName(), () => Thanks(first ? "I keep our letters in the red box." : null, RoomCatalog.LetterBox, first));
                break;
            case SurpriseKind.Treasure:
                Treasure treasure = Treasures.Find(gift.Id)!;
                bool all = _home.Surprises.Treasures.Count == Treasures.All.Count;
                _surprise.ShowGift("t_" + treasure.Id, 12, treasure.Name, treasure.About, "Put it in the chest",
                                   () => Thanks(all ? "That was the last one. Twelve! We did it!" : first ? "Our treasures are in the little chest in the shop." : null, "", false));
                break;
            default:
                SeedsFound?.Invoke();
                _surprise.ShowGift("seed_coin", 5, $"{gift.Seeds} seeds", new[] { "I saved them for you. I only ate two.", "They were behind the wardrobe the whole time.", "For your purse. Don't spend it all on hats." }[_rng.Next(3)], "Thank you!", () => Thanks(null, "", false));
                break;
        }
    }

    /// <summary>You closed it: he is happy, and shows where it is now.</summary>
    private void Thanks(string? words, string thing, bool first)
    {
        if (!_tick.IsEnabled) return;                       // you left the page
        if (_views.TryGetValue(thing, out FrameworkElement? view) && _plan.Where(thing) is { } place)
        {
            if (first) Motion.FadeIn(view, -20, 0.5);
            Image sparkle = Put(_shine, "s_wish0", place.X + 2, place.Y);
            for (int i = 1; i < 3; i++) { int frame = i; After(0.14 * i, () => Show(sparkle, $"s_wish{frame}")); }
            After(0.5, () => _shine.Children.Remove(sparkle));
        }
        if (CanMove && !_body.Player.IsPlayingOnce) _body.PlayOnce("giggle");
        if (words is not null) After(1.1, () => { if (CanMove) Say(words, 5); });
    }

    private void OpenLetterBox()
    {
        if (_home.Surprises.Letters.Count == 0) return;
        HideBubble();
        RikoSounds.Play(RikoSound.Tab);
        _surprise.ShowLetters(_home.Surprises.Letters, _home.Surprises.Letters.Count - 1, FriendName());
    }

    // ------------------------------------------------------------------ rare moments

    private CancellationTokenSource? _moment;               // while something rare happens
    private DateTime _seenSince;
    private bool _powerOut;
    private Image? _visitor;                                // the star or the butterfly
    private bool _starFlies;

    /// <summary>These need a plug; a lantern and a fire don't.</summary>
    private static bool IsElectric(string id) => id is "lamp" or "f_pendant" or "f_tv";

    private bool Calm => CanMove && !_now.Focusing && !_now.Dancing && !_sleepy && !_body.Player.IsPlayingOnce && _bubble is null && _waiting is null && !_surprise.IsOpen && !_records.IsOpen;

    /// <summary>Is it time for something rare? Only when you have been looking for a while, and he has nothing else to do.</summary>
    private bool TryMoment()
    {
        if (!_surprises || !Calm || DateTime.UtcNow - _seenSince < TimeSpan.FromSeconds(15)) return false;
        SurpriseData data = _home.Surprises;
        DateTime now = Clock.Now;
        if (data.RainbowDay.Date != now.Date && Outside.RainbowAt(now))
        {
            data.RainbowDay = now;
            _save();
            Run(SeeRainbow);
            return true;
        }
        DateTime before = data.NextMoment;
        RareMoment? rare = RareMoments.Pick(data, now, _outside.Time, _outside.Weather, _plan.Shown.Any(t => IsElectric(t.Thing.Id) && IsOn(t.Thing.Id)), _rng);
        if (data.NextMoment != before) _save();
        if (rare is not { } moment) return false;
        RareMoments.Happened(data, moment, now, _rng);
        _save();
        Run(moment switch { RareMoment.ShootingStar => ShootingStar, RareMoment.Butterfly => ButterflyVisit, _ => PowerCut });
        return true;
    }

    private async void Run(Func<CancellationToken, Task> story)
    {
        EndMoment();
        var mine = _moment = new CancellationTokenSource();
        try { await story(mine.Token); }
        catch (OperationCanceledException) { return; }      // EndMoment tidied up
        if (_moment == mine) EndMoment();
    }

    /// <summary>It is over, or you left the page in the middle of it: everything as before.</summary>
    private void EndMoment()
    {
        if (_moment is not { } moment) return;
        _moment = null;
        moment.Cancel();
        _starFlies = false;
        if (_visitor is { } visitor) ((Canvas)visitor.Parent).Children.Remove(visitor);
        _visitor = null;
        if (_powerOut)
        {
            _powerOut = false;
            DrawLight();
        }
        _nextMove = DateTime.UtcNow.AddSeconds(6);
    }

    /// <summary>A pause that never goes on after EndMoment, not even when it was over in the same instant.</summary>
    private static async Task Wait(int milliseconds, CancellationToken stop)
    {
        await Task.Delay(milliseconds, stop);
        stop.ThrowIfCancellationRequested();
    }

    /// <summary>He flies or walks there; ends when he has arrived.</summary>
    private async Task Go(Spot spot, CancellationToken stop)
    {
        while (Sitting && _body.Player.IsPlayingOnce) await Wait(80, stop);
        if (!CanMove || Math.Abs(spot.X - _x) < 4 && spot.Y == _y) return;
        if (spot.Name == "floor" && _y == FloorY && Math.Abs(spot.X - _x) < 60) WalkTo(spot.X, () => { });
        else FlyTo(spot, () => { });
        await Wait(200, stop);
        for (int i = 0; i < 100 && (!Sitting || _body.Player.IsPlayingOnce); i++) await Wait(80, stop);
    }

    private void Act(string animation) { if (CanMove && !_body.Player.IsPlayingOnce) _body.PlayOnce(animation); }
    private void Tell(string words, double seconds) { if (CanMove) Say(words, seconds); }

    private async Task SeeRainbow(CancellationToken stop)
    {
        await Go(Sill, stop);
        Act("glance_up");
        await Wait(700, stop);
        Tell(new[] { "A rainbow! Come and look, quick!", "The rain left its colors here.", "Somebody painted the sky while it was wet." }[_rng.Next(3)], 5);
        await Wait(5500, stop);
        Act("click_puff");
    }

    private async Task ShootingStar(CancellationToken stop)
    {
        // From the floor he looks up, and his words don't cover the window.
        await Go(new Spot("floor", 118, FloorY), stop);
        if (_body.FacingRight) _body.TurnTo(false);
        await Wait(700, stop);
        // Two chances: the first one is easy to miss.
        for (int pass = 0; pass < 2; pass++)
        {
            Act("glance_up");
            Tell(pass == 0 ? "A shooting star! Click the window and make a wish!" : "Another one! Quick!", 5);
            await Wait(pass == 0 ? 900 : 300, stop);
            Image star = _visitor = Put(_outside.Sky, "s_star", -13, 0);
            _starFlies = true;
            double low = _rng.Next(2, 6);
            for (double x = -12; x < GlassW; x += 0.45)
            {
                Place(star, x, low + x * 0.22);
                await Wait(45, stop);
            }
            _starFlies = false;
            _outside.Sky.Children.Remove(star);
            _visitor = null;
            await Wait(2600, stop);
        }
        Tell("Gone. I made a wish for both of us.", 4);
        await Wait(1200, stop);
    }

    private void Wish()
    {
        if (_visitor is not { } star) return;
        double x = Canvas.GetLeft(star) / U + 5, y = Canvas.GetTop(star) / U;
        EndMoment();
        Surprises.Wish(_home.Surprises, Clock.Now, _rng);
        _mood.Played();
        _save();
        RikoSounds.Play(RikoSound.HappyTrill);
        Image glow = Put(_outside.Sky, "s_wish0", x, y - 3);
        for (int i = 1; i < 3; i++) { int frame = i; After(0.16 * i, () => Show(glow, $"s_wish{frame}")); }
        After(0.6, () => _outside.Sky.Children.Remove(glow));
        HideBubble();
        After(0.4, () => Act("dance_jump"));
        After(1.8, () => Tell(new[] { "You caught it! Don't tell me your wish, or it won't come true.", "I wished too. I can't say what. It's about seeds.", "It heard you. I'm sure." }[_rng.Next(3)], 5));
    }

    private async Task ButterflyVisit(CancellationToken stop)
    {
        double x = 45, y = 22, time = 0;
        Image bug = _visitor = Put(_shine, "s_butterfly0", x, y);
        Act("glance_up");
        Tell(Outside.SeasonOf(Clock.Now) == Season.Winter ? "A butterfly! In winter? Come in, it's warm here." : "A butterfly! It came in through the window!", 4);
        await Flutter(96, 24);
        Task follows = Go(new Spot("floor", 132, FloorY), stop);
        await Flutter(148, 44);
        await follows;
        await Flutter(118, 40);
        follows = Go(new Spot("floor", 110, FloorY), stop);
        await Flutter(92, 50);
        await follows;
        Act("head_tilt");
        await Flutter(_x + 14, _y - 34);
        while (!Sitting || _body.Player.IsPlayingOnce) await Wait(80, stop);
        await Flutter(_x - 3, _y - 27, exact: true);          // it sits down on his head
        if (CanMove) Say("Nobody move.", 3, above: 7);
        for (int i = 0; i < 9; i++)
        {
            Show(bug, $"s_butterfly{(i % 3 == 0 ? 0 : 1)}");
            Place(bug, _x - 3, _y - 27);
            await Wait(330, stop);
        }
        await Flutter(_x + 20, 30);
        await Flutter(46, 20);
        _shine.Children.Remove(bug);
        _visitor = null;
        Act("giggle");
        await Wait(1300, stop);
        Tell("It sat on me! On ME! Did you see?", 4);

        // Up and down on the way, like butterflies fly.
        async Task Flutter(double toX, double toY, bool exact = false)
        {
            double fromX = x, fromY = y, way = Math.Max(1, Math.Sqrt((toX - x) * (toX - x) + (toY - y) * (toY - y))), seconds = Math.Max(0.6, way / 21);
            for (double t = 0; t < seconds; t += 0.05)
            {
                double u = t / seconds, calm = exact ? 1 - u : 1;
                x = fromX + (toX - fromX) * u;
                y = fromY + (toY - fromY) * u;
                time += 0.05;
                Place(bug, x + Math.Sin(time * 3.1) * 2.5 * calm, Math.Max(1, y + Math.Sin(time * 7.3) * 3 * calm));
                Show(bug, $"s_butterfly{(int)(time * 9) % 2}");
                await Wait(50, stop);
            }
            (x, y) = (toX, toY);
        }
    }

    private async Task PowerCut(CancellationToken stop)
    {
        foreach (int wait in new[] { 90, 160, 70, 420, 110, 90 }) { Power(!_powerOut); await Wait(wait, stop); }
        Power(cut: true);
        Act("startled");
        await Wait(1100, stop);
        await Go(SomeSpot("bed") ?? SpotNamed("perch"), stop);
        Tell("Who ate the light?", 3.5);
        await Wait(5000, stop);
        Tell(_spot.Thing == "f_nest" ? "I'm not scared. The nest is a little scared." : "I'm not scared. My feathers are a little scared.", 4);
        await Wait(5500, stop);
        foreach (int wait in new[] { 80, 300, 90 }) { Power(!_powerOut); await Wait(wait, stop); }
        Power(cut: false);
        Act("click_puff");
        await Wait(1300, stop);
        Tell(new[] { "There you are, light. Don't do that again.", "Ha! I knew it was only a nap. For lamps." }[_rng.Next(2)], 4);

        void Power(bool cut)
        {
            _powerOut = cut;
            RikoSounds.Play(RikoSound.Tick);
            DrawLight(now: true);
        }
    }
}
