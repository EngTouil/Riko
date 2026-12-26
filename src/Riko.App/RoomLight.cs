using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>A lamp in a room, in small pixels. Id: which thing it is, so its glow stays the same picture while it moves.</summary>
public readonly record struct RoomLamp(string Id, double X, double Y, LampSpec Spec, bool On);

/// <summary>
/// The light in a room. At night it is dark, with a little moonlight from the window; every lamp makes its own part
/// of the room bright again. By day you hardly see a difference. Only the glass of the window stays clear, and
/// whatever stands in front of the glass gets dark like the rest.
/// The darkness is one small picture (a pixel for every art pixel), worked out here and shown 4 times bigger.
/// </summary>
public sealed class RoomLight : Canvas
{
    private const double FadeSeconds = 0.25;

    private readonly int _w, _h;
    private readonly byte[] _open, _glass;           // where the dark lies: everywhere but the glass, and in front of the glass
    private readonly Int32Rect _pane;                // the glass
    private readonly float[] _left, _dark, _from, _goal;
    private readonly byte[] _wallPixels, _panePixels;
    private readonly WriteableBitmap _wallPicture, _panePicture;
    private readonly Image _walls, _moon;
    private readonly Canvas _inFront, _glows = new();
    private readonly Dictionary<string, Image> _glowOf = new();
    private readonly FrameTimer _frames = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _start;
    private Color _color, _fromColor, _goalColor;
    private double _moonLeft = 1;                    // how much of the moonlight you still see next to the lamps
    private bool _drawn, _anyLamp;

    /// <summary>How dark the night is without a lamp. Outside, under the moon, less than in a room.</summary>
    public double NightDarkness { get; init; } = 0.72;
    /// <summary>At least this dark in dark mode, also by day, so it fits the window around it.</summary>
    public double DarkModeDarkness { get; init; } = 0.36;

    /// <summary>A scene with one lamp that never moves: its light is a picture, name_lit (make_room.py).</summary>
    public RoomLight(string name, int width, int height, Canvas things, string glow, double glowX, double glowY) : this(name, width, height, things)
    {
        byte[] lit = Alpha(name + "_lit", out _, out _);
        for (int i = 0; i < _left.Length; i++) _left[i] = lit[i] / 255f;
        _moonLeft = 0.25;
        Image image = Pixels.Put(_glows, glow, glowX, glowY);
        image.Opacity = 0;
        _glowOf[""] = image;
    }

