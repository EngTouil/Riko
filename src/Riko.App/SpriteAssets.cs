using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// Riko's sprites, built into Riko.exe. Each sheet is decoded once and its frames cut once, then
/// shared by desktop Riko, the friend and the app window (before, each of them decoded everything).
/// </summary>
public static class SpriteAssets
{
    private static SpriteManifest? _manifest;
    private static readonly Dictionary<string, BitmapSource> Sheets = new();
    private static readonly Dictionary<string, BitmapSource[]> FrameCache = new();

    public static SpriteManifest Manifest => _manifest ??= LoadManifest();

    /// <summary>The frames of one animation, decoded the first time they're needed.</summary>
    public static BitmapSource[] Frames(string animation)
    {
        if (FrameCache.TryGetValue(animation, out var cached)) return cached;
        AnimationInfo info = Manifest.Animations[animation];
        BitmapSource sheet = Sheet(info.Sheet);
        var frames = new BitmapSource[info.Frames];
        for (int i = 0; i < info.Frames; i++)
        {
            var frame = new CroppedBitmap(sheet, new Int32Rect(
                i % info.Columns * info.FrameWidth, info.SheetY + i / info.Columns * info.FrameHeight, info.FrameWidth, info.FrameHeight));
            frame.Freeze();
            frames[i] = frame;
        }
        FrameCache[animation] = frames;
        return frames;
    }

    private static BitmapSource Sheet(string fileName)
    {
        if (!Sheets.TryGetValue(fileName, out var sheet))
        {
            sheet = LoadSheet(fileName);
            Sheets[fileName] = sheet;
        }
        return sheet;
    }

    /// <summary>A picture for the app window (assets/ui).</summary>
    public static BitmapSource Picture(string fileName) => Sheet(fileName);

    private static BitmapSource LoadSheet(string fileName)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/Assets/{fileName}");
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>
    /// After startup, decodes the remaining animations one at a time whenever the app is idle,
    /// so the first dance or flight doesn't pause to load its pictures.
    /// </summary>
    /// <param name="wanted">Which animations: the friend's and the night ones only load when they're needed.</param>
    public static void WarmUpWhenIdle(Predicate<string> wanted)
    {
        var names = new Queue<string>();
        foreach (string name in Manifest.Animations.Keys)
            if (wanted(name)) names.Enqueue(name);
        void Next()
        {
            if (names.Count == 0) return;
            Frames(names.Dequeue());
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)Next);
        }
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)Next);
    }

    /// <summary>A still picture for the app's pages.</summary>
    public static BitmapSource Portrait(string animation = "portrait") => Frames(animation)[0];

    private static SpriteManifest LoadManifest()
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/birds.json"))
                   ?? throw new InvalidOperationException("birds.json is missing from the app resources.");
        using var stream = info.Stream;
        return SpriteManifest.Load(stream);
    }
}
