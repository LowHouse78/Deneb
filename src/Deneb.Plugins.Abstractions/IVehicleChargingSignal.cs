namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Optional registriert von Plugins, die unabhängig vom Fahrzeug wissen, ob gerade ein Auto lädt (PV: Wallbox).
/// Das Auto-Plugin fragt daraufhin das Fahrzeug, statt auf dessen nächste Meldung zu warten.
/// </summary>
public interface IVehicleChargingSignal
{
    /// <summary>Es lädt gerade ein Auto; <c>false</c> auch dann, wenn die Quelle nicht erreichbar ist. Thread-sicher.</summary>
    bool IsCharging { get; }
}
