using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// Your garden: every finished focus session is a plant on a shelf, the newest first. Click one and it
/// wiggles and tells its story. At 100 plants you make room by removing old ones.
/// </summary>
public sealed class GardenView : Grid
{
    private const int PerShelf = 10, Scale = 3;
    private const double ShelfWidth = 196 * 4 - 14;

    private GardenData _garden = new();
    private Action _save = () => { };
    private readonly StackPanel _shelves = new() { Margin = new Thickness(0, 0, 10, 0) };
    private readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Border _story = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 12, 14, 14), Margin = new Thickness(0, 12, 10, 0), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3) };
    private readonly TextBlock _name = new() { FontSize = 15.5, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _when = new() { FontSize = 13, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _empty = new() { Text = "Nothing here yet.\nFinish a focus session and the first plant moves in.", TextAlignment = TextAlignment.Center, FontSize = 15, LineHeight = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _remove = new() { MinWidth = 150, VerticalAlignment = VerticalAlignment.Center };
    private GardenPlant? _picked;

    public event Action? BackRequested;

    public GardenView()
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Width = 794;
        HorizontalAlignment = HorizontalAlignment.Center;

        var back = new Button { Content = "Back to the desk", MinWidth = 140, HorizontalAlignment = HorizontalAlignment.Left };
        back.SetResourceReference(StyleProperty, "SoftButton");
        back.Click += (_, _) => BackRequested?.Invoke();
        _count.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(back);
        Children.Add(_count);

        var scroller = new ScrollViewer { Content = _shelves, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 12, 0, 0) };
        scroller.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Application.Current.FindResource("SlimScrollBar"));
        SmoothScroll.SetIsEnabled(scroller, true);
        SetRow(scroller, 1);
        Children.Add(scroller);
        _empty.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        SetRow(_empty, 1);
        Children.Add(_empty);

        _story.SetResourceReference(Border.BackgroundProperty, "Card");
        _story.SetResourceReference(Border.BorderBrushProperty, "Line");
        _name.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        _when.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _remove.Style = (Style)Application.Current.FindResource("SoftButton");
        Hold.Attach(_remove, "Hold to remove", RemovePicked);
        var words = new StackPanel { Children = { _name, _when } };
        var line = new DockPanel();
        DockPanel.SetDock(_remove, Dock.Right);
        line.Children.Add(_remove);
        line.Children.Add(words);
        _story.Child = line;
        SetRow(_story, 2);
        Children.Add(_story);
    }

    public void Attach(GardenData garden, Action save)
    {
        _garden = garden;
        _save = save;
    }

    public void Render()
    {
        Pick(null);
        _shelves.Children.Clear();
        List<GardenPlant> plants = Enumerable.Reverse(_garden.Plants).ToList();
        _empty.Visibility = plants.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _count.Text = plants.Count switch
        {
            0 => "",
            1 => "1 plant",
            _ when _garden.IsFull && _garden.Waiting.Count > 0 => $"The garden is full. {_garden.Waiting.Count} waiting for a spot: remove an old plant",
            _ when _garden.IsFull => "100 plants. The garden is full!",
            _ => $"{plants.Count} plants",
        };
        for (int i = 0; i < plants.Count; i += PerShelf) _shelves.Children.Add(Shelf(plants.Skip(i).Take(PerShelf)));
    }

    private FrameworkElement Shelf(IEnumerable<GardenPlant> plants)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0) };
        foreach (GardenPlant plant in plants) row.Children.Add(Pot(plant));
        var board = Picture(SpriteAssets.Picture("shelf.png"), 4);
        board.Width = ShelfWidth;
        board.Stretch = Stretch.Fill;
        return new StackPanel { Children = { row, board }, Margin = new Thickness(0, 4, 0, 6), HorizontalAlignment = HorizontalAlignment.Left };
    }

    private static Image Picture(BitmapSource source, int scale)
    {
        var image = new Image { Source = source, Width = source.PixelWidth * scale, Height = source.PixelHeight * scale, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    private FrameworkElement Pot(GardenPlant plant)
    {
        const double w = 73;
        Image green = Picture(Pixels.Plant(plant.Kind, plant.Size), Scale), pot = Picture(SpriteAssets.Picture("pot.png"), Scale);
        green.RenderTransformOrigin = new Point(0.5, 1);
        green.RenderTransform = new RotateTransform();
        var place = new Canvas { Width = w, Height = (Pixels.PlantH + 6) * Scale, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        Canvas.SetLeft(green, Math.Round((w - green.Width) / 2));
        Canvas.SetTop(green, 0);
        Canvas.SetLeft(pot, Math.Round((w - pot.Width) / 2));
        Canvas.SetBottom(pot, 0);
        place.Children.Add(green);
        place.Children.Add(pot);
        place.MouseLeftButtonUp += (_, _) =>
        {
            Pixels.Wiggle(green);
            RikoSounds.Play(RikoSound.Leaves);
            Pick(plant);
        };
        return place;
    }

    private void Pick(GardenPlant? plant)
    {
        _picked = plant;
        _story.Visibility = plant is null ? Visibility.Collapsed : Visibility.Visible;
        if (plant is null) return;
        _name.Text = Plants.Name(plant.Kind) + (Plants.IsRare(plant.Kind) ? "  (rare!)" : "");
        _when.Text = plant.Story + (plant.Task is { Length: > 0 } task ? $", while we worked on “{task}”" : "");
        _when.ToolTip = plant.Task is { Length: > 40 } ? plant.Task : null;
        Motion.FadeIn(_story, 6, 0.25);
    }

    private void RemovePicked()
    {
        if (_picked is null) return;
        _garden.Remove(_picked.Id);
        _save();
        Render();
    }
}
