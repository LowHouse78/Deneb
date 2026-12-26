using System.Text.Json;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>Gemeinsames Lesen der Antworten; Unterklassen liefern nur den Rohinhalt je Endpunkt.</summary>
public abstract class ToyotaApiClientBase : IToyotaApiClient
{
    /// <summary>
    /// Web-Standard: camelCase, Groß-/Kleinschreibung egal, Zahlen auch aus Strings ("4", "10").
    /// </summary>
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Öffnet den Rohinhalt (JSON) der Antwort eines Endpunkts.</summary>
    /// <exception cref="ToyotaApiException">Endpunkt nicht erreichbar oder nicht konfiguriert.</exception>
    protected abstract Task<Stream> OpenAsync(ToyotaEndpoint endpoint, CancellationToken ct);

    public Task<ElectricStatus> GetElectricStatusAsync(CancellationToken ct) =>
        GetPayloadAsync<ElectricStatus>(ToyotaEndpoint.ElectricStatus, ct);

    public abstract Task<bool> RequestElectricStatusAsync(CancellationToken ct);

    public Task<Telemetry> GetTelemetryAsync(CancellationToken ct) =>
        GetPayloadAsync<Telemetry>(ToyotaEndpoint.Telemetry, ct);

    public Task<LocationInfo> GetLocationAsync(CancellationToken ct) =>
        GetPayloadAsync<LocationInfo>(ToyotaEndpoint.Location, ct);

    public Task<VehicleStatus> GetVehicleStatusAsync(CancellationToken ct) =>
        GetPayloadAsync<VehicleStatus>(ToyotaEndpoint.VehicleStatus, ct);

    public Task<VehicleHealth> GetVehicleHealthAsync(CancellationToken ct) =>
        GetPayloadAsync<VehicleHealth>(ToyotaEndpoint.VehicleHealth, ct);

    public Task<ClimateStatus> GetClimateStatusAsync(CancellationToken ct) =>
        GetPayloadAsync<ClimateStatus>(ToyotaEndpoint.ClimateStatus, ct);

    public Task<ServiceHistorySummary> GetServiceHistoryAsync(CancellationToken ct) =>
        GetPayloadAsync<ServiceHistorySummary>(ToyotaEndpoint.ServiceHistory, ct);

    public async Task<IReadOnlyList<Notification>> GetNotificationsAsync(CancellationToken ct)
    {
        var groups = await GetPayloadAsync<List<NotificationGroup>>(ToyotaEndpoint.NotificationHistory, ct);
        return groups.SelectMany(g => g.Notifications ?? []).ToList();
    }

    private async Task<T> GetPayloadAsync<T>(ToyotaEndpoint endpoint, CancellationToken ct)
        where T : class
    {
        await using var stream = await OpenAsync(endpoint, ct);

        ToyotaEnvelope<T>? envelope;
        try
        {
            envelope = await JsonSerializer.DeserializeAsync<ToyotaEnvelope<T>>(stream, JsonOptions, ct);
        }
        catch (JsonException ex)
        {
            // Nur Pfad und Position weitergeben, nicht die Meldung mit möglichen Werten.
            throw new ToyotaApiException(endpoint, $"Antwort hat nicht das erwartete Format (bei {ex.Path ?? "?"}, Zeile {ex.LineNumber}).");
        }

        return envelope?.Payload ?? throw new ToyotaApiException(endpoint, "Antwort enthält kein 'payload'.");
    }
}
