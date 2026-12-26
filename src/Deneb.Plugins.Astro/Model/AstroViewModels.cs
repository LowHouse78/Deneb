namespace Deneb.Plugins.Astro.Model;

/*
 * Kachel- und Detaildaten des Astro-Plugins (JSON in camelCase, Zeiten UTC).
 * Das Backend liefert die Werte je gespeichertem Bild wie StarMessenger/StarBoard; Diagramme, Ausreißer und
 * Grenzlinien berechnet das Frontend, weil die Grenzwerte dort einstellbar sind (Einstellungen → Grenzlinien).
 */

/// <summary>Woher die Daten kommen. <see cref="None"/> = noch keine Datenquelle eingerichtet.</summary>
public enum AstroSourceKind
{
    None,
    Demo,

    /// <summary>Von StarMessenger gesendet.</summary>
    StarMessenger,
}

/// <summary>
/// Grenzwerte aus den „StarMessage bei Bedingung“-Triggern von StarMessenger (<c>HFR &gt;</c>, <c>RMSTotal &gt;</c>,
/// <c>Stars &lt;</c>); bei mehreren Bedingungen gilt die strengste. <c>null</c> = keine Bedingung für diesen Wert.
/// </summary>
public sealed record AstroThresholds(double? HfrMax, double? RmsMax, int? StarsMin)
{
    public static readonly AstroThresholds None = new(null, null, null);
}

/// <summary>Eine Session = Bilder desselben Ziels ohne Lücke von mehr als 4 Stunden, auch über Mitternacht.</summary>
/// <param name="Id">Kennung für <c>/api/plugins/astro/detail/{id}</c>; bleibt gleich, während die Session wächst.</param>
/// <param name="IsLive">Es kommen noch Bilder (Sequenz läuft).</param>
/// <param name="IntegrationSeconds">Summe der Belichtungszeiten.</param>
/// <param name="Filters">Filter in der Reihenfolge ihres ersten Auftretens.</param>
public sealed record AstroSessionInfo(
    string Id,
    string? Target,
    bool IsLive,
    int FrameCount,
    double IntegrationSeconds,
    IReadOnlyList<string> Filters,
    DateTimeOffset FirstExposureStart,
    DateTimeOffset LastExposureEnd);

/// <summary>Kurzform eines Bildes: Zeit, Filter, Guiding und Bildqualität (Kachel und Vergleich).</summary>
/// <param name="RmsTotal">Guiding-RMS in Bogensekunden (″), ebenso <paramref name="RmsRa"/> und <paramref name="RmsDec"/>.</param>
/// <param name="SkyQuality">Himmelsqualität in mag/″².</param>
public sealed record AstroFrameSummary(
    DateTimeOffset ExposureStart,
    DateTimeOffset ExposureEnd,
    string? Filter,
    double? Hfr,
    int? Stars,
    double? RmsTotal,
    double? RmsRa,
    double? RmsDec,
    double? SkyQuality);

/// <summary>Alle Werte eines gespeicherten Bildes – dieselben, aus denen die StarMessage gebaut wird.</summary>
/// <param name="Id">Eindeutig über alle Sessions; <see cref="AstroStarMessage.FrameId"/> verweist darauf.</param>
/// <param name="Duration">Belichtungszeit in s.</param>
/// <param name="Temperature">Fokussierer-, sonst Wetter-Temperatur in °C.</param>
/// <param name="RotatorPosition">Rotorposition (Himmel) in Grad; <paramref name="RotatorMechPosition"/> mechanisch.</param>
public sealed record AstroFrame(
    int Id,
    DateTimeOffset ExposureStart,
    DateTimeOffset ExposureEnd,
    string? Filter,
    double? Duration,
    double? Hfr,
    int? Stars,
    double? RmsTotal,
    double? RmsRa,
    double? RmsDec,
    double? Mean,
    double? Median,
    double? Min,
    double? Max,
    double? StdDev,
    double? Mad,
    double? Temperature,
    double? SkyQuality,
    int? Bortle,
    int? FocuserPosition,
    double? RotatorPosition,
    double? RotatorMechPosition)
{
    public AstroFrameSummary ToSummary() =>
        new(ExposureStart, ExposureEnd, Filter, Hfr, Stars, RmsTotal, RmsRa, RmsDec, SkyQuality);
}

