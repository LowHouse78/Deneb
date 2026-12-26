using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;

namespace Deneb.Plugins.Astro.Mapping;

/// <summary>
/// Stand eines Abrufs, in Sessions geteilt (unveränderlich). Die Kachel zeigt die neueste Session; die Detaildaten
/// entstehen je Anfrage, weil jede Session für sich abgerufen wird.
/// </summary>
internal sealed class AstroViews
{
    private readonly AstroSourceKind _source;
    private readonly DateTimeOffset _fetchedAt;
    private readonly AstroThresholds _thresholds;
    private readonly IReadOnlyDictionary<int, AstroPreview> _previews;
    private readonly IReadOnlyList<AstroSession> _sessions;
    private readonly IReadOnlyList<AstroSessionInfo> _infos;

    public AstroViews(AstroSourceKind source, AstroSnapshot? snapshot, DateTimeOffset fetchedAt)
    {
        _source = source;
        _fetchedAt = fetchedAt;
        _thresholds = snapshot?.Thresholds ?? AstroThresholds.None;
        _previews = snapshot?.Previews ?? new Dictionary<int, AstroPreview>();
        _sessions = AstroSessionSplitter.Split(snapshot);
        _infos = [.. _sessions.Select(Info)];

        var last = _sessions.Count - 1;
        Tile = new AstroTileData(
            _source, _fetchedAt, InfoAt(last), InfoAt(last - 1), _thresholds,
            last < 0 ? [] : [.. _sessions[last].Frames.Select(f => f.ToSummary())]);
    }

    public AstroTileData Tile { get; }

    /// <summary>Detaildaten der neuesten Session (ohne Session, solange es keine gibt).</summary>
    public AstroDetailData Latest() => Detail(_sessions.Count - 1);

    /// <summary>Detaildaten einer Session; <c>null</c>, wenn es sie nicht gibt.</summary>
    public AstroDetailData? Session(string id)
    {
        for (var i = 0; i < _sessions.Count; i++)
        {
            if (_sessions[i].Id == id)
            {
                return Detail(i);
            }
        }

        return null;
    }

    private AstroSessionInfo? InfoAt(int index) => index >= 0 ? _infos[index] : null;

    private AstroDetailData Detail(int index)
    {
        var session = index >= 0 ? _sessions[index] : null;
        var previous = index > 0 ? _sessions[index - 1] : null;
        var preview = session is not null && _previews.TryGetValue(session.Frames[^1].Id, out var image) && image.Data.Length > 0
            ? $"data:{image.MimeType};base64,{Convert.ToBase64String(image.Data)}"
            : null;
        return new AstroDetailData(
            _source,
            _fetchedAt,
            _infos,
            InfoAt(index),
            InfoAt(index - 1),
            _thresholds,
            session?.Frames ?? [],
            session?.Messages ?? [],
            previous is null ? [] : [.. previous.Frames.Select(f => f.ToSummary())],
            preview);
    }

    private static AstroSessionInfo Info(AstroSession session)
    {
        var frames = session.Frames;
        return new AstroSessionInfo(
            session.Id,
            session.Target,
            session.IsLive,
            frames.Count,
            frames.Sum(f => f.Duration ?? 0),
            [.. frames.Select(f => f.Filter).OfType<string>().Distinct(StringComparer.Ordinal)],
            frames[0].ExposureStart,
            frames.Max(f => f.ExposureEnd));
    }
}
