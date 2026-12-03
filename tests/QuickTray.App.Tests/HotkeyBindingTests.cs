using QuickTray.App.Core.Hotkeys;

namespace QuickTray.App.Tests;

public sealed class HotkeyBindingTests
{
    [Fact]
    public void MatchesKeyAndWheel_RespectsEnabledModifiersAndKind()
    {
        var keyBinding = new HotkeyBinding
        {
            ActionId = "giphy.toggle",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Win,
            VirtualKey = 0x43,
            Enabled = true
        };

        Assert.True(keyBinding.MatchesKey(HotkeyModifiers.Win, 0x43));
        Assert.False(keyBinding.MatchesKey(HotkeyModifiers.Ctrl, 0x43));
        Assert.False(keyBinding.MatchesWheel(HotkeyModifiers.Win, HotkeyInputKind.WheelUp));

        keyBinding.Enabled = false;
        Assert.False(keyBinding.MatchesKey(HotkeyModifiers.Win, 0x43));
    }

    [Fact]
    public void FormatDisplay_RendersReadableComboOrUnbound()
    {
        var winC = new HotkeyBinding
        {
            ActionId = "giphy.toggle",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Win,
            VirtualKey = 0x43
        };
        Assert.Equal("Win + C", winC.FormatDisplay());

        var wheel = new HotkeyBinding
        {
            ActionId = "volume.up",
            Kind = HotkeyInputKind.WheelUp,
            Modifiers = HotkeyModifiers.Shift | HotkeyModifiers.Win
        };
        Assert.Equal("Shift + Win + WheelUp", wheel.FormatDisplay());

        var unbound = new HotkeyBinding
        {
            ActionId = "volume.mute",
            Enabled = false
        };
        Assert.Equal("Unbound", unbound.FormatDisplay());
    }

    [Fact]
    public void FindConflict_DetectsDuplicateEnabledComboForDifferentAction()
    {
        var existing = new List<HotkeyBinding>
        {
            new()
            {
                ActionId = "giphy.toggle",
                Kind = HotkeyInputKind.Key,
                Modifiers = HotkeyModifiers.Win,
                VirtualKey = 0x43,
                Enabled = true
            },
            new()
            {
                ActionId = "volume.mute",
                Kind = HotkeyInputKind.Key,
                Modifiers = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt,
                VirtualKey = 0x4D,
                Enabled = false
            }
        };

        var candidateConflict = new HotkeyBinding
        {
            ActionId = "settings.open",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Win,
            VirtualKey = 0x43,
            Enabled = true
        };

        var conflict = HotkeyBinding.FindConflict(candidateConflict, existing);
        Assert.NotNull(conflict);
        Assert.Equal("giphy.toggle", conflict!.ActionId);

        // Same action updating its own binding is not a conflict
        var selfUpdate = new HotkeyBinding
        {
            ActionId = "giphy.toggle",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Win,
            VirtualKey = 0x43,
            Enabled = true
        };
        Assert.Null(HotkeyBinding.FindConflict(selfUpdate, existing));

        // Disabled existing binding does not conflict
        var matchesDisabled = new HotkeyBinding
        {
            ActionId = "settings.open",
            Kind = HotkeyInputKind.Key,
            Modifiers = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt,
            VirtualKey = 0x4D,
            Enabled = true
        };
        Assert.Null(HotkeyBinding.FindConflict(matchesDisabled, existing));
    }
}
