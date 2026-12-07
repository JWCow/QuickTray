using System.IO;
using System.Windows;
using System.Windows.Threading;
using QuickTray.App.Core.Actions;
using QuickTray.App.Core.Hotkeys;
using QuickTray.App.Core.Storage;
using QuickTray.App.Modules.Giphy;
using QuickTray.App.Modules.Volume;
using QuickTray.App.UI;

namespace QuickTray.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private GlobalHookService? _hookService;
    private TrayService? _trayService;
    private FlyoutWindow? _flyoutWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterCrashLogging();
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "QuickTray.SingleInstance.Mutex", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var store = new AppDataStore();
        store.Load();

        var registry = new ActionRegistry();
        var startupService = new WindowsStartupService();
        FlyoutWindow GetFlyout() => _flyoutWindow ??= new FlyoutWindow(store, registry, startupService);

        var volumeModule = new VolumeModule(store);
        volumeModule.RegisterActions(registry);

        var giphyModule = new GiphyModule(GetFlyout);
        giphyModule.RegisterActions(registry);

        registry.Register(new DelegateToolAction(
            "settings.open",
            "Open Settings & Hotkeys",
            "General",
            () => Dispatcher.Invoke(() => GetFlyout().OpenSettings())));

        _hookService = new GlobalHookService(
            () => store.Hotkeys,
            actionId => registry.TryExecute(actionId),
            () => _flyoutWindow?.IsCapturingHotkey == true);
        _hookService.Start();

        _trayService = new TrayService(
            store,
            () => Dispatcher.Invoke(() => GetFlyout().ToggleFlyout()),
            () => Dispatcher.Invoke(() => GetFlyout().OpenSettings()),
            () => Dispatcher.Invoke(Shutdown));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hookService?.Dispose();
        _trayService?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void RegisterCrashLogging()
    {
        DispatcherUnhandledException += (_, args) => WriteCrashLog("DispatcherUnhandledException", args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                WriteCrashLog("AppDomain.UnhandledException", ex);
        };
    }

    private static void WriteCrashLog(string source, Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "QuickTray");
            Directory.CreateDirectory(dir);
            var logPath = Path.Combine(dir, "crash.log");
            var entry = $"[{DateTimeOffset.Now:O}] {source}{Environment.NewLine}{ex}{Environment.NewLine}{new string('-', 60)}{Environment.NewLine}";
            File.AppendAllText(logPath, entry);
        }
        catch
        {
            // Ignore logging failures during crash handling.
        }
    }
}
