using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// A rounded shape that can move and stretch. Only its picture changes: no layout, no whole-pixel steps, and Windows
/// draws every frame by itself, even while the app is busy opening a page. That is what makes it smooth.
/// </summary>
public class SoftShape : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(SoftShape), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    protected RectangleGeometry Shape { get; } = new(new Rect(0, 0, 0, 0));

    public SoftShape() => IsHitTestVisible = false;

    public double Radius { get => Shape.RadiusX; set => Shape.RadiusX = Shape.RadiusY = value; }

    /// <summary>Where it is right now, also on its way.</summary>
    public Rect Now => Shape.Rect;

    protected override void OnRender(DrawingContext drawing) => drawing.DrawGeometry(Fill, null, Shape);

    public void Jump(Rect to)
    {
        Shape.BeginAnimation(RectangleGeometry.RectProperty, null);
        Shape.Rect = to;
    }

    public void Play(AnimationTimeline animation) => Shape.BeginAnimation(RectangleGeometry.RectProperty, animation);

    public void Slide(Rect to, double seconds) => Play(new RectAnimation(to, TimeSpan.FromSeconds(seconds)) { EasingFunction = Motion.EaseOut });

    /// <summary>
    /// Glides like something soft: the front edge runs ahead, the back edge follows and settles with a tiny bounce.
    /// Both start slowly, so there is no jerk. <paramref name="squash"/>: how much flatter it gets on the way.
    /// </summary>
    public void Glide(Rect to, double squash = 0, double seconds = 0.6)
    {
        Rect from = Now;
        bool toTheRight = to.X + to.Width / 2 > from.X + from.Width / 2;
        var frames = new RectAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds) };
        const int steps = 48;
        for (int i = 1; i <= steps; i++)
        {
            double t = seconds * i / steps;
            double front = i == steps ? 1 : Spring(t, 25, 1), back = i == steps ? 1 : Spring(t, 16.5, 0.82);
            double left = from.Left + (to.Left - from.Left) * (toTheRight ? back : front);
            double right = from.Right + (to.Right - from.Right) * (toTheRight ? front : back);
            double flat = squash * 4 * Math.Max(0, front - back);
            double height = Math.Max(2, from.Height + (to.Height - from.Height) * front - flat);
            double middle = from.Y + from.Height / 2 + (to.Y + to.Height / 2 - from.Y - from.Height / 2) * front;
            frames.KeyFrames.Add(new LinearRectKeyFrame(new Rect(left, middle - height / 2, Math.Max(2, right - left), height), KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t))));
        }
        Play(frames);
    }

    /// <summary>A real spring from 0 to 1: speed at the start is 0.</summary>
    private static double Spring(double t, double speed, double damping)
    {
        if (damping >= 1) return 1 - (1 + speed * t) * Math.Exp(-speed * t);
        double wave = speed * Math.Sqrt(1 - damping * damping);
        return 1 - Math.Exp(-damping * speed * t) * (Math.Cos(wave * t) + damping * speed / wave * Math.Sin(wave * t));
    }
}

/// <summary>The knob of a switch: it stretches while you press it, and glides over like a drop.</summary>
public sealed class SwitchKnob : SoftShape
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(SwitchKnob), new PropertyMetadata(false, (d, _) => ((SwitchKnob)d).Move()));
    public static readonly DependencyProperty IsDownProperty = DependencyProperty.Register(nameof(IsDown), typeof(bool), typeof(SwitchKnob), new PropertyMetadata(false, (d, _) => ((SwitchKnob)d).Move()));

    private static readonly Brush Shadow = Freeze(new SolidColorBrush(Color.FromArgb(0x24, 0, 0, 0)));

    private const double Size = 20, Grows = 6;
    private bool _waiting, _shownOn;

    public bool IsOn { get => (bool)GetValue(IsOnProperty); set => SetValue(IsOnProperty, value); }
    public bool IsDown { get => (bool)GetValue(IsDownProperty); set => SetValue(IsDownProperty, value); }

    public SwitchKnob()
    {
        Radius = Size / 2;
        Jump(Place());
    }

    private static Brush Freeze(Brush brush) { brush.Freeze(); return brush; }

    private Rect Place()
    {
        double width = Size + (IsDown ? Grows : 0);
        return new Rect(IsOn ? 41 - width : 3, 3, width, Size);        // on: it grows away from the edge
    }

    protected override void OnRender(DrawingContext drawing)
    {
        drawing.PushTransform(new TranslateTransform(0, 1));
        drawing.DrawGeometry(Shadow, null, Shape);
        drawing.Pop();
        base.OnRender(drawing);
    }

    private void Move()
    {
        if (!IsLoaded || !IsVisible)
        {
            _shownOn = IsOn;
            Jump(Place());
            return;
        }
        // One click changes two things (pressed, and on or off): wait for both, then move once.
        if (_waiting) return;
        _waiting = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, () =>
        {
            _waiting = false;
            bool over = _shownOn != IsOn;
            _shownOn = IsOn;
            if (over) Glide(Place(), squash: 3.5, seconds: 0.5);
            else Glide(Place(), seconds: 0.35);
        });
    }
}

/// <summary>
/// Hold to do something you can't take back: the button fills up, and when it is full it happens.
/// Letting go before that empties it again.
/// </summary>
public static class Hold
{
    private const double Seconds = 0.9;

    /// <summary>A button. A short click only tells you to hold it.</summary>
    public static void Attach(Button button, string label, Action done)
    {
        button.Content = label;
        SoftShape? fill = null;
        Action? release = null;
        var pressed = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, typeof(Button));
        pressed.AddValueChanged(button, (_, _) =>
        {
            button.ApplyTemplate();
            fill ??= button.Template.FindName("HoldFill", button) as SoftShape;
            if (fill is null) return;
            if (button.IsPressed) release = Start(fill, 20, done);
            else { release?.Invoke(); release = null; }
        });
    }

    /// <summary>Starts filling. Call what it returns when you let go.</summary>
    public static Action Start(SoftShape fill, double radius, Action done)
    {
        double w = fill.ActualWidth, h = fill.ActualHeight;
        fill.Clip = new RectangleGeometry(new Rect(0, 0, w, h), radius, radius);
        bool over = false;
        if (w <= 0 || h <= 0) return () => { };
        fill.Radius = radius;
        Rect Filled(double width) => new(-h, 0, h + width, h);        // starts outside, so its front is always round
        double from = Math.Clamp(fill.Now.Right, 0, w);
        var grow = new RectAnimation(Filled(from), Filled(w), TimeSpan.FromSeconds(Seconds * (1 - from / w)));
        grow.Completed += (_, _) =>
        {
            if (over) return;
            over = true;
            RikoSounds.Play(RikoSound.Sparkle);
            fill.Jump(Filled(0));
            done();
        };
        fill.Play(grow);
        return () =>
        {
            if (over) return;
            over = true;
            fill.Slide(Filled(0), 0.25);
        };
    }
}
