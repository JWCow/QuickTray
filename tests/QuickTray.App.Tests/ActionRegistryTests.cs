using System.IO;
using QuickTray.App.Core.Actions;
using QuickTray.App.Core.Storage;
using QuickTray.App.Modules.Giphy;
using QuickTray.App.Modules.Volume;

namespace QuickTray.App.Tests;

public sealed class ActionRegistryTests
{
    [Fact]
    public void RegisterAndExecute_DispatchesMatchingActionById()
    {
        var registry = new ActionRegistry();
        bool executed = false;

        registry.Register(new DelegateToolAction("settings.open", "Open Settings", "General", () => executed = true));

        Assert.True(registry.TryExecute("settings.open"));
        Assert.True(executed);
        Assert.False(registry.TryExecute("nonexistent.action"));
    }

    [Fact]
    public void Modules_RegisterExpectedActionIds()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "QuickTrayTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new AppDataStore(tempDir);
            store.Load();

            var registry = new ActionRegistry();
            var volume = new VolumeModule(store);
            volume.RegisterActions(registry);

            var giphy = new GiphyModule(() => throw new InvalidOperationException("Not invoked during registration"));
            giphy.RegisterActions(registry);

            var ids = registry.All.Select(a => a.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.Contains("volume.up", ids);
            Assert.Contains("volume.down", ids);
            Assert.Contains("volume.mute", ids);
            Assert.Contains("giphy.toggle", ids);
            Assert.Contains("giphy.favorites", ids);
            Assert.Contains("giphy.paste_last", ids);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
