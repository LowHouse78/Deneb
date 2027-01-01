using Microsoft.AspNetCore.SignalR;

namespace Deneb.Host.Hubs;

/// <summary>Methoden, die der Server bei den verbundenen Clients (Angular) aufruft.</summary>
public interface IDashboardClient
{
    /// <summary>Ein Plugin hat neue Daten. Der Client lädt daraufhin Kachel bzw. Detail neu.</summary>
    Task PluginUpdated(string pluginId);

    /// <summary>Ein Refresh ist fehlgeschlagen; die Daten sind unverändert. Der Client lädt nur den Status (<c>lastError</c>) neu.</summary>
    Task PluginRefreshFailed(string pluginId);

    /// <summary>Die Anzeige-Einstellungen eines Plugins (oder die allgemeinen, Id <c>$general</c>) wurden gespeichert, von irgendeinem Gerät. Der Client lädt sie neu.</summary>
    Task PluginPreferencesChanged(string pluginId);
}

/// <summary>SignalR-Hub unter <c>/hubs/dashboard</c>. Nur Push vom Server, keine Client-Methoden.</summary>
public sealed class DashboardHub : Hub<IDashboardClient>
{
}
