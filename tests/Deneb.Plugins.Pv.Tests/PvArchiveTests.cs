using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Deneb.Plugins.Pv.Tests.Fixtures;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>Umrechnung der Archivwerte in Abschnitte des Tagesverlaufs.</summary>
public class ArchiveMapperTests
{
    private static readonly DateOnly Day = new(2026, 12, 16);
    private static readonly DateTimeOffset Later = Utc("2026-12-31T00:00:00Z");

    private static FroniusArchiveNode Node(params (string Channel, (int Seconds, double Value)[] Values)[] channels) =>
        new(channels.ToDictionary(c => c.Channel, c => (IReadOnlyDictionary<int, double>)c.Values.ToDictionary(v => v.Seconds, v => v.Value)));

    /// <summary>Hybrid um 12:00–12:05: 400 V × 4 A = 1600 W PV, gibt 600 W ab; Netz 120 W Bezug, 60 W Einspeisung.</summary>
    private static FroniusArchive Hybrid(int from = 43200, int to = 43500) => new(
    [
        Node(
            (FroniusArchiveChannels.Produced, [(from, 0), (to, 50)]),
            (FroniusArchiveChannels.Consumed, [(from, 0), (to, 0)]),
            ("Voltage_DC_String_1", [(to, 400)]), ("Current_DC_String_1", [(to, 4)])),
        Node(
            (FroniusArchiveChannels.ImportCounter, [(from, 1000), (to, 1010)]),
            (FroniusArchiveChannels.ExportCounter, [(from, 5000), (to, 5005)])),
        Node((FroniusArchiveChannels.StateOfCharge, [(from, 40), (to, 41.5)])),
    ]);

    private static FroniusArchive Wr2(params (int, double)[] produced) => new([Node((FroniusArchiveChannels.Produced, produced))]);

    [Fact]
    public void Combines_the_systems_like_the_live_values()
    {
        var samples = ArchiveMapper.Samples(Day, [Hybrid(), Wr2((43500, 25))], Later);

        // PV 1600 (Gleichstrom) + 300; Verbrauch = 120 − 60 + 600 + 300. Der Zeitstempel ist das Ende des Abschnitts.
        Assert.Equal([new PowerSample(Utc("2026-12-16T11:00:00Z"), 0, 1900, 960, 120, 60, null, null, 41.5)], samples);
    }

    [Fact]
    public void Battery_power_is_not_production()
    {
        // Abends: keine Sonne, der Akku gibt über „String 2“ 394 V × 4 A ab und deckt den Verbrauch.
        var hybrid = new FroniusArchive(
        [
            Node(
                (FroniusArchiveChannels.Produced, [(64800, 120)]),
                ("Voltage_DC_String_1", [(64800, 90)]), ("Current_DC_String_1", [(64800, 0)]),
                ("Voltage_DC_String_2", [(64800, 394)]), ("Current_DC_String_2", [(64800, 4)])),
            Node((FroniusArchiveChannels.ImportCounter, [(64500, 0), (64800, 0)]), (FroniusArchiveChannels.ExportCounter, [(64500, 0), (64800, 0)])),
            Node((FroniusArchiveChannels.StateOfCharge, [(64800, 16.5)])),
        ]);

        var sample = Assert.Single(ArchiveMapper.Samples(Day, [hybrid], Later));

        Assert.Equal((0, 1440), (sample.PvW, sample.LoadW));
        Assert.DoesNotContain("Current_DC_String_2", FroniusArchiveChannels.All);
    }

    [Fact]
    public void Hybrid_taking_power_from_the_grid_reduces_the_consumption()
    {
        var hybrid = new FroniusArchive(
        [
            Node((FroniusArchiveChannels.Produced, [(43500, 0)]), (FroniusArchiveChannels.Consumed, [(43500, 20)])),
            Node((FroniusArchiveChannels.ImportCounter, [(43200, 0), (43500, 50)]), (FroniusArchiveChannels.ExportCounter, [(43200, 0), (43500, 0)])),
        ]);

        Assert.Equal(360, Assert.Single(ArchiveMapper.Samples(Day, [hybrid], Later)).LoadW); // 600 W Bezug, 240 W in den Akku
    }

