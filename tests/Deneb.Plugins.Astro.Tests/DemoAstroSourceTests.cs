using System.Text;
using Deneb.Plugins.Astro.Demo;
using Deneb.Plugins.Astro.Mapping;
using Deneb.Plugins.Astro.Model;

namespace Deneb.Plugins.Astro.Tests;

public class DemoAstroSourceTests
{
    private readonly ManualTimeProvider _time = new(Times.T0);

    [Fact]
    public async Task Starts_with_100_frames_the_last_ending_now()
    {
        var source = new DemoAstroSource(_time);

        var snapshot = await source.LoadAsync(CancellationToken.None);

        var current = AstroSessionSplitter.Split(snapshot)[^1];
        Assert.Equal(AstroSourceKind.Demo, source.Kind);
        Assert.Equal(DemoAstroSource.InitialFrames, current.Frames.Count);
        Assert.Equal(Times.T0, current.Frames[^1].ExposureEnd);
        Assert.Equal("M 33", current.Target);
        Assert.True(current.IsLive);
        Assert.Equal(Enumerable.Range(1, 100), current.Frames.Select(f => f.Id));
        Assert.Equal(["L", "R", "G"], current.Frames.Select(f => f.Filter).Distinct());
        Assert.Equal(new AstroThresholds(3.0, 1.0, 600), snapshot!.Thresholds);
    }

    [Fact]
    public async Task Further_frames_follow_in_real_time_until_the_night_ends()
    {
        var source = new DemoAstroSource(_time);

        _time.Now = Times.T0.AddMinutes(10);
        var later = AstroSessionSplitter.Split(await source.LoadAsync(CancellationToken.None))[^1];
        Assert.InRange(later.Frames.Count, 101, 106);
        Assert.All(later.Frames, f => Assert.True(f.ExposureEnd <= _time.Now));

        _time.Now = Times.T0.AddHours(12);
        var done = AstroSessionSplitter.Split(await source.LoadAsync(CancellationToken.None))[^1];
        Assert.Equal(174, done.Frames.Count);
        Assert.False(done.IsLive);
        Assert.Equal(["L", "R", "G", "B", "Ha"], done.Frames.Select(f => f.Filter).Distinct());
    }

    [Fact]
    public async Task Messages_belong_to_finished_frames()
    {
        var snapshot = await new DemoAstroSource(_time).LoadAsync(CancellationToken.None);
        var current = AstroSessionSplitter.Split(snapshot)[^1];

        Assert.All(current.Messages, m => Assert.InRange(m.FrameId!.Value, 1, 100));
        Assert.Equal([40, 80], current.Messages.Where(m => m.TriggerKind == "exposures").Select(m => m.FrameId!.Value));

        // Windböe um Bild 37: RMS Total 3× in Folge über 1,0″
        var wind = Assert.Single(current.Messages, m => m.TriggerKind == "condition");
        var condition = Assert.Single(wind.Conditions);
        Assert.Equal(("RMSTotal", ">", "1.0", 3), (condition.Parameter, condition.Operator, condition.Value, condition.ConsecutiveCount));
        var frame = current.Frames.Single(f => f.Id == wind.FrameId);
        Assert.Equal(frame.RmsTotal!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), condition.Actual);
        Assert.Equal(frame.ExposureEnd.AddSeconds(2), wind.SentAt);
        Assert.Equal(["pushover"], wind.Channels);
    }

    [Theory]
    [InlineData(17, 22, 30)] // 23:30 in Berlin
    [InlineData(18, 7, 0)] // 08:00: Die Bilder begannen in der Nacht davor
    [InlineData(18, 11, 30)] // kurz nach Mittag
    public async Task Earlier_sessions_show_pause_target_change_and_long_gap(int day, int hour, int minute)
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.Zero));

        var snapshot = await new DemoAstroSource(time).LoadAsync(CancellationToken.None);
        var sessions = AstroSessionSplitter.Split(snapshot);

        Assert.Equal(["M 45", "M 31", "M 31", "NGC 7000", "M 42", "M 33", "M 33"], sessions.Select(s => s.Target));
        Assert.Equal([45, 45, 70, 36, 80, 174, 100], sessions.Select(s => s.Frames.Count));
        Assert.Equal(snapshot!.Captures.Count, snapshot.Captures.Select(c => c.Frame.Id).Distinct().Count());
        // Technische Pause innerhalb der Session von NGC 7000
        var paused = sessions[3].Frames;
        Assert.InRange(paused[20].ExposureStart - paused[19].ExposureEnd, TimeSpan.FromMinutes(100), TimeSpan.FromHours(4));
        Assert.All(sessions, s => Assert.True(snapshot.Previews.ContainsKey(s.Frames[^1].Id)));
        Assert.All(sessions, s => Assert.All(s.Messages, m => Assert.Contains(s.Frames, f => f.Id == m.FrameId)));
    }

    [Fact]
    public async Task Preview_is_an_svg_star_field_of_the_last_frame()
    {
        var snapshot = await new DemoAstroSource(_time).LoadAsync(CancellationToken.None);

        var preview = snapshot!.Previews[DemoAstroSource.InitialFrames];
        Assert.Equal("image/svg+xml", preview.MimeType);
        Assert.StartsWith("<svg", Encoding.UTF8.GetString(preview.Data), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Same_start_time_gives_the_same_night()
    {
        var a = AstroSessionSplitter.Split(await new DemoAstroSource(_time).LoadAsync(CancellationToken.None))[^1];
        var b = AstroSessionSplitter.Split(await new DemoAstroSource(_time).LoadAsync(CancellationToken.None))[^1];

        Assert.Equal(a.Frames, b.Frames);
    }

    [Fact]
    public void Wind_gust_and_cloud_show_up_in_the_values()
    {
        var night = DemoNightGenerator.Generate(987654321, DemoNightGenerator.DefaultPlan);

        Assert.True(night.Frames[36].Rms > 1.2, "Windböe um Bild 37");
        Assert.True(night.Frames[103].Hfr > 3.0, "Wolke um Bild 104");
        Assert.True(night.Frames[103].Stars < night.Frames[90].Stars / 2);
        Assert.Contains(night.Messages, m => m.Conditions.Any(c => c.Parameter == "HFR"));
    }
}
