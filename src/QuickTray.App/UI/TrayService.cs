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
            Icon = LoadTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => onOpenPicker();
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/quicktray.ico"));
            if (streamInfo is not null)
            {
                using var stream = streamInfo.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // Fall back to default system icon
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
