using QuickTray.App.Core.Actions;
using QuickTray.App.UI;

namespace QuickTray.App.Modules.Giphy;

public sealed class GiphyModule(Func<FlyoutWindow> getFlyout)
{
    public void RegisterActions(ActionRegistry registry)
    {
        registry.Register(new DelegateToolAction(
            "giphy.toggle",
            "Toggle GIPHY Picker",
            "GIPHY",
            () => System.Windows.Application.Current.Dispatcher.Invoke(() => getFlyout().ToggleFlyout())));

        registry.Register(new DelegateToolAction(
            "giphy.favorites",
            "Open GIPHY Favorites",
            "GIPHY",
            () => System.Windows.Application.Current.Dispatcher.Invoke(() => getFlyout().OpenTab(GiphyTab.Favorites))));

        registry.Register(new DelegateToolAction(
            "giphy.paste_last",
            "Paste Last GIF",
            "GIPHY",
            () => System.Windows.Application.Current.Dispatcher.Invoke(() => _ = getFlyout().PasteLastGifAsync())));
    }
}
