using Deneb.Plugins.Auto.Toyota;

namespace Deneb.Plugins.Auto.Model;

// Antworten von GET /api/plugins/auto/tile und …/detail (JSON: camelCase, Enums als String, Zeiten UTC).
// Prinzip: Das Backend übersetzt API-Codes mit offenem Wertebereich (messageKey, wngcode, Service-Kategorie)
// in deutsche Titel und liefert für feste Zustände strukturierte Werte (bool, Enum, Listen betroffener Teile).
// Formatierung (Datum in Europe/Berlin, „gestern 18:18“, Zahlen, Beschriftungen fester Zustände) macht Angular.
// Ein Abschnitt ist null, solange sein Endpunkt noch nie erfolgreich abgerufen wurde.

/// <summary>Kachel auf dem Startbildschirm (2×2): Ladestand, Reichweite und Laufleistung.</summary>
/// <param name="FetchedAt">Zeitpunkt des Abrufs („Abgerufen HH:MM“).</param>
/// <param name="VehicleReportedAt">Letzte Meldung des Fahrzeugs („Fahrzeug: gestern 18:18“).</param>
/// <param name="Mileage">Wie in der Detailansicht; <c>null</c>, wenn <c>Auto:Mileage:StartDate</c> fehlt.</param>
public sealed record AutoTileData(
    DateTimeOffset FetchedAt,
    DateTimeOffset? VehicleReportedAt,
    ChargingInfo? Charging,
    RangeInfo? Range,
    MileageInfo? Mileage);

/// <summary>Detailansicht Autostatus.</summary>
/// <param name="VinSuffix">Letzte 6 Zeichen der VIN für den Header („VIN …123456“).</param>
/// <param name="Mileage">Laufleistung im Vertragsjahr und -monat; <c>null</c>, wenn <c>Auto:Mileage:StartDate</c> fehlt.</param>
/// <param name="Notifications">Neueste zuerst; Gruppierung nach Tag macht die UI (Europe/Berlin).</param>
/// <param name="Sources">Abrufstatus je Endpunkt – zeigt, welche Teile veraltet sind oder fehlen.</param>
public sealed record AutoDetailData(
    DateTimeOffset FetchedAt,
    DateTimeOffset? VehicleReportedAt,
    string? VinSuffix,
    ChargingInfo? Charging,
    RangeInfo? Range,
    ParkingLocation? Location,
    VehicleInfo? Vehicle,
    ClimateInfo? Climate,
    int? OdometerKm,
    MileageInfo? Mileage,
    IReadOnlyList<WarningItem>? Warnings,
    NotificationSummary? NotificationSummary,
    IReadOnlyList<NotificationItem>? Notifications,
    IReadOnlyList<ServiceItem>? ServiceHistory,
    IReadOnlyList<SourceStatus> Sources);

public enum ChargingState
{
    /// <summary>API: "none".</summary>
    NotCharging,

    /// <summary>API: "charging".</summary>
    Charging,

    /// <summary>Anderer Wert; steht in <see cref="ChargingInfo.RawStatus"/>.</summary>
    Unknown,
}

/// <param name="BatteryLevel">Ladestand in %.</param>
/// <param name="LastEvent">Letzte Lade-Benachrichtigung („Zuletzt: Laden unterbrochen, So 14:51“).</param>
/// <param name="EstimatedFullAt">
/// Voraussichtlich voll: Meldezeit des Fahrzeugs + Restladezeit. Nur beim Laden; <c>null</c> ohne plausible Restladezeit.
/// </param>
public sealed record ChargingInfo(
    int? BatteryLevel,
    ChargingState State,
    string? RawStatus,
    NotificationItem? LastEvent,
    DateTimeOffset? EstimatedFullAt = null);

/// <summary>Reichweiten in km, gerundet.</summary>
public sealed record RangeInfo(int? WithAcKm, int? WithoutAcKm);

/// <param name="IsOn">Alles außer "stopped" gilt als an.</param>
public sealed record ClimateInfo(bool IsOn, string? RawStatus);

/// <param name="Count">Anzahl aller Benachrichtigungen.</param>
/// <param name="UnreadCount">Davon ungelesen (0 → „alle gelesen“).</param>
public sealed record NotificationSummary(int Count, int UnreadCount);

/// <summary>Laufleistung gegenüber dem erlaubten Kontingent (Konfiguration <c>Auto:Mileage</c>).</summary>
/// <param name="StartDate">Beginn des ersten Vertragsjahres.</param>
/// <param name="AnnualLimitKm">Erlaubte km je Vertragsjahr.</param>
/// <param name="WarnAtPercent">Ab diesem Anteil gilt ein Zeitraum als knapp (<see cref="MileagePeriod.Warning"/>).</param>
/// <param name="Year">Laufendes Vertragsjahr; <c>null</c> vor dem Starttag oder solange ein Kilometerstand fehlt.</param>
/// <param name="Month">Laufender Vertragsmonat (ein Zwölftel des Jahreskontingents); <c>null</c> wie <paramref name="Year"/>.</param>
public sealed record MileageInfo(DateOnly StartDate, int AnnualLimitKm, int WarnAtPercent, MileagePeriod? Year, MileagePeriod? Month);

