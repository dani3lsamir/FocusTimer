namespace FocusTimer.Core;

/// <summary>Qué mostrar en el botón de la barra de tareas / lista de ventanas.</summary>
public enum ProgressState { None, Focus, Break, Paused }

/// <summary>Estadísticas calculadas una sola vez para todas las vistas.</summary>
public sealed record StatsSnapshot(DaySummary Today, WeekSummary Week, int Streak);

/// <summary>
/// Lógica de la ventana principal, igual en Windows (WinForms) y Linux (GTK): arranque y recuperación,
/// registro de sesiones con respaldo, checkpoints, avisos, título y progreso. La UI solo dibuja y llama
/// a <see cref="Tick"/> periódicamente (cada 500 ms si <see cref="NeedsFastTick"/>, si no cada 30 s).
/// </summary>
public sealed class FocusController
{
    public static readonly TimeSpan CheckpointEvery = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryEvery = TimeSpan.FromMinutes(1);

    private readonly IClock _clock;
    private readonly CheckpointStore _checkpoint;
    private readonly List<SessionRecord> _records;
    private DateTime _lastCheckpoint = DateTime.MinValue, _lastRetry = DateTime.MinValue;
    private DateOnly _statsDay;
    private bool _recordsIncomplete;
    private PhaseEnded? _pendingNotice;

    public DataPaths Paths { get; }
    public AppSettings Settings { get; }
    public SessionLog Log { get; }
    public PomodoroEngine Engine { get; }
    public CountdownBoard Timers { get; }
    public IReadOnlyList<SessionRecord> Records => _records;
    /// <summary>Aviso para la línea de estado al abrir (recuperación, filas dañadas...). Vacío si no hay nada.</summary>
    public string StartupNote { get; }

    /// <summary>Texto para la línea de estado de la pestaña Pomodoro ("" la limpia).</summary>
    public event Action<string>? StatusChanged;
    /// <summary>Hay que avisar al usuario (notificación del sistema + parpadeo).</summary>
    public event Action<string, string>? NotificationRequested;
    /// <summary>Cambió el historial o el día: hay que redibujar metas y panel.</summary>
    public event Action? StatsChanged;
    /// <summary>Un timer terminó (la vista de timers actualiza su fila).</summary>
    public event Action<Countdown>? TimerFinished;

    /// <param name="resume">
    /// Lo que estaba en marcha al cerrar (versión web: <see cref="CaptureLive"/> guardado en el navegador).
    /// Un enfoque solo se reanuda si su checkpoint sigue ahí (si no, ya se registró); en ese caso no se
    /// "recupera como incompleto". Las fases y timers que vencieron mientras tanto se cierran en el primer Tick.
    /// </param>
    public FocusController(DataPaths paths, IClock? clock = null, LiveState? resume = null)
    {
        _clock = clock ?? SystemClock.Instance;
        Paths = paths;
        paths.EnsureExists();
        Log = new SessionLog(paths);
        _checkpoint = new CheckpointStore(paths.CheckpointJson);
        Settings = SettingsStore.Load(paths.SettingsJson);
        Engine = new PomodoroEngine(_clock) { Durations = Settings.ToDurations() };
        Timers = new CountdownBoard(_clock);

        var resumeFocus = resume?.Pomodoro is { Phase: Phase.Focus } f && f.SessionId == _checkpoint.PeekId() ? f : null;
        string note = resumeFocus is null ? Recover() : "";
        _records = LoadRecords(out int skipped, ref note);
        if (skipped > 0) note += $" {skipped} damaged row(s) in sessions.csv were ignored (not deleted).";
        StartupNote = note.Trim();

        // Cerrar y reabrir el mismo día no reinicia la cuenta hacia el descanso largo.
        Engine.SeedCompletedCount(global::FocusTimer.Core.Stats.Day(_records, Today, Settings).CompletedPomodoros);
        Engine.SessionFinished += OnSessionFinished;
        Engine.PhaseCompleted += p => _pendingNotice = p;
        Timers.Finished += c =>
        {
            TimerFinished?.Invoke(c);
            NotificationRequested?.Invoke($"⏰ {c.Label} – done", $"{DurationText.Format(c.Duration)} timer finished.");
        };
        _statsDay = Today;

        if (resume?.Pomodoro is { } p && (p.Phase != Phase.Focus || p == resumeFocus) && Engine.Restore(p))
            _lastCheckpoint = Now; // el checkpoint del enfoque reanudado sigue vigente
        if (resume is not null) Timers.Restore(resume.Timers);
    }

