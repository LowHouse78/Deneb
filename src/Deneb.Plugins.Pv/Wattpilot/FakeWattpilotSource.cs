using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Wattpilot;

/// <summary>
/// Wallbox aus Dateien: <c>hello.json</c> und <c>fullStatus.json</c> (Nachrichten wie vom Gerät, ohne Anmeldung) in
/// <see cref="WattpilotOptions.FakeDataPath"/>. Wird bei jedem Zugriff neu gelesen – Änderungen an den Dateien zeigen
/// sich beim nächsten Abruf. Ohne Ordner gilt die Wallbox als nicht eingerichtet.
/// </summary>
public sealed class FakeWattpilotSource(IOptions<WattpilotOptions> options, IHostEnvironment environment, TimeProvider time)
    : IWattpilotSource
{
    public static readonly string[] Files = ["hello.json", "fullStatus.json"];

    public WattpilotState Current
    {
        get
        {
            if (options.Value.FakeDataPath is not { Length: > 0 } path)
            {
                return WattpilotState.NotConfigured;
            }
            var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, path));
            try
            {
                var session = new WattpilotSession(password: "");
                foreach (var file in Files)
                {
                    session.Handle(File.ReadAllText(Path.Combine(directory, file)));
                }
                return session.HasStatus
                    ? new WattpilotState(WattpilotLink.Connected, time.GetUtcNow(), session.Status(), session.DeviceType, session.Firmware, null)
                    : new WattpilotState(WattpilotLink.Disconnected, null, null, session.DeviceType, session.Firmware, "Beispieldaten ohne Status.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WattpilotException)
            {
                return new WattpilotState(WattpilotLink.Disconnected, null, null, null, null, "Beispieldaten der Wallbox nicht lesbar.");
            }
        }
    }
}
