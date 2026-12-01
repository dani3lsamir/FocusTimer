using FocusTimer.Core;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;
using static FocusTimer.Linux.UI.Ui;

namespace FocusTimer.Linux.UI;

/// <summary>
/// Pestaña Timers: rápidos de 3/5/10 min, timers guardados de un clic (clic derecho: editar/eliminar),
/// uno nuevo con nombre y duración, y la lista de los que corren. No se registran ni cuentan para metas.
/// </summary>
internal sealed class TimersPage
{
    public event Action? PresetsChanged, BoardChanged;
    private static readonly int[] QuickMinutes = [3, 5, 10];

    private readonly CountdownBoard _board;
    private readonly AppSettings _s;
    private readonly nint _presets, _presetsHint, _name, _duration, _error, _running, _empty;
    private string _errorText = "";
    private readonly Dictionary<int, TimerRow> _rows = [];
    public nint Widget { get; }

    public TimersPage(CountdownBoard board, AppSettings settings)
    {
        _board = board;
        _s = settings;
        var box = VBox(4);
        Margins(box, 6, 16, 12, 16);

        var quick = QuickMinutes.Select(m => Button($"{m} min", () => StartTimer(null, TimeSpan.FromMinutes(m)))).ToArray();

        _presets = gtk_flow_box_new();
        gtk_flow_box_set_selection_mode(_presets, 0);
        gtk_flow_box_set_max_children_per_line(_presets, 4);
        gtk_flow_box_set_column_spacing(_presets, 6);
        gtk_flow_box_set_row_spacing(_presets, 4);
        _presetsHint = WrapLabel("No saved timers yet. Create one below and press Save.", "small");

        _name = gtk_entry_new();
        gtk_entry_set_max_length(_name, 30);
        gtk_entry_set_placeholder_text(_name, "Name (optional): Eggs");
        _duration = gtk_entry_new();
        gtk_entry_set_max_length(_duration, 10);
        gtk_entry_set_width_chars(_duration, 8);
        gtk_entry_set_alignment(_duration, 0.5f);
        gtk_entry_set_placeholder_text(_duration, "10 or 6:30");
        gtk_widget_set_tooltip_text(_duration, "Minutes (10, 6.5), m:ss (6:30), h:mm:ss, or with a unit: 90s, 2h, 1h30m");
        Signals.On(_name, "activate", StartFromInputs);
        Signals.On(_duration, "activate", StartFromInputs);
        var inputs = HBox(6);
        Add(inputs, _name, expand: true);
        Add(inputs, _duration);

        var start = Button("Start", StartFromInputs, "primary");
        var save = Button("Save", SavePreset);
        gtk_widget_set_tooltip_text(save, "Saves this timer above so you can start it with one click");
        var actions = HBox(6);
        Add(actions, start, expand: true);
        Add(actions, save);

        _error = WrapLabel("", "error");
        _running = VBox(6);
        _empty = Label("No timers running.", "muted");

        Add(box, Label("Quick", "section"));
        Add(box, Row(6, quick));
        Add(box, Label("Saved  ·  click to start, right-click to edit or delete", "section"));
        Add(box, _presets);
        Add(box, _presetsHint);
        Add(box, Label("New", "section"));
        Add(box, inputs);
        Add(box, actions);
        Add(box, _error);
        Add(box, Label("Running", "section"));
        Add(box, _empty);
        Add(box, _running);
        // Se muestran u ocultan a mano: que el show_all de la ventana no los vuelva a mostrar.
        foreach (var w in new[] { _presetsHint, _empty }) gtk_widget_set_no_show_all(w, 1);
        Widget = Scroll(box);
        RebuildPresets();
        Visible(_empty, true);
    }

    // ------------------------------------------------------------------ guardados

    private void RebuildPresets()
    {
        DestroyChildren(_presets);
        foreach (var p in _s.TimerPresets)
        {
            var preset = p;
            var b = Button(preset.ToString(), () => StartTimer(preset.Name, TimeSpan.FromSeconds(preset.Seconds)));
            var menu = gtk_menu_new();
            var edit = gtk_menu_item_new_with_label("Edit below");
            var del = gtk_menu_item_new_with_label($"Delete \"{preset.Name}\"");
            Signals.On(edit, "activate", () =>
            {
                gtk_entry_set_text(_name, preset.Name);
                gtk_entry_set_text(_duration, DurationText.ToInput(TimeSpan.FromSeconds(preset.Seconds)));
                gtk_widget_grab_focus(_duration);
            });
            Signals.On(del, "activate", () =>
            {
                _s.TimerPresets.Remove(preset);
                PresetsChanged?.Invoke();
                Signals.Timeout(1, () => { RebuildPresets(); return false; }); // fuera del menú activo
            });
            gtk_menu_shell_append(menu, edit);
            gtk_menu_shell_append(menu, del);
            gtk_widget_show_all(menu);
            gtk_menu_attach_to_widget(menu, b, 0); // se destruye junto con el botón
            Signals.OnEvent(b, "button-press-event", ev =>
            {
                if (gdk_event_get_button(ev, out uint button) == 0 || button != 3) return false;
                gtk_menu_popup_at_pointer(menu, ev);
                return true;
            });
            gtk_container_add(_presets, b);
        }
        gtk_widget_show_all(_presets);
        Visible(_presets, _s.TimerPresets.Count > 0);
        Visible(_presetsHint, _s.TimerPresets.Count == 0);
    }