    /// <summary>Lo que está en marcha ahora, para reanudarlo al reabrir (ver el parámetro resume del constructor).</summary>
    public LiveState CaptureLive() => new(Engine.Capture(), Timers.Capture());

    private DateTime Now => _clock.Now.DateTime;
    private DateOnly Today => DateOnly.FromDateTime(Now);

    // ------------------------------------------------------------------ acciones

    /// <summary>Inicia un pomodoro con la categoría elegida (o la primera) y la tarea opcional.</summary>
    public void StartFocus(string? categoryId, string? task)
    {
        Engine.Tick();
        if (Engine.Phase == Phase.Focus) { FlushNotices(); return; }
        var cat = Categories.Find(Settings, categoryId ?? "") ?? Settings.Categories[0];
        task = (task ?? "").Trim();
        Settings.LastCategoryId = cat.Id;
        Settings.RememberTask(task);
        SaveSettings();
        Engine.StartFocus(cat.Name, task);
        StatusChanged?.Invoke("");
        SaveCheckpoint();
        FlushNotices();
    }

    public void TogglePause()
    {
        if (Engine.IsPaused) Engine.Resume(); else Engine.Pause();
        SaveCheckpoint();
        FlushNotices();
    }

    public void Stop()
    {
        Engine.Stop();
        FlushNotices();
    }

    public void SkipBreak()
    {
        Engine.SkipBreak();
        FlushNotices();
    }

    /// <summary>Llamar periódicamente desde el hilo de la UI.</summary>
    public void Tick()
    {
        Engine.Tick();
        Timers.Tick();
        var now = Now;
        // En pausa no se escribe nada (el checkpoint ya se guardó al pausar).
        if (Engine.Phase == Phase.Focus && !Engine.IsPaused && now - _lastCheckpoint >= CheckpointEvery) SaveCheckpoint();
        if (Today != _statsDay) { _statsDay = Today; StatsChanged?.Invoke(); } // pasó la medianoche
        if (_recordsIncomplete && now - _lastRetry > RetryEvery)
        {
            _lastRetry = now;
            string ignored = "";
            var reloaded = LoadRecords(out _, ref ignored);
            if (!_recordsIncomplete)
            {
                _records.Clear();
                _records.AddRange(reloaded);
                StatusChanged?.Invoke("sessions.csv is readable again; stats are complete.");
                StatsChanged?.Invoke();
            }
        }
        else if (Log.HasPending && now - _lastRetry > RetryEvery)
        {
            _lastRetry = now;
            if (Log.TryFlushPending()) StatusChanged?.Invoke("Pending sessions were saved to sessions.csv.");
        }
        FlushNotices();
    }

    /// <summary>Tras editar ajustes: normaliza y aplica duraciones (desde la próxima fase). Guardar es aparte.</summary>
    public void ApplySettings()
    {
        Settings.Normalize();
        Engine.Durations = Settings.ToDurations();
        StatsChanged?.Invoke();
    }

    public bool SaveSettings()
    {
        try
        {
            SettingsStore.Save(Paths.SettingsJson, Settings);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            StatusChanged?.Invoke("Couldn't save settings: " + e.Message);
            return false;
        }
    }

    /// <summary>Pregunta de confirmación al cerrar, o null si se puede cerrar sin preguntar.</summary>
    public string? CloseQuestion() => (Engine.Phase == Phase.Focus, Timers.AnyActive) switch
    {
        (true, true) => "A pomodoro and timers are running. Close anyway? The pomodoro is saved as incomplete and the timers are lost.",
        (true, false) => "A pomodoro is running. Close and save it as incomplete?",
        (false, true) => "Timers are running and will be lost. Close anyway?",
        _ => null,
    };

    /// <summary>Al cerrar: guarda el enfoque en curso como incompleto y los ajustes.</summary>
    public void Shutdown()
    {
        Engine.Stop();
        _pendingNotice = null;
        SaveSettings();
    }

    // ------------------------------------------------------------------ lectura para la UI

    public bool NeedsFastTick => Engine.Phase != Phase.Idle || Timers.AnyRunning;

    public StatsSnapshot ComputeStats()
    {
        var today = Today;
        return new StatsSnapshot(
            global::FocusTimer.Core.Stats.Day(_records, today, Settings),
            global::FocusTimer.Core.Stats.Week(_records, today, Settings),
            global::FocusTimer.Core.Stats.Streak(_records, today, Settings.DailyGoalPomodoros));
    }

