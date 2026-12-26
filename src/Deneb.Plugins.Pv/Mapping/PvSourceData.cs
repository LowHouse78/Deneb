using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;

namespace Deneb.Plugins.Pv.Mapping;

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

    /// <summary>Schon einmal abgefragt (erfolgreich oder nicht).</summary>
    public bool Attempted => LastSuccess is not null || LastError is not null;
}

/// <summary>Stand einer Anlage (Datamanager); wird bei jedem Refresh als neues Objekt erzeugt.</summary>
/// <param name="DeviceInfoAttempt">Letzter Abruf von Wechselrichter-Status und Speicher (seltener als der Leistungsfluss).</param>
internal sealed record SystemSources(
    FroniusSystemOptions System,
    Slot<FroniusResponse<PowerFlow>> PowerFlow,
    Slot<FroniusResponse<IReadOnlyDictionary<string, InverterInfo>>> Inverters,
    Slot<FroniusResponse<IReadOnlyDictionary<string, StorageDevice>>> Storage,
    DateTimeOffset? DeviceInfoAttempt)
{
    public static SystemSources Empty(FroniusSystemOptions system) => new(
        system,
        Slot<FroniusResponse<PowerFlow>>.Empty,
        Slot<FroniusResponse<IReadOnlyDictionary<string, InverterInfo>>>.Empty,
        Slot<FroniusResponse<IReadOnlyDictionary<string, StorageDevice>>>.Empty,
        null);

    public PowerFlow? Flow => PowerFlow.Value?.Data;

    /// <summary>Laut letztem Leistungsfluss hängt ein Akku an dieser Anlage.</summary>
    public bool HasBattery =>
        Flow is { } f && (f.Site?.BatteryPower is not null || (f.Inverters?.Values.Any(i => i.StateOfCharge is not null) ?? false));

    /// <summary>Laut letztem Leistungsfluss misst diese Anlage das Netz (Zähler).</summary>
    public bool HasMeter => Flow?.Site?.GridPower is not null;

    /// <summary>Momentanwerte sind noch gültig.</summary>
    public bool IsFresh(DateTimeOffset now, TimeSpan staleAfter) =>
        PowerFlow is { Value: not null, LastSuccess: { } at } && now - at <= staleAfter;

    public IEnumerable<PvSourceStatus> Sources()
    {
        yield return new(System.Id, FroniusEndpoint.PowerFlow, PowerFlow.LastSuccess, PowerFlow.LastError);
        if (Inverters.Attempted)
        {
            yield return new(System.Id, FroniusEndpoint.InverterInfo, Inverters.LastSuccess, Inverters.LastError);
        }
        if (Storage.Attempted)
        {
            yield return new(System.Id, FroniusEndpoint.Storage, Storage.LastSuccess, Storage.LastError);
        }
    }
}

/// <summary>Stand aller Anlagen, in der Reihenfolge der Konfiguration, dazu die Wallbox.</summary>
/// <param name="Wallbox">Stand der Wallbox beim Refresh; <see cref="WattpilotState.NotConfigured"/> ohne Wallbox.</param>
/// <param name="WallboxName">Anzeigename der Wallbox.</param>
internal sealed record PvSourceData(IReadOnlyList<SystemSources> Systems, WattpilotState? Wallbox = null, string WallboxName = "Wallbox")
{
    /// <summary>Eine Wallbox ist eingerichtet (verbunden oder nicht).</summary>
    public bool HasWallbox => Wallbox is { Link: not WattpilotLink.NotConfigured };

    public IReadOnlyList<PvSourceStatus> Sources => [.. Systems.SelectMany(s => s.Sources())];

    /// <summary>Letzter Zeitpunkt, zu dem irgendein Endpunkt erfolgreich war; <c>null</c> = noch nie.</summary>
    public DateTimeOffset? LastSuccess => Sources.Max(s => s.LastSuccess);
}
