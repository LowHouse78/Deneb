namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Stößt einen sofortigen Refresh an, wenn neue Daten von außen eintreffen (eigene Endpunkte eines Plugins).
/// </summary>
/// <remarks>
/// Aus dem Endpunkt heraus auflösen, nicht im Konstruktor eines Plugins: Der Host braucht dafür selbst alle Plugins.
/// </remarks>
public interface IPluginRefresher
{
    /// <returns><c>false</c>, wenn es das Plugin nicht gibt.</returns>
    bool RequestRefresh(string pluginId);
}
