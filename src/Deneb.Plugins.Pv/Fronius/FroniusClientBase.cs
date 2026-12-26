using System.Text.Json;
using System.Text.Json.Nodes;
using Deneb.Plugins.Pv.Fronius.Dtos;

namespace Deneb.Plugins.Pv.Fronius;

/// <summary>Gemeinsames Lesen der Antworten; Unterklassen liefern nur den Rohinhalt je Endpunkt.</summary>
public abstract class FroniusClientBase : IFroniusClient
{
    /// <summary>Groß-/Kleinschreibung egal ("Head", "Body"); Feldnamen wie "P_PV" stehen an den DTOs.</summary>
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Öffnet den Rohinhalt (JSON) der Antwort eines Endpunkts.</summary>
    /// <param name="day">Kalendertag, nur für <see cref="FroniusEndpoint.Archive"/>.</param>
    /// <exception cref="FroniusException">Endpunkt nicht erreichbar oder nicht konfiguriert.</exception>
    protected abstract Task<Stream> OpenAsync(FroniusSystemOptions system, FroniusEndpoint endpoint, DateOnly? day, CancellationToken ct);

    public Task<FroniusResponse<PowerFlow>> GetPowerFlowAsync(FroniusSystemOptions system, CancellationToken ct) =>
        ReadAsync<PowerFlow>(system, FroniusEndpoint.PowerFlow, ct);

    public async Task<FroniusResponse<IReadOnlyDictionary<string, InverterInfo>>> GetInverterInfoAsync(FroniusSystemOptions system, CancellationToken ct)
    {
        var response = await ReadAsync<Dictionary<string, InverterInfo>>(system, FroniusEndpoint.InverterInfo, ct);
        return new(response.Data, response.Timestamp);
    }

    public async Task<FroniusResponse<IReadOnlyDictionary<string, StorageDevice>>> GetStorageAsync(FroniusSystemOptions system, CancellationToken ct)
    {
        var response = await ReadAsync<Dictionary<string, StorageDevice>>(system, FroniusEndpoint.Storage, ct);
        return new(response.Data, response.Timestamp);
    }

    public async Task<FroniusResponse<FroniusArchive>> GetArchiveAsync(FroniusSystemOptions system, DateOnly day, CancellationToken ct)
    {
        var response = await ReadAsync<JsonNode>(system, FroniusEndpoint.Archive, ct, day);
        return new(FroniusArchive.Parse(response.Data), response.Timestamp);
    }

    private async Task<FroniusResponse<T>> ReadAsync<T>(FroniusSystemOptions system, FroniusEndpoint endpoint, CancellationToken ct, DateOnly? day = null)
        where T : class
    {
        await using var stream = await OpenAsync(system, endpoint, day, ct);

        FroniusEnvelope<T>? envelope;
        try
        {
            envelope = await JsonSerializer.DeserializeAsync<FroniusEnvelope<T>>(stream, JsonOptions, ct);
        }
        catch (JsonException ex)
        {
            // Nur Pfad und Position weitergeben, nicht die Meldung mit möglichen Werten. Im Archiv enthält schon der
            // Pfad Seriennummern (Schlüssel von Zähler und Speicher).
            var path = endpoint == FroniusEndpoint.Archive ? "?" : ex.Path ?? "?";
            throw new FroniusException(system.Id, endpoint, $"Antwort hat nicht das erwartete Format (bei {path}, Zeile {ex.LineNumber}).");
        }

        if (envelope?.Head?.Status is { Code: { } code and not 0 } status)
        {
            var reason = string.IsNullOrWhiteSpace(status.Reason) ? "" : $" ({Truncate(status.Reason, 80)})";
            throw new FroniusException(system.Id, endpoint, $"Datamanager meldet Fehler {code}{reason}.");
        }

        var data = envelope?.Body?.Data ?? throw new FroniusException(system.Id, endpoint, "Antwort enthält keine Daten (Body.Data).");
        return new FroniusResponse<T>(data, envelope.Head?.Timestamp);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}
