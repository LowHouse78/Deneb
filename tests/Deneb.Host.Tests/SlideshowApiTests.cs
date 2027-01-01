using System.Net;
using System.Net.Http.Json;
using Deneb.Host.Display;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace Deneb.Host.Tests;

/// <summary><c>/api/slideshow</c>: Bilder aus einem Ordner, nur für das Gerät selbst.</summary>
public sealed class SlideshowApiTests
{
    private static readonly byte[] Content = [1, 2, 3];

    private static void AddFile(TestHost host, string name)
    {
        var path = Path.Combine(host.DataDir, "bilder", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Content);
    }

    private static string ImageUrl(string name) => $"/api/slideshow/image?name={Uri.EscapeDataString(name)}";

    [Fact]
    public async Task Lists_images_including_subfolders_and_ignores_other_files()
    {
        await using var host = TestHost.WithDefaultPlugins();
        AddFile(host, "b.JPG");
        AddFile(host, "a.png");
        AddFile(host, "Urlaub/Straße & Meer 100%.webp");
        AddFile(host, "notizen.txt");
        AddFile(host, "bild.svg");
        AddFile(host, "iphone.heic");

        Assert.Equal(["Urlaub/Straße & Meer 100%.webp", "a.png", "b.JPG"],
            (await host.Client.GetFromJsonAsync<string[]>("/api/slideshow/images"))!);

        var status = await host.Client.GetFromJsonAsync<SlideshowStatus>("/api/slideshow");
        Assert.Equal(new SlideshowStatus(Path.Combine(host.DataDir, "bilder"), 3), status);
    }

    [Fact]
    public async Task Delivers_an_image_without_caching()
    {
        await using var host = TestHost.WithDefaultPlugins();
        AddFile(host, "Urlaub/Straße & Meer 100%.webp");

        var response = await host.Client.GetAsync(ImageUrl("Urlaub/Straße & Meer 100%.webp"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(Content, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("fehlt.jpg")]
    [InlineData("notizen.txt")]
    [InlineData("../geheim.jpg")]
    [InlineData("Urlaub/../a.jpg")]
    [InlineData("")]
    public async Task Delivers_nothing_but_listed_images(string name)
    {
        await using var host = TestHost.WithDefaultPlugins();
        AddFile(host, "a.jpg");
        AddFile(host, "Urlaub/b.jpg");
        AddFile(host, "notizen.txt");
        AddFile(host, "../geheim.jpg");

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync(ImageUrl(name))).StatusCode);
    }

    [Fact]
    public async Task Is_empty_without_the_folder()
    {
        await using var host = TestHost.WithDefaultPlugins();

        Assert.Empty((await host.Client.GetFromJsonAsync<string[]>("/api/slideshow/images"))!);
        Assert.Equal(0, (await host.Client.GetFromJsonAsync<SlideshowStatus>("/api/slideshow"))!.Count);
    }

    [Theory]
    [InlineData("192.168.1.20", "/api/slideshow", StatusCodes.Status200OK)]
    [InlineData("192.168.1.20", "/api/slideshow/images", StatusCodes.Status403Forbidden)]
    [InlineData("192.168.1.20", "/api/slideshow/image", StatusCodes.Status403Forbidden)]
    [InlineData("127.0.0.1", "/api/slideshow/images", StatusCodes.Status200OK)]
    [InlineData("127.0.0.1", "/api/slideshow/image", StatusCodes.Status200OK)]
    public async Task Only_the_device_itself_gets_the_images(string address, string path, int status)
    {
        await using var host = TestHost.WithDefaultPlugins();
        AddFile(host, "a.jpg");

        var context = await host.Factory.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse(address);
            c.Request.Method = "GET";
            c.Request.Path = path;
            c.Request.QueryString = new QueryString("?name=a.jpg");
        });

        Assert.Equal(status, context.Response.StatusCode);
    }
}
