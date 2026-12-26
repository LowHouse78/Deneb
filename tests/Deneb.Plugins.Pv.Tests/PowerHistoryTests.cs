using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Model;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using static Deneb.Plugins.Pv.Tests.Fixtures;

namespace Deneb.Plugins.Pv.Tests;

public class PowerBucketAccumulatorTests
{
    private static PvPowerNow Now(int? pv, int? load, int? grid, int? battery, double? soc, int? vehicle = null) =>
        new(null, pv, load, load - (vehicle ?? 0), vehicle, grid, battery, soc, null, null, true);

    [Fact]
    public void Averages_values_per_bucket_and_splits_directions()
    {
        var acc = new PowerBucketAccumulator(PowerHistory.BucketSize);

        Assert.Null(acc.Add(Utc("2026-12-17T09:00:10Z"), Now(1000, 500, 100, -400, 20)));
        Assert.Null(acc.Add(Utc("2026-12-17T09:04:59Z"), Now(2000, 700, -300, 200, 22)));
        var finished = acc.Add(Utc("2026-12-17T09:05:00Z"), Now(0, 100, null, null, null));

        Assert.Equal(new PowerSample(Utc("2026-12-17T09:00:00Z"), 2, 1500, 600, 50, 150, 200, 100, 21), finished);
        Assert.Equal(new PowerSample(Utc("2026-12-17T09:05:00Z"), 1, 0, 100, null, null, null, null, null), acc.Current);
    }

    [Fact]
    public void Missing_values_do_not_dilute_the_average()
    {
        var acc = new PowerBucketAccumulator(PowerHistory.BucketSize);

        acc.Add(Utc("2026-12-17T09:00:00Z"), Now(1000, null, null, null, null));
        acc.Add(Utc("2026-12-17T09:01:00Z"), Now(1000, 400, -100, null, null));

        Assert.Equal(new PowerSample(Utc("2026-12-17T09:00:00Z"), 2, 1000, 400, 0, 100, null, null, null), acc.Current);
    }

    [Fact]
    public void Vehicle_power_is_averaged_only_while_the_wallbox_reports()
    {
        var acc = new PowerBucketAccumulator(PowerHistory.BucketSize);

        acc.Add(Utc("2026-12-17T09:00:00Z"), Now(1000, 4000, 3000, null, null, vehicle: 3600));
        acc.Add(Utc("2026-12-17T09:01:00Z"), Now(1000, 4400, 3400, null, null, vehicle: 4000));
        acc.Add(Utc("2026-12-17T09:02:00Z"), Now(1000, 600, -400, null, null)); // Wallbox kurz ohne Verbindung

        Assert.Equal(3800, acc.Current!.VehicleW);
        Assert.Equal(3000, acc.Current.LoadW);
    }
}

