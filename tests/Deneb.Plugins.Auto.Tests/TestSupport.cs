using System.Net;
using System.Text;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

internal static class Fixtures
{
    /// <summary>Anonymisierte Toyota-Antworten im Ausgabeordner der Tests.</summary>
    public static string ToyotaDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "toyota");

    public static string Read(ToyotaEndpoint endpoint) =>
        File.ReadAllText(Path.Combine(ToyotaDirectory, FakeToyotaApiClient.FileNameFor(endpoint)));

    public static FakeToyotaApiClient FakeClient(string? fakeDataPath = null, string? contentRoot = null) =>
        new(
            Options.Create(new ToyotaApiOptions { Mode = ToyotaApiMode.Fake, FakeDataPath = fakeDataPath ?? ToyotaDirectory }),
            new TestHostEnvironment(contentRoot ?? AppContext.BaseDirectory));
}

internal sealed class TestHostEnvironment(string contentRoot) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;

    public string ApplicationName { get; set; } = "Deneb.Plugins.Auto.Tests";

    public string ContentRootPath { get; set; } = contentRoot;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;

    public T Get(string? name) => value;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

/// <summary>Beantwortet HTTP-Anfragen ohne Netzwerk und merkt sich, was gesendet wurde.</summary>
internal sealed class StubHttp : HttpMessageHandler, IHttpClientFactory
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    public static StubHttp Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    public List<SentRequest> Requests { get; } = [];

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new SentRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase)));
        return Task.FromResult(_respond(request));
    }
}

internal sealed record SentRequest(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers);
