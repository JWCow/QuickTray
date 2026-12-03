using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using QuickTray.App.Core.Storage;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

namespace QuickTray.App.Modules.Giphy;

public partial class GiphyPickerView : UserControl
{
    private static readonly string[] IdeaChips =
    [
        "Trending", "Reactions", "Celebrate", "Laugh", "Agree", "Mind Blown", "Facepalm", "Thumbs Up"
    ];

    private AppDataStore? _store;
    private GiphyLibraryService? _library;
    private GiphyApiClient? _apiClient;
    private ClipboardPasteService? _clipboardService;
    private TextBox? _searchBox;
    private Action? _hideFlyout;
    private Action<GiphyTab>? _onTabChanged;

    private readonly ObservableCollection<MasonryColumnViewModel> _columnsList = [];
    private readonly List<GiphyGifItem> _flatItems = [];
    private readonly DispatcherTimer _searchDebounce;
    private CancellationTokenSource? _loadCts;

    private GiphyTab _currentTab = GiphyTab.Explore;
    private string _activeIdeaTopic = "Trending";
    private GiphyGifItem? _selectedItem;
    private int _columns = 2;
    private int _nextOffset;
    private bool _hasMore;
    private bool _isLoading;
    private bool _hasLoadedOnce;

    public GiphyPickerView()
    {
        InitializeComponent();
        MasonryColumnsControl.ItemsSource = _columnsList;

        _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _searchDebounce.Tick += async (_, _) =>
        {
            _searchDebounce.Stop();
            await LoadCurrentTabAsync(reset: true);
        };

        SizeChanged += (_, e) =>
        {
            int newCols = e.NewSize.Width >= 500 ? 3 : 2;
            if (newCols != _columns || _flatItems.Count > 0)
            {
                _columns = newCols;
                RebuildMasonryLayout();
            }
        };
    }

    public GiphyTab CurrentTab => _currentTab;

    public void Initialize(
        AppDataStore store,
        GiphyLibraryService library,
        GiphyApiClient apiClient,
        ClipboardPasteService clipboardService,
        TextBox searchBox,
        Action hideFlyout,
        Action<GiphyTab> onTabChanged)
    {
        _store = store;
        _library = library;
        _apiClient = apiClient;
        _clipboardService = clipboardService;
        _searchBox = searchBox;
        _hideFlyout = hideFlyout;
        _onTabChanged = onTabChanged;

        AutoPasteCheckBox.IsChecked = _store.Settings.AutoPasteOnPick;
        _searchBox.TextChanged += SearchBox_TextChanged;
    }

    public async void OnFlyoutShown()
    {
        if (_store is not null)
            AutoPasteCheckBox.IsChecked = _store.Settings.AutoPasteOnPick;

        if (!_hasLoadedOnce)
        {
            _hasLoadedOnce = true;
            await LoadCurrentTabAsync(reset: true);
        }
        else
        {
            RefreshChips();
            bool shouldReloadForNewKey = _apiClient?.HasApiKey == true &&
                                         ApiKeyBanner.Visibility == Visibility.Visible &&
                                         _currentTab is GiphyTab.Explore or GiphyTab.GifIdeas;
            if (shouldReloadForNewKey || _currentTab is GiphyTab.Favorites or GiphyTab.Collection)
                await LoadCurrentTabAsync(reset: true);
            else
                UpdateViewportAnimations();
        }
    }

    public async void SelectTab(GiphyTab tab)
    {
        if (_currentTab == tab && _hasLoadedOnce)
            return;

        _currentTab = tab;
        _onTabChanged?.Invoke(tab);
        GifScrollViewer.ScrollToVerticalOffset(0);
        await LoadCurrentTabAsync(reset: true);
    }

