using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Astro.Demo;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro.Tests;

public class AstroPluginTests
{
    private readonly ManualTimeProvider _time = new(Times.T0);

    private AstroPlugin Plugin(IAstroSource source, AstroPluginOptions? options = null) =>
        new(source, Options.Create(options ?? new AstroPluginOptions()), _time);

    [Fact]
    public void Describes_itself_like_the_tile_on_the_start_screen()
    {
        var plugin = Plugin(new NoAstroSource(), new AstroPluginOptions { PollInterval = TimeSpan.FromSeconds(30) });

        Assert.Equal("astro", plugin.Id);
        Assert.Equal("Astrosession", plugin.Name);
        Assert.Equal(TileSize.Wide2x1, plugin.TileSize);
        Assert.Equal(TimeSpan.FromSeconds(30), plugin.PollInterval);
    }

    [Fact]
    public async Task Has_no_data_before_the_first_refresh()
    {
        var plugin = Plugin(new DemoAstroSource(_time));

        Assert.Null(await plugin.GetTileDataAsync(CancellationToken.None));
        Assert.Null(await plugin.GetDetailDataAsync(CancellationToken.None));
        Assert.Null(await plugin.GetDetailItemAsync("20261217T183715Z", CancellationToken.None));
    }

    [Fact]
    public async Task Without_source_reports_none_and_no_session()
    {
        var plugin = Plugin(new NoAstroSource());

        await plugin.RefreshAsync(CancellationToken.None);

        var tile = Assert.IsType<AstroTileData>(await plugin.GetTileDataAsync(CancellationToken.None));
        Assert.Equal(AstroSourceKind.None, tile.Source);
        Assert.Null(tile.Session);
        Assert.Empty(tile.Frames);
        Assert.Equal(AstroThresholds.None, tile.Thresholds);
        Assert.Equal(Times.T0, tile.FetchedAt);
        var detail = Assert.IsType<AstroDetailData>(await plugin.GetDetailDataAsync(CancellationToken.None));
        Assert.Null(detail.Session);
        Assert.Null(detail.PreviewDataUrl);
    }

    [Fact]
    public async Task Demo_session_is_summarised_for_tile_and_detail()
    {
        var plugin = Plugin(new DemoAstroSource(_time));

        await plugin.RefreshAsync(CancellationToken.None);

        var tile = Assert.IsType<AstroTileData>(await plugin.GetTileDataAsync(CancellationToken.None));
        var session = tile.Session!;
        Assert.Equal(AstroSourceKind.Demo, tile.Source);
        Assert.Equal(("20261217T183715Z", "M 33", true, 100), (session.Id, session.Target, session.IsLive, session.FrameCount));
        Assert.Equal(100 * 120, session.IntegrationSeconds);
        Assert.Equal(["L", "R", "G"], session.Filters);
        Assert.Equal(Times.T0, session.LastExposureEnd);
        Assert.Equal(100, tile.Frames.Count);
        Assert.Equal(("20261216T203400Z", "M 33"), (tile.Compare!.Id, tile.Compare.Target));

        var detail = Assert.IsType<AstroDetailData>(await plugin.GetDetailDataAsync(CancellationToken.None));
        Assert.Equal(100, detail.Frames.Count);
        Assert.Equal(174, detail.CompareFrames.Count);
        Assert.Equal(3, detail.Messages.Count);
        Assert.StartsWith("data:image/svg+xml;base64,", detail.PreviewDataUrl, StringComparison.Ordinal);
        Assert.Equal(detail.Frames[^1].ToSummary(), tile.Frames[^1]);
    }

    [Fact]
    public async Task Each_refresh_takes_the_newest_state()
    {
        var plugin = Plugin(new DemoAstroSource(_time));
        await plugin.RefreshAsync(CancellationToken.None);

        _time.Now = Times.T0.AddMinutes(10);
        await plugin.RefreshAsync(CancellationToken.None);

        var tile = (AstroTileData)(await plugin.GetTileDataAsync(CancellationToken.None))!;
        Assert.True(tile.Session!.FrameCount > 100);
        Assert.Equal(_time.Now, tile.FetchedAt);
    }

