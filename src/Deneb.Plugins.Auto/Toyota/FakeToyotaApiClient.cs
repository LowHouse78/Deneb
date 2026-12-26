using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>
/// Liest die Antworten aus JSON-Dateien statt aus der Cloud – für Entwicklung ohne Zugangsdaten und für Tests.
/// Dateinamen wie in <c>samples/toyota/</c>; die Dateien werden bei jedem Abruf neu gelesen.
/// </summary>
public sealed class FakeToyotaApiClient(IOptions<ToyotaApiOptions> options, IHostEnvironment environment)
    : ToyotaApiClientBase
{
    public static string FileNameFor(ToyotaEndpoint endpoint) => endpoint switch
    {
        ToyotaEndpoint.ElectricStatus => "v1_vehicle_electric_status.json",
        ToyotaEndpoint.Telemetry => "v3_telemetry.json",
        ToyotaEndpoint.Location => "v1_location.json",
        ToyotaEndpoint.VehicleStatus => "vehicle-status.json",
        ToyotaEndpoint.VehicleHealth => "v1_vehiclehealth_status.json",
        ToyotaEndpoint.ClimateStatus => "v1_vehicle_climate-status.json",
        ToyotaEndpoint.ServiceHistory => "v1_servicehistory_vehicle_summary.json",
        ToyotaEndpoint.NotificationHistory => "v2_notification_history.json",
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };

    /// <summary>Absoluter Ordner, aus dem gelesen wird, oder <c>null</c>, wenn keiner konfiguriert ist.</summary>
    public string? DataDirectory { get; } = string.IsNullOrWhiteSpace(options.Value.FakeDataPath)
        ? null
        : Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.FakeDataPath));

    /// <summary>Hinter den Dateien steht kein Fahrzeug, das antworten könnte.</summary>
    public override Task<bool> RequestElectricStatusAsync(CancellationToken ct) => Task.FromResult(false);

    protected override Task<Stream> OpenAsync(ToyotaEndpoint endpoint, CancellationToken ct)
    {
        if (DataDirectory is null)
        {
            throw new ToyotaApiException(endpoint, $"{ToyotaApiOptions.SectionName}:FakeDataPath ist nicht gesetzt.");
        }
        var file = Path.Combine(DataDirectory, FileNameFor(endpoint));
        if (!File.Exists(file))
        {
            throw new ToyotaApiException(endpoint, $"Fake-Datei nicht gefunden: {file}");
        }
        Stream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);
        return Task.FromResult(stream);
    }
}
