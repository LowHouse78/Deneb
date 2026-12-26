using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Deneb.Plugins.Pv.Wattpilot;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using static Deneb.Plugins.Pv.Tests.WattpilotAuthTests;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>
/// Verbindung im Hintergrund gegen einen simulierten Wattpilot (WebSocket-Server im Speicher). Der prüft die Anmeldung
/// mit den Referenzschlüsseln aus der Python-Nachrechnung, nicht mit dem Code unter Test.
/// </summary>
public sealed class WattpilotConnectionTests : IAsyncLifetime
{
    private static readonly WattpilotOptions Configured = new()
    {
        Address = new Uri("http://192.0.2.30"),
        Password = Password,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        ReconnectDelay = TimeSpan.FromMilliseconds(100),
        AuthRetryDelay = TimeSpan.FromMinutes(10),
    };

    private readonly SimulatedWattpilot _device = new();
    private readonly NotifyingOptionsMonitor<WattpilotOptions> _options = new(Configured);
    private WattpilotConnection? _connection;

    public Task InitializeAsync() => _device.StartAsync();

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.StopAsync(CancellationToken.None);
            _connection.Dispose();
        }
        await _device.DisposeAsync();
    }

    private async Task<WattpilotConnection> Start()
    {
        _connection = new WattpilotConnection(_options, _device.Connect, TimeProvider.System, NullLogger<WattpilotConnection>.Instance);
        await _connection.StartAsync(CancellationToken.None);
        return _connection;
    }

    private static async Task Until(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Gewartet auf: {what}");
            }
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task Connects_logs_in_and_follows_status_changes()
    {
        var connection = await Start();

        await Until(() => connection.Current.IsCurrent, "verbunden");
        var state = connection.Current;
        Assert.Equal((WattpilotLink.Connected, "wattpilot", "42.7", (string?)null), (state.Link, state.DeviceType, state.Firmware, state.LastError));
        Assert.Equal((1, 0.0), (state.Status!.CarState, state.Status.PowerW));
        Assert.Equal("/ws", _device.LastPath);

        await _device.Push("""{"type":"deltaStatus","status":{"car":2,"nrg":[230,231,229,0,16,16,16,3680,3680,3680,0,11040,1,1,1,0]}}""");
        await Until(() => connection.Current.Status?.PowerW == 11040, "Ladeleistung");

        Assert.Equal(2, connection.Current.Status!.CarState);
        Assert.Equal(1, _device.LoginAttempts);
    }

    [Fact]
    public async Task Flex_logs_in_with_bcrypt()
    {
        _device.DeviceType = "wattpilot_flex";
        _device.AcceptedKey = BcryptKey;

        var connection = await Start();

        await Until(() => connection.Current.IsCurrent, "verbunden");
        Assert.Equal(1, _device.LoginAttempts);
    }

    [Fact]
    public async Task Rejected_guess_is_retried_once_with_the_other_algorithm()
    {
        _device.AcceptedKey = BcryptKey; // Gerät nennt das Verfahren nicht und ist kein Flex: PBKDF2 wird geraten

        var connection = await Start();

        await Until(() => connection.Current.IsCurrent, "verbunden");
        Assert.Equal(2, _device.LoginAttempts);
    }

    [Fact]
    public async Task Wrong_password_waits_before_trying_again()
    {
        _device.AcceptedKey = "falsch";

        var connection = await Start();

        await Until(() => _device.LoginAttempts == 2 && connection.Current.Link == WattpilotLink.Disconnected, "zwei Versuche");
        await Task.Delay(300);
        Assert.Equal(2, _device.LoginAttempts); // danach Pause (AuthRetryDelay)
        Assert.Contains("Passwort prüfen", connection.Current.LastError);
        Assert.Null(connection.Current.Status);
    }

    [Fact]
    public async Task New_password_in_the_settings_reconnects_at_once()
    {
        _device.AcceptedKey = "falsch";
        var connection = await Start();
        await Until(() => _device.LoginAttempts == 2 && connection.Current.Link == WattpilotLink.Disconnected, "abgelehnt");

        _device.AcceptedKey = Pbkdf2Key;
        _options.Set(new WattpilotOptions { Address = Configured.Address, Password = Password + " ", ConnectTimeout = Configured.ConnectTimeout });
        _device.ExpectedPassword = Password + " ";

        await Until(() => connection.Current.IsCurrent, "verbunden mit neuem Passwort");
    }

    [Fact]
    public async Task Reconnects_after_the_wallbox_closes_the_connection()
    {
        _device.CloseAfterStatus = true;
        var connection = await Start();

        await Until(() => _device.Connections >= 2, "zweite Verbindung");

        Assert.True(connection.Current.Status is not null);
    }

    [Fact]
    public async Task Without_address_or_password_nothing_connects()
    {
        _options.Set(new WattpilotOptions { Address = Configured.Address, Password = "" });
        var connection = await Start();

        await Task.Delay(200);

        Assert.Equal(WattpilotLink.NotConfigured, connection.Current.Link);
        Assert.Equal(0, _device.Connections);
    }

    [Theory]
    [InlineData("http://192.0.2.30", "ws://192.0.2.30/ws")]
    [InlineData("http://192.0.2.30:8080/irgendwas?x=1", "ws://192.0.2.30:8080/ws")]
    [InlineData("https://wallbox.local", "wss://wallbox.local/ws")]
    public void WebSocket_address_is_derived_from_the_http_address(string address, string expected)
    {
        Assert.Equal(new Uri(expected), WattpilotOptions.WebSocketUri(new Uri(address)));
    }
}

