using System.Globalization;
using System.Text.Json;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro.StarMessenger;

/// <param name="Conditions">Derzeit aktive Bedingungen in StarMessenger.</param>
internal sealed record StoredAstroData(
    IReadOnlyList<AstroCapture> Captures,
    IReadOnlyList<AstroStarMessage> Messages,
    IReadOnlyList<AstroMessageCondition> Conditions);

/// <summary>
/// Empfangene Bilder, StarMessages und Bedingungen in einer SQLite-Datei (<see cref="AstroPluginOptions.DatabasePath"/>).
/// Kennungen vergibt StarMessenger; dieselbe noch einmal ersetzt den Eintrag, doppelt gesendet ist also unschädlich.
/// Schema-Version in <c>PRAGMA user_version</c> (aktuell 1), Zeiten als UTC-Text mit fester Länge.
/// </summary>
public sealed class SqliteAstroStore
{
    private const int SchemaVersion = 1;
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    /// <summary>Spalten von <c>frame</c> nach id und image_id, in dieser Reihenfolge geschrieben und gelesen.</summary>
    private static readonly string[] FrameColumns =
    [
        "exposure_start", "exposure_end", "target_name", "target_ra", "target_dec", "filter", "duration", "hfr", "stars",
        "rms_total", "rms_ra", "rms_dec", "mean", "median", "min", "max", "std_dev", "mad", "temperature", "sky_quality",
        "bortle", "focuser_position", "rotator_position", "rotator_mech_position",
    ];

    private readonly string _connectionString;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;
    private long _version;

