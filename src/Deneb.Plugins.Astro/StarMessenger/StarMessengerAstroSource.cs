using System.Globalization;
using Deneb.Plugins.Astro.Mapping;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;

namespace Deneb.Plugins.Astro.StarMessenger;

/// <summary>Zeigt, was StarMessenger gesendet hat (<see cref="SqliteAstroStore"/>).</summary>
public sealed class StarMessengerAstroSource(SqliteAstroStore store, TimeProvider time) : IAstroSource
{
    /// <summary>So lange nach dem letzten Bild gilt die Session als laufend, dazu zwei Belichtungszeiten.</summary>
    internal static readonly TimeSpan LiveWindow = TimeSpan.FromMinutes(15);

    private AstroSnapshot? _snapshot;
    private long _version = -1;

    public AstroSourceKind Kind => AstroSourceKind.StarMessenger;

    public async Task<AstroSnapshot?> LoadAsync(CancellationToken ct)
    {
        // Nur neu lesen, wenn etwas eingetroffen ist; zwischen zwei Bildern ändert sich nur „läuft noch“.
        var version = store.Version;
        if (_snapshot is null || version != _version)
        {
            _snapshot = await ReadAsync(ct).ConfigureAwait(false);
            _version = version;
        }
        return _snapshot with { IsLive = IsLive(_snapshot.Captures) };
    }

    private async Task<AstroSnapshot> ReadAsync(CancellationToken ct)
    {
        var data = await store.LoadAsync(ct).ConfigureAwait(false);
        var snapshot = new AstroSnapshot(
            data.Captures, data.Messages, IsLive: false, Thresholds(data.Conditions), new Dictionary<int, AstroPreview>());

        // Gezeigt wird nur die Vorschau des letzten Bildes einer Session, die übrigen kosten nur Platz auf der SD-Karte.
        var last = AstroSessionSplitter.Split(snapshot).Select(s => s.Frames[^1].Id).ToHashSet();
        var previews = await store.KeepPreviewsAsync(last, data.Captures.Max(c => (int?)c.Frame.Id) ?? 0, ct).ConfigureAwait(false);
        return snapshot with { Previews = previews };
    }

    private bool IsLive(IReadOnlyList<AstroCapture> captures)
    {
        if (captures.MaxBy(c => c.Frame.ExposureEnd)?.Frame is not { } last)
        {
            return false;
        }
        return time.GetUtcNow() - last.ExposureEnd <= LiveWindow + 2 * (last.ExposureEnd - last.ExposureStart);
    }

    /// <summary>Grenzlinien aus den Bedingungen; gibt es mehrere für denselben Wert, gilt die strengste.</summary>
    internal static AstroThresholds Thresholds(IReadOnlyList<AstroMessageCondition> conditions)
    {
        IEnumerable<double> Values(string parameter, string op) => conditions
            .Where(c => c.Parameter.Equals(parameter, StringComparison.OrdinalIgnoreCase) && c.Operator == op)
            .Select(c => double.TryParse(c.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : (double?)null)
            .OfType<double>();

        var stars = Values("Stars", "<").Where(v => v is >= 0 and <= int.MaxValue).Select(v => (double?)v).Max();
        return new AstroThresholds(
            Values("HFR", ">").Select(v => (double?)v).Min(),
            Values("RMSTotal", ">").Select(v => (double?)v).Min(),
            stars is { } s ? (int)Math.Ceiling(s) : null);
    }
}
