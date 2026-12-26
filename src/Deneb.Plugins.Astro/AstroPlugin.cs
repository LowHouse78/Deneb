using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Astro.Mapping;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro;

/// <summary>
/// Astrosession: Werte je gespeichertem Bild (StarMessenger / N.I.N.A.): Guiding, HFR, Sterne, Himmelsqualität, Fokus,
/// Filter, StarMessages. Kachel = laufende bzw. letzte Session; die Detailansicht blättert durch alle Sessions
/// (<see cref="AstroSessionSplitter"/>), jede wird einzeln abgerufen.
/// </summary>
/// <remarks>
/// Datenquelle (<see cref="IAstroSource"/>) nach <c>Astro:Mode</c>: <c>Live</c> (Standard) zeigt, was StarMessenger
/// gesendet hat, <c>Demo</c> Beispielnächte, <c>Off</c> „Keine Datenquelle eingerichtet“.
/// Abfragen lesen nur den vorgehaltenen Stand des letzten Refreshs.
/// </remarks>
public sealed class AstroPlugin(IAstroSource source, IOptions<AstroPluginOptions> options, TimeProvider time)
    : IDashboardPlugin, IPluginDetailItems, IPluginCredentials
{
    private readonly AstroPluginOptions _options = options.Value;
    private volatile AstroViews? _views;

    public const string PluginId = "astro";

    public string Id => PluginId;

    public string Name => "Astrosession";

    public TileSize TileSize => TileSize.Wide2x1;

    public TimeSpan PollInterval => _options.PollInterval;

    public IReadOnlyList<CredentialField> CredentialFields { get; } =
    [
        new($"{AstroPluginOptions.SectionName}:{nameof(AstroPluginOptions.ApiKey)}", "Schlüssel", CredentialKind.Generated,
            "In StarMessenger unter „Send Data to StarBoard“ eintragen."),
    ];

    public async Task RefreshAsync(CancellationToken ct)
    {
        var snapshot = await source.LoadAsync(ct).ConfigureAwait(false);
        _views = new AstroViews(source.Kind, snapshot, time.GetUtcNow());
    }

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Tile);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Latest());

    /// <param name="key"><see cref="AstroSessionInfo.Id"/></param>
    public Task<object?> GetDetailItemAsync(string key, CancellationToken ct) => Task.FromResult<object?>(_views?.Session(key));
}
