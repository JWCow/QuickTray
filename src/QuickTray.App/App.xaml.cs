using System.Windows;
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
        FlyoutWindow GetFlyout() => _flyoutWindow ??= new FlyoutWindow(store);

        var volumeModule = new VolumeModule(store);
        volumeModule.RegisterActions(registry);

        var giphyModule = new GiphyModule(GetFlyout);
        giphyModule.RegisterActions(registry);

        _hookService = new GlobalHookService(
            () => store.Hotkeys,
            actionId => registry.TryExecute(actionId));
        _hookService.Start();

        _trayService = new TrayService(
            store,
            () => Dispatcher.Invoke(() => GetFlyout().ToggleFlyout()),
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
}
