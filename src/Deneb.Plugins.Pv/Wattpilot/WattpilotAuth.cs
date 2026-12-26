using System.Security.Cryptography;
using System.Text;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>Verfahren, mit dem der Wattpilot aus dem Passwort den Schlüssel der Anmeldung ableitet.</summary>
public enum WattpilotHashAlgorithm
{
    /// <summary>Wattpilot Home/Go: PBKDF2-HMAC-SHA512.</summary>
    Pbkdf2,

    /// <summary>Wattpilot Flex: bcrypt.</summary>
    Bcrypt,
}

/// <summary>
/// Anmeldung am Wattpilot (inoffizielle, von der Wattpilot-App genutzte WebSocket-Schnittstelle; nachgebaut wie in den
/// Open-Source-Projekten wattpilot / wattpilot-api / ioBroker). Ablauf: Der Wattpilot schickt <c>hello</c> (Seriennummer)
/// und <c>authRequired</c> (token1, token2); die Antwort <c>auth</c> enthält ein zufälliges token3 und
/// <c>SHA256(token3 + token2 + SHA256(token1 + Schlüssel))</c>, alles als Hex-Text.
/// </summary>
public static class WattpilotAuth
{
    private const string BcryptAlphabet = "./ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>
    /// Verfahren für diese Anmeldung: Angabe des Geräts in <c>authRequired.hash</c>, sonst nach Gerätetyp
    /// (<c>wattpilot_flex</c> = bcrypt), sonst PBKDF2.
    /// </summary>
    /// <returns>Das Verfahren und ob das Gerät es selbst genannt hat (sonst geraten).</returns>
    public static (WattpilotHashAlgorithm Algorithm, bool Announced) Choose(string? announced, string? deviceType)
    {
        if (string.Equals(announced, "bcrypt", StringComparison.OrdinalIgnoreCase))
        {
            return (WattpilotHashAlgorithm.Bcrypt, true);
        }
        if (string.Equals(announced, "pbkdf2", StringComparison.OrdinalIgnoreCase))
        {
            return (WattpilotHashAlgorithm.Pbkdf2, true);
        }
        return string.Equals(deviceType, "wattpilot_flex", StringComparison.OrdinalIgnoreCase)
            ? (WattpilotHashAlgorithm.Bcrypt, false)
            : (WattpilotHashAlgorithm.Pbkdf2, false);
    }

    /// <summary>Schlüssel aus Passwort und Seriennummer (Salz).</summary>
    public static string DeriveKey(WattpilotHashAlgorithm algorithm, string password, string serial) => algorithm switch
    {
        WattpilotHashAlgorithm.Pbkdf2 => Pbkdf2Key(password, serial),
        WattpilotHashAlgorithm.Bcrypt => BcryptKey(password, serial),
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null),
    };

    /// <summary>Die ersten 32 Zeichen von Base64(PBKDF2-HMAC-SHA512(Passwort, Seriennummer, 100 000 Runden, 256 Byte)).</summary>
    public static string Pbkdf2Key(string password, string serial)
    {
        var raw = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(serial), 100_000, HashAlgorithmName.SHA512, 256);
        return Convert.ToBase64String(raw)[..32];
    }

    /// <summary>
    /// bcrypt (Kosten 8) über den SHA256-Hex-Text des Passworts. Salz: die Ziffern der Seriennummer als Bytewerte
    /// (nicht als Zeichen), vorne mit Nullen auf 16 Byte aufgefüllt, im bcrypt-Base64. Schlüssel = Ergebnis ohne das Salz.
    /// </summary>
    public static string BcryptKey(string password, string serial)
    {
        var salt = "$2a$08$" + BcryptBase64(SerialBytes(serial));
        var hash = BCrypt.Net.BCrypt.HashPassword(Sha256Hex(password), salt);
        return hash[salt.Length..].TrimEnd();
    }

    /// <summary>Antwort auf <c>authRequired</c>.</summary>
    public static string Response(string token1, string token2, string token3, string key) =>
        Sha256Hex(token3 + token2 + Sha256Hex(token1 + key));

    /// <summary>Zufälliges token3: 32 Zeichen aus Kleinbuchstaben und Ziffern.</summary>
    public static string NewToken() =>
        RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 32);

    internal static byte[] SerialBytes(string serial)
    {
        if (serial.Length is 0 or > 16 || !serial.All(char.IsAsciiDigit))
        {
            throw new WattpilotException("Seriennummer des Wattpilot hat ein unerwartetes Format.");
        }
        var bytes = new byte[16];
        for (var i = 0; i < serial.Length; i++)
        {
            bytes[16 - serial.Length + i] = (byte)(serial[i] - '0');
        }
        return bytes;
    }

    /// <summary>Base64 mit dem bcrypt-Alphabet, ohne Auffüllung (16 Byte → 22 Zeichen).</summary>
    internal static string BcryptBase64(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 4 + 2) / 3);
        var i = 0;
        while (i < data.Length)
        {
            var c1 = data[i++];
            sb.Append(BcryptAlphabet[c1 >> 2]);
            var rest = (c1 & 0x03) << 4;
            if (i >= data.Length)
            {
                sb.Append(BcryptAlphabet[rest]);
                break;
            }
            var c2 = data[i++];
            sb.Append(BcryptAlphabet[rest | (c2 >> 4)]);
            rest = (c2 & 0x0f) << 2;
            if (i >= data.Length)
            {
                sb.Append(BcryptAlphabet[rest]);
                break;
            }
            var c3 = data[i++];
            sb.Append(BcryptAlphabet[rest | (c3 >> 6)]);
            sb.Append(BcryptAlphabet[c3 & 0x3f]);
        }
        return sb.ToString();
    }

    private static string Sha256Hex(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}

/// <summary>Fehler im Austausch mit dem Wattpilot. Meldungen enthalten nie Passwort, Schlüssel oder Seriennummer.</summary>
public class WattpilotException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Der Wattpilot hat die Anmeldung abgelehnt (falsches Passwort oder falsches Verfahren).</summary>
public sealed class WattpilotAuthException(WattpilotHashAlgorithm algorithm, bool announced)
    : WattpilotException("Anmeldung an der Wallbox abgelehnt – Passwort prüfen.")
{
    public WattpilotHashAlgorithm Algorithm { get; } = algorithm;

    /// <summary>Das Gerät hat das Verfahren selbst genannt; ein Versuch mit dem anderen ist dann zwecklos.</summary>
    public bool Announced { get; } = announced;
}