public sealed class SqlitePowerHistoryStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deneb-pv-tests", Guid.NewGuid().ToString("N"));

    private SqlitePowerHistoryStore Store() =>
        new(Options.Create(new PvPluginOptions { DatabasePath = Path.Combine(_dir, "sub", "pv.db") }), new TestHostEnvironment(_dir));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    [Fact]
    public async Task Saves_replaces_and_reads_a_range_in_order()
    {
        var store = Store();
        var a = new PowerSample(Utc("2026-12-17T09:05:00Z"), 20, 1500.5, 600, 0, 900.5, 0, 0, 30.5);
        var b = new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, null, null, null, null, null, null, null);

        await store.SaveAsync(a, default);
        await store.SaveAsync(b, default);
        await store.SaveAsync(a with { Samples = 21 }, default);
        var all = await store.GetRangeAsync(Utc("2026-12-17T00:00:00Z"), Utc("2026-12-18T00:00:00Z"), default);
        var later = await Store().GetRangeAsync(Utc("2026-12-17T09:05:00Z"), Utc("2026-12-17T09:10:00Z"), default);

        Assert.Equal([b, a with { Samples = 21 }], all);
        Assert.Equal([a with { Samples = 21 }], later);
        Assert.True(File.Exists(Path.Combine(_dir, "sub", "pv.db")));
    }

    [Fact]
    public async Task Stores_the_vehicle_power()
    {
        var store = Store();
        var sample = new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, 1500, 4200, 2700, 0, 0, 0, 30, VehicleW: 3680.5);

        await store.SaveAsync(sample, default);

        Assert.Equal([sample], await Store().GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));
    }

    [Fact]
    public async Task Upgrades_a_version_1_database_and_keeps_its_rows()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        var file = Path.Combine(_dir, "sub", "pv.db");
        await using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE power_sample (
                    bucket_start TEXT NOT NULL PRIMARY KEY, samples INTEGER NOT NULL, pv_w REAL NULL, load_w REAL NULL,
                    grid_import_w REAL NULL, grid_export_w REAL NULL, battery_charge_w REAL NULL,
                    battery_discharge_w REAL NULL, soc REAL NULL) WITHOUT ROWID;
                INSERT INTO power_sample VALUES ('2026-12-17T09:00:00.000Z', 20, 1500, 600, 0, 900, 0, 0, 30);
                PRAGMA user_version = 1;
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var store = Store();
        var old = Assert.Single(await store.GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));
        var next = new PowerSample(Utc("2026-12-17T09:05:00Z"), 20, 1500, 4200, 2700, 0, 0, 0, 30, VehicleW: 3600);
        await store.SaveAsync(next, default);

        Assert.Equal(new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, 1500, 600, 0, 900, 0, 0, 30, VehicleW: null), old);
        Assert.Equal([old, next], await Store().GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));
        await using var check = new SqliteConnection($"Data Source={file};Pooling=False");
        await check.OpenAsync();
        await using var version = check.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        Assert.Equal(4L, await version.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Upgrades_a_version_2_database_and_keeps_its_rows()
    {
        var sample = new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, 1500, 4200, 2700, 0, 0, 0, 30, VehicleW: 3600);
        await Store().SaveAsync(sample, default);
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "sub", "pv.db")};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "DROP TABLE archived_day; PRAGMA user_version = 2;";
            await cmd.ExecuteNonQueryAsync();
        }

        var store = Store();

        Assert.Null(await store.GetArchivedDayAsync(new DateOnly(2026, 12, 17), default));
        Assert.Equal([sample], await store.GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));
    }

    [Fact]
    public async Task Upgrades_a_version_3_database_and_drops_only_the_archive_values()
    {
        var day = new DateOnly(2026, 12, 17);
        var own = new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, 1500, 600, 0, 900, 0, 0, 30);
        var old = Store();
        await old.SaveAsync(own, default);
        await old.FillFromArchiveAsync([own with { Start = Utc("2026-12-17T17:00:00Z"), Samples = 0 }], new ArchivedDay(day, []), default);
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "sub", "pv.db")};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 3";
            await cmd.ExecuteNonQueryAsync();
        }

        var store = Store();

        Assert.Equal([own], await store.GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));
        Assert.Null(await store.GetArchivedDayAsync(day, default)); // wird neu geholt
        await store.FillFromArchiveAsync([], new ArchivedDay(day, []), default);
        Assert.NotNull(await Store().GetArchivedDayAsync(day, default)); // und nur einmal verworfen
    }

    [Fact]
    public async Task Archive_fills_gaps_but_keeps_own_measurements()
    {
        var store = Store();
        var day = new DateOnly(2026, 12, 17);
        var own = new PowerSample(Utc("2026-12-17T09:00:00Z"), 20, 1500, 600, 0, 900, 0, 0, 30);
        // Hybrid (mit Zähler) war nicht erreichbar: kein Verbrauch, PV nur von der anderen Anlage.
        var partial = new PowerSample(Utc("2026-12-17T09:05:00Z"), 20, 400, null, null, null, null, null, null, VehicleW: 3600);
        await store.SaveAsync(own, default);
        await store.SaveAsync(partial, default);

        PowerSample Archived(string at) => new(Utc(at), 0, 1000, 500, 10, 20, null, null, 31);
        await store.FillFromArchiveAsync(
            [Archived("2026-12-17T09:00:00Z"), Archived("2026-12-17T09:05:00Z"), Archived("2026-12-17T09:10:00Z")],
            new ArchivedDay(day, ["wr2", "wr3"]),
            default);
        var all = await store.GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default);
        var archived = await Store().GetArchivedDayAsync(day, default);

        Assert.Equal([own, Archived("2026-12-17T09:05:00Z") with { VehicleW = 3600 }, Archived("2026-12-17T09:10:00Z")], all);
        Assert.Equal([false, true, true], all.Select(s => s.FromArchive));
        Assert.Equal(["wr2", "wr3"], archived!.SystemsWithoutData);
        Assert.Null(await store.GetArchivedDayAsync(day.AddDays(1), default));
    }

    [Fact]
    public async Task Without_a_marker_the_day_stays_open()
    {
        var store = Store();

        await store.FillFromArchiveAsync([], null, default);
        await store.FillFromArchiveAsync([], new ArchivedDay(new DateOnly(2026, 12, 16), []), default);

        Assert.Null(await store.GetArchivedDayAsync(new DateOnly(2026, 12, 17), default));
        Assert.Empty((await store.GetArchivedDayAsync(new DateOnly(2026, 12, 16), default))!.SystemsWithoutData);
    }

    [Fact]
    public async Task Refuses_a_newer_schema()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "sub", "pv.db")};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 99";
            await cmd.ExecuteNonQueryAsync();
        }

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Store().GetRangeAsync(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, default));

        Assert.Contains("Schema-Version 99", ex.Message);
    }
}
