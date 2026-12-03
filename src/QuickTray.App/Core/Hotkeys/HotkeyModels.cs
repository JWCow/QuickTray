namespace QuickTray.App.Core.Hotkeys;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8
}

public enum HotkeyInputKind
{
    Key,
    WheelUp,
    WheelDown
}

public sealed class HotkeyBinding
{
    public string ActionId { get; set; } = string.Empty;
    public HotkeyInputKind Kind { get; set; } = HotkeyInputKind.Key;
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.None;
    /// <summary>
    /// Virtual-key code (used when Kind == Key).
    /// </summary>
    public int VirtualKey { get; set; }
    public bool Enabled { get; set; } = true;

    public bool MatchesKey(HotkeyModifiers mods, int vkCode) =>
        Enabled && Kind == HotkeyInputKind.Key && Modifiers == mods && VirtualKey == vkCode;

    public bool MatchesWheel(HotkeyModifiers mods, HotkeyInputKind wheelKind) =>
        Enabled && Kind == wheelKind && Modifiers == mods;
}
