using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Riko.Core;

namespace Riko.App;

/// <summary>Settings page. Every switch applies right away (no Save button).</summary>
public partial class SettingsView : UserControl
{
    private RikoSettings _settings = new();
    private bool _loading;

    /// <summary>Raised with a copy of the settings after every change.</summary>
    public event Action<RikoSettings>? SettingsChanged;
    /// <summary>The user clicked "Let's go" on the first-launch banner.</summary>
    public event Action? WelcomeDone;

    public SettingsView()
    {
        InitializeComponent();

        foreach (CheckBox box in new[] { WanderingBox, LivelyBox, IdleSleepBox, NightModeBox, MusicBox, PcBox, BreakBox, ThiefBox, PlayfulBox, QuotesBox, RideBox, ClickSoundBox, SoundsBox, StartupBox, CloseForGamesBox })
        {
            box.Checked += (_, _) => Collect();
            box.Unchecked += (_, _) => Collect();
        }
        foreach (RadioButton choice in new[] { Break30, Break45, Break60 })
            choice.Checked += (_, _) => Collect();

        VolumeSlider.ValueChanged += (_, _) =>
        {
            VolumeText.Text = $"{(int)VolumeSlider.Value}%";
            Collect();
        };
        // Let go of the slider: a little chirp at the new volume.
        VolumeSlider.PreviewMouseLeftButtonUp += (_, _) => RikoSounds.Preview(RikoSound.LandingChirp);

        Version? version = typeof(SettingsView).Assembly.GetName().Version;
        VersionText.Text = version is null ? "Riko" : $"Riko {version.Major}.{version.Minor}.{version.Build}";
        AboutRiko.Source = SpriteAssets.Portrait();
        // Opens your browser only when you click the link. Riko itself never connects to anything.
        GitHubLink.RequestNavigate += (_, e) =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // No browser set up: nothing to do.
            }
            e.Handled = true;
        };

        GamesInput.TextChanged += (_, _) =>
        {
            GamesPlaceholder.Visibility = GamesInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Collect();
        };
        GameGuard.Changed += ShowGameStatus;
        ShowGameStatus();

        LetsGoButton.Click += (_, _) =>
        {
            WelcomeBanner.Visibility = Visibility.Collapsed;
            WelcomeDone?.Invoke();
        };
    }

    public void Load(RikoSettings settings, bool firstRun)
    {
        _loading = true;
        _settings = settings.Clone();
        WanderingBox.IsChecked = _settings.Wandering;
        LivelyBox.IsChecked = _settings.Lively;
        IdleSleepBox.IsChecked = _settings.IdleSleep;
        NightModeBox.IsChecked = _settings.NightMode;
        MusicBox.IsChecked = _settings.MusicReaction;
        PcBox.IsChecked = _settings.PcReactions;
        BreakBox.IsChecked = _settings.BreakReminder;
        StartupBox.IsChecked = _settings.StartWithWindows;
        ThiefBox.IsChecked = _settings.CursorThief;
        PlayfulBox.IsChecked = _settings.Playful;
        QuotesBox.IsChecked = _settings.Quotes;
        RideBox.IsChecked = _settings.RideCursor;
        ClickSoundBox.IsChecked = _settings.ClickSound;
        GamesInput.Text = _settings.MyGames;
        CloseForGamesBox.IsChecked = _settings.CloseForGames;
        SoundsBox.IsChecked = _settings.Sounds;
        VolumeSlider.Value = _settings.Volume;
        VolumeText.Text = $"{_settings.Volume}%";
        VolumeRow.IsEnabled = _settings.Sounds;
        VolumeRow.Opacity = _settings.Sounds ? 1 : 0.45;
        Break30.IsChecked = _settings.BreakMinutes == 30;
        Break45.IsChecked = _settings.BreakMinutes == 45;
        Break60.IsChecked = _settings.BreakMinutes == 60;
        BreakChoices.IsEnabled = _settings.BreakReminder;
        WelcomeBanner.Visibility = firstRun ? Visibility.Visible : Visibility.Collapsed;
        _loading = false;
    }

    private void Collect()
    {
        BreakChoices.IsEnabled = BreakBox.IsChecked == true;
        VolumeRow.IsEnabled = SoundsBox.IsChecked == true;
        VolumeRow.Opacity = VolumeRow.IsEnabled ? 1 : 0.45;
        if (_loading) return;

        _settings.Wandering = WanderingBox.IsChecked == true;
        _settings.Lively = LivelyBox.IsChecked == true;
        _settings.IdleSleep = IdleSleepBox.IsChecked == true;
        _settings.NightMode = NightModeBox.IsChecked == true;
        _settings.MusicReaction = MusicBox.IsChecked == true;
        _settings.PcReactions = PcBox.IsChecked == true;
        _settings.BreakReminder = BreakBox.IsChecked == true;
        _settings.BreakMinutes = Break30.IsChecked == true ? 30 : Break60.IsChecked == true ? 60 : 45;
        _settings.StartWithWindows = StartupBox.IsChecked == true;
        _settings.CursorThief = ThiefBox.IsChecked == true;
        _settings.Playful = PlayfulBox.IsChecked == true;
        _settings.Quotes = QuotesBox.IsChecked == true;
        _settings.RideCursor = RideBox.IsChecked == true;
        _settings.ClickSound = ClickSoundBox.IsChecked == true;
        _settings.Sounds = SoundsBox.IsChecked == true;
        _settings.Volume = (int)Math.Round(VolumeSlider.Value);
        _settings.MyGames = GamesInput.Text.Trim();
        _settings.CloseForGames = CloseForGamesBox.IsChecked == true;
        SettingsChanged?.Invoke(_settings.Clone());
    }

    private void ShowGameStatus() =>
        GameStatus.Text = GameGuard.Reason is { } reason
            ? $"Right now: hiding ({reason} is running)"
            : "Right now: no game running";
}
