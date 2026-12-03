using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QuickTray.App.Core.Hotkeys;

/// <summary>
/// Low-level Win32 keyboard and mouse hook engine supporting both key combos
/// (e.g. Win+C) and mouse-wheel combos (e.g. Shift+Win+Wheel).
/// </summary>
public sealed class GlobalHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_MOUSEWHEEL = 0x020A;

    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private readonly Func<IReadOnlyList<HotkeyBinding>> _getBindings;
    private readonly Action<string> _onActionTriggered;
    private readonly Func<bool>? _isPaused;

    private LowLevelProc? _keyboardProc;
    private LowLevelProc? _mouseProc;
    private IntPtr _keyboardHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    public GlobalHookService(
        Func<IReadOnlyList<HotkeyBinding>> getBindings,
        Action<string> onActionTriggered,
        Func<bool>? isPaused = null)
    {
        _getBindings = getBindings;
        _onActionTriggered = onActionTriggered;
        _isPaused = isPaused;
    }

    public void Start()
    {
        if (_keyboardHookId != IntPtr.Zero)
            return;

        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule!;
        var moduleHandle = GetModuleHandle(module.ModuleName);

        _keyboardHookId = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
        _mouseHookId = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isPaused?.Invoke() != true && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            int vkCode = Marshal.ReadInt32(lParam);
            var mods = GetCurrentModifiers();

            foreach (var binding in _getBindings())
            {
                if (binding.MatchesKey(mods, vkCode))
                {
                    _onActionTriggered(binding.ActionId);
                    return (IntPtr)1;
                }
            }
        }

        return CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isPaused?.Invoke() != true && wParam == (IntPtr)WM_MOUSEWHEEL)
        {
            var hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            short delta = (short)((hookStruct.mouseData >> 16) & 0xFFFF);
            if (delta != 0)
            {
                var wheelKind = delta > 0 ? HotkeyInputKind.WheelUp : HotkeyInputKind.WheelDown;
                var mods = GetCurrentModifiers();

                foreach (var binding in _getBindings())
                {
                    if (binding.MatchesWheel(mods, wheelKind))
                    {
                        _onActionTriggered(binding.ActionId);
                        return (IntPtr)1;
                    }
                }
            }
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        var mods = HotkeyModifiers.None;
        if (IsKeyPressed(VK_CONTROL)) mods |= HotkeyModifiers.Ctrl;
        if (IsKeyPressed(VK_MENU)) mods |= HotkeyModifiers.Alt;
        if (IsKeyPressed(VK_SHIFT)) mods |= HotkeyModifiers.Shift;
        if (IsKeyPressed(VK_LWIN) || IsKeyPressed(VK_RWIN)) mods |= HotkeyModifiers.Win;
        return mods;
    }

    private static bool IsKeyPressed(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public void Dispose()
    {
        if (_keyboardHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }

    private delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
