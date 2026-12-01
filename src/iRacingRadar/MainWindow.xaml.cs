using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace iRacingRadar;

public partial class MainWindow : Window
{
    private readonly TelemetryService _telemetry;
    private RadarWindow? _radar;

    public MainWindow()
    {
        InitializeComponent();

        _telemetry = new TelemetryService();
        _telemetry.StatusChanged += status =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                StatusText.Text = status;
                StatusText.Foreground = status.StartsWith("Connected", StringComparison.OrdinalIgnoreCase) ||
                                        status.StartsWith("Session", StringComparison.OrdinalIgnoreCase)
                    ? Brushes.LightGreen
                    : Brushes.LightGoldenrodYellow;
            }));
        };
        _telemetry.SnapshotUpdated += snapshot =>
            Dispatcher.BeginInvoke(new Action(() => _radar?.SetSnapshot(snapshot)));
    }

    private void ToggleRadar_Click(object sender, RoutedEventArgs e)
    {
        var range = GetSelectedRange();

        if (_radar is null)
        {
            _radar = new RadarWindow();
            _radar.Closed += (_, _) =>
            {
                _radar = null;
                RadarToggleButton.Content = "Show radar overlay";
            };
        }

        _radar.Configure(
            range,
            SizeSlider.Value,
            OpacitySlider.Value / 100.0,
            TopmostCheck.IsChecked == true,
            LeftAlertCheck.IsChecked == true,
            RightAlertCheck.IsChecked == true,
            RearVolumeSlider.Value / 100.0, LeftVolumeSlider.Value / 100.0, RightVolumeSlider.Value / 100.0,
            BlueFlagAlertCheck.IsChecked == true, BlueFlagVolumeSlider.Value / 100.0);

        if (_radar.IsVisible)
        {
            _radar.SetAlertsEnabled(false);
            _radar.Hide();
            RadarToggleButton.Content = "Show radar overlay";
        }
        else
        {
            _radar.SetAlertsEnabled(true);
            _radar.Show();
            _radar.Activate();
            RadarToggleButton.Content = "Hide radar overlay";
            _telemetry.Start();
            StatusText.Text = "Starting telemetry connection…";
            StatusText.Foreground = Brushes.LightGoldenrodYellow;
        }
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // WPF can raise ValueChanged while InitializeComponent is still creating
        // named controls. Wait until every slider and label has been initialized.
        if (RearVolumeText is null || LeftVolumeText is null || RightVolumeText is null ||
            RearVolumeSlider is null || LeftVolumeSlider is null || RightVolumeSlider is null ||
            BlueFlagVolumeText is null || BlueFlagVolumeSlider is null)
            return;

        RearVolumeText.Text = $"{RearVolumeSlider.Value:0}%";
        LeftVolumeText.Text = $"{LeftVolumeSlider.Value:0}%";
        RightVolumeText.Text = $"{RightVolumeSlider.Value:0}%";
        BlueFlagVolumeText.Text = $"{BlueFlagVolumeSlider.Value:0}%";
        if (_radar?.IsVisible == true)
            _radar.Configure(GetSelectedRange(), SizeSlider.Value, OpacitySlider.Value / 100.0,
                TopmostCheck.IsChecked == true, LeftAlertCheck.IsChecked == true, RightAlertCheck.IsChecked == true,
                RearVolumeSlider.Value / 100.0, LeftVolumeSlider.Value / 100.0, RightVolumeSlider.Value / 100.0,
                BlueFlagAlertCheck.IsChecked == true, BlueFlagVolumeSlider.Value / 100.0);
    }

    private void BlueFlagAlertCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (BlueFlagAlertCheck is null || BlueFlagVolumeSlider is null || _radar is null) return;
        _radar.SetBlueFlagAlertEnabled(BlueFlagAlertCheck.IsChecked == true);
    }

    private double GetSelectedRange()
    {
        var selected = (RangeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "2 seconds";
        return double.TryParse(selected.Split(' ')[0], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : 2.0;
    }

    protected override async void OnClosed(EventArgs e)
    {
        _radar?.Close();
        await _telemetry.DisposeAsync();
        base.OnClosed(e);
    }
}
