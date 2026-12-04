using FocusTimer.Core;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;
using static FocusTimer.Linux.UI.Ui;

namespace FocusTimer.Linux.UI;

/// <summary>
/// Ventana única con cuatro pestañas. La lógica (temporizador, CSV, avisos, título, progreso) está en
/// <see cref="FocusController"/>, compartida con la versión de Windows; aquí solo hay GTK.
/// </summary>
internal sealed class MainWindow
{
    private static readonly string[] PageNames = ["pomodoro", "timers", "dashboard", "settings"];

    private readonly FocusController _c;
    private readonly nint _window, _header, _headerTitle, _stack;
    private readonly nint[] _tabs;
    private readonly PomodoroPage _pomodoro = new();
    private readonly TimersPage _timers;
    private readonly DashboardPanel _dashboard = new();
    private readonly SettingsPage _settings;
    private readonly string _iconPath;
    private readonly bool _x11;
    private int _page;
    private uint _tickSource, _tickInterval, _saveSource;
    private string _title = "";
    private volatile bool _beepPending;

    public nint Handle => _window;

    public MainWindow(nint app, DataPaths paths)
    {
        _c = new FocusController(paths);
        _iconPath = WriteIcon(paths);
        Autostart.RefreshPathIfEnabled();

        _x11 = IsX11Display();
        _window = gtk_application_window_new(app);
        gtk_window_set_title(_window, "FocusTimer");
        gtk_window_set_default_size(_window, 380, 680);
        gtk_window_set_resizable(_window, 0);
        if (_iconPath.Length > 0) gtk_window_set_icon_from_file(_window, _iconPath, 0);

        // Barra de título propia (negra, como el resto). Cinnamon dibuja bien las barras GTK.
        _header = gtk_header_bar_new();
        // Título con "…" si es largo: así nunca ensancha la ventana.
        _headerTitle = Label("FocusTimer", "title");
        gtk_label_set_ellipsize(_headerTitle, EllipsizeEnd);
        gtk_label_set_max_width_chars(_headerTitle, 1);
        gtk_widget_set_hexpand(_headerTitle, 1);
        gtk_label_set_xalign(_headerTitle, 0.5f);
        gtk_header_bar_set_custom_title(_header, _headerTitle);
        gtk_header_bar_set_show_close_button(_header, 1);
        gtk_header_bar_set_decoration_layout(_header, ":minimize,close");
        gtk_window_set_titlebar(_window, _header);

        _timers = new TimersPage(_c.Timers, _c.Settings);
        _settings = new SettingsPage(_c.Settings, paths.Root, _window);

        _stack = gtk_stack_new();
        gtk_widget_set_size_request(_stack, 380, 620);
        gtk_stack_add_named(_stack, _pomodoro.Widget, PageNames[0]);
        gtk_stack_add_named(_stack, _timers.Widget, PageNames[1]);
        gtk_stack_add_named(_stack, Scroll(_dashboard.Widget), PageNames[2]);
        gtk_stack_add_named(_stack, _settings.Widget, PageNames[3]);

        string[] labels = ["Pomodoro", "Timers", "Dashboard", "Settings"];
        _tabs = new nint[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            _tabs[i] = Button(labels[i], () => ShowPage(index), "nav");
            gtk_widget_set_tooltip_text(_tabs[i], $"Ctrl+{i + 1}");
        }
        var nav = Row(0, _tabs);
        var root = VBox();
        Add(root, nav);
        Add(root, _stack, expand: true);
        gtk_container_add(_window, root);

        // --- Pomodoro ---
        _pomodoro.SetCategories(_c.Settings, _c.Settings.LastCategoryId);
        _pomodoro.SetRecentTasks(_c.Settings.RecentTasks, _c.Settings.LastTask);
        _pomodoro.SetStatus(_c.StartupNote);
        _pomodoro.StartClicked += () =>
        {
            _c.StartFocus(_pomodoro.SelectedCategoryId, _pomodoro.TaskText);
            _pomodoro.SetRecentTasks(_c.Settings.RecentTasks, _c.Settings.LastTask);
            SetUrgent(false);
            Refresh();
        };
        _pomodoro.PauseClicked += () => { _c.TogglePause(); Refresh(); };
        _pomodoro.StopClicked += () => { _c.Stop(); Refresh(); };
        _pomodoro.SkipClicked += () => { _c.SkipBreak(); Refresh(); };
        _timers.PresetsChanged += () => _c.SaveSettings();
        _timers.BoardChanged += Refresh;
        _settings.SettingsChanged += categoriesChanged =>
        {
            _c.ApplySettings(); // las duraciones nuevas se aplican desde la próxima fase
            if (categoriesChanged) _pomodoro.SetCategories(_c.Settings, _pomodoro.SelectedCategoryId);
            ScheduleSave();
            Refresh();
        };

        _c.StatusChanged += _pomodoro.SetStatus;
        _c.NotificationRequested += Notify;
        _c.StatsChanged += RefreshStats;
        _c.TimerFinished += _ => _timers.RebuildRows();

        Signals.OnEvent(_window, "delete-event", _ => !ConfirmClose());
        Signals.OnEvent(_window, "focus-in-event", _ => { SetUrgent(false); return false; });
        Signals.OnEvent(_window, "key-press-event", OnKey);

        RestorePosition();
        gtk_widget_show_all(_window);
        ShowPage(0);
        RefreshStats();
        Refresh();
    }

    public void Present() => gtk_window_present(_window);

    // ------------------------------------------------------------------ ciclo

