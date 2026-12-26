using Deneb.Plugins.Pv.Model;

namespace Deneb.Plugins.Pv.History;

/// <summary>
/// Sammelt die Momentanwerte jedes Refreshs zu Mittelwerten je Zeitabschnitt. Nicht thread-sicher;
/// das Plugin ruft es nur unter seiner Refresh-Sperre auf.
/// </summary>
internal sealed class PowerBucketAccumulator(TimeSpan bucketSize)
{
    private DateTimeOffset? _start;
    private int _samples;
    private Mean _pv, _load, _import, _export, _charge, _discharge, _soc, _vehicle;

    /// <summary>Der laufende, noch nicht abgeschlossene Abschnitt.</summary>
    public PowerSample? Current => _start is { } start ? Build(start) : null;

    public DateTimeOffset Floor(DateTimeOffset at) =>
        new(at.UtcTicks - at.UtcTicks % bucketSize.Ticks, TimeSpan.Zero);

    /// <summary>Nimmt eine Messung auf.</summary>
    /// <returns>Den vorherigen Abschnitt, wenn <paramref name="at"/> in einem neuen Abschnitt liegt; sonst <c>null</c>.</returns>
    public PowerSample? Add(DateTimeOffset at, PvPowerNow now)
    {
        var start = Floor(at);
        PowerSample? finished = null;
        if (_start is { } current && current != start)
        {
            finished = Build(current);
            _samples = 0;
            _pv = _load = _import = _export = _charge = _discharge = _soc = _vehicle = default;
        }

        _start = start;
        _samples++;
        _pv.Add(now.PvW);
        _load.Add(now.LoadW);
        if (now.GridW is { } grid)
        {
            _import.Add(Math.Max(0, grid));
            _export.Add(Math.Max(0, -grid));
        }
        if (now.BatteryW is { } battery)
        {
            _charge.Add(Math.Max(0, -battery));
            _discharge.Add(Math.Max(0, battery));
        }
        _soc.Add(now.BatterySoc);
        _vehicle.Add(now.VehicleW);
        return finished;
    }

    private PowerSample Build(DateTimeOffset start) => new(
        start,
        _samples,
        _pv.Value,
        _load.Value,
        _import.Value,
        _export.Value,
        _charge.Value,
        _discharge.Value,
        _soc.Value,
        _vehicle.Value);

    private struct Mean
    {
        private double _sum;
        private int _count;

        public readonly double? Value => _count == 0 ? null : _sum / _count;

        public void Add(double? value)
        {
            if (value is { } v)
            {
                _sum += v;
                _count++;
            }
        }
    }
}
