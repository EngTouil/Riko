using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>What the tray menu shows and can do. The app fills it in.</summary>
public sealed class TrayActions
{
    public required string Mood { get; init; }
    /// <summary>"Focusing · 12 min left", or null when no session runs.</summary>
    public string? Focus { get; init; }
    public bool Paused { get; init; }
    public bool Sleeping { get; init; }
    public required Action Open { get; init; }
    public required Action<FocusPreset> StartFocus { get; init; }
    public required Action PauseOrResume { get; init; }
    public required Action StopFocus { get; init; }
    /// <summary>False when there was nothing to add.</summary>
    public required Func<string, bool> AddTask { get; init; }
    public required Action<bool> Sleep { get; init; }
    public required Action Quit { get; init; }
}

/// <summary>
/// The menu of Riko's icon near the clock, in the same style as the app: his mood, start focus, add a task.
/// It is a small window of its own, and closes as soon as you click anywhere else.
/// </summary>
public sealed class TrayMenu : Window
{
    private static TrayMenu? _open;
    private readonly PixelPoint _at;
    private bool _closing;

    public static void Open(TrayActions actions)
    {
        _open?.CloseOnce();
        _open = new TrayMenu(actions, DesktopSensors.CursorPosition());
        _open.Show();
        _open.Activate();
    }

    private TrayMenu(TrayActions actions, PixelPoint at)
    {
        _at = at;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;
        Opacity = 0;
        Content = Build(actions);
        Loaded += (_, _) => PlaceIt();
        Deactivated += (_, _) => CloseOnce();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) CloseOnce(); };
        Closed += (_, _) => { if (_open == this) _open = null; };
    }

    private void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;            // closing takes the focus away, and that would close it again
        base.OnClosing(e);
    }

    /// <summary>Above the cursor, always completely on the screen.</summary>
    private void PlaceIt()
    {
        nint self = new WindowInteropHelper(this).Handle;
        double scale = WindowTools.Dpi(self) / 96.0;
        int w = (int)(ActualWidth * scale), h = (int)(ActualHeight * scale);
        PixelRect work = DesktopSensors.WorkAreaAt(_at);
        int x = Math.Clamp(_at.X - w / 2, work.Left + 4, Math.Max(work.Left + 4, work.Right - w - 4));
        int y = _at.Y - h - 6 >= work.Top ? _at.Y - h - 6 : _at.Y + 12;
        WindowTools.Move(self, x, Math.Clamp(y, work.Top + 4, Math.Max(work.Top + 4, work.Bottom - h - 4)));
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.14)));
    }

    private FrameworkElement Build(TrayActions a)
    {
        var all = new StackPanel { Width = 268 };

        // How he feels. A click opens the window.
        var face = new Image { Source = SpriteAssets.Portrait(), Width = 32, Height = 40 };
        RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.NearestNeighbor);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Children = { Soft.Text(a.Mood, size: 15, bold: true), Soft.Text("Open Riko", "Muted", 12.5) } };
        all.Children.Add(Row(new StackPanel { Orientation = Orientation.Horizontal, Children = { face, words } }, () => { CloseOnce(); a.Open(); }));
        all.Children.Add(Line());

        if (a.Focus is null)
        {
            all.Children.Add(Heading("Focus together"));
            var pills = new Grid { Margin = new Thickness(10, 0, 10, 10) };
            foreach (FocusPreset preset in FocusPreset.All)
            {
                Button one = Soft.Button($"{preset.FocusMinutes} min", "SoftButton", () => { CloseOnce(); a.StartFocus(preset); });
                one.FontSize = 13;
                one.Margin = new Thickness(2, 0, 2, 0);
                Grid.SetColumn(one, pills.ColumnDefinitions.Count);
                pills.ColumnDefinitions.Add(new ColumnDefinition());
                pills.Children.Add(one);
            }
            all.Children.Add(pills);
        }
        else
        {
            all.Children.Add(Heading(a.Focus));
            Button pause = Soft.Button(a.Paused ? "Go on" : "Pause", "SoftButton", () => { CloseOnce(); a.PauseOrResume(); });
            var stop = new Button { Style = (Style)Application.Current.FindResource("SoftButton") };
            Hold.Attach(stop, "Hold to stop", () => { CloseOnce(); a.StopFocus(); });
            pause.FontSize = stop.FontSize = 13;
            pause.Margin = stop.Margin = new Thickness(2, 0, 2, 0);
            var two = new Grid { Margin = new Thickness(10, 0, 10, 10), ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() }, Children = { pause, stop } };
            Grid.SetColumn(stop, 1);
            all.Children.Add(two);
        }

        // A task without opening the window. The menu stays, so you can add another one.
        Border box = Soft.Input(out TextBox input, "Add a task and press Enter");
        box.Margin = new Thickness(12, 0, 12, 4);
        TextBlock added = Soft.Text("", "Accent", 12.5);
        added.Margin = new Thickness(16, 0, 12, 0);
        added.Visibility = Visibility.Collapsed;
        Activated += (_, _) => input.Focus();          // you can type at once
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || !a.AddTask(input.Text)) return;
            e.Handled = true;
            string text = input.Text.Trim();
            input.Clear();
            added.Text = "✓  " + (text.Length > 28 ? text[..27] + "…" : text);
            added.Visibility = Visibility.Visible;
            Motion.FadeIn(added, 5, 0.2);
        };
        all.Children.Add(box);
        all.Children.Add(added);
        all.Children.Add(Line());

        all.Children.Add(Row(Soft.Text(a.Sleeping ? "Wake up" : "Sleep for now", size: 13.5), () => { CloseOnce(); a.Sleep(!a.Sleeping); }));
        all.Children.Add(Row(Soft.Text("Quit", size: 13.5), () => { CloseOnce(); a.Quit(); }));

        var card = new Border { Child = all, Padding = new Thickness(5), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3) };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        return card;
    }

    private static TextBlock Heading(string text)
    {
        TextBlock title = Soft.Text(text, "Muted", 12.5);
        title.Margin = new Thickness(13, 2, 12, 6);
        return title;
    }

    private static Border Line()
    {
        var line = new Border { Height = 1, Margin = new Thickness(10, 6, 10, 8) };
        line.SetResourceReference(Border.BackgroundProperty, "Line");
        return line;
    }

    private static Border Row(UIElement content, Action click)
    {
        var row = new Border { Child = content, Padding = new Thickness(11, 7, 11, 7), CornerRadius = new CornerRadius(11), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "Soft");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; RikoSounds.Play(RikoSound.Click); click(); };
        return row;
    }
}
