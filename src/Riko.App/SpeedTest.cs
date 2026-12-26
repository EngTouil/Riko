using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Measures how smooth the window is on this PC (speed-test.bat). It opens the real window with made-up tasks and plants,
/// plays through it by itself and writes the numbers into a text file. It reads and saves nothing of yours.
/// </summary>
internal static class SpeedTest
{
    private sealed record Part(string Name, double Fps, double Usual, double Worst, int Late, int Frames, double Own, double Block);

    public static async Task Run(string file)
    {
        var report = new StringBuilder();
        void Line(string text = "") => report.AppendLine(text);
        int rate = SmoothWindow.ScreenRate();
        Line("RIKO SPEED TEST");
        Line($"{DateTime.Now:d MMM yyyy HH:mm}  ·  Windows {Environment.OSVersion.Version}  ·  {Environment.ProcessorCount} processor threads");
        Line($"Drawing level: {RenderCapability.Tier >> 16} (2 = the graphics card draws)  ·  screen: {rate} pictures a second");
        Line();
        try
        {
            foreach (WindowKind kind in new[] { WindowKind.Smooth })
            {
                var (parts, note) = await Play(kind, rate);
                Line(kind switch
                {
                    WindowKind.Copied => "OLD WINDOW (every picture is copied back to memory)",
                    _ => "NEW WINDOW (the graphics card shows it directly)",
                });
                Line(note);
                Line($"{"",-34}{"pictures/s",12}{"usual ms",12}{"worst ms",12}{"late",10}{"own work",12}{"longest ms",12}");
                foreach (Part p in parts) Line($"{p.Name,-34}{p.Fps,12:0}{p.Usual,12:0.0}{p.Worst,12:0.0}{$"{p.Late}/{p.Frames}",10}{$"{p.Own:0.0}%",12}{p.Block,12:0.0}");
                Line();
            }
            Line("own work = how much of the time Riko's own code was busy. longest = its longest single piece of work.");
            Line("late = pictures that came more than half a picture too late. Fewer is smoother.");
        }
        catch (Exception problem) { Line("PROBLEM: " + problem); }
        File.WriteAllText(file, report.ToString());
    }