    [Fact]
    public async Task Source_errors_fail_the_refresh_and_keep_the_last_state()
    {
        var source = new FlakySource(new DemoAstroSource(_time));
        var plugin = Plugin(source);
        await plugin.RefreshAsync(CancellationToken.None);

        source.Fail = true;
        await Assert.ThrowsAsync<IOException>(() => plugin.RefreshAsync(CancellationToken.None));

        Assert.NotNull(await plugin.GetTileDataAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Each_session_can_be_requested_and_compares_with_the_one_before()
    {
        var source = new FixedSource(TestFrames.Snapshot(
            [
                new("M 31", TestFrames.Frame(1, Times.T0.AddHours(-20))),
                new("M 33", TestFrames.Frame(2, Times.T0.AddMinutes(-10))),
                new("M 33", TestFrames.Frame(3, Times.T0.AddMinutes(-5))),
            ],
            isLive: true,
            previews: new Dictionary<int, AstroPreview> { [1] = new("image/jpeg", [1, 2, 3]), [2] = new("image/jpeg", [4]) }));
        var plugin = Plugin(source);
        await plugin.RefreshAsync(CancellationToken.None);

        var latest = (AstroDetailData)(await plugin.GetDetailDataAsync(CancellationToken.None))!;
        Assert.Equal(["M 31", "M 33"], latest.Sessions.Select(s => s.Target));
        Assert.Equal(latest.Sessions[1], latest.Session);
        Assert.Equal(latest.Sessions[0], latest.Compare); // vorige Session, auch mit anderem Ziel
        Assert.Single(latest.CompareFrames);
        Assert.Null(latest.PreviewDataUrl); // nur die Vorschau des letzten Bildes zählt

        var older = (AstroDetailData)(await plugin.GetDetailItemAsync(latest.Sessions[0].Id, CancellationToken.None))!;
        Assert.Equal(latest.Sessions, older.Sessions);
        Assert.Equal(("M 31", false), (older.Session!.Target, older.Session.IsLive));
        Assert.Equal([1], older.Frames.Select(f => f.Id));
        Assert.Null(older.Compare);
        Assert.Empty(older.CompareFrames);
        Assert.Equal("data:image/jpeg;base64,AQID", older.PreviewDataUrl);

        Assert.Null(await plugin.GetDetailItemAsync("20200101T000000Z", CancellationToken.None));
    }

    [Fact]
    public async Task Without_captures_there_is_no_session()
    {
        var plugin = Plugin(new FixedSource(TestFrames.Snapshot([])));

        await plugin.RefreshAsync(CancellationToken.None);

        var detail = (AstroDetailData)(await plugin.GetDetailDataAsync(CancellationToken.None))!;
        Assert.Null(detail.Session);
        Assert.Null(detail.Compare);
        Assert.Empty(detail.Sessions);
        Assert.Empty(detail.CompareFrames);
        Assert.Null(detail.PreviewDataUrl);
    }

    [Fact]
    public async Task Frames_without_filter_or_duration_still_count()
    {
        var plugin = Plugin(new FixedSource(TestFrames.Snapshot(
        [
            new(null, TestFrames.Frame(1, Times.T0.AddMinutes(-10)) with { Filter = null, Duration = null }),
            new(null, TestFrames.Frame(2, Times.T0.AddMinutes(-5))),
        ])));

        await plugin.RefreshAsync(CancellationToken.None);

        var detail = (AstroDetailData)(await plugin.GetDetailDataAsync(CancellationToken.None))!;
        Assert.Equal((2, 120d), (detail.Session!.FrameCount, detail.Session.IntegrationSeconds));
        Assert.Equal(["L"], detail.Session.Filters);
        Assert.Null(detail.Session.Target);
    }

    private sealed class FixedSource(AstroSnapshot snapshot) : IAstroSource
    {
        public AstroSourceKind Kind => AstroSourceKind.Demo;

        public Task<AstroSnapshot?> LoadAsync(CancellationToken ct) => Task.FromResult<AstroSnapshot?>(snapshot);
    }

    private sealed class FlakySource(IAstroSource inner) : IAstroSource
    {
        public bool Fail { get; set; }

        public AstroSourceKind Kind => inner.Kind;

        public Task<AstroSnapshot?> LoadAsync(CancellationToken ct) =>
            Fail ? Task.FromException<AstroSnapshot?>(new IOException("Quelle nicht erreichbar")) : inner.LoadAsync(ct);
    }
}
