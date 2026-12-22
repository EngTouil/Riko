using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>Helpers for the pixel scenes in the app window: small pictures shown 4 times bigger, on whole pixels.</summary>
public static class Pixels
{
    /// <summary>One art pixel on screen.</summary>
    public const int U = 4;

    public static Image Put(Canvas on, string name, double x, double y)
    {
        var image = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        Show(image, name);
        Place(image, x, y);
        on.Children.Add(image);
        return image;
    }

    public static void Show(Image image, string name)
    {
        if (image.Tag as string == name) return;
        image.Tag = name;
        BitmapSource picture = SpriteAssets.Picture(name + ".png");
        image.Source = picture;
        image.Width = picture.PixelWidth * U;
        image.Height = picture.PixelHeight * U;
    }

    public static void Place(UIElement image, double x, double y)
    {
        Canvas.SetLeft(image, Math.Round(x) * U);
        Canvas.SetTop(image, Math.Round(y) * U);
    }

    public static void Clickable(Image image, Action click)
    {
        image.Cursor = Cursors.Hand;
        image.MouseLeftButtonUp += (_, _) => click();
    }

    /// <summary>A plant shakes its leaves. Its RenderTransform must be a RotateTransform.</summary>
    public static void Wiggle(UIElement plant)
    {
        var wiggle = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        double[] angles = { 7, -6, 4, -3, 1, 0 };
        for (int i = 0; i < angles.Length; i++) wiggle.KeyFrames.Add(new EasingDoubleKeyFrame(angles[i], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.11 * (i + 1)))));
        plant.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, wiggle);
    }

    public static void After(double seconds, Action what)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => { timer.Stop(); what(); };
        timer.Start();
    }

    public const int PlantW = 20, PlantH = 30;

    /// <summary>A plant from the garden. Stage: 0 sprout ... 4 full.</summary>
    public static BitmapSource Plant(PlantKind kind, int size, int stage = Plants.Stages - 1)
    {
        var picture = new CroppedBitmap(SpriteAssets.Picture("plants.png"), new Int32Rect(stage * PlantW, ((int)kind * 3 + size) * PlantH, PlantW, PlantH));
        picture.Freeze();
        return picture;
    }
}

/// <summary>
/// What you see through a window: sky, sun or moon, clouds, hills of the season, rain and snow. The same on
/// every page. The glass is 40 x 27 small pixels.
/// </summary>
public sealed class OutsideView : Canvas
{
    public const int GlassW = 40, GlassH = 27;

    private readonly Image _sky, _sun, _hills, _cloud1, _cloud2, _falling;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(130) };
    private DateTime _nextLook;
    private double _cloudX;
    private int _frame;

    public Weather Weather { get; private set; }
    public SkyTime Time { get; private set; }
    public bool IsGray => Weather is Weather.Rain or Weather.Snow;

    /// <summary>The light outside may have changed.</summary>
    public event Action? Looked;

    /// <summary>Between the hills and the falling rain: a visitor on the sill.</summary>
    public Canvas Visitors { get; } = new();

    public OutsideView()
    {
        Width = GlassW * Pixels.U;
        Height = GlassH * Pixels.U;
        ClipToBounds = true;
        _sky = Pixels.Put(this, "sky_day", 0, 0);
        _sun = Pixels.Put(this, "sun", 28, 2);
        _cloud1 = Pixels.Put(this, "cloud", 3, 3);
        _cloud2 = Pixels.Put(this, "cloud", 24, 9);
        _hills = Pixels.Put(this, "hills_spring", 0, 0);
        Children.Add(Visitors);
        _falling = Pixels.Put(this, "rain0", 0, 0);
        _tick.Tick += (_, _) => Move();
    }

    /// <summary>Everything stands still while you can't see it.</summary>
    public void SetRunning(bool running)
    {
        if (running) { Look(); _tick.Start(); }
        else _tick.Stop();
    }

    public void Look()
    {
        DateTime now = DateTime.Now;
        _nextLook = DateTime.UtcNow.AddSeconds(30);
        Weather = Outside.WeatherAt(now);
        Time = Outside.TimeOf(now);
        bool night = Time == SkyTime.Night;
        Pixels.Show(_sky, IsGray ? (night ? "sky_graynight" : "sky_gray") : Time switch
        {
            SkyTime.Dawn => "sky_dawn",
            SkyTime.Sunset => "sky_sunset",
            SkyTime.Night => "sky_night",
            _ => "sky_day",
        });
        Pixels.Show(_hills, "hills_" + Outside.SeasonOf(now).ToString().ToLowerInvariant() + (night ? "_night" : ""));
        _falling.Opacity = night ? 0.45 : 1;
        Pixels.Show(_sun, night ? "moon" : "sun");
        Pixels.Place(_sun, 28, Time switch { SkyTime.Dawn => 11, SkyTime.Sunset => 12, _ => 2 });
        _sun.Visibility = IsGray ? Visibility.Collapsed : Visibility.Visible;
        string cloud = IsGray ? "cloud_dark" : "cloud";
        Pixels.Show(_cloud1, cloud);
        Pixels.Show(_cloud2, cloud);
        _cloud1.Opacity = _cloud2.Opacity = night ? 0.35 : 1;
        _cloud1.Visibility = Weather == Weather.Clear && night ? Visibility.Collapsed : Visibility.Visible;
        _cloud2.Visibility = Weather == Weather.Clear ? Visibility.Collapsed : Visibility.Visible;
        _falling.Visibility = IsGray ? Visibility.Visible : Visibility.Collapsed;
        Looked?.Invoke();
    }

    private void Move()
    {
        if (DateTime.UtcNow >= _nextLook) Look();
        _frame++;
        _cloudX = (_cloudX + 0.12) % 58;
        Pixels.Place(_cloud1, (3 + _cloudX + 17) % 58 - 17, 3);
        Pixels.Place(_cloud2, (24 + _cloudX * 0.999 + 17) % 58 - 17, 9);
        if (Weather == Weather.Rain) Pixels.Show(_falling, $"rain{_frame % 4}");
        else if (Weather == Weather.Snow && _frame % 2 == 0) Pixels.Show(_falling, $"snow{_frame / 2 % 8}");
    }
}

