using System.Net;
using System.Net.Http.Json;
using System.Text;
using Deneb.Host.Power;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deneb.Host.Tests;

/// <summary><c>/api/power</c>; statt <c>systemctl</c> eine Attrappe, damit kein Test den Rechner ausschaltet.</summary>
public sealed class PowerApiTests
{
    private sealed class FakePowerOff(bool succeeds = true) : IPowerOff
    {
        public int Calls { get; private set; }

        public Task<bool> PowerOffAsync(CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(succeeds);
        }
    }

    private static TestHost Host(FakePowerOff power, bool allowed = true) => TestHost.WithDefaultPlugins(
        allowed ? new() { ["Power:AllowPowerOff"] = "true" } : null,
        services => services.Replace(ServiceDescriptor.Singleton<IPowerOff>(power)));

    [Fact]
    public async Task Powers_off_after_confirmation()
    {
        var power = new FakePowerOff();
        await using var host = Host(power);

        Assert.Equal(new PowerStatus(true, true), await host.Client.GetFromJsonAsync<PowerStatus>("/api/power"));
        Assert.Equal(HttpStatusCode.BadRequest, (await host.Client.PostAsJsonAsync("/api/power/off", new { })).StatusCode);
        Assert.Equal(0, power.Calls);

        Assert.Equal(HttpStatusCode.Accepted, (await host.Client.PostAsJsonAsync("/api/power/off", new { confirm = true })).StatusCode);
        Assert.Equal(1, power.Calls);
    }

    [Fact]
    public async Task Is_off_by_default()
    {
        var power = new FakePowerOff();
        await using var host = Host(power, allowed: false);

        Assert.False((await host.Client.GetFromJsonAsync<PowerStatus>("/api/power"))!.Enabled);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.PostAsJsonAsync("/api/power/off", new { confirm = true })).StatusCode);
        Assert.Equal(0, power.Calls);
    }

    [Fact]
    public async Task Ignores_forms_of_foreign_websites()
    {
        var power = new FakePowerOff();
        await using var host = Host(power);

        var form = new FormUrlEncodedContent([new("confirm", "true")]);
        Assert.False((await host.Client.PostAsync("/api/power/off", form)).IsSuccessStatusCode);
        Assert.Equal(0, power.Calls);
    }

    [Fact]
    public async Task Reports_a_refusal()
    {
        await using var host = Host(new FakePowerOff(succeeds: false));

        var response = await host.Client.PostAsJsonAsync("/api/power/off", new { confirm = true });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    private sealed class HasBody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    [Theory]
    [InlineData("192.168.1.20", StatusCodes.Status403Forbidden, 0)]
    [InlineData("127.0.0.1", StatusCodes.Status202Accepted, 1)]
    public async Task Only_the_device_itself_may_power_off(string address, int status, int calls)
    {
        var power = new FakePowerOff();
        await using var host = Host(power);

        var context = await host.Factory.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse(address);
            c.Request.Method = "POST";
            c.Request.Path = "/api/power/off";
            c.Request.ContentType = "application/json";
            var body = Encoding.UTF8.GetBytes("""{"confirm":true}""");
            c.Features.Set<IHttpRequestBodyDetectionFeature>(new HasBody()); // setzt sonst der Server
            c.Request.ContentLength = body.Length;
            c.Request.Body = new MemoryStream(body);
        });

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(calls, power.Calls);
    }
}
