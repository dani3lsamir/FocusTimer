using System.Diagnostics;
using FocusTimer.Core;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;
using static FocusTimer.Linux.UI.Ui;

namespace FocusTimer.Linux.UI;

/// <summary>Ajustes: duraciones, metas, categorías (añadir, renombrar, ordenar, borrar), inicio con la sesión y datos.</summary>
internal sealed class SettingsPage
{
    /// <summary>Cambió algo; el argumento indica si cambiaron las categorías.</summary>
    public event Action<bool>? SettingsChanged;

    private readonly AppSettings _s;
    private readonly string _dataFolder;
    private readonly nint _focus, _short, _long, _every, _daily, _weekly, _cats, _name, _catError, _startup;
    private readonly List<nint> _spins;
    private string _catErrorText = "";
    private bool _loading;
    public nint Widget { get; }

    public SettingsPage(AppSettings settings, string dataFolder, nint window)
    {
        _s = settings;
        _dataFolder = dataFolder;
        var box = VBox(4);
        Margins(box, 6, 16, 16, 16);

        _focus = Spin(1, 180, 1, OnNumbersChanged);
        _short = Spin(1, 60, 1, OnNumbersChanged);
        _long = Spin(1, 120, 1, OnNumbersChanged);
        _every = Spin(1, 12, 1, OnNumbersChanged);
        _daily = Spin(1, 50, 1, OnNumbersChanged);
        _weekly = Spin(0, 10080, 30, OnWeeklyChanged);
        _spins = [_focus, _short, _long, _every, _daily, _weekly];

        Section(box, "Durations (minutes)");
        Field(box, "Focus", _focus);
        Field(box, "Short break", _short);
        Field(box, "Long break", _long);
        Field(box, "Long break every (pomodoros)", _every);

        Section(box, "Goals");
        Field(box, "Daily goal (completed pomodoros)", _daily);

        Section(box, "Categories");
        _cats = gtk_list_box_new();
        Signals.On(_cats, "selected-rows-changed", OnCategorySelected);
        var catScroll = Scroll(_cats);
        gtk_widget_set_size_request(catScroll, -1, 120);
        var arrows = VBox(4);
        Add(arrows, Tip(Button("▲", () => Move(-1)), "Move up"));
        Add(arrows, Tip(Button("▼", () => Move(+1)), "Move down"));
        Add(arrows, Tip(Button("✕", () => DeleteSelected(window)), "Delete category"));
        var catRow = HBox(6);
        Add(catRow, catScroll, expand: true);
        Add(catRow, arrows);
        Add(box, catRow);

        _name = gtk_entry_new();
        gtk_entry_set_max_length(_name, 40);
        Signals.On(_name, "activate", AddCategory); // Enter solo añade (renombrar es explícito)
        var nameRow = HBox(6);
        Add(nameRow, _name, expand: true);
        Add(nameRow, Button("Add", AddCategory));
        Add(nameRow, Button("Rename", RenameSelected));
        gtk_widget_set_margin_top(nameRow, 4);
        Add(box, nameRow);
        _catError = WrapLabel("", "error");
        Add(box, _catError);
        Field(box, "Weekly goal for this category (min, 0 = none)", _weekly);
        Add(box, WrapLabel("Renaming or deleting doesn't change the CSV: past sessions keep counting.", "small"));

        Section(box, "System");
        _startup = gtk_check_button_new_with_label("Start at login");
        Signals.On(_startup, "toggled", () =>
        {
            if (_loading) return;
            bool on = gtk_toggle_button_get_active(_startup) != 0;
            if (!Autostart.SetEnabled(on)) { _loading = true; gtk_toggle_button_set_active(_startup, Autostart.IsEnabled() ? 1 : 0); _loading = false; }
        });
        Add(box, _startup);
        var open = Button("Open data folder", () => OpenDataFolder(window));
        gtk_widget_set_halign(open, AlignStart);
        Add(box, open);
        Add(box, WrapLabel(dataFolder, "small"));
        Add(box, WrapLabel("100% offline: no data leaves this PC. sessions.csv is the export.", "small"));
        Widget = Scroll(box);
        LoadValues();
    }

    private static nint Tip(nint w, string tip) { gtk_widget_set_tooltip_text(w, tip); return w; }

    private static void Section(nint box, string title)
    {
        var l = Label(title, "heading");
        gtk_widget_set_margin_top(l, 12);
        Add(box, l);
    }

    private static void Field(nint box, string label, nint control)
    {
        var row = HBox(8);
        var l = WrapLabel(label, "muted");
        Add(row, l, expand: true);
        gtk_widget_set_valign(control, AlignCenter);
        Add(row, control);
        Add(box, row);
    }

    /// <summary>Confirma números escritos a mano sin haber salido del campo (antes de cerrar).</summary>
    public void CommitEdits()
    {
        foreach (var s in _spins) gtk_spin_button_update(s);
    }

