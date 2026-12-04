using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using FocusTimer.Core;

[assembly: SupportedOSPlatform("browser")]

namespace FocusTimer.Web;

/// <summary>
/// API que llama la página (wwwroot/main.js). Cada acción devuelve el estado completo en JSON.
/// Toda la lógica es la de <see cref="FocusController"/>, la misma que en Windows y Linux.
/// </summary>
public static partial class WebApp
{
    private static readonly string[] DayNames = ["M", "T", "W", "T", "F", "S", "S"];
    private static readonly int[] QuickMinutes = [3, 5, 10];

    private static readonly DataPaths Paths = new("/focustimer");
    private static FocusController _c = null!;
    private static readonly List<NoticeView> Notices = [];
    private static string _status = "";
    private static bool _statsDirty = true;

    public static void Main() { }

    // ------------------------------------------------------------------ ciclo

    [JSExport]
    public static string Init()
    {
        Storage.Load(Paths);
        Open(Storage.LoadLive());
        _status = _c.StartupNote;
        return Run(() => _c.Tick()); // cierra lo que venció mientras la pestaña estaba cerrada (y avisa)
    }

    [JSExport] public static string Tick() => Run(() => _c.Tick());
    [JSExport] public static string State(bool withStats) { _statsDirty |= withStats; return Run(() => { }); }

    /// <summary>Pregunta antes de cerrar la pestaña, o null. Al reabrir, todo sigue donde estaba.</summary>
    [JSExport] public static string? CloseQuestion() => _c.Engine.Phase != Phase.Idle || _c.Timers.AnyActive ? "running" : null;

    // ------------------------------------------------------------------ pomodoro

    [JSExport]
    public static string Start(string categoryId, string task) => Run(() =>
    {
        _c.StartFocus(categoryId, task);
        _statsDirty = true; // tareas recientes y categoría elegida
    });

    [JSExport] public static string TogglePause() => Run(_c.TogglePause);
    [JSExport] public static string Stop() => Run(_c.Stop);
    [JSExport] public static string SkipBreak() => Run(_c.SkipBreak);

    // ------------------------------------------------------------------ timers

    [JSExport] public static string TimerQuick(int minutes) =>
        Run(() => StartTimer(null, TimeSpan.FromMinutes(QuickMinutes.Contains(minutes) ? minutes : 5)));

    [JSExport]
    public static string TimerStart(string name, string duration) => Run(() =>
    {
        if (ReadDuration(duration) is { } d) StartTimer(name, d);
    });

    [JSExport]
    public static string TimerPreset(int index) => Run(() =>
    {
        if (index >= 0 && index < _c.Settings.TimerPresets.Count)
        {
            var p = _c.Settings.TimerPresets[index];
            StartTimer(p.Name, TimeSpan.FromSeconds(p.Seconds));
        }
    });

    [JSExport]
    public static string TimerToggle(int id) => Run(() =>
    {
        if (_c.Timers.Items.FirstOrDefault(t => t.Id == id) is { } t)
            _ = t.State == CountdownState.Paused ? _c.Timers.Resume(id) : _c.Timers.Pause(id);
    });

    [JSExport] public static string TimerAgain(int id) => Run(() => _c.Timers.Restart(id));
    [JSExport] public static string TimerRemove(int id) => Run(() => _c.Timers.Remove(id));

    [JSExport]
    public static string PresetSave(string name, string duration) => Run(() =>
    {
        if (ReadDuration(duration) is not { } d) return;
        if (_c.Settings.SaveTimerPreset(name, d) is { } err) { _error = err; return; }
        _c.SaveSettings();
    });

    [JSExport]
    public static string PresetDelete(int index) => Run(() =>
    {
        if (index < 0 || index >= _c.Settings.TimerPresets.Count) return;
        _c.Settings.TimerPresets.RemoveAt(index);
        _c.SaveSettings();
    });

    // ------------------------------------------------------------------ ajustes

    [JSExport]
    public static string SetNumbers(int focus, int shortBreak, int longBreak, int every, int daily) => Run(() =>
    {
        var s = _c.Settings;
        (s.FocusMinutes, s.ShortBreakMinutes, s.LongBreakMinutes, s.LongBreakEvery, s.DailyGoalPomodoros) =
            (focus, shortBreak, longBreak, every, daily);
        SettingsChanged(); // las duraciones nuevas se aplican desde la próxima fase
    });

    [JSExport] public static string CategoryAdd(string name) => Run(() => CategoryResult(Categories.Add(_c.Settings, name, out _)));
    [JSExport] public static string CategoryRename(string id, string name) => Run(() => CategoryResult(Categories.Rename(_c.Settings, id, name)));
    [JSExport] public static string CategoryDelete(string id) => Run(() => CategoryResult(Categories.Remove(_c.Settings, id)));
    [JSExport] public static string CategoryMove(string id, int delta) => Run(() => CategoryResult(Categories.Move(_c.Settings, id, delta) ? null : ""));

