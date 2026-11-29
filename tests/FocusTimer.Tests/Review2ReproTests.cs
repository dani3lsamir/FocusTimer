using FocusTimer.Core;

namespace FocusTimer.Tests;

public class Review2ReproTests
{
    [Fact]
    public void Row_truncated_inside_quotes_does_not_hide_later_sessions()
    {
        using var dir = new TempDir();
        var path = dir.File("sessions.csv");
        var store = new SessionStore(path);
        store.Append(new SessionRecord("a", new DateTime(2026, 11, 24, 9, 0, 0), new DateTime(2026, 11, 24, 9, 25, 0), 25, 25, "Work", "ok", true));
        File.AppendAllText(path, "id1,2026-11-24 10:00:00,2026-11-24 10:25:00,25,25,Work,\"task with, comma"); // corte dentro de comillas
        store.Append(new SessionRecord("b", new DateTime(2026, 11, 24, 11, 0, 0), new DateTime(2026, 11, 24, 11, 25, 0), 25, 25, "Work", "next", true));
        store.Append(new SessionRecord("c", new DateTime(2026, 11, 24, 12, 0, 0), new DateTime(2026, 11, 24, 12, 25, 0), 25, 25, "Work", "after", true));
        var all = store.ReadAll(out int skipped);
        Assert.Equal(["a", "b", "c"], all.Select(r => r.Id));
        Assert.Equal(1, skipped);
    }

    [Fact]
    public void Engine_state_is_already_updated_when_session_event_fires()
    {
        var c = new FakeClock(new DateTimeOffset(2026, 11, 25, 9, 0, 0, TimeSpan.Zero));
        var e = new PomodoroEngine(c);
        var seen = new List<(Phase, int)>();
        e.SessionFinished += _ => seen.Add((e.Phase, e.CompletedFocusCount));
        e.StartFocus("Work", "");
        c.AdvanceMin(25); e.Tick();
        e.SkipBreak();
        e.StartFocus("Work", "");
        c.AdvanceMin(1); e.Stop();
        Assert.Equal([(Phase.ShortBreak, 1), (Phase.Idle, 1)], seen);
    }

    [Fact]
    public void Throwing_subscriber_does_not_leave_engine_stuck_in_focus()
    {
        var c = new FakeClock(new DateTimeOffset(2026, 11, 25, 9, 0, 0, TimeSpan.Zero));
        var e = new PomodoroEngine(c);
        e.SessionFinished += _ => throw new IOException("disk");
        e.StartFocus("Work", "");
        c.AdvanceMin(1);
        Assert.Throws<IOException>(() => e.Stop());
        Assert.Equal(Phase.Idle, e.Phase);
    }
}
