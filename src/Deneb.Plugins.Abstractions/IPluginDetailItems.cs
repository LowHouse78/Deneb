namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Optional für Plugins, deren Detailansicht zwischen mehreren Einträgen blättert (z. B. Astrosessions, Tage):
/// <c>GET /api/plugins/{id}/detail/{key}</c>. Welche Einträge es gibt, steht in den normalen Detaildaten.
/// </summary>
/// <remarks>
/// Thread-sicher. In der Regel nur den vorgehaltenen Stand liefern; ein vergangener Eintrag darf beim ersten Aufruf aus der
/// Quelle geholt werden, wenn das Plugin ihn danach selbst speichert (PV: Archiv der Wechselrichter).
/// </remarks>
public interface IPluginDetailItems
{
    /// <summary>Detaildaten des Eintrags, oder <c>null</c>, wenn es ihn nicht (mehr) gibt.</summary>
    Task<object?> GetDetailItemAsync(string key, CancellationToken ct);
}