/// <summary>
/// The light in a room. At night it is dark, with a little moonlight from the window; a lamp makes everything
/// around it bright again. By day you hardly see a difference. Only the glass of the window stays clear, and
/// whatever stands in front of the glass gets dark like the rest.
/// </summary>
public sealed class RoomLight : Canvas
{
    private readonly List<System.Windows.Shapes.Rectangle> _off = new(), _on = new();
    private readonly Image _moon, _glow;

    /// <param name="name">The pictures: name_open, name_glass, name_lit and name_moon (make_room.py).</param>
    /// <param name="things">Everything that can stand in front of the window. As big as the scene.</param>
    public RoomLight(string name, int width, int height, Canvas things, string glow, double glowX, double glowY)
    {
        IsHitTestVisible = false;
        double w = width * Pixels.U, h = height * Pixels.U;
        Children.Add(Dark(Mask(name + "_open")));
        Canvas inFront = Dark(new VisualBrush(things) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, w, h), Stretch = Stretch.Fill });
        var onlyGlass = new Canvas { Width = w, Height = h, OpacityMask = Mask(name + "_glass"), Children = { inFront } };
        RenderOptions.SetBitmapScalingMode(onlyGlass, BitmapScalingMode.NearestNeighbor);
        Children.Add(onlyGlass);
        _moon = Pixels.Put(this, name + "_moon", 0, 0);
        _glow = Pixels.Put(this, glow, glowX, glowY);
        _moon.Opacity = _glow.Opacity = 0;

        Canvas Dark(Brush where)
        {
            var layer = new Canvas { Width = w, Height = h, OpacityMask = where };
            RenderOptions.SetBitmapScalingMode(layer, BitmapScalingMode.NearestNeighbor);
            var off = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Opacity = 0 };
            var on = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Opacity = 0, OpacityMask = Mask(name + "_lit") };
            RenderOptions.SetBitmapScalingMode(on, BitmapScalingMode.NearestNeighbor);
            _off.Add(off);
            _on.Add(on);
            layer.Children.Add(off);
            layer.Children.Add(on);
            return layer;
        }
    }

    private static ImageBrush Mask(string picture) => new(SpriteAssets.Picture(picture + ".png")) { Stretch = Stretch.Fill };

    public void Set(OutsideView outside, bool lampOn)
    {
        bool night = outside.Time == SkyTime.Night, low = outside.Time is SkyTime.Dawn or SkyTime.Sunset;
        double dark = night ? 0.72 : low ? 0.22 : outside.IsGray ? 0.12 : 0;
        if (Theme.IsDark) dark = Math.Max(dark, 0.36);
        var color = new SolidColorBrush(night ? Theme.IsDark ? Color.FromRgb(0x17, 0x12, 0x18) : Color.FromRgb(0x14, 0x12, 0x2A)
            : Theme.IsDark ? Color.FromRgb(0x20, 0x16, 0x14) : low ? Color.FromRgb(0x4A, 0x26, 0x38) : Color.FromRgb(0x16, 0x13, 0x2C));
        color.Freeze();
        bool helps = lampOn && (night || low);           // by day there is enough light anyway
        foreach (var part in _off) { part.Fill = color; Fade(part, helps ? 0 : lampOn ? dark * 0.85 : dark); }
        foreach (var part in _on) { part.Fill = color; Fade(part, helps ? dark : 0); }
        Fade(_moon, !night ? 0 : (lampOn ? 0.25 : 1) * (outside.IsGray ? 0.45 : 1));
        Fade(_glow, !lampOn ? 0 : night ? 1 : low ? 0.6 : outside.IsGray ? 0.35 : 0.2);
    }

    private static void Fade(UIElement part, double to)
    {
        if (Math.Abs(part.Opacity - to) > 0.001) part.BeginAnimation(OpacityProperty, Motion.To(to, 0.25));
    }
}