/// <summary>Erfüllte Bedingung einer StarMessage, z. B. <c>RMSTotal &gt; 1.0</c>, gemessen <c>1.23</c>, 3× in Folge.</summary>
/// <param name="Parameter">Name aus den StarMessenger-Einstellungen: <c>RMSTotal</c>, <c>HFR</c>, <c>Stars</c> …</param>
/// <param name="Operator"><c>&lt;</c>, <c>&gt;</c>, <c>=</c>, <c>≠</c></param>
/// <param name="Value">Schwelle, invariante Kultur (<c>"1.0"</c>).</param>
/// <param name="Actual">Messwert des auslösenden Bildes, invariante Kultur; <c>null</c>, wenn das Bild fehlt.</param>
public sealed record AstroMessageCondition(string Parameter, string Operator, string Value, string? Actual, int ConsecutiveCount);

/// <summary>Gesendete (oder fehlgeschlagene) StarMessage.</summary>
/// <param name="FrameId">Bild, zu dem die Nachricht gehört (<see cref="AstroFrame.Id"/>), falls bekannt.</param>
/// <param name="TriggerKind"><c>exposures</c> (nach X Bildern), <c>condition</c> (Bedingung), <c>instruction</c> (Anweisung in der Sequenz).</param>
/// <param name="Channels"><c>pushover</c>, <c>ntfy</c>, <c>email</c>.</param>
public sealed record AstroStarMessage(
    DateTimeOffset SentAt,
    int? FrameId,
    string TriggerKind,
    string Title,
    string? Detail,
    IReadOnlyList<string> Channels,
    bool Success,
    IReadOnlyList<AstroMessageCondition> Conditions);

/// <summary>Kachel: laufende bzw. letzte Session mit Guiding- und HFR-Verlauf.</summary>
/// <param name="FetchedAt">Letzter erfolgreicher Abruf der Quelle.</param>
/// <param name="Session"><c>null</c>, solange die Quelle noch keine Session kennt.</param>
/// <param name="Compare">Direkt vorige Session, auch mit anderem Ziel (für den Vergleich); <c>null</c> = keine frühere.</param>
/// <param name="Frames">Bilder der Session, älteste zuerst.</param>
public sealed record AstroTileData(
    AstroSourceKind Source,
    DateTimeOffset? FetchedAt,
    AstroSessionInfo? Session,
    AstroSessionInfo? Compare,
    AstroThresholds Thresholds,
    IReadOnlyList<AstroFrameSummary> Frames);

/// <summary>
/// Detailansicht einer Session: alle Werte je Bild, StarMessages, Vergleich und Vorschau des letzten Bildes.
/// <c>/detail</c> liefert die neueste Session, <c>/detail/{id}</c> eine bestimmte.
/// </summary>
/// <param name="Sessions">Alle Sessions zum Blättern, älteste zuerst (ohne Bilder).</param>
/// <param name="Messages">StarMessages der Session, älteste zuerst (Nummerierung #1, #2 … im Frontend).</param>
/// <param name="CompareFrames">Bilder der vorigen Session (leer ohne <paramref name="Compare"/>).</param>
/// <param name="PreviewDataUrl">Vorschau des letzten Bildes als <c>data:</c>-URL, sonst <c>null</c>.</param>
public sealed record AstroDetailData(
    AstroSourceKind Source,
    DateTimeOffset? FetchedAt,
    IReadOnlyList<AstroSessionInfo> Sessions,
    AstroSessionInfo? Session,
    AstroSessionInfo? Compare,
    AstroThresholds Thresholds,
    IReadOnlyList<AstroFrame> Frames,
    IReadOnlyList<AstroStarMessage> Messages,
    IReadOnlyList<AstroFrameSummary> CompareFrames,
    string? PreviewDataUrl);