    /// <summary>Título de la ventana (se ve al pasar el ratón por el botón de la barra de tareas).</summary>
    public string WindowTitle()
    {
        var parts = new List<string>();
        if (Engine.Phase != Phase.Idle)
        {
            int min = (int)Math.Ceiling(Engine.Remaining.TotalMinutes);
            string what = Engine.IsPaused ? "paused" : Engine.Phase == Phase.Focus ? "focus" : "break";
            parts.Add($"{min} min · {what}");
        }
        if (Timers.NextDue() is { } next)
        {
            int others = Timers.Items.Count(c => c.State == CountdownState.Running) - 1;
            parts.Add($"{next.Label} {DurationText.Clock(Timers.Remaining(next))}" + (others > 0 ? $" (+{others})" : ""));
        }
        return parts.Count == 0 ? "FocusTimer" : string.Join("  |  ", parts) + " – FocusTimer";
    }

    /// <summary>Progreso del botón: el Pomodoro tiene prioridad; si no hay, el timer que termina antes.</summary>
    public (ProgressState State, double Fraction) Progress()
    {
        if (Engine.Phase == Phase.Idle)
            return Timers.NextDue() is { } next ? (ProgressState.Focus, Timers.Fraction(next)) : (ProgressState.None, 0);
        var state = Engine.IsPaused ? ProgressState.Paused : Engine.IsBreak ? ProgressState.Break : ProgressState.Focus;
        return (state, Engine.RemainingFraction);
    }

    // ------------------------------------------------------------------ interno

    private string Recover()
    {
        string note = "";
        try
        {
            if (_checkpoint.Recover(Log) is { } r)
                note = $"Recovered an interrupted pomodoro ({DurationText.Minutes(r.ActualMin)}), saved as incomplete.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note = "Couldn't recover the interrupted session yet (data folder not writable?). Will retry next time.";
        }
        Log.TryFlushPending();
        return note;
    }

    /// <summary>
    /// Lee el historial. Si otro programa (backup, sincronización) tiene sessions.csv bloqueado en exclusiva,
    /// la app abre igual con lo que pueda leer y reintenta cada minuto.
    /// </summary>
    private List<SessionRecord> LoadRecords(out int skipped, ref string note)
    {
        skipped = 0;
        try
        {
            var all = Log.ReadAll(out skipped);
            _recordsIncomplete = false;
            return all;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _recordsIncomplete = true;
            note += " sessions.csv is locked by another program; stats are incomplete for now (retrying every minute).";
            try { return Log.HasPending ? Log.Pending.ReadAll() : []; }
            catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException) { return []; }
        }
    }

    private void OnSessionFinished(SessionRecord r)
    {
        try
        {
            bool inMain = Log.Append(r);
            _checkpoint.Clear();
            StatusChanged?.Invoke(inMain ? "" :
                "sessions.csv is locked (open in another program?). The session went to sessions.pending.csv and will be merged automatically.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // El checkpoint se conserva: al reabrir la app la sesión se recupera.
            StatusChanged?.Invoke("Couldn't save the session: " + e.Message);
        }
        _records.Add(r);
        StatsChanged?.Invoke();
    }

    /// <summary>Tras una suspensión pueden cerrarse varias fases de golpe: solo se avisa la última.</summary>
    private void FlushNotices()
    {
        if (_pendingNotice is not { } p) return;
        _pendingNotice = null;
        var today = global::FocusTimer.Core.Stats.Day(_records, Today, Settings);
        string progress = $"{today.CompletedPomodoros} / {Settings.DailyGoalPomodoros} pomodoros today";
        var (title, body) = p.Ended == Phase.Focus
            ? ($"Pomodoro done – take {(int)p.NextDuration.TotalMinutes} min",
               (p.Next == Phase.LongBreak ? "Long break. " : "Short break. ") + progress)
            : ("Break over", "Press Start for the next pomodoro. " + progress);
        NotificationRequested?.Invoke(title, body);
    }

    private void SaveCheckpoint()
    {
        _lastCheckpoint = Now;
        if (Engine.Snapshot() is not { } s) return;
        try
        {
            _checkpoint.Save(new ActiveCheckpoint(s.Id, s.Start, Now, s.PlannedMin, s.ActualMin, s.Category, s.Task));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
