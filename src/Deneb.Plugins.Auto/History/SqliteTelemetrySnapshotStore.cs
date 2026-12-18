using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.History;

/// <summary>
/// Verlauf in einer SQLite-Datei. Zeiten als UTC-Text mit fester Länge ("2026-12-14T17:18:04.000Z"),
/// damit Sortierung und Vergleich als Text stimmen. Schema-Version in <c>PRAGMA user_version</c>.
/// </summary>
public sealed class SqliteTelemetrySnapshotStore : ITelemetrySnapshotStore
{
    private const int SchemaVersion = 1;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    private const string Columns =
        "vehicle_timestamp, fetched_at, battery_level, range_with_ac_km, range_without_ac_km, odometer_km, charging_status";

    private readonly string _connectionString;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public SqliteTelemetrySnapshotStore(IOptions<AutoPluginOptions> options, IHostEnvironment environment)
    {
        DatabaseFile = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DatabasePath));
        // Ohne Pooling: Datei wird nach jedem Zugriff freigegeben (ein Schreibvorgang je Abruf, Leistung egal).
        _connectionString = new SqliteConnectionStringBuilder { DataSource = DatabaseFile, Pooling = false }.ToString();
    }

    public string DatabaseFile { get; }

    public async Task<bool> AddAsync(TelemetrySnapshot s, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO telemetry_snapshot
                (vehicle_timestamp, fetched_at, battery_level, range_with_ac_km, range_without_ac_km, odometer_km, charging_status)
            VALUES ($vehicle, $fetched, $battery, $withAc, $withoutAc, $odometer, $charging)
            """;
        cmd.Parameters.AddWithValue("$vehicle", Format(s.VehicleTimestamp));
        cmd.Parameters.AddWithValue("$fetched", Format(s.FetchedAt));
        cmd.Parameters.AddWithValue("$battery", (object?)s.BatteryLevel ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$withAc", (object?)s.RangeWithAcKm ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$withoutAc", (object?)s.RangeWithoutAcKm ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$odometer", (object?)s.OdometerKm ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$charging", (object?)s.ChargingStatus ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task<IReadOnlyList<TelemetrySnapshot>> GetSinceAsync(DateTimeOffset since, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {Columns}
            FROM telemetry_snapshot
            WHERE vehicle_timestamp >= $since
            ORDER BY vehicle_timestamp
            """;
        cmd.Parameters.AddWithValue("$since", Format(since));

        var result = new List<TelemetrySnapshot>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(Read(reader));
        }
        return result;
    }

    public async Task<TelemetrySnapshot?> FindOdometerAsync(DateTimeOffset at, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        return await FirstAsync(connection, "vehicle_timestamp < $at ORDER BY vehicle_timestamp DESC", at, ct)
            ?? await FirstAsync(connection, "vehicle_timestamp >= $at ORDER BY vehicle_timestamp", at, ct);
    }

    private static async Task<TelemetrySnapshot?> FirstAsync(SqliteConnection connection, string condition, DateTimeOffset at, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {Columns}
            FROM telemetry_snapshot
            WHERE odometer_km IS NOT NULL AND {condition}
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$at", Format(at));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    private static TelemetrySnapshot Read(SqliteDataReader reader) => new(
        Parse(reader.GetString(0)),
        Parse(reader.GetString(1)),
        reader.IsDBNull(2) ? null : reader.GetInt32(2),
        reader.IsDBNull(3) ? null : reader.GetDouble(3),
        reader.IsDBNull(4) ? null : reader.GetDouble(4),
        reader.IsDBNull(5) ? null : reader.GetDouble(5),
        reader.IsDBNull(6) ? null : reader.GetString(6));

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        if (!_initialized)
        {
            await _initLock.WaitAsync(ct);
            try
            {
                if (!_initialized)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(DatabaseFile)!);
                    await using var init = new SqliteConnection(_connectionString);
                    await init.OpenAsync(ct);
                    await MigrateAsync(init, ct);
                    _initialized = true;
                }
            }
            finally
            {
                _initLock.Release();
            }
        }

        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    private static async Task MigrateAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        var current = Convert.ToInt32(await version.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);

        if (current > SchemaVersion)
        {
            throw new InvalidOperationException(
                $"Verlaufsdatenbank hat Schema-Version {current}, unterstützt wird bis {SchemaVersion}. Neuere Programmversion verwenden.");
        }
        if (current == SchemaVersion)
        {
            return;
        }

        await using var create = connection.CreateCommand();
        create.CommandText = $"""
            CREATE TABLE IF NOT EXISTS telemetry_snapshot (
                vehicle_timestamp   TEXT NOT NULL PRIMARY KEY,
                fetched_at          TEXT NOT NULL,
                battery_level       INTEGER NULL,
                range_with_ac_km    REAL NULL,
                range_without_ac_km REAL NULL,
                odometer_km         REAL NULL,
                charging_status     TEXT NULL
            ) WITHOUT ROWID;
            PRAGMA user_version = {SchemaVersion};
            """;
        await create.ExecuteNonQueryAsync(ct);
    }

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) =>
        DateTimeOffset.ParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
