using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Deneb.Host.Display;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Deneb.Host.Tests;

/// <summary><c>/api/display</c> und die Helligkeit dahinter; statt <c>/sys/class/backlight</c> ein Ordner mit denselben Dateien.</summary>
public sealed class DisplayApiTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string BrightnessFile => Path.Combine(_root, "11-0045", "brightness");

    /// <summary>Erste Zeile: Anders als beim Kernel bleibt in einer normalen Datei der Rest des alten Wertes stehen.</summary>
    private int Brightness => int.Parse(File.ReadLines(BrightnessFile).First());

    private void AddDisplay(int brightness)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(BrightnessFile)!);
        SetBrightness(brightness);
        File.WriteAllText(Path.Combine(_root, "11-0045", "max_brightness"), "255\n");
    }

    private void SetBrightness(int value) => File.WriteAllText(BrightnessFile, $"{value}\n");

    private DisplayBacklight Backlight(string? dimLevel = null) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Display:BacklightPath"] = _root,
            ["Display:DimLevel"] = dimLevel,
        }.Where(p => p.Value is not null)).Build(),
        NullLogger<DisplayBacklight>.Instance);

    [Fact]
    public void Dims_to_the_lowest_visible_level_and_restores_the_previous_brightness()
    {
        AddDisplay(180);
        var backlight = Backlight();

        Assert.True(backlight.Set(DisplayLevel.Dimmed));
        Assert.Equal(3, Brightness);

        Assert.True(backlight.Set(DisplayLevel.Dimmed)); // doppelt schadet nicht
        Assert.True(backlight.Set(DisplayLevel.Normal));
        Assert.Equal(180, Brightness);
    }

    [Fact]
    public void Leaves_a_brightness_alone_that_was_changed_meanwhile()
    {
        AddDisplay(180);
        var backlight = Backlight();
        backlight.Set(DisplayLevel.Dimmed);

        SetBrightness(90);
        backlight.Set(DisplayLevel.Normal);

        Assert.Equal(90, Brightness);
    }

    [Fact]
    public void Slideshow_uses_full_brightness_and_restores_the_previous_one()
    {
        AddDisplay(180);
        var backlight = Backlight();

        Assert.True(backlight.Set(DisplayLevel.Full));
        Assert.Equal(255, Brightness);
        Assert.True(backlight.Set(DisplayLevel.Full)); // doppelt schadet nicht
        Assert.True(backlight.Set(DisplayLevel.Normal));
        Assert.Equal(180, Brightness);
    }

    [Fact]
    public void Switching_between_dimmed_and_full_keeps_the_original_brightness()
    {
        AddDisplay(180);
        var backlight = Backlight();

        backlight.Set(DisplayLevel.Dimmed);
        backlight.Set(DisplayLevel.Full);
        Assert.Equal(255, Brightness);
        backlight.Set(DisplayLevel.Normal);

        Assert.Equal(180, Brightness);
    }

    [Fact]
    public async Task Is_bright_again_after_a_crash_and_on_shutdown()
    {
        AddDisplay(3); // beim Absturz dunkel geblieben
        var backlight = Backlight();
        await backlight.StartAsync(CancellationToken.None);
        Assert.Equal(255, Brightness);

        backlight.Set(DisplayLevel.Dimmed);
        await backlight.StopAsync(CancellationToken.None);
        Assert.Equal(255, Brightness);
    }

    [Fact]
    public void Level_is_configurable_but_never_negative()
    {
        AddDisplay(200);
        Backlight("20").Set(DisplayLevel.Dimmed);
        Assert.Equal(20, Brightness);

        Assert.Throws<InvalidOperationException>(() => Backlight("-1"));
    }

    [Fact]
    public void Does_nothing_without_a_display()
    {
        Assert.False(Backlight().IsAvailable);
        Assert.False(Backlight().Set(DisplayLevel.Dimmed));
    }

    [Fact]
    public async Task Api_reports_and_dims_the_display()
    {
        AddDisplay(255);
        await using var host = TestHost.WithDefaultPlugins(new() { ["Display:BacklightPath"] = _root });

        Assert.True((await host.Client.GetFromJsonAsync<JsonElement>("/api/display")).GetProperty("available").GetBoolean());

        var put = await host.Client.PutAsJsonAsync("/api/display", new { level = "Dimmed" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(3, Brightness);
    }

    [Fact]
    public async Task Api_says_so_when_there_is_no_display()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var put = await host.Client.PutAsJsonAsync("/api/display", new { level = "Dimmed" });
        Assert.False((await put.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("available").GetBoolean());
    }

    private sealed class HasBody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    [Theory]
    [InlineData("192.168.1.20", StatusCodes.Status403Forbidden, 255)]
    [InlineData("127.0.0.1", StatusCodes.Status200OK, 3)]
    [InlineData("::ffff:127.0.0.1", StatusCodes.Status200OK, 3)]
    public async Task Only_the_device_itself_may_dim(string address, int status, int brightness)
    {
        AddDisplay(255);
        await using var host = TestHost.WithDefaultPlugins(new() { ["Display:BacklightPath"] = _root });

        var context = await host.Factory.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse(address);
            c.Request.Method = "PUT";
            c.Request.Path = "/api/display";
            c.Request.ContentType = "application/json";
            var body = Encoding.UTF8.GetBytes("""{"level":"Dimmed"}""");
            c.Features.Set<IHttpRequestBodyDetectionFeature>(new HasBody()); // setzt sonst der Server
            c.Request.ContentLength = body.Length;
            c.Request.Body = new MemoryStream(body);
        });

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(brightness, Brightness);
    }
}
