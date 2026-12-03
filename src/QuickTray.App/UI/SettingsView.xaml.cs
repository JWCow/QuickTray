using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickTray.App.Core.Actions;
using QuickTray.App.Core.Hotkeys;
using QuickTray.App.Core.Storage;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using UserControl = System.Windows.Controls.UserControl;

namespace QuickTray.App.UI;

public partial class SettingsView : UserControl
{
    private AppDataStore? _store;
    private ActionRegistry? _registry;
    private IStartupService? _startupService;
    private Action? _onBack;
    private bool _isLoading;
    private HotkeyRowViewModel? _listeningRow;

    private readonly ObservableCollection<HotkeyRowViewModel> _hotkeyRows = [];

    public SettingsView()
    {
        InitializeComponent();
        HotkeysList.ItemsSource = _hotkeyRows;
    }

    public bool IsCapturingHotkey => _listeningRow is not null;

    public void Initialize(
        AppDataStore store,
        ActionRegistry registry,
        IStartupService startupService,
        Action onBack)
    {
        _store = store;
        _registry = registry;
        _startupService = startupService;
        _onBack = onBack;
        HotkeysList.ItemsSource = _hotkeyRows;
        RefreshFromStore();
    }

    public void RefreshFromStore()
    {
        if (_store is null || _registry is null || _startupService is null)
            return;

        _isLoading = true;
        try
        {
            OpenNearCursorCheck.IsChecked = _store.Settings.OpenNearCursor;
            AutoPasteCheck.IsChecked = _store.Settings.AutoPasteOnPick;
            ShowVolumeOsdCheck.IsChecked = _store.Settings.ShowVolumeOsd;
            StartupCheck.IsChecked = _startupService.IsEnabled;
            ApiKeyBox.Text = _store.Settings.GiphyApiKey;

            foreach (ComboBoxItem item in VolumeStepCombo.Items)
            {
                if (item.Tag is string tag && int.TryParse(tag, out int val) && val == _store.Settings.VolumeStepPercent)
                {
                    VolumeStepCombo.SelectedItem = item;
                    break;
                }
            }

            RebuildHotkeyRows();
        }
        finally
        {
            _isLoading = false;
        }
    }

    public bool HandlePreviewKeyDown(KeyEventArgs e)
    {
        if (_listeningRow is null || _store is null)
            return false;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            CancelListening();
            e.Handled = true;
            return true;
        }

