using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Deneb.Host.Settings;

/// <summary>
/// In den Einstellungen erfasste Werte (bisher Zugangsdaten), verschlüsselt in einer Datei.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Datei <c>Settings:Path</c> (Standard <c>data/settings.dat</c>), Schlüsselbund <c>Settings:KeysPath</c>
/// (Standard <c>data/keys</c>), beide relativ zum Content-Root. Auf dem Pi: <c>/var/lib/deneb/…</c>.</item>
/// <item>Verschlüsselt wird die ganze Datei mit ASP.NET Core Data Protection (AES-256-CBC + HMACSHA256).
/// Schlüsselordner 700, Datei 600 – lesbar nur für das Konto, unter dem der Dienst läuft.</item>
/// <item>Den Schlüsselbund selbst verschlüsselt <c>Settings:KeyCertificatePath</c> (PEM mit Zertifikat und privatem
/// RSA-Schlüssel; auf dem Pi von systemd-creds entschlüsselt, siehe <c>deploy/</c>). Ohne Zertifikat: unter Windows
/// DPAPI, unter Linux nur die Dateirechte. Ist ein Pfad angegeben, die Datei aber nicht lesbar, startet der Host nicht –
/// er legt nie unbemerkt unverschlüsselte Schlüssel an.</item>
/// <item>Ist die Datei nicht lesbar (Schlüssel verloren, Datei beschädigt), startet der Host ohne gespeicherte Werte;
/// beim nächsten Speichern wird die alte Datei als <c>settings.dat.unreadable</c> aufgehoben.</item>
/// <item>Werte werden nie protokolliert, nur die Schlüssel der geänderten Felder.</item>
/// </list>
/// </remarks>
public sealed partial class ProtectedSettingsStore
{
    public const string SectionName = "Settings";

    private const string Purpose = "Deneb.Settings.v1";
    private const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode PrivateDirectory = PrivateFile | UnixFileMode.UserExecute;

    private readonly Lock _lock = new();
    private readonly ProtectedSettingsProvider _provider;
    private readonly IDataProtector _protector;
    private readonly ILogger<ProtectedSettingsStore> _logger;
    private Dictionary<string, string> _values;
    private bool _unreadable;

    public ProtectedSettingsStore(
        IConfiguration configuration,
        IHostEnvironment environment,
        ProtectedSettingsProvider provider,
        ILogger<ProtectedSettingsStore> logger)
    {
        var section = configuration.GetSection(SectionName);
        FilePath = Path.GetFullPath(section["Path"] is { Length: > 0 } path ? path : "data/settings.dat", environment.ContentRootPath);
        KeysPath = Path.GetFullPath(section["KeysPath"] is { Length: > 0 } keys ? keys : "data/keys", environment.ContentRootPath);
        _provider = provider;
        _logger = logger;
        var certificate = section["KeyCertificatePath"] is { Length: > 0 } certificatePath
            ? LoadCertificate(Path.GetFullPath(certificatePath, environment.ContentRootPath))
            : null;

        CreatePrivateDirectory(KeysPath);
        _protector = DataProtectionProvider
            .Create(new DirectoryInfo(KeysPath), b =>
            {
                b.SetApplicationName("Deneb");
                // Bei eigenem Schlüsselordner verschlüsselt Data Protection die Schlüssel nicht von selbst.
                if (certificate is not null)
                {
                    b.ProtectKeysWithCertificate(certificate); // registriert es auch zum Entschlüsseln
                }
                else if (OperatingSystem.IsWindows())
                {
                    b.ProtectKeysWithDpapi();
                }
            })
            .CreateProtector(Purpose);
        ReportUnprotectedKeys(protectedKeys: certificate is not null || OperatingSystem.IsWindows());

        _values = Load();
        _provider.Replace(_values);
    }

    public string FilePath { get; }

    public string KeysPath { get; }

