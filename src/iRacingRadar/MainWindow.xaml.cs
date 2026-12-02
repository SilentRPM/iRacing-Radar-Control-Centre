using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace iRacingRadar;

public partial class MainWindow : Window
{
    private readonly TelemetryService _telemetry;
    private RadarWindow? _radar;
    private ShiftLightWindow? _shiftWindow;
    private ShiftSnapshot? _latestShiftSnapshot;
    private int _lastPreviewPosition = -1;
    private readonly string _settingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SilentRPM", "iRacingRadar", "settings.json");
    private UserSettings _settings = new();
    private bool _loadingSettings;
    private Color _radarColor = Color.FromRgb(48, 188, 235);

    private sealed class UserSettings
    {
        public int ThemeIndex { get; set; }
        public int RadarColorIndex { get; set; }
        public string CustomRadarColor { get; set; } = "#A855F7";
        public bool ShiftTransparent { get; set; } = true;
        public bool ShiftAlwaysOnTop { get; set; } = true;
        public int RadarRangeIndex { get; set; } = 2;
        public double RadarOpacity { get; set; } = 90;
        public bool RadarAlwaysOnTop { get; set; } = true;
        public bool LeftAlerts { get; set; } = true;
        public bool RightAlerts { get; set; } = true;
        public bool BlueFlagAlert { get; set; } = true;
        public double RearVolume { get; set; } = 55;
        public double LeftVolume { get; set; } = 16;
        public double RightVolume { get; set; } = 16;
        public double BlueFlagVolume { get; set; } = 80;
    }

    private static readonly Color[] ThemeColors =
    {
        Color.FromRgb(226, 27, 45), Color.FromRgb(0, 153, 255),
        Color.FromRgb(224, 165, 35), Color.FromRgb(190, 198, 207)
    };

    private static readonly Color[] RadarColors =
    {
        Color.FromRgb(226, 27, 45), Color.FromRgb(0, 153, 255),
        Color.FromRgb(255, 190, 55), Color.FromRgb(190, 198, 207),
        Color.FromRgb(55, 205, 125), Color.FromRgb(168, 85, 247),
        Colors.White
    };

