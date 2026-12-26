namespace Deneb.Host.Settings;

/// <summary>
/// Konfigurationsquelle für die in den Einstellungen gespeicherten Werte (<see cref="ProtectedSettingsStore"/>).
/// Wird in <c>Program.cs</c> als letzte Quelle angehängt und überschreibt damit appsettings, user-secrets und
/// Umgebungsvariablen. Nach jeder Änderung meldet sie einen Reload, sodass <c>IOptionsMonitor&lt;T&gt;</c> die neuen
/// Werte ohne Neustart liefert.
/// </summary>
public sealed class ProtectedSettingsProvider : ConfigurationProvider
{
    internal void Replace(IReadOnlyDictionary<string, string> values)
    {
        Data = values.ToDictionary(p => p.Key, p => (string?)p.Value, StringComparer.OrdinalIgnoreCase);
        OnReload();
    }
}

internal sealed class ProtectedSettingsSource(ProtectedSettingsProvider provider) : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => provider;
}

public static class ProtectedSettingsExtensions
{
    /// <summary>
    /// Hängt die gespeicherten Einstellungen als letzte Konfigurationsquelle an. Gelesen wird die Datei erst mit
    /// <see cref="LoadProtectedSettings"/>, weil Pfade und Schlüssel aus der fertigen Konfiguration kommen.
    /// </summary>
    public static WebApplicationBuilder AddProtectedSettings(this WebApplicationBuilder builder)
    {
        var provider = new ProtectedSettingsProvider();
        ((IConfigurationBuilder)builder.Configuration).Add(new ProtectedSettingsSource(provider));
        builder.Services.AddSingleton(provider);
        builder.Services.AddSingleton<ProtectedSettingsStore>();
        return builder;
    }

    /// <summary>
    /// Liest die gespeicherten Einstellungen. Direkt nach <c>Build()</c> aufrufen, bevor Plugins oder Optionen
    /// erzeugt werden – sonst sehen diese beim Start noch die Werte ohne die gespeicherten.
    /// </summary>
    public static WebApplication LoadProtectedSettings(this WebApplication app)
    {
        app.Services.GetRequiredService<ProtectedSettingsStore>();
        return app;
    }
}
