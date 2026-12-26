using System.Globalization;
using System.Text;

namespace Deneb.Plugins.Astro.Demo;

/// <summary>
/// Erzeugt eine plausible Aufnahmenacht (gleiches Modell wie die Beispieldaten von StarBoard): abkühlende Temperatur
/// mit Autofokus-Sprüngen, eine Windböe, die das Guiding verdirbt, eine durchziehende Wolke, Filterblöcke und StarMessages.
/// Bei gleichem Seed immer dieselbe Nacht.
/// </summary>
internal static class DemoNightGenerator
{
    public sealed record Block(string Filter, int Count, double Duration);

    /// <param name="StartOffset">Beginn der Belichtung in s nach Beginn der Session.</param>
    public sealed record Frame(
        int Index, double StartOffset, string Filter, double Duration, double Hfr, double Rms, double Ra, double Dec,
        int Stars, double SkyQuality, int Bortle, double Temperature, int Focus, double Mean, double Median, double StdDev,
        double Mad, double Min, double Max, double RotatorSky, double RotatorMech, double Cloud);

    public sealed record Message(int FrameIndex, string Kind, string Title, string Detail, string[] Channels, ConditionHit[] Conditions);

    /// <summary>Erfüllte Bedingung, wie StarMessenger sie speichert (Werte in invarianter Kultur).</summary>
    public sealed record ConditionHit(string Parameter, string Operator, string Value, double Actual, int ConsecutiveCount);

    public sealed record Night(IReadOnlyList<Frame> Frames, IReadOnlyList<Message> Messages);

    /// <summary>174 Bilder, gut 7 h: L 60 × 120 s, R/G/B je 30 × 120 s, Hα 24 × 300 s.</summary>
    public static readonly Block[] DefaultPlan =
    [
        new("L", 60, 120), new("R", 30, 120), new("G", 30, 120), new("B", 30, 120), new("Ha", 24, 300),
    ];

    private static readonly Dictionary<string, (double Hfr, double Stars, double Mean, int FocusOffset)> FilterBase = new()
    {
        ["L"] = (2.05, 1650, 1420, 0),
        ["R"] = (2.16, 1180, 690, 12),
        ["G"] = (2.10, 1240, 740, 8),
        ["B"] = (2.32, 980, 610, 18),
        ["Ha"] = (1.96, 720, 262, 30),
        ["OIII"] = (2.02, 640, 240, 26),
        ["SII"] = (2.00, 600, 230, 28),
    };

    /// <param name="cloudAt">Bild, bei dem die Wolke am dichtesten ist.</param>
    /// <param name="windAt">Bild, bei dem die Windböe am stärksten ist.</param>
    public static Night Generate(int seed, IReadOnlyList<Block> plan, int cloudAt = 104, int windAt = 37, double starFactor = 1.0)
    {
        var random = new Lcg(seed);
        double Gauss() => (random.Next() + random.Next() + random.Next() + random.Next() - 2) / 0.577;
        static double TempAt(double s) => 2.9 + 5.4 * Math.Exp(-s / 11000);

        var frames = new List<Frame>();
        double s = 0;
        var index = 0;
        foreach (var block in plan)
        {
            s += 240; // Autofokus vor jedem Filterblock
            var afTemp = TempAt(s);
            var b = FilterBase.TryGetValue(block.Filter, out var fb) ? fb : (2.1, 1000, 600, 10);
            var focus = (int)Math.Round(12480 - (8.3 - afTemp) * 42 + b.FocusOffset);
            for (var k = 0; k < block.Count; k++)
            {
                index++;
                var temp = TempAt(s) + Gauss() * 0.04;
                var cloud = Math.Max(0, 1 - Math.Abs(index - cloudAt) / 5.0);
                var wind = Math.Max(0, 1 - Math.Abs(index - windAt) / 4.5);
                var hfr = b.Item1 + Math.Max(0, afTemp - temp) * 0.3 + Gauss() * 0.05 + cloud * 1.5;
                var rms = 0.5 + Math.Abs(Gauss()) * 0.06 + wind * 0.85 + cloud * 0.1;
                var ra = rms * (0.7 + Gauss() * 0.04);
                var dec = Math.Sqrt(Math.Max(rms * rms - ra * ra, 0.0004));
                var stars = (int)Math.Max(40, Math.Round(b.Item2 * starFactor * (1 - 0.12 * (hfr - 2)) * (1 - 0.78 * cloud) + Gauss() * 22));
                var sqm = 20.52 + 0.5 * Math.Min(1, s / 15000) - cloud * 1.15 + Gauss() * 0.025;
                var mean = b.Item3 * (1 + 0.32 * (21 - sqm)) + Gauss() * 5;
                var stdev = mean * 0.085 + 12 + Gauss() * 2;
                frames.Add(new Frame(
                    index, s, block.Filter, block.Duration, Round(hfr), Round(rms), Round(ra), Round(dec), stars, Round(sqm),
                    BortleFromSkyQuality(sqm), Round(temp), focus, Round(mean), Round(mean * 0.962), Round(stdev), Round(stdev * 0.58),
                    Math.Round(mean * 0.58), 65535, Round(87.4 + s / 36000.0), Round(92.1 + s / 36000.0), cloud));
                s += block.Duration + 15;
            }
        }

        var messages = new List<Message>();
        for (var i = 40; i <= frames.Count; i += 40)
        {
            messages.Add(new Message(i, "exposures", "Routine-StarMessage", "Auslöser: nach 40 Bildern", ["ntfy"], []));
        }

        var count = 0;
        foreach (var f in frames)
        {
            count = f.Rms > 1.0 ? count + 1 : 0;
            if (count == 3)
            {
                messages.Add(new Message(f.Index, "condition", "RMS Total über 1,00″", "Bedingung 3× in Folge erfüllt", ["pushover"],
                    [new ConditionHit("RMSTotal", ">", "1.0", f.Rms, 3)]));
            }
        }

        count = 0;
        foreach (var f in frames)
        {
            count = f.Hfr > 3.0 || f.Stars < 600 ? count + 1 : 0;
            if (count == 2)
            {
                // ODER-Bedingung: Gespeichert werden nur die Teile, die tatsächlich erfüllt sind.
                var hits = new List<ConditionHit>();
                if (f.Hfr > 3.0)
                {
                    hits.Add(new ConditionHit("HFR", ">", "3.0", f.Hfr, 2));
                }

                if (f.Stars < 600)
                {
                    hits.Add(new ConditionHit("Stars", "<", "600", f.Stars, 2));
                }

                messages.Add(new Message(f.Index, "condition", "HFR über 3,00 oder Sterne unter 600", "Bedingung 2× in Folge erfüllt",
                    ["pushover", "email"], [.. hits]));
            }
        }

        messages.Sort((a, b) => a.FrameIndex.CompareTo(b.FrameIndex));
        return new Night(frames, messages);
    }

