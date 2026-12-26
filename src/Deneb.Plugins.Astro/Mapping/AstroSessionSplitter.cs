using System.Globalization;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;

namespace Deneb.Plugins.Astro.Mapping;

/// <summary>Bilder und StarMessages einer Session, älteste zuerst.</summary>
/// <param name="Id">Beginn der ersten Belichtung in UTC (<c>20261217T183715Z</c>): bleibt gleich, während die Session wächst.</param>
internal sealed record AstroSession(
    string Id,
    string? Target,
    bool IsLive,
    IReadOnlyList<AstroFrame> Frames,
    IReadOnlyList<AstroStarMessage> Messages);

/// <summary>
/// Teilt die Aufnahmen in Sessions: Eine neue beginnt, wenn zwischen dem Ende eines Bildes und dem Beginn des nächsten
/// mehr als <see cref="MaxGap"/> liegen oder das Ziel wechselt. Das Datum spielt keine Rolle (Sessions laufen über
/// Mitternacht), kürzere Pausen (Technik, Wolken) gehören zur Session.
/// </summary>
internal static class AstroSessionSplitter
{
    public static readonly TimeSpan MaxGap = TimeSpan.FromHours(4);

    /// <returns>Sessions, älteste zuerst; nur die neueste kann laufen.</returns>
    public static IReadOnlyList<AstroSession> Split(AstroSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.Captures.Count == 0)
        {
            return [];
        }

        var groups = new List<(string? Target, List<AstroFrame> Frames)>();
        foreach (var (rawTarget, frame) in snapshot.Captures.OrderBy(c => c.Frame.ExposureStart))
        {
            var target = string.IsNullOrWhiteSpace(rawTarget) ? null : rawTarget.Trim();
            if (groups.Count > 0)
            {
                var (current, frames) = groups[^1];
                // Ein fehlender Zielname ist kein neues Ziel.
                var sameTarget = target is null || current is null || string.Equals(target, current, StringComparison.OrdinalIgnoreCase);
                if (sameTarget && frame.ExposureStart - frames[^1].ExposureEnd <= MaxGap)
                {
                    frames.Add(frame);
                    groups[^1] = (current ?? target, frames);
                    continue;
                }
            }

            groups.Add((target, [frame]));
        }

        var messages = AssignMessages(groups.ConvertAll(g => g.Frames), snapshot.Messages);
        return [.. groups.Select((g, i) => new AstroSession(
            IdOf(g.Frames[0]), g.Target, snapshot.IsLive && i == groups.Count - 1, g.Frames, messages[i]))];
    }

    private static string IdOf(AstroFrame first) =>
        first.ExposureStart.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>StarMessage → Session ihres Bildes; ohne bekanntes Bild die letzte Session, die vorher begonnen hat.</summary>
    private static List<AstroStarMessage>[] AssignMessages(List<List<AstroFrame>> sessions, IReadOnlyList<AstroStarMessage> messages)
    {
        var result = sessions.Select(_ => new List<AstroStarMessage>()).ToArray();
        var sessionOfFrame = new Dictionary<int, int>();
        for (var i = 0; i < sessions.Count; i++)
        {
            foreach (var frame in sessions[i])
            {
                sessionOfFrame[frame.Id] = i;
            }
        }

        foreach (var message in messages.OrderBy(m => m.SentAt))
        {
            if (message.FrameId is not { } id || !sessionOfFrame.TryGetValue(id, out var index))
            {
                index = Math.Max(0, sessions.FindLastIndex(s => s[0].ExposureStart <= message.SentAt));
            }

            result[index].Add(message);
        }

        return result;
    }
}