    /// <summary>Der Wert ist hier gespeichert (und überschreibt damit die übrige Konfiguration).</summary>
    public bool Contains(string key)
    {
        lock (_lock)
        {
            return _values.ContainsKey(key);
        }
    }

    /// <summary>Speichert Änderungen: Wert = setzen, <c>null</c> = gespeicherten Wert entfernen.</summary>
    public void Update(IReadOnlyDictionary<string, string?> changes)
    {
        lock (_lock)
        {
            var next = new Dictionary<string, string>(_values, StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in changes)
            {
                if (value is null)
                {
                    next.Remove(key);
                }
                else
                {
                    next[key] = value;
                }
            }
            Write(next);
            _values = next;
            _provider.Replace(next);
        }
        LogUpdated(string.Join(", ", changes.Keys));
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(FilePath))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
        try
        {
            var json = _protector.Unprotect(File.ReadAllBytes(FilePath));
            var values = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
            return new(values, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            _unreadable = true;
            LogUnreadable(ex, FilePath);
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Write(Dictionary<string, string> values)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        if (_unreadable && File.Exists(FilePath))
        {
            File.Copy(FilePath, FilePath + ".unreadable", overwrite: true);
            _unreadable = false;
        }

        // Gleich beim Anlegen nur für den Eigentümer lesbar, nie kurzzeitig offen.
        AtomicFile.Write(FilePath, _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(values)), PrivateFile);
    }

    private static X509Certificate2 LoadCertificate(string path)
    {
        const string Hint = "Settings:KeyCertificatePath";
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"{Hint}: {path} nicht gefunden. Ohne Zertifikat läge der Schlüsselbund unverschlüsselt – der Dienst startet nicht (siehe deploy/README.md).");
        }
        X509Certificate2 certificate;
        try
        {
            certificate = X509Certificate2.CreateFromPemFile(path); // Zertifikat und Schlüssel in derselben Datei
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException($"{Hint}: {path} enthält kein Zertifikat mit privatem Schlüssel (PEM, unverschlüsselt).", ex);
        }
        using var rsa = certificate.GetRSAPrivateKey();
        if (rsa is null)
        {
            throw new InvalidOperationException($"{Hint}: {path} muss einen RSA-Schlüssel enthalten (XML-Verschlüsselung kennt nur RSA).");
        }
        return certificate;
    }

    /// <summary>Schlüssel ohne Verschlüsselung melden: vor dem Zertifikat angelegt (bleiben bis zu 90 Tage in Gebrauch)
    /// oder unter Linux ohne Zertifikat.</summary>
    private void ReportUnprotectedKeys(bool protectedKeys)
    {
        if (!protectedKeys)
        {
            LogKeysUnprotected(KeysPath);
            return;
        }
        var plain = Directory.EnumerateFiles(KeysPath, "key-*.xml").Count(f => !File.ReadAllText(f).Contains("<encryptedSecret"));
        if (plain > 0)
        {
            LogOldKeysUnprotected(plain, KeysPath);
        }
    }

    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
            return;
        }
        Directory.CreateDirectory(path, PrivateDirectory);
        File.SetUnixFileMode(path, PrivateDirectory);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Gespeicherte Einstellungen geändert: {Keys}")]
    private partial void LogUpdated(string keys);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Schlüsselbund in {Path} ist nur durch die Dateirechte geschützt (kein Settings:KeyCertificatePath). Auf dem Pi die Installation aus deploy/ verwenden.")]
    private partial void LogKeysUnprotected(string path);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "{Count} Schlüssel in {Path} liegen unverschlüsselt (vor dem Zertifikat angelegt). Dienst stoppen, Ordner und settings.dat löschen und die Zugangsdaten neu eingeben.")]
    private partial void LogOldKeysUnprotected(int count, string path);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Gespeicherte Einstellungen in {Path} sind nicht lesbar (Schlüssel verloren oder Datei beschädigt). Der Dienst startet ohne sie; bitte in den Einstellungen neu eingeben.")]
    private partial void LogUnreadable(Exception ex, string path);
}
