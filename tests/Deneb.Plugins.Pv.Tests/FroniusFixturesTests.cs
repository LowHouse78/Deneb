using System.Text.Json;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>
/// Schutz gegen versehentlich eingecheckte Gerätedaten in den Testdaten: Seriennummern, Geräte-IDs und der
/// Anlagenname dürfen nur als Platzhalter vorkommen.
/// </summary>
public class FroniusFixturesTests
{
    private static readonly Dictionary<string, string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Serial"] = "00000000",
        ["UniqueID"] = "000000",
        ["CustomName"] = "Wechselrichter",
    };

    public static TheoryData<string> Files() =>
        [.. Directory.GetFiles(Fixtures.FroniusDirectory, "*.json", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Fixtures.FroniusDirectory, f))];

    [Fact]
    public void Both_systems_have_power_flow_and_inverter_info()
    {
        foreach (var system in new[] { "hybrid", "wr2" })
        {
            foreach (var file in new[] { "GetPowerFlowRealtimeData.json", "GetInverterInfo.json" })
            {
                Assert.True(File.Exists(Path.Combine(Fixtures.FroniusDirectory, system, file)), $"{system}/{file} fehlt");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Contains_only_placeholders_for_device_identifiers(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.FroniusDirectory, file)));

        foreach (var (name, value) in Properties(doc.RootElement))
        {
            if (Placeholders.TryGetValue(name, out var placeholder))
            {
                Assert.Equal(placeholder, value.GetString());
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Archive_nodes_are_named_with_placeholder_serials(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.FroniusDirectory, file)));

        foreach (var (name, _) in Properties(doc.RootElement).Where(p => p.Name.Contains(':')))
        {
            Assert.EndsWith(":00000000", name);
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Contains_no_html_encoded_names(string file)
    {
        // Der Datamanager liefert den Anlagennamen als HTML-Entities ("&#80;&#86;…").
        Assert.DoesNotContain("&#", File.ReadAllText(Path.Combine(Fixtures.FroniusDirectory, file)));
    }

    private static IEnumerable<(string Name, JsonElement Value)> Properties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in element.EnumerateObject())
            {
                yield return (p.Name, p.Value);
                foreach (var inner in Properties(p.Value))
                {
                    yield return inner;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var inner in Properties(item))
                {
                    yield return inner;
                }
            }
        }
    }
}
