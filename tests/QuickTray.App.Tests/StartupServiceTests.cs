using QuickTray.App.Core.Storage;

namespace QuickTray.App.Tests;

public sealed class StartupServiceTests
{
    private sealed class InMemoryStartupRegistry : IStartupRegistryAdapter
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

        public string? GetValue(string name) => _values.TryGetValue(name, out var val) ? val : null;
        public void SetValue(string name, string value) => _values[name] = value;
        public void DeleteValue(string name) => _values.Remove(name);
    }

    [Fact]
    public void SetEnabled_WritesAndRemovesStartupEntry()
    {
        var adapter = new InMemoryStartupRegistry();
        IStartupService service = new WindowsStartupService(adapter, @"C:\Program Files\QuickTray\QuickTray.exe");

        Assert.False(service.IsEnabled);

        service.SetEnabled(true);
        Assert.True(service.IsEnabled);
        Assert.Equal("\"C:\\Program Files\\QuickTray\\QuickTray.exe\"", adapter.GetValue("QuickTray"));

        service.SetEnabled(false);
        Assert.False(service.IsEnabled);
        Assert.Null(adapter.GetValue("QuickTray"));
    }
}
