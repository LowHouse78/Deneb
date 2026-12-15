using System.Text.Json;
using System.Text.RegularExpressions;
using Deneb.Plugins.Auto.Toyota;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>
/// Schutz gegen versehentlich eingecheckte personenbezogene Daten in den Testdaten:
/// keine gültige VIN, nur Platzhalter-Koordinaten und -Händler.
/// </summary>
public partial class ToyotaFixturesTests
{
    public static TheoryData<string> Files() => [.. Directory.GetFiles(Fixtures.ToyotaDirectory, "*.json").Select(f => Path.GetFileName(f))];

    [Fact]
    public void Every_endpoint_has_a_fixture()
    {
        foreach (var endpoint in Enum.GetValues<ToyotaEndpoint>())
        {
            Assert.True(
                File.Exists(Path.Combine(Fixtures.ToyotaDirectory, FakeToyotaApiClient.FileNameFor(endpoint))),
                $"Fixture für {endpoint} fehlt");
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Contains_no_valid_vin(string file)
    {
        var text = File.ReadAllText(Path.Combine(Fixtures.ToyotaDirectory, file));

        // VINs bestehen aus 17 Zeichen ohne I, O, Q. Der Platzhalter "VIN00000000000000" passt bewusst nicht.
        Assert.DoesNotMatch(VinPattern(), text);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Contains_only_placeholder_location_and_dealer(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures.ToyotaDirectory, file)));

        foreach (var (name, value) in Properties(doc.RootElement))
        {
            switch (name)
            {
                case "latitude":
                    Assert.Equal(50.0, value.GetDouble());
                    break;
                case "longitude":
                    Assert.Equal(8.0, value.GetDouble());
                    break;
                case "serviceProvider" when value.ValueKind == JsonValueKind.String:
                    Assert.Equal("Autohaus Muster GmbH", value.GetString());
                    break;
            }
        }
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

    [GeneratedRegex(@"\b[A-HJ-NPR-Z0-9]{17}\b")]
    private static partial Regex VinPattern();
}
