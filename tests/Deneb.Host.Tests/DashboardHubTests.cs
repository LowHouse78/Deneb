using System.Net;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;

namespace Deneb.Host.Tests;

public class DashboardHubTests
{
    [Fact]
    public async Task Refresh_request_triggers_refresh_and_PluginUpdated()
    {
        var plugin = new TestPlugin("a");
        var other = new TestPlugin("b");
        await using var host = TestHost.WithPlugins(plugin, other);
        await Eventually.TrueAsync(() => plugin.RefreshCount == 1 && other.RefreshCount == 1, "erster Refresh beim Start");

        await using var hub = await host.ConnectHubAsync();
        var updates = Channel.CreateUnbounded<string>();
        hub.On<string>("PluginUpdated", id => updates.Writer.TryWrite(id));

        var response = await host.Client.PostAsync("/api/plugins/a/refresh", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal("a", await updates.Reader.ReadAsync(timeout.Token));
        Assert.Equal(2, plugin.RefreshCount);
        Assert.Equal(1, other.RefreshCount);
        Assert.Equal((1, 0), (plugin.UserRefreshes, other.UserRefreshes));
    }

    [Fact]
    public async Task Failed_refresh_sends_PluginRefreshFailed_instead_of_PluginUpdated()
    {
        var plugin = new TestPlugin("a");
        await using var host = TestHost.WithPlugins(plugin);
        await Eventually.TrueAsync(() => plugin.RefreshCount == 1, "erster Refresh beim Start");

        await using var hub = await host.ConnectHubAsync();
        var updates = Channel.CreateUnbounded<string>();
        var failures = Channel.CreateUnbounded<string>();
        hub.On<string>("PluginUpdated", id => updates.Writer.TryWrite(id));
        hub.On<string>("PluginRefreshFailed", id => failures.Writer.TryWrite(id));

        plugin.FailWith = "kaputt";
        await host.Client.PostAsync("/api/plugins/a/refresh", null);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal("a", await failures.Reader.ReadAsync(timeout.Token));
        Assert.False(updates.Reader.TryRead(out _));
    }
}
