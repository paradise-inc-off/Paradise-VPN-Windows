using System.Drawing;
using Forms = System.Windows.Forms;

namespace ParadiseVPN.App;

internal sealed class TrayIcon : IDisposable
{
    private readonly Icon _icon;
    private readonly Forms.NotifyIcon _notify;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Forms.ToolStripMenuItem _open = new();
    private readonly Forms.ToolStripMenuItem _connection = new();
    private readonly Forms.ToolStripMenuItem _updates = new();
    private readonly Forms.ToolStripMenuItem _exit = new();

    public TrayIcon(string iconPath, Action open, Action toggle, Action checkUpdates, Action exit, Action prepareMenu)
    {
        _icon = File.Exists(iconPath) ? new Icon(iconPath) : (Icon)SystemIcons.Application.Clone();
        _menu.Items.AddRange([_open, new Forms.ToolStripSeparator(), _connection, _updates, new Forms.ToolStripSeparator(), _exit]);
        _open.Click += (_, _) => open();
        _connection.Click += (_, _) => toggle();
        _updates.Click += (_, _) => checkUpdates();
        _exit.Click += (_, _) => exit();
        _menu.Opening += (_, _) => prepareMenu();
        _notify = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "Paradise VPN",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notify.MouseClick += (_, args) => { if (args.Button == Forms.MouseButtons.Left) open(); };
        _notify.BalloonTipClicked += (_, _) => open();
    }

    public void UpdateMenu(bool english, string action, string status, bool canToggle, bool checking)
    {
        _open.Text = english ? "Open Paradise VPN" : "Открыть Paradise VPN";
        _connection.Text = action;
        _connection.Enabled = canToggle;
        _updates.Text = english ? "Check for updates" : "Проверить обновления";
        _updates.Enabled = !checking;
        _exit.Text = english ? "Exit" : "Выход";
        _notify.Text = $"Paradise VPN · {status}";
    }

    public void NotifyUpdate(string title, string message) =>
        _notify.ShowBalloonTip(8000, title, message, Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}
