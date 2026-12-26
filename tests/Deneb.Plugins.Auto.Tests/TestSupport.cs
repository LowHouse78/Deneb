using System.Net;
using System.Text;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

internal static class Fixtures
{
    /// <summary>Anonymisierte Toyota-Antworten im Ausgabeordner der Tests.</summary>
    public static string ToyotaDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "toyota");

    public static string Read(ToyotaEndpoint endpoint) =>
        File.ReadAllText(Path.Combine(ToyotaDirectory, FakeToyotaApiClient.FileNameFor(endpoint)));

    public static FakeToyotaApiClient FakeClient(string? fakeDataPath = null, string? contentRoot = null) =>
        new(
            Options.Create(new ToyotaApiOptions { Mode = ToyotaApiMode.Fake, FakeDataPath = fakeDataPath ?? ToyotaDirectory }),
            new TestHostEnvironment(contentRoot ?? AppContext.BaseDirectory));
}

internal sealed class TestHostEnvironment(string contentRoot) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;

    public string ApplicationName { get; set; } = "Deneb.Plugins.Auto.Tests";

    public string ContentRootPath { get; set; } = contentRoot;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    /// <summary>Im Test änderbar, wie nach dem Speichern in den Einstellungen.</summary>
    public T CurrentValue { get; set; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

/// <summary>Beantwortet HTTP-Anfragen ohne Netzwerk und merkt sich, was gesendet wurde.</summary>
internal sealed class StubHttp : HttpMessageHandler, IHttpClientFactory
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public static StubHttp Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    public List<SentRequest> Requests { get; } = [];

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new SentRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase),
            request.Content?.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult()));
        return Task.FromResult(_respond(request));
    }
}

internal sealed record SentRequest(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers, string? Body = null);

/// <summary>Sitzung ohne Anmeldung: feste Werte, zählt Abrufe und Invalidierungen.</summary>
internal sealed class FakeToyotaSession : IToyotaSession
{
    public ToyotaSessionInfo Current { get; set; } = new("token-1", "uuid-1", "VIN-TEST");

    public ToyotaSessionException? Error { get; set; }

    public int Calls { get; private set; }

    public List<ToyotaSessionInfo> Invalidated { get; } = [];

    public Task<ToyotaSessionInfo> GetAsync(CancellationToken ct)
    {
        Calls++;
        return Error is null ? Task.FromResult(Current) : Task.FromException<ToyotaSessionInfo>(Error);
    }

    /// <summary>Wie die echte Sitzung: Danach gibt es ein neues Token.</summary>
    public void Invalidate(ToyotaSessionInfo session)
    {
        Invalidated.Add(session);
        Current = Current with { AccessToken = "token-2" };
    }
}

/// <summary>Liefert die Fixtures, lässt aber ausgewählte Endpunkte fehlschlagen.</summary>
internal sealed class ControllableToyotaClient : IToyotaApiClient
{
    private readonly FakeToyotaApiClient _inner = Fixtures.FakeClient();

    public HashSet<ToyotaEndpoint> Failing { get; } = [];

    public void FailAll() => Failing.UnionWith(Enum.GetValues<ToyotaEndpoint>());

    private Task<T> Call<T>(ToyotaEndpoint endpoint, Func<CancellationToken, Task<T>> call, CancellationToken ct) =>
        Failing.Contains(endpoint)
            ? Task.FromException<T>(new ToyotaApiException(endpoint, "simulierter Ausfall"))
            : call(ct);

    /// <summary>Wenn gesetzt, statt der Fixture der Stand der Cloud.</summary>
    public Toyota.Dtos.ElectricStatus? Electric { get; set; }

    /// <summary>Reagiert auf die Anfrage an das Fahrzeug, z. B. mit einem neuen <see cref="Electric"/>.</summary>
    public Func<bool> OnRequest { get; set; } = () => true;

    public int VehicleRequests { get; private set; }

    public Task<bool> RequestElectricStatusAsync(CancellationToken ct)
    {
        VehicleRequests++;
        return Task.FromResult(OnRequest());
    }

    public Task<Toyota.Dtos.ElectricStatus> GetElectricStatusAsync(CancellationToken ct) =>
        Call(ToyotaEndpoint.ElectricStatus, c => Electric is { } e ? Task.FromResult(e) : _inner.GetElectricStatusAsync(c), ct);

    public Task<Toyota.Dtos.Telemetry> GetTelemetryAsync(CancellationToken ct) => Call(ToyotaEndpoint.Telemetry, _inner.GetTelemetryAsync, ct);

    public Task<Toyota.Dtos.LocationInfo> GetLocationAsync(CancellationToken ct) => Call(ToyotaEndpoint.Location, _inner.GetLocationAsync, ct);

    public Task<Toyota.Dtos.VehicleStatus> GetVehicleStatusAsync(CancellationToken ct) => Call(ToyotaEndpoint.VehicleStatus, _inner.GetVehicleStatusAsync, ct);

    public Task<Toyota.Dtos.VehicleHealth> GetVehicleHealthAsync(CancellationToken ct) => Call(ToyotaEndpoint.VehicleHealth, _inner.GetVehicleHealthAsync, ct);

    public Task<Toyota.Dtos.ClimateStatus> GetClimateStatusAsync(CancellationToken ct) => Call(ToyotaEndpoint.ClimateStatus, _inner.GetClimateStatusAsync, ct);

    public Task<Toyota.Dtos.ServiceHistorySummary> GetServiceHistoryAsync(CancellationToken ct) => Call(ToyotaEndpoint.ServiceHistory, _inner.GetServiceHistoryAsync, ct);

    public Task<IReadOnlyList<Toyota.Dtos.Notification>> GetNotificationsAsync(CancellationToken ct) => Call(ToyotaEndpoint.NotificationHistory, _inner.GetNotificationsAsync, ct);
}

internal sealed class InMemorySnapshotStore : History.ITelemetrySnapshotStore
{
    public List<History.TelemetrySnapshot> Items { get; } = [];

    public bool ThrowOnAdd { get; set; }

    public int AddCalls { get; private set; }

    public Task<bool> AddAsync(History.TelemetrySnapshot snapshot, CancellationToken ct)
    {
        AddCalls++;
        if (ThrowOnAdd)
        {
            throw new IOException("Datenträger voll");
        }
        if (Items.Any(i => i.VehicleTimestamp == snapshot.VehicleTimestamp))
        {
            return Task.FromResult(false);
        }
        Items.Add(snapshot);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<History.TelemetrySnapshot>> GetSinceAsync(DateTimeOffset since, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<History.TelemetrySnapshot>>([.. Items.Where(i => i.VehicleTimestamp >= since).OrderBy(i => i.VehicleTimestamp)]);

    public bool ThrowOnFind { get; set; }

    public Task<History.TelemetrySnapshot?> FindOdometerAsync(DateTimeOffset at, CancellationToken ct)
    {
        if (ThrowOnFind)
        {
            throw new IOException("Datei gesperrt");
        }
        var withKm = Items.Where(i => i.OdometerKm is not null).OrderBy(i => i.VehicleTimestamp).ToList();
        return Task.FromResult(withKm.LastOrDefault(i => i.VehicleTimestamp < at) ?? withKm.FirstOrDefault(i => i.VehicleTimestamp >= at));
    }
}

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
