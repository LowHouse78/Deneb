using System.ComponentModel;
using System.Diagnostics;

namespace Deneb.Host.Power;

/// <summary>Fährt das Gerät herunter.</summary>
public interface IPowerOff
{
    /// <summary><c>false</c>, wenn das System es abgelehnt hat.</summary>
    Task<bool> PowerOffAsync(CancellationToken ct);
}

/// <summary>
/// <c>systemctl poweroff</c>: systemd beendet alle Dienste der Reihe nach (auch Deneb) und hängt die SD-Karte sauber aus. Der
/// Dienst läuft nicht als root; erlaubt wird es ihm durch <c>deploy/50-deneb-poweroff.rules</c> (polkit).
/// </summary>
public sealed partial class SystemdPowerOff(ILogger<SystemdPowerOff> logger) : IPowerOff
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task<bool> PowerOffAsync(CancellationToken ct)
    {
        LogRequested();
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("/usr/bin/systemctl", ["--no-ask-password", "poweroff"]) { RedirectStandardError = true },
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            process.Start();
            var error = await process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode == 0)
            {
                return true;
            }
            LogRejected(process.ExitCode, error.Trim());
        }
        catch (Exception ex) when (ex is Win32Exception or OperationCanceledException)
        {
            LogFailed(ex);
        }
        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Herunterfahren über die Oberfläche angefordert")]
    private partial void LogRequested();

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Herunterfahren abgelehnt (Status {ExitCode}, Rechte siehe deploy/50-deneb-poweroff.rules): {Error}")]
    private partial void LogRejected(int exitCode, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "systemctl poweroff ließ sich nicht ausführen")]
    private partial void LogFailed(Exception ex);
}
