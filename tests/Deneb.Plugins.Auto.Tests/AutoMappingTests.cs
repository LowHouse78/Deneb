using Deneb.Plugins.Auto.Mapping;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>Übersetzung der API-Codes und Ableitung der Fahrzeugzustände, mit konstruierten Werten.</summary>
public class AutoMappingTests
{
    private const string Vin = "VIN00000000000000";
    private static readonly DateTimeOffset At = new(2026, 12, 12, 14, 19, 34, TimeSpan.Zero);

    private static Notification Note(string? key, string? title = "Fahrzeugstatus", string? message = null, string? category = null, bool? isRead = true) =>
        new("m1", title, message ?? $"{Vin}: Text.", key, [Vin], isRead, At, null, category, null, "alert", Vin, null);

    [Theory]
    [InlineData("vehilclestatus_notification_charge_interrupted", "Ladevorgang unterbrochen", "Laden · Fernzugriff", NotificationKind.Charging, "charge")]
    [InlineData("vehiclestatus_notification_charge_complete", "Vollständig geladen", "Laden · Fernzugriff", NotificationKind.Charging, "charge")]
    [InlineData("vehiclestatus_alert_door_unlocked_multiple", "Fahrzeug nicht verriegelt", "Fahrzeugstatus", NotificationKind.Warning, "unlock")]
    [InlineData("vehiclestatus_alert_door_open_rear_back", "Heckklappe geöffnet", "Fahrzeugstatus", NotificationKind.Warning, "rear")]
    [InlineData("vehiclestatus_alert_door_open_driver", "Fahrertür geöffnet", "Fahrzeugstatus", NotificationKind.Warning, "driver")]
    [InlineData("vehiclestatus_alert_multipleitems", "Mehrere Fahrzeugwarnungen", "Fahrzeugstatus", NotificationKind.Warning, "multi")]
    public void Known_message_keys_get_german_titles(string key, string title, string subtitle, NotificationKind kind, string icon)
    {
        var apiTitle = kind == NotificationKind.Charging ? "Fernzugriff" : "Fahrzeugstatus";

        var item = AutoLabels.Notification(Note(key, apiTitle));

        Assert.Equal((title, subtitle, kind, icon), (item.Title, item.Subtitle, item.Kind, item.Icon));
        Assert.Equal(At, item.At);
        Assert.Equal(key, item.Key);
    }

    [Fact]
    public void Unknown_key_shows_api_title_and_message_without_vin()
    {
        var item = AutoLabels.Notification(Note("vehiclestatus_alert_window_open", "Fahrzeugstatus", $"{Vin}: Ein Fenster ist geöffnet.", "VehicleStatusAlert", isRead: false));

        Assert.Equal("Fahrzeugstatus", item.Title);
        Assert.Equal("Ein Fenster ist geöffnet.", item.Subtitle);
        Assert.Equal(NotificationKind.Warning, item.Kind);
        Assert.False(item.IsRead);
    }

    [Fact]
    public void Unknown_key_and_category_is_info()
    {
        var item = AutoLabels.Notification(Note(null, title: null, message: $"{Vin}: Neue Funktion verfügbar.", category: "Marketing"));

        Assert.Equal(("Neue Funktion verfügbar.", (string?)null, NotificationKind.Info, "info"), (item.Title, item.Subtitle, item.Kind, item.Icon));
    }

    [Theory]
    [InlineData("VIN0000000000TEST: Text", null, "Text")] // 17 Zeichen wie eine VIN, ohne Hinweis aus den Feldern
    [InlineData("ABC: Text", "ABC", "Text")]              // aus dem vin-Feld
    [InlineData("Text ohne Präfix", Vin, "Text ohne Präfix")]
    [InlineData("", Vin, "")]
    public void Strips_vin_prefix(string message, string? vin, string expected)
    {
        Assert.Equal(expected, AutoLabels.StripVinPrefix(message, vin, null));
    }

    [Fact]
    public void Unknown_warning_uses_api_description()
    {
        var item = AutoLabels.Warning(new VehicleWarning("XYZ", "S", "Brake Fluid Low", At, "Safety", null, 2));

        Assert.Equal(new WarningItem("XYZ", "Brake Fluid Low", "Brake Fluid Low", "Safety", 2, At), item);
    }

    [Fact]
    public void Unknown_service_category_shows_code()
    {
        var item = AutoLabels.Service(new ServiceHistoryEntry("1", new DateOnly(2027, 1, 5), "MNT", "Autohaus Muster GmbH", 15000, "km", null, false));

        Assert.Equal("MNT", item.Title);
    }