    public SqliteAstroStore(IOptions<AstroPluginOptions> options, IHostEnvironment environment)
    {
        DatabaseFile = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DatabasePath));
        // Ohne Pooling: Datei wird nach jedem Zugriff freigegeben (ein Bild alle paar Minuten, Leistung egal).
        _connectionString = new SqliteConnectionStringBuilder { DataSource = DatabaseFile, Pooling = false, ForeignKeys = true }.ToString();
    }

    public string DatabaseFile { get; }

    /// <summary>Steigt mit jeder gespeicherten Änderung.</summary>
    internal long Version => Interlocked.Read(ref _version);

    /// <returns><c>true</c> = neu, <c>false</c> = ersetzt.</returns>
    internal async Task<bool?> SaveImageAsync(Guid id, IngestImage i, CancellationToken ct)
    {
        object?[] values =
        [
            Format(i.ExposureStart!.Value), Format(i.ExposureEnd!.Value), Clean(i.TargetName), Clean(i.TargetRa), Clean(i.TargetDec),
            Clean(i.Filter), i.Duration, i.Hfr, i.Stars, i.RmsTotal, i.RmsRa, i.RmsDec, i.Mean, i.Median, i.Min, i.Max,
            i.StdDev, i.Mad, i.Temperature, i.SkyQuality, i.Bortle, i.FocuserPosition, i.RotatorPosition, i.RotatorMechPosition,
        ];
        return await UpsertAsync("frame", "image_id", id, FrameColumns, values, ct);
    }

    /// <returns><c>true</c> = neu, <c>false</c> = ersetzt.</returns>
    internal async Task<bool?> SaveMessageAsync(Guid id, IngestMessage m, CancellationToken ct)
    {
        string[] columns = ["sent_at", "image_id", "trigger_kind", "title", "detail", "channels", "success", "conditions"];
        object?[] values =
        [
            Format(m.SentAt!.Value), m.ImageId is { } image ? Key(image) : null, m.TriggerKind, m.Title!.Trim(), Clean(m.Detail),
            JsonSerializer.Serialize((m.Channels ?? []).Select(c => c!.Trim().ToLowerInvariant())),
            m.Success ? 1 : 0, JsonSerializer.Serialize((m.Conditions ?? []).Select(c => ToCondition(c!))),
        ];
        return await UpsertAsync("star_message", "message_id", id, columns, values, ct);
    }

    /// <returns><c>false</c>, wenn es das Bild (noch) nicht gibt.</returns>
    internal async Task<bool> SavePreviewAsync(Guid imageId, string mimeType, byte[] data, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR REPLACE INTO frame_preview (frame_id, mime_type, data)
            SELECT id, $mime, $data FROM frame WHERE image_id = $image
            """;
        cmd.Parameters.AddWithValue("$image", Key(imageId));
        cmd.Parameters.AddWithValue("$mime", mimeType);
        cmd.Parameters.AddWithValue("$data", data);
        var saved = await cmd.ExecuteNonQueryAsync(ct) > 0;
        if (saved)
        {
            Interlocked.Increment(ref _version);
        }
        return saved;
    }

    internal async Task ReplaceConditionsAsync(IReadOnlyList<IngestCondition?> conditions, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM active_condition";
            await delete.ExecuteNonQueryAsync(ct);
        }
        foreach (var c in conditions)
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO active_condition (parameter, operator, value, consecutive_count, channel)
                VALUES ($parameter, $operator, $value, $count, $channel)
                """;
            insert.Parameters.AddWithValue("$parameter", c!.Parameter!.Trim());
            insert.Parameters.AddWithValue("$operator", c.Operator);
            insert.Parameters.AddWithValue("$value", c.Value!.Trim());
            insert.Parameters.AddWithValue("$count", c.ConsecutiveCount);
            insert.Parameters.AddWithValue("$channel", (object?)Clean(c.Channel) ?? DBNull.Value);
            await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        Interlocked.Increment(ref _version);
    }

    internal async Task<StoredAstroData> LoadAsync(CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);

        var captures = new List<AstroCapture>();
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = $"SELECT id, {string.Join(", ", FrameColumns)} FROM frame ORDER BY exposure_start, id";
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                // Spalten 4 und 5 (Zielkoordinaten) werden aufgezeichnet, aber noch nicht angezeigt.
                captures.Add(new AstroCapture(Text(r, 3), new AstroFrame(
                    r.GetInt32(0), Parse(r.GetString(1)), Parse(r.GetString(2)), Text(r, 6), Real(r, 7), Real(r, 8), Int(r, 9),
                    Real(r, 10), Real(r, 11), Real(r, 12), Real(r, 13), Real(r, 14), Real(r, 15), Real(r, 16), Real(r, 17),
                    Real(r, 18), Real(r, 19), Real(r, 20), Int(r, 21), Int(r, 22), Real(r, 23), Real(r, 24))));
            }
        }

        var capturesById = captures.ToDictionary(c => c.Frame.Id);
        var messages = new List<AstroStarMessage>();
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT m.sent_at, f.id, m.trigger_kind, m.title, m.detail, m.channels, m.success, m.conditions
                FROM star_message m LEFT JOIN frame f ON f.image_id = m.image_id
                ORDER BY m.sent_at, m.id
                """;
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var frameId = Int(r, 1);
                var capture = frameId is { } id ? capturesById.GetValueOrDefault(id) : null;
                var fulfilled = JsonSerializer.Deserialize<AstroMessageCondition[]>(r.GetString(7)) ?? [];
                messages.Add(new AstroStarMessage(
                    Parse(r.GetString(0)), frameId, r.GetString(2), r.GetString(3), Text(r, 4),
                    JsonSerializer.Deserialize<string[]>(r.GetString(5)) ?? [], r.GetInt32(6) != 0,
                    [.. fulfilled.Select(c => c with { Actual = MeasuredValue(c.Parameter, capture) })]));
            }
        }

        var conditions = new List<AstroMessageCondition>();
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT parameter, operator, value, consecutive_count FROM active_condition";
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                conditions.Add(new AstroMessageCondition(r.GetString(0), r.GetString(1), r.GetString(2), null, r.GetInt32(3)));
            }
        }

        return new StoredAstroData(captures, messages, conditions);
    }

    /// <summary>Lädt die Vorschauen der angegebenen Bilder und löscht alle anderen.</summary>
    /// <param name="maxFrameId">Nur bis zu diesem Bild löschen: Spätere kamen erst nach dem Lesen an.</param>
    internal async Task<IReadOnlyDictionary<int, AstroPreview>> KeepPreviewsAsync(
        IReadOnlySet<int> frameIds, int maxFrameId, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.Parameters.AddWithValue("$keep", JsonSerializer.Serialize(frameIds));
        cmd.Parameters.AddWithValue("$max", maxFrameId);
        cmd.CommandText = """
            DELETE FROM frame_preview WHERE frame_id <= $max AND frame_id NOT IN (SELECT value FROM json_each($keep));
            SELECT frame_id, mime_type, data FROM frame_preview WHERE frame_id <= $max;
            """;
        var previews = new Dictionary<int, AstroPreview>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            previews[r.GetInt32(0)] = new AstroPreview(r.GetString(1), r.GetFieldValue<byte[]>(2));
        }
        return previews;
    }

    private async Task<bool> UpsertAsync(string table, string keyColumn, Guid key, string[] columns, object?[] values, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        // Sofort schreibend sperren, damit „gibt es schon?“ und Speichern zusammengehören.
        await using var transaction = connection.BeginTransaction(deferred: false);

        await using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = $"SELECT EXISTS (SELECT 1 FROM {table} WHERE {keyColumn} = $key)";
        exists.Parameters.AddWithValue("$key", Key(key));
        var known = Convert.ToInt64(await exists.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture) != 0;

        await using var save = connection.CreateCommand();
        save.Transaction = transaction;
        save.CommandText = $"""
            INSERT INTO {table} ({keyColumn}, {string.Join(", ", columns)})
            VALUES ($key, {string.Join(", ", columns.Select((_, i) => $"$p{i}"))})
            ON CONFLICT ({keyColumn}) DO UPDATE SET {string.Join(", ", columns.Select(c => $"{c} = excluded.{c}"))}
            """;
        save.Parameters.AddWithValue("$key", Key(key));
        for (var i = 0; i < values.Length; i++)
        {
            save.Parameters.AddWithValue($"$p{i}", values[i] ?? DBNull.Value);
        }
        await save.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        Interlocked.Increment(ref _version);
        return !known;
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        if (!Volatile.Read(ref _initialized))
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
                    Volatile.Write(ref _initialized, true);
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
        if (current == SchemaVersion)
        {
            return;
        }
        if (current != 0)
        {
            throw new InvalidOperationException(
                $"Astro-Datenbank hat Schema-Version {current}, unterstützt wird bis {SchemaVersion}. Neuere Programmversion verwenden.");
        }

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        await using var create = connection.CreateCommand();
        create.Transaction = transaction;
        // AUTOINCREMENT: Nummern werden nie wiederverwendet, siehe KeepPreviewsAsync.
        create.CommandText = $"""
            CREATE TABLE frame (
                id                    INTEGER PRIMARY KEY AUTOINCREMENT,
                image_id              TEXT NOT NULL UNIQUE,
                exposure_start        TEXT NOT NULL,
                exposure_end          TEXT NOT NULL,
                target_name           TEXT NULL,
                target_ra             TEXT NULL,
                target_dec            TEXT NULL,
                filter                TEXT NULL,
                duration              REAL NULL,
                hfr                   REAL NULL,
                stars                 INTEGER NULL,
                rms_total             REAL NULL,
                rms_ra                REAL NULL,
                rms_dec               REAL NULL,
                mean                  REAL NULL,
                median                REAL NULL,
                min                   REAL NULL,
                max                   REAL NULL,
                std_dev               REAL NULL,
                mad                   REAL NULL,
                temperature           REAL NULL,
                sky_quality           REAL NULL,
                bortle                INTEGER NULL,
                focuser_position      INTEGER NULL,
                rotator_position      REAL NULL,
                rotator_mech_position REAL NULL
            );
            CREATE TABLE frame_preview (
                frame_id  INTEGER PRIMARY KEY REFERENCES frame (id) ON DELETE CASCADE,
                mime_type TEXT NOT NULL,
                data      BLOB NOT NULL
            );
            -- image_id ohne Fremdschlüssel: Eine StarMessage darf vor ihrem Bild ankommen.
            CREATE TABLE star_message (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                message_id   TEXT NOT NULL UNIQUE,
                sent_at      TEXT NOT NULL,
                image_id     TEXT NULL,
                trigger_kind TEXT NOT NULL,
                title        TEXT NOT NULL,
                detail       TEXT NULL,
                channels     TEXT NOT NULL,
                success      INTEGER NOT NULL,
                conditions   TEXT NOT NULL
            );
            CREATE TABLE active_condition (
                parameter         TEXT NOT NULL,
                operator          TEXT NOT NULL,
                value             TEXT NOT NULL,
                consecutive_count INTEGER NOT NULL,
                channel           TEXT NULL
            );
            PRAGMA user_version = {SchemaVersion};
            """;
        await create.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static AstroMessageCondition ToCondition(IngestCondition c) =>
        new(c.Parameter!.Trim(), c.Operator!, c.Value!.Trim(), null, c.ConsecutiveCount);

    /// <summary>
    /// Messwert zum Parameter einer Bedingung (Name aus den StarMessenger-Einstellungen). Gespeichert ist er nur beim Bild.
    /// </summary>
    private static string? MeasuredValue(string parameter, AstroCapture? capture)
    {
        if (capture is null)
        {
            return null;
        }
        var f = capture.Frame;
        double? number = parameter switch
        {
            "Duration" => f.Duration,
            "HFR" => f.Hfr,
            "Stars" => f.Stars,
            "RMSTotal" => f.RmsTotal,
            "RMSRa" => f.RmsRa,
            "RMSDec" => f.RmsDec,
            "Mean" => f.Mean,
            "Median" => f.Median,
            "Min" => f.Min,
            "Max" => f.Max,
            "StDev" => f.StdDev,
            "MAD" => f.Mad,
            "Temperature" => f.Temperature,
            "SkyQuality" => f.SkyQuality,
            "Bortle" => f.Bortle,
            "FocuserPosition" => f.FocuserPosition,
            "RotatorPosition" => f.RotatorPosition,
            "RotatorMechanicalPosition" => f.RotatorMechPosition,
            _ => null,
        };
        return parameter switch
        {
            "Filter" => f.Filter,
            "Target" => capture.Target,
            _ => number?.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static string Key(Guid id) => id.ToString("D");

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string? Text(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static double? Real(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDouble(i);

    private static int? Int(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) =>
        DateTimeOffset.ParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
