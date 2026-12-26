using System.Globalization;
using Deneb.Plugins.Auto.History;
using Deneb.Plugins.Auto.Mapping;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

public class MileageBuilderTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", "2027-11-30")]
    [InlineData("2027-11-30", "2026-12-01", "2027-11-30")]
    [InlineData("2027-12-01", "2027-12-01", "2028-11-30")]
    [InlineData("2028-06-15", "2027-12-01", "2028-11-30")]
    public void Contract_year_runs_from_the_start_day_to_the_day_before_its_anniversary(string today, string start, string end)
    {
        Assert.Equal(new DateRange(D(start), D(end)), MileageBuilder.ContractYear(D("2026-12-01"), D(today)));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", "2026-12-31")]
    [InlineData("2026-12-31", "2026-12-01", "2026-12-31")]
    [InlineData("2027-01-01", "2027-01-01", "2027-01-31")]
    [InlineData("2027-02-28", "2027-02-01", "2027-02-28")]
    public void Contract_month_is_the_calendar_month_when_the_contract_starts_on_the_first(string today, string start, string end)
    {
        Assert.Equal(new DateRange(D(start), D(end)), MileageBuilder.ContractMonth(D("2026-12-01"), D(today)));
    }

    [Theory]
    [InlineData("2027-02-27", "2027-01-31", "2027-02-27")]
    [InlineData("2027-02-28", "2027-02-28", "2027-03-30")]
    [InlineData("2027-03-30", "2027-02-28", "2027-03-30")]
    [InlineData("2027-03-31", "2027-03-31", "2027-04-29")]
    public void Contract_months_are_counted_from_the_start_day(string today, string start, string end)
    {
        Assert.Equal(new DateRange(D(start), D(end)), MileageBuilder.ContractMonth(D("2027-01-31"), D(today)));
    }

    [Fact]
    public void No_period_before_the_start()
    {
        Assert.Null(MileageBuilder.ContractYear(D("2026-12-01"), D("2026-11-30")));
        Assert.Null(MileageBuilder.ContractMonth(D("2026-12-01"), D("2026-11-30")));
    }

    [Theory]
    [InlineData(15_000, 1_250)]
    [InlineData(10_000, 833)]
    [InlineData(20_010, 1_668)]
    public void Month_gets_a_twelfth_of_the_year(int annual, int month)
    {
        Assert.Equal(month, MileageBuilder.MonthLimitKm(annual));
    }

    [Theory]
    [InlineData(491, 39, false)]
    [InlineData(999, 79, false)]
    [InlineData(1_000, 80, true)]
    [InlineData(1_400, 112, true)]
    public void Percent_is_rounded_down_and_warns_from_the_threshold(int driven, int percent, bool warning)
    {
        var range = new DateRange(D("2026-12-01"), D("2026-12-31"));

        var p = MileageBuilder.Period(range, 1_250, 80, 10_000 + driven, new OdometerReference(D("2026-12-01"), 10_000));

        Assert.Equal(new MileagePeriod(range.Start, range.End, 1_250, driven, percent, warning, D("2026-12-01")), p);
    }

    [Fact]
    public void Odometer_below_the_reference_counts_as_zero()
    {
        var range = new DateRange(D("2026-12-01"), D("2026-12-31"));

        var p = MileageBuilder.Period(range, 1_250, 80, 480, new OdometerReference(D("2026-12-01"), 491));

        Assert.Equal((0, 0, false), (p.DrivenKm, p.Percent, p.Warning));
    }
}

