using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace iRacingRadar;

public partial class MainWindow : Window
{
    private RadarWindow? _radar;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OpenRadar_Click(object sender, RoutedEventArgs e)
    {
        var selectedRange = (RangeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "20 metres";
        var range = int.TryParse(selectedRange.Split(' ')[0], out var metres) ? metres : 20;

        if (_radar is null)
        {
            _radar = new RadarWindow();
            _radar.Closed += (_, _) => _radar = null;
        }

        _radar.Configure(
            range,
            SizeSlider.Value,
            OpacitySlider.Value / 100.0,
            TopmostCheck.IsChecked == true);

        _radar.Show();
        _radar.Activate();

        var sides = new List<string>();
        if (LeftAlertCheck.IsChecked == true) sides.Add("left alerts on");
        if (RightAlertCheck.IsChecked == true) sides.Add("right alerts on");
        StatusText.Text = "Overlay opened. " + (sides.Count > 0 ? string.Join(", ", sides) : "side alerts off") +
                          ". Telemetry connection is the next milestone.";
        StatusText.Foreground = Brushes.LightGoldenrodYellow;
    }
}
