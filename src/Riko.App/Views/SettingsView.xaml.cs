using System;
using System.Windows;
using System.Windows.Controls;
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

        foreach (CheckBox box in new[] { WanderingBox, IdleSleepBox, NightModeBox, MusicBox, PcBox, BreakBox, StartupBox })
        {
            box.Checked += (_, _) => Collect();
            box.Unchecked += (_, _) => Collect();
        }
        foreach (RadioButton choice in new[] { Break30, Break45, Break60 })
            choice.Checked += (_, _) => Collect();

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
        IdleSleepBox.IsChecked = _settings.IdleSleep;
        NightModeBox.IsChecked = _settings.NightMode;
        MusicBox.IsChecked = _settings.MusicReaction;
        PcBox.IsChecked = _settings.PcReactions;
        BreakBox.IsChecked = _settings.BreakReminder;
        StartupBox.IsChecked = _settings.StartWithWindows;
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
        if (_loading) return;

        _settings.Wandering = WanderingBox.IsChecked == true;
        _settings.IdleSleep = IdleSleepBox.IsChecked == true;
        _settings.NightMode = NightModeBox.IsChecked == true;
        _settings.MusicReaction = MusicBox.IsChecked == true;
        _settings.PcReactions = PcBox.IsChecked == true;
        _settings.BreakReminder = BreakBox.IsChecked == true;
        _settings.BreakMinutes = Break30.IsChecked == true ? 30 : Break60.IsChecked == true ? 60 : 45;
        _settings.StartWithWindows = StartupBox.IsChecked == true;
        SettingsChanged?.Invoke(_settings.Clone());
    }
}
