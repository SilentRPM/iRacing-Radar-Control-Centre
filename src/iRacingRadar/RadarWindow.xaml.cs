using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Speech.Synthesis;

namespace iRacingRadar;

public partial class RadarWindow : Window
{
    private double _rangeSeconds = 2.0;
    private bool _leftAlerts;
    private bool _rightAlerts;
    private RadarSnapshot? _snapshot;
    private bool _hasPreviousSnapshot;
    private bool _wasLeftOccupied;
    private bool _wasRightOccupied;
    private bool _wasClose;
    private bool _alertsEnabled;
    private bool _wasLeftSide;
    private bool _wasRightSide;
    private SoundPlayer _leftSideSound = CreateSidePattern(430, new[] { 130 }, 570, 0.16);
    private SoundPlayer _rightSideSound = CreateSidePattern(720, new[] { 75, 75 }, 440, 0.16);
    private SoundPlayer _leftClearSound = CreateTone(900, 90, 0.08, false);
    private SoundPlayer _rightClearSound = CreateTone(1050, 90, 0.08, false);
    private SoundPlayer _behindSound = CreatePattern(520, 2, 140, 120, 0.55);
    private readonly SpeechSynthesizer _blueFlagVoice = new();
    private bool _blueFlagAlertEnabled = true;
    private bool _wasBlueFlag;