    [JSExport]
    public static string CategoryWeekly(string id, int minutes) => Run(() =>
    {
        if (Categories.Find(_c.Settings, id) is not { } c) return;
        c.WeeklyGoalMinutes = minutes;
        SettingsChanged();
    });

    // ------------------------------------------------------------------ exportar / importar

    /// <summary>sessions.csv tal cual (la exportación; se abre en Excel o LibreOffice).</summary>
    [JSExport]
    public static string ExportCsv() =>
        File.Exists(Paths.SessionsCsv) ? File.ReadAllText(Paths.SessionsCsv) : SessionStore.Header + "\n";

    /// <summary>
    /// Añade las sesiones de un sessions.csv (de otro navegador o de la app de escritorio) que aún no estén,
    /// según su id. Importar dos veces el mismo archivo no duplica nada.
    /// </summary>
    [JSExport]
    public static string ImportCsv(string text) => Run(() =>
    {
        string temp = Path.Combine(Paths.Root, "import.tmp.csv");
        try
        {
            File.WriteAllText(temp, text);
            var incoming = new SessionStore(temp).ReadAll(out int skipped);
            var known = _c.Log.ReadAll().Select(r => r.Id).ToHashSet();
            int added = 0;
            foreach (var r in incoming.Where(r => known.Add(r.Id)))
            {
                _c.Log.Append(r);
                added++;
            }
            if (incoming.Count == 0 && skipped == 0 && !text.TrimStart('﻿').StartsWith("id,", StringComparison.Ordinal))
            {
                _error = "That file isn't a FocusTimer sessions.csv.";
                return;
            }
            // Se reabre con lo que está en marcha, para que estadísticas y racha incluyan lo importado.
            var live = _c.CaptureLive();
            _c.SaveSettings();
            Open(live);
            _message = $"Imported {added} session(s)" +
                (incoming.Count - added > 0 ? $", {incoming.Count - added} already here" : "") +
                (skipped > 0 ? $", {skipped} damaged row(s) ignored" : "") + ".";
        }
        finally { File.Delete(temp); }
    });

    // ------------------------------------------------------------------ interno

    private static string? _error, _message;

    private static void Open(LiveState? live)
    {
        _c = new FocusController(Paths, resume: live);
        _c.StatusChanged += s => _status = s;
        _c.NotificationRequested += (t, b) => Notices.Add(new NoticeView(t, b));
        _c.StatsChanged += () => _statsDirty = true;
        _statsDirty = true;
    }

