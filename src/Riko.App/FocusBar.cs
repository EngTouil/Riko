using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Riko.App;

/// <summary>
/// "Let's focus!" turns into the progress of the session: the green button slides over, gets long, and empties
/// into a bar that fills while you work. At the end it turns back.
/// </summary>
internal sealed class FocusBar : Grid
{
    private const double High = 43;
    private static readonly Rect AsButton = new(484, 0, 300, High), AsBar = new(0, 0, 444, High);

    private readonly SoftShape _track = new() { Radius = High / 2 }, _fill = new() { Radius = High / 2 };
    private readonly TextBlock _words = Soft.Text("", size: 14, bold: true);
    private readonly DispatcherTimer _later = new();
    private Action? _next;
    private double _shown = -1;
    private bool _moving;

    public FocusBar()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        _track.SetResourceReference(SoftShape.FillProperty, "Soft");
        _fill.SetResourceReference(SoftShape.FillProperty, "Accent");
        _words.Width = AsBar.Width;
        _words.Margin = new Thickness(0, 0, 0, 3);
        _words.TextAlignment = TextAlignment.Center;
        _words.HorizontalAlignment = HorizontalAlignment.Left;
        _words.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(_track);
        Children.Add(_fill);
        Children.Add(_words);
        _later.Tick += (_, _) => { _later.Stop(); Action? next = _next; _next = null; next?.Invoke(); };
    }

    /// <param name="fromButton">You just pressed it. False: the session was already running.</param>
    public void Start(bool fromButton, double done)
    {
        Visibility = Visibility.Visible;
        _shown = done;
        if (!fromButton)
        {
            _moving = false;
            _track.Jump(AsBar);
            Settle(done, 0);
            return;
        }
        _moving = true;
        _fill.Clip = null;
        _track.Jump(AsButton);
        _fill.Jump(AsButton);
        _track.Glide(AsBar);
        _fill.Glide(AsBar);
        _words.BeginAnimation(OpacityProperty, null);
        _words.Opacity = 0;
        After(0.5, () =>
        {
            _moving = false;
            Settle(_shown, 0.7);
        });
    }

    /// <summary>0 to 1, and what to say on it.</summary>
    public void Show(double done, string words, bool paused)
    {
        _words.Text = words;
        _fill.Opacity = paused ? 0.5 : 1;
        if (Math.Abs(done - _shown) * AsBar.Width < 0.25) return;
        _shown = done;
        if (!_moving) _fill.Slide(Filled(done), 0.5);
    }

    /// <summary>Back to the button; then <paramref name="arrived"/>.</summary>
    public void Leave(Action arrived)
    {
        _moving = true;
        _fill.Clip = null;
        _fill.Opacity = 1;
        _words.BeginAnimation(OpacityProperty, Motion.To(0, 0.12));
        _track.Glide(AsButton);
        _fill.Glide(AsButton);
        After(0.48, () =>
        {
            _moving = false;
            Visibility = Visibility.Collapsed;
            arrived();
        });
    }

    private void Settle(double done, double seconds)
    {
        _fill.Clip = new System.Windows.Media.RectangleGeometry(AsBar, High / 2, High / 2);
        if (seconds > 0) _fill.Slide(Filled(done), seconds); else _fill.Jump(Filled(done));
        _words.BeginAnimation(OpacityProperty, Motion.To(1, seconds > 0 ? 0.3 : 0));
    }

    private static Rect Filled(double done) => new(-High, 0, High + AsBar.Width * Math.Clamp(done, 0, 1), High);      // starts outside, so its end is always round

    private void After(double seconds, Action next)
    {
        _later.Stop();
        _next = next;
        _later.Interval = TimeSpan.FromSeconds(seconds);
        _later.Start();
    }
}
