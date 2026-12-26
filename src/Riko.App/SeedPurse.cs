using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Riko.App;

/// <summary>Your seeds, at the top of the window. A click opens the shop.</summary>
public sealed class SeedPurse : Border
{
    private readonly TextBlock _count = Soft.Text("0", size: 14, bold: true);

    public SeedPurse()
    {
        Height = 32;
        CornerRadius = new CornerRadius(16);
        Padding = new Thickness(10, 0, 12, 0);
        Margin = new Thickness(0, 0, 10, 0);
        Cursor = Cursors.Hand;
        ToolTip = "Your seeds, and the shop";
        SetResourceReference(BackgroundProperty, "Soft");
        _count.VerticalAlignment = VerticalAlignment.Center;
        _count.Margin = new Thickness(7, 0, 0, 0);
        Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { Icon(1.5), _count } };
    }

    public static Image Icon(double size)
    {
        var seed = new Image { Source = SpriteAssets.Picture("seed_coin.png"), Width = 11 * size, Height = 13 * size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(seed, BitmapScalingMode.NearestNeighbor);
        return seed;
    }

    public void Show(long seeds)
    {
        string text = Words(seeds);
        if (_count.Text != text) _count.Text = text;
    }

    public static string Words(long seeds) => seeds.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
}
