using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Channels = Deneb.Plugins.Pv.Fronius.Dtos.FroniusArchiveChannels;

namespace Deneb.Plugins.Pv.Mapping;

/// <summary>
/// Rechnet die Archive aller Anlagen in Abschnitte des Tagesverlaufs um, nach denselben Regeln wie die Momentanwerte
/// (<see cref="PvViewBuilder.Now"/>): Verbrauch = Netz am Zähler + Wechselstrom aller Wechselrichter.
/// </summary>
internal static class ArchiveMapper
{
    private static readonly int BucketSeconds = (int)PowerHistory.BucketSize.TotalSeconds;

    /// <summary>
    /// Abschnitte des Tages bis <paramref name="now"/>. Ein Zeitstempel im Archiv steht am <b>Ende</b> seines Abschnitts; der
    /// letzte vor Mitternacht fehlt deshalb (er stünde im Archiv des nächsten Tages). Hat eine Anlage für einen Abschnitt
    /// keine Werte, entfällt er – ohne sie wären alle Summen falsch. Anlagen ganz ohne Daten bleiben außen vor.
    /// </summary>
    /// <remarks>Setzt das Speicherintervall 5 min voraus (Standard der Datamanager).</remarks>
    public static IReadOnlyList<PowerSample> Samples(DateOnly day, IEnumerable<FroniusArchive> archives, DateTimeOffset now)
    {
        var systems = archives.Where(a => a.Nodes.Count > 0).ToList();
        if (systems.Count == 0)
        {
            return [];
        }

        var result = new List<PowerSample>();
        for (var seconds = BucketSeconds; seconds < 24 * 60 * 60; seconds += BucketSeconds)
        {
            if (BerlinTime.AtClockTime(day, seconds) is not { } end || end > now)
            {
                continue;
            }
            var power = systems.Select(s => System(s, seconds)).ToList();
            if (power.Any(p => p is null))
            {
                continue;
            }

            // Zählerstände: nur zwischen direkt benachbarten Zeitstempeln (bei der Zeitumstellung liegt mehr dazwischen).
            var previous = PreviousStamp(day, seconds, end);
            var nodes = systems.SelectMany(s => s.Nodes).ToList();
            var import = CounterPower(nodes, Channels.ImportCounter, previous, seconds);
            var export = CounterPower(nodes, Channels.ExportCounter, previous, seconds);
            double? load = import is { } i && export is { } e ? Math.Max(0, i - e + power.Sum(p => p!.Value.Ac)) : null;

            result.Add(new PowerSample(
                (end - PowerHistory.BucketSize).ToUniversalTime(),
                Samples: 0,
                Round(power.Sum(p => p!.Value.Pv)),
                Round(load),
                Round(load is null ? null : import),
                Round(load is null ? null : export),
                BatteryChargeW: null,
                BatteryDischargeW: null,
                Round(nodes.Select(n => n.Value(Channels.StateOfCharge, seconds)).FirstOrDefault(v => v is not null))));
        }
        return result;
    }

    /// <summary>
    /// PV- und Wechselstromleistung einer Anlage. Mit Akku zählt der Gleichstrom der Module (der Wechselrichter gibt auch
    /// Akkustrom ab), sonst der Wechselstrom – wie P_PV im Leistungsfluss.
    /// </summary>
    private static (double Pv, double Ac)? System(FroniusArchive archive, int seconds)
    {
        var hasBattery = archive.Nodes.Any(n => n.Channels.ContainsKey(Channels.StateOfCharge));
        double pv = 0, ac = 0;
        var found = false;
        foreach (var node in archive.Nodes)
        {
            if (node.Value(Channels.Produced, seconds) is not { } produced)
            {
                continue;
            }
            found = true;
            ac += ToWatts(produced - (node.Value(Channels.Consumed, seconds) ?? 0));
            pv += hasBattery
                ? (node.Value(Channels.PvCurrent, seconds) ?? 0) * (node.Value(Channels.PvVoltage, seconds) ?? 0)
                : ToWatts(produced);
        }
        return found ? (pv, ac) : null;
    }

    /// <summary>Der Zeitstempel genau einen Abschnitt vorher; über die ausgefallene Stunde im Frühjahr hinweg.</summary>
    private static int? PreviousStamp(DateOnly day, int seconds, DateTimeOffset end)
    {
        foreach (var candidate in new[] { seconds - BucketSeconds, seconds - BucketSeconds - 3600 })
        {
            if (candidate >= 0 && BerlinTime.AtClockTime(day, candidate) is { } at && end - at == PowerHistory.BucketSize)
            {
                return candidate;
            }
        }
        return null;
    }

    private static double? CounterPower(IEnumerable<FroniusArchiveNode> nodes, string channel, int? from, int to)
    {
        if (from is not { } start)
        {
            return null;
        }
        foreach (var node in nodes)
        {
            // Rückwärts läuft der Zähler nur nach einem Tausch.
            if (node.Value(channel, start) is { } a && node.Value(channel, to) is { } b && b >= a)
            {
                return ToWatts(b - a);
            }
        }
        return null;
    }

    private static double ToWatts(double wattHours) => wattHours / PowerHistory.BucketSize.TotalHours;

    private static double? Round(double? value) => value is { } v ? Math.Round(v, 1) : null;
}
