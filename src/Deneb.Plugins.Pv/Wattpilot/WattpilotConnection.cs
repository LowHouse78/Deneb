using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>Baut die WebSocket-Verbindung auf; Tests ersetzen sie durch einen Server im Speicher.</summary>
public delegate Task<WebSocket> WattpilotSocketFactory(Uri uri, CancellationToken ct);

/// <summary>
/// Hält genau eine Verbindung zum Wattpilot (das Gerät verträgt nur wenige gleichzeitig), meldet sich an und sammelt den
/// Status, den die Wallbox von sich aus schickt (etwa sekündlich, nur Änderungen). Nach einem Abbruch neuer Versuch nach
/// <see cref="WattpilotOptions.ReconnectDelay"/>; ändern sich Adresse oder Passwort in den Einstellungen, sofort.
/// </summary>
/// <remarks>
/// Hat das Gerät das Verfahren der Anmeldung nicht genannt und lehnt das geratene ab, folgt ein Versuch mit dem anderen
/// (die Meldung lautet in beiden Fällen „falsches Passwort“). Erst wenn beide scheitern, gilt das Passwort als falsch:
/// Pause <see cref="WattpilotOptions.AuthRetryDelay"/>. Passwort, Schlüssel und Seriennummer erscheinen nie im Protokoll.
/// </remarks>
public sealed partial class WattpilotConnection : BackgroundService, IWattpilotSource
{
    private const int MaxMessageBytes = 1 << 20;

    private readonly IOptionsMonitor<WattpilotOptions> _options;
    private readonly WattpilotSocketFactory _connect;
    private readonly TimeProvider _time;
    private readonly ILogger<WattpilotConnection> _logger;
    private readonly Lock _gate = new();
    private CancellationTokenSource? _changed;
    private (Uri? Address, string? Password) _running;
    private volatile WattpilotState _current = WattpilotState.NotConfigured;
    private string? _lastLoggedError;

    public WattpilotConnection(
        IOptionsMonitor<WattpilotOptions> options,
        WattpilotSocketFactory connect,
        TimeProvider time,
        ILogger<WattpilotConnection> logger)
    {
        _options = options;
        _connect = connect;
        _time = time;
        _logger = logger;
    }

    public WattpilotState Current => _current;

