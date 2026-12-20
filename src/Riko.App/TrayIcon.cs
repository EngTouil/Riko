using System;
using Forms = System.Windows.Forms;

namespace Riko.App;

/// <summary>Riko's icon in the system tray, with its menu: Sleep mode, Settings and Quit.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _sleepItem;

    public event Action<bool>? SleepModeChanged;
    public event Action? SettingsRequested;
    public event Action? QuitRequested;

    public TrayIcon(System.Drawing.Icon icon)
    {
        _sleepItem = new Forms.ToolStripMenuItem("Sleep mode") { CheckOnClick = true };
        _sleepItem.CheckedChanged += (_, _) => SleepModeChanged?.Invoke(_sleepItem.Checked);

        var settingsItem = new Forms.ToolStripMenuItem("Settings…");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        var quitItem = new Forms.ToolStripMenuItem("Quit");
        quitItem.Click += (_, _) => QuitRequested?.Invoke();

        var menu = new Forms.ContextMenuStrip();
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

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }
}
