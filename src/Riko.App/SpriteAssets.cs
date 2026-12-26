using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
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
            string[] parts = fileName.Split('~');
            sheet = parts.Length > 1 ? Dyed(parts[0], parts[1]) : LoadSheet(fileName);
            Sheets[fileName] = sheet;
        }
        return sheet;
    }

    // ------------------------------------------------------------------ clothes from the shop

    private static readonly HashSet<string> Known = new();

    /// <summary>Counts up when clothes are put away, so the players let go of those pictures too.</summary>
    public static int Version { get; private set; }

    /// <summary>
    /// The animation with something on: "idle" and "beanie" give "idle_beanie". Every hat and pair of glasses has its
    /// own picture with all poses; it is read when a bird first wears it. Without a look, or if there is none: the plain one.
    /// </summary>
    /// <param name="outfit">What it wears and the color of its feathers: "beanie", "beanie~pink", "~pink" or empty.</param>
    public static string Wear(string animation, string outfit)
    {
        var (look, feathers) = Split(outfit);
        return Dye(Put(animation, look), feathers);
    }

    public static (string Look, string Feathers) Split(string outfit)
    {
        int at = outfit.IndexOf('~');
        return at < 0 ? (outfit, "") : (outfit[..at], outfit[(at + 1)..]);
    }

    /// <summary>
    /// The same animation in other colors: "idle" and "pink" give "idle~pink". Its picture is the plain one with every
    /// shade of the feathers changed (<see cref="Feathers"/>), made when a bird first needs it.
    /// </summary>
    public static string Dye(string animation, string feathers)
    {
        if (feathers.Length == 0) return animation;
        string dyed = animation + "~" + feathers;
        if (Manifest.Animations.ContainsKey(dyed)) return dyed;
        AnimationInfo a = Manifest.Animations[animation];
        Manifest.Animations[dyed] = new AnimationInfo
        {
            Sheet = a.Sheet + "~" + feathers, SheetY = a.SheetY, Columns = a.Columns, FrameWidth = a.FrameWidth, FrameHeight = a.FrameHeight,
            Frames = a.Frames, Order = a.Order, Ms = a.Ms, AnchorX = a.AnchorX, AnchorY = a.AnchorY,
        };
        return dyed;
    }

    private static bool IsFriends(string sheet) => sheet.StartsWith("look_") ? Shop.Find(sheet[5..sheet.IndexOf('.')])?.ForFriend == true : sheet.StartsWith("friend");

    private static BitmapSource Dyed(string fileName, string feathers)
    {
        var plain = new FormatConvertedBitmap(LoadSheet(fileName), PixelFormats.Bgra32, null, 0);
        int w = plain.PixelWidth, h = plain.PixelHeight;
        var pixels = new byte[w * h * 4];
        plain.CopyPixels(pixels, w * 4, 0);
        var map = Feathers.Map(IsFriends(fileName), feathers);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] == 0 || !map.TryGetValue((uint)(pixels[i + 2] << 16 | pixels[i + 1] << 8 | pixels[i]), out uint color)) continue;
            (pixels[i], pixels[i + 1], pixels[i + 2]) = ((byte)color, (byte)(color >> 8), (byte)(color >> 16));
        }
        var picture = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        picture.Freeze();
        return picture;
    }

    private static string Put(string animation, string look)
    {
        if (look.Length == 0) return animation;
        if (Known.Add(look))
        {
            var info = Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/look_{look}.json"))
                       ?? throw new InvalidOperationException($"look_{look}.json is missing from the app resources.");
            using var stream = info.Stream;
            foreach (var (name, frames) in SpriteManifest.Load(stream).Animations) Manifest.Animations[name] = frames;
        }
        string dressed = animation + "_" + look;
        return Manifest.Animations.ContainsKey(dressed) ? dressed : animation;
    }

    /// <summary>The pictures of everything that no bird wears any more (about 8 MB each) leave the memory.</summary>
    /// <param name="worn">What Riko and his friend wear, and what one of them tries on.</param>
    public static void PutAway(params (bool Friend, string Outfit)[] worn)
    {
        bool Needed(string sheet)
        {
            string plain = sheet.Split('~')[0], feathers = sheet.Contains('~') ? sheet.Split('~')[1] : "";
            bool look = plain.StartsWith("look_");
            if (!look && !plain.StartsWith("riko") && !plain.StartsWith("friend")) return true;            // not a bird
            if (!look && feathers.Length == 0) return true;
            return worn.Any(w => w.Friend == IsFriends(plain) && Split(w.Outfit) is var (on, color) && color == feathers && (!look || plain == $"look_{on}.png"));
        }
        var old = Sheets.Keys.Where(s => !Needed(s)).ToHashSet();
        if (old.Count == 0) return;
        foreach (string sheet in old) Sheets.Remove(sheet);
        foreach (string name in FrameCache.Keys.Where(n => old.Contains(Manifest.Animations[n].Sheet)).ToList()) FrameCache.Remove(name);
        Version++;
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
    /// <param name="feathers">The color of the feathers, or empty.</param>
    public static void WarmUpWhenIdle(Predicate<string> wanted, string feathers)
    {
        var names = new Queue<string>();
        foreach (string name in Manifest.Animations.Keys.Where(n => !n.Contains('~') && wanted(n)).ToList()) names.Enqueue(Dye(name, feathers));
        void Next()
        {
            if (names.Count == 0) return;
            Frames(names.Dequeue());
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)Next);
        }
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)Next);
    }

    /// <summary>A still picture for the app's pages.</summary>
    public static BitmapSource Portrait() => Frames(Dye("portrait", Split(Wardrobe.Of(friend: false)).Feathers))[0];

    private static SpriteManifest LoadManifest()
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/birds.json"))
                   ?? throw new InvalidOperationException("birds.json is missing from the app resources.");
        using var stream = info.Stream;
        return SpriteManifest.Load(stream);
    }
}
