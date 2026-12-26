using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Deneb.Plugins.Astro.Tests;

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class TestEnvironment(string contentRoot) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Test";
    public string ApplicationName { get; set; } = "Deneb";
    public string ContentRootPath { get; set; } = contentRoot;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal static class Times
{
    /// <summary>Donnerstag, 17.12.2026, 23:30 in Berlin.</summary>
    public static readonly DateTimeOffset T0 = new(2026, 12, 17, 22, 30, 0, TimeSpan.Zero);
}

internal static class TestFrames
{
    public static AstroFrame Frame(int id, DateTimeOffset start) =>
        new(id, start, start.AddSeconds(120), "L", 120, 2.1, 1500, 0.5, 0.35, 0.36, 1400, 1350, 800, 65535,
            130, 75, 4.2, 20.9, 4, 12400, 87.5, 92.2);

    public static AstroSnapshot Snapshot(
        IReadOnlyList<AstroCapture> captures,
        IReadOnlyList<AstroStarMessage>? messages = null,
        bool isLive = false,
        IReadOnlyDictionary<int, AstroPreview>? previews = null) =>
        new(captures, messages ?? [], isLive, AstroThresholds.None, previews ?? new Dictionary<int, AstroPreview>());
}
