using System.Globalization;
using System.Text.Json;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>
/// Die für die Anzeige gelesenen Werte aus dem Status des Wattpilot (Schlüssel wie in der App-Schnittstelle).
/// Fehlende oder unerwartete Werte sind <c>null</c>.
/// </summary>
/// <param name="CarState"><c>car</c>: 1 kein Fahrzeug, 2 lädt, 3 angesteckt/wartet, 4 fertig, 5 Fehler.</param>
/// <param name="PowerW"><c>nrg[11]</c>: Ladeleistung gesamt.</param>
/// <param name="PhaseCurrentsA"><c>nrg[4..6]</c>: Strom je Phase.</param>
/// <param name="SessionWh"><c>wh</c>: Energie seit dem Anstecken.</param>
/// <param name="TotalWh"><c>eto</c>: Zählerstand der Wallbox.</param>
/// <param name="LogicMode"><c>lmo</c>: 3 Standard, 4 Eco, 5 Nächste Fahrt.</param>
/// <param name="AllowedCurrentA"><c>acu</c>: Strom, mit dem das Fahrzeug gerade laden darf.</param>
/// <param name="RequestedCurrentA"><c>amp</c>: eingestellter Ladestrom.</param>
/// <param name="ChargingAllowed"><c>alw</c>: Laden ist gerade erlaubt.</param>
/// <param name="ErrorCode"><c>err</c>: 0 = kein Fehler.</param>
public sealed record WattpilotStatus(
    int? CarState,
    double? PowerW,
    IReadOnlyList<double?> PhaseCurrentsA,
    double? SessionWh,
    double? TotalWh,
    int? LogicMode,
    int? AllowedCurrentA,
    int? RequestedCurrentA,
    bool? ChargingAllowed,
    int? ErrorCode)
{
    public static WattpilotStatus From(IReadOnlyDictionary<string, JsonElement> status)
    {
        var nrg = status.TryGetValue("nrg", out var n) && n.ValueKind == JsonValueKind.Array ? n : default;
        double? Nrg(int index) => nrg.ValueKind == JsonValueKind.Array && nrg.GetArrayLength() > index ? Number(nrg[index]) : null;

        return new WattpilotStatus(
            Int(status, "car"),
            Nrg(11),
            [Nrg(4), Nrg(5), Nrg(6)],
            Double(status, "wh"),
            Double(status, "eto"),
            Int(status, "lmo"),
            Int(status, "acu"),
            Int(status, "amp"),
            status.TryGetValue("alw", out var alw) && alw.ValueKind is JsonValueKind.True or JsonValueKind.False ? alw.GetBoolean() : null,
            Int(status, "err"));
    }

    private static double? Double(IReadOnlyDictionary<string, JsonElement> status, string key) =>
        status.TryGetValue(key, out var value) ? Number(value) : null;

    private static int? Int(IReadOnlyDictionary<string, JsonElement> status, string key) =>
        Double(status, key) is { } d ? (int)Math.Round(d) : null;

    private static double? Number(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
        _ => null,
    };
}
