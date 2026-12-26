using Deneb.Plugins.Auto.Toyota;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>Liest jede (anonymisierte) Beispielantwort und prüft die Werte, die die UI braucht.</summary>
public class ToyotaParsingTests
{
    private const string Vin = "VIN00000000000000";
    private readonly IToyotaApiClient _client = Fixtures.FakeClient();
    private readonly CancellationToken _ct = CancellationToken.None;

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Electric_status()
    {
        var s = await _client.GetElectricStatusAsync(_ct);

        Assert.Equal(69, s.BatteryLevel);
        Assert.Equal("none", s.ChargingStatus);
        Assert.Equal(new Distance(350.6, "km"), s.EvRange);
        Assert.Equal(new Distance(326.1, "km"), s.EvRangeWithAc);
        Assert.Equal(new Distance(326.1, "km"), s.TotalRangeWithAc);
        Assert.Equal(Utc("2026-12-15T12:26:32Z"), s.LastUpdateTimestamp);
        Assert.Equal(Utc("2026-12-14T17:18:04Z"), s.DcmTimestamp);
        Assert.Equal(TimeSpan.Zero, s.DcmTimestamp!.Value.Offset);
        Assert.Null(s.RemainingChargeTime); // fehlt, solange das Auto nicht lädt
    }

    [Fact]
    public async Task Electric_status_while_charging_has_the_remaining_time()
    {
        var dir = Path.Combine(Path.GetTempPath(), "deneb-auto-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var json = Fixtures.Read(ToyotaEndpoint.ElectricStatus)
                .Replace("\"chargingStatus\": \"none\"", "\"chargingStatus\": \"charging\", \"remainingChargeTime\": 95", StringComparison.Ordinal);
            await File.WriteAllTextAsync(Path.Combine(dir, FakeToyotaApiClient.FileNameFor(ToyotaEndpoint.ElectricStatus)), json, _ct);

            var s = await Fixtures.FakeClient(dir).GetElectricStatusAsync(_ct);

            Assert.Equal(("charging", 95), (s.ChargingStatus, s.RemainingChargeTime));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Telemetry()
    {
        var t = await _client.GetTelemetryAsync(_ct);

        Assert.Equal("E", t.FuelType);
        Assert.Equal(new Distance(491, "km"), t.Odometer);
        Assert.Equal(69, t.BatteryLevel);
        Assert.Equal(new Distance(326, "km"), t.DistanceToEmpty);
        Assert.Equal(Utc("2026-12-14T17:18:04Z"), t.Timestamp);
        Assert.Equal("none", t.ChargingStatus);
    }

    [Fact]
    public async Task Location()
    {
        var l = await _client.GetLocationAsync(_ct);

        Assert.Equal(Vin, l.Vin);
        Assert.Equal(Utc("2026-12-14T17:09:02Z"), l.LastTimestamp);
        Assert.Equal(new VehicleLocation("Last Parked", 50.0, 8.0, Utc("2026-12-14T17:08:02Z")), l.VehicleLocation);
    }

    [Fact]
    public async Task Vehicle_status()
    {
        var v = await _client.GetVehicleStatusAsync(_ct);

        Assert.Equal(Vin, v.Vin);
        Assert.Equal("ok", v.OverallStatus);
        Assert.Equal(0, v.OverallWarningCounts);
        Assert.True(v.LeftHandDrive);

        var doors = v.Doors!;
        foreach (var door in new[] { doors.Driver, doors.Passenger, doors.RearLeft, doors.RearRight, doors.RearBack })
        {
            Assert.Equal("locked", door!.LockStatus!.Status);
            Assert.Equal("close", door.OpenStatus!.Status);
            Assert.Equal(Utc("2026-12-14T17:12:40Z"), door.LockStatus.LastUpdateTimestamp);
        }
        Assert.Null(doors.Hood!.LockStatus);
        Assert.Equal("close", doors.Hood.OpenStatus!.Status);

        var w = v.Windows!;
        Assert.All(new[] { w.Driver, w.Passenger, w.RearLeft, w.RearRight }, s => Assert.Equal("close", s!.Status));
        var l = v.Lights!;
        Assert.All(new[] { l.Hazard, l.Tail, l.Head }, s => Assert.Equal("off", s!.Status));

        Assert.Equal(new RearSeatReminder(Utc("2026-12-14T17:25:14Z"), "notDetected", false), v.RearSeatReminder);
    }

    [Fact]
    public async Task Vehicle_health_reads_severity_from_string()
    {
        var h = await _client.GetVehicleHealthAsync(_ct);

        Assert.Equal(Vin, h.Vin);
        Assert.Equal(Utc("2026-12-15T13:39:29.455Z"), h.WngLastUpdTime);
        var warning = Assert.Single(h.Warning!);
        Assert.Equal("TIRW", warning.WngCode);
        Assert.Equal("Tire Pressure Warning System", warning.WngDesc);
        Assert.Equal("Maintenance", warning.WngFilterType);
        Assert.Equal(4, warning.Severity);
        Assert.Equal(Utc("2026-12-12T12:41:23Z"), warning.WngDcmTime);
        Assert.Equal(["bookService", "contactDealer", "contactRsa"], warning.Cta!);
    }

    [Fact]
    public async Task Climate_status()
    {
        var c = await _client.GetClimateStatusAsync(_ct);

        Assert.Equal("stopped", c.Status);
    }

    [Fact]
    public async Task Service_history_reads_mileage_from_string()
    {
        var s = await _client.GetServiceHistoryAsync(_ct);

        Assert.Collection(
            s.ServiceHistories!,
            e =>
            {
                Assert.Equal("RPR", e.ServiceCategory);
                Assert.Equal(new DateOnly(2026, 12, 7), e.ServiceDate);
                Assert.Equal(10, e.Mileage);
                Assert.Equal("km", e.Unit);
                Assert.Equal("Autohaus Muster GmbH", e.ServiceProvider);
            },
            e =>
            {
                Assert.Equal("VDE", e.ServiceCategory);
                Assert.Equal(new DateOnly(2026, 12, 3), e.ServiceDate);
                Assert.Equal(0, e.Mileage);
            });
    }

    [Fact]
    public async Task Notifications_are_flattened_newest_first()
    {
        var n = await _client.GetNotificationsAsync(_ct);

        Assert.Equal(13, n.Count);
        Assert.True(n.Zip(n.Skip(1)).All(p => p.First.NotificationDate >= p.Second.NotificationDate));

        var first = n[0];
        Assert.Equal("vehilclestatus_notification_charge_interrupted", first.MessageKey);
        Assert.Equal("Fernzugriff", first.Title);
        Assert.Equal("ChargingAlert", first.Category);
        Assert.Equal(Utc("2026-12-13T13:51:54.619Z"), first.NotificationDate);
        Assert.True(first.IsRead);
        Assert.Equal($"{Vin}: Der Ladevorgang Ihres Fahrzeugs wurde unterbrochen.", first.Message);

        Assert.Contains(n, x => x.Message == $"{Vin}: Die Heckklappe ist geöffnet.");
        Assert.Contains(n, x => x.Vin is null);
    }
}
