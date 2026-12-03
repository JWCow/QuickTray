using System.IO;
using System.Text.Json;
using QuickTray.App.Core.Hotkeys;
using QuickTray.App.Modules.Giphy;

namespace QuickTray.App.Core.Storage;

public sealed class AppSettings
{
    public double WindowWidth { get; set; } = 440;
    public double WindowHeight { get; set; } = 640;
    public bool AutoPasteOnPick { get; set; } = true;
    public bool OpenNearCursor { get; set; } = false;
    public int VolumeStepPercent { get; set; } = 2;
    public bool ShowVolumeOsd { get; set; } = true;
    public string GiphyApiKey { get; set; } = string.Empty;
    public string? LastPickedGifUrl { get; set; }
    public List<string> RecentSearches { get; set; } = [];
    public List<GiphyGifItem> Favorites { get; set; } = [];
    public List<GiphyCollection> Collections { get; set; } = [];
}

/// <summary>
/// Persists user settings and hotkey bindings under %APPDATA%\QuickTray\.
/// </summary>
public sealed class AppDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string AppDataDirectory { get; }
    public string DataFilePath { get; }
    public string HotkeysFilePath { get; }

    public AppSettings Settings { get; private set; } = new();
    public List<HotkeyBinding> Hotkeys { get; private set; } = [];

    public AppDataStore(string? appDataDirectory = null)
    {
        AppDataDirectory = string.IsNullOrWhiteSpace(appDataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "QuickTray")
            : appDataDirectory;
        Directory.CreateDirectory(AppDataDirectory);

        DataFilePath = Path.Combine(AppDataDirectory, "data.json");
        HotkeysFilePath = Path.Combine(AppDataDirectory, "hotkeys.json");
    }

    public void Load()
    {
        if (File.Exists(DataFilePath))
        {
            var json = File.ReadAllText(DataFilePath);
            Settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        else
        {
            SaveSettings();
        }

        if (File.Exists(HotkeysFilePath))
        {
            var json = File.ReadAllText(HotkeysFilePath);
            Hotkeys = JsonSerializer.Deserialize<List<HotkeyBinding>>(json, JsonOptions) ?? CreateDefaultHotkeys();
        }
        else
        {
            Hotkeys = CreateDefaultHotkeys();
            SaveHotkeys();
        }
    }

    public void SaveSettings()
    {
        File.WriteAllText(DataFilePath, JsonSerializer.Serialize(Settings, JsonOptions));
    }

    public void SaveHotkeys()
    {
        File.WriteAllText(HotkeysFilePath, JsonSerializer.Serialize(Hotkeys, JsonOptions));
    }

    public HotkeyBinding? FindHotkey(string actionId) =>
        Hotkeys.FirstOrDefault(h => string.Equals(h.ActionId, actionId, StringComparison.OrdinalIgnoreCase));

    public void SetHotkey(HotkeyBinding candidate)
    {
        var existing = FindHotkey(candidate.ActionId);
        if (existing is null)
        {
            Hotkeys.Add(candidate);
        }
        else
        {
            existing.Kind = candidate.Kind;
            existing.Modifiers = candidate.Modifiers;
            existing.VirtualKey = candidate.VirtualKey;
            existing.Enabled = candidate.Enabled;
        }
        SaveHotkeys();
    }

    public void ClearHotkey(string actionId)
    {
        var existing = FindHotkey(actionId);
        if (existing is null)
            return;

        existing.Enabled = false;
        existing.VirtualKey = 0;
        SaveHotkeys();
    }

    public void ResetHotkeysToDefaults()
    {
        Hotkeys = CreateDefaultHotkeys();
        SaveHotkeys();
    }

    private static List<HotkeyBinding> CreateDefaultHotkeys() =>
    [
        new()
        {
            ActionId = "giphy.toggle",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Win,
            VirtualKey = 0x43 // 'C'
        },
        new()
        {
            ActionId = "volume.up",
            Kind = HotkeyInputKind.WheelUp,
            Modifiers = HotkeyModifiers.Shift | HotkeyModifiers.Win
        },
        new()
        {
            ActionId = "volume.down",
            Kind = HotkeyInputKind.WheelDown,
            Modifiers = HotkeyModifiers.Shift | HotkeyModifiers.Win
        }
    ];
}
