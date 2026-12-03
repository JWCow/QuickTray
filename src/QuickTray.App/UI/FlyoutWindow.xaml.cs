using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using QuickTray.App.Core.Storage;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace QuickTray.App.UI;

public partial class FlyoutWindow : Window
{
    private readonly AppDataStore _store;
    private bool _isPinned;

    public FlyoutWindow(AppDataStore store)
    {
        _store = store;
        InitializeComponent();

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

    public void ShowFlyout()
    {
        PositionOnActiveMonitor();
        Show();
        Activate();
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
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
