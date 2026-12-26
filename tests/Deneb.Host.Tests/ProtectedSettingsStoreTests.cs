using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Deneb.Host.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Deneb.Host.Tests;

/// <summary>Verschlüsselter Speicher der Einstellungen und seine Rolle als Konfigurationsquelle.</summary>
public sealed class ProtectedSettingsStoreTests : IDisposable
{
    private const string Secret = "Geheim 123!";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));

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

    private string FilePath => Path.Combine(_dir, "data", "settings.dat");

    private string KeysPath => Path.Combine(_dir, "data", "keys");

    /// <summary>Konfiguration wie im Host: erst die übrigen Quellen, zuletzt die gespeicherten Werte.</summary>
    private (IConfigurationRoot Config, ProtectedSettingsStore Store) Create(
        Dictionary<string, string?>? configured = null, ILogger<ProtectedSettingsStore>? logger = null)
    {
        var provider = new ProtectedSettingsProvider();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configured ?? [])
            .Add(new ProtectedSettingsSource(provider))
            .Build();
        var store = new ProtectedSettingsStore(config, new Environment(_dir), provider, logger ?? NullLogger<ProtectedSettingsStore>.Instance);
        return (config, store);
    }

    /// <summary>Wie <c>deploy/install.sh</c>: selbst signiertes RSA-Zertifikat und Schlüssel in einer PEM-Datei.</summary>
    private string WriteCertificate(string name, bool withKey = true)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Deneb Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, certificate.ExportCertificatePem() + "\n" + (withKey ? rsa.ExportPkcs8PrivateKeyPem() : ""));
        return path;
    }

    private static Dictionary<string, string?> WithCertificate(string path) => new() { ["Settings:KeyCertificatePath"] = path };

    [Fact]
    public void Stores_encrypted_and_reads_back_after_a_restart()
    {
        var (_, store) = Create();
        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = Secret, ["Toyota:Username"] = "max@example.com" });

        var bytes = File.ReadAllBytes(FilePath);
        Assert.DoesNotContain(Secret, Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("max@example.com", Encoding.UTF8.GetString(bytes));
        var keys = Directory.GetFiles(Path.Combine(_dir, "data", "keys"));
        Assert.NotEmpty(keys);
        if (OperatingSystem.IsWindows())
        {
            Assert.All(keys, k => Assert.Contains("DPAPI", File.ReadAllText(k))); // Schlüssel selbst verschlüsselt
        }

        var (config, restarted) = Create();
        Assert.True(restarted.Contains("toyota:password")); // Schlüssel wie in der Konfiguration ohne Groß/klein
        Assert.Equal(Secret, config["Toyota:Password"]);
        Assert.Equal("max@example.com", config["Toyota:Username"]);
    }

    [Fact]
    public void Overrides_the_configuration_and_reports_the_change()
    {
        var (config, store) = Create(new() { ["Toyota:Password"] = "aus-user-secrets" });
        var reloads = 0;
        using var _ = Microsoft.Extensions.Primitives.ChangeToken.OnChange(config.GetReloadToken, () => reloads++);
        Assert.Equal("aus-user-secrets", config["Toyota:Password"]);

        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = Secret });
        Assert.Equal(Secret, config["Toyota:Password"]);
        Assert.Equal(1, reloads);

        // null entfernt den gespeicherten Wert: wieder der aus der Konfiguration.
        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = null });
        Assert.Equal("aus-user-secrets", config["Toyota:Password"]);
        Assert.False(store.Contains("Toyota:Password"));
        Assert.Equal(2, reloads);
    }

    [Fact]
    public void Unreadable_file_starts_empty_and_is_kept_aside_on_the_next_save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "kein gültiger Inhalt");

        var (config, store) = Create();
        Assert.Null(config["Toyota:Password"]);

        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = Secret });
        Assert.Equal("kein gültiger Inhalt", File.ReadAllText(FilePath + ".unreadable"));
        Assert.Equal(Secret, Create().Config["Toyota:Password"]);
    }

    [Fact]
    public void Uses_paths_from_the_configuration()
    {
        var file = Path.Combine(_dir, "elsewhere", "s.dat");
        var (_, store) = Create(new() { ["Settings:Path"] = file, ["Settings:KeysPath"] = Path.Combine(_dir, "k") });
        store.Update(new Dictionary<string, string?> { ["X"] = "1" });

        Assert.Equal(file, store.FilePath);
        Assert.True(File.Exists(file));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(_dir, "k")));
    }

    [Fact]
    public void Protects_the_key_ring_with_the_configured_certificate()
    {
        var certificate = WriteCertificate("deneb-keys.pem");
        var (_, store) = Create(WithCertificate(certificate));
        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = Secret });

        var keys = Directory.GetFiles(KeysPath, "key-*.xml");
        Assert.NotEmpty(keys);
        Assert.All(keys, k =>
        {
            var xml = File.ReadAllText(k);
            Assert.Contains("<encryptedSecret", xml);
            Assert.Contains("<X509Data>", xml); // mit dem Zertifikat, nicht mit DPAPI
            Assert.DoesNotContain("unencrypted", xml);
        });

        Assert.Equal(Secret, Create(WithCertificate(certificate)).Config["Toyota:Password"]);
    }

    [Fact]
    public void Another_certificate_cannot_read_the_stored_values()
    {
        var (_, store) = Create(WithCertificate(WriteCertificate("first.pem")));
        store.Update(new Dictionary<string, string?> { ["Toyota:Password"] = Secret });

        // Kopierter Ordner auf einem anderen Gerät (anderes Zertifikat): startet, aber ohne die Werte.
        var (config, other) = Create(WithCertificate(WriteCertificate("second.pem")));
        Assert.Null(config["Toyota:Password"]);
        Assert.False(other.Contains("Toyota:Password"));
    }

    [Fact]
    public void Does_not_start_without_the_configured_certificate()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Create(WithCertificate(Path.Combine(_dir, "fehlt.pem"))));
        Assert.Contains("Settings:KeyCertificatePath", error.Message);
        Assert.False(Directory.Exists(KeysPath)); // nichts unverschlüsselt angelegt

        var withoutKey = WriteCertificate("ohne-schluessel.pem", withKey: false);
        Assert.Throws<InvalidOperationException>(() => Create(WithCertificate(withoutKey)));
    }

    [Fact]
    public void Reports_keys_created_before_the_certificate()
    {
        // Schlüssel ohne Schutz, wie unter Linux vor der Installation mit Zertifikat.
        DataProtectionProvider.Create(new DirectoryInfo(KeysPath), b => b.SetApplicationName("Deneb"))
            .CreateProtector("Deneb.Settings.v1")
            .Protect([1]);

        var logger = new ListLogger();
        Create(WithCertificate(WriteCertificate("deneb-keys.pem")), logger);
        Assert.Contains(logger.Messages, m => m.StartsWith("1 Schlüssel") && m.Contains("unverschlüsselt"));
    }

    private sealed class ListLogger : ILogger<ProtectedSettingsStore>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private sealed class Environment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";

        public string ApplicationName { get; set; } = "Deneb.Host";

        public string ContentRootPath { get; set; } = root;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
