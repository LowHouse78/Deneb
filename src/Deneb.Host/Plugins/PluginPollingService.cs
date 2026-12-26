using Deneb.Host.Hubs;
using Deneb.Plugins.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace Deneb.Host.Plugins;

/// <summary>
/// Ruft für jedes Plugin in einer eigenen Schleife <see cref="IDashboardPlugin.RefreshAsync"/> auf:
/// sofort beim Start, danach alle <see cref="IDashboardPlugin.PollInterval"/> oder früher, wenn
/// <see cref="RequestRefresh"/> aufgerufen wird. Nach jedem Refresh geht <c>PluginUpdated(id)</c>
/// (Erfolg) bzw. <c>PluginRefreshFailed(id)</c> (Fehler) an alle SignalR-Clients.
/// </summary>
public sealed partial class PluginPollingService : BackgroundService, IPluginRefresher
{
    /// <summary>Ein einzelner Refresh darf höchstens so lange dauern, damit eine hängende Quelle die Schleife nicht blockiert.</summary>
    internal static readonly TimeSpan RefreshTimeout = TimeSpan.FromMinutes(2);

    private readonly PluginRegistry _registry;
    private readonly IHubContext<DashboardHub, IDashboardClient> _hub;
    private readonly TimeProvider _time;
    private readonly ILogger<PluginPollingService> _logger;
    private readonly Dictionary<string, SemaphoreSlim> _wake;

    public PluginPollingService(
        PluginRegistry registry,
        IHubContext<DashboardHub, IDashboardClient> hub,
        TimeProvider time,
        ILogger<PluginPollingService> logger)
    {
        _registry = registry;
        _hub = hub;
        _time = time;
        _logger = logger;
        _wake = registry.Plugins.ToDictionary(p => p.Id, _ => new SemaphoreSlim(0), StringComparer.Ordinal);
    }

    /// <summary>Stößt einen sofortigen Refresh an. Mehrere Anforderungen kurz hintereinander werden zusammengefasst.</summary>
    /// <returns><c>false</c>, wenn es das Plugin nicht gibt.</returns>
    public bool RequestRefresh(string pluginId)
    {
        if (!_wake.TryGetValue(pluginId, out var wake))
        {
            return false;
        }
        wake.Release();
        return true;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(_registry.Plugins.Select(p => RunAsync(p, stoppingToken)));

    private async Task RunAsync(IDashboardPlugin plugin, CancellationToken stoppingToken)
    {
        await Task.Yield();
        var wake = _wake[plugin.Id];

        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshOnceAsync(plugin, stoppingToken);

            try
            {
                await wake.WaitAsync(plugin.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // Anforderungen, die sich während des Wartens angesammelt haben, löst ein einziger Refresh ab.
            while (wake.Wait(0))
            {
            }
        }
    }

    private async Task RefreshOnceAsync(IDashboardPlugin plugin, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(RefreshTimeout);

        try
        {
            await plugin.RefreshAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested)
        {
            LogRefreshFailed(plugin.Id, ex);
            _registry.RecordFailure(plugin.Id, _time.GetUtcNow(), $"Zeitüberschreitung nach {RefreshTimeout.TotalSeconds:0} s");
            await NotifyAsync(plugin.Id, c => c.PluginRefreshFailed(plugin.Id));
            return;
        }
        catch (Exception ex)
        {
            LogRefreshFailed(plugin.Id, ex);
            _registry.RecordFailure(plugin.Id, _time.GetUtcNow(), ex.Message);
            await NotifyAsync(plugin.Id, c => c.PluginRefreshFailed(plugin.Id));
            return;
        }

        _registry.RecordSuccess(plugin.Id, _time.GetUtcNow());
        LogRefreshed(plugin.Id);
        await NotifyAsync(plugin.Id, c => c.PluginUpdated(plugin.Id));
    }

    private async Task NotifyAsync(string pluginId, Func<IDashboardClient, Task> send)
    {
        try
        {
            await send(_hub.Clients.All);
        }
        catch (Exception ex)
        {
            LogNotifyFailed(pluginId, ex);
        }
    }

    public override void Dispose()
    {
        foreach (var wake in _wake.Values)
        {
            wake.Dispose();
        }
        base.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Plugin {PluginId} aktualisiert")]
    private partial void LogRefreshed(string pluginId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh von Plugin {PluginId} fehlgeschlagen")]
    private partial void LogRefreshFailed(string pluginId, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SignalR-Benachrichtigung für Plugin {PluginId} fehlgeschlagen")]
    private partial void LogNotifyFailed(string pluginId, Exception ex);
}
