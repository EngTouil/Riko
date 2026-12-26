using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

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

    /// <summary>
    /// The same for a whole page: it is drawn once into a picture and only that picture fades, so a page full of
    /// things is as light as an empty one.
    /// </summary>
    public static void FadeInPage(UIElement page, double fromY, double seconds)
    {
        var picture = new BitmapCache(VisualTreeHelper.GetDpi(page).DpiScaleX) { SnapsToDevicePixels = true };
        page.CacheMode = picture;
        page.BeginAnimation(UIElement.OpacityProperty, null);
        FadeIn(page, fromY, seconds);
        var end = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(seconds + 0.05) };
        end.Tick += (_, _) => { end.Stop(); if (page.CacheMode == picture) page.CacheMode = null; };
        end.Start();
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
/// A pill that glides behind the checked tab. Put the pill (a Border) and the panel of RadioButtons in the same
/// Grid cell, pill first. The Border only gives its color and corners: a <see cref="SoftShape"/> does the moving.
/// </summary>
public static class SlidingTabs
{
    public static void Attach(Border pill, Panel tabs)
    {
        var shape = new SoftShape { Radius = pill.CornerRadius.TopLeft };
        shape.SetBinding(SoftShape.FillProperty, new System.Windows.Data.Binding(nameof(Border.Background)) { Source = pill });
        var cell = (Panel)pill.Parent;
        cell.Children.Insert(cell.Children.IndexOf(pill), shape);
        pill.Visibility = Visibility.Collapsed;
        var buttons = tabs.Children.OfType<RadioButton>().ToList();
        Rect goal = Rect.Empty;

        void Slide(bool animate)
        {
            RadioButton? on = buttons.FirstOrDefault(b => b.IsChecked == true);
            shape.Visibility = on is null ? Visibility.Hidden : Visibility.Visible;
            if (on is null || on.ActualWidth <= 0) return;
            var place = new Rect(VisualTreeHelper.GetOffset(on).X, 0, on.ActualWidth, tabs.ActualHeight);
            if (place == goal) return;                 // there, or on its way
            bool first = goal.IsEmpty;
            goal = place;
            if (animate && !first && tabs.IsVisible) shape.Glide(place);
            else shape.Jump(place);
        }

        foreach (RadioButton b in buttons)
        {
            b.Checked += (_, _) => Slide(animate: true);
            b.Unchecked += (_, _) => Slide(animate: true);      // none chosen (the shop is open): the pill hides
            b.SizeChanged += (_, _) => Slide(animate: false);
        }
        tabs.Loaded += (_, _) => Slide(animate: false);
    }
}

