namespace Deneb.Plugins.Abstractions;

/// <summary>Art eines Zugangsdaten-Felds; bestimmt, was der Host davon je wieder ausliefert.</summary>
public enum CredentialKind
{
    /// <summary>Geheimnis (Passwort, API-Schlüssel): wird nie ausgeliefert, nur „gesetzt“ oder „fehlt“.</summary>
    Secret,

    /// <summary>Kennung (Benutzername, E-Mail): wird nur gekürzt ausgeliefert („ma•••@example.com“).</summary>
    Identifier,

    /// <summary>Adresse im Heimnetz (http/https): wird im Klartext ausgeliefert und beim Speichern geprüft.</summary>
    Address,

    /// <summary>
    /// Schlüssel, den der Host selbst erzeugt, damit sich ein anderes Programm bei Deneb ausweisen kann. Wird beim
    /// Erzeugen genau einmal ausgeliefert, danach wie <see cref="Secret"/> nur „gesetzt“ oder „fehlt“.
    /// </summary>
    Generated,

    /// <summary>
    /// Adresse, die selbst das Geheimnis ist (geheime iCal-Adresse): beim Speichern als https- oder webcal-Adresse
    /// geprüft, sonst wie <see cref="Secret"/> nie ausgeliefert.
    /// </summary>
    SecretAddress,

    /// <summary>Nicht geheime Angabe zu einem Zugang, z. B. ein Anzeigename: wird im Klartext ausgeliefert.</summary>
    Text,
}

/// <summary>Ein Feld der Zugangsdaten eines Plugins.</summary>
/// <param name="Key">
/// Konfigurationsschlüssel, unter dem das Plugin den Wert liest, z. B. <c>Toyota:Password</c>. Gespeicherte Werte
/// überschreiben appsettings, user-secrets und Umgebungsvariablen; das Plugin bekommt sie über
/// <c>IOptionsMonitor&lt;T&gt;</c> ohne Neustart.
/// </param>
/// <param name="Label">Bezeichnung in den Einstellungen („Passwort“).</param>
/// <param name="Kind">Art des Werts.</param>
/// <param name="Hint">Erklärung unter dem Eingabefeld.</param>
/// <param name="Required">Ohne den Wert kann das Plugin nicht abrufen („fehlt“ wird hervorgehoben).</param>
/// <param name="Group">
/// Überschrift für zusammengehörige Felder („Kalender 1“), die in <see cref="IPluginCredentials.CredentialFields"/>
/// aufeinander folgen. Die gespeicherten Werte einer Gruppe lassen sich zusammen entfernen.
/// </param>
public sealed record CredentialField(
    string Key, string Label, CredentialKind Kind, string? Hint = null, bool Required = true, string? Group = null);

/// <summary>
/// Optional für Plugins: Zugangsdaten, die in den Einstellungen erfasst werden (<c>/api/plugins/{id}/credentials</c>).
/// Der Host speichert sie verschlüsselt und stößt nach dem Speichern einen Refresh an.
/// </summary>
public interface IPluginCredentials
{
    /// <summary>Wird bei jeder Anfrage gelesen; darf sich mit den gespeicherten Werten ändern (z. B. ein weiterer freier Platz).</summary>
    IReadOnlyList<CredentialField> CredentialFields { get; }
}
