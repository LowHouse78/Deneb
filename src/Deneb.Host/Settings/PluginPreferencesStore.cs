using System.Text.Json;

namespace Deneb.Host.Settings;

/// <summary>
/// Anzeige-Einstellungen der Plugin-Oberflächen (z. B. Astro: Grenzlinien, angezeigte Bereiche), je Plugin ein
/// JSON-Objekt, dazu eines für die allgemeinen Einstellungen (<see cref="Plugins.PreferenceEndpoints"/>). Der Host speichert sie nur, er wertet sie nicht aus – Bedeutung und Prüfung der Werte liegen beim
/// Frontend des Plugins. Damit gelten sie auf jedem Gerät (Kiosk, PC, Handy) gleich.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Datei <c>Settings:PreferencesPath</c> (Standard <c>data/preferences.json</c>, relativ zum Content-Root;
/// auf dem Pi <c>/var/lib/deneb/preferences.json</c>), <b>unverschlüsselt</b> – keine Zugangsdaten hineinschreiben,
/// dafür gibt es <see cref="ProtectedSettingsStore"/>.</item>
/// <item>Schreiben atomar (<see cref="AtomicFile"/>). Ist die Datei nicht lesbar, startet der Host ohne gespeicherte
/// Werte und hebt sie beim nächsten Speichern als <c>preferences.json.unreadable</c> auf.</item>
/// </list>
/// </remarks>
public sealed partial class PluginPreferencesStore
{
    private static readonly JsonSerializerOptions FileOptions = new() { WriteIndented = true };

    private readonly Lock _lock = new();
    private readonly ILogger<PluginPreferencesStore> _logger;
    private Dictionary<string, JsonElement> _values;
    private bool _unreadable;

    public PluginPreferencesStore(IConfiguration configuration, IHostEnvironment environment, ILogger<PluginPreferencesStore> logger)
    {
        var path = configuration[$"{ProtectedSettingsStore.SectionName}:PreferencesPath"];
        FilePath = Path.GetFullPath(path is { Length: > 0 } ? path : "data/preferences.json", environment.ContentRootPath);
        _logger = logger;
        _values = Load();
    }

    public string FilePath { get; }

    /// <summary>Gespeicherte Einstellungen des Plugins oder <c>null</c>, wenn es noch keine gibt.</summary>
    public JsonElement? Get(string pluginId)
    {
        lock (_lock)
        {
            return _values.TryGetValue(pluginId, out var value) ? value : null;
        }
    }

    /// <summary>Ersetzt die Einstellungen des Plugins (ganzes Objekt, keine Teiländerung).</summary>
    public void Set(string pluginId, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Einstellungen müssen ein JSON-Objekt sein.", nameof(value));
        }
        lock (_lock)
        {
            var next = new Dictionary<string, JsonElement>(_values, StringComparer.OrdinalIgnoreCase)
            {
                [pluginId] = value.Clone(), // unabhängig vom JsonDocument der Anfrage
            };
            Write(next);
            _values = next;
        }
        LogUpdated(pluginId);
    }

    private Dictionary<string, JsonElement> Load()
    {
        if (!File.Exists(FilePath))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllBytes(FilePath)) ?? [];
            return new(values.Where(p => p.Value.ValueKind == JsonValueKind.Object), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _unreadable = true;
            LogUnreadable(ex, FilePath);
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Write(Dictionary<string, JsonElement> values)
    {
        if (_unreadable && File.Exists(FilePath))
        {
            File.Copy(FilePath, FilePath + ".unreadable", overwrite: true);
            _unreadable = false;
        }
        AtomicFile.Write(FilePath, JsonSerializer.SerializeToUtf8Bytes(values, FileOptions));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Anzeige-Einstellungen von {PluginId} gespeichert")]
    private partial void LogUpdated(string pluginId);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Anzeige-Einstellungen in {Path} sind nicht lesbar. Der Dienst startet mit den Standardwerten; die Datei wird beim nächsten Speichern als .unreadable aufgehoben.")]
    private partial void LogUnreadable(Exception ex, string path);
}
