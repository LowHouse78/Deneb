using Deneb.Plugins.Auto.History;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

public sealed class SqliteTelemetrySnapshotStoreTests : IDisposable
{
    private static readonly DateTimeOffset T = new(2026, 12, 14, 17, 18, 4, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));
    private readonly CancellationToken _ct = CancellationToken.None;

    private SqliteTelemetrySnapshotStore Store() =>
        new(Options.Create(new AutoPluginOptions { DatabasePath = Path.Combine(_dir, "sub", "auto.db") }), new TestHostEnvironment(_dir));

    private static TelemetrySnapshot Snapshot(DateTimeOffset vehicleTime, int battery = 69) =>
        new(vehicleTime, vehicleTime.AddHours(20), battery, 326.1, 350.6, 491, "none");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task Creates_folder_and_database_on_first_use()
    {
        var store = Store();

        Assert.True(await store.AddAsync(Snapshot(T), _ct));

        Assert.True(File.Exists(store.DatabaseFile));
    }

    [Fact]
    public async Task Ignores_duplicate_vehicle_reports()
    {
        var store = Store();

        Assert.True(await store.AddAsync(Snapshot(T), _ct));
        Assert.False(await store.AddAsync(Snapshot(T, battery: 70), _ct));

        Assert.Equal(69, Assert.Single(await store.GetSinceAsync(DateTimeOffset.MinValue, _ct)).BatteryLevel);
    }

    [Fact]
    public async Task Round_trips_values_including_nulls_and_milliseconds()
    {
        var store = Store();
        var full = Snapshot(T.AddMilliseconds(619));
        var sparse = new TelemetrySnapshot(T.AddHours(1), T.AddHours(2), null, null, null, null, null);

        await store.AddAsync(sparse, _ct);
        await store.AddAsync(full, _ct);
        var all = await store.GetSinceAsync(DateTimeOffset.MinValue, _ct);

        Assert.Equal([full, sparse], all);
    }

    [Fact]
    public async Task Filters_by_vehicle_time_and_survives_a_restart()
    {
        await Store().AddAsync(Snapshot(T), _ct);
        await Store().AddAsync(Snapshot(T.AddDays(1)), _ct);

        var recent = await Store().GetSinceAsync(T.AddHours(1), _ct);

        Assert.Equal(T.AddDays(1), Assert.Single(recent).VehicleTimestamp);
    }

    [Fact]
    public async Task Refuses_a_newer_schema()
    {
        var store = Store();
        await store.AddAsync(Snapshot(T), _ct);
        await using (var c = new SqliteConnection($"Data Source={store.DatabaseFile};Pooling=False"))
        {
            await c.OpenAsync(_ct);
            await using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 2";
            await cmd.ExecuteNonQueryAsync(_ct);
        }

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Store().AddAsync(Snapshot(T.AddDays(1)), _ct));

        Assert.Contains("Schema-Version 2", ex.Message);
    }
}
