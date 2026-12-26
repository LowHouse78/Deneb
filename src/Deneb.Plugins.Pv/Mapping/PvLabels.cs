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

    /// <summary>Wattpilot <c>car</c>: 1 kein Fahrzeug, 2 lädt, 3 wartet, 4 fertig, 5 Fehler.</summary>
    public static VehicleChargeState VehicleState(int? carState) => carState switch
    {
        1 => VehicleChargeState.NoCar,
        2 => VehicleChargeState.Charging,
        3 => VehicleChargeState.Waiting,
        4 => VehicleChargeState.Complete,
        5 => VehicleChargeState.Error,
        _ => VehicleChargeState.Unknown,
    };

    /// <summary>Wattpilot <c>lmo</c> (Lademodus wie in der App); unbekannte Werte als Zahl.</summary>
    public static string? ChargeMode(int? logicMode) => logicMode switch
    {
        null => null,
        3 => "Standard",
        4 => "Eco",
        5 => "Nächste Fahrt",
        _ => $"Modus {logicMode}",
    };

    /// <summary>„Wattpilot Flex · Firmware 42.7“ aus Gerätetyp und Firmware der Begrüßung.</summary>
    public static string? Device(string? deviceType, string? firmware)
    {
        var name = deviceType switch
        {
            null or "" => null,
            "wattpilot" => "Wattpilot",
            "wattpilot_flex" => "Wattpilot Flex",
            _ => deviceType,
        };
        var parts = new[] { name, string.IsNullOrEmpty(firmware) ? null : $"Firmware {firmware}" }.Where(p => p is not null);
        var text = string.Join(" · ", parts);
        return text.Length == 0 ? null : text;
    }
}
