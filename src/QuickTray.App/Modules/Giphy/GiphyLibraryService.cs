using System.Text.Json;
using QuickTray.App.Core.Storage;

namespace QuickTray.App.Modules.Giphy;

/// <summary>
/// Manages GIPHY favorites, collections, recent searches, and v1/v2 JSON import/export.
/// </summary>
public sealed class GiphyLibraryService
{
    private const int MaxRecentSearches = 12;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDataStore _store;

    public GiphyLibraryService(AppDataStore store)
    {
        _store = store;
        EnsureDefaultCollection();
    }

    public IReadOnlyList<GiphyGifItem> Favorites => _store.Settings.Favorites;
    public IReadOnlyList<string> RecentSearches => _store.Settings.RecentSearches;

    public GiphyCollection DefaultCollection => EnsureDefaultCollection();

    public void SyncItemFlags(IEnumerable<GiphyGifItem> items)
    {
        var favIds = new HashSet<string>(_store.Settings.Favorites.Select(f => f.Id), StringComparer.OrdinalIgnoreCase);
        var colIds = new HashSet<string>(DefaultCollection.Items.Select(c => c.Id), StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            item.IsFavorite = favIds.Contains(item.Id);
            item.IsInCollection = colIds.Contains(item.Id);
        }
    }

    public bool ToggleFavorite(GiphyGifItem item)
    {
        var existingIndex = _store.Settings.Favorites.FindIndex(f =>
            string.Equals(f.Id, item.Id, StringComparison.OrdinalIgnoreCase));

        if (existingIndex >= 0)
        {
            _store.Settings.Favorites.RemoveAt(existingIndex);
            item.IsFavorite = false;
            _store.SaveSettings();
            return false;
        }

        _store.Settings.Favorites.Insert(0, item.CloneForStorage());
        item.IsFavorite = true;
        _store.SaveSettings();
        return true;
    }

    public bool ToggleCollectionItem(GiphyGifItem item)
    {
        var collection = EnsureDefaultCollection();
        var existingIndex = collection.Items.FindIndex(c =>
            string.Equals(c.Id, item.Id, StringComparison.OrdinalIgnoreCase));

        if (existingIndex >= 0)
        {
            collection.Items.RemoveAt(existingIndex);
            item.IsInCollection = false;
            _store.SaveSettings();
            return false;
        }

        collection.Items.Insert(0, item.CloneForStorage());
        item.IsInCollection = true;
        _store.SaveSettings();
        return true;
    }