        if (IsModifierKey(key))
        {
            e.Handled = true;
            return true;
        }

        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0)
        {
            e.Handled = true;
            return true;
        }

        var mods = GetCurrentModifiers();
        ApplyCapturedBinding(HotkeyInputKind.Key, mods, vk);
        e.Handled = true;
        return true;
    }

    public bool HandlePreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (_listeningRow is null || _store is null)
            return false;

        var kind = e.Delta > 0 ? HotkeyInputKind.WheelUp : HotkeyInputKind.WheelDown;
        var mods = GetCurrentModifiers();
        ApplyCapturedBinding(kind, mods, 0);
        e.Handled = true;
        return true;
    }

    private void ApplyCapturedBinding(HotkeyInputKind kind, HotkeyModifiers mods, int vk)
    {
        if (_listeningRow is null || _store is null)
            return;

        var candidate = new HotkeyBinding
        {
            ActionId = _listeningRow.ActionId,
            Kind = kind,
            Modifiers = mods,
            VirtualKey = vk,
            Enabled = true
        };

        var conflict = HotkeyBinding.FindConflict(candidate, _store.Hotkeys);
        if (conflict is not null)
        {
            var conflictName = _registry?.All
                .FirstOrDefault(a => string.Equals(a.Id, conflict.ActionId, StringComparison.OrdinalIgnoreCase))
                ?.DisplayName ?? conflict.ActionId;
            ShowHotkeyStatus($"Conflicts with \"{conflictName}\" ({conflict.FormatDisplay()}).");
            CancelListening();
            return;
        }

        var existing = _store.Hotkeys.FirstOrDefault(h =>
            string.Equals(h.ActionId, _listeningRow.ActionId, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            _store.Hotkeys.Add(candidate);
        }
        else
        {
            existing.Kind = kind;
            existing.Modifiers = mods;
            existing.VirtualKey = vk;
            existing.Enabled = true;
        }

        _store.SaveHotkeys();
        HideHotkeyStatus();
        _listeningRow = null;
        RebuildHotkeyRows();
    }

    private void CancelListening()
    {
        if (_listeningRow is null)
            return;

        _listeningRow = null;
        RebuildHotkeyRows();
    }

    private void RebuildHotkeyRows()
    {
        if (_store is null || _registry is null)
            return;

        _hotkeyRows.Clear();
        foreach (var action in _registry.All.OrderBy(a => a.Category).ThenBy(a => a.DisplayName))
        {
            var binding = _store.Hotkeys.FirstOrDefault(h =>
                string.Equals(h.ActionId, action.Id, StringComparison.OrdinalIgnoreCase));

            _hotkeyRows.Add(new HotkeyRowViewModel
            {
                ActionId = action.Id,
                DisplayName = action.DisplayName,
                Category = action.Category,
                BindingText = binding?.FormatDisplay() ?? "Unbound"
            });
        }
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        var mods = HotkeyModifiers.None;
        var kb = Keyboard.Modifiers;
        if ((kb & ModifierKeys.Control) != 0) mods |= HotkeyModifiers.Ctrl;
        if ((kb & ModifierKeys.Alt) != 0) mods |= HotkeyModifiers.Alt;
        if ((kb & ModifierKeys.Shift) != 0) mods |= HotkeyModifiers.Shift;
        if ((kb & ModifierKeys.Windows) != 0 ||
            Keyboard.IsKeyDown(Key.LWin) ||
            Keyboard.IsKeyDown(Key.RWin))
        {
            mods |= HotkeyModifiers.Win;
        }
        return mods;
    }

    private static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or
        Key.LWin or Key.RWin;

    private void ShowHotkeyStatus(string message)
    {
        HotkeyStatusText.Text = message;
        HotkeyStatusText.Visibility = Visibility.Visible;
    }

    private void HideHotkeyStatus()
    {
        HotkeyStatusText.Visibility = Visibility.Collapsed;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        CancelListening();
        _onBack?.Invoke();
    }

    private void SettingCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _store is null)
            return;

        _store.Settings.OpenNearCursor = OpenNearCursorCheck.IsChecked == true;
        _store.Settings.AutoPasteOnPick = AutoPasteCheck.IsChecked == true;
        _store.Settings.ShowVolumeOsd = ShowVolumeOsdCheck.IsChecked == true;
        _store.SaveSettings();
    }

    private void StartupCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _startupService is null)
            return;

        _startupService.SetEnabled(StartupCheck.IsChecked == true);
    }

    private void SaveApiKey_Click(object sender, RoutedEventArgs e)
    {
        if (_store is null)
            return;

        _store.Settings.GiphyApiKey = ApiKeyBox.Text.Trim();
        _store.SaveSettings();
    }

    private void VolumeStepCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _store is null)
            return;

        if (VolumeStepCombo.SelectedItem is ComboBoxItem { Tag: string tag } &&
            int.TryParse(tag, out int step))
        {
            _store.Settings.VolumeStepPercent = step;
            _store.SaveSettings();
        }
    }

    private void BindHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: HotkeyRowViewModel row })
            return;

        HideHotkeyStatus();
        RebuildHotkeyRows();
        _listeningRow = _hotkeyRows.FirstOrDefault(r => r.ActionId == row.ActionId);
        if (_listeningRow is not null)
            _listeningRow.BindingText = "Press combo (Esc)...";
    }

    private void ClearHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_store is null || sender is not FrameworkElement { DataContext: HotkeyRowViewModel row })
            return;

        CancelListening();
        var existing = _store.Hotkeys.FirstOrDefault(h =>
            string.Equals(h.ActionId, row.ActionId, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Enabled = false;
            existing.VirtualKey = 0;
            _store.SaveHotkeys();
        }

        HideHotkeyStatus();
        RebuildHotkeyRows();
    }

    private void ResetHotkeys_Click(object sender, RoutedEventArgs e)
    {
        if (_store is null)
            return;

        CancelListening();
        _store.ResetHotkeysToDefaults();
        HideHotkeyStatus();
        RebuildHotkeyRows();
    }

    private sealed class HotkeyRowViewModel : INotifyPropertyChanged
    {
        private string _bindingText = string.Empty;

        public string ActionId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;

        public string BindingText
        {
            get => _bindingText;
            set
            {
                if (_bindingText == value) return;
                _bindingText = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BindingText)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
