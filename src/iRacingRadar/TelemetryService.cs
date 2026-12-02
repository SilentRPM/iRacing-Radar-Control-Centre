using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using SVappsLAB.iRacingTelemetrySDK;

namespace iRacingRadar;

public sealed record RadarCar(int CarIndex, string CarNumber, int RacePosition, double DeltaSeconds);

public sealed record ShiftSnapshot(float Rpm, int Gear, double ShiftIndicator, string CarName, string CarKey);

public sealed record RadarSnapshot(
    string TrackName,
    int PlayerRacePosition,
    int CarsLeft,
    int CarsRight,
    IReadOnlyList<RadarCar> NearbyCars,
    bool BlueFlagActive);

/// <summary>
/// Reads live iRacing shared-memory telemetry through the maintained .NET SDK.
/// All positions derived from lap-distance percentage are longitudinal estimates;
/// left/right occupancy comes separately from iRacing's CarLeftRight spotter variable.
/// </summary>
public sealed class TelemetryService : IAsyncDisposable
{
    private readonly ConcurrentDictionary<int, string> _carNumbers = new();
    private CancellationTokenSource? _cancellation;
    private Task? _monitorTask;
    private string _trackName = "Waiting for session";
    private readonly ConcurrentDictionary<int, (string Name, string Key)> _carProfiles = new();
    private float? _shiftLightFirstRpm;
    private float? _shiftLightLastRpm;
    private long _lastRadarPublish;
    private long _lastShiftPublish;

    public event Action<string>? StatusChanged;
    public event Action<RadarSnapshot>? SnapshotUpdated;
    public event Action<ShiftSnapshot>? ShiftSnapshotUpdated;

    public void Start()
    {
        if (_monitorTask is not null)
            return;

        _cancellation = new CancellationTokenSource();
        _monitorTask = Task.Run(() => MonitorAsync(_cancellation.Token));
    }

    private async Task MonitorAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var client = TelemetryClient<DynamicTelemetryData>.Create(
                NullLogger.Instance,
                ibtOptions: null,
                new ClientOptions { DeliveryMode = TelemetryDeliveryMode.Synchronous });

            var handlers = new TelemetryHandlers<DynamicTelemetryData>
            {
                OnConnectStateChanged = state =>
                {
                    StatusChanged?.Invoke(state == ConnectState.Connected
                        ? "Connected to iRacing"
                        : "Waiting for iRacing");
                    return Task.CompletedTask;
                },
                OnSessionInfoUpdate = session =>
                {
                    _trackName = session.WeekendInfo?.TrackDisplayName ?? "iRacing session";
                    // iRacing publishes the car-specific LED RPM range in session DriverInfo.
                    // Prefer these values over deprecated ShiftIndicatorPct, which can top out below 100%.
                    _shiftLightFirstRpm = ReadFloatProperty(session.DriverInfo, "DriverCarSLFirstRPM");
                    _shiftLightLastRpm = ReadFloatProperty(session.DriverInfo, "DriverCarSLLastRPM");

                    _carNumbers.Clear();
                    _carProfiles.Clear();
                    foreach (var driver in session.DriverInfo?.Drivers ?? [])
                    {
                        if (driver.CarIdx >= 0 && !string.IsNullOrWhiteSpace(driver.CarNumber))
                            _carNumbers[driver.CarIdx] = driver.CarNumber;
                        if (driver.CarIdx >= 0)
                        {
                            var type = driver.GetType();
                            var path = type.GetProperty("CarPath")?.GetValue(driver)?.ToString();
                            var name = type.GetProperty("CarScreenName")?.GetValue(driver)?.ToString()
                                ?? type.GetProperty("CarName")?.GetValue(driver)?.ToString()
                                ?? path ?? "Current car";
                            _carProfiles[driver.CarIdx] = (name, string.IsNullOrWhiteSpace(path) ? name : path);
                        }
                    }

                    StatusChanged?.Invoke($"Session loaded • {_trackName}");
                    return Task.CompletedTask;
                },
                OnTelemetryUpdate = _ =>
                {
                    try
                    {
                        // The SDK can deliver telemetry many times per second. Keep
                        // expensive radar layout/drawing work to 10 Hz and shift lights
                        // to 30 Hz instead of flooding the WPF dispatcher every tick.
                        var now = Stopwatch.GetTimestamp();
                        if (Stopwatch.GetElapsedTime(_lastRadarPublish, now) >= TimeSpan.FromMilliseconds(100))
                        {
                            _lastRadarPublish = now;
                            var snapshot = BuildSnapshot(client);
                            if (snapshot is not null)
                                SnapshotUpdated?.Invoke(snapshot);
                        }
                        if (Stopwatch.GetElapsedTime(_lastShiftPublish, now) >= TimeSpan.FromMilliseconds(33))
                        {
                            _lastShiftPublish = now;
                            var shiftSnapshot = BuildShiftSnapshot(client);
                            if (shiftSnapshot is not null)
                                ShiftSnapshotUpdated?.Invoke(shiftSnapshot);
                        }
                    }
                    catch (Exception ex)
                    {
                        StatusChanged?.Invoke($"Telemetry read issue • {ex.Message}");
                    }

                    return Task.CompletedTask;
                },
                OnError = error =>
                {
                    StatusChanged?.Invoke($"Telemetry error • {error.Message}");
                    return Task.CompletedTask;
                }
            };

