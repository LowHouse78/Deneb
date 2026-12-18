using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.History;

/// <summary>
/// Tagesverlauf in einer SQLite-Datei, ein Eintrag je abgeschlossenem Abschnitt (288 je Tag).
/// Zeiten als UTC-Text mit fester Länge ("2026-12-17T08:55:00.000Z"), damit Sortierung und Vergleich als Text
/// stimmen. Schema-Version in <c>PRAGMA user_version</c>.
/// </summary>
public sealed class SqlitePowerHistoryStore : IPowerHistoryStore
{
    private const int SchemaVersion = 1;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    private readonly string _connectionString;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public SqlitePowerHistoryStore(IOptions<PvPluginOptions> options, IHostEnvironment environment)
    {
        DatabaseFile = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DatabasePath));
        // Ohne Pooling: Datei wird nach jedem Zugriff freigegeben (ein Schreibvorgang je 5 min, Leistung egal).
        _connectionString = new SqliteConnectionStringBuilder { DataSource = DatabaseFile, Pooling = false }.ToString();
    }

    public string DatabaseFile { get; }

    public async Task SaveAsync(PowerSample s, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO power_sample
                (bucket_start, samples, pv_w, load_w, grid_import_w, grid_export_w, battery_charge_w, battery_discharge_w, soc)
            VALUES ($start, $samples, $pv, $load, $import, $export, $charge, $discharge, $soc)
            """;
        cmd.Parameters.AddWithValue("$start", Format(s.Start));
        cmd.Parameters.AddWithValue("$samples", s.Samples);
        cmd.Parameters.AddWithValue("$pv", (object?)s.PvW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$load", (object?)s.LoadW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$import", (object?)s.GridImportW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$export", (object?)s.GridExportW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$charge", (object?)s.BatteryChargeW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$discharge", (object?)s.BatteryDischargeW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$soc", (object?)s.Soc ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<PowerSample>> GetRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT bucket_start, samples, pv_w, load_w, grid_import_w, grid_export_w, battery_charge_w, battery_discharge_w, soc
            FROM power_sample
            WHERE bucket_start >= $from AND bucket_start < $to
            ORDER BY bucket_start
            """;
        cmd.Parameters.AddWithValue("$from", Format(from));
        cmd.Parameters.AddWithValue("$to", Format(to));

        var result = new List<PowerSample>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new PowerSample(
                Parse(reader.GetString(0)),
                reader.GetInt32(1),
                Nullable(reader, 2),
                Nullable(reader, 3),
                Nullable(reader, 4),
                Nullable(reader, 5),
                Nullable(reader, 6),
                Nullable(reader, 7),
                Nullable(reader, 8)));
        }
        return result;
    }

    private static double? Nullable(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);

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
                $"PV-Verlaufsdatenbank hat Schema-Version {current}, unterstützt wird bis {SchemaVersion}. Neuere Programmversion verwenden.");
        }
        if (current == SchemaVersion)
        {
            return;
        }

        await using var create = connection.CreateCommand();
        create.CommandText = $"""
            CREATE TABLE IF NOT EXISTS power_sample (
                bucket_start        TEXT NOT NULL PRIMARY KEY,
                samples             INTEGER NOT NULL,
                pv_w                REAL NULL,
                load_w              REAL NULL,
                grid_import_w       REAL NULL,
                grid_export_w       REAL NULL,
                battery_charge_w    REAL NULL,
                battery_discharge_w REAL NULL,
                soc                 REAL NULL
            ) WITHOUT ROWID;
            PRAGMA user_version = {SchemaVersion};
            """;
        await create.ExecuteNonQueryAsync(ct);
    }

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) =>
        DateTimeOffset.ParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
