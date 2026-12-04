using System.Text.Json;

namespace FocusTimer.Core;

/// <summary>Pomodoro en curso (enfoque o descanso) con sus fechas límite reales, para reanudarlo.</summary>
public sealed record LivePomodoro(
    Phase Phase, bool Paused, DateTimeOffset Deadline, TimeSpan RemainingWhenPaused, TimeSpan Planned,
    string SessionId, DateTimeOffset SessionStart, string Category, string Task);

/// <summary>Un timer en curso, para reanudarlo.</summary>
public sealed record LiveTimer(string Label, TimeSpan Duration, CountdownState State, DateTimeOffset Deadline, TimeSpan PausedRemaining);

/// <summary>
/// Lo que está en marcha (pomodoro y timers), para seguir tras cerrar y reabrir. Lo usa la versión web:
/// recargar la página o que el móvil descarte la pestaña no debe cortar el pomodoro. Como todo usa la hora
/// de pared, lo que terminó mientras estaba cerrada se cierra al reanudar con su hora real de fin.
/// </summary>
public sealed record LiveState(LivePomodoro? Pomodoro, List<LiveTimer> Timers)
{
    public static readonly LiveState Empty = new(null, []);

    public bool IsEmpty => Pomodoro is null && Timers.Count == 0;

    public string ToJson() => JsonSerializer.Serialize(this, CoreJsonContext.Default.LiveState);

    /// <summary>null si el texto está vacío o dañado (se empieza sin nada en marcha).</summary>
    public static LiveState? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            // Campos ausentes llegan como null aunque el tipo no lo admita: se normalizan aquí.
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.LiveState) is { } s
                ? s with { Timers = s.Timers ?? [] }
                : null;
        }
        catch (JsonException) { return null; }
    }
}
