using System.Collections.Specialized;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using QuickTray.App.Core.Storage;
using Clipboard = System.Windows.Clipboard;

namespace QuickTray.App.Modules.Giphy;

/// <summary>
/// Copies GIF URLs or raw GIF files to the clipboard, restores the previous foreground window,
/// and optionally sends Ctrl+V to auto-paste.
/// </summary>
public sealed class ClipboardPasteService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly AppDataStore _store;
    private readonly string _cacheDirectory;
    private IntPtr _previousForegroundWindow;

    public ClipboardPasteService(AppDataStore store)
    {
        _store = store;
        _cacheDirectory = Path.Combine(Path.GetTempPath(), "QuickTray", "gif_cache");
        Directory.CreateDirectory(_cacheDirectory);
    }

    public void CaptureForegroundWindow()
    {
        _previousForegroundWindow = GetForegroundWindow();
    }

    public Task CopyGifUrlAndMaybePasteAsync(GiphyGifItem item, Action hideFlyout)
        => CopyUrlAndMaybePasteAsync(item.OriginalUrl, hideFlyout);

    public async Task CopyUrlAndMaybePasteAsync(string url, Action? hideFlyout)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        SetClipboardWithRetry(() => Clipboard.SetText(url));
        hideFlyout?.Invoke();

        if (_store.Settings.AutoPasteOnPick)
            await RestoreAndPasteAsync().ConfigureAwait(false);
    }

    public async Task CopyRawGifFileAndMaybePasteAsync(GiphyGifItem item, Action hideFlyout, CancellationToken ct = default)
    {
        var safeId = string.Concat(item.Id.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
        if (string.IsNullOrEmpty(safeId))
            safeId = Guid.NewGuid().ToString("N")[..12];

        var filePath = Path.Combine(_cacheDirectory, $"{safeId}.gif");
        if (!File.Exists(filePath) || new FileInfo(filePath).Length == 0)
        {
            var bytes = await Http.GetByteArrayAsync(item.OriginalUrl, ct).ConfigureAwait(false);
            await File.WriteAllBytesAsync(filePath, bytes, ct).ConfigureAwait(false);
        }

        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var files = new StringCollection { filePath };
            SetClipboardWithRetry(() => Clipboard.SetFileDropList(files));
            hideFlyout();
        });

        if (_store.Settings.AutoPasteOnPick)
            await RestoreAndPasteAsync().ConfigureAwait(false);
    }

    private async Task RestoreAndPasteAsync()
    {
        if (_previousForegroundWindow != IntPtr.Zero && IsWindow(_previousForegroundWindow))
        {
            SetForegroundWindow(_previousForegroundWindow);
            await Task.Delay(75).ConfigureAwait(false);
        }

        SendCtrlV();
    }

    private static void SetClipboardWithRetry(Action action)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (COMException) when (attempt < 4)
            {
                Thread.Sleep(25);
            }
        }
    }

    private static void SendCtrlV()
    {
        const ushort vkControl = 0x11;
        const ushort vkV = 0x56;

        var inputs = new INPUT[]
        {
            MakeKeyInput(vkControl, keyUp: false),
            MakeKeyInput(vkV, keyUp: false),
            MakeKeyInput(vkV, keyUp: true),
            MakeKeyInput(vkControl, keyUp: true)
        };

        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT MakeKeyInput(ushort vk, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = vk,
                wScan = 0,
                dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                time = 0,
                dwExtraInfo = IntPtr.Zero
            }
        }
    };

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MOUSEINPUT mi;
        [FieldOffset(0)]
        public KEYBDINPUT ki;
        [FieldOffset(0)]
        public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamR;
    }
}