/// <summary>
/// Smooth mouse-wheel scrolling, elastic at the ends. The list jumps to its new place once per turn of the wheel, and
/// a shift hides the jump and melts away. One spring keeps moving for as long as you scroll: a new turn only pushes it
/// further, it never starts again, so there is no jerk between two turns. The list is kept as one ready picture,
/// so moving it costs the same for 3 tasks or 50. Use in XAML: local:SmoothScroll.IsEnabled="True" on a ScrollViewer.
/// </summary>
public static class SmoothScroll
{
    private const double PixelsPerNotch = 110;   // one wheel notch (Delta 120)
    private const double Strength = 14;          // higher = arrives faster
    private const double MostStretch = 20;
    private const double Tired = 0.2;            // seconds: how slowly a pull at the end gets weaker
    private const double Arrived = 3;            // pixels: closer than this, the list is at its end
    private const double BiggestPicture = 8000;  // pixels: a longer list is drawn the normal way

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScroll), new PropertyMetadata(false, OnChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScrollViewer, Move> Moves = new();

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer || !(bool)e.NewValue || Moves.TryGetValue(viewer, out _)) return;
        var move = new Move(viewer);
        Moves.Add(viewer, move);
        viewer.PreviewMouseWheel += (_, wheel) => { wheel.Handled = true; move.Turn(wheel.Delta); };
        viewer.ScrollChanged += (_, _) => move.KeepPicture();
        viewer.Loaded += (_, _) => move.KeepPicture();
    }

    /// <summary>The list goes somewhere by itself now (to the top, or a task is dragged): no movement left over.</summary>
    public static void Stop(ScrollViewer viewer)
    {
        if (Moves.TryGetValue(viewer, out Move? move)) move.Stop();
    }

    private sealed class Move
    {
        private readonly ScrollViewer _viewer;
        private readonly TranslateTransform _list = new(), _thumb = new();
        private double _at, _speed;              // how far the list still is from its place
        private double _pull;                    // the elastic end: how hard you pull, in pixels of wheel
        private double _thumbShare;
        private bool _running;
        private TimeSpan _last;

        public Move(ScrollViewer viewer) => _viewer = viewer;

        public void Turn(int delta)
        {
            if (_viewer.Content is not UIElement list || _viewer.ScrollableHeight <= 0) return;       // everything fits: nothing moves
            if (list.RenderTransform != _list) list.RenderTransform = _list;
            double place = _viewer.VerticalOffset, wanted = place - delta / 120.0 * PixelsPerNotch;
            double target = Math.Clamp(wanted, 0, _viewer.ScrollableHeight), beyond = wanted - target;
            // The turn that brings you to the end only brings you there: one movement. It stretches when you were at the
            // end already and still pull, a little more with every turn.
            bool atEnd = target == place && (_pull != 0 || Math.Abs(_at) < Arrived);
            if (beyond == 0 || _pull * beyond < 0) _pull = 0;
            if (atEnd) _pull += beyond;
            _at += target - place;                                  // so nothing jumps
            if (target != place)
            {
                _viewer.ScrollToVerticalOffset(target);
                _viewer.UpdateLayout();                             // the jump and the shift in the same picture
            }
            _thumbShare = 0;
            if (_viewer.ScrollableHeight > 0 && _viewer.Template?.FindName("PART_VerticalScrollBar", _viewer) is ScrollBar { Track: { Thumb: { } thumb } track })
            {
                if (thumb.RenderTransform != _thumb) thumb.RenderTransform = _thumb;
                _thumbShare = -(track.ActualHeight - thumb.ActualHeight) / _viewer.ScrollableHeight;
            }
            Show();
            if (_running) return;
            _running = true;
            _last = TimeSpan.Zero;
            CompositionTarget.Rendering += Frame;
        }

        /// <summary>Once per picture on the screen.</summary>
        private void Frame(object? sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == _last) return;                               // called twice for one picture
            // After a hiccup it goes on softly instead of jumping ahead.
            double time = _last == TimeSpan.Zero ? 1 / 120.0 : Math.Clamp((now - _last).TotalSeconds, 0, 1 / 25.0);
            _last = now;
            const int Steps = 8;
            for (int i = 0; i < Steps; i++)
            {
                double step = time / Steps, goal = -Math.Sign(_pull) * MostStretch * (1 - Math.Exp(-Math.Abs(_pull) / 260));
                _pull = Math.Sign(_pull) * Math.Max(0, Math.Abs(_pull) * (1 - step / Tired) - 250 * step);                          // it gives way at once, softly: no standing still
                _speed += (-Strength * Strength * (_at - goal) - 2 * Strength * _speed) * step;
                _at += _speed * step;
            }
            if (Math.Abs(_pull) < 2 && Math.Abs(_at) < 0.2 && Math.Abs(_speed) < 4) Stop();
            else Show();
        }

        private void Show()
        {
            _list.Y = _at;
            _thumb.Y = _at * _thumbShare;
        }

        public void Stop()
        {
            _at = _speed = _pull = 0;
            Show();
            if (!_running) return;
            _running = false;
            CompositionTarget.Rendering -= Frame;
        }

        /// <summary>The list as one picture. Drawn before you scroll, so the first turn of the wheel is as light as the rest.</summary>
        public void KeepPicture()
        {
            if (_viewer.Content is not FrameworkElement list || !_viewer.IsLoaded) return;
            double scale = VisualTreeHelper.GetDpi(_viewer).DpiScaleX;
            bool fits = _viewer.ScrollableHeight > 0 && list.ActualHeight * scale < BiggestPicture;
            if (!fits) { if (list.CacheMode is not null) list.CacheMode = null; }
            else if (list.CacheMode is not BitmapCache old || old.RenderAtScale != scale) list.CacheMode = new BitmapCache(scale) { SnapsToDevicePixels = true };
        }
    }
}
