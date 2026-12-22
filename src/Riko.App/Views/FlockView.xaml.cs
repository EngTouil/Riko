using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Riko.Core;

namespace Riko.App;

/// <summary>Flock tab: adopt a friend for Riko, rename it, its mood, today's log, goodbye and call back.</summary>
public partial class FlockView : UserControl
{
    private FlockFriend? _shown;
    private bool _hadFriend;
    private bool _renaming;
    private string _lastLog = "";

    public event Action<string>? AdoptRequested;
    public event Action<string>? RenameRequested;
    public event Action? GoodbyeRequested;
    public event Action? CallBackRequested;

    public FlockView()
    {
        InitializeComponent();
        AdoptPortrait.Source = SpriteAssets.Portrait("friend_portrait");
        FriendPortrait.Source = SpriteAssets.Portrait("friend_portrait");

        NameInput.TextChanged += (_, _) =>
            NamePlaceholder.Visibility = NameInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NameInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) Adopt(); };
        AdoptButton.Click += (_, _) => Adopt();

        RenameButton.Click += (_, _) => StartRename();
        SaveNameButton.Click += (_, _) => SaveRename();
        CancelNameButton.Click += (_, _) => StopRename();
        RenameInput.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) SaveRename();
            else if (e.Key == Key.Escape) { StopRename(); e.Handled = true; }
        };

        GoodbyeButton.Click += (_, _) => GoodbyeRequested?.Invoke();
        CallBackButton.Click += (_, _) => CallBackRequested?.Invoke();

        FHappyTrack.SizeChanged += (_, _) => DrawBars(animate: false);
        FEnergyTrack.SizeChanged += (_, _) => DrawBars(animate: false);
        FBoredTrack.SizeChanged += (_, _) => DrawBars(animate: false);
    }

    private void Adopt()
    {
        AdoptRequested?.Invoke(NameInput.Text);
        NameInput.Clear();
    }

    /// <summary>Called a few times a second while the tab is open, and after any flock change.</summary>
    public void Refresh(FlockFriend? friend, DateTime now)
    {
        _shown = friend;
        bool hasFriend = friend is not null;
        AdoptPanel.Visibility = hasFriend ? Visibility.Collapsed : Visibility.Visible;
        FriendPanel.Visibility = hasFriend ? Visibility.Visible : Visibility.Collapsed;
        if (hasFriend != _hadFriend && IsVisible) Motion.FadeIn(hasFriend ? FriendPanel : AdoptPanel, 14, 0.32);
        _hadFriend = hasFriend;
        if (friend is null) return;

        if (!_renaming) NameText.Text = friend.Name;
        StatusText.Text = friend.Away
            ? $"{friend.Name} is off exploring the world"
            : $"Riko's best friend since {friend.AdoptedAt.ToString("d MMMM", CultureInfo.InvariantCulture)}";

        GoodbyeButton.Content = $"Say goodbye to {friend.Name}";
        CallBackButton.Content = $"Call {friend.Name} back";
        GoodbyeButton.Visibility = friend.Away ? Visibility.Collapsed : Visibility.Visible;
        CallBackButton.Visibility = friend.Away ? Visibility.Visible : Visibility.Collapsed;

        DrawBars(animate: true);
        DrawLog(friend, now);
    }

    private void DrawLog(FlockFriend friend, DateTime now)
    {
        var lines = friend.TodayLines(now);
        string key = string.Join("\n", lines);
        if (key == _lastLog && LogPanel.Children.Count > 0) return;
        _lastLog = key;
        LogPanel.Children.Clear();
        if (lines.Count == 0)
        {
            LogPanel.Children.Add(new TextBlock
            {
                Text = friend.Away ? "Nothing yet. Call them back to spend time together!"
                                   : "Nothing yet today. Give them a little time together!",
                Style = (Style)FindResource("Hint"),
                FontSize = 13.5,
            });
            return;
        }
        foreach (string line in lines)
        {
            var row = new TextBlock
            {
                Text = "•  " + line,
                Foreground = (System.Windows.Media.Brush)FindResource("Ink"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 3),
            };
            LogPanel.Children.Add(row);
            if (IsVisible) Motion.FadeIn(row, 6, 0.25);
        }
    }

    private void DrawBars(bool animate)
    {
        if (_shown is null) return;
        RikoMood mood = _shown.Mood;
        SetBar(FHappyBar, FHappyTrack, mood.Happiness, animate);
        SetBar(FEnergyBar, FEnergyTrack, mood.Energy, animate);
        SetBar(FBoredBar, FBoredTrack, mood.Boredom, animate);
        FHappyWord.Text = mood.HappinessWord;
        FEnergyWord.Text = mood.EnergyWord;
        FBoredWord.Text = mood.BoredomWord;
    }

    private static void SetBar(FrameworkElement bar, FrameworkElement track, double value, bool animate)
    {
        if (track.ActualWidth <= 0) return;
        double width = Math.Max(10, track.ActualWidth * value / 100);
        if (animate && bar.Tag is double last && Math.Abs(last - width) < 0.5) return;
        bar.Tag = width;
        Motion.AnimateWidth(bar, width, animate);
    }

    // ------------------------------------------------------------------ rename

    private void StartRename()
    {
        if (_shown is null) return;
        _renaming = true;
        RenameInput.Text = _shown.Name;
        NameText.Visibility = Visibility.Collapsed;
        RenameBox.Visibility = Visibility.Visible;
        RenameButton.Visibility = Visibility.Collapsed;
        SaveNameButton.Visibility = Visibility.Visible;
        CancelNameButton.Visibility = Visibility.Visible;
        RenameInput.Focus();
        RenameInput.SelectAll();
    }

    private void SaveRename()
    {
        string name = FlockFriend.CleanName(RenameInput.Text);
        StopRename();
        if (name.Length > 0) RenameRequested?.Invoke(name);
    }

    private void StopRename()
    {
        _renaming = false;
        NameText.Visibility = Visibility.Visible;
        RenameBox.Visibility = Visibility.Collapsed;
        RenameButton.Visibility = Visibility.Visible;
        SaveNameButton.Visibility = Visibility.Collapsed;
        CancelNameButton.Visibility = Visibility.Collapsed;
        if (_shown is not null) NameText.Text = _shown.Name;
    }
}
