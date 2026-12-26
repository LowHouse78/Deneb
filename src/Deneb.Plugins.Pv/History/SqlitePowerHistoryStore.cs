using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.History;

/// <summary>
/// Tagesverlauf in einer SQLite-Datei, ein Eintrag je abgeschlossenem Abschnitt (288 je Tag).
/// Zeiten als UTC-Text mit fester Länge ("2026-12-17T08:55:00.000Z"), damit Sortierung und Vergleich als Text
/// stimmen. Schema-Version in <c>PRAGMA user_version</c>: 1 = erste Fassung, 2 = Spalte <c>vehicle_w</c> (Wallbox),
/// 3 = Tabelle <c>archived_day</c> (Tage, deren Archiv übernommen ist), 4 = Archivwerte verworfen (enthielten in
/// Version 3 den Akkustrom als Erzeugung; sie werden bei Bedarf neu geholt).
/// </summary>
public sealed class SqlitePowerHistoryStore : IPowerHistoryStore
{
    private const int SchemaVersion = 4;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    private const string CreateArchivedDay = """
        CREATE TABLE archived_day (
            day                  TEXT NOT NULL PRIMARY KEY,
            systems_without_data TEXT NOT NULL
        ) WITHOUT ROWID;
        """;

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

    private const string Columns =
        "bucket_start, samples, pv_w, load_w, grid_import_w, grid_export_w, battery_charge_w, battery_discharge_w, soc, vehicle_w";

    private const string Values = "$start, $samples, $pv, $load, $import, $export, $charge, $discharge, $soc, $vehicle";

    public async Task SaveAsync(PowerSample s, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"INSERT OR REPLACE INTO power_sample ({Columns}) VALUES ({Values})";
        Bind(cmd, s);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task FillFromArchiveAsync(IReadOnlyList<PowerSample> samples, ArchivedDay? completed, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        foreach (var sample in samples)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = $"""
                INSERT INTO power_sample ({Columns}) VALUES ({Values})
                ON CONFLICT (bucket_start) DO UPDATE SET
                    samples = excluded.samples, pv_w = excluded.pv_w, load_w = excluded.load_w,
                    grid_import_w = excluded.grid_import_w, grid_export_w = excluded.grid_export_w, soc = excluded.soc
                WHERE power_sample.load_w IS NULL AND excluded.load_w IS NOT NULL
                """;
            Bind(cmd, sample);
            await cmd.ExecuteNonQueryAsync(ct);
        }
        if (completed is not null)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = "INSERT OR REPLACE INTO archived_day (day, systems_without_data) VALUES ($day, $systems)";
            cmd.Parameters.AddWithValue("$day", Format(completed.Day));
            cmd.Parameters.AddWithValue("$systems", string.Join(',', completed.SystemsWithoutData));
            await cmd.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    public async Task<ArchivedDay?> GetArchivedDayAsync(DateOnly day, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT systems_without_data FROM archived_day WHERE day = $day";
        cmd.Parameters.AddWithValue("$day", Format(day));
        return await cmd.ExecuteScalarAsync(ct) is string systems
            ? new ArchivedDay(day, systems.Split(',', StringSplitOptions.RemoveEmptyEntries))
            : null;
    }

    private static void Bind(SqliteCommand cmd, PowerSample s)
    {
        cmd.Parameters.AddWithValue("$start", Format(s.Start));
        cmd.Parameters.AddWithValue("$samples", s.Samples);
        cmd.Parameters.AddWithValue("$pv", (object?)s.PvW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$load", (object?)s.LoadW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$import", (object?)s.GridImportW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$export", (object?)s.GridExportW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$charge", (object?)s.BatteryChargeW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$discharge", (object?)s.BatteryDischargeW ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$soc", (object?)s.Soc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$vehicle", (object?)s.VehicleW ?? DBNull.Value);
    }

    public async Task<IReadOnlyList<PowerSample>> GetRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT {Columns}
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
                Nullable(reader, 8),
                Nullable(reader, 9)));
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

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        await using var migrate = connection.CreateCommand();
        migrate.Transaction = transaction;
        migrate.CommandText = current switch
        {
            // Neue Datei: gleich die aktuelle Fassung.
            0 => $"""
                CREATE TABLE IF NOT EXISTS power_sample (
                    bucket_start        TEXT NOT NULL PRIMARY KEY,
                    samples             INTEGER NOT NULL,
                    pv_w                REAL NULL,
                    load_w              REAL NULL,
                    grid_import_w       REAL NULL,
                    grid_export_w       REAL NULL,
                    battery_charge_w    REAL NULL,
                    battery_discharge_w REAL NULL,
                    soc                 REAL NULL,
                    vehicle_w           REAL NULL
                ) WITHOUT ROWID;
                {CreateArchivedDay}
                PRAGMA user_version = {SchemaVersion};
                """,
            // Version 1 → 2: Wallbox; ältere Abschnitte haben keinen Wert (NULL).
            1 => $"""
                ALTER TABLE power_sample ADD COLUMN vehicle_w REAL NULL;
                {CreateArchivedDay}
                PRAGMA user_version = {SchemaVersion};
                """,
            // Version 2 → 3: Merker für übernommene Archivtage.
            2 => $"""
                {CreateArchivedDay}
                PRAGMA user_version = {SchemaVersion};
                """,
            // Version 3 → 4: falsch berechnete Archivwerte weg (samples = 0), eigene Messungen bleiben.
            3 => $"""
                DELETE FROM power_sample WHERE samples = 0;
                DELETE FROM archived_day;
                PRAGMA user_version = {SchemaVersion};
                """,
            _ => throw new InvalidOperationException($"Unbekannte Schema-Version {current} der PV-Verlaufsdatenbank."),
        };
        await migrate.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) =>
        DateTimeOffset.ParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
