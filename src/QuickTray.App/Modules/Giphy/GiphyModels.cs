using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace QuickTray.App.Modules.Giphy;

public enum GiphyTab
{
    Explore = 0,
    GifIdeas = 1,
    Favorites = 2,
    Collection = 3
}

public sealed class GiphyGifItem : INotifyPropertyChanged
{
    private bool _isFavorite;
    private bool _isInCollection;
    private bool _isSelected;
    private string? _activePreviewUrl;
    private double _displayHeight = 128;

    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string PreviewUrl { get; set; } = string.Empty;
    public string OriginalUrl { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTimeOffset? AddedAt { get; set; }

    [JsonIgnore]
    public string? ActivePreviewUrl
    {
        get => _activePreviewUrl;
        set
        {
            if (_activePreviewUrl == value) return;
            _activePreviewUrl = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public double DisplayHeight
    {
        get => _displayHeight;
        set
        {
            if (Math.Abs(_displayHeight - value) < 0.5) return;
            _displayHeight = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public int ColumnIndex { get; set; }

    [JsonIgnore]
    public double TopOffset { get; set; }

    [JsonIgnore]
    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (_isFavorite == value) return;
            _isFavorite = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public bool IsInCollection
    {
        get => _isInCollection;
        set
        {
            if (_isInCollection == value) return;
            _isInCollection = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public GiphyGifItem CloneForStorage() => new()
    {
        Id = Id,
        Title = Title,
        PreviewUrl = PreviewUrl,
        OriginalUrl = OriginalUrl,
        Width = Width,
        Height = Height,
        AddedAt = AddedAt ?? DateTimeOffset.UtcNow
    };
}

public sealed class GiphyCollection
{
    public string Id { get; set; } = "default";
    public string Name { get; set; } = "My Collection";
    public List<GiphyGifItem> Items { get; set; } = [];
}

public sealed class MasonryColumnViewModel
{
    public System.Collections.ObjectModel.ObservableCollection<GiphyGifItem> Items { get; } = [];
}