    private static async Task<(List<Part>, string)> Play(WindowKind kind, int rate)
    {
        // Something pink behind it: if the corner shows pink, it is really see-through.
        var behind = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Brushes.Magenta, Width = 960, Height = 690, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        behind.Show();
        MainWindow window = Sample(kind);
        window.ShowInTaskbar = false;
        window.Topmost = true;
        var parts = new List<Part>();
        var opening = Stopwatch.StartNew();
        parts.Add(await Measure("Opening the window", rate, async () => { window.Open(); await Task.Delay(900); }));
        PixelPoint corner = window.PointToScreen(new Point(2, 2)) is var c ? new PixelPoint((int)c.X, (int)c.Y) : default;
        int pixel = SmoothWindow.PixelAt(corner.X, corner.Y);
        string note = $"see-through corner: {(pixel == 0xFF00FF ? "yes" : $"NO ({pixel:X6})")}  ·  scale {VisualTreeHelper.GetDpi(window).DpiScaleX * 100:0}%";

        await Task.Delay(1500);                    // like a person: look first, then click
        MainPage[] round = { MainPage.Focus, MainPage.Todo, MainPage.Flock, MainPage.Games, MainPage.Settings };
        parts.Add(await Measure("Opening each page, first time", rate, async () => { foreach (MainPage page in round) { window.Open(page); await Task.Delay(750); } }));
        parts.Add(await Measure("Changing pages again", rate, async () => { for (int i = 0; i < 2; i++) foreach (MainPage page in round) { window.Open(page); await Task.Delay(650); } }));
        window.Open(MainPage.Todo);                // the longest list
        await Task.Delay(900);
        ScrollViewer list = Inside<ScrollViewer>(window).First(v => v.IsVisible && v.ActualHeight > 200);
        async Task Wheel(int delta, int times) { for (int i = 0; i < times; i++) { list.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent }); await Task.Delay(70); } await Task.Delay(500); }
        parts.Add(await Measure("Scrolling a list", rate, async () => { await Wheel(-120, 5); await Wheel(120, 5); await Wheel(-120, 5); await Wheel(120, 5); }));
        parts.Add(await Measure("Pulling the list past its end", rate, async () => { for (int i = 0; i < 4; i++) await Wheel(120, 4); }));
        window.Open(MainPage.Settings);
        await Task.Delay(900);
        CheckBox box = Inside<CheckBox>(window).First(b => b.IsVisible && b.ActualWidth > 200);
        parts.Add(await Measure("Switches", rate, async () => { for (int i = 0; i < 8; i++) { box.IsChecked = box.IsChecked != true; await Task.Delay(480); } }));
        window.Open(MainPage.Home);
        await Task.Delay(1200);
        parts.Add(await Measure("Riko's room, just watching", rate, () => Task.Delay(3000)));
        window.Open(MainPage.Focus);
        await Task.Delay(1200);
        parts.Add(await Measure("Focus page, just watching", rate, () => Task.Delay(3000)));
        window.Open(MainPage.Flock);
        await Task.Delay(1200);
        parts.Add(await Measure("Flock page, just watching", rate, () => Task.Delay(3000)));
        Theme.Apply(dark: false);                  // no darkness to draw
        window.Open(MainPage.Home);
        await Task.Delay(1800);
        parts.Add(await Measure("Riko's room, light mode", rate, () => Task.Delay(3000)));
        Theme.Apply(dark: true);
        await Task.Delay(1200);
        // With a dancing bird on the desktop.
        Window bird = Bird();
        window.Open(MainPage.Todo);
        await Task.Delay(1000);
        list = Inside<ScrollViewer>(window).First(v => v.IsVisible && v.ActualHeight > 200);
        parts.Add(await Measure("Scrolling, bird dances", rate, async () => { await Wheel(-120, 5); await Wheel(120, 5); await Wheel(-120, 5); await Wheel(120, 5); }));
        parts.Add(await Measure("Changing pages, bird dances", rate, async () => { foreach (MainPage page in round) { window.Open(page); await Task.Delay(650); } }));
        bird.Close();
        window.AllowClose = true;
        window.Close();
        behind.Close();
        await Task.Delay(300);
        return (parts, note);
    }

    private static async Task<Part> Measure(string name, int rate, Func<Task> what)
    {
        var gaps = new List<double>();
        var clock = Stopwatch.StartNew();
        TimeSpan last = TimeSpan.Zero, shown = TimeSpan.Zero;
        void Frame(object? _, EventArgs e)
        {
            TimeSpan frame = ((RenderingEventArgs)e).RenderingTime;
            if (frame == last) return;             // called twice for one picture
            last = frame;
            TimeSpan now = clock.Elapsed;
            if (shown > TimeSpan.Zero) gaps.Add((now - shown).TotalMilliseconds);
            shown = now;
        }
        // Everything the app does goes through its queue: time each piece.
        double busy = 0, longest = 0;
        var started = new Stack<long>();
        void Begin(object? _, DispatcherHookEventArgs e) => started.Push(Stopwatch.GetTimestamp());
        void End(object? _, DispatcherHookEventArgs e)
        {
            if (started.Count == 0) return;
            double ms = Stopwatch.GetElapsedTime(started.Pop()).TotalMilliseconds;
            if (started.Count > 0) return;         // inside another piece
            busy += ms;
            longest = Math.Max(longest, ms);
        }
        DispatcherHooks queue = Dispatcher.CurrentDispatcher.Hooks;
        queue.OperationStarted += Begin;
        queue.OperationCompleted += End;
        CompositionTarget.Rendering += Frame;
        try { await what(); }
        finally
        {
            CompositionTarget.Rendering -= Frame;
            queue.OperationStarted -= Begin;
            queue.OperationCompleted -= End;
        }
        double own = 100 * busy / clock.Elapsed.TotalMilliseconds;
        if (gaps.Count == 0) return new Part(name, 0, 0, 0, 0, 0, own, longest);
        double[] sorted = gaps.Order().ToArray();
        double wanted = 1000.0 / Math.Clamp(rate, 30, 60);
        return new Part(name, 1000 * gaps.Count / gaps.Sum(), sorted[sorted.Length / 2], sorted[^1], gaps.Count(g => g > wanted * 1.5), gaps.Count, own, longest);
    }

    /// <summary>A stand-in for Riko on the desktop: the same kind of window, dancing.</summary>
    private static Window Bird()
    {
        var picture = new Image { Width = 96, Height = 84 };
        var bird = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ShowActivated = false, Topmost = true,
            Width = 96, Height = 84, Left = 40, Top = 40, Content = picture,
        };
        var player = new SpritePlayer(picture, SpriteAssets.Manifest, SpriteAssets.Frames);
        bird.Closed += (_, _) => player.Pause();
        bird.Show();
        player.Play("dance_fast");
        return bird;
    }

    private static MainWindow Sample(WindowKind kind)
    {
        DateTime now = DateTime.Now;
        var rng = new Random(7);
        var todo = new TodoList();
        for (int i = 1; i <= 14; i++) todo.Add($"A made-up task, number {i}");
        var friend = new FlockData().Ensure(rng, now);
        var mood = new RikoMood { FirstMet = now.AddDays(-9), Bond = 80 };
        MainWindow.Kind = kind;
        var window = new MainWindow(new FocusSession(), todo, () => { }, mood, new HomeData(), () => { }, new GardenData(), () => { }, () => null, friend, _ => { }, new GamesData(), () => { }, new WalletData(), () => { });
        var settings = new RikoSettings { FirstRunDone = true, Sounds = false };
        settings.Normalize();
        window.LoadSettings(settings);
        return window;
    }

    private static IEnumerable<T> Inside<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (T deeper in Inside<T>(child)) yield return deeper;
        }
    }
}
