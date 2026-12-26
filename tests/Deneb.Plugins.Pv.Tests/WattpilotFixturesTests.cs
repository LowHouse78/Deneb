using System.Text.Json;
using System.Text.RegularExpressions;
using Deneb.Plugins.Pv.Wattpilot;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>
/// Erfundene Wattpilot-Nachrichten: keine Seriennummer, keine Netzwerkdaten (WLAN-Name, Adressen), nur die Werte, die
/// das Plugin liest. Ein echter Status enthält weit mehr (u. a. WLAN, Standort, Zeitzone) – der gehört nicht hierher.
/// </summary>
public class WattpilotFixturesTests
{
    private static readonly HashSet<string> HelloKeys =
        ["type", "serial", "hostname", "friendly_name", "manufacturer", "devicetype", "version", "protocol", "secured"];

    private static readonly HashSet<string> StatusKeys = ["car", "alw", "acu", "amp", "lmo", "err", "wh", "eto", "nrg", "fwv"];

    private static JsonElement Read(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.WattpilotDirectory, file))).RootElement;

    [Fact]
    public void Hello_has_only_placeholders()
    {
        var hello = Read("hello.json");

        Assert.Subset(HelloKeys, hello.EnumerateObject().Select(p => p.Name).ToHashSet());
        Assert.Equal("00000000", hello.GetProperty("serial").GetString());
        Assert.Equal("Wallbox", hello.GetProperty("friendly_name").GetString());
    }

    [Fact]
    public void Status_has_only_the_values_the_plugin_reads()
    {
        var status = Read("fullStatus.json").GetProperty("status");

        Assert.Subset(StatusKeys, status.EnumerateObject().Select(p => p.Name).ToHashSet());
    }

    [Theory]
    [InlineData("hello.json")]
    [InlineData("fullStatus.json")]
    public void Contains_no_network_addresses(string file)
    {
        var text = File.ReadAllText(Path.Combine(Fixtures.WattpilotDirectory, file));

        Assert.DoesNotMatch(new Regex(@"\b\d{1,3}(\.\d{1,3}){3}\b"), text);
        Assert.DoesNotMatch(new Regex("([0-9a-f]{2}:){5}[0-9a-f]{2}", RegexOptions.IgnoreCase), text);
    }

    [Fact]
    public void Fake_source_reads_the_fixtures_on_every_access()
    {
        var time = new ManualTimeProvider(Fixtures.Utc("2026-12-17T09:00:00Z"));
        var source = new FakeWattpilotSource(
            Options.Create(new WattpilotOptions { FakeDataPath = "Fixtures/wattpilot" }), new TestHostEnvironment(AppContext.BaseDirectory), time);

        var state = source.Current;

        Assert.Equal((WattpilotLink.Connected, "wattpilot", "40.7"), (state.Link, state.DeviceType, state.Firmware));
        Assert.Equal((3, 0.0, 8420.5, 412300.0, 4), (state.Status!.CarState, state.Status.PowerW, state.Status.SessionWh, state.Status.TotalWh, state.Status.LogicMode));
        Assert.Equal(time.Now, state.UpdatedAt);
    }

    [Fact]
    public void Fake_source_without_folder_is_not_configured_and_missing_files_disconnect()
    {
        var env = new TestHostEnvironment(AppContext.BaseDirectory);

        var none = new FakeWattpilotSource(Options.Create(new WattpilotOptions()), env, TimeProvider.System);
        var missing = new FakeWattpilotSource(Options.Create(new WattpilotOptions { FakeDataPath = "gibt-es-nicht" }), env, TimeProvider.System);

        Assert.Equal(WattpilotLink.NotConfigured, none.Current.Link);
        Assert.Equal(WattpilotLink.Disconnected, missing.Current.Link);
        Assert.NotNull(missing.Current.LastError);
    }
}
