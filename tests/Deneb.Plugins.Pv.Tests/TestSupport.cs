using System.Globalization;
using System.Net;
using System.Text;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Tests;

internal static class Fixtures
{
    /// <summary>Anonymisierte Fronius-Antworten im Ausgabeordner der Tests (je Anlage ein Unterordner).</summary>
    public static string FroniusDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "fronius");

    public static readonly FroniusSystemOptions Hybrid = new() { Id = "hybrid", Name = "Hybrid", BaseUrl = new Uri("http://192.0.2.10") };

    public static readonly FroniusSystemOptions Wr2 = new() { Id = "wr2", Name = "Wechselrichter 2", BaseUrl = new Uri("http://192.0.2.11") };

    public static string Read(string systemId, FroniusEndpoint endpoint) =>
        File.ReadAllText(Path.Combine(FroniusDirectory, systemId, FroniusEndpoints.FileNameFor(endpoint)));

    public static FakeFroniusClient FakeClient(string? fakeDataPath = null) =>
        new(
            Options.Create(new FroniusOptions { Mode = FroniusMode.Fake, FakeDataPath = fakeDataPath ?? FroniusDirectory }),
            new TestHostEnvironment(AppContext.BaseDirectory));

    public static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);
}

internal sealed class TestHostEnvironment(string contentRoot) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;

    public string ApplicationName { get; set; } = "Deneb.Plugins.Pv.Tests";

    public string ContentRootPath { get; set; } = contentRoot;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

/// <summary>Beantwortet HTTP-Anfragen ohne Netzwerk und merkt sich, welche Adressen abgefragt wurden.</summary>
internal sealed class StubHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler, IHttpClientFactory
{
    public static StubHttp Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    public List<Uri> Requests { get; } = [];

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        return Task.FromResult(respond(request));
    }
}

/// <summary>Liefert die Fixtures, lässt aber ausgewählte Anlagen/Endpunkte ausfallen und zählt die Abrufe.</summary>
internal sealed class ControllableFroniusClient : IFroniusClient
{
    private readonly FakeFroniusClient _inner = Fixtures.FakeClient();

    public HashSet<(string SystemId, FroniusEndpoint Endpoint)> Failing { get; } = [];

    public List<(string SystemId, FroniusEndpoint Endpoint)> Calls { get; } = [];

    /// <summary>Ersetzt den Leistungsfluss einer Anlage (z. B. Nachtwerte).</summary>
    public Dictionary<string, Func<PowerFlow, PowerFlow>> FlowOverrides { get; } = [];

    public void FailSystem(string systemId)
    {
        foreach (var endpoint in Enum.GetValues<FroniusEndpoint>())
        {
            Failing.Add((systemId, endpoint));
        }
    }

    private Task<T> Call<T>(FroniusSystemOptions system, FroniusEndpoint endpoint, Func<FroniusSystemOptions, CancellationToken, Task<T>> call, CancellationToken ct)
    {
        lock (Calls)
        {
            Calls.Add((system.Id, endpoint));
        }
        return Failing.Contains((system.Id, endpoint))
            ? Task.FromException<T>(new FroniusException(system.Id, endpoint, "simulierter Ausfall"))
            : call(system, ct);
    }

    public async Task<FroniusResponse<PowerFlow>> GetPowerFlowAsync(FroniusSystemOptions system, CancellationToken ct)
    {
        var response = await Call(system, FroniusEndpoint.PowerFlow, _inner.GetPowerFlowAsync, ct);
        return FlowOverrides.TryGetValue(system.Id, out var change) ? response with { Data = change(response.Data) } : response;
    }

    public Task<FroniusResponse<IReadOnlyDictionary<string, InverterInfo>>> GetInverterInfoAsync(FroniusSystemOptions system, CancellationToken ct) =>
        Call(system, FroniusEndpoint.InverterInfo, _inner.GetInverterInfoAsync, ct);

    public Task<FroniusResponse<IReadOnlyDictionary<string, StorageDevice>>> GetStorageAsync(FroniusSystemOptions system, CancellationToken ct) =>
        Call(system, FroniusEndpoint.Storage, _inner.GetStorageAsync, ct);
}

internal sealed class InMemoryHistoryStore : IPowerHistoryStore
{
    public List<PowerSample> Items { get; } = [];

    public bool ThrowOnSave { get; set; }

    public bool ThrowOnLoad { get; set; }

    public Task SaveAsync(PowerSample sample, CancellationToken ct)
    {
        if (ThrowOnSave)
        {
            throw new IOException("Datenträger voll");
        }
        Items.RemoveAll(i => i.Start == sample.Start);
        Items.Add(sample);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PowerSample>> GetRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        ThrowOnLoad
            ? Task.FromException<IReadOnlyList<PowerSample>>(new IOException("Datei gesperrt"))
            : Task.FromResult<IReadOnlyList<PowerSample>>([.. Items.Where(i => i.Start >= from && i.Start < to).OrderBy(i => i.Start)]);
}

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
