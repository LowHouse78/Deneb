using Deneb.Plugins.Astro.Mapping;
using Deneb.Plugins.Astro.Model;
using Deneb.Plugins.Astro.Source;

namespace Deneb.Plugins.Astro.Tests;

public class AstroSessionSplitterTests
{
    /// <summary>Bild von 2 min, das <paramref name="minutes"/> nach T0 (23:30 in Berlin) beginnt.</summary>
    private static AstroCapture At(int id, double minutes, string? target = "M 33") =>
        new(target, TestFrames.Frame(id, Times.T0.AddMinutes(minutes)));

    private static IReadOnlyList<AstroSession> Split(AstroCapture[] captures, AstroStarMessage[]? messages = null, bool isLive = false) =>
        AstroSessionSplitter.Split(TestFrames.Snapshot(captures, messages, isLive));

    private static int[][] Ids(IReadOnlyList<AstroSession> sessions) =>
        [.. sessions.Select(s => s.Frames.Select(f => f.Id).ToArray())];

    [Fact]
    public void Without_captures_there_is_no_session()
    {
        Assert.Empty(AstroSessionSplitter.Split(null));
        Assert.Empty(Split([]));
    }

    [Fact]
    public void Midnight_does_not_split_a_session()
    {
        var session = Assert.Single(Split([At(1, 0), At(2, 25), At(3, 40)]));

        Assert.Equal([1, 2, 3], session.Frames.Select(f => f.Id));
        Assert.Equal("20261217T223000Z", session.Id);
    }

    [Theory]
    [InlineData(242, 1)] // Bild 1 endet nach 2 min → Lücke genau 4 h: noch dieselbe Session
    [InlineData(242.1, 2)]
    public void Only_a_gap_of_more_than_four_hours_splits(double secondStart, int sessions)
    {
        Assert.Equal(sessions, Split([At(1, 0), At(2, secondStart)]).Count);
    }

    [Fact]
    public void Several_shorter_pauses_stay_in_one_session()
    {
        Assert.Single(Split([At(1, 0), At(2, 200), At(3, 400), At(4, 600)]));
    }

    [Fact]
    public void A_new_target_starts_a_new_session_even_without_a_gap()
    {
        var sessions = Split([At(1, 0, "M 31"), At(2, 3, "M 31"), At(3, 6, "M 33"), At(4, 9, "M 31")]);

        Assert.Equal([[1, 2], [3], [4]], Ids(sessions));
        Assert.Equal(["M 31", "M 33", "M 31"], sessions.Select(s => s.Target));
    }

    [Fact]
    public void A_missing_target_name_is_not_a_new_target()
    {
        var sessions = Split([At(1, 0, null), At(2, 3, "M 33"), At(3, 6, " "), At(4, 9, "M 31")]);

        Assert.Equal([[1, 2, 3], [4]], Ids(sessions));
        Assert.Equal(["M 33", "M 31"], sessions.Select(s => s.Target));
    }

    [Fact]
    public void Unordered_captures_are_sorted_and_only_the_newest_session_is_live()
    {
        var sessions = Split([At(3, 1000), At(1, 0), At(2, 3)], isLive: true);

        Assert.Equal([[1, 2], [3]], Ids(sessions));
        Assert.Equal([false, true], sessions.Select(s => s.IsLive));
    }

    [Fact]
    public void Messages_follow_their_frame_or_else_their_time()
    {
        static AstroStarMessage Message(string title, double minutes, int? frameId) =>
            new(Times.T0.AddMinutes(minutes), frameId, "instruction", title, null, [], true, []);

        var sessions = Split(
            [At(1, 0), At(2, 1000)],
            [Message("Bild 1, spät gesendet", 1001, 1), Message("ohne Bild", 1002, null), Message("Bild unbekannt", 5, 99), Message("vor allem", -5, null)]);

        Assert.Equal(["vor allem", "Bild unbekannt", "Bild 1, spät gesendet"], sessions[0].Messages.Select(m => m.Title));
        Assert.Equal(["ohne Bild"], sessions[1].Messages.Select(m => m.Title));
    }
}
