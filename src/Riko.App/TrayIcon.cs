using System;
using Riko.Core;
using Forms = System.Windows.Forms;

namespace Riko.App;

/// <summary>
/// Riko's icon in the system tray. Menu, grouped:
///   (focus status) · Focus ▸ · To-do… · Sleep mode · Settings… · Quit
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _statusItem;
    private readonly Forms.ToolStripMenuItem _stopFocusItem;
    private readonly Forms.ToolStripMenuItem _sleepItem;

    public event Action<bool>? SleepModeChanged;
    public event Action<FocusPreset>? FocusRequested;
    public event Action? StopFocusRequested;
    public event Action? TodoRequested;
    public event Action? SettingsRequested;
    public event Action? QuitRequested;

    public TrayIcon(System.Drawing.Icon icon)
    {
        // A grey line at the top that shows the focus timer while one runs.
        _statusItem = new Forms.ToolStripMenuItem("No focus session") { Enabled = false };

        var focusMenu = new Forms.ToolStripMenuItem("Focus");
        foreach (FocusPreset preset in FocusPreset.All)
        {
            var item = new Forms.ToolStripMenuItem(preset.Label);
            item.Click += (_, _) => FocusRequested?.Invoke(preset);
            focusMenu.DropDownItems.Add(item);
        }
        focusMenu.DropDownItems.Add(new Forms.ToolStripSeparator());
        _stopFocusItem = new Forms.ToolStripMenuItem("Stop focus") { Enabled = false };
        _stopFocusItem.Click += (_, _) => StopFocusRequested?.Invoke();
        focusMenu.DropDownItems.Add(_stopFocusItem);

        var todoItem = new Forms.ToolStripMenuItem("To-do…");
        todoItem.Click += (_, _) => TodoRequested?.Invoke();

        _sleepItem = new Forms.ToolStripMenuItem("Sleep mode") { CheckOnClick = true };
        _sleepItem.CheckedChanged += (_, _) => SleepModeChanged?.Invoke(_sleepItem.Checked);

        var settingsItem = new Forms.ToolStripMenuItem("Settings…");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        var quitItem = new Forms.ToolStripMenuItem("Quit");
        quitItem.Click += (_, _) => QuitRequested?.Invoke();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(focusMenu);
        menu.Items.Add(todoItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_sleepItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(quitItem);

        _icon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "Riko",
            ContextMenuStrip = menu,
            Visible = true,
        };
        // Double-click the tray icon to put Riko to sleep or wake it up.
        _icon.DoubleClick += (_, _) => _sleepItem.Checked = !_sleepItem.Checked;
    }

    /// <summary>Shows the focus timer in the menu and in the icon's tooltip.</summary>
    public void SetFocusStatus(string status, bool running)
    {
        _statusItem.Text = status;
        _stopFocusItem.Enabled = running;
        string tip = running ? $"Riko · {status}" : "Riko";
        _icon.Text = tip.Length > 63 ? tip[..63] : tip;   // Windows limits tooltips to 63 characters
    }

    /// <summary>A small Windows notification.</summary>
    public void Notify(string title, string text) =>
        _icon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }
}