public class AutoPluginMileageTests
{
    // Fixtures: Kilometerstand 491, Fahrzeugmeldung 14.12.2026 18:18 (Berlin).
    private static readonly DateTimeOffset T0 = Utc("2026-12-15T13:39:00Z");
    private readonly ControllableToyotaClient _client = new();
    private readonly InMemorySnapshotStore _history = new();
    private readonly ManualTimeProvider _time = new(T0);
    private readonly CancellationToken _ct = CancellationToken.None;

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);

    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    private static MileageOptions Contract(int? startOdometerKm = 0, int annualLimitKm = 15_000) => new()
    {
        StartDate = D("2026-12-01"),
        AnnualLimitKm = annualLimitKm,
        StartOdometerKm = startOdometerKm,
    };

    private async Task<MileageInfo?> RefreshAndGetMileage(MileageOptions mileage)
    {
        var plugin = new AutoPlugin(
            _client,
            _history,
            Options.Create(new AutoPluginOptions { Mileage = mileage }),
            [],
            _time,
            NullLogger<AutoPlugin>.Instance);
        await plugin.RefreshAsync(_ct);
        return Assert.IsType<AutoDetailData>(await plugin.GetDetailDataAsync(_ct)).Mileage;
    }

    private void Reported(string vehicleTimeUtc, double km) =>
        _history.Items.Add(new TelemetrySnapshot(Utc(vehicleTimeUtc), Utc(vehicleTimeUtc), 50, null, null, km, "none"));

    [Fact]
    public async Task No_mileage_without_a_start_date()
    {
        Assert.Null(await RefreshAndGetMileage(new MileageOptions()));
    }

    [Fact]
    public async Task First_month_and_year_count_from_the_configured_start_odometer()
    {
        var m = await RefreshAndGetMileage(Contract());

        Assert.Equal(new MileageInfo(
            D("2026-12-01"),
            15_000,
            80,
            new MileagePeriod(D("2026-12-01"), D("2027-11-30"), 15_000, 491, 3, false, D("2026-12-01")),
            new MileagePeriod(D("2026-12-01"), D("2026-12-31"), 1_250, 491, 39, false, D("2026-12-01"))), m);
    }

    [Fact]
    public async Task Tile_shows_the_same_mileage_as_the_detail()
    {
        var plugin = new AutoPlugin(
            _client,
            _history,
            Options.Create(new AutoPluginOptions { Mileage = Contract() }),
            [],
            _time,
            NullLogger<AutoPlugin>.Instance);

        await plugin.RefreshAsync(_ct);
        var tile = Assert.IsType<AutoTileData>(await plugin.GetTileDataAsync(_ct));
        var detail = Assert.IsType<AutoDetailData>(await plugin.GetDetailDataAsync(_ct));

        Assert.NotNull(tile.Mileage);
        Assert.Same(detail.Mileage, tile.Mileage);
    }

    [Fact]
    public async Task Bar_turns_red_from_80_percent()
    {
        var m = await RefreshAndGetMileage(Contract(annualLimitKm: 7_200));

        Assert.Equal((600, 81, true), (m!.Month!.LimitKm, m.Month.Percent, m.Month.Warning));
        Assert.Equal((6, false), (m.Year!.Percent, m.Year.Warning));
    }

    [Fact]
    public async Task Later_months_start_at_the_last_report_before_midnight_in_Berlin()
    {
        _time.Now = Utc("2027-01-15T09:00:00Z");
        Reported("2026-12-31T22:59:00Z", 400); // 23:59 Berlin – zählt noch zum Dezember
        Reported("2026-12-31T23:30:00Z", 420); // 00:30 Berlin – schon Januar

        var m = await RefreshAndGetMileage(Contract());

        Assert.Equal(new MileagePeriod(D("2027-01-01"), D("2027-01-31"), 1_250, 91, 7, false, D("2027-01-01")), m!.Month);
        Assert.Equal(491, m.Year!.DrivenKm);
    }

    [Fact]
    public async Task Without_an_earlier_report_counting_starts_at_the_first_report()
    {
        var m = await RefreshAndGetMileage(Contract(startOdometerKm: null));

        // Einziger Eintrag im Verlauf: die Fixture-Meldung vom 14.12. mit 491 km.
        Assert.Equal((0, D("2026-12-14")), (m!.Month!.DrivenKm, m.Month.CountedFrom));
        Assert.Equal((0, D("2026-12-14")), (m.Year!.DrivenKm, m.Year.CountedFrom));
    }

    [Fact]
    public async Task Before_the_start_only_the_contract_is_shown()
    {
        var m = await RefreshAndGetMileage(new MileageOptions { StartDate = D("2027-01-01") });

        Assert.Equal(new MileageInfo(D("2027-01-01"), 15_000, 80, null, null), m);
    }

    [Fact]
    public async Task Without_odometer_there_are_no_periods()
    {
        _client.Failing.Add(ToyotaEndpoint.Telemetry);

        var m = await RefreshAndGetMileage(Contract());

        Assert.Equal((null, null), (m!.Year, m.Month));
    }

    [Fact]
    public async Task History_failure_only_hides_the_affected_period()
    {
        _time.Now = Utc("2027-01-15T09:00:00Z");
        _history.ThrowOnFind = true;

        var m = await RefreshAndGetMileage(Contract());

        Assert.Null(m!.Month);
        Assert.Equal(491, m.Year!.DrivenKm);
    }
}
