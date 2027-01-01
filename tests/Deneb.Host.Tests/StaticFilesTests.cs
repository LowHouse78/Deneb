using Microsoft.AspNetCore.Hosting;

namespace Deneb.Host.Tests;

public class StaticFilesTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/plugin/auto")]
    public async Task Startseite_wird_nie_ungeprueft_aus_dem_Browser_Cache_gezeigt(string path)
    {
        await using var host = TestHost.WithDefaultPlugins();
        var webRoot = Directory.CreateDirectory(Path.Combine(host.DataDir, "wwwroot")).FullName;
        await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), "<!doctype html>");
        await File.WriteAllTextAsync(Path.Combine(webRoot, "main-ABC.js"), "");
        // Production: In der Entwicklung hat das Manifest der statischen Dateien Vorrang vor UseWebRoot.
        await using var factory = host.Factory.WithWebHostBuilder(b => b.UseEnvironment("Production").UseWebRoot(webRoot));
        using var client = factory.CreateClient();

        using var page = await client.GetAsync(path);
        using var script = await client.GetAsync("/main-ABC.js");

        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.True(page.Headers.CacheControl?.NoCache);
        Assert.Null(script.Headers.CacheControl);
    }
}
