using System.Diagnostics;
using Microsoft.Win32;

namespace QuickTray.App.Core.Storage;

public interface IStartupService
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}

public interface IStartupRegistryAdapter
{
    string? GetValue(string name);
    void SetValue(string name, string value);
    void DeleteValue(string name);
}

public sealed class CurrentUserRunRegistryAdapter : IStartupRegistryAdapter
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? GetValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(name) as string;
    }

    public void SetValue(string name, string value)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void DeleteValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}

public sealed class WindowsStartupService : IStartupService
{
    private const string AppValueName = "QuickTray";
    private readonly IStartupRegistryAdapter _registry;
    private readonly string _executablePath;

    public WindowsStartupService(IStartupRegistryAdapter? registry = null, string? executablePath = null)
    {
        _registry = registry ?? new CurrentUserRunRegistryAdapter();
        _executablePath = executablePath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
    }

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_registry.GetValue(AppValueName));

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            if (!string.IsNullOrWhiteSpace(_executablePath))
                _registry.SetValue(AppValueName, $"\"{_executablePath}\"");
        }
        else
        {
            _registry.DeleteValue(AppValueName);
        }
    }
}
