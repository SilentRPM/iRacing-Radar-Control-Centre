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
        var selectedRange = (RangeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "10 metres";
        var range = double.TryParse(selectedRange.Split(' ')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : 2.0;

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
            RightAlertCheck.IsChecked == true);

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

    protected override async void OnClosed(EventArgs e)
    {
        _radar?.Close();
        await _telemetry.DisposeAsync();
        base.OnClosed(e);
    }
}
