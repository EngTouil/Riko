using System;
using System.Windows;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>Riko's sprites, built into Riko.exe. Shared by the desktop bird and the main window.</summary>
public static class SpriteAssets
{
    private static SpriteManifest? _manifest;

    public static SpriteManifest Manifest => _manifest ??= LoadManifest();

    public static BitmapSource LoadSheet(string fileName)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/Assets/{fileName}");
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>The first frame of an animation, for portraits.</summary>
    public static BitmapSource Portrait(string animation = "idle")
    {
        AnimationInfo info = Manifest.Animations[animation];
        BitmapSource sheet = LoadSheet(info.Sheet);
        var frame = new CroppedBitmap(sheet, new Int32Rect(0, 0, info.FrameWidth, info.FrameHeight));
        frame.Freeze();
        return frame;
    }

    private static SpriteManifest LoadManifest()
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/riko_sprites.json"))
                   ?? throw new InvalidOperationException("riko_sprites.json is missing from the app resources.");
        using var stream = info.Stream;
        return SpriteManifest.Load(stream);
    }
}
