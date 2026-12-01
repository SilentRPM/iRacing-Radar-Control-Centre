using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace iRacingRadar;

public partial class RadarWindow : Window
{
    private int _rangeMetres = 10;
    private bool _leftAlerts;
    private bool _rightAlerts;
    private RadarSnapshot? _snapshot;
    private bool _hasPreviousSnapshot;
    private bool _wasLeftOccupied;
    private bool _wasRightOccupied;
    private bool _wasClose;
    private readonly SpeechSynthesizer _spotterVoice = new();

    public RadarWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => DrawRadar();
    }

    public void Configure(int rangeMetres, double size, double opacity, bool topmost,
        bool leftAlerts, bool rightAlerts)
    {
        _rangeMetres = Math.Max(1, rangeMetres);
        _leftAlerts = leftAlerts;
        _rightAlerts = rightAlerts;
        Width = size;
        Height = size;
        Opacity = Math.Clamp(opacity, 0.4, 1.0);
        Topmost = topmost;
        Title = $"iRacing Radar • {_rangeMetres}m";
        DrawRadar();
    }

    public void SetSnapshot(RadarSnapshot snapshot)
    {
        _snapshot = snapshot;
        EvaluateAlerts(snapshot);
        DrawRadar();
    }

    private void EvaluateAlerts(RadarSnapshot snapshot)
    {
        var left = snapshot.CarsLeft > 0;
        var right = snapshot.CarsRight > 0;
        var close = snapshot.NearbyCars.Any(car => Math.Abs(car.DeltaMetres) <= Math.Min(10, _rangeMetres));

        if (_hasPreviousSnapshot)
        {
            if (_leftAlerts && left && !_wasLeftOccupied) SpeakSpotter("Car left");
            if (_rightAlerts && right && !_wasRightOccupied) SpeakSpotter("Car right");
            if (close && !_wasClose) SpeakSpotter("Car close");
        }

        _wasLeftOccupied = left;
        _wasRightOccupied = right;
        _wasClose = close;
        _hasPreviousSnapshot = true;
    }

    private void SpeakSpotter(string message)
    {
        try
        {
            _spotterVoice.SpeakAsyncCancelAll();
            _spotterVoice.SpeakAsync(message);
        }
        catch (InvalidOperationException)
        {
            // Keep the radar running if Windows speech is temporarily unavailable.
        }
    }

    private void RadarCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawRadar();

    private void DrawRadar()
    {
        if (RadarCanvas is null)
            return;

        var width = RadarCanvas.ActualWidth;
        var height = RadarCanvas.ActualHeight;
        if (width < 60 || height < 60)
            return;

        RadarCanvas.Children.Clear();
        var cx = width / 2;
        var cy = height / 2;
        var radius = Math.Max(30, Math.Min(width, height) * 0.40);

        AddCircle(cx, cy, radius * 1.00, "#FF40505E", 1.2);
        AddCircle(cx, cy, radius * 0.68, "#FF35414E", 1.0);
        AddCircle(cx, cy, radius * 0.36, "#FF35414E", 1.0);
        AddLine(cx - radius, cy, cx + radius, cy, "#FF34414E");
        AddLine(cx, cy - radius, cx, cy + radius, "#FF34414E");
        AddText("FRONT", cx, cy - radius - 1, Brushes.LightGray, 9, centered: true);
        AddText("REAR", cx, cy + radius - 13, Brushes.LightGray, 9, centered: true);

        if (_snapshot is not null)
        {
            DrawSideIndicator(cx - radius * 0.72, cy, "LEFT", _snapshot.CarsLeft);
            DrawSideIndicator(cx + radius * 0.72, cy, "RIGHT", _snapshot.CarsRight);

            var visibleCars = _snapshot.NearbyCars
                .Where(car => Math.Abs(car.DeltaMetres) <= _rangeMetres)
                .OrderBy(car => Math.Abs(car.DeltaMetres))
                .Take(12)
                .ToList();

            // Keep cars at similar longitudinal distances visually separate.
            // Horizontal offsets here are only for legibility, not measured lane positions:
            // the standard iRacing SDK does not expose each opponent's lateral world position.
            var plottedCars = visibleCars
                .Select((car, index) => new
                {
                    Car = car,
                    Index = index,
                    Y = cy - Math.Clamp(car.DeltaMetres / _rangeMetres, -1.0, 1.0) * radius * 0.88
                })
                .ToList();

            for (var index = 0; index < plottedCars.Count; index++)
            {
                var plotted = plottedCars[index];
                var car = plotted.Car;
                var y = plotted.Y;
                var close = Math.Abs(car.DeltaMetres) <= Math.Min(10, _rangeMetres);

                var sameBand = plottedCars
                    .Where(other => Math.Abs(other.Y - y) < 18)
                    .OrderBy(other => other.Index)
                    .ToList();
                var bandIndex = sameBand.FindIndex(other => other.Index == plotted.Index);
                var xOffset = (bandIndex - (sameBand.Count - 1) / 2.0) * 18.0;
                var x = Math.Clamp(cx + xOffset, cx - radius * 0.55, cx + radius * 0.55);

                var dot = new Ellipse
                {
                    Width = 12,
                    Height = 12,
                    Fill = close ? Brushes.Orange : Brushes.LimeGreen,
                    Stroke = Brushes.White,
                    StrokeThickness = 0.8,
                    ToolTip = $"Car #{car.CarNumber}: {Math.Abs(car.DeltaMetres):0}m {(car.DeltaMetres >= 0 ? "ahead" : "behind")}. Side position unavailable from standard telemetry."
                };
                Canvas.SetLeft(dot, x - dot.Width / 2);
                Canvas.SetTop(dot, y - dot.Height / 2);
                RadarCanvas.Children.Add(dot);

                var direction = car.DeltaMetres >= 0 ? "AHEAD" : "BEHIND";
                var positionLabel = car.RacePosition > 0 ? $"P{car.RacePosition}" : "PIT/UNK";
                var label = $"{positionLabel}  #{car.CarNumber}  {Math.Abs(car.DeltaMetres):0}m {direction}";
                var labelBrush = close ? Brushes.Orange : Brushes.White;
                var labelY = y + (index % 2 == 0 ? -17 : 5);
                AddText(label, x + 10, labelY, labelBrush, 9);
            }

            var player = new Border
            {
                Width = 22,
                Height = 30,
                Background = new SolidColorBrush(Color.FromRgb(48, 188, 235)),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5)
            };
            Canvas.SetLeft(player, cx - player.Width / 2);
            Canvas.SetTop(player, cy - player.Height / 2);
            RadarCanvas.Children.Add(player);
            AddText($"YOU • P{_snapshot.PlayerRacePosition}", cx, cy + 20, Brushes.White, 9, centered: true);

            FooterText.Text = $"{_snapshot.TrackName}  •  P{_snapshot.PlayerRacePosition}  •  RANGE {_rangeMetres}m";
            FooterText.Foreground = Brushes.LightGreen;
        }
        else
        {
            var player = new Border
            {
                Width = 22,
                Height = 30,
                Background = new SolidColorBrush(Color.FromRgb(48, 188, 235)),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5)
            };
            Canvas.SetLeft(player, cx - player.Width / 2);
            Canvas.SetTop(player, cy - player.Height / 2);
            RadarCanvas.Children.Add(player);
            AddText("YOU", cx, cy + 20, Brushes.White, 9, centered: true);
            FooterText.Text = "WAITING FOR iRACING TELEMETRY";
            FooterText.Foreground = Brushes.Orange;
        }
    }

    private void DrawSideIndicator(double x, double y, string side, int count)
    {
        var occupied = count > 0;
        var dot = new Ellipse
        {
            Width = occupied ? 17 : 8,
            Height = occupied ? 17 : 8,
            Fill = occupied ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(55, 69, 82)),
            Stroke = occupied ? Brushes.White : Brushes.Gray,
            StrokeThickness = 0.8
        };
        Canvas.SetLeft(dot, x - dot.Width / 2);
        Canvas.SetTop(dot, y - dot.Height / 2);
        RadarCanvas.Children.Add(dot);
        AddText(occupied ? $"{side} x{count}" : side, x, y + 14,
            occupied ? Brushes.Orange : Brushes.Gray, 8, centered: true);
    }

    private void AddCircle(double cx, double cy, double radius, string stroke, double thickness)
    {
        var shape = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = (Brush)new BrushConverter().ConvertFromString(stroke)!,
            StrokeThickness = thickness
        };
        Canvas.SetLeft(shape, cx - radius);
        Canvas.SetTop(shape, cy - radius);
        RadarCanvas.Children.Add(shape);
    }

    private void AddLine(double x1, double y1, double x2, double y2, string stroke)
    {
        var line = new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke = (Brush)new BrushConverter().ConvertFromString(stroke)!,
            StrokeThickness = 0.8
        };
        RadarCanvas.Children.Add(line);
    }

    private void AddText(string text, double x, double y, Brush brush, double fontSize, bool centered = false)
    {
        var block = new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            IsHitTestVisible = false
        };
        RadarCanvas.Children.Add(block);
        if (centered)
        {
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            x -= block.DesiredSize.Width / 2;
        }
        Canvas.SetLeft(block, x);
        Canvas.SetTop(block, y);
    }

    protected override void OnClosed(EventArgs e)
    {
        _spotterVoice.Dispose();
        base.OnClosed(e);
    }

    private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}
