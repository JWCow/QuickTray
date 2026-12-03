using System.Net.Http;
using System.Text.Json;
using QuickTray.App.Core.Storage;

namespace QuickTray.App.Modules.Giphy;

public sealed class GiphyPageResult
{
    public IReadOnlyList<GiphyGifItem> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Offset { get; init; }
    public bool HasMore => Offset + Items.Count < TotalCount;
}

public sealed class GiphyApiException(string message, bool isAuthError = false) : Exception(message)
{
    public bool IsAuthError { get; } = isAuthError;
}

public sealed class GiphyApiClient
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(12)
    };

    private const string BaseUrl = "https://api.giphy.com/v1/gifs";
    private const string DefaultSharedApiKey = "GlVGYHkr3WSBnllca54iNt0yFbjz7L65";
    private readonly AppDataStore _store;

    public GiphyApiClient(AppDataStore store)
    {
        _store = store;
    }

    public string ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(_store.Settings.GiphyApiKey))
            return _store.Settings.GiphyApiKey.Trim();

        var envKey = Environment.GetEnvironmentVariable("GIPHY_API_KEY");
        return string.IsNullOrWhiteSpace(envKey) ? DefaultSharedApiKey : envKey.Trim();
    }

    public bool HasApiKey => !string.IsNullOrEmpty(ResolveApiKey());

    public Task<GiphyPageResult> GetTrendingAsync(int offset = 0, int limit = 24, CancellationToken ct = default)
    {
        var apiKey = RequireApiKey();
        var url = $"{BaseUrl}/trending?api_key={Uri.EscapeDataString(apiKey)}&limit={limit}&offset={offset}&rating=pg-13";
        return FetchPageAsync(url, offset, ct);
    }

    public Task<GiphyPageResult> SearchAsync(string query, int offset = 0, int limit = 24, CancellationToken ct = default)
    {
        var apiKey = RequireApiKey();
        var url = $"{BaseUrl}/search?api_key={Uri.EscapeDataString(apiKey)}&q={Uri.EscapeDataString(query)}&limit={limit}&offset={offset}&rating=pg-13&lang=en";
        return FetchPageAsync(url, offset, ct);
    }

    private string RequireApiKey()
    {
        var key = ResolveApiKey();
        if (string.IsNullOrEmpty(key))
            throw new GiphyApiException("GIPHY API key is not configured.", isAuthError: true);
        return key;
    }

    private static async Task<GiphyPageResult> FetchPageAsync(string url, int offset, CancellationToken ct)
    {
        using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
        if ((int)response.StatusCode is 401 or 403)
            throw new GiphyApiException("Invalid or unauthorized GIPHY API key.", isAuthError: true);

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

        var items = new List<GiphyGifItem>();
        if (doc.RootElement.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var itemEl in dataEl.EnumerateArray())
            {
                var parsed = ParseGifElement(itemEl);
                if (parsed is not null)
                    items.Add(parsed);
            }
        }

        int totalCount = items.Count;
        if (doc.RootElement.TryGetProperty("pagination", out var pageEl) &&
            pageEl.TryGetProperty("total_count", out var totalEl) &&
            totalEl.TryGetInt32(out var tc))
        {
            totalCount = tc;
        }

        return new GiphyPageResult
        {
            Items = items,
            TotalCount = totalCount,
            Offset = offset
        };
    }

    private static GiphyGifItem? ParseGifElement(JsonElement el)
    {
        var id = el.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(id))
            return null;

        var title = el.TryGetProperty("title", out var titleEl) ? titleEl.GetString() ?? string.Empty : string.Empty;

        string previewUrl = string.Empty;
        string originalUrl = string.Empty;
        int width = 200;
        int height = 150;

        if (el.TryGetProperty("images", out var imagesEl) && imagesEl.ValueKind == JsonValueKind.Object)
        {
            // Prefer fixed_width (or fixed_width_small) for low-RAM smooth scrolling
            if (TryGetImageInfo(imagesEl, "fixed_width", out var fwUrl, out var fwW, out var fwH))
            {
                previewUrl = fwUrl;
                width = fwW;
                height = fwH;
            }
            else if (TryGetImageInfo(imagesEl, "fixed_width_small", out var fwsUrl, out var fwsW, out var fwsH))
            {
                previewUrl = fwsUrl;
                width = fwsW;
                height = fwsH;
            }

            if (TryGetImageInfo(imagesEl, "original", out var origUrl, out _, out _))
            {
                originalUrl = origUrl;
            }
        }

        if (string.IsNullOrEmpty(originalUrl))
            originalUrl = previewUrl;
        if (string.IsNullOrEmpty(previewUrl))
            previewUrl = originalUrl;
        if (string.IsNullOrEmpty(previewUrl))
            return null;

        return new GiphyGifItem
        {
            Id = id,
            Title = title,
            PreviewUrl = previewUrl,
            OriginalUrl = originalUrl,
            Width = width,
            Height = height
        };
    }

    private static bool TryGetImageInfo(JsonElement imagesEl, string key, out string url, out int width, out int height)
    {
        url = string.Empty;
        width = 200;
        height = 150;

        if (!imagesEl.TryGetProperty(key, out var node) || node.ValueKind != JsonValueKind.Object)
            return false;

        if (!node.TryGetProperty("url", out var urlEl))
            return false;

        var rawUrl = urlEl.GetString();
        if (string.IsNullOrWhiteSpace(rawUrl))
            return false;

        url = rawUrl;
        if (node.TryGetProperty("width", out var wEl) && int.TryParse(wEl.GetString(), out var w) && w > 0)
            width = w;
        if (node.TryGetProperty("height", out var hEl) && int.TryParse(hEl.GetString(), out var h) && h > 0)
            height = h;

        return true;
    }
}

