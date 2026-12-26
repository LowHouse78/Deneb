using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Fronius;

/// <summary>
/// Liest die Antworten aus JSON-Dateien statt vom Datamanager – für Entwicklung ohne Anlage und für Tests.
/// Aufbau wie <c>samples/fronius/</c>: je Anlage ein Unterordner (<see cref="FroniusSystemOptions.Id"/>) mit den
/// Dateien aus <see cref="FroniusEndpoints.FileNameFor"/>. Die Dateien werden bei jedem Abruf neu gelesen; das Archiv liefert für jeden Tag
/// dieselbe Datei.
/// </summary>
public sealed class FakeFroniusClient(IOptions<FroniusOptions> options, IHostEnvironment environment) : FroniusClientBase
{
    /// <summary>Absoluter Ordner, aus dem gelesen wird, oder <c>null</c>, wenn keiner konfiguriert ist.</summary>
    public string? DataDirectory { get; } = string.IsNullOrWhiteSpace(options.Value.FakeDataPath)
        ? null
        : Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.FakeDataPath));

    protected override Task<Stream> OpenAsync(FroniusSystemOptions system, FroniusEndpoint endpoint, DateOnly? day, CancellationToken ct)
    {
        if (DataDirectory is null)
        {
            throw new FroniusException(system.Id, endpoint, $"{FroniusOptions.SectionName}:FakeDataPath ist nicht gesetzt.");
        }
        var file = Path.Combine(DataDirectory, system.Id, FroniusEndpoints.FileNameFor(endpoint));
        if (!File.Exists(file))
        {
            throw new FroniusException(system.Id, endpoint, $"Fake-Datei nicht gefunden: {file}");
        }
        Stream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);
        return Task.FromResult(stream);
    }
}
