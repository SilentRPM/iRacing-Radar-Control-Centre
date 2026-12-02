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
    private bool _wasTrafficPresent;
    private DateTime? _clearSinceUtc;
    private Color _radarColor = Color.FromRgb(48, 188, 235);
    private SoundPlayer _leftSideSound = CreateSidePattern(430, new[] { 130 }, 570, 0.16);
    private SoundPlayer _rightSideSound = CreateSidePattern(720, new[] { 75, 75 }, 440, 0.16);
    private SoundPlayer _behindSound = CreatePattern(520, 2, 140, 120, 0.55);
    private SoundPlayer _allClearSound = CreateTone(1180, 110, 0.16, false);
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
        bool blueFlagAlertEnabled, double blueFlagVolume, Color radarColor)
    {
        _rangeSeconds = Math.Clamp(rangeSeconds, 0.25, 5.0);
        _leftAlerts = leftAlerts;
        _rightAlerts = rightAlerts;
        _radarColor = radarColor;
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

    public void SetRadarColor(Color color)
    {
        _radarColor = color;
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
            _wasTrafficPresent = false;
            _clearSinceUtc = null;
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
            _wasLeftOccupied = left; _wasRightOccupied = right; _wasClose = ahead;
            _hasPreviousSnapshot = true;
            return;
        }
        if (_blueFlagAlertEnabled && blueFlag && !_wasBlueFlag) SpeakBlueFlag();
        if (_hasPreviousSnapshot && behind && !_wasCloseBehind) PlayPattern(_behindSound);
        SetSideSound(_leftSideSound, _leftAlerts && left, ref _wasLeftSide);
        SetSideSound(_rightSideSound, _rightAlerts && right, ref _wasRightSide);

        // Give side/rear occupancy a short settling period so a momentary telemetry
        // flicker cannot produce a misleading all-clear confirmation.
        var trafficPresent = left || right || behind;
        if (trafficPresent)
        {
            _wasTrafficPresent = true;
            _clearSinceUtc = null;
        }
        else if (_wasTrafficPresent)
        {
            _clearSinceUtc ??= DateTime.UtcNow;
            if (DateTime.UtcNow - _clearSinceUtc.Value >= TimeSpan.FromMilliseconds(350))
            {
                PlayPattern(_allClearSound);
                _wasTrafficPresent = false;
                _clearSinceUtc = null;
            }
        }

        _wasCloseBehind = behind; _wasBlueFlag = blueFlag;
        _wasLeftOccupied = left; _wasRightOccupied = right; _wasClose = ahead;
        _hasPreviousSnapshot = true;
    }

    private bool _wasCloseBehind;

    private void UpdateSoundVolumes(double rear, double left, double right)
    {
        StopAllSounds();
        _leftSideSound.Dispose(); _rightSideSound.Dispose();
        _behindSound.Dispose(); _allClearSound.Dispose();
        _leftSideSound = CreateSidePattern(430, new[] { 130 }, 570, left);
        _rightSideSound = CreateSidePattern(720, new[] { 75, 75 }, 440, right);
        _behindSound = CreatePattern(520, 2, 140, 120, rear);
        _allClearSound = CreateTone(1180, 110, rear * 0.3, false);
        if (_alertsEnabled && _wasLeftSide && _leftAlerts) _leftSideSound.PlayLooping();
        if (_alertsEnabled && _wasRightSide && _rightAlerts) _rightSideSound.PlayLooping();
    }

    private static void SetSideSound(SoundPlayer player, bool active, ref bool wasActive)
    {
        if (active && !wasActive) player.PlayLooping();
        else if (!active && wasActive) player.Stop();
        wasActive = active;
    }

    private void SpeakBlueFlag()
    {
        try { _blueFlagVoice.SpeakAsyncCancelAll(); _blueFlagVoice.SpeakAsync("Blue flag"); }
        catch (InvalidOperationException) { }
    }
    private void PlayPattern(SoundPlayer player) { try { player.Play(); } catch (InvalidOperationException) { } }
    private void StopAllSounds() { _leftSideSound.Stop(); _rightSideSound.Stop(); _behindSound.Stop(); _allClearSound.Stop(); }

    private static SoundPlayer CreateTone(int frequency, int durationMs, double volume, bool repeating)
    {
        var sampleRate = 22050; var onSamples = sampleRate * durationMs / 1000;
        var offSamples = repeating ? sampleRate * 130 / 1000 : 0;
        var data = new byte[(onSamples + offSamples) * 2];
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
        var totalSamples = pulseSamples.Sum() + intraGapSamples * Math.Max(0, pulseSamples.Length - 1) + cycleGapSamples;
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
            if (count != pulseSamples[^1]) offset += intraGapSamples;
        }
        return CreateLoadedPlayer(data, sampleRate);
    }

    private static SoundPlayer CreatePattern(int frequency, int count, int beepMs, int gapMs, double volume)
    {
        var sampleRate = 22050; var beepSamples = sampleRate * beepMs / 1000; var gapSamples = sampleRate * gapMs / 1000;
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
        var player = new SoundPlayer(stream); player.Load(); return player;
    }

    private static byte[] BuildWave(byte[] pcm, int sampleRate)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + pcm.Length);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1);
        writer.Write((short)1); writer.Write(sampleRate); writer.Write(sampleRate * 2); writer.Write((short)2);
        writer.Write((short)16); writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(pcm.Length);
        writer.Write(pcm); writer.Flush(); return stream.ToArray();
    }

    private void RadarCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawRadar();

    private void DrawRadar()
    {
        if (RadarCanvas is null) return;
        var width = RadarCanvas.ActualWidth; var height = RadarCanvas.ActualHeight;
        if (width < 60 || height < 60) return;
        RadarCanvas.Children.Clear();
        var cx = width / 2; var cy = height / 2; var radius = Math.Max(30, Math.Min(width, height) * 0.40);
        var accent = new SolidColorBrush(_radarColor);
        var ring = new SolidColorBrush(Color.FromArgb(150, _radarColor.R, _radarColor.G, _radarColor.B));
        var fine = new SolidColorBrush(Color.FromArgb(100, _radarColor.R, _radarColor.G, _radarColor.B));
        AddCircle(cx, cy, radius, ring, 1.2); AddCircle(cx, cy, radius * .68, fine, 1); AddCircle(cx, cy, radius * .36, fine, 1);
        AddLine(cx - radius, cy, cx + radius, cy, fine); AddLine(cx, cy - radius, cx, cy + radius, fine);
        AddText("FRONT", cx, cy - radius - 1, Brushes.LightGray, 9, true);
        AddText("REAR", cx, cy + radius - 13, Brushes.LightGray, 9, true);

        if (_snapshot is not null)
        {
            DrawSideIndicator(cx - radius * .72, cy, "LEFT", _snapshot.CarsLeft);
            DrawSideIndicator(cx + radius * .72, cy, "RIGHT", _snapshot.CarsRight);
            var visibleCars = _snapshot.NearbyCars.Where(car => Math.Abs(car.DeltaSeconds) <= _rangeSeconds)
                .OrderBy(car => Math.Abs(car.DeltaSeconds)).ToList();
            var sideWindow = Math.Min(_rangeSeconds, 1.5);
            var sideCandidates = visibleCars.Where(car => Math.Abs(car.DeltaSeconds) <= sideWindow)
                .OrderBy(car => Math.Abs(car.DeltaSeconds)).ToList();
            var sideCars = new List<(RadarCar Car, int Side)>(); var assigned = new HashSet<int>();
            void AssignSideCars(int count, int side)
            {
                foreach (var car in sideCandidates.Where(car => !assigned.Contains(car.CarIndex)).Take(count))
                { sideCars.Add((car, side)); assigned.Add(car.CarIndex); }
            }
            AssignSideCars(_snapshot.CarsLeft, -1); AssignSideCars(_snapshot.CarsRight, 1);
            foreach (var (car, side) in sideCars)
            {
                var x = cx + side * radius * .34;
                var y = cy - Math.Clamp(car.DeltaSeconds / sideWindow, -1.0, 1.0) * radius * .34;
                DrawOpponent(car, x, y, side < 0 ? "LEFT" : "RIGHT", true);
            }
            var plottedCars = visibleCars.Where(car => !assigned.Contains(car.CarIndex))
                .Select((car, index) => new { Car = car, Index = index,
                    Y = cy - Math.Clamp(car.DeltaSeconds / _rangeSeconds, -1.0, 1.0) * radius * .88 }).ToList();
            for (var index = 0; index < plottedCars.Count; index++)
            {
                var plotted = plottedCars[index]; var sameBand = plottedCars.Where(other => Math.Abs(other.Y - plotted.Y) < 18)
                    .OrderBy(other => other.Index).ToList();
                var bandIndex = sameBand.FindIndex(other => other.Index == plotted.Index);
                var xOffset = (bandIndex - (sameBand.Count - 1) / 2.0) * 18.0;
                var x = Math.Clamp(cx + xOffset, cx - radius * .55, cx + radius * .55);
                DrawOpponent(plotted.Car, x, plotted.Y, plotted.Car.DeltaSeconds >= 0 ? "AHEAD" : "BEHIND",
                    Math.Abs(plotted.Car.DeltaSeconds) <= Math.Min(.5, _rangeSeconds));
            }
            DrawPlayer(cx, cy, accent, $"YOU • P{_snapshot.PlayerRacePosition}");
            FooterText.Text = $"{_snapshot.TrackName}  •  P{_snapshot.PlayerRacePosition}  •  RANGE {_rangeSeconds:0.##}s";
            FooterText.Foreground = Brushes.LightGreen;
        }
        else
        {
            DrawPlayer(cx, cy, accent, "YOU");
            FooterText.Text = "WAITING FOR iRACING TELEMETRY"; FooterText.Foreground = Brushes.Orange;
        }
    }

    private void DrawPlayer(double cx, double cy, Brush accent, string label)
    {
        var player = new Border { Width = 22, Height = 30, Background = accent, BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5) };
        Canvas.SetLeft(player, cx - 11); Canvas.SetTop(player, cy - 15); RadarCanvas.Children.Add(player);
        AddText(label, cx, cy + 20, Brushes.White, 9, true);
    }

    private void DrawOpponent(RadarCar car, double x, double y, string direction, bool highlighted)
    {
        // Larger, glowing markers make nearby traffic easier to pick out at a glance.
        var markerColor = highlighted
            ? Color.FromRgb(255, 174, 55)
            : direction == "AHEAD" ? Color.FromRgb(65, 235, 145) : Color.FromRgb(255, 91, 105);
        var glow = new Ellipse
        {
            Width = highlighted ? 29 : 25,
            Height = highlighted ? 29 : 25,
            Fill = new SolidColorBrush(Color.FromArgb(55, markerColor.R, markerColor.G, markerColor.B)),
            Stroke = new SolidColorBrush(Color.FromArgb(170, markerColor.R, markerColor.G, markerColor.B)),
            StrokeThickness = 1.2,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = markerColor, BlurRadius = 15, ShadowDepth = 0, Opacity = 0.95
            },
            IsHitTestVisible = false
        };
        Canvas.SetLeft(glow, x - glow.Width / 2); Canvas.SetTop(glow, y - glow.Height / 2);
        RadarCanvas.Children.Add(glow);

        var dot = new Ellipse
        {
            Width = highlighted ? 18 : 16,
            Height = highlighted ? 18 : 16,
            Fill = new SolidColorBrush(markerColor),
            Stroke = Brushes.White,
            StrokeThickness = 1.5,
            ToolTip = $"Car #{car.CarNumber}: {Math.Abs(car.DeltaSeconds):0.00}s {direction}. Side placement is estimated from iRacing spotter occupancy."
        };
        Canvas.SetLeft(dot, x - dot.Width / 2); Canvas.SetTop(dot, y - dot.Height / 2);
        RadarCanvas.Children.Add(dot);

        var positionLabel = car.RacePosition > 0 ? $"P{car.RacePosition}" : "PIT/UNK";
        var labelText = new TextBlock
        {
            Text = $"{positionLabel}  #{car.CarNumber}  {Math.Abs(car.DeltaSeconds):0.00}s",
            Foreground = new SolidColorBrush(markerColor),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(6, 3, 6, 3),
            IsHitTestVisible = false
        };
        labelText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var labelWidth = labelText.DesiredSize.Width + 12;
        var label = new Border
        {
            Width = labelWidth,
            Background = new SolidColorBrush(Color.FromArgb(235, 8, 12, 18)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(220, markerColor.R, markerColor.G, markerColor.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Child = labelText,
            IsHitTestVisible = false
        };
        var labelX = x + 14;
        if (labelX + labelWidth > RadarCanvas.ActualWidth - 3) labelX = x - labelWidth - 14;
        labelX = Math.Clamp(labelX, 2, Math.Max(2, RadarCanvas.ActualWidth - labelWidth - 2));
        Canvas.SetLeft(label, labelX);
        Canvas.SetTop(label, Math.Clamp(y - 11, 2, Math.Max(2, RadarCanvas.ActualHeight - 25)));
        RadarCanvas.Children.Add(label);
    }

    private void DrawSideIndicator(double x, double y, string side, int count)
    {
        var occupied = count > 0;
        var dot = new Ellipse { Width = occupied ? 17 : 8, Height = occupied ? 17 : 8,
            Fill = occupied ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(55, 69, 82)),
            Stroke = occupied ? Brushes.White : Brushes.Gray, StrokeThickness = .8 };
        Canvas.SetLeft(dot, x - dot.Width / 2); Canvas.SetTop(dot, y - dot.Height / 2); RadarCanvas.Children.Add(dot);
        AddText(occupied ? $"{side} x{count}" : side, x, y + 14, occupied ? Brushes.Orange : Brushes.Gray, 8, true);
    }

    private void AddCircle(double cx, double cy, double radius, Brush stroke, double thickness)
    {
        var shape = new Ellipse { Width = radius * 2, Height = radius * 2, Stroke = stroke, StrokeThickness = thickness };
        Canvas.SetLeft(shape, cx - radius); Canvas.SetTop(shape, cy - radius); RadarCanvas.Children.Add(shape);
    }
    private void AddLine(double x1, double y1, double x2, double y2, Brush stroke)
    {
        RadarCanvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = stroke, StrokeThickness = .8 });
    }
    private void AddText(string text, double x, double y, Brush brush, double fontSize, bool centered = false)
    {
        var block = new TextBlock { Text = text, Foreground = brush, FontSize = fontSize,
            FontWeight = FontWeights.SemiBold, IsHitTestVisible = false };
        RadarCanvas.Children.Add(block);
        if (centered) { block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); x -= block.DesiredSize.Width / 2; }
        Canvas.SetLeft(block, x); Canvas.SetTop(block, y);
    }

    protected override void OnClosed(EventArgs e)
    {
        StopAllSounds(); _leftSideSound.Dispose(); _rightSideSound.Dispose();
        _behindSound.Dispose(); _allClearSound.Dispose(); _blueFlagVoice.Dispose();
        base.OnClosed(e);
    }
    private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}