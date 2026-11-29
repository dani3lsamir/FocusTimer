using FocusTimer.Core;

namespace FocusTimer.Tests;

public class ShortStopTests
{
    private static (PomodoroEngine e, FakeClock c, List<SessionRecord> log) Make()
    {
        var c = new FakeClock(new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.Zero));
        var e = new PomodoroEngine(c);
        var log = new List<SessionRecord>();
        e.SessionFinished += log.Add;
        return (e, c, log);
    }

    [Fact]
    public void Stop_before_30s_is_discarded()
    {
        var (e, c, log) = Make();
        e.StartFocus("Work", "");
        c.Advance(TimeSpan.FromSeconds(29));
        Assert.True(e.Stop());
        Assert.Equal(Phase.Idle, e.Phase);
        Assert.Empty(log);
    }

    [Fact]
    public void Stop_at_30s_or_more_is_logged()
    {
        var (e, c, log) = Make();
        e.StartFocus("Work", "");
        c.Advance(TimeSpan.FromSeconds(30));
        e.Stop();
        Assert.False(Assert.Single(log).Completed);
    }

    [Fact]
    public void Pause_time_does_not_count_towards_the_30s()
    {
        var (e, c, log) = Make();
        e.StartFocus("Work", "");
        c.Advance(TimeSpan.FromSeconds(10));
        e.Pause();
        c.AdvanceMin(5);
        e.Stop();
        Assert.Empty(log);
    }

    [Fact]
    public void Very_short_interrupted_session_is_not_recovered()
    {
        using var dir = new TempDir();
        var log = new SessionLog(new DataPaths(dir.Path));
        var cps = new CheckpointStore(dir.File("current.json"));
        cps.Save(new ActiveCheckpoint("x", DateTime.Today, DateTime.Today, 25, 0.2, "Work", ""));
        Assert.Null(cps.Recover(log));
        Assert.False(File.Exists(cps.Path));
        Assert.Empty(log.ReadAll());
    }
}
