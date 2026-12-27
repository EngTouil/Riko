using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Riko.App;

/// <summary>
/// The ring around what you reach with the keyboard. Windows also shows it after some clicks, so it has no color
/// until you press Tab or an arrow, and it is gone again when you use the mouse.
/// </summary>
public static class KeyRing
{
    private const string Color = "KeyRingColor";      // see KeyRing in Theme.xaml

    public static void Listen()
    {
        Application.Current.Resources[Color] = Brushes.Transparent;
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down) Application.Current.Resources[Color] = Application.Current.Resources["Ink"];
        }));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) =>
            Application.Current.Resources[Color] = Brushes.Transparent));
    }
}