    public bool HandlePreviewKeyDown(KeyEventArgs e)
    {
        if (_searchBox is null)
            return false;

        var mods = Keyboard.Modifiers;

        // Alt+1..4 switches tabs
        if ((mods & ModifierKeys.Alt) != 0)
        {
            var tab = e.SystemKey switch
            {
                Key.D1 or Key.NumPad1 => GiphyTab.Explore,
                Key.D2 or Key.NumPad2 => GiphyTab.GifIdeas,
                Key.D3 or Key.NumPad3 => GiphyTab.Favorites,
                Key.D4 or Key.NumPad4 => GiphyTab.Collection,
                _ => (GiphyTab?)null
            };

            if (tab.HasValue)
            {
                SelectTab(tab.Value);
                e.Handled = true;
                return true;
            }
        }

        // Ctrl+Tab / Ctrl+Shift+Tab cycles tabs
        if (e.Key == Key.Tab && (mods & ModifierKeys.Control) != 0)
        {
            int dir = (mods & ModifierKeys.Shift) != 0 ? -1 : 1;
            int next = ((int)_currentTab + dir + 4) % 4;
            SelectTab((GiphyTab)next);
            e.Handled = true;
            return true;
        }

        // Ctrl+D toggles favorite on selected GIF
        if (e.Key == Key.D && (mods & ModifierKeys.Control) != 0)
        {
            ToggleSelectedFavorite();
            e.Handled = true;
            return true;
        }

        // F toggles favorite when search box is not focused
        if (e.Key == Key.F && mods == ModifierKeys.None && !_searchBox.IsKeyboardFocused)
        {
            ToggleSelectedFavorite();
            e.Handled = true;
            return true;
        }

        // Arrow navigation across Masonry columns
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            bool allowHorizontal = !_searchBox.IsKeyboardFocused || string.IsNullOrEmpty(_searchBox.Text);
            if (e.Key is Key.Up or Key.Down || allowHorizontal)
            {
                MoveSelection(e.Key);
                e.Handled = true;
                return true;
            }
        }

        // Enter / Shift+Enter picks selected GIF (skip if typing a custom URL in AddUrlInput)
        if (e.Key == Key.Enter && !AddUrlInput.IsKeyboardFocused && _selectedItem is not null)
        {
            bool rawFile = (mods & ModifierKeys.Shift) != 0;
            _ = PickGifAsync(_selectedItem, rawFile);
            e.Handled = true;
            return true;
        }

        // Type anywhere to search (routes to Explore, unless typing in AddUrlInput or ApiKeyInput)
        if (!_searchBox.IsKeyboardFocused &&
            !AddUrlInput.IsKeyboardFocused &&
            !ApiKeyInput.IsKeyboardFocused &&
            mods is ModifierKeys.None or ModifierKeys.Shift &&
            IsSearchableKey(e.Key))
        {
            _searchBox.Focus();
            Keyboard.Focus(_searchBox);
        }