    /// <summary>Ejecuta una acción, guarda lo que cambió y devuelve el estado. Ninguna excepción llega a JS.</summary>
    private static string Run(Action action)
    {
        _error = _message = null;
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            _error = "Something went wrong: " + e.Message;
            Console.Error.WriteLine(e);
        }
        try
        {
            if (Storage.Flush(Paths, _c.CaptureLive()) is { } err) _status = err;
        }
        catch (Exception e) when (e is IOException or JSException)
        {
            _status = "Couldn't save in this browser: " + e.Message;
        }
        return JsonSerializer.Serialize(BuildState(), WebJson.Default.ViewState);
    }

    private static void SettingsChanged()
    {
        _c.ApplySettings();
        _c.SaveSettings();
        _statsDirty = true;
    }

    private static void CategoryResult(string? err)
    {
        if (err is not null) { _error = err.Length > 0 ? err : null; return; }
        SettingsChanged();
    }

    private static TimeSpan? ReadDuration(string text)
    {
        if (DurationText.TryParse(text, out var d)) return d;
        _error = text.Trim().Length == 0
            ? "Type a duration: 10 (min), 6:30, 90s..."
            : "Invalid duration. Examples: 10, 6:30, 1:15:00, 90s (max 24 h).";
        return null;
    }

    private static void StartTimer(string? name, TimeSpan d)
    {
        if (_c.Timers.Start(name, d) is null)
            _error = $"Up to {CountdownBoard.MaxTimers} timers at once. Remove a finished one.";
    }

    private static ViewState BuildState()
    {
        var s = _c.Settings;
        var e = _c.Engine;
        var (progress, fraction) = _c.Progress();
        var notices = Notices.ToList();
        Notices.Clear();

        var t = e.Phase == Phase.Idle ? TimeSpan.FromMinutes(s.FocusMinutes) : e.Remaining;
        int secs = (int)Math.Ceiling(t.TotalSeconds);
        string phaseText = e.Phase switch
        {
            Phase.Focus => "Focus · " + e.Category,
            Phase.ShortBreak => "Short break",
            Phase.LongBreak => "Long break",
            _ => "Ready",
        } + (e.IsPaused ? " · paused" : "");
        string selected = Categories.Find(s, s.LastCategoryId ?? "")?.Id ?? s.Categories[0].Id;

        var pomodoro = new PomodoroView(
            e.Phase switch { Phase.Focus => "focus", Phase.ShortBreak => "short", Phase.LongBreak => "long", _ => "idle" },
            e.IsPaused, phaseText, $"{secs / 60:00}:{secs % 60:00}", selected, s.LastTask,
            CanStart: e.Phase != Phase.Focus, CanPause: e.Phase != Phase.Idle, CanStop: e.Phase != Phase.Idle, CanSkip: e.IsBreak);

        var timers = _c.Timers.Items.Reverse().Select(c => new TimerView(c.Id, c.Label,
            c.State == CountdownState.Finished ? "Done!" : DurationText.Clock(_c.Timers.Remaining(c)),
            c.State == CountdownState.Finished ? 1 : _c.Timers.Fraction(c),
            c.State.ToString().ToLowerInvariant())).ToList();

        var presets = s.TimerPresets.Select((p, i) => new PresetView(i, p.ToString(), p.Name,
            DurationText.ToInput(TimeSpan.FromSeconds(p.Seconds)))).ToList();

        StatsView? stats = null;
        if (_statsDirty) { _statsDirty = false; stats = BuildStats(); }

        return new ViewState(
            _c.WindowTitle(),
            progress.ToString().ToLowerInvariant(), fraction, _c.NeedsFastTick,
            pomodoro,
            s.Categories.Select((c, i) => new CategoryView(c.Id, c.Name, i, c.WeeklyGoalMinutes)).ToList(),
            s.RecentTasks.ToList(), timers, presets,
            new SettingsView(s.FocusMinutes, s.ShortBreakMinutes, s.LongBreakMinutes, s.LongBreakEvery, s.DailyGoalPomodoros),
            stats, notices, _status, _error, _message);
    }

    /// <summary>Lo mismo que dibujan GoalsPanel y DashboardPanel en Linux (y sus equivalentes en Windows).</summary>
    private static StatsView BuildStats()
    {
        var s = _c.Settings;
        var st = _c.ComputeStats();
        var (today, week) = (st.Today, st.Week);
        int goal = s.DailyGoalPomodoros;

        var legend = s.Categories.Select((c, i) => new LegendItem(c.Name, i)).ToList();
        foreach (var name in week.Days.SelectMany(d => d.MinutesByCategory.Keys).Concat(today.MinutesByCategory.Keys).Distinct())
            if (legend.All(l => l.Name != name)) legend.Add(new LegendItem(name, -1));
        int ColorOf(string name) => legend.FirstOrDefault(l => l.Name == name)?.Color ?? -1;

        var weekly = week.Goals.Select(g => new GoalRow(g.Category,
            $"{DurationText.Minutes(g.ActualMinutes)} / {DurationText.Minutes(g.GoalMinutes)} · {g.Fraction * 100:0}%",
            g.Fraction, ColorOf(g.Category), g.Fraction >= 1)).ToList();

        var goals = new List<GoalRow>
        {
            new("Today", $"{today.CompletedPomodoros} / {goal} pomodoros · {DurationText.Minutes(today.FocusMinutes)}",
                (double)today.CompletedPomodoros / goal, 0, today.CompletedPomodoros >= goal),
            new("Streak", st.Streak == 1 ? "1 day" : $"{st.Streak} days", -1, 0, false),
        };
        goals.AddRange(week.Goals.Select(g => new GoalRow($"{g.Category} (week)",
            $"{DurationText.Minutes(g.ActualMinutes)} / {DurationText.Minutes(g.GoalMinutes)}", g.Fraction, ColorOf(g.Category), g.Fraction >= 1)));

        var cats = today.MinutesByCategory.Where(kv => kv.Value > 0).ToList();
        double max = cats.Count == 0 ? 1 : cats.Max(kv => kv.Value);

        var days = week.Days.Select((d, i) => new DayView(DayNames[i], d.Date == today.Date, Math.Round(d.FocusMinutes),
            legend.Where(l => d.MinutesByCategory.GetValueOrDefault(l.Name) > 0)
                  .Select(l => new Segment(l.Color, d.MinutesByCategory[l.Name])).ToList())).ToList();

        return new StatsView(goals,
            DurationText.Minutes(today.FocusMinutes), today.CompletedPomodoros, goal, st.Streak,
            cats.Select(kv => new BarRow(kv.Key, DurationText.Minutes(kv.Value), kv.Value / max, ColorOf(kv.Key))).ToList(),
            DurationText.Minutes(week.TotalMinutes), goal * s.FocusMinutes, days, legend, weekly);
    }
}
