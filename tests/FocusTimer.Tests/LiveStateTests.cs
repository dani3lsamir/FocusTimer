using FocusTimer.Core;

namespace FocusTimer.Tests;

/// <summary>Reanudar lo que estaba en marcha al reabrir (versión web: recargar la página o pestaña descartada).</summary>
public class LiveStateTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private sealed class Fixture : IDisposable
    {
        public TempDir Dir { get; } = new();
        public FakeClock Clock { get; } = new(T0);
        public List<string> Notes { get; } = [];
        public FocusController C { get; private set; } = null!;
        public Fixture() => Open();

        /// <summary>Abre la app; con <paramref name="resume"/> pasa el estado por JSON, como hace la web.</summary>
        public void Open(LiveState? resume = null)
        {
            var roundTrip = resume is null ? null : LiveState.FromJson(resume.ToJson());
            C = new FocusController(new DataPaths(Dir.Path), Clock, roundTrip);
            C.NotificationRequested += (t, _) => Notes.Add(t);
        }

        /// <summary>Cierra sin Shutdown (pestaña cerrada o descartada) y vuelve a abrir más tarde.</summary>
        public void Reload(TimeSpan closedFor)
        {
            var live = C.CaptureLive();
            Clock.Advance(closedFor);
            Open(live);
            C.Tick();
        }

        public List<SessionRecord> Csv() => new SessionLog(new DataPaths(Dir.Path)).ReadAll();
        public void Dispose() => Dir.Dispose();
    }

    [Fact]
    public void Focus_continues_after_reload_without_logging_it_as_incomplete()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "report");
        f.Clock.AdvanceMin(10); f.C.Tick();

        f.Reload(TimeSpan.FromMinutes(2));

        Assert.Equal(Phase.Focus, f.C.Engine.Phase);
        Assert.Equal(TimeSpan.FromMinutes(13), f.C.Engine.Remaining);
        Assert.Equal("report", f.C.Engine.Task);
        Assert.Equal("", f.C.StartupNote);
        Assert.Empty(f.Csv());

        f.Clock.AdvanceMin(13); f.C.Tick();
        var r = Assert.Single(f.Csv());
        Assert.True(r.Completed);
        Assert.Equal(T0.DateTime, r.Start);
        Assert.Equal("Pomodoro done – take 5 min", Assert.Single(f.Notes));
    }

    [Fact]
    public void Focus_that_ended_while_closed_is_logged_at_its_real_end_and_notified()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "");
        f.Clock.AdvanceMin(5); f.C.Tick();

        f.Reload(TimeSpan.FromMinutes(22)); // terminó 2 min antes de reabrir

        var r = Assert.Single(f.Csv());
        Assert.True(r.Completed);
        Assert.Equal(T0.AddMinutes(25).DateTime, r.End);
        Assert.Equal(Phase.ShortBreak, f.C.Engine.Phase);
        Assert.Equal(TimeSpan.FromMinutes(3), f.C.Engine.Remaining);
        Assert.Equal("Pomodoro done – take 5 min", Assert.Single(f.Notes));
        Assert.False(File.Exists(f.C.Paths.CheckpointJson));
    }

    [Fact]
    public void Paused_focus_stays_paused_with_the_same_time_left()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "");
        f.Clock.AdvanceMin(4); f.C.TogglePause();

        f.Reload(TimeSpan.FromHours(3));

        Assert.True(f.C.Engine.IsPaused);
        Assert.Equal(TimeSpan.FromMinutes(21), f.C.Engine.Remaining);
        f.C.TogglePause();
        f.Clock.AdvanceMin(21); f.C.Tick();
        Assert.True(Assert.Single(f.Csv()).Completed);
    }

    [Fact]
    public void Focus_already_logged_is_not_resumed_or_logged_twice()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "");
        f.Clock.AdvanceMin(10); f.C.Tick();
        var live = f.C.CaptureLive();
        f.C.Stop(); // se registró como incompleta y se borró el checkpoint

        f.Open(live); // un estado viejo (p. ej. otra pestaña) no debe resucitarla
        f.C.Tick();

        Assert.Equal(Phase.Idle, f.C.Engine.Phase);
        Assert.False(Assert.Single(f.Csv()).Completed);
    }

    [Fact]
    public void Without_resume_the_interrupted_focus_is_recovered_as_incomplete_like_on_desktop()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "");
        f.Clock.AdvanceMin(10); f.C.Tick();
        f.Clock.AdvanceMin(1);

        f.Open();

        Assert.Equal(Phase.Idle, f.C.Engine.Phase);
        Assert.False(Assert.Single(f.Csv()).Completed);
        Assert.Contains("Recovered", f.C.StartupNote);
    }

    [Fact]
    public void Break_and_long_break_count_resume()
    {
        using var f = new Fixture();
        f.C.StartFocus("work", "");
        f.Clock.AdvanceMin(25); f.C.Tick();
        f.Clock.AdvanceMin(1);

        f.Reload(TimeSpan.FromMinutes(1));
        Assert.Equal(Phase.ShortBreak, f.C.Engine.Phase);
        Assert.Equal(TimeSpan.FromMinutes(3), f.C.Engine.Remaining);
        Assert.Equal(1, f.C.Engine.CompletedFocusCount); // sembrado desde el CSV de hoy

        f.Reload(TimeSpan.FromMinutes(10)); // el descanso terminó mientras estaba cerrada
        Assert.Equal(Phase.Idle, f.C.Engine.Phase);
        Assert.Contains("Break over", f.Notes);
    }

    [Fact]
    public void Timers_resume_with_their_state_and_finished_ones_notify()
    {
        using var f = new Fixture();
        var eggs = f.C.Timers.Start("Eggs", TimeSpan.FromMinutes(6.5))!;
        var tea = f.C.Timers.Start("Tea", TimeSpan.FromMinutes(3))!;
        var rice = f.C.Timers.Start("Rice", TimeSpan.FromMinutes(15))!;
        f.Clock.AdvanceMin(1);
        f.C.Timers.Pause(rice.Id);

        f.Reload(TimeSpan.FromMinutes(4));

        var items = f.C.Timers.Items;
        Assert.Equal(["Eggs", "Tea", "Rice"], items.Select(c => c.Label));
        Assert.Equal(CountdownState.Running, items[0].State);
        Assert.Equal(TimeSpan.FromMinutes(1.5), f.C.Timers.Remaining(items[0]));
        Assert.Equal(CountdownState.Finished, items[1].State);
        Assert.Equal(CountdownState.Paused, items[2].State);
        Assert.Equal(TimeSpan.FromMinutes(14), f.C.Timers.Remaining(items[2]));
        Assert.Equal(["⏰ Tea – done"], f.Notes);
        _ = eggs; _ = tea;
    }

    [Fact]
    public void Nothing_running_captures_empty_state()
    {
        using var f = new Fixture();
        Assert.True(f.C.CaptureLive().IsEmpty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"Pomodoro\":{\"Phase\":9}}")]
    [InlineData("{\"Pomodoro\":{\"Phase\":1,\"Planned\":\"00:25:00\"}}")]
    [InlineData("{\"Timers\":[{\"Duration\":\"00:05:00\"}]}")]
    public void Damaged_or_invalid_state_starts_with_nothing_running(string json)
    {
        using var f = new Fixture();
        f.Open(LiveState.FromJson(json));
        f.C.Tick();
        Assert.Equal(Phase.Idle, f.C.Engine.Phase);
        Assert.Empty(f.C.Timers.Items);
    }

    [Fact]
    public void Invalid_timers_are_skipped()
    {
        using var f = new Fixture();
        var bad = new LiveState(null,
        [
            new("Zero", TimeSpan.Zero, CountdownState.Running, T0, TimeSpan.Zero),
            new(" ", TimeSpan.FromMinutes(1), CountdownState.Running, T0, TimeSpan.Zero),
            new("Ok", TimeSpan.FromMinutes(1), CountdownState.Running, T0.AddMinutes(1), TimeSpan.Zero),
        ]);
        f.Open(bad);
        Assert.Equal("Ok", Assert.Single(f.C.Timers.Items).Label);
    }
}
