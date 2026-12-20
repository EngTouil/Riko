using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Riko.App;

/// <summary>Small animation helpers that make the main window feel smooth.</summary>
public static class Motion
{
    public static readonly IEasingFunction EaseOut = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });
    public static readonly IEasingFunction Springy = Freeze(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 });

    private static IEasingFunction Freeze(EasingFunctionBase ease)
    {
        ease.Freeze();
        return ease;
    }

    public static DoubleAnimation To(double to, double seconds, IEasingFunction? ease = null) =>
        new(to, TimeSpan.FromSeconds(seconds)) { EasingFunction = ease ?? EaseOut };

    /// <summary>Fades an element in while it slides up a little (page switches, new rows).</summary>
    public static void FadeIn(UIElement element, double fromY = 12, double seconds = 0.3)
    {
        // FillBehavior.Stop: when done, the element goes back to its own values, so later code
        // (a dimmed done task, a dragged row) can still change its opacity.
        var move = EnsureTranslate(element);
        double target = element.Opacity;
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, target, TimeSpan.FromSeconds(seconds * 0.8)) { EasingFunction = EaseOut, FillBehavior = FillBehavior.Stop });
        move.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(fromY, 0, TimeSpan.FromSeconds(seconds)) { EasingFunction = EaseOut, FillBehavior = FillBehavior.Stop });
    }

    /// <summary>Fades an element out, then calls <paramref name="done"/>.</summary>
    public static void FadeOut(UIElement element, double seconds, Action done)
    {
        var fade = To(0, seconds);
        fade.Completed += (_, _) => done();
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    /// <summary>Smoothly changes a width (mood bars, progress bar).</summary>
    public static void AnimateWidth(FrameworkElement element, double width, bool animate = true)
    {
        width = Math.Max(0, width);
        if (!animate || double.IsNaN(element.Width))
        {
            element.BeginAnimation(FrameworkElement.WidthProperty, null);
            element.Width = width;
            return;
        }
        element.BeginAnimation(FrameworkElement.WidthProperty, To(width, 0.6));
    }

    private static TranslateTransform EnsureTranslate(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform t && !t.IsFrozen) return t;
        var fresh = new TranslateTransform();
        element.RenderTransform = fresh;
        return fresh;
    }
}

/// <summary>
/// A pill that slides behind the checked tab. Put the pill (a Border, left-aligned) and the
/// panel of RadioButtons in the same Grid cell, pill first.
/// </summary>
public static class SlidingTabs
{
    public static void Attach(FrameworkElement pill, Panel tabs)
    {
        var move = new TranslateTransform();
        pill.RenderTransform = move;
        pill.HorizontalAlignment = HorizontalAlignment.Left;
        var buttons = tabs.Children.OfType<RadioButton>().ToList();

        void Slide(bool animate)
        {
            RadioButton? on = buttons.FirstOrDefault(b => b.IsChecked == true);
            if (on is null || on.ActualWidth <= 0)
            {
                pill.Visibility = on is null ? Visibility.Hidden : pill.Visibility;
                return;
            }
            pill.Visibility = Visibility.Visible;
            double x = on.TranslatePoint(new Point(0, 0), tabs).X;
            if (animate && !double.IsNaN(pill.Width))   // can't animate from "no width yet"
            {
                move.BeginAnimation(TranslateTransform.XProperty, Motion.To(x, 0.35, Motion.Springy));
                pill.BeginAnimation(FrameworkElement.WidthProperty, Motion.To(on.ActualWidth, 0.35, Motion.Springy));
            }
            else
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                pill.BeginAnimation(FrameworkElement.WidthProperty, null);
                move.X = x;
                pill.Width = on.ActualWidth;
            }
        }

        foreach (RadioButton b in buttons)
        {
            b.Checked += (_, _) => Slide(animate: true);
            b.SizeChanged += (_, _) => Slide(animate: false);   // bold text makes the tab a bit wider
        }
        tabs.Loaded += (_, _) => Slide(animate: false);
    }
}

/// <summary>
/// Smooth mouse-wheel scrolling: the page glides to where the wheel sends it instead of jumping.
/// Use in XAML: local:SmoothScroll.IsEnabled="True" on a ScrollViewer.
/// </summary>
public static class SmoothScroll
{
    private const double PixelsPerNotch = 110;   // one wheel notch (Delta 120)
    private const double Speed = 14;             // higher = catches up faster

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScroll), new PropertyMetadata(false, OnChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private sealed class State
    {
        public double Target;
        public bool Running;
        public TimeSpan Last;
        public EventHandler? Tick;
    }

    private static readonly Dictionary<ScrollViewer, State> States = new();

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer) return;
        viewer.PreviewMouseWheel -= OnWheel;
        if ((bool)e.NewValue) viewer.PreviewMouseWheel += OnWheel;
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var viewer = (ScrollViewer)sender;
        if (viewer.ScrollableHeight <= 0) return;
        e.Handled = true;

        if (!States.TryGetValue(viewer, out State? state))
        {
            state = new State();
            States[viewer] = state;
            viewer.Unloaded += (_, _) => Stop(viewer);
        }
        if (!state.Running) state.Target = viewer.VerticalOffset;   // the thumb may have been dragged
        state.Target = Math.Clamp(state.Target - e.Delta / 120.0 * PixelsPerNotch, 0, viewer.ScrollableHeight);
        if (state.Running) return;

        state.Running = true;
        state.Last = TimeSpan.Zero;
        state.Tick = (_, args) =>
        {
            TimeSpan now = ((RenderingEventArgs)args).RenderingTime;
            double dt = state.Last == TimeSpan.Zero ? 1 / 60.0 : Math.Min((now - state.Last).TotalSeconds, 0.05);
            if (dt <= 0) return;   // Rendering can fire twice for one frame
            state.Last = now;

            double current = viewer.VerticalOffset;
            double next = current + (state.Target - current) * Math.Min(1, dt * Speed);
            if (Math.Abs(state.Target - next) < 0.5)
            {
                next = state.Target;
                Stop(viewer);
            }
            viewer.ScrollToVerticalOffset(next);
        };
        CompositionTarget.Rendering += state.Tick;
    }

    private static void Stop(ScrollViewer viewer)
    {
        if (!States.TryGetValue(viewer, out State? state) || !state.Running) return;
        CompositionTarget.Rendering -= state.Tick;
        state.Running = false;
    }
}
