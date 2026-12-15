using Deneb.Plugins.Abstractions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deneb.Host.Tests;

/// <summary>Startet den echten Host im Speicher; optional mit Test-Plugins statt Auto/Astro.</summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _root;
    private HttpClient? _client;

    private TestHost(WebApplicationFactory<Program> root, WebApplicationFactory<Program> factory)
    {
        _root = root;
        Factory = factory;
        // WebApplicationFactory startet erst beim ersten Zugriff; Polling soll sofort laufen.
        _ = factory.Server;
    }

    public WebApplicationFactory<Program> Factory { get; }

    public HttpClient Client => _client ??= Factory.CreateClient();

    /// <summary>Host mit den Plugins aus Program.cs.</summary>
    public static TestHost WithDefaultPlugins()
    {
        var root = new WebApplicationFactory<Program>();
        return new TestHost(root, root);
    }

    /// <summary>Host, in dem nur die angegebenen Plugins registriert sind (in dieser Reihenfolge).</summary>
    public static TestHost WithPlugins(params IDashboardPlugin[] plugins)
    {
        var root = new WebApplicationFactory<Program>();
        var factory = root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDashboardPlugin>();
            foreach (var plugin in plugins)
            {
                services.AddSingleton(plugin);
            }
        }));
        return new TestHost(root, factory);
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
