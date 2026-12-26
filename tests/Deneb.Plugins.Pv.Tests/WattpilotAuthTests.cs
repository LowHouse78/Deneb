using Deneb.Plugins.Pv.Wattpilot;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>
/// Anmeldung am Wattpilot. Die erwarteten Werte stammen aus einer unabhängigen Python-Nachrechnung (hashlib, bcrypt)
/// des Verfahrens aus den Open-Source-Projekten; Passwort und Seriennummer sind erfunden.
/// </summary>
public class WattpilotAuthTests
{
    internal const string Password = "geheim-Test-123";
    internal const string Serial = "12345678";
    internal const string Token1 = "tokenEins1234567";
    internal const string Token2 = "tokenZwei7654321";
    internal const string Token3 = "abcdefghijklmnopqrstuvwxyz012345";

    /// <summary>Base64(PBKDF2-HMAC-SHA512(Passwort, Seriennummer, 100 000, 256 Byte))[:32].</summary>
    internal const string Pbkdf2Key = "xh85oN/dOBkQoRZzj4Wlog2qPyiID3oo";

    /// <summary>bcrypt($2a$08$, Salz aus den Ziffern der Seriennummer) über SHA256-Hex des Passworts, ohne Salz.</summary>
    internal const string BcryptKey = "7hBeCuz0XGR33ES2depiJxBZKf1LC0y";

    [Fact]
    public void Pbkdf2_key_matches_the_reference()
    {
        Assert.Equal(Pbkdf2Key, WattpilotAuth.Pbkdf2Key(Password, Serial));
    }

    [Fact]
    public void Bcrypt_key_matches_the_reference()
    {
        Assert.Equal(BcryptKey, WattpilotAuth.BcryptKey(Password, Serial));
    }

    [Fact]
    public void Bcrypt_salt_uses_digit_values_padded_to_16_bytes()
    {
        Assert.Equal(".........../.eKC/OWFA.", WattpilotAuth.BcryptBase64(WattpilotAuth.SerialBytes(Serial)));
        Assert.Equal("......................", WattpilotAuth.BcryptBase64(new byte[16]));
    }

    [Theory]
    [InlineData(WattpilotHashAlgorithm.Pbkdf2, "e749b0c40c1f62317ccafefffcf764a07af698f7469794fc666407be1a9d1a0e")]
    [InlineData(WattpilotHashAlgorithm.Bcrypt, "91a09b2d979835e571a1cdc031a555171fc50b8151dc52eb6741672327b57eff")]
    public void Response_hashes_tokens_and_key(WattpilotHashAlgorithm algorithm, string expected)
    {
        var key = WattpilotAuth.DeriveKey(algorithm, Password, Serial);

        Assert.Equal(expected, WattpilotAuth.Response(Token1, Token2, Token3, key));
    }

    [Theory]
    [InlineData("bcrypt", "wattpilot", WattpilotHashAlgorithm.Bcrypt, true)]
    [InlineData("pbkdf2", "wattpilot_flex", WattpilotHashAlgorithm.Pbkdf2, true)]
    [InlineData(null, "wattpilot_flex", WattpilotHashAlgorithm.Bcrypt, false)]
    [InlineData(null, "wattpilot", WattpilotHashAlgorithm.Pbkdf2, false)]
    [InlineData(null, null, WattpilotHashAlgorithm.Pbkdf2, false)]
    public void Announced_algorithm_wins_then_device_type(string? announced, string? deviceType, WattpilotHashAlgorithm expected, bool fromDevice)
    {
        Assert.Equal((expected, fromDevice), WattpilotAuth.Choose(announced, deviceType));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12AB")]
    [InlineData("12345678901234567")]
    public void Unexpected_serials_are_rejected_without_echoing_them(string serial)
    {
        var ex = Assert.Throws<WattpilotException>(() => WattpilotAuth.SerialBytes(serial));

        Assert.DoesNotContain(serial.Length > 0 ? serial : "§", ex.Message);
    }

    [Fact]
    public void Tokens_are_random_lowercase_alphanumerics()
    {
        var a = WattpilotAuth.NewToken();

        Assert.Matches("^[a-z0-9]{32}$", a);
        Assert.NotEqual(a, WattpilotAuth.NewToken());
    }
}
