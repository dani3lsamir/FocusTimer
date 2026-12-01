using FocusTimer.Core;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;
using static FocusTimer.Linux.UI.Ui;

namespace FocusTimer.Linux.UI;

/// <summary>Pestaña Pomodoro: fase, reloj, categoría (un clic), tarea opcional, botones, metas y estado.</summary>
internal sealed class PomodoroPage
{
    public event Action? StartClicked, PauseClicked, StopClicked, SkipClicked;

    private readonly nint _phase, _clock, _chips, _task, _taskEntry, _start, _pause, _stop, _skip, _status;
    private string _phaseText = "", _clockText = "", _pauseText = "", _statusText = "";
    private readonly List<(nint Button, string Id)> _chipButtons = [];
    public GoalsPanel Goals { get; } = new();
    public nint Widget { get; }
    public string? SelectedCategoryId { get; private set; }
    public string TaskText => GetText(_taskEntry);

    public PomodoroPage()
    {
        var box = VBox(4);
        Margins(box, 6, 16, 12, 16);

        _phase = Label("Ready", "phase");
        gtk_label_set_xalign(_phase, 0.5f);
        _clock = Label("25:00", "clock");
        gtk_label_set_xalign(_clock, 0.5f);

        _chips = gtk_flow_box_new();
        gtk_flow_box_set_selection_mode(_chips, 0);
        gtk_flow_box_set_max_children_per_line(_chips, 6);
        gtk_flow_box_set_column_spacing(_chips, 6);
        gtk_flow_box_set_row_spacing(_chips, 4);

        _task = gtk_combo_box_text_new_with_entry();
        _taskEntry = gtk_bin_get_child(_task);
        gtk_entry_set_max_length(_taskEntry, 200);
        gtk_entry_set_placeholder_text(_taskEntry, "What are you working on?");
        Signals.On(_taskEntry, "activate", () => StartClicked?.Invoke()); // Enter inicia

        _start = Button("Start", () => StartClicked?.Invoke(), "primary");
        _pause = Button("Pause", () => PauseClicked?.Invoke());
        _stop = Button("Stop", () => StopClicked?.Invoke());
        _skip = Button("Skip break", () => SkipClicked?.Invoke());
        gtk_widget_set_tooltip_text(_pause, "Space");
        gtk_widget_set_tooltip_text(_stop, "Ends the pomodoro and saves it as incomplete");

        _status = WrapLabel("", "small");

        Add(box, _phase);
        Add(box, _clock);
        Add(box, Label("Category", "section"));
        Add(box, _chips);
        Add(box, Label("Task (optional)", "section"));
        Add(box, _task);
        var startRow = VBox();
        gtk_widget_set_margin_top(startRow, 8);
        Add(startRow, _start);
        Add(box, startRow);
        Add(box, Row(6, _pause, _stop, _skip));
        gtk_widget_set_margin_top(Goals.Widget, 14);
        Add(box, Goals.Widget);
        Add(box, _status);
        Widget = Scroll(box);
    }

    public void SetCategories(AppSettings s, string? selectedId)
    {
        DestroyChildren(_chips);
        _chipButtons.Clear();
        if (s.Categories.All(c => c.Id != selectedId)) selectedId = s.Categories[0].Id;
        SelectedCategoryId = selectedId;
        nint group = 0;
        foreach (var cat in s.Categories)
        {
            var rb = gtk_radio_button_new_with_label_from_widget(group, cat.Name);
            if (group == 0) group = rb;
            gtk_toggle_button_set_mode(rb, 0); // aspecto de botón (sin el circulito)
            AddClass(rb, "chip");
            string id = cat.Id;
            gtk_toggle_button_set_active(rb, id == selectedId ? 1 : 0);
            Signals.On(rb, "toggled", () => { if (gtk_toggle_button_get_active(rb) != 0) SelectedCategoryId = id; });
            gtk_container_add(_chips, rb);
            _chipButtons.Add((rb, id));
        }
        gtk_widget_show_all(_chips);
    }

    public void SetRecentTasks(IEnumerable<string> recent, string current)
    {
        gtk_combo_box_text_remove_all(_task);
        foreach (var t in recent) gtk_combo_box_text_append_text(_task, t);
        gtk_entry_set_text(_taskEntry, current);
    }

    public void SetStatus(string text) => SetText(_status, ref _statusText, text);

    public void Update(PomodoroEngine e, TimeSpan idleDuration)
    {
        string phase = e.Phase switch
        {
            Phase.Focus => "Focus · " + e.Category,
            Phase.ShortBreak => "Short break",
            Phase.LongBreak => "Long break",
            _ => "Ready",
        };
        if (e.IsPaused) phase += " · paused";
        SetText(_phase, ref _phaseText, phase);
        SetClass(_phase, "focus", e.Phase == Phase.Focus && !e.IsPaused);
        SetClass(_phase, "break", e.IsBreak && !e.IsPaused);

        var t = e.Phase == Phase.Idle ? idleDuration : e.Remaining;
        int secs = (int)Math.Ceiling(t.TotalSeconds);
        SetText(_clock, ref _clockText, $"{secs / 60:00}:{secs % 60:00}");
        SetClass(_clock, "paused", e.IsPaused);

        bool focus = e.Phase == Phase.Focus;
        Sensitive(_start, !focus);
        Sensitive(_pause, e.Phase != Phase.Idle);
        if (_pauseText != (e.IsPaused ? "Resume" : "Pause")) { _pauseText = e.IsPaused ? "Resume" : "Pause"; gtk_button_set_label(_pause, _pauseText); }
        Sensitive(_stop, e.Phase != Phase.Idle);
        Sensitive(_skip, e.IsBreak);
        Sensitive(_chips, !focus);
        Sensitive(_task, !focus);
    }
}
