using System.Text.Json;
using Deneb.Host.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Deneb.Host.Tests;

/// <summary>Unverschlüsselter Speicher der Anzeige-Einstellungen (ein JSON-Objekt je Plugin).</summary>
public sealed class PluginPreferencesStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private string FilePath => Path.Combine(_dir, "data", "preferences.json");

    private PluginPreferencesStore Create(string? path = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Settings:PreferencesPath"] = path })
            .Build();
        return new PluginPreferencesStore(config, new Environment(_dir), NullLogger<PluginPreferencesStore>.Instance);
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Defaults_to_data_preferences_json_below_the_content_root()
    {
        var store = Create();

        Assert.Equal(Path.GetFullPath(FilePath), store.FilePath);
        Assert.Null(store.Get("astro"));
        Assert.False(File.Exists(store.FilePath));
    }

    [Fact]
    public void Keeps_one_object_per_plugin_across_restarts()
    {
        var store = Create();
        store.Set("astro", Json("""{ "compare": true, "rmsMax": 0.8, "panels": { "rotator": false } }"""));
        store.Set("pv", Json("""{ "x": 1 }"""));
        store.Set("astro", Json("""{ "compare": false }"""));

        var reopened = Create();

        Assert.Equal("""{"compare":false}""", JsonSerializer.Serialize(reopened.Get("ASTRO")));
        Assert.Equal("""{"x":1}""", JsonSerializer.Serialize(reopened.Get("pv")));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Accepts_only_objects()
    {
        var store = Create();

        Assert.Throws<ArgumentException>(() => store.Set("astro", Json("[1, 2]")));
        Assert.Null(store.Get("astro"));
    }

    [Fact]
    public void Unreadable_file_starts_empty_and_is_kept_aside_on_the_next_save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ kaputt");

        var store = Create();
        Assert.Null(store.Get("astro"));

        store.Set("astro", Json("""{ "markers": false }"""));

        Assert.Equal("{ kaputt", File.ReadAllText(FilePath + ".unreadable"));
        Assert.Equal("""{"markers":false}""", JsonSerializer.Serialize(Create().Get("astro")));
    }

    private sealed class Environment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";

        public string ApplicationName { get; set; } = "Deneb.Host";

        public string ContentRootPath { get; set; } = root;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
