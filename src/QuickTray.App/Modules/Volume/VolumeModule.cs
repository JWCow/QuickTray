using QuickTray.App.Core.Actions;
using QuickTray.App.Core.Storage;

namespace QuickTray.App.Modules.Volume;

public sealed class VolumeModule(AppDataStore store)
{
    private readonly SystemVolumeService _volumeService = new();
    private VolumeOsdWindow? _osd;

    public void RegisterActions(ActionRegistry registry)
    {
        registry.Register(new DelegateToolAction(
            "volume.up",
            "Volume Up",
            "Volume",
            () => Adjust(store.Settings.VolumeStepPercent)));

        registry.Register(new DelegateToolAction(
            "volume.down",
            "Volume Down",
            "Volume",
            () => Adjust(-store.Settings.VolumeStepPercent)));

        registry.Register(new DelegateToolAction(
            "volume.mute",
            "Toggle Volume Mute",
            "Volume",
            ToggleMute));
    }

    private void Adjust(int delta)
    {
        var (percent, isMuted) = _volumeService.AdjustVolume(delta);
        ShowOsdIfEnabled(percent, isMuted);
    }

    private void ToggleMute()
    {
        var (percent, isMuted) = _volumeService.ToggleMute();
        ShowOsdIfEnabled(percent, isMuted);
    }

    private void ShowOsdIfEnabled(int percent, bool isMuted)
    {
        if (!store.Settings.ShowVolumeOsd)
            return;

        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (_osd is null || _osd.IsClosed)
                _osd = new VolumeOsdWindow();

            _osd.ShowVolume(percent, isMuted);
        });
    }
}
