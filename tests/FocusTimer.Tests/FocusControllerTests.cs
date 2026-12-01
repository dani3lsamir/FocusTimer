using FocusTimer.Core;

namespace FocusTimer.Tests;

public class FocusControllerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private sealed class Fixture : IDisposable
    {
        public TempDir Dir { get; } = new();
        public FakeClock Clock { get; } = new(T0);
        public List<(string Title, string Body)> Notes { get; } = [];
        public List<string> Status { get; } = [];
        public FocusController C { get; private set; } = null!;
        public Fixture() => Open();
        public void Open()
        {
            C = new FocusController(new DataPaths(Dir.Path), Clock);
            C.NotificationRequested += (t, b) => Notes.Add((t, b));
            C.StatusChanged += Status.Add;
        }
        public void Dispose() => Dir.Dispose();
    }

    [Fact]
    public void Full_pomodoro_logs_notifies_and_updates_stats()
    {
        using var f = new Fixture();
        f.C.StartFocus("study", "  chapter 3 ");
        Assert.Equal("study", f.C.Settings.LastCategoryId);
        Assert.Equal("chapter 3", f.C.Settings.RecentTasks[0]);
        Assert.Equal("25 min · focus – FocusTimer", f.C.WindowTitle());
        Assert.Equal((ProgressState.Focus, 1.0), f.C.Progress());

        f.Clock.AdvanceMin(25); f.C.Tick();
        var note = Assert.Single(f.Notes);
        Assert.Equal("Pomodoro done – take 5 min", note.Title);
        Assert.Contains("1 / 8 pomodoros today", note.Body);
        Assert.Equal(ProgressState.Break, f.C.Progress().State);
        var r = Assert.Single(f.C.Log.Main.ReadAll());
        Assert.Equal("Study", r.Category);
        Assert.Equal(1, f.C.ComputeStats().Today.CompletedPomodoros);
    }

    [Fact]
    public void Sleeping_through_focus_and_break_gives_one_notification()
    {
        using var f = new Fixture();
        f.C.StartFocus(null, "");
        f.Clock.AdvanceMin(180);
        f.C.Tick();
        Assert.Equal("Break over", Assert.Single(f.Notes).Title);
    }

    [Fact]
    public void Checkpoint_every_30s_but_not_while_paused_and_recovered_on_reopen()
    {
        using var f = new Fixture();
        f.C.StartFocus(null, "x");
        f.Clock.AdvanceMin(3); f.C.Tick();
        var cp = f.C.Paths.CheckpointJson;
        Assert.True(File.Exists(cp));
        f.C.TogglePause();
        var stamp = File.GetLastWriteTimeUtc(cp);
        f.Clock.AdvanceMin(5); f.C.Tick();
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(cp));

        f.Open(); // "crash" y reapertura: el checkpoint se registra como incompleto
        Assert.Contains("Recovered an interrupted pomodoro", f.C.StartupNote);
        var r = Assert.Single(f.C.Records);
        Assert.False(r.Completed);
        Assert.Equal(3, r.ActualMin);
    }

    [Fact]
    public void Reopening_same_day_keeps_long_break_cycle()
    {
        using var f = new Fixture();
        for (int i = 0; i < 3; i++)
        {
            f.C.StartFocus(null, ""); f.Clock.AdvanceMin(25); f.C.Tick(); f.C.SkipBreak();
        }
        f.C.Shutdown();
        f.Open();
        f.C.StartFocus(null, ""); f.Clock.AdvanceMin(25); f.C.Tick();
        Assert.Equal(Phase.LongBreak, f.C.Engine.Phase);
    }

    [Fact]
    public void Timer_finish_notifies_and_title_shows_next_timer()
    {
        using var f = new Fixture();
        f.C.Timers.Start("Eggs", TimeSpan.FromMinutes(6));
        f.C.Timers.Start("Tea", TimeSpan.FromMinutes(3));
        Assert.True(f.C.NeedsFastTick);
        Assert.Equal("Tea 3:00 (+1) – FocusTimer", f.C.WindowTitle());
        f.Clock.AdvanceMin(3); f.C.Tick();
        Assert.Equal("⏰ Tea – done", Assert.Single(f.Notes).Title);
        Assert.Equal(ProgressState.Focus, f.C.Progress().State);
    }

    [Fact]
    public void Close_question_and_shutdown()
    {
        using var f = new Fixture();
        Assert.Null(f.C.CloseQuestion());
        f.C.StartFocus(null, "");
        Assert.Contains("pomodoro is running", f.C.CloseQuestion());
        f.Clock.AdvanceMin(10);
        f.C.Shutdown();
        Assert.False(Assert.Single(f.C.Log.Main.ReadAll()).Completed);
        Assert.True(File.Exists(f.C.Paths.SettingsJson));
    }

    [Fact]
    public void Day_rollover_raises_stats_changed()
    {
        using var f = new Fixture();
        int changed = 0;
        f.C.StatsChanged += () => changed++;
        f.Clock.Advance(TimeSpan.FromHours(16)); // pasa la medianoche
        f.C.Tick();
        Assert.Equal(1, changed);
    }
}
