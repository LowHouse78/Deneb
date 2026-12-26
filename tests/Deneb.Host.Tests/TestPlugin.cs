using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Tests;

/// <summary>Steuerbares Plugin für Tests: zählt Refreshes, kann blockieren oder fehlschlagen.</summary>
internal sealed class TestPlugin(
    string id = "test",
    TileSize tileSize = TileSize.Small1x1,
    TimeSpan? pollInterval = null,
    string? name = null) : IDashboardPlugin, IPluginUserRefresh
{
    private int _refreshCount;
    private volatile object? _data;

    public string Id => id;

    public string Name => name ?? $"Test {id}";

    public TileSize TileSize => tileSize;

    public TimeSpan PollInterval { get; } = pollInterval ?? TimeSpan.FromHours(1);

    /// <summary>Wenn gesetzt, wartet jeder Refresh auf diese Task (zum Testen von „noch keine Daten“).</summary>
    public Task? Gate { get; set; }

    /// <summary>Wenn gesetzt, wirft jeder Refresh eine Exception mit dieser Meldung.</summary>
    public string? FailWith { get; set; }

    public int RefreshCount => Volatile.Read(ref _refreshCount);

    private int _userRefreshes;

    /// <summary>Wie oft der Nutzer aktualisiert hat (<c>POST …/refresh</c>).</summary>
    public int UserRefreshes => Volatile.Read(ref _userRefreshes);

    public void UserRefreshRequested() => Interlocked.Increment(ref _userRefreshes);

    public async Task RefreshAsync(CancellationToken ct)
    {
        if (Gate is { } gate)
        {
            await gate.WaitAsync(ct);
        }
        var n = Interlocked.Increment(ref _refreshCount);
        if (FailWith is { } message)
        {
            throw new InvalidOperationException(message);
        }
        _data = new { refresh = n };
    }

    public Task<object?> GetTileDataAsync(CancellationToken ct) =>
        Task.FromResult<object?>(_data is { } d ? new { kind = "tile", data = d } : null);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) =>
        Task.FromResult<object?>(_data is { } d ? new { kind = "detail", data = d } : null);
}
