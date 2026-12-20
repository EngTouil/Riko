using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// The welcome window on first launch, and the settings window afterwards (tray → Settings).
/// A soft, borderless card: drag it anywhere, close it with the round button.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly RikoSettings _settings;

    /// <summary>Raised with the new settings when the user clicks Save.</summary>
    public event Action<RikoSettings>? Saved;

    public SettingsWindow(RikoSettings current, bool firstRun)
    {
        InitializeComponent();
        _settings = current.Clone();

        // Never taller than the screen: on small screens the settings list scrolls and the button stays visible.
        MaxHeight = SystemParameters.WorkArea.Height;

        Portrait.Source = LoadPortrait();
        if (firstRun)
        {
            Heading.Text = "Hi, I'm Riko!";
            SaveButton.Content = "Let's go";
        }

        WanderingBox.IsChecked = _settings.Wandering;
        IdleSleepBox.IsChecked = _settings.IdleSleep;
        NightModeBox.IsChecked = _settings.NightMode;
        MusicBox.IsChecked = _settings.MusicReaction;
        PcBox.IsChecked = _settings.PcReactions;
        BreakBox.IsChecked = _settings.BreakReminder;
        StartupBox.IsChecked = _settings.StartWithWindows;

        Break30.IsChecked = _settings.BreakMinutes == 30;
        Break45.IsChecked = _settings.BreakMinutes == 45;
        Break60.IsChecked = _settings.BreakMinutes == 60;

        // The minute choices only matter when break reminders are on.
        BreakChoices.IsEnabled = _settings.BreakReminder;
        BreakBox.Checked += (_, _) => BreakChoices.IsEnabled = true;
        BreakBox.Unchecked += (_, _) => BreakChoices.IsEnabled = false;

        SaveButton.Click += (_, _) => Save();
        CloseButton.Click += (_, _) => Close();

        // No title bar: drag the window by any empty spot.
        Root.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }

    private void Save()
    {
        _settings.Wandering = WanderingBox.IsChecked == true;
        _settings.IdleSleep = IdleSleepBox.IsChecked == true;
        _settings.NightMode = NightModeBox.IsChecked == true;
        _settings.MusicReaction = MusicBox.IsChecked == true;
        _settings.PcReactions = PcBox.IsChecked == true;
        _settings.BreakReminder = BreakBox.IsChecked == true;
        _settings.BreakMinutes = Break30.IsChecked == true ? 30 : Break60.IsChecked == true ? 60 : 45;
        _settings.StartWithWindows = StartupBox.IsChecked == true;
        _settings.FirstRunDone = true;

        Saved?.Invoke(_settings.Clone());
        Close();
    }

    /// <summary>The first frame of the idle animation.</summary>
    private static BitmapSource LoadPortrait()
    {
        var sheet = new BitmapImage();
        sheet.BeginInit();
        sheet.UriSource = new Uri("pack://application:,,,/Assets/riko_idle_1x.png");
        sheet.CacheOption = BitmapCacheOption.OnLoad;
        sheet.EndInit();
        sheet.Freeze();

        var portrait = new CroppedBitmap(sheet, new Int32Rect(0, 0, Math.Min(sheet.PixelWidth, 20), Math.Min(sheet.PixelHeight, 25)));
        portrait.Freeze();
        return portrait;
    }
}
