using System.Windows;
using System.Windows.Threading;

namespace QuickTray.App.Modules.Volume;

public partial class VolumeOsdWindow : Window
{
    private readonly DispatcherTimer _hideTimer;

    public VolumeOsdWindow()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1400)
        };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
    }

    public void ShowVolume(int percent, bool isMuted)
    {
        IconText.Text = isMuted || percent == 0 ? "🔇" : "🔊";
        VolumeBar.Value = isMuted ? 0 : percent;
        PercentText.Text = isMuted ? "Muted" : $"{percent}%";

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Bottom - Height - 48;

        if (!IsVisible)
            Show();

        _hideTimer.Stop();
        _hideTimer.Start();
    }
}
