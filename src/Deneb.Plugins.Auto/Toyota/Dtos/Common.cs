namespace Deneb.Plugins.Auto.Toyota.Dtos;

// Typen für die Antworten der Toyota-API (Europa), abgeleitet aus echten Antworten
// (anonymisiert unter tests/Deneb.Plugins.Auto.Tests/Fixtures/toyota/).
// Die API ist nicht offiziell dokumentiert: Alle Felder sind nullable, Statuswerte bleiben Strings
// ("locked", "close", "none" …), damit unbekannte Werte das Lesen nicht abbrechen.
// Alle Zeitstempel sind UTC.

/// <summary>Jede Antwort enthält die Nutzdaten in <c>payload</c>; die übrigen Felder der Hülle unterscheiden sich je Endpunkt und werden ignoriert.</summary>
internal sealed record ToyotaEnvelope<T>(T? Payload);

/// <summary>Wert mit Einheit, z. B. <c>{ "value": 350.6, "unit": "km" }</c>.</summary>
public sealed record Distance(double Value, string? Unit);

/// <summary>Status mit Zeitpunkt, z. B. <c>{ "status": "locked", "lastUpdateTimestamp": "…" }</c>.</summary>
public sealed record StatusValue(string? Status, DateTimeOffset? LastUpdateTimestamp);