    public MainWindow()
    {
        _loadingSettings = true;
        InitializeComponent();
        LoadSettings();
        ApplyTheme();
        ApplyRadarColor();
        BuildRadarPreview();

        _telemetry = new TelemetryService();
        _telemetry.StatusChanged += status =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                StatusText.Text = status;
                var detected = status.StartsWith("Connected", StringComparison.OrdinalIgnoreCase) ||
                               status.StartsWith("Session", StringComparison.OrdinalIgnoreCase);
                StatusText.Foreground = detected ? Brushes.LightGreen : Brushes.LightGoldenrodYellow;
                TelemetryStatusLabel.Text = detected ? "TELEMETRY DETECTED" : "TELEMETRY NOT DETECTED";
                TelemetryStatusLabel.Foreground = detected
                    ? new SolidColorBrush(Color.FromRgb(154, 240, 185))
                    : new SolidColorBrush(Color.FromRgb(255, 213, 138));
                TelemetryStatusDot.Fill = detected
                    ? new SolidColorBrush(Color.FromRgb(53, 212, 119))
                    : new SolidColorBrush(Color.FromRgb(255, 196, 92));
                TelemetryStatusBorder.BorderBrush = detected
                    ? new SolidColorBrush(Color.FromRgb(40, 99, 67))
                    : new SolidColorBrush(Color.FromRgb(118, 90, 39));
                TelemetryStatusBorder.Background = detected
                    ? new SolidColorBrush(Color.FromArgb(230, 16, 33, 26))
                    : new SolidColorBrush(Color.FromArgb(230, 33, 27, 16));
            }));
        };
        _telemetry.ShiftSnapshotUpdated += snapshot =>
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _latestShiftSnapshot = snapshot;
                _shiftWindow?.SetSnapshot(snapshot);
            }));
        _telemetry.SnapshotUpdated += snapshot =>
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _radar?.SetSnapshot(snapshot);
                if (snapshot.PlayerRacePosition != _lastPreviewPosition)
                {
                    _lastPreviewPosition = snapshot.PlayerRacePosition;
                    BuildRadarPreview(snapshot.PlayerRacePosition);
                }
            }));
    }

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
                _settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_settingsPath)) ?? new();
        }
        catch { _settings = new(); }

        _loadingSettings = true;
        ThemeCombo.SelectedIndex = Math.Clamp(_settings.ThemeIndex, 0, 3);
        RadarColorCombo.SelectedIndex = Math.Clamp(_settings.RadarColorIndex, 0, 7);
        CustomRadarColorText.Text = _settings.CustomRadarColor;
        ShiftTransparentCheck.IsChecked = _settings.ShiftTransparent;
        ShiftTopmostCheck.IsChecked = _settings.ShiftAlwaysOnTop;
        RangeCombo.SelectedIndex = Math.Clamp(_settings.RadarRangeIndex, 0, 4);
        OpacitySlider.Value = Math.Clamp(_settings.RadarOpacity, 40, 100);
        TopmostCheck.IsChecked = _settings.RadarAlwaysOnTop;
        LeftAlertCheck.IsChecked = _settings.LeftAlerts;
        RightAlertCheck.IsChecked = _settings.RightAlerts;
        BlueFlagAlertCheck.IsChecked = _settings.BlueFlagAlert;
        RearVolumeSlider.Value = Math.Clamp(_settings.RearVolume, 0, 100);
        LeftVolumeSlider.Value = Math.Clamp(_settings.LeftVolume, 0, 100);
        RightVolumeSlider.Value = Math.Clamp(_settings.RightVolume, 0, 100);
        BlueFlagVolumeSlider.Value = Math.Clamp(_settings.BlueFlagVolume, 0, 100);
        RearVolumeText.Text = $"{RearVolumeSlider.Value:0}%";
        LeftVolumeText.Text = $"{LeftVolumeSlider.Value:0}%";
        RightVolumeText.Text = $"{RightVolumeSlider.Value:0}%";
        BlueFlagVolumeText.Text = $"{BlueFlagVolumeSlider.Value:0}%";
        _loadingSettings = false;
    }

    private void SaveSettings()
    {
        try
        {
            _settings.ThemeIndex = Math.Clamp(ThemeCombo.SelectedIndex, 0, 3);
            _settings.RadarColorIndex = Math.Clamp(RadarColorCombo.SelectedIndex, 0, 7);
            _settings.CustomRadarColor = CustomRadarColorText.Text;
            _settings.ShiftTransparent = ShiftTransparentCheck.IsChecked == true;
            _settings.ShiftAlwaysOnTop = ShiftTopmostCheck.IsChecked == true;
            _settings.RadarRangeIndex = Math.Clamp(RangeCombo.SelectedIndex, 0, 4);
            _settings.RadarOpacity = OpacitySlider.Value;
            _settings.RadarAlwaysOnTop = TopmostCheck.IsChecked == true;
            _settings.LeftAlerts = LeftAlertCheck.IsChecked == true;
            _settings.RightAlerts = RightAlertCheck.IsChecked == true;
            _settings.BlueFlagAlert = BlueFlagAlertCheck.IsChecked == true;
            _settings.RearVolume = RearVolumeSlider.Value;
            _settings.LeftVolume = LeftVolumeSlider.Value;
            _settings.RightVolume = RightVolumeSlider.Value;
            _settings.BlueFlagVolume = BlueFlagVolumeSlider.Value;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_settingsPath)!);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings));
        }
        catch { /* A settings-file failure must not interrupt radar operation. */ }
    }

    private void ApplyTheme()
    {
        var color = ThemeColors[Math.Clamp(ThemeCombo.SelectedIndex, 0, 3)];
        var accentLight = BlendColor(color, Colors.White, 0.28);
        var accentDark = BlendColor(color, Colors.Black, 0.48);
        Resources["AccentColor"] = color;
        Resources["AccentLightColor"] = accentLight;
        Resources["AccentDarkColor"] = accentDark;
        Resources["AccentBrush"] = new SolidColorBrush(color);
        Resources["AccentSoftBrush"] = new SolidColorBrush(Color.FromArgb(90, color.R, color.G, color.B));
        Resources["AccentDarkBrush"] = new SolidColorBrush(accentDark);
        Resources["AccentLightBrush"] = new SolidColorBrush(accentLight);
        Resources["AccentTextBrush"] = new SolidColorBrush(accentLight);
    }

    private static Color BlendColor(Color source, Color target, double amount) =>
        Color.FromRgb(
            (byte)(source.R + (target.R - source.R) * amount),
            (byte)(source.G + (target.G - source.G) * amount),
            (byte)(source.B + (target.B - source.B) * amount));

    private void ApplyRadarColor()
    {
        var index = RadarColorCombo.SelectedIndex;
        if (index >= 0 && index < RadarColors.Length)
            _radarColor = RadarColors[index];
        else if (index == 7 && TryParseColor(CustomRadarColorText.Text, out var custom))
            _radarColor = custom;

        BuildRadarPreview();
        _radar?.SetRadarColor(_radarColor);
    }

    private static bool TryParseColor(string value, out Color color)
    {
        try
        {
            var text = value.Trim();
            if (!text.StartsWith("#", StringComparison.Ordinal)) text = "#" + text;
            color = (Color)ColorConverter.ConvertFromString(text)!;
            return text.Length == 7 || text.Length == 9;
        }
        catch { color = Colors.White; return false; }
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || ThemeCombo is null || ThemeCombo.SelectedIndex < 0) return;
        ApplyTheme();
        SaveSettings();
    }

    private void RadarColorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || RadarColorCombo is null || RadarColorCombo.SelectedIndex < 0) return;
        ApplyRadarColor();
        SaveSettings();
    }

    private void ApplyCustomColor_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseColor(CustomRadarColorText.Text, out var color))
        {
            MessageBox.Show("Please enter a valid hex colour, for example #A855F7.", "Invalid radar colour",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _radarColor = color;
        _loadingSettings = true;
        RadarColorCombo.SelectedIndex = 7;
        _loadingSettings = false;
        BuildRadarPreview();
        _radar?.SetRadarColor(_radarColor);
        SaveSettings();
    }

    private void BuildRadarPreview(int playerPosition = 0)
    {
        if (PreviewCanvas is null) return;
        PreviewCanvas.Children.Clear();
        const double cx = 170, cy = 170, radius = 145;
        var accent = new SolidColorBrush(_radarColor);
        void Circle(double r, double opacity)
        {
            var circle = new Ellipse { Width = r * 2, Height = r * 2,
                Stroke = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), _radarColor.R, _radarColor.G, _radarColor.B)),
                StrokeThickness = 1.2 };
            Canvas.SetLeft(circle, cx - r); Canvas.SetTop(circle, cy - r); PreviewCanvas.Children.Add(circle);
        }
        Circle(radius, .65); Circle(radius * .68, .48); Circle(radius * .36, .38);
        var horizontal = new Line { X1 = cx - radius, X2 = cx + radius, Y1 = cy, Y2 = cy,
            Stroke = new SolidColorBrush(Color.FromArgb(110, _radarColor.R, _radarColor.G, _radarColor.B)), StrokeThickness = 1 };
        var vertical = new Line { X1 = cx, X2 = cx, Y1 = cy - radius, Y2 = cy + radius,
            Stroke = horizontal.Stroke, StrokeThickness = 1 };
        PreviewCanvas.Children.Add(horizontal); PreviewCanvas.Children.Add(vertical);
        void Label(string text, double x, double y)
        {
            var block = new TextBlock { Text = text, Foreground = Brushes.LightGray, FontSize = 9, FontWeight = FontWeights.SemiBold };
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(block, x - block.DesiredSize.Width / 2); Canvas.SetTop(block, y); PreviewCanvas.Children.Add(block);
        }
        Label("FRONT", cx, 10); Label("REAR", cx, 312); Label("LEFT", 18, cy + 12); Label("RIGHT", 322, cy + 12);
        var left = new Ellipse { Width = 8, Height = 8, Fill = Brushes.DimGray, Stroke = Brushes.Gray };
        Canvas.SetLeft(left, cx - radius * .72 - 4); Canvas.SetTop(left, cy - 4); PreviewCanvas.Children.Add(left);
        var right = new Ellipse { Width = 8, Height = 8, Fill = Brushes.DimGray, Stroke = Brushes.Gray };
        Canvas.SetLeft(right, cx + radius * .72 - 4); Canvas.SetTop(right, cy - 4); PreviewCanvas.Children.Add(right);
        var opponentA = new Ellipse { Width = 12, Height = 12, Fill = Brushes.LimeGreen, Stroke = Brushes.White, StrokeThickness = .8 };
        Canvas.SetLeft(opponentA, cx + 78); Canvas.SetTop(opponentA, cy - 96); PreviewCanvas.Children.Add(opponentA);
        var opponentB = new Ellipse { Width = 12, Height = 12, Fill = Brushes.Orange, Stroke = Brushes.White, StrokeThickness = .8 };
        Canvas.SetLeft(opponentB, cx - 112); Canvas.SetTop(opponentB, cy - 7); PreviewCanvas.Children.Add(opponentB);
        var player = new Border { Width = 22, Height = 30, Background = accent, BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5) };
        Canvas.SetLeft(player, cx - 11); Canvas.SetTop(player, cy - 15); PreviewCanvas.Children.Add(player);
        var you = new TextBlock { Text = playerPosition > 0 ? $"YOU • P{playerPosition}" : "YOU • P0",
            Foreground = Brushes.White, FontSize = 9, FontWeight = FontWeights.Bold };
        you.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(you, cx - you.DesiredSize.Width / 2); Canvas.SetTop(you, cy + 22); PreviewCanvas.Children.Add(you);
    }

    private void ToggleRadar_Click(object sender, RoutedEventArgs e)
    {
        if (_radar is null)
        {
            _radar = new RadarWindow();
            _radar.Closed += (_, _) => { _radar = null; RadarToggleButton.Content = "SHOW RADAR OVERLAY"; };
        }
        ConfigureRadar();
        if (_radar.IsVisible)
        {
            _radar.SetAlertsEnabled(false);
            _radar.Hide();
            RadarToggleButton.Content = "SHOW RADAR OVERLAY";
        }
        else
        {
            _radar.SetAlertsEnabled(true);
            _radar.Show();
            _radar.Activate();
            RadarToggleButton.Content = "HIDE RADAR OVERLAY";
            _telemetry.Start();
            StatusText.Text = "Starting telemetry connection…";
            StatusText.Foreground = Brushes.LightGoldenrodYellow;
        }
    }


    private void ToggleShiftLights_Click(object sender, RoutedEventArgs e)
    {
        if (_shiftWindow is null)
        {
            _shiftWindow = new ShiftLightWindow();
            _shiftWindow.Closed += (_, _) =>
            {
                _shiftWindow = null;
                ShiftToggleButton.Content = "OPEN SHIFT LIGHT DISPLAY";
            };
        }
        ConfigureShiftDisplay();
        if (_shiftWindow.IsVisible)
        {
            _shiftWindow.Hide();
            ShiftToggleButton.Content = "OPEN SHIFT LIGHT DISPLAY";
        }
        else
        {
            _shiftWindow.Show();
            _shiftWindow.Activate();
            ShiftToggleButton.Content = "HIDE SHIFT LIGHT DISPLAY";
            _telemetry.Start();
            StatusText.Text = "Starting iRacing telemetry for shift lights…";
            StatusText.Foreground = Brushes.LightGoldenrodYellow;
            if (_latestShiftSnapshot is not null) _shiftWindow.SetSnapshot(_latestShiftSnapshot);
        }
    }

    private void ConfigureShiftDisplay()
    {
        _shiftWindow?.Configure(ShiftTransparentCheck.IsChecked == true,
            ShiftTopmostCheck.IsChecked == true, (SolidColorBrush)Resources["AccentBrush"]);
    }

    private void ShiftDisplaySetting_Changed(object sender, RoutedEventArgs e)
    {
        if (ShiftTransparentCheck is null || ShiftTopmostCheck is null) return;
        ConfigureShiftDisplay();
        if (!_loadingSettings) SaveSettings();
    }

    private void ConfigureRadar()
    {
        _radar?.Configure(GetSelectedRange(), 340, OpacitySlider.Value / 100.0,
            TopmostCheck.IsChecked == true, LeftAlertCheck.IsChecked == true, RightAlertCheck.IsChecked == true,
            RearVolumeSlider.Value / 100.0, LeftVolumeSlider.Value / 100.0, RightVolumeSlider.Value / 100.0,
            BlueFlagAlertCheck.IsChecked == true, BlueFlagVolumeSlider.Value / 100.0, _radarColor);
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RearVolumeText is null || LeftVolumeText is null || RightVolumeText is null ||
            RearVolumeSlider is null || LeftVolumeSlider is null || RightVolumeSlider is null ||
            BlueFlagVolumeText is null || BlueFlagVolumeSlider is null) return;
        RearVolumeText.Text = $"{RearVolumeSlider.Value:0}%";
        LeftVolumeText.Text = $"{LeftVolumeSlider.Value:0}%";
        RightVolumeText.Text = $"{RightVolumeSlider.Value:0}%";
        BlueFlagVolumeText.Text = $"{BlueFlagVolumeSlider.Value:0}%";
        if (_radar?.IsVisible == true) ConfigureRadar();
        if (!_loadingSettings) SaveSettings();
    }

    private void RadarSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings || RangeCombo is null || OpacitySlider is null) return;
        if (_radar?.IsVisible == true) ConfigureRadar();
        SaveSettings();
    }

    private void BlueFlagAlertCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (BlueFlagAlertCheck is null || _radar is null) return;
        _radar.SetBlueFlagAlertEnabled(BlueFlagAlertCheck.IsChecked == true);
        if (!_loadingSettings) SaveSettings();
    }

    private double GetSelectedRange()
    {
        var selected = (RangeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "2 seconds";
        return double.TryParse(selected.Split(' ')[0], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : 2.0;
    }


    private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
        {
            if (e.ClickCount == 2)
                Maximize_Click(sender, e);
            else
                DragMove();
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override async void OnClosed(EventArgs e)
    {
        _radar?.Close();
        _shiftWindow?.Close();
        await _telemetry.DisposeAsync();
        base.OnClosed(e);
    }
}