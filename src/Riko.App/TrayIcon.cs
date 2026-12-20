using System;
using Forms = System.Windows.Forms;

namespace Riko.App;

/// <summary>
/// Riko's icon in the system tray. Left-click opens the main window.
/// Right-click: Open Riko · Sleep mode · Quit.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _sleepItem;

    public event Action? OpenRequested;
    public event Action<bool>? SleepModeChanged;
    public event Action? QuitRequested;

    public TrayIcon(System.Drawing.Icon icon)
    {
        var openItem = new Forms.ToolStripMenuItem("Open Riko") { Font = new System.Drawing.Font(Forms.Control.DefaultFont, System.Drawing.FontStyle.Bold) };
        openItem.Click += (_, _) => OpenRequested?.Invoke();

        _sleepItem = new Forms.ToolStripMenuItem("Sleep mode") { CheckOnClick = true };
        _sleepItem.CheckedChanged += (_, _) => SleepModeChanged?.Invoke(_sleepItem.Checked);

        var quitItem = new Forms.ToolStripMenuItem("Quit");
        quitItem.Click += (_, _) => QuitRequested?.Invoke();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(openItem);
        menu.Items.Add(_sleepItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(quitItem);

        _icon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "Riko",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) OpenRequested?.Invoke();
        };
        _icon.BalloonTipClicked += (_, _) => OpenRequested?.Invoke();
    }

    /// <summary>Shows the focus timer in the icon's tooltip.</summary>
    public void SetFocusStatus(string status, bool running)
    {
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