    /// <summary>Kleines Sternfeld als SVG (Vorschaubild); eine Wolke legt einen grauen Schleier darüber.</summary>
    public static string PreviewSvg(int seed, double cloud, int stars)
    {
        var random = new Lcg(seed * 7919 + 17);
        var sb = new StringBuilder();
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 400 240' width='400' height='240'>");
        sb.Append("<defs><radialGradient id='g'><stop offset='0' stop-color='#d6def0' stop-opacity='.42'/>");
        sb.Append("<stop offset='1' stop-color='#d6def0' stop-opacity='0'/></radialGradient></defs>");
        sb.Append("<rect width='400' height='240' fill='#05070B'/>");
        sb.Append("<ellipse cx='200' cy='120' rx='96' ry='30' fill='url(#g)' transform='rotate(-28 200 120)'/>");
        var n = Math.Clamp(stars / 16, 20, 110);
        for (var i = 0; i < n; i++)
        {
            var r = random.Next() < 0.08 ? 1.6 + random.Next() * 1.4 : 0.5 + random.Next() * 0.8;
            sb.Append(CultureInfo.InvariantCulture, $"<circle cx='{random.Next() * 400:0.0}' cy='{random.Next() * 240:0.0}' r='{r:0.0}' fill='#EEF2FA' opacity='{0.45 + random.Next() * 0.55:0.00}'/>");
        }

        if (cloud > 0.05)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<rect width='400' height='240' fill='#9AA6B8' opacity='{Math.Min(0.55, cloud * 0.6):0.00}'/>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>Bortle-Klasse aus der Himmelsqualität (mag/″²), wie <c>BortleScale.FromSkyQuality</c> in N.I.N.A.</summary>
    public static int BortleFromSkyQuality(double q)
    {
        (double Limit, int Class)[] table = [(21.99, 1), (21.89, 2), (21.69, 3), (20.49, 4), (19.5, 5), (18.94, 6), (18.38, 7), (17.8, 8)];
        foreach (var (limit, cls) in table)
        {
            if (q >= limit)
            {
                return cls;
            }
        }

        return 9;
    }

    private static double Round(double v) => Math.Round(v, 2);

    /// <summary>Park-Miller-Generator, derselbe wie im Design, damit die Beispieldaten gleich aussehen.</summary>
    private sealed class Lcg(int seed)
    {
        private long _state = seed <= 0 ? 987654321 : seed;

        public double Next()
        {
            _state = _state * 16807 % 2147483647;
            return _state / 2147483647.0;
        }
    }
}
