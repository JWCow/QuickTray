namespace QuickTray.App.Core.Actions;

/// <summary>
/// A modular action that can be triggered by any hotkey or tray menu item.
/// </summary>
public interface IToolAction
{
    string Id { get; }
    string DisplayName { get; }
    string Category { get; }
    void Execute();
}

/// <summary>
/// Central registry of all bindable actions across QuickTray modules.
/// </summary>
public sealed class ActionRegistry
{
    private readonly Dictionary<string, IToolAction> _actions = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<IToolAction> All => _actions.Values;

    public void Register(IToolAction action)
    {
        _actions[action.Id] = action;
    }

    public bool TryExecute(string actionId)
    {
        if (_actions.TryGetValue(actionId, out var action))
        {
            action.Execute();
            return true;
        }

        return false;
    }
}

public sealed class DelegateToolAction(string id, string displayName, string category, Action handler) : IToolAction
{
    public string Id { get; } = id;
    public string DisplayName { get; } = displayName;
    public string Category { get; } = category;

    public void Execute() => handler();
}