    /// <summary>A room where lamps come, go and move: see <see cref="SetLamps"/>.</summary>
    /// <param name="name">The pictures: name_open, name_glass and name_moon (make_room.py).</param>
    /// <param name="things">Everything that can stand in front of the window. As big as the scene.</param>
    public RoomLight(string name, int width, int height, Canvas things)
    {
        IsHitTestVisible = false;
        (_w, _h) = (width, height);
        _open = Alpha(name + "_open", out _, out _);
        _glass = Alpha(name + "_glass", out _, out _);
        _pane = Bounds(_glass, _w, _h);
        _left = new float[_w * _h];
        _dark = new float[_w * _h];
        _from = new float[_w * _h];
        _goal = new float[_w * _h];
        Array.Fill(_left, 1f);
        _wallPixels = new byte[_w * _h * 4];
        _panePixels = new byte[_pane.Width * _pane.Height * 4];
        _wallPicture = new WriteableBitmap(_w, _h, 96, 96, PixelFormats.Pbgra32, null);
        _panePicture = new WriteableBitmap(_pane.Width, _pane.Height, 96, 96, PixelFormats.Pbgra32, null);
        _walls = Big(_wallPicture);
        var pane = new Rect(_pane.X * Pixels.U, _pane.Y * Pixels.U, _pane.Width * Pixels.U, _pane.Height * Pixels.U);
        // In front of the glass things move, so this part is drawn again and again: only as big as the glass itself.
        _inFront = new Canvas
        {
            Width = pane.Width, Height = pane.Height, Children = { Big(_panePicture) },
            OpacityMask = new VisualBrush(things) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = pane, Stretch = Stretch.Fill },
        };
        SetLeft(_inFront, pane.X);
        SetTop(_inFront, pane.Y);
        _walls.Visibility = _inFront.Visibility = Visibility.Collapsed;
        Children.Add(_walls);
        Children.Add(_inFront);
        _moon = Pixels.Put(this, name + "_moon", 0, 0);
        _moon.Opacity = 0;
        Children.Add(_glows);
        _frames.Tick += (_, _) => Step();
    }

    private static Image Big(BitmapSource picture)
    {
        var image = new Image { Source = picture, Width = picture.PixelWidth * Pixels.U, Height = picture.PixelHeight * Pixels.U, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    /// <summary>How solid every pixel of a picture is.</summary>
    internal static byte[] Alpha(string name, out int w, out int h)
    {
        var picture = new FormatConvertedBitmap(SpriteAssets.Picture(name + ".png"), PixelFormats.Bgra32, null, 0);
        (w, h) = (picture.PixelWidth, picture.PixelHeight);
        var pixels = new byte[w * h * 4];
        picture.CopyPixels(pixels, w * 4, 0);
        var alpha = new byte[w * h];
        for (int i = 0; i < alpha.Length; i++) alpha[i] = pixels[i * 4 + 3];
        return alpha;
    }

    private static Int32Rect Bounds(byte[] mask, int w, int h)
    {
        int left = w, top = h, right = -1, bottom = -1;
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i] == 0) continue;
            (left, right) = (Math.Min(left, i % w), Math.Max(right, i % w));
            (top, bottom) = (Math.Min(top, i / w), Math.Max(bottom, i / w));
        }
        return right < 0 ? new Int32Rect(0, 0, w, h) : new Int32Rect(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>The lamps in the room, also those that are off. Call <see cref="Look"/> after it.</summary>
    public void SetLamps(IReadOnlyList<RoomLamp> lamps)
    {
        var on = new List<(double, double, LampSpec)>();
        var here = new HashSet<string>();
        foreach (RoomLamp lamp in lamps)
        {
            here.Add(lamp.Id);
            if (!_glowOf.TryGetValue(lamp.Id, out Image? glow))
            {
                _glowOf[lamp.Id] = glow = Pixels.Put(_glows, lamp.Spec.Glow, 0, 0);
                glow.Opacity = 0;
            }
            Pixels.Place(glow, lamp.X - lamp.Spec.X + lamp.Spec.GlowX, lamp.Y - lamp.Spec.Y + lamp.Spec.GlowY);
            if (lamp.On) on.Add((lamp.X, lamp.Y, lamp.Spec));
            _isOn[lamp.Id] = lamp.On;
        }
        foreach (string gone in new List<string>(_glowOf.Keys))
        {
            if (here.Contains(gone)) continue;
            _glows.Children.Remove(_glowOf[gone]);
            _glowOf.Remove(gone);
            _isOn.Remove(gone);
        }
        LampLight.Fill(_left, _w, _h, on);
        // Next to a bright lamp you don't see the moonlight any more; a small lantern far away leaves it alone.
        int middle = (_pane.Y + _pane.Height / 2) * _w + _pane.X + _pane.Width / 2;
        _moonLeft = Math.Clamp(1 - (1 - _left[middle]) * 2, 0.1, 1);
        _anyLamp = on.Count > 0;
    }

    private readonly Dictionary<string, bool> _isOn = new();

    /// <summary>For a scene with one lamp.</summary>
    public void Set(OutsideView outside, bool lampOn)
    {
        _anyLamp = _isOn[""] = lampOn;
        Look(outside);
    }

    /// <param name="now">At once, without fading: while you carry a lamp around.</param>
    public void Look(OutsideView outside, bool now = false)
    {
        bool night = outside.Time == SkyTime.Night, low = outside.Time is SkyTime.Dawn or SkyTime.Sunset;
        double dark = night ? NightDarkness : low ? 0.22 : outside.IsGray ? 0.12 : 0;
        if (Theme.IsDark) dark = Math.Max(dark, DarkModeDarkness);
        Color color = night ? Theme.IsDark ? Color.FromRgb(0x17, 0x12, 0x18) : Color.FromRgb(0x14, 0x12, 0x2A)
            : Theme.IsDark ? Color.FromRgb(0x20, 0x16, 0x14) : low ? Color.FromRgb(0x4A, 0x26, 0x38) : Color.FromRgb(0x16, 0x13, 0x2C);
        bool helps = _anyLamp && (night || low);         // by day there is enough light anyway
        bool same = _drawn && color == _goalColor;
        for (int i = 0; i < _goal.Length; i++)
        {
            float goal = (float)(dark * (helps ? _left[i] : _anyLamp ? 0.85 : 1));
            if (goal == _goal[i]) continue;
            _goal[i] = goal;
            same = false;
        }
        _goalColor = color;

        // Glows lie on top of each other: with more lamps each one is a bit weaker, so nothing turns white.
        int lit = 0;
        foreach (bool on in _isOn.Values) if (on) lit++;
        _glowNow = (night ? 1 : low ? 0.6 : outside.IsGray ? 0.35 : 0.2) * Math.Pow(Math.Max(1, lit), -0.4);
        foreach (var (id, glow) in _glowOf) Fade(glow, _isOn.TryGetValue(id, out bool burns) && burns ? _glowNow : 0, now);
        Fade(_moon, !night ? 0 : (_anyLamp ? _moonLeft : 1) * (outside.IsGray ? 0.45 : 1), now);
        if (same) return;

        if (now || !_drawn || !IsVisible)
        {
            _drawn = true;
            _frames.Stop();
            _goal.CopyTo(_dark, 0);
            _color = _goalColor;
            Draw();
            return;
        }
        _dark.CopyTo(_from, 0);
        _fromColor = _color;
        _start = _clock.Elapsed;
        _frames.Start();
    }

    private double _glowNow;

    /// <summary>A fire is never still: its glow is a bit weaker or stronger all the time.</summary>
    public void Flicker(string id, double strength)
    {
        if (_glowOf.TryGetValue(id, out Image? glow) && _isOn.TryGetValue(id, out bool on) && on) glow.BeginAnimation(OpacityProperty, Motion.To(_glowNow * strength, 0.22));
    }

    private static void Fade(UIElement part, double to, bool now)
    {
        if (now) { part.BeginAnimation(OpacityProperty, null); part.Opacity = to; }
        else if (Math.Abs(part.Opacity - to) > 0.001) part.BeginAnimation(OpacityProperty, Motion.To(to, FadeSeconds));
    }

    private void Step()
    {
        double t = Math.Min(1, (_clock.Elapsed - _start).TotalSeconds / FadeSeconds);
        float u = (float)(1 - Math.Pow(1 - t, 3));
        for (int i = 0; i < _dark.Length; i++) _dark[i] = _from[i] + (_goal[i] - _from[i]) * u;
        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * u);
        _color = Color.FromRgb(Mix(_fromColor.R, _goalColor.R), Mix(_fromColor.G, _goalColor.G), Mix(_fromColor.B, _goalColor.B));
        if (t >= 1) _frames.Stop();
        Draw();
    }

    private void Draw()
    {
        bool any = false;
        for (int i = 0; i < _dark.Length; i++)
        {
            float a = _dark[i] * _open[i];
            any |= a > 0;
            Ink(_wallPixels, i * 4, a);
        }
        // By day nothing is dark: then nothing has to be drawn, and no mask either.
        _walls.Visibility = _inFront.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        if (!any) return;
        for (int y = 0; y < _pane.Height; y++)
            for (int x = 0; x < _pane.Width; x++)
            {
                int i = (y + _pane.Y) * _w + x + _pane.X;
                Ink(_panePixels, (y * _pane.Width + x) * 4, _dark[i] * _glass[i]);
            }
        _wallPicture.WritePixels(new Int32Rect(0, 0, _w, _h), _wallPixels, _w * 4, 0);
        _panePicture.WritePixels(new Int32Rect(0, 0, _pane.Width, _pane.Height), _panePixels, _pane.Width * 4, 0);

        void Ink(byte[] pixels, int at, float alpha)
        {
            float u = alpha / 255f;
            pixels[at] = (byte)(_color.B * u + 0.5f);
            pixels[at + 1] = (byte)(_color.G * u + 0.5f);
            pixels[at + 2] = (byte)(_color.R * u + 0.5f);
            pixels[at + 3] = (byte)(alpha + 0.5f);
        }
    }
}
