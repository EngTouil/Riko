using System;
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
        Pixels.Show(_hills, "hills_" + Outside.SeasonOf(now).ToString().ToLowerInvariant());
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

    /// <summary>How dark it is in a room with this window (0 to 1), and the color of that darkness.</summary>
    public (Color Color, double Darkness) Shade(bool lampOn)
    {
        bool night = Time == SkyTime.Night, low = Time is SkyTime.Dawn or SkyTime.Sunset;
        double dark = night ? (lampOn ? 0.24 : 0.46) : low ? 0.12 : IsGray ? 0.08 : 0;
        if (Theme.IsDark) dark = Math.Max(dark, 0.14);
        return (low ? Color.FromRgb(0x5A, 0x2E, 0x4C) : Color.FromRgb(0x14, 0x16, 0x38), dark);
    }
}