    [Fact]
    public void Buckets_missing_from_one_system_are_left_out()
    {
        Assert.Empty(ArchiveMapper.Samples(Day, [Hybrid(), Wr2((43800, 25))], Later));
    }

    [Fact]
    public void Systems_without_any_data_do_not_block_the_others()
    {
        var sample = Assert.Single(ArchiveMapper.Samples(Day, [new FroniusArchive([]), Wr2((43500, 25))], Later));

        Assert.Equal((300, (double?)null, (double?)null), (sample.PvW, sample.LoadW, sample.Soc));
        Assert.Empty(ArchiveMapper.Samples(Day, [new FroniusArchive([])], Later));
    }

    [Fact]
    public void Ignores_buckets_that_are_not_over_yet()
    {
        Assert.Empty(ArchiveMapper.Samples(Day, [Wr2((43500, 25))], Utc("2026-12-16T11:04:59Z")));
        Assert.Single(ArchiveMapper.Samples(Day, [Wr2((43500, 25))], Utc("2026-12-16T11:05:00Z")));
    }

    [Fact]
    public void Clock_times_survive_the_change_to_summer_time()
    {
        // 29.03.2026: auf 01:55 folgt 03:00 (Stunde 2 fehlt), dazwischen liegen nur 5 Minuten.
        var samples = ArchiveMapper.Samples(new DateOnly(2026, 3, 29), [Hybrid(from: 6900, to: 10800)], Later);

        var last = samples[^1];
        Assert.Equal((Utc("2026-03-29T00:55:00Z"), 120), (last.Start, last.GridImportW));
    }

    [Fact]
    public void The_repeated_hour_in_autumn_leaves_no_false_consumption()
    {
        // 25.10.2026: Zwischen den Zeitstempeln 01:55 und 02:00 liegen 65 Minuten, ihr Zählerunterschied gilt nicht für 5.
        var samples = ArchiveMapper.Samples(new DateOnly(2026, 10, 25), [Hybrid(from: 6900, to: 7200)], Later);

        Assert.Null(samples[^1].LoadW);
        Assert.Equal(1600, samples[^1].PvW);
    }

    [Fact]
    public async Task Fixtures_cover_a_whole_day()
    {
        var client = FakeClient();
        var archives = await Task.WhenAll(new[] { Hybrid_, Wr2_ }.Select(s => client.GetArchiveAsync(s, Day, CancellationToken.None)));

        var samples = ArchiveMapper.Samples(Day, archives.Select(a => a.Data), Later);

        Assert.Equal(287, samples.Count); // 00:00 bis 23:55, der letzte Abschnitt stünde im Folgetag
        Assert.Equal(Utc("2026-12-15T23:00:00Z"), samples[0].Start);
        Assert.All(samples, s => Assert.InRange(s.LoadW!.Value, 415, 2025));
    }

    private static FroniusSystemOptions Hybrid_ => Fixtures.Hybrid;

    private static FroniusSystemOptions Wr2_ => Fixtures.Wr2;
}

/// <summary>Vergangene Tage im PV-Plugin: Abruf aus dem Archiv, Speicherung, Fehler; Lücken von heute.</summary>
public class PvPastDayTests
{
    /// <summary>Donnerstag, 17.12.2026, 10:00 in Berlin.</summary>
    private static readonly DateTimeOffset T0 = Utc("2026-12-17T09:00:00Z");
    private static readonly DateOnly Yesterday = new(2026, 12, 16);

    private readonly ControllableFroniusClient _client = new();
    private readonly InMemoryHistoryStore _history = new();
    private readonly ManualTimeProvider _time = new(T0);
    private readonly CancellationToken _ct = CancellationToken.None;

    private PvPlugin Plugin(bool fillToday = false) => new(
        _client,
        _history,
        Options.Create(new PvPluginOptions { FillTodayFromArchive = fillToday }),
        new TestOptionsMonitor<FroniusOptions>(new FroniusOptions { Systems = [Hybrid, Wr2] }),
        new StubWattpilot(),
        new TestOptionsMonitor<WattpilotOptions>(new WattpilotOptions()),
        _time,
        NullLogger<PvPlugin>.Instance);

