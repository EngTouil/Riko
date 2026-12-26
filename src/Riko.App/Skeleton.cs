using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Riko.App;

/// <summary>
/// The soft gray shape of a page. It is there the moment you click a tab, and the real page fades in over it,
/// so switching feels instant and never flashes.
/// </summary>
internal sealed class Skeleton : Canvas
{
    private const double Scene = 18, Card = 14;

    /// <summary>x, y, width, height, corner: the same places as on the real page.</summary>
    private static readonly Dictionary<MainPage, (double X, double Y, double W, double H, double R)[]> Shapes = new()
    {
        [MainPage.Home] = [(14, 29, 784, 296, Scene), (20, 340, 176, 14, 7), (213, 344, 470, 6, 3), (14, 369, 253, 87, Card), (279, 369, 253, 87, Card), (545, 369, 253, 87, Card)],
        [MainPage.Focus] = [(14, 34, 784, 272, Scene), (14, 336, 330, 46, 23), (498, 336, 300, 46, 23), (18, 424, 200, 14, 7), (690, 424, 108, 14, 7)],
        [MainPage.Todo] = [(56, 1, 700, 73, Card), (56, 89, 700, 55, Card), (56, 158, 700, 63, Card), (56, 229, 700, 63, Card), (56, 300, 700, 63, Card), (56, 371, 700, 63, Card)],
        [MainPage.Flock] = [(18, 21, 60, 16, 8), (14, 49, 784, 296, Scene), (20, 360, 176, 14, 7), (213, 364, 470, 6, 3), (14, 389, 253, 87, Card), (279, 389, 253, 87, Card), (545, 389, 253, 87, Card)],
        [MainPage.Games] = [(14, 20, 170, 16, 8), (14, 53, 784, 368, Scene), (186, 433, 440, 46, 23)],
        [MainPage.Shop] = [(14, 18, 170, 18, 9), (14, 53, 340, 368, Scene), (370, 53, 99, 149, Card), (480, 53, 99, 149, Card), (589, 53, 99, 149, Card), (699, 53, 99, 149, Card), (370, 212, 99, 149, Card), (480, 212, 99, 149, Card), (589, 212, 99, 149, Card), (699, 212, 99, 149, Card), (370, 371, 428, 50, Card), (14, 433, 784, 46, Card)],
        [MainPage.Settings] = [(16, 3, 132, 38, 12), (32, 59, 60, 12, 6), (32, 102, 60, 12, 6), (32, 145, 60, 12, 6), (32, 188, 60, 12, 6), (32, 231, 60, 12, 6), (32, 274, 60, 12, 6), (169, 1, 614, 68, Card), (169, 82, 606, 398, Card)],
    };

    public Skeleton()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Visibility = Visibility.Collapsed;
    }

    public void Show(MainPage page)
    {
        Children.Clear();
        foreach (var (x, y, w, h, r) in Shapes[page])
        {
            var block = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r) };
            block.SetResourceReference(Border.BackgroundProperty, "Soft");
            SetLeft(block, x);
            SetTop(block, y);
            Children.Add(block);
        }
        BeginAnimation(OpacityProperty, null);
        Opacity = 1;
        Visibility = Visibility.Visible;
    }

    /// <summary>The page is there: the shape melts away under it.</summary>
    public void Leave()
    {
        var fade = Motion.To(0, 0.24);
        fade.Completed += (_, _) => { if (Opacity < 0.01) Visibility = Visibility.Collapsed; };
        BeginAnimation(OpacityProperty, fade);
    }
}