    private void LoadValues()
    {
        _loading = true;
        gtk_spin_button_set_value(_focus, _s.FocusMinutes);
        gtk_spin_button_set_value(_short, _s.ShortBreakMinutes);
        gtk_spin_button_set_value(_long, _s.LongBreakMinutes);
        gtk_spin_button_set_value(_every, _s.LongBreakEvery);
        gtk_spin_button_set_value(_daily, _s.DailyGoalPomodoros);
        gtk_toggle_button_set_active(_startup, Autostart.IsEnabled() ? 1 : 0);
        _loading = false;
        RefreshCategoryList(_s.Categories.FirstOrDefault()?.Id);
    }

    private static string ItemText(CategoryDef c) =>
        c.WeeklyGoalMinutes > 0 ? $"{c.Name}   ·   goal {DurationText.Minutes(c.WeeklyGoalMinutes)}/wk" : c.Name;

    private void RefreshCategoryList(string? selectId)
    {
        bool was = _loading;
        _loading = true;
        DestroyChildren(_cats);
        foreach (var c in _s.Categories) gtk_list_box_insert(_cats, Label(ItemText(c)), -1);
        gtk_widget_show_all(_cats);
        int idx = Math.Max(0, _s.Categories.FindIndex(c => c.Id == selectId));
        gtk_list_box_select_row(_cats, gtk_list_box_get_row_at_index(_cats, idx));
        _loading = was;
        OnCategorySelected();
    }

    private int SelectedIndex => gtk_list_box_get_selected_row(_cats) is var row and not 0 ? gtk_list_box_row_get_index(row) : -1;

    private CategoryDef? Selected => SelectedIndex is var i and >= 0 && i < _s.Categories.Count ? _s.Categories[i] : null;

    private void OnCategorySelected()
    {
        var c = Selected;
        bool was = _loading;
        _loading = true;
        Sensitive(_weekly, c is not null);
        gtk_spin_button_set_value(_weekly, c?.WeeklyGoalMinutes ?? 0);
        if (c is not null) gtk_entry_set_text(_name, c.Name);
        _loading = was;
        SetText(_catError, ref _catErrorText, "");
    }

    private void OnNumbersChanged()
    {
        if (_loading) return;
        _s.FocusMinutes = gtk_spin_button_get_value_as_int(_focus);
        _s.ShortBreakMinutes = gtk_spin_button_get_value_as_int(_short);
        _s.LongBreakMinutes = gtk_spin_button_get_value_as_int(_long);
        _s.LongBreakEvery = gtk_spin_button_get_value_as_int(_every);
        _s.DailyGoalPomodoros = gtk_spin_button_get_value_as_int(_daily);
        SettingsChanged?.Invoke(false);
    }

    private void OnWeeklyChanged()
    {
        if (_loading || Selected is not { } c) return;
        c.WeeklyGoalMinutes = gtk_spin_button_get_value_as_int(_weekly);
        if (gtk_list_box_get_selected_row(_cats) is var row and not 0)
            gtk_label_set_text(gtk_bin_get_child(row), ItemText(c)); // solo esa línea
        SettingsChanged?.Invoke(false);
    }

    private void Fail(string? err) => SetText(_catError, ref _catErrorText, err ?? "");

    private void AddCategory()
    {
        var err = Categories.Add(_s, GetText(_name), out var added);
        Fail(err);
        if (err is not null) return;
        RefreshCategoryList(added!.Id);
        SettingsChanged?.Invoke(true);
    }

    private void RenameSelected()
    {
        if (Selected is not { } c) return;
        var err = Categories.Rename(_s, c.Id, GetText(_name));
        Fail(err);
        if (err is not null) return;
        RefreshCategoryList(c.Id);
        SettingsChanged?.Invoke(true);
    }

    private void Move(int delta)
    {
        if (Selected is not { } c || !Categories.Move(_s, c.Id, delta)) return;
        RefreshCategoryList(c.Id);
        SettingsChanged?.Invoke(true);
    }

    private void DeleteSelected(nint window)
    {
        if (Selected is not { } c) return;
        if (_s.Categories.Count <= 1) { Fail("Keep at least one category."); return; }
        if (!MainWindow.Confirm(window,
            $"Delete the category \"{c.Name}\"?\n\nPast sessions stay in sessions.csv and keep showing under their old name.")) return;
        int index = SelectedIndex;
        var err = Categories.Remove(_s, c.Id);
        Fail(err);
        if (err is not null) return;
        RefreshCategoryList(_s.Categories[Math.Clamp(index, 0, _s.Categories.Count - 1)].Id);
        SettingsChanged?.Invoke(true);
    }

    private void OpenDataFolder(nint window)
    {
        try
        {
            Directory.CreateDirectory(_dataFolder);
            // GIO abre el gestor de archivos predeterminado (Nemo, Dolphin, Nautilus...) sin depender de xdg-utils.
            if (gtk_show_uri_on_window(window, new Uri(_dataFolder).AbsoluteUri, 0, 0) != 0) return;
            using var _ = Process.Start(new ProcessStartInfo("xdg-open", [_dataFolder]) { UseShellExecute = false });
        }
        catch (Exception e) { Fail("Couldn't open the folder: " + e.Message); }
    }
}