    private async Task<PvPastDay> Day(PvPlugin plugin, string key = "2026-12-16") =>
        Assert.IsType<PvPastDay>(await plugin.GetDetailItemAsync(key, _ct));

    [Fact]
    public async Task Fetches_a_day_once_and_keeps_it()
    {
        var plugin = Plugin();

        var first = await Day(plugin);
        var second = await Day(plugin);
        var afterRestart = await Day(Plugin());

        Assert.Equal((Utc("2026-12-15T23:00:00Z"), PvHistorySource.Archive, 287), (first.History.Day, first.History.Source, first.History.Points.Count));
        Assert.True(first.History is { PvWh: > 0, LoadWh: > 0, AutarkyPercent: > 0 });
        Assert.Equal(first.History.Points, second.History.Points);
        Assert.Equal(first.History.Points, afterRestart.History.Points);
        Assert.Equal(2, _client.ArchiveCalls); // je Anlage einmal
        Assert.Equal([Yesterday, Yesterday], _client.ArchiveDays);
        Assert.Empty(first.FailedSystems);
        Assert.Empty(first.SystemsWithoutData);
    }

    [Theory]
    [InlineData("2026-12-17")] // heute kommt aus den normalen Detaildaten
    [InlineData("2026-12-18")]
    [InlineData("1999-01-01")]
    [InlineData("16.12.2026")]
    [InlineData("gestern")]
    public async Task Rejects_keys_that_are_not_a_past_day(string key)
    {
        Assert.Null(await Plugin().GetDetailItemAsync(key, _ct));
        Assert.Equal(0, _client.ArchiveCalls);
    }

    [Fact]
    public async Task Own_recording_wins_over_the_archive()
    {
        var noon = Utc("2026-12-16T11:00:00Z");
        _history.Items.Add(new PowerSample(noon, 20, 9999, 8888, 0, 0, 0, 0, 50, VehicleW: 3600));

        var day = await Day(Plugin());

        Assert.Equal((9999, 3600), day.History.Points.Where(p => p.At == noon).Select(p => (p.PvW, p.VehicleW)).Single());
        Assert.Equal(PvHistorySource.Mixed, day.History.Source);
    }

    [Fact]
    public async Task A_completely_recorded_day_needs_no_archive()
    {
        var start = Utc("2026-12-15T23:00:00Z");
        _history.Items.AddRange(Enumerable.Range(0, 288).Select(i => new PowerSample(start.AddMinutes(5 * i), 20, 0, 300, 300, 0, 0, 0, 20)));

        var day = await Day(Plugin());

        Assert.Equal((PvHistorySource.Recorded, 288), (day.History.Source, day.History.Points.Count));
        Assert.Equal(0, _client.ArchiveCalls);
    }

    [Fact]
    public async Task A_failed_system_is_reported_and_the_day_is_tried_again_after_a_pause()
    {
        _client.Failing.Add(("hybrid", FroniusEndpoint.Archive));
        var plugin = Plugin();

        var failed = await Day(plugin);
        _client.Failing.Clear();
        var tooSoon = await Day(plugin);
        _time.Now += PvArchive.RetryDelay;
        var later = await Day(plugin);

        Assert.Equal(["Hybrid"], failed.FailedSystems);
        Assert.Empty(failed.History.Points); // ohne eine Anlage wären die Summen falsch
        Assert.Equal(["Hybrid"], tooSoon.FailedSystems);
        Assert.Empty(later.FailedSystems);
        Assert.Equal(287, later.History.Points.Count);
        Assert.Equal(4, _client.ArchiveCalls);
    }

    [Fact]
    public async Task Names_systems_without_archive_data()
    {
        _client.ArchiveOverrides["hybrid"] = new FroniusArchive([]);

        var first = await Day(Plugin());
        var stored = await Day(Plugin());

        Assert.Equal(["Hybrid"], first.SystemsWithoutData);
        Assert.Equal(["Hybrid"], stored.SystemsWithoutData);
        Assert.All(stored.History.Points, p => Assert.Null(p.LoadW));
        Assert.Equal(2, _client.ArchiveCalls);
    }

