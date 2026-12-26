using System.Text.Json;
using Deneb.Plugins.Pv.Wattpilot;
using static Deneb.Plugins.Pv.Tests.WattpilotAuthTests;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>Protokoll ohne Netzwerk: Begrüßung, Anmeldung, Status in Teilen und Änderungen.</summary>
public class WattpilotSessionTests
{
    private static string Hello(string deviceType = "wattpilot") =>
        $$"""{"type":"hello","serial":"{{Serial}}","devicetype":"{{deviceType}}","version":"42.7","protocol":2,"secured":true}""";

    private static string AuthRequired(string? hash = null) =>
        hash is null
            ? $$"""{"type":"authRequired","token1":"{{Token1}}","token2":"{{Token2}}"}"""
            : $$"""{"type":"authRequired","token1":"{{Token1}}","token2":"{{Token2}}","hash":"{{hash}}"}""";

    private static WattpilotSession Session(WattpilotHashAlgorithm? forced = null) => new(Password, forced, () => Token3);

    private static JsonElement Reply(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Answers_the_challenge_with_pbkdf2_by_default()
    {
        var session = Session();

        Assert.Null(session.Handle(Hello()));
        var reply = Reply(session.Handle(AuthRequired())!);

        Assert.Equal("auth", reply.GetProperty("type").GetString());
        Assert.Equal(Token3, reply.GetProperty("token3").GetString());
        Assert.Equal("e749b0c40c1f62317ccafefffcf764a07af698f7469794fc666407be1a9d1a0e", reply.GetProperty("hash").GetString());
        Assert.Equal((WattpilotHashAlgorithm.Pbkdf2, "wattpilot", "42.7"), (session.Algorithm, session.DeviceType, session.Firmware));
        Assert.False(session.Authenticated);
    }

    [Theory]
    [InlineData("wattpilot_flex", null)]
    [InlineData("wattpilot", "bcrypt")]
    public void Flex_or_announced_bcrypt_uses_bcrypt(string deviceType, string? announced)
    {
        var session = Session();
        session.Handle(Hello(deviceType));

        var reply = Reply(session.Handle(AuthRequired(announced))!);

        Assert.Equal("91a09b2d979835e571a1cdc031a555171fc50b8151dc52eb6741672327b57eff", reply.GetProperty("hash").GetString());
    }

    [Fact]
    public void A_forced_algorithm_overrides_the_guess()
    {
        var session = Session(WattpilotHashAlgorithm.Bcrypt);
        session.Handle(Hello());
        session.Handle(AuthRequired());

        Assert.Equal(WattpilotHashAlgorithm.Bcrypt, session.Algorithm);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("pbkdf2", true)]
    public void Rejected_login_reports_algorithm_and_whether_it_was_announced(string? announced, bool expected)
    {
        var session = Session();
        session.Handle(Hello());
        session.Handle(AuthRequired(announced));

        var ex = Assert.Throws<WattpilotAuthException>(() => session.Handle("""{"type":"authError","message":"Wrong password"}"""));

        Assert.Equal((WattpilotHashAlgorithm.Pbkdf2, expected), (ex.Algorithm, ex.Announced));
        Assert.Contains("Passwort", ex.Message);
        Assert.DoesNotContain(Password, ex.Message);
    }

    [Fact]
    public void Collects_partial_full_status_and_deltas()
    {
        var session = Session();
        session.Handle(Hello());
        session.Handle(AuthRequired());
        session.Handle("""{"type":"authSuccess","token3":"x","hash":"y"}""");

        session.Handle("""{"type":"fullStatus","partial":true,"status":{"car":1,"lmo":3}}""");
        Assert.False(session.HasStatus);

        session.Handle("""{"type":"fullStatus","partial":false,"status":{"wh":0,"eto":412300,"nrg":[230,231,229,0,0,0,0,0,0,0,0,0,0,0,0,0]}}""");
        Assert.True(session.Authenticated && session.HasStatus);
        Assert.Equal((1, 0.0, 412300.0, 3), (session.Status().CarState, session.Status().PowerW, session.Status().TotalWh, session.Status().LogicMode));

        session.Handle("""{"type":"deltaStatus","status":{"car":2,"alw":true,"acu":16,"wh":1250.5,"nrg":[230,231,229,0,16.1,15.9,16,3700,3660,3680,0,11040,1,1,1,0]}}""");
        var status = session.Status();

        Assert.Equal(2, status.CarState);
        Assert.Equal(11040, status.PowerW);
        Assert.Equal([16.1, 15.9, 16.0], status.PhaseCurrentsA);
        Assert.Equal((1250.5, 412300.0, 3, 16, true, (int?)null), (status.SessionWh, status.TotalWh, status.LogicMode, status.AllowedCurrentA, status.ChargingAllowed, status.ErrorCode));
    }

    [Fact]
    public void Devices_without_login_count_as_authenticated_once_status_arrives()
    {
        var session = Session();
        session.Handle("""{"type":"hello","devicetype":"wattpilot","version":"40.7"}""");
        session.Handle("""{"type":"fullStatus","partial":false,"status":{"car":1}}""");

        Assert.True(session.Authenticated && session.HasStatus);
        Assert.Null(session.Algorithm);
    }

    [Fact]
    public void Unexpected_values_become_null_and_unknown_messages_are_ignored()
    {
        var session = Session();
        Assert.Null(session.Handle("""{"type":"clearInverters"}"""));
        Assert.Null(session.Handle("""[1,2,3]"""));
        session.Handle("""{"type":"fullStatus","partial":false,"status":{"car":"2","nrg":[1,2],"wh":"viel","err":null,"alw":1}}""");

        var status = session.Status();

        Assert.Equal(2, status.CarState); // Zahl als Text wird gelesen
        Assert.Equal((null, null, null, null), (status.PowerW, status.SessionWh, status.ErrorCode, status.ChargingAllowed));
        Assert.Equal([null, null, null], status.PhaseCurrentsA);
    }

    [Fact]
    public void Broken_messages_and_login_without_serial_fail_without_details()
    {
        Assert.Throws<WattpilotException>(() => Session().Handle("{kaputt"));
        var ex = Assert.Throws<WattpilotException>(() => Session().Handle(AuthRequired()));

        Assert.Contains("Seriennummer", ex.Message);
    }
}