    [Theory]
    [InlineData("none", ChargingState.NotCharging)]
    [InlineData("charging", ChargingState.Charging)]
    [InlineData("chargeComplete", ChargingState.Unknown)]
    [InlineData(null, ChargingState.Unknown)]
    public void Charging_state(string? raw, ChargingState expected)
    {
        var s = AutoSourceData.Empty with
        {
            Electric = new Slot<ElectricStatus>(new ElectricStatus(80, raw, null, null, null, null, null), At, null),
        };

        var charging = AutoViewBuilder.Charging(s, null)!;

        Assert.Equal(expected, charging.State);
        Assert.Equal(raw, charging.RawStatus);
    }

    [Theory]
    [InlineData("charging", 100, "2026-12-12T15:59:34Z")] // Meldung 14:19:34 + 100 min
    [InlineData("charging", 65535, null)] // Platzhalter
    [InlineData("charging", 0, null)]
    [InlineData("charging", null, null)]
    [InlineData("none", 100, null)] // nur beim Laden
    public void Estimated_full_time_counts_from_the_vehicle_report(string raw, int? remaining, string? expected)
    {
        var s = AutoSourceData.Empty with
        {
            Electric = new Slot<ElectricStatus>(
                new ElectricStatus(80, raw, null, null, null, At.AddMinutes(30), At, remaining), At.AddHours(2), null),
        };

        var charging = AutoViewBuilder.Charging(s, null)!;

        Assert.Equal(expected is null ? null : DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), charging.EstimatedFullAt);
    }

    [Fact]
    public void Ranges_are_rounded_and_fall_back_to_telemetry()
    {
        var s = AutoSourceData.Empty with
        {
            Telemetry = new Slot<Telemetry>(new Telemetry("E", null, 50, new Distance(200.5, "km"), At, "none"), At, null),
        };

        Assert.Equal(new RangeInfo(201, null), AutoViewBuilder.Range(s));
    }

    [Theory]
    [InlineData("stopped", false)]
    [InlineData("started", true)]
    [InlineData(null, false)]
    public void Climate_is_on_unless_stopped(string? status, bool isOn)
    {
        Assert.Equal(isOn, AutoViewBuilder.Climate(new ClimateStatus(status))!.IsOn);
    }

    [Fact]
    public void Vehicle_lists_unlocked_and_open_parts()
    {
        static StatusValue S(string? status) => new(status, At);
        var status = new VehicleStatus(
            Vin, At, "ok", 0, 0, true,
            new VehicleDoors(
                Driver: new Door(S("unlocked"), S("open")),
                Passenger: new Door(S("locked"), S("close")),
                RearLeft: new Door(S("locked"), S("close")),
                RearRight: new Door(S("locked"), S("unbekannt")),
                RearBack: new Door(null, S("close")),
                Hood: new Door(null, S("open"))),
            new VehicleWindows(S("close"), S("open"), S("close"), null),
            new VehicleLights(S("on"), S("off"), S("off")),
            new RearSeatReminder(At, "detected", true));

        var v = AutoViewBuilder.Vehicle(status)!;

        Assert.Equal(5, v.Doors.Count);
        Assert.Equal(["driver", "rearBack"], v.Doors.Unlocked);
        Assert.Equal(["driver", "rearRight"], v.Doors.Open);
        Assert.False(v.Doors.AllLocked);
        Assert.Equal(3, v.Windows.Count);
        Assert.Equal(["passenger"], v.Windows.Open);
        Assert.True(v.HoodOpen);
        Assert.Equal(["hazard"], v.Lights.On);
        Assert.Equal(new RearSeatInfo(true, "detected"), v.RearSeat);
    }

    [Fact]
    public void Open_window_alone_means_not_all_closed()
    {
        static StatusValue S(string status) => new(status, At);
        var closedDoor = new Door(S("locked"), S("close"));
        var status = new VehicleStatus(
            Vin, At, "ok", 0, 0, true,
            new VehicleDoors(closedDoor, closedDoor, closedDoor, closedDoor, closedDoor, new Door(null, S("close"))),
            new VehicleWindows(S("close"), S("close"), S("open"), S("close")),
            null,
            null);

        var v = AutoViewBuilder.Vehicle(status)!;

        Assert.True(v.Doors.AllLocked);
        Assert.True(v.Doors.AllClosed);
        Assert.Equal(["rearLeft"], v.Windows.Open);
        Assert.False(v.Windows.AllClosed);
        Assert.Equal(0, v.Lights.Count);
        Assert.False(v.Lights.AllOff);
        Assert.Null(v.RearSeat);
    }
}
