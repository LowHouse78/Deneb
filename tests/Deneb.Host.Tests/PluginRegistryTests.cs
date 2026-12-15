using Deneb.Host.Plugins;
using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Tests;

public class PluginRegistryTests
{
    [Fact]
    public void Keeps_registration_order()
    {
        var registry = new PluginRegistry([new TestPlugin("b"), new TestPlugin("a"), new TestPlugin("c")]);

        Assert.Equal(["b", "a", "c"], registry.Plugins.Select(p => p.Id));
    }

    [Fact]
    public void Rejects_duplicate_ids()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new PluginRegistry([new TestPlugin("auto"), new TestPlugin("auto")]));

        Assert.Contains("'auto'", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Auto")]
    [InlineData("mein plugin")]
    [InlineData("-auto")]
    [InlineData("auto/detail")]
    public void Rejects_ids_that_are_not_url_safe(string id)
    {
        Assert.Throws<InvalidOperationException>(() => new PluginRegistry([new TestPlugin(id)]));
    }

    [Fact]
    public void Rejects_missing_name()
    {
        Assert.Throws<InvalidOperationException>(() => new PluginRegistry([new TestPlugin("x", name: " ")]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(60 * 60 * 25)]
    public void Rejects_poll_interval_out_of_range(int seconds)
    {
        Assert.Throws<InvalidOperationException>(() =>
            new PluginRegistry([new TestPlugin("x", pollInterval: TimeSpan.FromSeconds(seconds))]));
    }

    [Fact]
    public void Status_starts_empty()
    {
        var registry = new PluginRegistry([new TestPlugin("x")]);

        Assert.Equal(PluginStatus.Initial, registry.GetStatus("x"));
    }

    [Fact]
    public void Failure_keeps_time_of_last_successful_refresh()
    {
        var registry = new PluginRegistry([new TestPlugin("x")]);
        var ok = new DateTimeOffset(2026, 12, 15, 13, 39, 0, TimeSpan.Zero);
        var failed = ok.AddMinutes(15);

        registry.RecordSuccess("x", ok);
        registry.RecordFailure("x", failed, "Timeout");

        Assert.Equal(new PluginStatus(LastRefresh: ok, LastAttempt: failed, LastError: "Timeout"), registry.GetStatus("x"));
    }

    [Fact]
    public void Success_clears_previous_error()
    {
        var registry = new PluginRegistry([new TestPlugin("x")]);
        var t = new DateTimeOffset(2026, 12, 15, 13, 39, 0, TimeSpan.Zero);

        registry.RecordFailure("x", t, "Timeout");
        registry.RecordSuccess("x", t.AddMinutes(1));

        Assert.Null(registry.GetStatus("x").LastError);
    }

    [Fact]
    public void TryGet_is_case_sensitive()
    {
        var registry = new PluginRegistry([new TestPlugin("auto", TileSize.Large2x2)]);

        Assert.True(registry.TryGet("auto", out _));
        Assert.False(registry.TryGet("Auto", out _));
    }
}