    private void SavePreset()
    {
        if (!TryReadDuration(out var d)) return;
        var err = _s.SaveTimerPreset(GetText(_name), d);
        SetError(err ?? "");
        if (err is not null) return;
        PresetsChanged?.Invoke();
        RebuildPresets();
    }

    // ------------------------------------------------------------------ iniciar

    private void StartFromInputs()
    {
        if (!TryReadDuration(out var d)) return;
        if (StartTimer(GetText(_name), d)) { gtk_entry_set_text(_name, ""); gtk_entry_set_text(_duration, ""); }
    }

    private bool TryReadDuration(out TimeSpan d)
    {
        var text = GetText(_duration);
        if (DurationText.TryParse(text, out d)) return true;
        SetError(text.Trim().Length == 0
            ? "Type a duration: 10 (min), 6:30, 90s..."
            : "Invalid duration. Examples: 10, 6:30, 1:15:00, 90s (max 24 h).");
        gtk_widget_grab_focus(_duration);
        return false;
    }

    private bool StartTimer(string? name, TimeSpan d)
    {
        if (_board.Start(name, d) is null)
        {
            SetError($"Up to {CountdownBoard.MaxTimers} timers at once. Remove a finished one.");
            return false;
        }
        SetError("");
        RebuildRows();
        BoardChanged?.Invoke();
        return true;
    }

    private void SetError(string text) => SetText(_error, ref _errorText, text);

    // ------------------------------------------------------------------ en curso

    /// <summary>Añade/quita filas si cambió la lista (los más nuevos arriba) y actualiza los tiempos.</summary>
    public void RebuildRows()
    {
        var ids = _board.Items.Select(c => c.Id).ToHashSet();
        foreach (var id in _rows.Keys.Where(k => !ids.Contains(k)).ToList())
        {
            gtk_widget_destroy(_rows[id].Widget);
            _rows.Remove(id);
        }
        foreach (var c in _board.Items)
        {
            if (_rows.ContainsKey(c.Id)) continue;
            var countdown = c;
            var row = new TimerRow(countdown,
                pause: () =>
                {
                    if (countdown.State == CountdownState.Paused) _board.Resume(countdown.Id); else _board.Pause(countdown.Id);
                    UpdateRows();
                    BoardChanged?.Invoke();
                },
                again: () => { _board.Restart(countdown.Id); UpdateRows(); BoardChanged?.Invoke(); },
                remove: () =>
                {
                    _board.Remove(countdown.Id);
                    Signals.Timeout(1, () => { RebuildRows(); BoardChanged?.Invoke(); return false; });
                });
            _rows[c.Id] = row;
            gtk_box_pack_start(_running, row.Widget, 0, 1, 0);
            gtk_box_reorder_child(_running, row.Widget, 0);
            gtk_widget_show_all(row.Widget);
        }
        Visible(_empty, _rows.Count == 0);
        UpdateRows();
    }

    public void UpdateRows()
    {
        foreach (var c in _board.Items)
            if (_rows.TryGetValue(c.Id, out var row)) row.Update(_board.Remaining(c), _board.Fraction(c));
    }
}

/// <summary>Una fila: nombre, cuenta atrás, barra, y Pause/Resume, ↻ Again y ✕.</summary>
internal sealed class TimerRow
{
    private readonly Countdown _c;
    private readonly nint _time, _bar, _pause, _again;
    private string _timeText = "", _pauseText = "";
    private bool? _finishedShown;
    public nint Widget { get; }

    public TimerRow(Countdown c, Action pause, Action again, Action remove)
    {
        _c = c;
        Widget = VBox(4);
        AddClass(Widget, "timerrow");
        var name = Label(c.Label);
        gtk_label_set_ellipsize(name, EllipsizeEnd);
        _time = Label("", "timertime");
        var text = VBox(0);
        Add(text, name);
        Add(text, _time);

        _pause = Button("Pause", pause);
        _again = Button("↻ Again", again);
        gtk_widget_set_tooltip_text(_again, "Run this timer again");
        gtk_widget_set_no_show_all(_again, 1);
        var x = Button("✕", remove);
        gtk_widget_set_tooltip_text(x, "Remove");
        foreach (var b in new[] { _pause, _again, x }) gtk_widget_set_valign(b, AlignCenter);

        var top = HBox(6);
        Add(top, text, expand: true);
        Add(top, _pause);
        Add(top, _again);
        Add(top, x);
        _bar = gtk_progress_bar_new();
        Add(Widget, top);
        Add(Widget, _bar);
    }

    public void Update(TimeSpan remaining, double fraction)
    {
        bool finished = _c.State == CountdownState.Finished, paused = _c.State == CountdownState.Paused;
        SetText(_time, ref _timeText, finished ? "Done!" : DurationText.Clock(remaining) + (paused ? "  paused" : ""));
        SetClass(_time, "done", finished);
        SetClass(_time, "paused", paused);
        SetClass(_bar, "done", finished);
        SetClass(_bar, "paused", paused);
        gtk_progress_bar_set_fraction(_bar, finished ? 1 : fraction);
        if (_finishedShown != finished)
        {
            _finishedShown = finished;
            Visible(_pause, !finished);
            Visible(_again, finished);
        }
        string label = paused ? "Resume" : "Pause";
        if (_pauseText != label) { _pauseText = label; gtk_button_set_label(_pause, label); }
    }
}
