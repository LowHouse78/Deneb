using System.Globalization;
using System.Text;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;

namespace Deneb.Plugins.Astro.Demo;

/// <summary>
/// Beispielnächte für Entwicklung und Tests (<c>Astro:Mode = Demo</c>), wie der Demo-Modus von StarBoard:
/// Beim Start sind die ersten 100 Bilder von „M 33“ fertig (das hundertste endet genau jetzt), die übrigen 74 folgen
/// in Echtzeit. Dazu StarMessages (Routine, Windböe um Bild 37, Wolke um Bild 104) und frühere Aufnahmen zum Blättern:
/// der Vorabend, eine Nacht mit technischer Pause und Zielwechsel, eine mit langer Wolkenlücke und ein kurzer Abend.
/// </summary>
public sealed class DemoAstroSource : IAstroSource
{
    public const string Target = "M 33";

    /// <summary>Wie viele Bilder beim Start schon fertig sind.</summary>
    public const int InitialFrames = 100;

    private const int LiveSeed = 987654321;

    /// <summary>Grenzwerte der Beispiel-Bedingungen (RMS Total &gt; 1,0 · HFR &gt; 3,0 · Sterne &lt; 600).</summary>
    public static readonly AstroThresholds Thresholds = new(3.0, 1.0, 600);

    private readonly TimeProvider _time;
    private readonly Run _live;
    private readonly List<AstroCapture> _pastCaptures = [];
    private readonly List<AstroStarMessage> _pastMessages = [];
    private readonly Dictionary<int, AstroPreview> _pastPreviews = [];

    public DemoAstroSource(TimeProvider time)
    {
        _time = time;
        var live = DemoNightGenerator.Generate(LiveSeed, DemoNightGenerator.DefaultPlan);
        var anchor = live.Frames[InitialFrames - 1];
        _live = new Run(Target, time.GetUtcNow().AddSeconds(-(anchor.StartOffset + anchor.Duration)), live, IdOffset: 0);

        var tonight = AstroNight.Of(_live.Start);
        DateTimeOffset At(int daysAgo, int hour, int minute) =>
            AstroNight.At(tonight.AddDays(hour < 12 ? 1 - daysAgo : -daysAgo), new TimeOnly(hour, minute));

        // Kurzer Abend, vor Mitternacht zu Ende
        AddPast("M 45", At(9, 19, 10), DemoNightGenerator.Generate(1717, [new("L", 30, 120), new("R", 15, 120)], cloudAt: 200, windAt: 200));

        // Zweimal dasselbe Ziel in einer Nacht: dazwischen mehr als 4 h Wolken, also zwei Sessions
        AddPast("M 31", At(5, 18, 40), DemoNightGenerator.Generate(5501, [new("L", 45, 120)], cloudAt: 45, windAt: 200));
        AddPast("M 31", At(5, 1, 15), DemoNightGenerator.Generate(5502, [new("L", 40, 120), new("B", 30, 120)], cloudAt: 200, windAt: 60));

        // Knapp 2 h technische Pause (eine Session), danach ohne lange Lücke ein neues Ziel (neue Session)
        AddPast("NGC 7000", At(3, 18, 30), DemoNightGenerator.Generate(3301, [new("Ha", 20, 300), new("OIII", 16, 300)], cloudAt: 200, windAt: 12),
            pauseAfter: 20, pause: TimeSpan.FromMinutes(110));
        AddPast("M 42", At(3, 0, 5), DemoNightGenerator.Generate(3302, [new("L", 60, 120), new("Ha", 20, 300)], cloudAt: 70, windAt: 25));

        // Vorabend mit demselben Ziel wie heute
        AddPast(Target, At(1, 21, 30), DemoNightGenerator.Generate(424242, DemoNightGenerator.DefaultPlan, cloudAt: 150, windAt: 82, starFactor: 0.94));
    }

    public AstroSourceKind Kind => AstroSourceKind.Demo;

    public Task<AstroSnapshot?> LoadAsync(CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        var frames = _live.Data.Frames;
        var done = frames.TakeWhile(f => _live.End(f) <= now).Count();

        var previews = new Dictionary<int, AstroPreview>(_pastPreviews);
        if (done > 0)
        {
            previews[_live.Id(frames[done - 1])] = Preview(frames[done - 1]);
        }

        return Task.FromResult<AstroSnapshot?>(new AstroSnapshot(
            [.. _pastCaptures, .. Captures(_live, done)],
            [.. _pastMessages, .. Messages(_live, done)],
            IsLive: done > 0 && done < frames.Count,
            Thresholds,
            previews));
    }

    /// <summary>Zusammenhängende Aufnahmen eines Ziels ab <paramref name="Start"/>.</summary>
    /// <param name="IdOffset">Macht die Bild-Ids über alle Aufnahmen eindeutig.</param>
    /// <param name="PauseAfter">Nach diesem Bild steht die Aufnahme <paramref name="Pause"/> lang still.</param>
    private sealed record Run(
        string Target, DateTimeOffset Start, DemoNightGenerator.Night Data, int IdOffset, int PauseAfter = int.MaxValue, TimeSpan Pause = default)
    {
        public int Id(DemoNightGenerator.Frame f) => IdOffset + f.Index;

        public DateTimeOffset Begin(DemoNightGenerator.Frame f) =>
            Start.AddSeconds(f.StartOffset) + (f.Index > PauseAfter ? Pause : TimeSpan.Zero);

        public DateTimeOffset End(DemoNightGenerator.Frame f) => Begin(f).AddSeconds(f.Duration);
    }

    private void AddPast(string target, DateTimeOffset start, DemoNightGenerator.Night data, int pauseAfter = int.MaxValue, TimeSpan pause = default)
    {
        var run = new Run(target, start, data, IdOffset: 1000 * (_pastPreviews.Count + 1), pauseAfter, pause);
        _pastCaptures.AddRange(Captures(run, data.Frames.Count));
        _pastMessages.AddRange(Messages(run, data.Frames.Count));
        _pastPreviews[run.Id(data.Frames[^1])] = Preview(data.Frames[^1]);
    }

    private static AstroPreview Preview(DemoNightGenerator.Frame f) =>
        new("image/svg+xml", Encoding.UTF8.GetBytes(DemoNightGenerator.PreviewSvg(f.Index, f.Cloud, f.Stars)));

    private static IEnumerable<AstroCapture> Captures(Run run, int count) =>
        run.Data.Frames.Take(count).Select(f => new AstroCapture(run.Target, Frame(run, f)));

    private static IEnumerable<AstroStarMessage> Messages(Run run, int count) =>
        run.Data.Messages
            .Where(m => m.FrameIndex <= count)
            .Select(m =>
            {
                var frame = run.Data.Frames[m.FrameIndex - 1];
                return new AstroStarMessage(
                    run.End(frame).AddSeconds(2),
                    run.Id(frame),
                    m.Kind,
                    m.Title,
                    m.Detail,
                    m.Channels,
                    Success: true,
                    [.. m.Conditions.Select(c => new AstroMessageCondition(
                        c.Parameter, c.Operator, c.Value, c.Actual.ToString(CultureInfo.InvariantCulture), c.ConsecutiveCount))]);
            });

    private static AstroFrame Frame(Run run, DemoNightGenerator.Frame f) => new(
        run.Id(f), run.Begin(f), run.End(f), f.Filter, f.Duration, f.Hfr, f.Stars, f.Rms, f.Ra, f.Dec,
        f.Mean, f.Median, f.Min, f.Max, f.StdDev, f.Mad, f.Temperature, f.SkyQuality, f.Bortle, f.Focus,
        f.RotatorSky, f.RotatorMech);
}
