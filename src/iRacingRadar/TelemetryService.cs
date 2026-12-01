using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using SVappsLAB.iRacingTelemetrySDK;

namespace iRacingRadar;

public sealed record RadarCar(int CarIndex, string CarNumber, int RacePosition, double DeltaMetres);

public sealed record RadarSnapshot(
    string TrackName,
    int PlayerRacePosition,
    int CarsLeft,
    int CarsRight,
    IReadOnlyList<RadarCar> NearbyCars);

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
    private double _trackLengthMetres;
    private string _trackName = "Waiting for session";

    public event Action<string>? StatusChanged;
    public event Action<RadarSnapshot>? SnapshotUpdated;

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
                    Volatile.Write(ref _trackLengthMetres, ParseTrackLengthMetres(session.WeekendInfo?.TrackLength));

                    _carNumbers.Clear();
                    foreach (var driver in session.DriverInfo?.Drivers ?? [])
                    {
                        if (driver.CarIdx >= 0 && !string.IsNullOrWhiteSpace(driver.CarNumber))
                            _carNumbers[driver.CarIdx] = driver.CarNumber;
                    }

                    StatusChanged?.Invoke($"Session loaded • {_trackName}");
                    return Task.CompletedTask;
                },
                OnTelemetryUpdate = _ =>
                {
                    try
                    {
                        var snapshot = BuildSnapshot(client);
                        if (snapshot is not null)
                            SnapshotUpdated?.Invoke(snapshot);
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
        var trackLength = Volatile.Read(ref _trackLengthMetres);

        if (playerCarIndex is null or < 0 || trackLength <= 0)
            return null;

        var trackPercentages = client.GetValue("CarIdxLapDistPct") as float[];
        var positions = client.GetValue("CarIdxPosition") as int[];
        if (trackPercentages is null ||
            playerCarIndex.Value >= trackPercentages.Length)
            return null;

        var playerPercent = trackPercentages[playerCarIndex.Value];
        if (!float.IsFinite(playerPercent) || playerPercent < 0 || playerPercent > 1)
            return null;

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
            if (index == playerCarIndex.Value)
                continue;

            var otherPercent = trackPercentages[index];
            if (!float.IsFinite(otherPercent) || otherPercent < 0 || otherPercent > 1)
                continue;

            var deltaPercent = otherPercent - playerPercent;
            if (deltaPercent > 0.5f) deltaPercent -= 1f;
            if (deltaPercent < -0.5f) deltaPercent += 1f;

            var deltaMetres = deltaPercent * trackLength;
            var number = _carNumbers.TryGetValue(index, out var carNumber) ? carNumber : index.ToString(CultureInfo.InvariantCulture);
            var racePosition = positions is not null && index < positions.Length
                ? Math.Max(0, positions[index])
                : 0;
            nearby.Add(new RadarCar(index, number, racePosition, deltaMetres));
        }

        return new RadarSnapshot(
            _trackName,
            positions[playerCarIndex.Value],
            carsLeft,
            carsRight,
            nearby.OrderBy(car => Math.Abs(car.DeltaMetres)).ToArray());
    }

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

    private static double ParseTrackLengthMetres(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        var match = Regex.Match(value, @"(?<amount>\d+(?:\.\d+)?)\s*(?<unit>km|mi)", RegexOptions.IgnoreCase);
        if (!match.Success ||
            !double.TryParse(match.Groups["amount"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            return 0;

        return match.Groups["unit"].Value.Equals("mi", StringComparison.OrdinalIgnoreCase)
            ? amount * 1609.344
            : amount * 1000.0;
    }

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
