using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Riko.Core;

namespace Riko.App;

/// <summary>Flock page: the branch where Riko and his friend live, how close they are, and how the friend feels.</summary>
public partial class FlockView : UserControl
{
    private FlockFriend _friend = new();
    private bool _naming;

    public event Action<string>? RenameRequested;
    /// <summary>Bring it to the desktop. Where it left the window (real pixels), or null: from the edge of the screen.</summary>
    public event Action<PixelPoint?>? DesktopRequested;
    /// <summary>Only on the branch again.</summary>
    public event Action? BranchRequested;

    public FlockView()
    {
        InitializeComponent();
        TodoView.SetIcon(MoreButton, TodoView.DotsIcon, filled: true);
        MoreButton.Click += (_, _) => SoftMenu.Show(MoreButton, atMouse: false, new[]
        {
            _friend.Away ? new MenuChoice("Bring to my desktop", () => Branch.SendToDesktop())
                         : new MenuChoice("Send back to the branch", () => BranchRequested?.Invoke()),
        });
        Branch.FlewOut += from => DesktopRequested?.Invoke(from);
        NameArea.MouseLeftButtonUp += (_, _) => StartNaming();
        NameInput.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;                    // Esc: only the name, the window stays
            StopNaming(keep: e.Key == Key.Enter);
        };
        NameInput.LostKeyboardFocus += (_, _) => StopNaming(keep: true);
    }

    public void Attach(FlockFriend friend, Action<FlockMoment> together)
    {
        _friend = friend;
        Branch.Attach(friend, together);
        NameText.Text = friend.Name;
    }

    /// <summary>The rare dance under the lantern: when, and may it.</summary>
    public void Dances(SurpriseData data, Action save) => Branch.Dances(data, save);
    public void UseSurprises(bool on) => Branch.SurprisesOn = on;

    /// <summary>Called a few times a second while the page is open.</summary>
    public void Refresh(RoomMood now)
    {
        Branch.Refresh(now);
        Feelings.Show(_friend.Mood);
        int days = Math.Max(1, (DateTime.Today - _friend.AdoptedAt.Date).Days + 1);
        string together = days == 1 ? "Their first day together" : $"{days} days together";
        Friendship.Show(_friend.Hearts, _friend.Friendship, _friend.FriendshipWord,
                        FriendshipSteps.Next(_friend.Friendship) is { } next ? $"{together}  ·  Next: {next}" : together);
    }

    public void SetRunning(bool running)
    {
        Branch.SetRunning(running);
        if (!running) StopNaming(keep: true);
    }

    private void StartNaming()
    {
        _naming = true;
        NameInput.Text = _friend.Name;
        NameArea.Visibility = Visibility.Collapsed;
        NameInput.Visibility = Visibility.Visible;
        NameInput.Focus();
        NameInput.SelectAll();
    }

    private void StopNaming(bool keep)
    {
        if (!_naming) return;
        _naming = false;
        string name = FlockFriend.CleanName(NameInput.Text);
        if (keep && name.Length > 0 && name != _friend.Name) RenameRequested?.Invoke(name);
        NameText.Text = _friend.Name;
        NameInput.Visibility = Visibility.Collapsed;
        NameArea.Visibility = Visibility.Visible;
    }
}
