using System.IO;
using QuickTray.App.Core.Hotkeys;
using QuickTray.App.Core.Storage;

namespace QuickTray.App.Tests;

public sealed class AppDataStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "QuickTrayTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void LoadAndSave_PersistsSettingsAndHotkeysInIsolatedDirectory()
    {
        var store = new AppDataStore(_tempDir);
        store.Load();

        store.Settings.OpenNearCursor = true;
        store.Settings.VolumeStepPercent = 5;
        store.Settings.ShowVolumeOsd = false;
        store.Settings.AutoPasteOnPick = false;
        store.Settings.GiphyApiKey = "test-key";
        store.Settings.LastPickedGifUrl = "https://media.giphy.com/media/abc/giphy.gif";
        store.SaveSettings();

        store.Hotkeys.Add(new HotkeyBinding
        {
            ActionId = "volume.mute",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt,
            VirtualKey = 0x4D
        });
        store.SaveHotkeys();

        var reloaded = new AppDataStore(_tempDir);
        reloaded.Load();

        Assert.True(reloaded.Settings.OpenNearCursor);
        Assert.Equal(5, reloaded.Settings.VolumeStepPercent);
        Assert.False(reloaded.Settings.ShowVolumeOsd);
        Assert.False(reloaded.Settings.AutoPasteOnPick);
        Assert.Equal("test-key", reloaded.Settings.GiphyApiKey);
        Assert.Equal("https://media.giphy.com/media/abc/giphy.gif", reloaded.Settings.LastPickedGifUrl);
        Assert.Contains(reloaded.Hotkeys, h => h.ActionId == "volume.mute" && h.VirtualKey == 0x4D);
    }

    [Fact]
    public void Load_InitializesExpectedSettingsDefaults()
    {
        var store = new AppDataStore(_tempDir);
        store.Load();

        Assert.False(store.Settings.OpenNearCursor);
        Assert.Equal(2, store.Settings.VolumeStepPercent);
        Assert.True(store.Settings.ShowVolumeOsd);
        Assert.True(store.Settings.AutoPasteOnPick);
        Assert.Equal(string.Empty, store.Settings.GiphyApiKey);
        Assert.Null(store.Settings.LastPickedGifUrl);
    }

    [Fact]
    public void ResetHotkeysToDefaults_RestoresDefaultBindings()
    {
        var store = new AppDataStore(_tempDir);
        store.Load();
        store.Hotkeys.Clear();
        store.SaveHotkeys();

        store.ResetHotkeysToDefaults();

        var reloaded = new AppDataStore(_tempDir);
        reloaded.Load();
        Assert.Contains(reloaded.Hotkeys, h => h.ActionId == "giphy.toggle");
        Assert.Contains(reloaded.Hotkeys, h => h.ActionId == "volume.up");
        Assert.Contains(reloaded.Hotkeys, h => h.ActionId == "volume.down");
    }
}
