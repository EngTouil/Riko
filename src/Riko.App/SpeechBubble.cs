using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// A small speech bubble above a bird. Fades in, stays a few seconds, fades out; a click closes it.
/// Never takes focus from what you're doing.
/// </summary>
public sealed class SpeechBubble : Window
{
    private readonly Border _box;
    private readonly PixelPoint _tip;          // where the bubble's tail points (just above the bird's head)
    private IntPtr _hwnd;
    private bool _closing;

    /// <param name="tip">Screen point (physical pixels) the tail points at.</param>
    /// <param name="seconds">How long the bubble stays.</param>
    public SpeechBubble(string text, PixelPoint tip, double seconds, bool small = false)
    {
        _tip = tip;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        var ink = (Brush)Application.Current.FindResource("Ink");
        var cream = (Brush)Application.Current.FindResource("Cream");

        var label = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = small ? 140 : 250,
            FontSize = small ? 12.5 : 13.5,
            Foreground = ink,
            TextAlignment = TextAlignment.Center,
        };
        _box = new Border
        {
            Background = cream,
            BorderBrush = ink,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(10),
            Padding = small ? new Thickness(10, 5, 10, 6) : new Thickness(13, 8, 13, 9),
            Child = label,
        };
        // The little tail under the bubble, pointing down at the bird.
        var tail = new Path
        {
            Data = Geometry.Parse("M0,0 L7,9 L14,0"),
            Fill = cream,
            Stroke = ink,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, -2, 0, 0),
        };
        var stack = new StackPanel { Margin = new Thickness(6) };
        stack.Children.Add(_box);
        stack.Children.Add(tail);
        stack.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 8, ShadowDepth = 2, Direction = 270, Opacity = 0.18, Color = Colors.Black,
        };
        Content = stack;
        Opacity = 0;
        Cursor = System.Windows.Input.Cursors.Hand;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            WindowTools.MakeQuietOverlay(_hwnd);
        };
        ContentRendered += (_, _) => Place();
        MouseLeftButtonUp += (_, _) => FadeAway();

        var stay = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        stay.Tick += (_, _) => { stay.Stop(); FadeAway(); };
        Loaded += (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.25)));
            stay.Start();
        };
    }

    /// <summary>Centers the bubble over the bird, inside the screen.</summary>
    private void Place()
    {
        if (_hwnd == IntPtr.Zero) return;
        double dipsPerPixel = 96.0 / WindowTools.Dpi(_hwnd);
        int w = (int)Math.Ceiling(ActualWidth / dipsPerPixel);
        int h = (int)Math.Ceiling(ActualHeight / dipsPerPixel);
        PixelRect work = DesktopSensors.WorkArea();
        int x = Math.Clamp(_tip.X - w / 2, work.Left + 4, Math.Max(work.Left + 4, work.Right - w - 4));
        int y = Math.Max(work.Top + 4, _tip.Y - h);
        WindowTools.Place(_hwnd, x, y, w, h);
    }

    public void FadeAway()
    {
        if (_closing) return;
        _closing = true;
        var fade = new DoubleAnimation(0, TimeSpan.FromSeconds(0.3));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }
}
