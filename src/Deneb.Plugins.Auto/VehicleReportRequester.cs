using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.Mapping;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Logging;

namespace Deneb.Plugins.Auto;

/// <summary>
/// Fragt das Fahrzeug selbst nach seinem Ladestand, wenn der Stand in der Toyota-Cloud nicht reicht: auf Wunsch des Nutzers
/// oder wenn es lädt, ohne sich gemeldet zu haben.
/// </summary>
/// <remarks>
/// Jede Abfrage weckt das Fahrzeug und belastet seine 12-V-Batterie. Von selbst meldet es sich beim Laden etwa alle 16 min,
/// die erste Meldung kann aber fast eine halbe Stunde auf sich warten lassen. Automatisch gefragt wird deshalb nur in dieser
/// Lücke, nach <see cref="MaxUnanswered"/> Abfragen ohne Antwort erst wieder nach der nächsten Meldung.
/// Nicht thread-sicher bis auf <see cref="UserRequested"/>; das Plugin aktualisiert immer nur einmal gleichzeitig.
/// </remarks>
internal sealed partial class VehicleReportRequester(
    IToyotaApiClient client,
    VehicleRequestOptions options,
    IEnumerable<IVehicleChargingSignal> chargingSignals,
    TimeProvider time,
    ILogger logger)
{
    /// <summary>Beim Laden gilt eine Meldung ab diesem Alter als überfällig.</summary>
    internal static readonly TimeSpan ReportOverdueAfter = TimeSpan.FromMinutes(30);

    internal const int MaxUnanswered = 3;

    private readonly IVehicleChargingSignal[] _chargingSignals = [.. chargingSignals];
    private int _userRequested;
    private DateTimeOffset? _lastRequest;
    private DateTimeOffset? _lastReport;
    private DateTimeOffset? _chargingSince;
    private int _unanswered;

    public void UserRequested() => Interlocked.Exchange(ref _userRequested, 1);

    /// <summary>Liefert <c>true</c>, wenn der Nutzer seit dem letzten Aufruf aktualisiert hat.</summary>
    public bool TakeUserRequest() => Interlocked.Exchange(ref _userRequested, 0) == 1;

    /// <summary>Fragt das Fahrzeug bei Bedarf und wartet auf seine Antwort.</summary>
    /// <param name="current">Gerade abgerufener Stand der Cloud.</param>
    /// <returns><c>true</c>, wenn sich das Fahrzeug gemeldet hat – der Stand in der Cloud ist dann neuer als <paramref name="current"/>.</returns>
    public async Task<bool> RequestIfNeededAsync(AutoSourceData current, bool byUser, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var overdue = IsReportOverdue(current, now);
        if (!options.Enabled
            || !(byUser || overdue)
            || current.Electric.LastError is not null
            || now - _lastRequest < options.MinInterval)
        {
            return false;
        }

        _lastRequest = now;
        try
        {
            if (!await client.RequestElectricStatusAsync(ct))
            {
                return false;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _unanswered++;
            LogRequestFailed(ex.Message);
            return false;
        }

        if (await WaitForReportAsync(current.Electric.Value?.DcmTimestamp, ct))
        {
            LogAnswered((time.GetUtcNow() - now).TotalSeconds);
            return true;
        }
        _unanswered++;
        LogUnanswered(options.AnswerTimeout.TotalSeconds);
        return false;
    }

    /// <summary>Es lädt, aber das Fahrzeug hat sich seit Ladebeginn bzw. seit <see cref="ReportOverdueAfter"/> nicht gemeldet.</summary>
    private bool IsReportOverdue(AutoSourceData current, DateTimeOffset now)
    {
        var reportedAt = current.VehicleReportedAt;
        if (reportedAt != _lastReport)
        {
            _lastReport = reportedAt;
            _unanswered = 0;
        }
        // Zeitpunkt, zu dem das Laden an der Wallbox zuerst aufgefallen ist (nicht der genaue Ladebeginn).
        _chargingSince = _chargingSignals.Any(s => s.IsCharging) ? _chargingSince ?? now : null;

        if (_unanswered >= MaxUnanswered)
        {
            return false;
        }
        // Lädt an der Wallbox ein fremdes Auto, meldet das eigene „lädt nicht“; danach wird nicht weiter gefragt.
        return reportedAt < _chargingSince
            || (AutoViewBuilder.IsCharging(current) && now - reportedAt > ReportOverdueAfter);
    }

    private async Task<bool> WaitForReportAsync(DateTimeOffset? previous, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(options.AnswerTimeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            while (true)
            {
                await Task.Delay(options.AnswerCheckInterval, time, linked.Token);
                try
                {
                    var status = await client.GetElectricStatusAsync(linked.Token);
                    if (status.DcmTimestamp is { } reported && (previous is null || reported > previous))
                    {
                        return true;
                    }
                }
                catch (ToyotaApiException)
                {
                    // Einzelne Aussetzer der Cloud: bis zum Ende der Wartezeit weiter nachsehen.
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fahrzeug hat sich auf Anfrage nach {Seconds:0} s gemeldet")]
    private partial void LogAnswered(double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fahrzeug hat auf die Anfrage innerhalb von {Seconds:0} s nicht geantwortet")]
    private partial void LogUnanswered(double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anfrage an das Fahrzeug fehlgeschlagen: {Error}")]
    private partial void LogRequestFailed(string error);
}
