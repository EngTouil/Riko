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

    public static void Clickable(FrameworkElement image, Action click)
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
/// The world outside: sky, sun or moon, clouds, hills of the season, rain and snow. The same weather on every
/// page: small behind a window (40 x 27 small pixels), or big ("big_" pictures) as the whole background.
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

    private sealed class Firework
    {
        public required Image Picture;
        public int Color, Frame;
    }

    private readonly Canvas _sparks = new();
    private readonly List<Firework> _fireworks = new();
    private readonly Random _rng = new();
    private int _nextFirework;

    /// <summary>New Year's night: fireworks behind the hills.</summary>
    private void Celebrate()
    {
        for (int i = _fireworks.Count - 1; i >= 0; i--)
        {
            Firework f = _fireworks[i];
            if (++f.Frame < FireworkFrames) { f.Picture.Source = Spark(f); continue; }
            _sparks.Children.Remove(f.Picture);
            _fireworks.RemoveAt(i);
        }
        if (SpecialDay.Holiday != Holiday.NewYear || Time != SkyTime.Night || --_nextFirework > 0) return;
        bool big = _size.Length > 0;
        _nextFirework = _rng.Next(big ? 2 : 3, big ? 8 : 12);
        int w = (int)(Width / Pixels.U), size = big ? 35 : 17;
        var firework = new Firework { Color = _rng.Next(4), Picture = new Image { Width = size * Pixels.U, Height = size * Pixels.U, Stretch = Stretch.Fill } };
        RenderOptions.SetBitmapScalingMode(firework.Picture, BitmapScalingMode.NearestNeighbor);
        firework.Picture.Source = Spark(firework);
        Pixels.Place(firework.Picture, big ? _rng.Next(18, 150) : _rng.Next(-4, w - 12), _rng.Next(-size / 5, big ? 24 : 7));
        _sparks.Children.Add(firework.Picture);
        _fireworks.Add(firework);
    }

    private const int FireworkFrames = 6;

    /// <summary>Its picture right now, from the sheet: a row per color, a column per frame.</summary>
    private BitmapSource Spark(Firework f)
    {
        BitmapSource sheet = SpriteAssets.Picture(_size + "fireworks.png");
        int size = sheet.PixelWidth / FireworkFrames;
        return new CroppedBitmap(sheet, new Int32Rect(f.Frame * size, f.Color * size, size, size));
    }

    /// <summary>Between the hills and the falling rain: a visitor on the sill.</summary>
    public Canvas Visitors { get; } = new();

    private readonly string _size;
    private readonly double _sunX, _wrap, _cloudW, _low;
    private readonly (double X, double Y) _first, _second;

    public OutsideView(string size = "", int width = GlassW, int height = GlassH)
    {
        _size = size;
        bool big = size.Length > 0;
        (_sunX, _low, _cloudW, _first, _second) = big ? (150.0, 30.0, 30.0, (34.0, 7.0), (104.0, 19.0)) : (28.0, 10.0, 17.0, (3.0, 3.0), (24.0, 9.0));
        _wrap = width + _cloudW + 1;
        Width = width * Pixels.U;
        Height = height * Pixels.U;
        ClipToBounds = true;
        _sky = Pixels.Put(this, size + "sky_day", 0, 0);
        _sun = Pixels.Put(this, size + "sun", _sunX, 2);
        Children.Add(_sparks);
        _cloud1 = Pixels.Put(this, size + "cloud", _first.X, _first.Y);
        _cloud2 = Pixels.Put(this, size + "cloud", _second.X, _second.Y);
        _hills = Pixels.Put(this, size + "hills_spring", 0, 0);
        Children.Add(Visitors);
        _falling = Pixels.Put(this, size + "rain0", 0, 0);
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
        DateTime now = Clock.Now;
        _nextLook = DateTime.UtcNow.AddSeconds(30);
        Weather = Outside.WeatherAt(now);
        Time = Outside.TimeOf(now);
        bool night = Time == SkyTime.Night;
        Pixels.Show(_sky, _size + (IsGray ? (night ? "sky_graynight" : "sky_gray") : Time switch
        {
            SkyTime.Dawn => "sky_dawn",
            SkyTime.Sunset => "sky_sunset",
            SkyTime.Night => "sky_night",
            _ => "sky_day",
        }));
        Pixels.Show(_hills, _size + "hills_" + Outside.SeasonOf(now).ToString().ToLowerInvariant() + (night ? "_night" : ""));
        _falling.Opacity = night ? 0.45 : 1;
        Pixels.Show(_sun, _size + (night ? "moon" : "sun"));
        Pixels.Place(_sun, _sunX, Time switch { SkyTime.Dawn => _low + 1, SkyTime.Sunset => _low + 2, _ => _size.Length > 0 ? 7 : 2 });
        _sun.Visibility = IsGray ? Visibility.Collapsed : Visibility.Visible;
        string cloud = _size + (IsGray ? "cloud_dark" : "cloud");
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
        if (_fireworks.Count > 0 || SpecialDay.Holiday == Holiday.NewYear) Celebrate();
        _cloudX = (_cloudX + 0.12) % _wrap;
        Pixels.Place(_cloud1, (_first.X + _cloudX + _cloudW) % _wrap - _cloudW, _first.Y);
        Pixels.Place(_cloud2, (_second.X + _cloudX + _cloudW) % _wrap - _cloudW, _second.Y);
        if (Weather == Weather.Rain) Pixels.Show(_falling, _size + $"rain{_frame % 4}");
        else if (Weather == Weather.Snow && _frame % 2 == 0) Pixels.Show(_falling, _size + $"snow{_frame / 2 % 8}");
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
    private readonly Canvas[] _layers;
    private bool _isDark;

    /// <summary>How dark the night is without a lamp. Outside, under the moon, less than in a room.</summary>
    public double NightDarkness { get; init; } = 0.72;
    /// <summary>At least this dark in dark mode, also by day, so it fits the window around it.</summary>
    public double DarkModeDarkness { get; init; } = 0.36;

    /// <param name="name">The pictures: name_open, name_glass, name_lit and name_moon (make_room.py).</param>
    /// <param name="things">Everything that can stand in front of the window. As big as the scene.</param>
    public RoomLight(string name, int width, int height, Canvas things, string glow, double glowX, double glowY)
    {
        IsHitTestVisible = false;
        double w = width * Pixels.U, h = height * Pixels.U;
        Canvas walls = Dark(new Rect(0, 0, w, h), Mask(name + "_open"));
        walls.CacheMode = new BitmapCache();             // it only changes with the light
        Children.Add(walls);
        // In front of the glass things move, so this part is drawn again and again: only as big as the glass itself.
        var (glass, even) = Glass(name);
        Canvas inFront = Dark(glass, new VisualBrush(things) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = glass, Stretch = Stretch.Fill });
        Canvas onlyGlass = inFront;
        if (even is { } strength) inFront.Opacity = strength;       // the same everywhere: no mask needed
        else
        {
            onlyGlass = new Canvas { Width = glass.Width, Height = glass.Height, OpacityMask = Mask(name + "_glass", glass, w, h), Children = { inFront } };
            RenderOptions.SetBitmapScalingMode(onlyGlass, BitmapScalingMode.NearestNeighbor);
        }
        SetLeft(onlyGlass, glass.X);
        SetTop(onlyGlass, glass.Y);
        Children.Add(onlyGlass);
        _layers = new[] { walls, onlyGlass };
        walls.Visibility = onlyGlass.Visibility = Visibility.Collapsed;
        _moon = Pixels.Put(this, name + "_moon", 0, 0);
        _glow = Pixels.Put(this, glow, glowX, glowY);
        _moon.Opacity = _glow.Opacity = 0;

        Canvas Dark(Rect place, Brush where)
        {
            var layer = new Canvas { Width = place.Width, Height = place.Height, OpacityMask = where };
            RenderOptions.SetBitmapScalingMode(layer, BitmapScalingMode.NearestNeighbor);
            var off = new System.Windows.Shapes.Rectangle { Width = place.Width, Height = place.Height, Opacity = 0 };
            var on = new System.Windows.Shapes.Rectangle { Width = place.Width, Height = place.Height, Opacity = 0, OpacityMask = Mask(name + "_lit", place, w, h) };
            RenderOptions.SetBitmapScalingMode(on, BitmapScalingMode.NearestNeighbor);
            _off.Add(off);
            _on.Add(on);
            layer.Children.Add(off);
            layer.Children.Add(on);
            return layer;
        }
    }

    private static ImageBrush Mask(string picture) => new(SpriteAssets.Picture(picture + ".png")) { Stretch = Stretch.Fill };

    /// <summary>Only a part of the mask, for a layer that covers only that part.</summary>
    private static ImageBrush Mask(string picture, Rect part, double w, double h)
    {
        ImageBrush mask = Mask(picture);
        mask.Viewbox = new Rect(part.X / w, part.Y / h, part.Width / w, part.Height / h);
        return mask;
    }

    /// <summary>Where the glass is, on screen units, and how clear, if that is the same everywhere.</summary>
    private static (Rect Place, double? Even) Glass(string name)
    {
        var picture = new FormatConvertedBitmap(SpriteAssets.Picture(name + "_glass.png"), PixelFormats.Bgra32, null, 0);
        int w = picture.PixelWidth, h = picture.PixelHeight, left = w, top = h, right = -1, bottom = -1, filled = 0, low = 255, high = 0;
        var pixels = new byte[w * h * 4];
        picture.CopyPixels(pixels, w * 4, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte alpha = pixels[(y * w + x) * 4 + 3];
                if (alpha == 0) continue;
                filled++;
                (low, high) = (Math.Min(low, alpha), Math.Max(high, alpha));
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        if (right < 0) return (new Rect(0, 0, w * Pixels.U, h * Pixels.U), null);
        int wide = right - left + 1, tall = bottom - top + 1;
        return (new Rect(left * Pixels.U, top * Pixels.U, wide * Pixels.U, tall * Pixels.U), filled == wide * tall && low == high ? low / 255.0 : null);
    }

    public void Set(OutsideView outside, bool lampOn)
    {
        bool night = outside.Time == SkyTime.Night, low = outside.Time is SkyTime.Dawn or SkyTime.Sunset;
        double dark = night ? NightDarkness : low ? 0.22 : outside.IsGray ? 0.12 : 0;
        if (Theme.IsDark) dark = Math.Max(dark, DarkModeDarkness);
        var color = new SolidColorBrush(night ? Theme.IsDark ? Color.FromRgb(0x17, 0x12, 0x18) : Color.FromRgb(0x14, 0x12, 0x2A)
            : Theme.IsDark ? Color.FromRgb(0x20, 0x16, 0x14) : low ? Color.FromRgb(0x4A, 0x26, 0x38) : Color.FromRgb(0x16, 0x13, 0x2C));
        color.Freeze();
        Rest(_isDark = dark > 0);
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

    /// <summary>
    /// Masks cost a lot, also when the dark behind them is invisible. By day they are taken out completely.
    /// </summary>
    private void Rest(bool dark)
    {
        Visibility wanted = dark ? Visibility.Visible : Visibility.Collapsed;
        if (_layers[0].Visibility == wanted) return;
        if (dark)
        {
            ((BitmapCache)_layers[0].CacheMode).RenderAtScale = VisualTreeHelper.GetDpi(this).DpiScaleX;       // as sharp as the screen
            foreach (Canvas layer in _layers) layer.Visibility = wanted;
            return;
        }
        Pixels.After(0.3, () => { if (!_isDark) foreach (Canvas layer in _layers) layer.Visibility = Visibility.Collapsed; });       // once it has faded
    }
}

/// <summary>The time in the scenes.</summary>
public static class Clock
{
    public static DateTime Now => DateTime.Now;
}

/// <summary>A speech bubble in a scene of the app window (the one on the desktop is <see cref="SpeechBubble"/>).</summary>
public static class SceneBubble
{
    /// <param name="x">The middle of the speaker, on screen units.</param>
    /// <param name="top">Just above its head.</param>
    public static FrameworkElement Show(Canvas on, string text, double x, double top, double width)
    {
        var words = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 210, FontSize = 13, TextAlignment = TextAlignment.Center };
        words.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        var box = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 7, 12, 8), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Child = words, IsHitTestVisible = false };
        box.SetResourceReference(Border.BackgroundProperty, "Card");
        box.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        on.Children.Add(box);
        box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = box.DesiredSize.Width, y = top - box.DesiredSize.Height;
        bool beside = y < 6;                         // no room above: next to its head
        Canvas.SetLeft(box, Math.Clamp(beside ? (x < width / 2 ? x + 46 : x - 46 - w) : x - w / 2, 8, Math.Max(8, width - w - 8)));
        Canvas.SetTop(box, beside ? Math.Max(8, top + 3 * Pixels.U) : y);
        Motion.FadeIn(box, 6, 0.25);
        return box;
    }
}