    public RadarWindow()
    {
        InitializeComponent();
        try
        {
            _blueFlagVoice.SetOutputToDefaultAudioDevice();
            var maleVoice = _blueFlagVoice.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Gender == VoiceGender.Male);
            if (maleVoice is not null) _blueFlagVoice.SelectVoice(maleVoice.VoiceInfo.Name);
            _blueFlagVoice.Rate = 0;
        }
        catch { /* Keep the radar usable if Windows speech is unavailable. */ }
        Loaded += (_, _) => DrawRadar();
    }

    public void Configure(double rangeSeconds, double size, double opacity, bool topmost,
        bool leftAlerts, bool rightAlerts, double rearVolume, double leftVolume, double rightVolume,
        bool blueFlagAlertEnabled, double blueFlagVolume)
    {
        _rangeSeconds = Math.Clamp(rangeSeconds, 0.25, 5.0);
        _leftAlerts = leftAlerts;
        _rightAlerts = rightAlerts;
        _blueFlagAlertEnabled = blueFlagAlertEnabled;
        _blueFlagVoice.Volume = (int)Math.Round(Math.Clamp(blueFlagVolume, 0, 1) * 100);
        UpdateSoundVolumes(rearVolume, leftVolume, rightVolume);
        Width = size;
        Height = size;
        Opacity = Math.Clamp(opacity, 0.4, 1.0);
        Topmost = topmost;
        Title = $"iRacing Radar • {_rangeSeconds:0.##}s";
        DrawRadar();
    }

    public void SetAlertsEnabled(bool enabled)
    {
        _alertsEnabled = enabled;
        if (!enabled)
        {
            StopAllSounds();
            _wasLeftOccupied = _wasRightOccupied = _wasClose = false;
            _wasLeftSide = _wasRightSide = false;
            _wasBlueFlag = false;
            _blueFlagVoice.SpeakAsyncCancelAll();
            _hasPreviousSnapshot = false;
        }
    }

    public void SetBlueFlagAlertEnabled(bool enabled)
    {
        _blueFlagAlertEnabled = enabled;
        if (!enabled)
        {
            _blueFlagVoice.SpeakAsyncCancelAll();
            _wasBlueFlag = _snapshot?.BlueFlagActive ?? false;
        }
        else if (_snapshot?.BlueFlagActive == true)
        {
            _wasBlueFlag = true;
            SpeakBlueFlag();
        }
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
        var ahead = snapshot.NearbyCars.Any(car => car.DeltaSeconds > 0 && car.DeltaSeconds <= 0.5);
        var behind = snapshot.NearbyCars.Any(car => car.DeltaSeconds < 0 && car.DeltaSeconds >= -_rangeSeconds);
        var blueFlag = snapshot.BlueFlagActive;

        if (!_alertsEnabled)
        {
            _wasLeftOccupied = left;
            _wasRightOccupied = right;
            _wasClose = ahead;
            _hasPreviousSnapshot = true;
            return;
        }

        if (_blueFlagAlertEnabled && blueFlag && !_wasBlueFlag) SpeakBlueFlag();

        if (_hasPreviousSnapshot && behind && !_wasCloseBehind)
            PlayPattern(_behindSound);

        SetSideSound(_leftSideSound, _leftClearSound, _leftAlerts && left, ref _wasLeftSide);
        SetSideSound(_rightSideSound, _rightClearSound, _rightAlerts && right, ref _wasRightSide);

        _wasCloseBehind = behind;
        _wasBlueFlag = blueFlag;
        _wasLeftOccupied = left;
        _wasRightOccupied = right;
        _wasClose = ahead;
        _hasPreviousSnapshot = true;
    }

    private bool _wasCloseBehind;

    private void UpdateSoundVolumes(double rear, double left, double right)
    {
        StopAllSounds();
        _leftSideSound.Dispose(); _rightSideSound.Dispose();
        _leftClearSound.Dispose(); _rightClearSound.Dispose(); _behindSound.Dispose();
        _leftSideSound = CreateSidePattern(430, new[] { 130 }, 570, left);
        _rightSideSound = CreateSidePattern(720, new[] { 75, 75 }, 440, right);
        _leftClearSound = CreateTone(900, 90, left * 0.5, false);
        _rightClearSound = CreateTone(1050, 90, right * 0.5, false);
        _behindSound = CreatePattern(520, 2, 140, 120, rear);
        if (_alertsEnabled && _wasLeftSide && _leftAlerts) _leftSideSound.PlayLooping();
        if (_alertsEnabled && _wasRightSide && _rightAlerts) _rightSideSound.PlayLooping();
    }

    private static void SetSideSound(SoundPlayer player, SoundPlayer clearSound, bool active, ref bool wasActive)
    {
        if (active && !wasActive) player.PlayLooping();
        else if (!active && wasActive)
        {
            player.Stop();
            try { clearSound.Play(); }
            catch (InvalidOperationException) { }
        }
        wasActive = active;
    }

    private void SpeakBlueFlag()
    {
        try
        {
            _blueFlagVoice.SpeakAsyncCancelAll();
            _blueFlagVoice.SpeakAsync("Blue flag");
        }
        catch (InvalidOperationException) { }
    }

    private void PlayPattern(SoundPlayer player)
    {
        try { player.Play(); }
        catch (InvalidOperationException) { }
    }

    private void StopAllSounds()
    {
        _leftSideSound.Stop();
        _rightSideSound.Stop();
        _behindSound.Stop();
    }

    private static SoundPlayer CreateTone(int frequency, int durationMs, double volume, bool repeating)
    {
        var sampleRate = 22050;
        var onSamples = sampleRate * durationMs / 1000;
        var offSamples = repeating ? sampleRate * 130 / 1000 : 0;
        var samples = onSamples + offSamples;
        var data = new byte[samples * 2];
        var amplitude = (short)(short.MaxValue * Math.Clamp(volume, 0, 1));
        for (var i = 0; i < onSamples; i++)
        {
            var sample = (short)(amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate));
            BitConverter.GetBytes(sample).CopyTo(data, i * 2);
        }
        return CreateLoadedPlayer(data, sampleRate);
    }

    private static SoundPlayer CreateSidePattern(int frequency, int[] pulseDurationsMs, int cycleGapMs, double volume)
    {
        const int sampleRate = 22050;
        var pulseSamples = pulseDurationsMs.Select(ms => sampleRate * ms / 1000).ToArray();
        var intraGapSamples = sampleRate * 75 / 1000;
        var cycleGapSamples = sampleRate * cycleGapMs / 1000;
        var toneSamples = pulseSamples.Sum();
        var totalSamples = toneSamples + intraGapSamples * Math.Max(0, pulseSamples.Length - 1) + cycleGapSamples;
        var data = new byte[totalSamples * 2];
        var amplitude = (short)(short.MaxValue * Math.Clamp(volume, 0, 1));
        var offset = 0;
        foreach (var count in pulseSamples)
        {
            for (var i = 0; i < count; i++)
            {
                var envelope = Math.Min(1.0, Math.Min(i / 120.0, (count - i) / 220.0));
                var sample = (short)(amplitude * envelope * Math.Sin(2 * Math.PI * frequency * i / sampleRate));
                BitConverter.GetBytes(sample).CopyTo(data, offset++ * 2);
            }
            offset += intraGapSamples;
        }
        // Remove the unused gap after the final pulse from the offset calculation.
        return CreateLoadedPlayer(data, sampleRate);
    }

    private static SoundPlayer CreatePattern(int frequency, int count, int beepMs, int gapMs, double volume)
    {
        var sampleRate = 22050;
        var beepSamples = sampleRate * beepMs / 1000;
        var gapSamples = sampleRate * gapMs / 1000;
        var data = new byte[(beepSamples * count + gapSamples * (count - 1)) * 2];
        var amplitude = (short)(short.MaxValue * Math.Clamp(volume, 0, 1));
        for (var beep = 0; beep < count; beep++)
        for (var i = 0; i < beepSamples; i++)
        {
            var sample = (short)(amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate));
            BitConverter.GetBytes(sample).CopyTo(data, (beep * (beepSamples + gapSamples) + i) * 2);
        }
        return CreateLoadedPlayer(data, sampleRate);
    }

    private static SoundPlayer CreateLoadedPlayer(byte[] pcm, int sampleRate)
    {
        var stream = new MemoryStream(BuildWave(pcm, sampleRate));
        var player = new SoundPlayer(stream);
        player.Load();
        return player;
    }

    private static byte[] BuildWave(byte[] pcm, int sampleRate)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + pcm.Length);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(pcm.Length);
        writer.Write(pcm);
        writer.Flush();
        return stream.ToArray();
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
                .Where(car => Math.Abs(car.DeltaSeconds) <= _rangeSeconds)
                .OrderBy(car => Math.Abs(car.DeltaSeconds))
                .ToList();

            // CarLeftRight tells us how many cars iRacing's spotter sees alongside,
            // but it does not identify their individual car indices. Match those
            // side slots to the closest longitudinal opponents as a visual estimate.
            var sideWindow = Math.Min(_rangeSeconds, 1.5);
            var sideCandidates = visibleCars
                .Where(car => Math.Abs(car.DeltaSeconds) <= sideWindow)
                .OrderBy(car => Math.Abs(car.DeltaSeconds))
                .ToList();
            var sideCars = new List<(RadarCar Car, int Side)>();
            var assigned = new HashSet<int>();

            void AssignSideCars(int count, int side)
            {
                foreach (var car in sideCandidates.Where(car => !assigned.Contains(car.CarIndex)).Take(count))
                {
                    sideCars.Add((car, side));
                    assigned.Add(car.CarIndex);
                }
            }

            AssignSideCars(_snapshot.CarsLeft, -1);
            AssignSideCars(_snapshot.CarsRight, 1);

            foreach (var (car, side) in sideCars)
            {
                var x = cx + side * radius * 0.34;
                var y = cy - Math.Clamp(car.DeltaSeconds / sideWindow, -1.0, 1.0) * radius * 0.34;
                DrawOpponent(car, x, y, side < 0 ? "LEFT" : "RIGHT", true);
            }

            var longitudinalCars = visibleCars.Where(car => !assigned.Contains(car.CarIndex)).ToList();
            var plottedCars = longitudinalCars
                .Select((car, index) => new
                {
                    Car = car,
                    Index = index,
                    Y = cy - Math.Clamp(car.DeltaSeconds / _rangeSeconds, -1.0, 1.0) * radius * 0.88
                })
                .ToList();

            for (var index = 0; index < plottedCars.Count; index++)
            {
                var plotted = plottedCars[index];
                var car = plotted.Car;
                var y = plotted.Y;

                var sameBand = plottedCars
                    .Where(other => Math.Abs(other.Y - y) < 18)
                    .OrderBy(other => other.Index)
                    .ToList();
                var bandIndex = sameBand.FindIndex(other => other.Index == plotted.Index);
                var xOffset = (bandIndex - (sameBand.Count - 1) / 2.0) * 18.0;
                var x = Math.Clamp(cx + xOffset, cx - radius * 0.55, cx + radius * 0.55);
                DrawOpponent(car, x, y, car.DeltaSeconds >= 0 ? "AHEAD" : "BEHIND",
                    Math.Abs(car.DeltaSeconds) <= Math.Min(0.5, _rangeSeconds));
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

            FooterText.Text = $"{_snapshot.TrackName}  •  P{_snapshot.PlayerRacePosition}  •  RANGE {_rangeSeconds:0.##}s";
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

    private void DrawOpponent(RadarCar car, double x, double y, string direction, bool highlighted)
    {
        var dot = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = highlighted ? Brushes.Orange : Brushes.LimeGreen,
            Stroke = Brushes.White,
            StrokeThickness = 0.8,
            ToolTip = $"Car #{car.CarNumber}: {Math.Abs(car.DeltaSeconds):0.00}s {direction}. Side placement is estimated from iRacing spotter occupancy."
        };
        Canvas.SetLeft(dot, x - dot.Width / 2);
        Canvas.SetTop(dot, y - dot.Height / 2);
        RadarCanvas.Children.Add(dot);

        var positionLabel = car.RacePosition > 0 ? $"P{car.RacePosition}" : "PIT/UNK";
        var label = $"{positionLabel}  #{car.CarNumber}  {Math.Abs(car.DeltaSeconds):0.00}s {direction}";
        AddText(label, x + 10, y - 7, highlighted ? Brushes.Orange : Brushes.White, 9);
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
        StopAllSounds();
        _leftSideSound.Dispose();
        _rightSideSound.Dispose();
        _leftClearSound.Dispose();
        _rightClearSound.Dispose();
        _behindSound.Dispose();
        _blueFlagVoice.Dispose();
        base.OnClosed(e);
    }

    private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}
