using System.Text.Json;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.StarMessenger;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro.Tests;

public sealed class StarMessengerAstroSourceTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 1];
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deneb-tests", Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new(Times.T0);
    private readonly SqliteAstroStore _store;
    private readonly StarMessengerAstroSource _source;

    public StarMessengerAstroSourceTests()
    {
        _store = NewStore();
        _source = new StarMessengerAstroSource(_store, _time);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private SqliteAstroStore NewStore() =>
        new(Options.Create(new AstroPluginOptions { DatabasePath = "astro.db" }), new TestEnvironment(_dir));

    private static IngestImage Image(DateTimeOffset start, string? target = "M 33") => new()
    {
        ExposureStart = start, ExposureEnd = start.AddSeconds(120), TargetName = target, TargetRa = "01:33:50", TargetDec = "30° 39'",
        Filter = "L", Duration = 120, Hfr = 2.1, Stars = 1500, RmsTotal = 0.5, RmsRa = 0.35, RmsDec = 0.36, Mean = 1400, Median = 1350,
        Min = 800, Max = 65535, StdDev = 130, Mad = 75, Temperature = 4.2, SkyQuality = 20.9, Bortle = 4, FocuserPosition = 12400,
        RotatorPosition = 87.5, RotatorMechPosition = 92.2,
    };

    private Task<bool?> SaveAsync(Guid id, IngestImage image) => _store.SaveImageAsync(id, image, default);

    [Fact]
    public async Task Without_images_there_is_a_snapshot_without_captures()
    {
        var snapshot = await _source.LoadAsync(default);

        Assert.Empty(snapshot!.Captures);
        Assert.False(snapshot.IsLive);
        Assert.Equal(AstroThresholds.None, snapshot.Thresholds);
    }

    [Fact]
    public async Task All_values_survive_a_restart_and_resending_replaces_the_image()
    {
        var id = Guid.NewGuid();
        var start = Times.T0.AddMinutes(-5);
        Assert.True(await SaveAsync(id, Image(start) with { Hfr = 9 }));
        Assert.False(await SaveAsync(id, Image(start)));

        var snapshot = await new StarMessengerAstroSource(NewStore(), _time).LoadAsync(default);

        var capture = Assert.Single(snapshot!.Captures);
        Assert.Equal("M 33", capture.Target);
        Assert.Equal(TestFrames.Frame(capture.Frame.Id, start), capture.Frame);
    }

    [Fact]
    public async Task Missing_values_stay_null()
    {
        await SaveAsync(Guid.NewGuid(), new IngestImage { ExposureStart = Times.T0, ExposureEnd = Times.T0 });

        var (target, frame) = Assert.Single((await _source.LoadAsync(default))!.Captures);

        Assert.Null(target);
        Assert.Null(frame.Hfr);
        Assert.Null(frame.Stars);
        Assert.Null(frame.Filter);
    }

    [Fact]
    public async Task Session_is_live_until_images_stop_even_without_new_data()
    {
        await SaveAsync(Guid.NewGuid(), Image(Times.T0.AddMinutes(-2))); // Ende = T0, 2 min belichtet → läuft bis 19 min danach

        Assert.True((await _source.LoadAsync(default))!.IsLive);
        _time.Now = Times.T0.AddMinutes(19);
        Assert.True((await _source.LoadAsync(default))!.IsLive);
        _time.Now = Times.T0.AddMinutes(20);
        Assert.False((await _source.LoadAsync(default))!.IsLive);
    }

    [Fact]
    public async Task Message_may_arrive_before_its_image()
    {
        var imageId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var message = new IngestMessage
        {
            SentAt = Times.T0, ImageId = imageId, TriggerKind = "condition", Title = "RMS Total über 1,00″", Channels = ["Pushover"],
            Conditions =
            [
                new IngestCondition("RMSTotal", ">", "1.0", 3), new IngestCondition("Filter", "=", "Ha"),
                new IngestCondition("Target", "=", "M 33"), new IngestCondition("Neu", ">", "1"),
            ],
        };
        Assert.True(await _store.SaveMessageAsync(messageId, message, default));
        Assert.False(await _store.SaveMessageAsync(messageId, message, default));
        var withoutImage = Assert.Single((await _source.LoadAsync(default))!.Messages);
        Assert.Null(withoutImage.FrameId);
        Assert.All(withoutImage.Conditions, c => Assert.Null(c.Actual));

        // Der Messwert kommt nur mit dem Bild, die StarMessage verweist darauf.
        await SaveAsync(imageId, Image(Times.T0.AddMinutes(-3)) with { RmsTotal = 1.23, Filter = "Ha", TargetName = "M 33" });
        var snapshot = await _source.LoadAsync(default);

        var stored = Assert.Single(snapshot!.Messages);
        Assert.Equal(Assert.Single(snapshot.Captures).Frame.Id, stored.FrameId);
        Assert.Equal(["pushover"], stored.Channels);
        Assert.Equal(
            [
                new AstroMessageCondition("RMSTotal", ">", "1.0", "1.23", 3), new AstroMessageCondition("Filter", "=", "Ha", "Ha", 1),
                new AstroMessageCondition("Target", "=", "M 33", "M 33", 1), new AstroMessageCondition("Neu", ">", "1", null, 1),
            ],
            stored.Conditions);
    }

    [Fact]
    public async Task Only_the_preview_of_the_last_image_of_each_session_is_kept()
    {
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Assert.False(await _store.SavePreviewAsync(ids[0], "image/jpeg", Jpeg, default)); // Bild noch unbekannt
        await SaveAsync(ids[0], Image(Times.T0.AddHours(-1), "M 31"));
        await SaveAsync(ids[1], Image(Times.T0.AddMinutes(-10)));
        await SaveAsync(ids[2], Image(Times.T0.AddMinutes(-5)));
        foreach (var id in ids)
        {
            Assert.True(await _store.SavePreviewAsync(id, "image/jpeg", Jpeg, default));
        }

        var snapshot = await _source.LoadAsync(default);

        Assert.Equal([snapshot!.Captures[0].Frame.Id, snapshot.Captures[2].Frame.Id], snapshot.Previews.Keys.Order());
        Assert.Equal(Jpeg, snapshot.Previews.Values.First().Data);
        await using var connection = new SqliteConnection($"Data Source={_store.DatabaseFile};Pooling=False");
        await connection.OpenAsync();
        await using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM frame_preview";
        Assert.Equal(2L, await count.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Conditions_are_replaced_and_the_strictest_becomes_the_limit()
    {
        await _store.ReplaceConditionsAsync(
            [new("HFR", ">", "3.5"), new("HFR", ">", "3.0"), new("HFR", "<", "1"), new("RMSTotal", ">", "0.8"), new("Stars", "<", "400"),
             new("Stars", "<", "600"), new("Stars", "<", "viele"), new("Filter", "=", "L")], default);
        Assert.Equal(new AstroThresholds(3.0, 0.8, 600), (await _source.LoadAsync(default))!.Thresholds);

        await _store.ReplaceConditionsAsync([], default);
        Assert.Equal(AstroThresholds.None, (await _source.LoadAsync(default))!.Thresholds);
    }

    [Theory]
    [InlineData("2026-12-17T21:30:00Z", true)]
    [InlineData("2026-12-17T22:30:00.123+01:00", true)]
    [InlineData("2026-12-17T21:30:00", false)]
    [InlineData("2026-12-17", false)]
    [InlineData("gestern", false)]
    public void Instants_need_an_offset(string text, bool valid)
    {
        var json = $$"""{ "exposureStart": "{{text}}" }""";
        if (valid)
        {
            var image = JsonSerializer.Deserialize<IngestImage>(json, JsonSerializerOptions.Web);
            Assert.Equal(TimeSpan.Zero, image!.ExposureStart!.Value.Offset);
            Assert.Equal((21, 30), (image.ExposureStart.Value.Hour, image.ExposureStart.Value.Minute));
        }
        else
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<IngestImage>(json, JsonSerializerOptions.Web));
        }
    }
}
