using System.Windows.Input;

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

    public string FormatDisplay()
    {
        if (!Enabled || (Kind == HotkeyInputKind.Key && VirtualKey == 0))
            return "Unbound";

        var parts = new List<string>();
        if ((Modifiers & HotkeyModifiers.Ctrl) != 0) parts.Add("Ctrl");
        if ((Modifiers & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
        if ((Modifiers & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
        if ((Modifiers & HotkeyModifiers.Win) != 0) parts.Add("Win");

        parts.Add(Kind switch
        {
            HotkeyInputKind.WheelUp => "WheelUp",
            HotkeyInputKind.WheelDown => "WheelDown",
            _ => KeyInterop.KeyFromVirtualKey(VirtualKey).ToString()
        });

        return string.Join(" + ", parts);
    }

    public static HotkeyBinding? FindConflict(HotkeyBinding candidate, IEnumerable<HotkeyBinding> existing)
    {
        if (!candidate.Enabled)
            return null;

        return existing.FirstOrDefault(other =>
            other.Enabled &&
            !string.Equals(other.ActionId, candidate.ActionId, StringComparison.OrdinalIgnoreCase) &&
            other.Kind == candidate.Kind &&
            other.Modifiers == candidate.Modifiers &&
            (candidate.Kind != HotkeyInputKind.Key || other.VirtualKey == candidate.VirtualKey));
    }
}