    private void Refresh()
    {
        _pomodoro.Update(_c.Engine, TimeSpan.FromMinutes(_c.Settings.FocusMinutes));
        if (_page == 1) _timers.UpdateRows();
        string title = _c.WindowTitle();
        if (title != _title)
        {
            _title = title;
            gtk_window_set_title(_window, title);      // lista de ventanas de Cinnamon
            gtk_label_set_text(_headerTitle, title);    // barra de título
        }
        var (state, fraction) = _c.Progress();
        Desktop.SetWindowProgress(_window, state == ProgressState.None ? 0 : Math.Max(1, (int)Math.Round(fraction * 100)));
        if (_beepPending) { _beepPending = false; gdk_beep(); }
        ScheduleTick();
    }

    /// <summary>Cada 500 ms mientras algo corre; cada 30 s en reposo (cambio de día, reintentos).</summary>
    private void ScheduleTick()
    {
        uint interval = _c.NeedsFastTick ? 500u : 30_000u;
        if (_tickSource != 0 && _tickInterval == interval) return;
        if (_tickSource != 0) G.g_source_remove(_tickSource);
        _tickInterval = interval;
        uint self = 0;
        self = _tickSource = Signals.Timeout(interval, () =>
        {
            if (_tickSource != self) return false;
            _c.Tick();
            Refresh();
            return _tickSource == self;
        });
    }

    /// <summary>Agrupa cambios seguidos de ajustes en una sola escritura.</summary>
    private void ScheduleSave()
    {
        if (_saveSource != 0) G.g_source_remove(_saveSource);
        _saveSource = Signals.Timeout(500, () => { _saveSource = 0; _c.SaveSettings(); return false; });
    }

    private void RefreshStats()
    {
        var st = _c.ComputeStats();
        _pomodoro.Goals.SetData(st, _c.Settings);
        if (_page == 2) _dashboard.SetData(st, _c.Settings);
    }

    private void ShowPage(int index)
    {
        _page = index;
        gtk_stack_set_visible_child_name(_stack, PageNames[index]);
        for (int i = 0; i < _tabs.Length; i++) SetClass(_tabs[i], "selected", i == index);
        if (index == 1) _timers.RebuildRows();
        if (index == 2) RefreshStats();
    }

    // ------------------------------------------------------------------ avisos

    private void Notify(string title, string body)
    {
        if (gtk_window_is_active(_window) == 0) SetUrgent(true); // el botón del panel parpadea
        string icon = _iconPath.Length > 0 ? _iconPath : "dialog-information";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            if (!Desktop.Notify(title, body, icon)) _beepPending = true; // sin servidor de notificaciones: pitido
        });
    }

    /// <summary>X11: marca de urgencia de la ventana (Cinnamon). Todos: LauncherEntry (KDE Plasma, también en Wayland).</summary>
    private void SetUrgent(bool urgent)
    {
        gtk_window_set_urgency_hint(_window, urgent ? 1 : 0);
        Desktop.SetUrgent(urgent);
    }

    // ------------------------------------------------------------------ teclado y cierre

    /// <summary>Ctrl+1…4 cambia de pestaña. Espacio pausa/reanuda (pestaña Pomodoro, sin estar escribiendo).</summary>
    private bool OnKey(nint ev)
    {
        if (gdk_event_get_keyval(ev, out uint key) == 0) return false;
        gdk_event_get_state(ev, out uint state);
        if ((state & ControlMask) != 0 && key >= Key1 && key < Key1 + 4)
        {
            ShowPage((int)(key - Key1));
            return true;
        }
        if (key == KeySpace && _page == 0 && _c.Engine.Phase != Phase.Idle && !IsTyping())
        {
            _c.TogglePause();
            Refresh();
            return true;
        }
        return false;
    }

    private bool IsTyping()
    {
        nint focus = gtk_window_get_focus(_window);
        return focus != 0 && G.g_type_check_instance_is_a(focus, gtk_entry_get_type()) != 0; // incluye spin y combo
    }

    /// <summary>Devuelve true si se puede cerrar.</summary>
    private bool ConfirmClose()
    {
        _settings.CommitEdits();
        if (_c.CloseQuestion() is { } question && !Confirm(_window, question)) return false;
        if (_x11) // en Wayland la ventana no conoce su posición (siempre 0,0): no se guarda
        {
            gtk_window_get_position(_window, out int x, out int y);
            _c.Settings.WindowX = x;
            _c.Settings.WindowY = y;
        }
        if (_saveSource != 0) { G.g_source_remove(_saveSource); _saveSource = 0; }
        _c.Shutdown(); // guarda el enfoque en curso como incompleto y los ajustes
        Desktop.SetWindowProgress(_window, 0);
        SetUrgent(false);
        return true;
    }

    public static bool Confirm(nint parent, string question)
    {
        var dialog = gtk_message_dialog_new(parent, 1 | 2 /* modal, destroy with parent */, 2 /* question */,
            4 /* yes/no */, "%s", question);
        gtk_window_set_title(dialog, "FocusTimer");
        int response = gtk_dialog_run(dialog);
        gtk_widget_destroy(dialog);
        return response == ResponseYes;
    }

    private void RestorePosition()
    {
        if (_x11 && _c.Settings.WindowX is int x && _c.Settings.WindowY is int y && x > -200 && y > -50)
            gtk_window_move(_window, x, y);
    }

    /// <summary>Copia el icono embebido a la carpeta de datos (para la ventana y las notificaciones).</summary>
    private static string WriteIcon(DataPaths paths)
    {
        string path = Path.Combine(paths.Root, "icon.png");
        try
        {
            if (!File.Exists(path))
            {
                using var src = typeof(MainWindow).Assembly.GetManifestResourceStream("FocusTimer.icon.png");
                if (src is null) return "";
                using var dst = File.Create(path);
                src.CopyTo(dst);
            }
            return path;
        }
        catch (IOException) { return ""; }
    }
}
