using System;
using Forms = System.Windows.Forms;

namespace Riko.App;

/// <summary>Riko's icon in the system tray. Left-click opens the main window, right-click the <see cref="TrayMenu"/>.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public event Action? OpenRequested;
    public event Action? MenuRequested;

    public TrayIcon(System.Drawing.Icon icon)
    {
        _icon = new Forms.NotifyIcon { Icon = icon, Text = "Riko", Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) OpenRequested?.Invoke();
            else if (e.Button == Forms.MouseButtons.Right) MenuRequested?.Invoke();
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
        _icon.Dispose();
    }
}
