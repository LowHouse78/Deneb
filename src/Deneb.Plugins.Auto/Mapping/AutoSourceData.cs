using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Mapping;

/// <summary>Ergebnis eines einzelnen Abrufs: Wert oder Fehlermeldung.</summary>
internal readonly record struct Fetched<T>(T? Value, string? Error)
    where T : class
{
    public bool Succeeded => Error is null;
}

/// <summary>Letzter erfolgreicher Wert eines Endpunkts plus Status des letzten Abrufs.</summary>
internal sealed record Slot<T>(T? Value, DateTimeOffset? LastSuccess, string? LastError)
    where T : class
{
    public static readonly Slot<T> Empty = new(null, null, null);

    /// <summary>Erfolg ersetzt den Wert; ein Fehler behält den alten Wert und merkt sich nur die Meldung.</summary>
    public Slot<T> Apply(Fetched<T> fetched, DateTimeOffset now) =>
        fetched.Succeeded ? new Slot<T>(fetched.Value, now, null) : this with { LastError = fetched.Error };
}

/// <summary>Stand aller Toyota-Endpunkte; wird bei jedem Refresh als neues Objekt erzeugt.</summary>
internal sealed record AutoSourceData(
    Slot<ElectricStatus> Electric,
    Slot<Telemetry> Telemetry,
    Slot<LocationInfo> Location,
    Slot<VehicleStatus> VehicleStatus,
    Slot<VehicleHealth> Health,
    Slot<ClimateStatus> Climate,
    Slot<ServiceHistorySummary> ServiceHistory,
    Slot<IReadOnlyList<Notification>> Notifications)
{
    public static readonly AutoSourceData Empty = new(
        Slot<ElectricStatus>.Empty,
        Slot<Telemetry>.Empty,
        Slot<LocationInfo>.Empty,
        Slot<VehicleStatus>.Empty,
        Slot<VehicleHealth>.Empty,
        Slot<ClimateStatus>.Empty,
        Slot<ServiceHistorySummary>.Empty,
        Slot<IReadOnlyList<Notification>>.Empty);

    public IReadOnlyList<SourceStatus> Sources =>
    [
        new(ToyotaEndpoint.ElectricStatus, Electric.LastSuccess, Electric.LastError),
        new(ToyotaEndpoint.Telemetry, Telemetry.LastSuccess, Telemetry.LastError),
        new(ToyotaEndpoint.Location, Location.LastSuccess, Location.LastError),
        new(ToyotaEndpoint.VehicleStatus, VehicleStatus.LastSuccess, VehicleStatus.LastError),
        new(ToyotaEndpoint.VehicleHealth, Health.LastSuccess, Health.LastError),
        new(ToyotaEndpoint.ClimateStatus, Climate.LastSuccess, Climate.LastError),
        new(ToyotaEndpoint.ServiceHistory, ServiceHistory.LastSuccess, ServiceHistory.LastError),
        new(ToyotaEndpoint.NotificationHistory, Notifications.LastSuccess, Notifications.LastError),
    ];

    /// <summary>Letzter Zeitpunkt, zu dem irgendein Endpunkt erfolgreich war („Abgerufen HH:MM“); <c>null</c> = noch nie.</summary>
    public DateTimeOffset? LastSuccess => Sources.Max(s => s.LastSuccess);

    /// <summary>Letzte Meldung des Fahrzeugs selbst (nicht der Cloud).</summary>
    public DateTimeOffset? VehicleReportedAt =>
        new[] { Electric.Value?.DcmTimestamp, Telemetry.Value?.Timestamp }.Max();
}