    public bool AddCustomGifUrl(string rawUrl)
    {
        var url = rawUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        var collection = EnsureDefaultCollection();
        var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)))[..12];
        var item = new GiphyGifItem
        {
            Id = id,
            Title = "Custom GIF",
            PreviewUrl = url,
            OriginalUrl = url,
            AddedAt = DateTimeOffset.UtcNow
        };

        if (!AddUniqueGif(collection.Items, item))
            return false;

        // Move newly added item to the top of My Collection
        collection.Items.Remove(item);
        collection.Items.Insert(0, item);
        _store.SaveSettings();
        return true;
    }

    public void RecordRecentSearch(string query)
    {
        var normalized = query.Trim();
        if (string.IsNullOrEmpty(normalized))
            return;

        _store.Settings.RecentSearches.RemoveAll(q =>
            string.Equals(q, normalized, StringComparison.OrdinalIgnoreCase));
        _store.Settings.RecentSearches.Insert(0, normalized);

        if (_store.Settings.RecentSearches.Count > MaxRecentSearches)
            _store.Settings.RecentSearches.RemoveRange(MaxRecentSearches, _store.Settings.RecentSearches.Count - MaxRecentSearches);

        _store.SaveSettings();
    }

    public void RecordLastPicked(GiphyGifItem item)
    {
        _store.Settings.LastPickedGifUrl = item.OriginalUrl;
        _store.SaveSettings();
    }

    public string ExportJson()
    {
        var payload = new
        {
            version = 2,
            exportedAt = DateTimeOffset.UtcNow,
            favorites = _store.Settings.Favorites,
            collections = _store.Settings.Collections,
            recentSearches = _store.Settings.RecentSearches
        };
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    public (int FavoritesAdded, int CollectionAdded, int RecentsAdded) ImportJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        int favAdded = 0;
        int colAdded = 0;
        int recentsAdded = 0;

        if (root.ValueKind == JsonValueKind.Array)
        {
            // v1 bare array export -> import into Favorites
            favAdded += MergeGifArray(root, _store.Settings.Favorites);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            if (TryGetPropertyCaseInsensitive(root, "favorites", out var favEl))
                favAdded += MergeGifArray(favEl, _store.Settings.Favorites);

            var defaultCol = EnsureDefaultCollection();
            if (TryGetPropertyCaseInsensitive(root, "collection", out var singleColEl))
                colAdded += MergeGifArray(singleColEl, defaultCol.Items);

            if (TryGetPropertyCaseInsensitive(root, "collections", out var colsEl) && colsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var colEl in colsEl.EnumerateArray())
                {
                    if (colEl.ValueKind != JsonValueKind.Object)
                        continue;

                    if (TryGetPropertyCaseInsensitive(colEl, "items", out var itemsEl))
                    {
                        var name = TryGetPropertyCaseInsensitive(colEl, "name", out var nEl) ? nEl.GetString() : null;
                        var target = FindOrCreateCollection(name);
                        colAdded += MergeGifArray(itemsEl, target.Items);
                    }
                    else
                    {
                        // v1 object entry directly inside collections array
                        if (TryParseGifEntry(colEl, out var gif) && AddUniqueGif(defaultCol.Items, gif))
                            colAdded++;
                    }
                }
            }

            if (TryGetPropertyCaseInsensitive(root, "recentSearches", out var recEl) ||
                TryGetPropertyCaseInsensitive(root, "recents", out recEl))
            {
                if (recEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in recEl.EnumerateArray())
                    {
                        var term = item.ValueKind == JsonValueKind.String ? item.GetString()?.Trim() : null;
                        if (!string.IsNullOrEmpty(term) &&
                            !_store.Settings.RecentSearches.Contains(term, StringComparer.OrdinalIgnoreCase))
                        {
                            _store.Settings.RecentSearches.Add(term);
                            recentsAdded++;
                        }
                    }

                    if (_store.Settings.RecentSearches.Count > MaxRecentSearches)
                        _store.Settings.RecentSearches.RemoveRange(MaxRecentSearches, _store.Settings.RecentSearches.Count - MaxRecentSearches);
                }
            }
        }

        _store.SaveSettings();
        return (favAdded, colAdded, recentsAdded);
    }

    private GiphyCollection EnsureDefaultCollection()
    {
        if (_store.Settings.Collections.Count == 0)
        {
            _store.Settings.Collections.Add(new GiphyCollection
            {
                Id = "default",
                Name = "My Collection"
            });
        }
        return _store.Settings.Collections[0];
    }

    private GiphyCollection FindOrCreateCollection(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return EnsureDefaultCollection();

        var existing = _store.Settings.Collections.FirstOrDefault(c =>
            string.Equals(c.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
            return existing;

        var created = new GiphyCollection
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Name = name.Trim()
        };
        _store.Settings.Collections.Add(created);
        return created;
    }

    private static int MergeGifArray(JsonElement arrayEl, List<GiphyGifItem> target)
    {
        if (arrayEl.ValueKind != JsonValueKind.Array)
            return 0;

        int added = 0;
        foreach (var el in arrayEl.EnumerateArray())
        {
            if (TryParseGifEntry(el, out var gif) && AddUniqueGif(target, gif))
                added++;
        }
        return added;
    }

    private static bool AddUniqueGif(List<GiphyGifItem> target, GiphyGifItem gif)
    {
        if (target.Any(x => string.Equals(x.Id, gif.Id, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(x.OriginalUrl, gif.OriginalUrl, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        target.Add(gif);
        return true;
    }

    private static bool TryParseGifEntry(JsonElement el, out GiphyGifItem gif)
    {
        gif = new GiphyGifItem();

        if (el.ValueKind == JsonValueKind.String)
        {
            var url = el.GetString();
            if (string.IsNullOrWhiteSpace(url))
                return false;

            gif = new GiphyGifItem
            {
                Id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)))[..12],
                Title = "Imported GIF",
                PreviewUrl = url,
                OriginalUrl = url,
                AddedAt = DateTimeOffset.UtcNow
            };
            return true;
        }

        if (el.ValueKind != JsonValueKind.Object)
            return false;

        string? id = TryGetString(el, "id");
        string? title = TryGetString(el, "title") ?? string.Empty;
        string? originalUrl = TryGetString(el, "originalUrl") ?? TryGetString(el, "gifUrl") ?? TryGetString(el, "url");
        string? previewUrl = TryGetString(el, "previewUrl") ?? TryGetString(el, "thumbUrl");

        if (string.IsNullOrWhiteSpace(originalUrl) &&
            TryGetPropertyCaseInsensitive(el, "images", out var imagesEl) &&
            imagesEl.ValueKind == JsonValueKind.Object)
        {
            if (TryGetPropertyCaseInsensitive(imagesEl, "original", out var origEl))
                originalUrl = TryGetString(origEl, "url");
            if (TryGetPropertyCaseInsensitive(imagesEl, "fixed_width", out var fwEl))
                previewUrl = TryGetString(fwEl, "url");
        }

        originalUrl ??= previewUrl;
        previewUrl ??= originalUrl;
        if (string.IsNullOrWhiteSpace(originalUrl))
            return false;

        id ??= Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(originalUrl)))[..12];

        gif = new GiphyGifItem
        {
            Id = id,
            Title = title,
            PreviewUrl = previewUrl!,
            OriginalUrl = originalUrl,
            AddedAt = DateTimeOffset.UtcNow
        };
        return true;
    }

    private static string? TryGetString(JsonElement el, string name)
        => TryGetPropertyCaseInsensitive(el, name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static bool TryGetPropertyCaseInsensitive(JsonElement el, string name, out JsonElement value)
    {
        if (el.TryGetProperty(name, out value))
            return true;

        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
