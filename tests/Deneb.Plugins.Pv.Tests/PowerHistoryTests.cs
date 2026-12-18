using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Model;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using static Deneb.Plugins.Pv.Tests.Fixtures;

namespace Deneb.Plugins.Pv.Tests;

public class PowerBucketAccumulatorTests
{
    private static PvPowerNow Now(int? pv, int? load, int? grid, int? battery, double? soc) =>
        new(null, pv, load, grid, battery, soc, null, null, true);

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
