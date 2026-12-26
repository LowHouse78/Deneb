using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Deneb.Plugins.Pv.Fronius.Dtos;

/// <summary>
/// <c>GetArchiveData.cgi</c>: aufgezeichnete Werte eines Tages, je Gerät (Wechselrichter, Zähler, Speicher) ein Eintrag.
/// Leer, wenn der Datamanager für den Tag nichts (mehr) hat.
/// </summary>
/// <remarks>Die Antwort benennt Zähler und Speicher mit ihrer Seriennummer; diese Schlüssel werden bewusst verworfen.</remarks>
public sealed record FroniusArchive(IReadOnlyList<FroniusArchiveNode> Nodes)
{
    internal static FroniusArchive Parse(JsonNode data)
    {
        // Ohne Daten kommt ein leeres Objekt, je nach Version auch ein leeres Array.
        var nodes = (data as JsonObject)?
            .Select(node => (node.Value as JsonObject)?["Data"] as JsonObject)
            .Where(channels => channels is not null)
            .Select(channels => new FroniusArchiveNode(channels!
                .Select(c => (c.Key, Values: Values((c.Value as JsonObject)?["Values"] as JsonObject)))
                .Where(c => c.Values.Count > 0)
                .ToDictionary(c => c.Key, c => c.Values, StringComparer.Ordinal)))
            .Where(node => node.Channels.Count > 0);
        return new FroniusArchive([.. nodes ?? []]);
    }

    private static IReadOnlyDictionary<int, double> Values(JsonObject? values)
    {
        var result = new Dictionary<int, double>();
        foreach (var (key, value) in values ?? [])
        {
            if (value?.GetValueKind() == JsonValueKind.Number
                && int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            {
                result[seconds] = value.GetValue<double>();
            }
        }
        return result;
    }
}

/// <param name="Channels">
/// Kanal (<see cref="FroniusArchiveChannels"/>) → Werte; Schlüssel = Sekunden seit Mitternacht nach der Uhr
/// (Ortszeit, bei der Zeitumstellung fehlt eine Stunde), Wert gilt für den Abschnitt, der dann <b>endet</b>.
/// </param>
public sealed record FroniusArchiveNode(IReadOnlyDictionary<string, IReadOnlyDictionary<int, double>> Channels)
{
    public double? Value(string channel, int seconds) =>
        Channels.TryGetValue(channel, out var values) && values.TryGetValue(seconds, out var value) ? value : null;
}

/// <summary>Abgefragte Kanäle des Archivs.</summary>
public static class FroniusArchiveChannels
{
    /// <summary>Abgegebene Wechselstromenergie im Abschnitt (Wh).</summary>
    public const string Produced = "EnergyReal_WAC_Sum_Produced";

    /// <summary>Aufgenommene Wechselstromenergie im Abschnitt (Wh); Hybrid lädt den Akku aus dem Netz.</summary>
    public const string Consumed = "EnergyReal_WAC_Sum_Consumed";

    /// <summary>Zählerstand Bezug (Wh).</summary>
    public const string ImportCounter = "EnergyReal_WAC_Plus_Absolute";

    /// <summary>Zählerstand Einspeisung (Wh).</summary>
    public const string ExportCounter = "EnergyReal_WAC_Minus_Absolute";

    /// <summary>Ladestand des Akkus (%).</summary>
    public const string StateOfCharge = "StateOfCharge_Relative";

    /// <summary>Strom der Module (A); mit <see cref="PvVoltage"/> multipliziert die PV-Leistung (Gleichstrom) des Hybrids.</summary>
    /// <remarks>
    /// „String 2“ gehört beim Hybrid <b>nicht</b> dazu: Dort meldet er den Akku beim Entladen (auch nachts, ~400 V) – mitgezählt
    /// erschiene Akkustrom als Erzeugung.
    /// </remarks>
    public const string PvCurrent = "Current_DC_String_1";

    /// <summary>Spannung der Module (V), siehe <see cref="PvCurrent"/>.</summary>
    public const string PvVoltage = "Voltage_DC_String_1";

    public static readonly IReadOnlyList<string> All =
        [Produced, Consumed, ImportCounter, ExportCounter, StateOfCharge, PvCurrent, PvVoltage];
}
