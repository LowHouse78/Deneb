using System.Text.Json;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>
/// Protokoll einer Verbindung zum Wattpilot, ohne Netzwerk: nimmt die Nachrichten des Geräts entgegen, beantwortet die
/// Anmeldung und sammelt den Status (<c>fullStatus</c> in Teilen, danach <c>deltaStatus</c> mit geänderten Werten).
/// Nur lesend – Befehle (<c>setValue</c>) schickt Deneb nie. Nicht thread-sicher (eine Empfangsschleife).
/// </summary>
/// <param name="password">Passwort der Wallbox.</param>
/// <param name="algorithm">Verfahren erzwingen (zweiter Versuch, nachdem das geratene abgelehnt wurde).</param>
/// <param name="newToken">Erzeugt token3; Tests geben einen festen Wert vor.</param>
public sealed class WattpilotSession(string password, WattpilotHashAlgorithm? algorithm = null, Func<string>? newToken = null)
{
    private readonly Dictionary<string, JsonElement> _status = new(StringComparer.Ordinal);
    private string? _serial;
    private (WattpilotHashAlgorithm Algorithm, bool Announced)? _attempt;

    /// <summary>Gerätetyp aus <c>hello</c>, z. B. "wattpilot" oder "wattpilot_flex".</summary>
    public string? DeviceType { get; private set; }

    /// <summary>Firmware aus <c>hello</c>, z. B. "40.7".</summary>
    public string? Firmware { get; private set; }

    public bool Authenticated { get; private set; }

    /// <summary>Der erste vollständige Status ist da (<c>fullStatus</c> mit <c>partial: false</c> oder ein <c>deltaStatus</c>).</summary>
    public bool HasStatus { get; private set; }

    /// <summary>Verfahren der Anmeldung, sobald <c>authRequired</c> beantwortet ist.</summary>
    public WattpilotHashAlgorithm? Algorithm => _attempt?.Algorithm;

    public WattpilotStatus Status() => WattpilotStatus.From(_status);

    /// <summary>Verarbeitet eine Nachricht des Wattpilot.</summary>
    /// <returns>Die Antwort an das Gerät oder <c>null</c>.</returns>
    /// <exception cref="WattpilotAuthException">Anmeldung abgelehnt.</exception>
    /// <exception cref="WattpilotException">Nachricht nicht lesbar oder Anmeldung ohne Seriennummer.</exception>
    public string? Handle(string message)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(message);
        }
        catch (JsonException ex)
        {
            throw new WattpilotException("Wallbox hat eine unlesbare Nachricht geschickt.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            switch (Text(root, "type"))
            {
                case "hello":
                    _serial = Text(root, "serial");
                    DeviceType = Text(root, "devicetype");
                    Firmware = Text(root, "version");
                    return null;

                case "authRequired":
                    return Authenticate(root);

                case "authSuccess":
                    Authenticated = true;
                    return null;

                case "authError":
                    var (used, announced) = _attempt ?? (WattpilotHashAlgorithm.Pbkdf2, false);
                    throw new WattpilotAuthException(used, announced);

                case "fullStatus":
                    Merge(root);
                    if (!(root.TryGetProperty("partial", out var partial) && partial.ValueKind == JsonValueKind.True))
                    {
                        HasStatus = true;
                    }
                    return null;

                case "deltaStatus":
                    Merge(root);
                    HasStatus = true;
                    return null;

                default:
                    return null;
            }
        }
    }

    private string Authenticate(JsonElement root)
    {
        if (string.IsNullOrEmpty(_serial))
        {
            throw new WattpilotException("Wallbox verlangt eine Anmeldung, hat aber keine Seriennummer genannt.");
        }
        var token1 = Text(root, "token1") ?? throw new WattpilotException("Anmeldung ohne token1.");
        var token2 = Text(root, "token2") ?? throw new WattpilotException("Anmeldung ohne token2.");

        var chosen = WattpilotAuth.Choose(Text(root, "hash"), DeviceType);
        _attempt = algorithm is { } forced ? (forced, chosen.Announced) : chosen;
        var key = WattpilotAuth.DeriveKey(_attempt.Value.Algorithm, password, _serial);
        var token3 = (newToken ?? WattpilotAuth.NewToken)();
        return JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["type"] = "auth",
            ["token3"] = token3,
            ["hash"] = WattpilotAuth.Response(token1, token2, token3, key),
        });
    }

    private void Merge(JsonElement root)
    {
        if (!root.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.Object)
        {
            return;
        }
        if (_attempt is null)
        {
            Authenticated = true; // Gerät ohne Anmeldepflicht schickt den Status gleich nach der Begrüßung
        }
        foreach (var property in status.EnumerateObject())
        {
            _status[property.Name] = property.Value.Clone();
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;
}
