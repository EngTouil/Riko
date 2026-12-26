using System.Linq;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// What the two birds wear right now and the color of their feathers, everywhere: on the desktop, in the room, on the
/// branch, at the games. As one word for <see cref="SpriteAssets.Wear"/>: "beanie~pink".
/// </summary>
public static class Wardrobe
{
    private static string _riko = "", _friend = "";

    /// <summary>Goes up with every change, so a scene that stood still knows its bird is dressed the old way.</summary>
    public static int Changes { get; private set; }

    public static string Of(bool friend) => friend ? _friend : _riko;

    /// <summary>Its outfit, or how it would look with something else on.</summary>
    public static string Outfit(WalletData wallet, bool friend, ShopItem? tries = null)
    {
        bool color = tries is not null && Shop.Colors.Contains(tries);
        string look = (color || tries is null ? Shop.Wears(wallet, friend) : tries)?.Id ?? "", feathers = Shop.ColorOf(color ? tries : Shop.Colored(wallet, friend));
        return feathers.Length == 0 ? look : look + "~" + feathers;
    }

    public static void Apply(WalletData wallet)
    {
        string riko = Outfit(wallet, friend: false), friend = Outfit(wallet, friend: true);
        if (riko == _riko && friend == _friend) return;
        (_riko, _friend) = (riko, friend);
        Changes++;
        SpecialDay.ClothesChanged();
        SpriteAssets.PutAway((false, riko), (true, friend));
    }
}
