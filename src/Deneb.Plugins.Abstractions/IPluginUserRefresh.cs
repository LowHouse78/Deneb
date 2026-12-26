namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Optional für Plugins, die auf Wunsch des Nutzers gründlicher aktualisieren als beim regelmäßigen Abruf, z. B. weil es die
/// Quelle belastet (Auto: fragt das Fahrzeug selbst statt nur die Cloud).
/// </summary>
public interface IPluginUserRefresh
{
    /// <summary>
    /// Der Nutzer hat aktualisiert (<c>POST /api/plugins/{id}/refresh</c>); gilt für den nächsten
    /// <see cref="IDashboardPlugin.RefreshAsync"/>, der direkt danach folgt. Thread-sicher, kehrt sofort zurück.
    /// </summary>
    void UserRefreshRequested();
}