/// <summary>Simulierter Wattpilot: Begrüßung, Anmeldung (Prüfung mit festem Schlüssel), Status in zwei Teilen.</summary>
internal sealed class SimulatedWattpilot : IAsyncDisposable
{
    private IHost? _host;
    private Channel<string> _pushes = Channel.CreateUnbounded<string>();
    private int _connections;
    private int _loginAttempts;

    public string DeviceType { get; set; } = "wattpilot";

    /// <summary>Schlüssel, den das Gerät erwartet (Referenzwert); anderes gilt als falsches Passwort.</summary>
    public string AcceptedKey { get; set; } = Pbkdf2Key;

    /// <summary>Nur für den Wechsel des Passworts: ein anderes Passwort ergibt einen anderen PBKDF2-Schlüssel.</summary>
    public string? ExpectedPassword { get; set; }

    public bool CloseAfterStatus { get; set; }

    public int Connections => Volatile.Read(ref _connections);

    public int LoginAttempts => Volatile.Read(ref _loginAttempts);

    public string? LastPath { get; private set; }

    public async Task StartAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(web => web.UseTestServer().Configure(app =>
            {
                app.UseWebSockets();
                app.Run(HandleAsync);
            }))
            .StartAsync();
    }

    public Task<WebSocket> Connect(Uri uri, CancellationToken ct) =>
        _host!.GetTestServer().CreateWebSocketClient().ConnectAsync(uri, ct);

    public async Task Push(string message) => await _pushes.Writer.WriteAsync(message);

    private async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = 400;
            return;
        }
        LastPath = context.Request.Path;
        Interlocked.Increment(ref _connections);
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var ct = context.RequestAborted;
        try
        {
            await Send(socket, $$"""{"type":"hello","serial":"{{Serial}}","devicetype":"{{DeviceType}}","version":"42.7","protocol":2,"secured":true}""", ct);
            await Send(socket, $$"""{"type":"authRequired","token1":"{{Token1}}","token2":"{{Token2}}"}""", ct);

            using var auth = JsonDocument.Parse(await Receive(socket, ct));
            Interlocked.Increment(ref _loginAttempts);
            var token3 = auth.RootElement.GetProperty("token3").GetString()!;
            var key = ExpectedPassword is { } other && AcceptedKey == Pbkdf2Key ? WattpilotAuth.Pbkdf2Key(other, Serial) : AcceptedKey;
            if (auth.RootElement.GetProperty("hash").GetString() != Sha(token3 + Token2 + Sha(Token1 + key)))
            {
                await Send(socket, """{"type":"authError","message":"Wrong password"}""", ct);
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, ct);
                return;
            }

            await Send(socket, """{"type":"authSuccess","token3":"x","hash":"y"}""", ct);
            await Send(socket, """{"type":"fullStatus","partial":true,"status":{"car":1,"lmo":3}}""", ct);
            await Send(socket, """{"type":"fullStatus","partial":false,"status":{"wh":0,"eto":412300,"nrg":[230,231,229,0,0,0,0,0,0,0,0,0,0,0,0,0]}}""", ct);
            if (CloseAfterStatus)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, ct);
                return;
            }
            await foreach (var message in _pushes.Reader.ReadAllAsync(ct))
            {
                await Send(socket, message, ct);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException)
        {
            // Client hat getrennt
        }
    }

    private static Task Send(WebSocket socket, string text, CancellationToken ct) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, ct);

    private static async Task<string> Receive(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer, ct);
            message.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);
        return Encoding.UTF8.GetString(message.ToArray());
    }

    /// <remarks>Eigene SHA256-Berechnung, damit die Prüfung nicht vom Code unter Test abhängt.</remarks>
    private static string Sha(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public async ValueTask DisposeAsync()
    {
        _pushes.Writer.TryComplete();
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }
}
