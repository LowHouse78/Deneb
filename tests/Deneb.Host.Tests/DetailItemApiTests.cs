using Deneb.Plugins.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Deneb.Host.Tests;

/// <summary>
/// <c>GET /api/plugins/{id}/detail/{key}</c>, wenn der Browser die Anfrage abbricht (schnelles Blättern). Der Endpunkt wird
/// direkt aufgerufen: Über HTTP wäre nicht zu sehen, ob die Exception bis in ASP.NET Core durchläuft (dort hält der Debugger an).
/// </summary>
public class DetailItemApiTests
{
    [Fact]
    public async Task Request_aborted_by_the_browser_ends_without_exception()
    {
        var plugin = new WaitingPlugin();
        await using var host = TestHost.WithPlugins(plugin);
        using var browser = new CancellationTokenSource();
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var (context, request) = Invoke(host, scope, browser.Token);
        await plugin.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await browser.CancelAsync();
        await request.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task Cancellation_inside_the_plugin_is_still_an_error()
    {
        var plugin = new WaitingPlugin();
        await using var host = TestHost.WithPlugins(plugin);
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var (_, request) = Invoke(host, scope, CancellationToken.None);
        await plugin.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        plugin.Result.SetCanceled();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private static (HttpContext Context, Task Request) Invoke(TestHost host, AsyncServiceScope scope, CancellationToken aborted)
    {
        var endpoint = host.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/api/plugins/{id}/detail/{key}");
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, RequestAborted = aborted };
        context.Request.Method = HttpMethods.Get;
        context.Request.RouteValues = new RouteValueDictionary { ["id"] = "a", ["key"] = "x" };
        return (context, endpoint.RequestDelegate!(context));
    }

    /// <summary>Plugin, dessen Eintrag erst kommt, wenn der Test es will.</summary>
    private sealed class WaitingPlugin : IDashboardPlugin, IPluginDetailItems
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<object?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Id => "a";

        public string Name => "Test a";

        public TileSize TileSize => TileSize.Small1x1;

        public TimeSpan PollInterval => TimeSpan.FromHours(1);

        public Task RefreshAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);

        public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);

        public Task<object?> GetDetailItemAsync(string key, CancellationToken ct)
        {
            Started.TrySetResult();
            return Result.Task.WaitAsync(ct);
        }
    }
}