    /// <summary>Standard: <see cref="ClientWebSocket"/>, ohne TLS-Besonderheiten (der Wattpilot spricht im Heimnetz ws://).</summary>
    public static async Task<WebSocket> ConnectAsync(Uri uri, CancellationToken ct)
    {
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
        try
        {
            await socket.ConnectAsync(uri, ct);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var subscription = _options.OnChange(OnOptionsChanged);
        WattpilotHashAlgorithm? forced = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            using var changed = new CancellationTokenSource();
            WattpilotOptions options;
            lock (_gate)
            {
                options = _options.CurrentValue;
                if (_running != (options.Address, options.Password))
                {
                    forced = null;
                }
                _running = (options.Address, options.Password);
                _changed = changed;
            }
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, changed.Token);

            TimeSpan delay;
            if (!options.IsConfigured)
            {
                _current = WattpilotState.NotConfigured;
                delay = Timeout.InfiniteTimeSpan;
            }
            else
            {
                try
                {
                    await RunAsync(options, forced, linked.Token);
                    delay = options.ReconnectDelay;
                    Disconnected("Wallbox hat die Verbindung beendet.", delay);
                }
                catch (OperationCanceledException) when (linked.IsCancellationRequested)
                {
                    continue; // beendet oder neue Zugangsdaten: sofort weiter
                }
                catch (WattpilotAuthException ex) when (!ex.Announced && forced is null)
                {
                    forced = ex.Algorithm == WattpilotHashAlgorithm.Pbkdf2 ? WattpilotHashAlgorithm.Bcrypt : WattpilotHashAlgorithm.Pbkdf2;
                    LogAuthRetry(ex.Algorithm, forced.Value);
                    delay = TimeSpan.FromSeconds(2);
                }
                catch (WattpilotAuthException ex)
                {
                    forced = null;
                    delay = options.AuthRetryDelay;
                    Disconnected(ex.Message, delay);
                }
                catch (Exception ex)
                {
                    delay = options.ReconnectDelay;
                    Disconnected(Describe(ex), delay, ex);
                }
            }

            try
            {
                await Task.Delay(delay, _time, linked.Token);
            }
            catch (OperationCanceledException)
            {
                // beendet oder neue Zugangsdaten
            }
        }
    }

    private async Task RunAsync(WattpilotOptions options, WattpilotHashAlgorithm? forced, CancellationToken ct)
    {
        _current = _current with { Link = WattpilotLink.Connecting };
        var session = new WattpilotSession(options.Password!, forced);

        // Aufbau und Anmeldung müssen in ConnectTimeout fertig sein, danach gilt IdleTimeout je Nachricht.
        using var setup = CancellationTokenSource.CreateLinkedTokenSource(ct);
        setup.CancelAfter(options.ConnectTimeout);
        using var socket = await _connect(WattpilotOptions.WebSocketUri(options.Address!), setup.Token);

        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        var announced = false;
        while (true)
        {
            var ready = session.Authenticated && session.HasStatus;
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
            idle.CancelAfter(options.IdleTimeout);

            ValueWebSocketReceiveResult result;
            try
            {
                result = await socket.ReceiveAsync(buffer.AsMemory(), ready ? idle.Token : setup.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new WattpilotException(ready ? "Wallbox meldet sich nicht mehr." : "Wallbox antwortet nicht (Zeitüberschreitung).");
            }

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }
            message.Write(buffer, 0, result.Count);
            if (message.Length > MaxMessageBytes)
            {
                throw new WattpilotException("Nachricht der Wallbox ist zu groß.");
            }
            if (!result.EndOfMessage)
            {
                continue;
            }

            var text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            message.SetLength(0);
            if (session.Handle(text) is { } reply)
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(reply), WebSocketMessageType.Text, endOfMessage: true, setup.Token);
            }

            if (session.Authenticated && session.HasStatus)
            {
                if (!announced)
                {
                    announced = true;
                    _lastLoggedError = null;
                    LogConnected(session.DeviceType ?? "unbekannt", session.Firmware ?? "unbekannt", session.Algorithm?.ToString() ?? "keine");
                }
                _current = new WattpilotState(
                    WattpilotLink.Connected, _time.GetUtcNow(), session.Status(), session.DeviceType, session.Firmware, null);
            }
        }
    }

    private void OnOptionsChanged(WattpilotOptions options, string? name)
    {
        lock (_gate)
        {
            // Jede gespeicherte Einstellung lädt die Konfiguration neu; nur echte Änderungen trennen die Verbindung.
            if (_running != (options.Address, options.Password))
            {
                _changed?.Cancel();
            }
        }
    }

    private void Disconnected(string error, TimeSpan retryIn, Exception? ex = null)
    {
        _current = _current with { Link = WattpilotLink.Disconnected, LastError = error };
        if (error != _lastLoggedError)
        {
            _lastLoggedError = error;
            LogDisconnected(error, retryIn, ex?.GetType().Name ?? "-");
        }
    }

    private static string Describe(Exception ex) => ex switch
    {
        WattpilotException w => w.Message,
        OperationCanceledException or TimeoutException => "Wallbox antwortet nicht (Zeitüberschreitung).",
        WebSocketException or HttpRequestException or System.Net.Sockets.SocketException => "Wallbox nicht erreichbar.",
        _ => "Verbindung zur Wallbox fehlgeschlagen.",
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Wallbox verbunden (Gerät {DeviceType}, Firmware {Firmware}, Anmeldung {Algorithm})")]
    private partial void LogConnected(string deviceType, string firmware, string algorithm);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wallbox getrennt: {Error} Neuer Versuch in {RetryIn} ({ExceptionType})")]
    private partial void LogDisconnected(string error, TimeSpan retryIn, string exceptionType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Wallbox hat die Anmeldung mit {Tried} abgelehnt; versuche {Next}")]
    private partial void LogAuthRetry(WattpilotHashAlgorithm tried, WattpilotHashAlgorithm next);
}
