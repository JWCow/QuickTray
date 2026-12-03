using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using QuickTray.App.Core.Storage;
using QuickTray.App.Modules.Giphy;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace QuickTray.App.UI;

public partial class FlyoutWindow : Window
{
    private readonly AppDataStore _store;
    private readonly ClipboardPasteService _clipboardService;
    private bool _isPinned;

    public FlyoutWindow(AppDataStore store)
    {
        _store = store;
        _clipboardService = new ClipboardPasteService(store);
        InitializeComponent();

        var library = new GiphyLibraryService(store);
        var apiClient = new GiphyApiClient(store);
        GiphyView.Initialize(
            store,
            library,
            apiClient,
            _clipboardService,
            SearchBox,
            HideFlyout,
            UpdateTabStyles);

        Width = store.Settings.WindowWidth;
        Height = store.Settings.WindowHeight;

        Deactivated += (_, _) =>
        {
            if (!_isPinned && IsVisible)
                HideFlyout();
        };

        SizeChanged += (_, _) =>
        {
            if (IsLoaded && WindowState == WindowState.Normal)
            {
                _store.Settings.WindowWidth = Width;
                _store.Settings.WindowHeight = Height;
                _store.SaveSettings();
            }
        };

        PreviewKeyDown += OnPreviewKeyDown;
    }

    public void ToggleFlyout()
    {
        if (IsVisible)
            HideFlyout();
        else
            ShowFlyout();
    }

    public void OpenTab(GiphyTab tab)
    {
        if (!IsVisible)
            ShowFlyout();

        GiphyView.SelectTab(tab);
    }

    public void ShowFlyout()
    {
        _clipboardService.CaptureForegroundWindow();
        PositionOnActiveMonitor();
        Show();
        Activate();
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
        GiphyView.OnFlyoutShown();
    }

    public void HideFlyout()
    {
        Hide();
    }

    private void PositionOnActiveMonitor()
    {
        var cursor = System.Windows.Forms.Cursor.Position;
        var screen = Screen.FromPoint(cursor);
        var workArea = screen.WorkingArea;

        // Convert physical pixels to WPF DIPs
        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

        double areaLeft = workArea.Left * dpiX;
        double areaTop = workArea.Top * dpiY;
        double areaWidth = workArea.Width * dpiX;
        double areaHeight = workArea.Height * dpiY;

        Left = areaLeft + (areaWidth - Width) / 2;
        Top = areaTop + (areaHeight - Height) / 2;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
                SearchBox.Clear();
            else
                HideFlyout();

            e.Handled = true;
            return;
        }

        GiphyView.HandlePreviewKeyDown(e);
    }

    private void TabButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: string tag } &&
            Enum.TryParse<GiphyTab>(tag, out var tab))
        {
            GiphyView.SelectTab(tab);
        }
    }

    private void UpdateTabStyles(GiphyTab activeTab)
    {
        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var bgSecondary = (System.Windows.Media.Brush)FindResource("BgSecondary");
        var bgPrimary = (System.Windows.Media.Brush)FindResource("BgPrimary");
        var textPrimary = (System.Windows.Media.Brush)FindResource("TextPrimary");

        var tabs = new (System.Windows.Controls.Button Btn, GiphyTab Tab)[]
        {
            (ExploreTabBtn, GiphyTab.Explore),
            (IdeasTabBtn, GiphyTab.GifIdeas),
            (FavoritesTabBtn, GiphyTab.Favorites),
            (CollectionTabBtn, GiphyTab.Collection)
        };

        foreach (var (btn, tab) in tabs)
        {
            bool isActive = tab == activeTab;
            btn.Background = isActive ? accent : bgSecondary;
            btn.Foreground = isActive ? bgPrimary : textPrimary;
            btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        PinButton.Foreground = _isPinned
            ? (System.Windows.Media.Brush)FindResource("AccentBrush")
            : (System.Windows.Media.Brush)FindResource("TextSecondary");
    }
}
