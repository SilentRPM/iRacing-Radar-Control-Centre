using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace iRacingRadar;

public partial class ShiftLightWindow : Window
{
    private readonly List<Ellipse> _lights = new();
    public ShiftLightWindow()
    {
        InitializeComponent();
        _lights.AddRange(ShiftLightsPanel.Children.OfType<Ellipse>());
    }

    public void Configure(bool transparent, double backgroundOpacity, bool topmost, SolidColorBrush accent)
    {
        Topmost = topmost;
        byte alpha = transparent ? (byte)0 : (byte)Math.Round(Math.Clamp(backgroundOpacity, 0, 1) * 217);
        DisplayPanel.Background = new SolidColorBrush(Color.FromArgb(alpha, 11, 16, 23));
        DisplayPanel.BorderBrush = new SolidColorBrush(Color.FromArgb(transparent ? (byte)0 : (byte)190, accent.Color.R, accent.Color.G, accent.Color.B));
    }

    public void SetSnapshot(ShiftSnapshot snapshot)
    {
        RpmText.Text = snapshot.Rpm.ToString("N0");
        GearText.Text = snapshot.Gear switch { -1 => "GEAR  R", 0 => "GEAR  N", _ => $"GEAR  {snapshot.Gear}" };
        CarNameText.Text = snapshot.CarName.ToUpperInvariant();
        if (snapshot.ShiftIndicator < 0)
        {
            ShiftStatusText.Text = "SHIFT LIGHT DATA NOT AVAILABLE FOR THIS CAR";
            ShiftStatusText.Foreground = Brushes.Orange;
            foreach (var light in _lights) light.Fill = new SolidColorBrush(Color.FromRgb(38, 49, 59));
            return;
        }

        var pct = Math.Clamp(snapshot.ShiftIndicator, 0, 1);
        // The percentage is normalized against this car's actual first/last LED RPM.
        // At the last configured LED RPM, all ten lights are therefore active.
        var active = pct <= 0 ? 0 : Math.Clamp((int)Math.Ceiling(pct * _lights.Count), 1, _lights.Count);
        for (var i = 0; i < _lights.Count; i++)
            _lights[i].Fill = i >= active ? new SolidColorBrush(Color.FromRgb(38, 49, 59))
                : i < 4 ? Brushes.LimeGreen : i < 7 ? Brushes.Gold : Brushes.Red;

        ShiftStatusText.Text = pct >= 1.0 ? "SHIFT" : $"SHIFT INDICATOR  {pct:P0}";
        ShiftStatusText.Foreground = pct >= 1.0 ? Brushes.Red : Brushes.LightGray;
    }

    private void Panel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}