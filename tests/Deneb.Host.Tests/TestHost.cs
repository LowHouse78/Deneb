using Deneb.Plugins.Abstractions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deneb.Host.Tests;

/// <summary>Startet den echten Host im Speicher; optional mit Test-Plugins statt Auto/Astro.</summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _root;
    private readonly string _dataDir;
    private HttpClient? _client;

    private TestHost(WebApplicationFactory<Program> root, WebApplicationFactory<Program> factory, string dataDir)
    {
        _root = root;
        _dataDir = dataDir;
        Factory = factory;
        // WebApplicationFactory startet erst beim ersten Zugriff; Polling soll sofort laufen.
        _ = factory.Server;
    }

    public WebApplicationFactory<Program> Factory { get; }

    /// <summary>Temporärer Ordner für Verlauf und gespeicherte Einstellungen dieses Hosts.</summary>
    public string DataDir => _dataDir;

    public HttpClient Client => _client ??= Factory.CreateClient();

    /// <summary>Host mit den Plugins aus Program.cs (Entwicklungsumgebung: Toyota-Fake mit den anonymisierten Fixtures).</summary>
    public static TestHost WithDefaultPlugins(
        Dictionary<string, string?>? settings = null, Action<IServiceCollection>? configureServices = null) =>
        Create(configureServices, settings);

    /// <summary>Host, in dem nur die angegebenen Plugins registriert sind (in dieser Reihenfolge).</summary>
    public static TestHost WithPlugins(params IDashboardPlugin[] plugins) => Create(services =>
    {
        services.RemoveAll<IDashboardPlugin>();
        foreach (var plugin in plugins)
        {
            services.AddSingleton(plugin);
        }
    });

    private static TestHost Create(Action<IServiceCollection>? configureServices, Dictionary<string, string?>? settings = null)
    {
        // Verlauf in einen temporären Ordner statt nach src/Deneb.Host/data. Toyota, Fronius und Wallbox immer mit den
        // Testdaten, auch wenn die Entwicklungs-Konfiguration das echte Fahrzeug und die echten Anlagen abfragt.
        var dataDir = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));
        var root = new WebApplicationFactory<Program>();
        var factory = root.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auto:DatabasePath"] = Path.Combine(dataDir, "auto.db"),
                ["Pv:DatabasePath"] = Path.Combine(dataDir, "pv.db"),
                ["Settings:Path"] = Path.Combine(dataDir, "settings.dat"),
                ["Settings:KeysPath"] = Path.Combine(dataDir, "keys"),
                ["Settings:PreferencesPath"] = Path.Combine(dataDir, "preferences.json"),
                ["Display:BacklightPath"] = Path.Combine(dataDir, "backlight"), // nie das echte Display
                ["Slideshow:Path"] = Path.Combine(dataDir, "bilder"),
                ["Toyota:Mode"] = "Fake",
                ["Toyota:FakeDataPath"] = "../../tests/Deneb.Plugins.Auto.Tests/Fixtures/toyota",
                ["Fronius:Mode"] = "Fake",
                ["Fronius:FakeDataPath"] = "../../tests/Deneb.Plugins.Pv.Tests/Fixtures/fronius",
                ["Wattpilot:Mode"] = "Fake",
                ["Wattpilot:FakeDataPath"] = "../../tests/Deneb.Plugins.Pv.Tests/Fixtures/wattpilot",
                ["Calendar:Mode"] = "Demo",
                ["Astro:Mode"] = "Demo",
                ["Astro:DatabasePath"] = Path.Combine(dataDir, "astro.db"),
            }).AddInMemoryCollection(settings ?? []));
            if (configureServices is not null)
            {
                b.ConfigureTestServices(configureServices);
            }
        });
        return new TestHost(root, factory, dataDir);
    }

    public async Task<HubConnection> ConnectHubAsync()
    {
        var server = Factory.Server;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hubs/dashboard"), o =>
            {
                o.HttpMessageHandlerFactory = _ => server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _root.DisposeAsync();
        try
        {
            Directory.Delete(_dataDir, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (IOException)
        {
        }
    }
}

internal static class Eventually
{
    /// <summary>Wartet, bis die Bedingung erfüllt ist (für Hintergrund-Polling), sonst Testfehler.</summary>
    public static async Task TrueAsync(Func<Task<bool>> condition, string because, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }
            await Task.Delay(25);
        }
        Assert.Fail($"Nicht erreicht innerhalb {timeoutMs} ms: {because}");
    }

    public static Task TrueAsync(Func<bool> condition, string because, int timeoutMs = 5000) =>
        TrueAsync(() => Task.FromResult(condition()), because, timeoutMs);
}
