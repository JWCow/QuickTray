using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using QuickTray.App.Core.Storage;

namespace QuickTray.App.UI;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public TrayService(AppDataStore store, Action onOpenPicker, Action onOpenSettings, Action onExit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open QuickTray", null, (_, _) => onOpenPicker());
        menu.Items.Add("Settings & Hotkeys...", null, (_, _) => onOpenSettings());
        menu.Items.Add("Open Config Folder", null, (_, _) =>
            Process.Start(new ProcessStartInfo("explorer.exe", store.AppDataDirectory) { UseShellExecute = true }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => onExit());

        _notifyIcon = new NotifyIcon
        {
            Text = "QuickTray",
            Icon = SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => onOpenPicker();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