        return false;
    }

    private static bool IsSearchableKey(Key key) =>
        (key >= Key.A && key <= Key.Z) ||
        (key >= Key.D0 && key <= Key.D9) ||
        (key >= Key.NumPad0 && key <= Key.NumPad9) ||
        key == Key.Back ||
        key == Key.Space;

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_searchBox?.Text) && _currentTab != GiphyTab.Explore)
        {
            _currentTab = GiphyTab.Explore;
            _onTabChanged?.Invoke(GiphyTab.Explore);
            GifScrollViewer.ScrollToVerticalOffset(0);
        }

        RefreshChips();
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    private async Task LoadCurrentTabAsync(bool reset)
    {
        if (_apiClient is null || _library is null || _searchBox is null)
            return;

        if (reset)
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = new CancellationTokenSource();
            _nextOffset = 0;
            _hasMore = false;
            _flatItems.Clear();
            SelectItem(null);
            RebuildMasonryLayout();
        }

        var ct = _loadCts?.Token ?? CancellationToken.None;
        RefreshChips();

        // Favorites & My Collection always show all saved items (ignoring Explore search text)
        if (_currentTab is GiphyTab.Favorites or GiphyTab.Collection)
        {
            ApiKeyBanner.Visibility = Visibility.Collapsed;
            var source = _currentTab == GiphyTab.Favorites
                ? _library.Favorites
                : _library.DefaultCollection.Items;

            _library.SyncItemFlags(source);
            _flatItems.AddRange(source);
            RebuildMasonryLayout();
            SelectItem(_flatItems.FirstOrDefault());

            EmptyStateText.Text = _currentTab == GiphyTab.Favorites
                ? "No favorites yet. Press F or click ★ on any GIF."
                : "Your collection is empty. Click + on any GIF to save it here.";
            EmptyStateText.Visibility = _flatItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = $"{_flatItems.Count} GIFs";
            return;
        }

        if (!_apiClient.HasApiKey)
        {
            ApiKeyBanner.Visibility = Visibility.Visible;
            EmptyStateText.Text = "Add your GIPHY API key above to browse and search GIFs.";
            EmptyStateText.Visibility = Visibility.Visible;
            StatusText.Text = "API key required";
            return;
        }

        ApiKeyBanner.Visibility = Visibility.Collapsed;
        if (_isLoading)
            return;

        _isLoading = true;
        if (reset)
        {
            EmptyStateText.Text = "Loading GIFs...";
            EmptyStateText.Visibility = Visibility.Visible;
        }

        try
        {
            GiphyPageResult page;
            if (_currentTab == GiphyTab.GifIdeas)
            {
                page = string.Equals(_activeIdeaTopic, "Trending", StringComparison.OrdinalIgnoreCase)
                    ? await _apiClient.GetTrendingAsync(_nextOffset, 24, ct)
                    : await _apiClient.SearchAsync(_activeIdeaTopic, _nextOffset, 24, ct);
            }
            else
            {
                string query = _searchBox.Text.Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    if (reset)
                        _library.RecordRecentSearch(query);
                    page = await _apiClient.SearchAsync(query, _nextOffset, 24, ct);
                }
                else
                {
                    page = await _apiClient.GetTrendingAsync(_nextOffset, 24, ct);
                }
            }

            if (ct.IsCancellationRequested)
                return;

            _library.SyncItemFlags(page.Items);
            int previousCount = _flatItems.Count;
            _flatItems.AddRange(page.Items);
            _nextOffset = page.Offset + page.Items.Count;
            _hasMore = page.HasMore;

            RebuildMasonryLayout();
            if ((reset || previousCount == 0) && _flatItems.Count > 0)
                SelectItem(_flatItems[0]);

            EmptyStateText.Text = "No GIFs found.";
            EmptyStateText.Visibility = _flatItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = $"{_flatItems.Count} GIFs • Enter: Copy URL • Shift+Enter: Raw GIF • F: Favorite";
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer search
        }
        catch (GiphyApiException ex) when (ex.IsAuthError)
        {
            ApiKeyBanner.Visibility = Visibility.Visible;
            EmptyStateText.Text = ex.Message;
            EmptyStateText.Visibility = Visibility.Visible;
            StatusText.Text = "Invalid API key";
        }
        catch (Exception ex)
        {
            EmptyStateText.Text = $"Could not load GIFs: {ex.Message}";
            EmptyStateText.Visibility = _flatItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = "Network error";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void RefreshChips()
    {
        if (_library is null || _searchBox is null)
            return;

        AddUrlBar.Visibility = _currentTab == GiphyTab.Collection
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_currentTab == GiphyTab.GifIdeas)
        {
            ChipsBar.ItemsSource = IdeaChips;
            ChipsBar.Visibility = Visibility.Visible;
            return;
        }

        if (_currentTab == GiphyTab.Explore &&
            string.IsNullOrWhiteSpace(_searchBox.Text) &&
            _library.RecentSearches.Count > 0)
        {
            ChipsBar.ItemsSource = _library.RecentSearches.ToList();
            ChipsBar.Visibility = Visibility.Visible;
            return;
        }

        ChipsBar.ItemsSource = null;
        ChipsBar.Visibility = Visibility.Collapsed;
    }

    private void RebuildMasonryLayout()
    {
        while (_columnsList.Count < _columns)
            _columnsList.Add(new MasonryColumnViewModel());
        while (_columnsList.Count > _columns)
            _columnsList.RemoveAt(_columnsList.Count - 1);

        foreach (var col in _columnsList)
            col.Items.Clear();

        double availableWidth = GifScrollViewer.ViewportWidth > 40
            ? GifScrollViewer.ViewportWidth
            : Math.Max(300, ActualWidth - 20);
        double colWidth = Math.Max(100, (availableWidth / _columns) - 8);
        var colHeights = new double[_columns];

        foreach (var item in _flatItems)
        {
            int targetCol = 0;
            for (int c = 1; c < _columns; c++)
            {
                if (colHeights[c] < colHeights[targetCol])
                    targetCol = c;
            }

            double aspect = (item.Width > 0 && item.Height > 0)
                ? (double)item.Height / item.Width
                : 0.75;
            double displayHeight = Math.Clamp(colWidth * aspect, 72, 320);

            item.DisplayHeight = displayHeight;
            item.ColumnIndex = targetCol;
            item.TopOffset = colHeights[targetCol];

            _columnsList[targetCol].Items.Add(item);
            colHeights[targetCol] += displayHeight + 6;
        }

        UpdateViewportAnimations();
    }

    private void UpdateViewportAnimations()
    {
        double viewTop = GifScrollViewer.VerticalOffset;
        double viewHeight = GifScrollViewer.ViewportHeight > 0 ? GifScrollViewer.ViewportHeight : 520;
        double minY = viewTop - viewHeight;
        double maxY = viewTop + viewHeight * 2;

        foreach (var item in _flatItems)
        {
            bool inWindow = item.TopOffset + item.DisplayHeight >= minY && item.TopOffset <= maxY;
            item.ActivePreviewUrl = inWindow ? item.PreviewUrl : null;
        }
    }

    private void MoveSelection(Key key)
    {
        if (_flatItems.Count == 0)
            return;

        if (_selectedItem is null)
        {
            SelectItem(_flatItems[0]);
            return;
        }

        int colIdx = Math.Clamp(_selectedItem.ColumnIndex, 0, _columnsList.Count - 1);
        var currentCol = _columnsList[colIdx].Items;
        int posInCol = currentCol.IndexOf(_selectedItem);

        GiphyGifItem? target = null;
        switch (key)
        {
            case Key.Up:
                if (posInCol > 0)
                    target = currentCol[posInCol - 1];
                break;

            case Key.Down:
                if (posInCol >= 0 && posInCol < currentCol.Count - 1)
                    target = currentCol[posInCol + 1];
                break;

            case Key.Left:
            case Key.Right:
                int nextColIdx = key == Key.Left ? colIdx - 1 : colIdx + 1;
                if (nextColIdx >= 0 && nextColIdx < _columnsList.Count && _columnsList[nextColIdx].Items.Count > 0)
                {
                    double currentMidY = _selectedItem.TopOffset + _selectedItem.DisplayHeight / 2;
                    target = _columnsList[nextColIdx].Items
                        .OrderBy(item => Math.Abs((item.TopOffset + item.DisplayHeight / 2) - currentMidY))
                        .First();
                }
                break;
        }

        if (target is not null)
            SelectItem(target);
    }

    private void SelectItem(GiphyGifItem? item)
    {
        if (_selectedItem is not null)
            _selectedItem.IsSelected = false;

        _selectedItem = item;
        if (_selectedItem is not null)
        {
            _selectedItem.IsSelected = true;
            double viewTop = GifScrollViewer.VerticalOffset;
            double viewHeight = GifScrollViewer.ViewportHeight > 0 ? GifScrollViewer.ViewportHeight : 480;
            double itemTop = _selectedItem.TopOffset;
            double itemBottom = itemTop + _selectedItem.DisplayHeight + 16;

            if (itemTop < viewTop)
                GifScrollViewer.ScrollToVerticalOffset(itemTop);
            else if (itemBottom > viewTop + viewHeight)
                GifScrollViewer.ScrollToVerticalOffset(itemBottom - viewHeight);
        }
    }

    private void ToggleSelectedFavorite()
    {
        if (_library is null || _selectedItem is null)
            return;

        bool added = _library.ToggleFavorite(_selectedItem);
        StatusText.Text = added ? "Added to Favorites ★" : "Removed from Favorites";

        if (_currentTab == GiphyTab.Favorites && !added)
            _ = LoadCurrentTabAsync(reset: true);
    }

    private async Task PickGifAsync(GiphyGifItem item, bool rawFile)
    {
        if (_clipboardService is null || _library is null || _hideFlyout is null)
            return;

        _library.RecordLastPicked(item);

        try
        {
            if (rawFile)
            {
                StatusText.Text = "Downloading raw GIF...";
                await _clipboardService.CopyRawGifFileAndMaybePasteAsync(item, _hideFlyout);
                StatusText.Text = "Copied raw GIF file";
            }
            else
            {
                await _clipboardService.CopyGifUrlAndMaybePasteAsync(item, _hideFlyout);
                StatusText.Text = "Copied GIF URL";
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Copy failed: {ex.Message}";
        }
    }

    private void GifTile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GiphyGifItem item })
        {
            SelectItem(item);
            bool rawFile = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            _ = PickGifAsync(item, rawFile);
        }
    }

    private void FavTileButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_library is not null && sender is FrameworkElement { DataContext: GiphyGifItem item })
        {
            bool added = _library.ToggleFavorite(item);
            StatusText.Text = added ? "Added to Favorites ★" : "Removed from Favorites";
            if (_currentTab == GiphyTab.Favorites && !added)
                _ = LoadCurrentTabAsync(reset: true);
        }
    }

    private void ColTileButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_library is not null && sender is FrameworkElement { DataContext: GiphyGifItem item })
        {
            bool added = _library.ToggleCollectionItem(item);
            StatusText.Text = added ? "Added to My Collection ✓" : "Removed from My Collection";
            if (_currentTab == GiphyTab.Collection && !added)
                _ = LoadCurrentTabAsync(reset: true);
        }
    }

    private void CopyUrlTileButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: GiphyGifItem item })
            _ = PickGifAsync(item, rawFile: false);
    }

    private void CopyRawTileButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: GiphyGifItem item })
            _ = PickGifAsync(item, rawFile: true);
    }

    private void ChipButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Content is not string term)
            return;

        if (_currentTab == GiphyTab.GifIdeas)
        {
            _activeIdeaTopic = term;
            GifScrollViewer.ScrollToVerticalOffset(0);
            _ = LoadCurrentTabAsync(reset: true);
            return;
        }

        if (_searchBox is null)
            return;

        _searchBox.Text = term;
        _searchBox.CaretIndex = term.Length;
    }

    private void AddUrlButton_Click(object sender, RoutedEventArgs e)
        => SubmitCustomUrl();

    private void AddUrlInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SubmitCustomUrl();
            e.Handled = true;
        }
    }

    private void SubmitCustomUrl()
    {
        if (_library is null)
            return;

        var url = AddUrlInput.Text.Trim();
        if (string.IsNullOrEmpty(url))
            return;

        if (_library.AddCustomGifUrl(url))
        {
            AddUrlInput.Clear();
            StatusText.Text = "Added custom GIF to My Collection ✓";
            _ = LoadCurrentTabAsync(reset: true);
        }
        else
        {
            StatusText.Text = "Enter a valid http/https GIF URL (or already in collection)";
        }
    }

    private void SaveApiKey_Click(object sender, RoutedEventArgs e)
    {
        if (_store is null)
            return;

        var key = ApiKeyInput.Text.Trim();
        if (string.IsNullOrEmpty(key))
            return;

        _store.Settings.GiphyApiKey = key;
        _store.SaveSettings();
        ApiKeyInput.Clear();
        _ = LoadCurrentTabAsync(reset: true);
    }

    private async void GifScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        UpdateViewportAnimations();

        if (_isLoading || !_hasMore || _currentTab is GiphyTab.Favorites or GiphyTab.Collection)
            return;

        if (e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 120 && e.ExtentHeight > 0)
            await LoadCurrentTabAsync(reset: false);
    }

    private void AutoPasteCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_store is null)
            return;

        _store.Settings.AutoPasteOnPick = AutoPasteCheckBox.IsChecked == true;
        _store.SaveSettings();
    }

    private void ImportJson_Click(object sender, RoutedEventArgs e)
    {
        if (_library is null)
            return;

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import QuickTray / GIPHYKEYBOARD JSON",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            var json = File.ReadAllText(dialog.FileName);
            var (fav, col, rec) = _library.ImportJson(json);
            StatusText.Text = $"Imported +{fav} favorites, +{col} collection, +{rec} recents";
            _ = LoadCurrentTabAsync(reset: true);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Import failed: {ex.Message}";
        }
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (_library is null)
            return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export QuickTray GIPHY Data",
            Filter = "JSON files (*.json)|*.json",
            FileName = $"quicktray-giphy-export-{DateTime.Now:yyyyMMdd}.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            File.WriteAllText(dialog.FileName, _library.ExportJson());
            StatusText.Text = "Exported JSON successfully";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Export failed: {ex.Message}";
        }
    }
}