    [Fact]
    public async Task Right_after_midnight_yesterday_is_not_final_yet()
    {
        _time.Now = Utc("2026-12-16T23:10:00Z"); // 00:10
        var plugin = Plugin();

        await Day(plugin);
        Assert.Empty(_history.ArchivedDays);

        _time.Now = Utc("2026-12-17T00:00:00Z"); // 01:00
        await Day(plugin);
        Assert.Contains(Yesterday, _history.ArchivedDays.Keys);
    }

    [Fact]
    public async Task Only_one_day_at_a_time_and_abandoned_waiting_is_skipped()
    {
        var gate = new TaskCompletionSource();
        _client.ArchiveGate = gate.Task;
        var plugin = Plugin();
        using var abandoned = new CancellationTokenSource();

        var running = plugin.GetDetailItemAsync("2026-12-16", abandoned.Token);
        var waiting = plugin.GetDetailItemAsync("2026-12-15", abandoned.Token);
        var last = plugin.GetDetailItemAsync("2026-12-14", _ct);
        await abandoned.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Equal(2, _client.ArchiveCalls);
        gate.SetResult();

        Assert.NotNull(await running); // läuft zu Ende und wird gespeichert
        Assert.NotNull(await last);
        Assert.DoesNotContain(new DateOnly(2026, 12, 15), _client.ArchiveDays);
        Assert.Equal([new DateOnly(2026, 12, 14), Yesterday], _history.ArchivedDays.Keys.Order());
    }

    [Fact]
    public async Task Fills_todays_gaps_once_after_the_start()
    {
        var plugin = Plugin(fillToday: true);

        await plugin.RefreshAsync(_ct);
        Assert.Single(await Today(plugin));
        var today = await RefreshUntil(plugin, points => points.Count > 1);
        var calls = _client.ArchiveCalls;
        for (var i = 0; i < 5; i++)
        {
            await Refresh(plugin);
        }

        // 00:00 bis 10:00 aus dem Archiv, danach die eigene Messung.
        Assert.Equal((Utc("2026-12-16T23:00:00Z"), 121), (today[0].At, today.Count));
        Assert.Equal(T0, today[^1].At);
        Assert.Equal((2, 2), (calls, _client.ArchiveCalls));
        Assert.Empty(_history.ArchivedDays); // der Tag ist noch nicht zu Ende
    }

    [Fact]
    public async Task A_failed_backfill_waits_before_it_tries_again()
    {
        _client.Failing.Add(("wr2", FroniusEndpoint.Archive));
        var plugin = Plugin(fillToday: true);
        for (var i = 0; i < 10; i++)
        {
            await Refresh(plugin);
            await Task.Delay(10, _ct);
        }

        Assert.Equal(2, _client.ArchiveCalls);
        Assert.Single(await Today(plugin));

        _client.Failing.Clear();
        _time.Now += TimeSpan.FromMinutes(31);
        Assert.True((await RefreshUntil(plugin, points => points.Count > 5)).Count > 120);
    }

    private static async Task<IReadOnlyList<PvHistoryPoint>> Today(PvPlugin plugin) =>
        Assert.IsType<PvDetailData>(await plugin.GetDetailDataAsync(CancellationToken.None)).Today.Points;

    private async Task Refresh(PvPlugin plugin)
    {
        _time.Now += TimeSpan.FromSeconds(1);
        await plugin.RefreshAsync(_ct);
    }

    private async Task<IReadOnlyList<PvHistoryPoint>> RefreshUntil(PvPlugin plugin, Func<IReadOnlyList<PvHistoryPoint>, bool> done)
    {
        for (var i = 0; i < 200; i++)
        {
            await Refresh(plugin);
            var points = await Today(plugin);
            if (done(points))
            {
                return points;
            }
            await Task.Delay(10, _ct);
        }
        throw new TimeoutException("Lücken wurden nicht gefüllt");
    }
}
