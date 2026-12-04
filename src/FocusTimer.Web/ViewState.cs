using System.Text.Json.Serialization;
using FocusTimer.Core;

namespace FocusTimer.Web;

// Lo que la página necesita para dibujarse. C# (FocusTimer.Core) decide; JavaScript solo pinta.
// Colores: índice de la paleta de categorías de app.css (-1 = categoría borrada / otras).

internal sealed record ViewState(
    string Title,
    string Progress,          // none | focus | break | paused
    double Fraction,
    bool Fast,                // true: hay algo corriendo (tick cada 500 ms)
    PomodoroView Pomodoro,
    List<CategoryView> Categories,
    List<string> RecentTasks,
    List<TimerView> Timers,
    List<PresetView> Presets,
    SettingsView Settings,
    StatsView? Stats,         // solo cuando cambió (no en cada tick)
    List<NoticeView> Notices,
    string Status,
    string? Error,            // error de la última acción (entrada de timer, categoría, importación...)
    string? Message);         // aviso de la última acción (importación correcta...)

internal sealed record PomodoroView(
    string Phase,             // idle | focus | short | long
    bool Paused, string PhaseText, string Clock, string CategoryId, string Task,
    bool CanStart, bool CanPause, bool CanStop, bool CanSkip);

internal sealed record CategoryView(string Id, string Name, int Color, int WeeklyGoalMinutes);
internal sealed record TimerView(int Id, string Label, string Time, double Fraction, string State);
internal sealed record PresetView(int Index, string Text, string Name, string Input);
internal sealed record SettingsView(int Focus, int ShortBreak, int LongBreak, int LongBreakEvery, int DailyGoal);
internal sealed record NoticeView(string Title, string Body);

internal sealed record StatsView(
    List<GoalRow> Goals,                         // panel de la pestaña Pomodoro
    string TodayFocus, int TodayDone, int DailyGoal, int Streak,
    List<BarRow> TodayByCategory,
    string WeekTotal, double GoalMinutes, List<DayView> Days,
    List<LegendItem> Legend,
    List<GoalRow> WeeklyGoals);

internal sealed record GoalRow(string Label, string Value, double Fraction, int Color, bool Done);
internal sealed record BarRow(string Name, string Value, double Fraction, int Color);
internal sealed record DayView(string Label, bool IsToday, double Minutes, List<Segment> Segments);
internal sealed record Segment(int Color, double Minutes);
internal sealed record LegendItem(string Name, int Color);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ViewState))]
internal sealed partial class WebJson : JsonSerializerContext;
