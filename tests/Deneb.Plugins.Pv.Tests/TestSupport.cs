using System.Globalization;
using System.Net;
using System.Text;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Wattpilot;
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

    /// <summary>Erfundene Wattpilot-Nachrichten (siehe Fixtures/wattpilot/README.md).</summary>
    public static string WattpilotDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "wattpilot");

    public static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);
}

/// <summary>Wallbox-Stände für Tests der Berechnung.</summary>
internal static class Wallbox
{
    /// <summary>Verbunden; Leistung und Strom je Phase wie angegeben.</summary>
    public static WattpilotState Connected(
        int car, double powerW, double[]? currentsA = null, double? sessionWh = 8420, int? logicMode = 4, DateTimeOffset? at = null) =>
        new(
            WattpilotLink.Connected,
            at ?? Fixtures.Utc("2026-12-17T09:00:00Z"),
            new WattpilotStatus(
                car, powerW, [.. (currentsA ?? [0, 0, 0]).Select(a => (double?)a)], sessionWh, 412_300, logicMode, 16, 16, car == 2, 0),
            "wattpilot_flex",
            "42.7",
            null);
}

/// <summary>Wallbox-Quelle mit festem Stand.</summary>
internal sealed class StubWattpilot(WattpilotState? state = null) : IWattpilotSource
{
    public WattpilotState Current { get; set; } = state ?? WattpilotState.NotConfigured;
}

/// <summary>Optionen, deren Änderung Abonnenten benachrichtigt (wie das Speichern in den Einstellungen).</summary>
internal sealed class NotifyingOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    private readonly List<Action<T, string?>> _listeners = [];

    public T CurrentValue { get; private set; } = value;

    public T Get(string? name) => CurrentValue;

    public void Set(T value)
    {
        CurrentValue = value;
        Action<T, string?>[] listeners;
        lock (_listeners)
        {
            listeners = [.. _listeners];
        }
        foreach (var listener in listeners)
        {
            listener(value, null);
        }
    }

    public IDisposable? OnChange(Action<T, string?> listener)
    {
        lock (_listeners)
        {
            _listeners.Add(listener);
        }
        return new Unsubscribe(() =>
        {
            lock (_listeners)
            {
                _listeners.Remove(listener);
            }
        });
    }

    private sealed class Unsubscribe(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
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

    public List<string> ClientNames { get; } = [];

    public HttpClient CreateClient(string name)
    {
        ClientNames.Add(name);
        return new(this, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        return Task.FromResult(respond(request));
    }
}

/// <summary>Liefert die Fixtures, lässt aber ausgewählte Anlagen/Endpunkte ausfallen und zählt die Abrufe.</summary>
/// <summary>Optionen, die sich im Test ändern lassen (wie nach dem Speichern in den Einstellungen).</summary>
internal sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

internal sealed class ControllableFroniusClient : IFroniusClient
{
    private readonly FakeFroniusClient _inner = Fixtures.FakeClient();

    public HashSet<(string SystemId, FroniusEndpoint Endpoint)> Failing { get; } = [];

    public List<(string SystemId, FroniusEndpoint Endpoint)> Calls { get; } = [];

    /// <summary>Adresse, mit der die Anlage zuletzt abgefragt wurde.</summary>
    public Dictionary<string, Uri?> LastAddress { get; } = [];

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
            LastAddress[system.Id] = system.BaseUrl;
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

    /// <summary>Hält Archivabfragen an, bis der Test sie freigibt.</summary>
    public Task ArchiveGate { get; set; } = Task.CompletedTask;

    /// <summary>Ersetzt das Archiv einer Anlage.</summary>
    public Dictionary<string, FroniusArchive> ArchiveOverrides { get; } = [];

    public List<DateOnly> ArchiveDays { get; } = [];

    public int ArchiveCalls => Calls.Count(c => c.Endpoint == FroniusEndpoint.Archive);

    public async Task<FroniusResponse<FroniusArchive>> GetArchiveAsync(FroniusSystemOptions system, DateOnly day, CancellationToken ct)
    {
        lock (Calls)
        {
            ArchiveDays.Add(day);
        }
        var response = await Call(system, FroniusEndpoint.Archive, async (s, c) =>
        {
            await ArchiveGate;
            return await _inner.GetArchiveAsync(s, day, c);
        }, ct);
        return ArchiveOverrides.TryGetValue(system.Id, out var archive) ? response with { Data = archive } : response;
    }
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

    public Dictionary<DateOnly, ArchivedDay> ArchivedDays { get; } = [];

    public Task FillFromArchiveAsync(IReadOnlyList<PowerSample> samples, ArchivedDay? completed, CancellationToken ct)
    {
        foreach (var sample in samples)
        {
            var own = Items.Find(i => i.Start == sample.Start);
            if (own is null || (own.LoadW is null && sample.LoadW is not null))
            {
                Items.RemoveAll(i => i.Start == sample.Start);
                Items.Add(sample with { VehicleW = own?.VehicleW });
            }
        }
        if (completed is not null)
        {
            ArchivedDays[completed.Day] = completed;
        }
        return Task.CompletedTask;
    }

    public Task<ArchivedDay?> GetArchivedDayAsync(DateOnly day, CancellationToken ct) =>
        Task.FromResult(ArchivedDays.GetValueOrDefault(day));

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
