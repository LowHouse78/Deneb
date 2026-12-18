using Deneb.Plugins.Pv.Model;

namespace Deneb.Plugins.Pv.Mapping;

/// <summary>Übersetzungen von API-Werten. Unbekannte Werte fallen auf den API-Wert zurück.</summary>
internal static class PvLabels
{
    private static readonly Dictionary<string, string> BatteryModes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["normal"] = "Normalbetrieb",
        ["nearly depleted"] = "Fast leer",
        ["disabled"] = "Deaktiviert",
        ["service"] = "Servicemodus",
        ["charge boost"] = "Zwangsladung",
        ["suspended"] = "Pausiert",
        ["calibrate"] = "Kalibrierung",
        ["grid support"] = "Netzstützung",
        ["deplete recovery"] = "Tiefentladeschutz",
        ["battery full"] = "Voll",
    };

    public static string? BatteryMode(string? raw) =>
        raw is null ? null : BatteryModes.TryGetValue(raw.Trim(), out var label) ? label : raw;

    /// <summary>Statuscodes der Solar API v1 (Wechselrichter): 0–6 Start, 7 Betrieb, 8 Standby, 9 Bootloader, 10 Fehler.</summary>
    public static InverterState InverterState(int? statusCode) => statusCode switch
    {
        >= 0 and <= 6 => Model.InverterState.Startup,
        7 => Model.InverterState.Running,
        8 => Model.InverterState.Standby,
        9 => Model.InverterState.Bootloading,
        10 => Model.InverterState.Error,
        _ => Model.InverterState.Unknown,
    };
}