/// <summary>Ein Vertragsjahr oder -monat (Kalendertage in Europe/Berlin).</summary>
/// <param name="End">Letzter Tag des Zeitraums (einschließlich).</param>
/// <param name="LimitKm">Erlaubte km im Zeitraum.</param>
/// <param name="DrivenKm">Gefahrene km seit <paramref name="CountedFrom"/>.</param>
/// <param name="Percent"><paramref name="DrivenKm"/> / <paramref name="LimitKm"/> in %, abgerundet; kann über 100 liegen.</param>
/// <param name="Warning"><paramref name="Percent"/> hat <see cref="MileageInfo.WarnAtPercent"/> erreicht → Balken rot.</param>
/// <param name="CountedFrom">
/// Ab wann gezählt wird: <paramref name="Start"/>, wenn der Kilometerstand zu Beginn bekannt ist (Konfiguration oder
/// letzte Meldung vor Mitternacht); sonst der Tag der ersten Meldung danach – der Wert ist dann zu niedrig.
/// </param>
public sealed record MileagePeriod(
    DateOnly Start,
    DateOnly End,
    int LimitKm,
    int DrivenKm,
    int Percent,
    bool Warning,
    DateOnly CountedFrom);

/// <param name="Since">Seit wann das Fahrzeug dort steht („seit gestern, 18:08“).</param>
/// <param name="RawLabel">z. B. "Last Parked".</param>
public sealed record ParkingLocation(double Latitude, double Longitude, DateTimeOffset? Since, string? RawLabel);

/// <param name="StatusAt">Stand der Fahrzeugdaten („Stand gestern, 18:12“).</param>
/// <param name="HoodOpen"><c>null</c>, wenn die API die Motorhaube nicht meldet.</param>
public sealed record VehicleInfo(
    DateTimeOffset? StatusAt,
    DoorsInfo Doors,
    WindowsInfo Windows,
    bool? HoodOpen,
    LightsInfo Lights,
    RearSeatInfo? RearSeat);

/// <summary>Türen inkl. Heckklappe ("driver", "passenger", "rearLeft", "rearRight", "rearBack").</summary>
/// <param name="Count">Anzahl gemeldeter Türen.</param>
/// <param name="Unlocked">Nicht als "locked" gemeldete Türen (unbekannte Werte zählen als unverriegelt).</param>
/// <param name="Open">Nicht als "close" gemeldete Türen (unbekannte Werte zählen als offen).</param>
public sealed record DoorsInfo(int Count, IReadOnlyList<string> Unlocked, IReadOnlyList<string> Open)
{
    public bool AllLocked => Count > 0 && Unlocked.Count == 0;

    public bool AllClosed => Count > 0 && Open.Count == 0;
}

/// <summary>Fenster ("driver", "passenger", "rearLeft", "rearRight").</summary>
public sealed record WindowsInfo(int Count, IReadOnlyList<string> Open)
{
    public bool AllClosed => Count > 0 && Open.Count == 0;
}

/// <summary>Lichter ("hazard" = Warnblinker, "tail", "head").</summary>
/// <param name="On">Nicht als "off" gemeldete Lichter.</param>
public sealed record LightsInfo(int Count, IReadOnlyList<string> On)
{
    public bool AllOff => Count > 0 && On.Count == 0;
}

/// <param name="Reason">z. B. "notDetected".</param>
public sealed record RearSeatInfo(bool Warning, string? Reason);

/// <param name="Code">API-Code, z. B. "TIRW".</param>
/// <param name="Title">Deutscher Titel („Reifendruck-Warnsystem“); bei unbekanntem Code die API-Beschreibung.</param>
/// <param name="ShortTitle">Kurzform („Reifendruck“).</param>
/// <param name="Category">Deutsch, z. B. „Wartung“; bei unbekanntem Wert der API-Wert.</param>
/// <param name="Since">Seit wann die Warnung besteht.</param>
public sealed record WarningItem(
    string Code,
    string Title,
    string ShortTitle,
    string? Category,
    int? Severity,
    DateTimeOffset? Since);

public enum NotificationKind
{
    /// <summary>Laden (Farbe --c2).</summary>
    Charging,

    /// <summary>Fahrzeugwarnung (Farbe --warn).</summary>
    Warning,

    /// <summary>Unbekannter messageKey.</summary>
    Info,
}

/// <param name="Title">Deutscher Titel („Ladevorgang unterbrochen“); bei unbekanntem Key der API-Titel.</param>
/// <param name="Subtitle">„Laden · Fernzugriff“, „Fahrzeugstatus“; bei unbekanntem Key der Text ohne VIN.</param>
/// <param name="Icon">Symbol-Name für die UI: charge, unlock, rear, driver, multi, info.</param>
/// <param name="Key">Original-messageKey (zur Fehlersuche).</param>
public sealed record NotificationItem(
    string? Id,
    DateTimeOffset? At,
    string Title,
    string? Subtitle,
    NotificationKind Kind,
    string Icon,
    bool IsRead,
    string? Key);

/// <param name="Category">API-Code, z. B. "RPR".</param>
/// <param name="Title">Deutsch, z. B. „Reparatur“; bei unbekanntem Code der Code.</param>
public sealed record ServiceItem(DateOnly? Date, string? Category, string Title, string? Provider, int? MileageKm);

/// <param name="LastSuccess">Letzter erfolgreicher Abruf; <c>null</c> = noch nie.</param>
/// <param name="LastError">Fehler des letzten Abrufs; <c>null</c> = erfolgreich. Daten stammen dann vom <paramref name="LastSuccess"/>.</param>
public sealed record SourceStatus(ToyotaEndpoint Endpoint, DateTimeOffset? LastSuccess, string? LastError);