            StatusChanged?.Invoke("Waiting for iRacing telemetry…");
            await client.Monitor(handlers, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Telemetry stopped • {ex.Message}");
        }
    }

    private RadarSnapshot? BuildSnapshot(ITelemetryClient<DynamicTelemetryData> client)
    {
        var playerCarIndex = ReadInt(client.GetValue("PlayerCarIdx"));
        if (playerCarIndex is null or < 0)
            return null;

        var trackPercentages = client.GetValue("CarIdxLapDistPct") as float[];
        var estimatedTimes = client.GetValue("CarIdxEstTime") as float[];
        var positions = client.GetValue("CarIdxPosition") as int[];
        var onPitRoad = client.GetValue("CarIdxOnPitRoad") as bool[];
        if (trackPercentages is null || estimatedTimes is null ||
            playerCarIndex.Value >= trackPercentages.Length || playerCarIndex.Value >= estimatedTimes.Length)
            return null;

        var playerPercent = trackPercentages[playerCarIndex.Value];
        var playerEstimatedTime = estimatedTimes[playerCarIndex.Value];
        if (!float.IsFinite(playerPercent) || playerPercent < 0 || playerPercent > 1 ||
            !float.IsFinite(playerEstimatedTime) || playerEstimatedTime < 0)
            return null;

        var sessionFlags = ReadInt(client.GetValue("SessionFlags")) ?? 0;
        var blueFlagActive = (sessionFlags & 0x20) != 0;

        var sideState = ReadInt(client.GetValue("CarLeftRight")) ?? 0;
        var (carsLeft, carsRight) = sideState switch
        {
            2 => (1, 0),
            3 => (0, 1),
            4 => (1, 1),
            5 => (2, 0),
            6 => (0, 2),
            _ => (0, 0)
        };

        var nearby = new List<RadarCar>();
        var count = trackPercentages.Length;

        for (var index = 0; index < count; index++)
        {
            // Lap distance is the key requirement for radar placement. Race position
            // can be zero/unavailable for cars in the pits or not yet classified,
            // so it must not cause an otherwise valid nearby car to be discarded.
            if (index == playerCarIndex.Value || index >= estimatedTimes.Length ||
                (onPitRoad is not null && index < onPitRoad.Length && onPitRoad[index]))
                continue;

            var otherPercent = trackPercentages[index];
            var otherEstimatedTime = estimatedTimes[index];
            if (!float.IsFinite(otherPercent) || otherPercent < 0 || otherPercent > 1 ||
                !float.IsFinite(otherEstimatedTime) || otherEstimatedTime < 0)
                continue;

            var deltaPercent = otherPercent - playerPercent;
            if (deltaPercent > 0.5f) deltaPercent -= 1f;
            if (deltaPercent < -0.5f) deltaPercent += 1f;

            // Lap distance determines ahead/behind; estimated-time values provide the gap.
            var deltaSeconds = Math.Abs(otherEstimatedTime - playerEstimatedTime) * Math.Sign(deltaPercent);
            var number = _carNumbers.TryGetValue(index, out var carNumber) ? carNumber : index.ToString(CultureInfo.InvariantCulture);
            var racePosition = positions is not null && index < positions.Length
                ? Math.Max(0, positions[index])
                : 0;
            nearby.Add(new RadarCar(index, number, racePosition, deltaSeconds));
        }

        return new RadarSnapshot(
            _trackName,
            positions[playerCarIndex.Value],
            carsLeft,
            carsRight,
            nearby.OrderBy(car => Math.Abs(car.DeltaSeconds)).ToArray(),
            blueFlagActive);
    }


    private ShiftSnapshot? BuildShiftSnapshot(ITelemetryClient<DynamicTelemetryData> client)
    {
        var playerIndex = ReadInt(client.GetValue("PlayerCarIdx"));
        if (playerIndex is null or < 0) return null;
        var rpm = ReadFloat(client.GetValue("RPM"));
        if (rpm is null || !float.IsFinite(rpm.Value) || rpm.Value < 0) return null;
        var gear = ReadInt(client.GetValue("Gear")) ?? 0;
        var indicator = ReadFloat(client.GetValue("ShiftIndicatorPct"));
        double normalized;
        if (_shiftLightFirstRpm is > 0 && _shiftLightLastRpm is > 0 &&
            _shiftLightLastRpm > _shiftLightFirstRpm)
        {
            normalized = Math.Clamp((rpm.Value - _shiftLightFirstRpm.Value) /
                (_shiftLightLastRpm.Value - _shiftLightFirstRpm.Value), 0f, 1f);
        }
        else
        {
            // Compatibility fallback for SDK/session versions that do not expose the
            // car-specific shift-light RPM thresholds.
            normalized = indicator is not null && float.IsFinite(indicator.Value)
                ? Math.Clamp(indicator.Value, 0f, 1f) : -1;
        }
        var profile = _carProfiles.TryGetValue(playerIndex.Value, out var found)
            ? found : (Name: "Current car", Key: "unknown-car");
        return new ShiftSnapshot(rpm.Value, gear, normalized, profile.Name, profile.Key);
    }

    private static float? ReadFloatProperty(object? source, string propertyName)
    {
        if (source is null) return null;
        try
        {
            var property = source.GetType().GetProperty(propertyName);
            var value = property?.GetValue(source);
            if (value is null) return null;
            return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        }
        catch { return null; }
    }

    private static float? ReadFloat(object? value) => value switch
    {
        float number => number,
        double number when double.IsFinite(number) => (float)number,
        int number => number,
        _ => null
    };

    private static int? ReadInt(object? value) => value switch
    {
        int number => number,
        short number => number,
        byte number => number,
        long number when number >= int.MinValue && number <= int.MaxValue => (int)number,
        int[] numbers when numbers.Length > 0 => numbers[0],
        short[] numbers when numbers.Length > 0 => numbers[0],
        byte[] numbers when numbers.Length > 0 => numbers[0],
        long[] numbers when numbers.Length > 0 && numbers[0] >= int.MinValue && numbers[0] <= int.MaxValue => (int)numbers[0],
        _ => null
    };


    public async ValueTask DisposeAsync()
    {
        if (_cancellation is null)
            return;

        await _cancellation.CancelAsync();
        if (_monitorTask is not null)
        {
            try { await _monitorTask; }
            catch (OperationCanceledException) { }
        }

        _cancellation.Dispose();
        _cancellation = null;
    }
}
