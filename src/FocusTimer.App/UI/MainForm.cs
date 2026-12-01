using FocusTimer.App.Native;
using FocusTimer.Core;

namespace FocusTimer.App.UI;

/// <summary>Ventana única con cuatro pestañas (Pomodoro, Timers, Dashboard, Settings). Conecta el motor del temporizador con la UI, el CSV y Windows.</summary>
internal sealed class MainForm : Form
{
    private static readonly uint TaskbarButtonCreated = Win32.RegisterWindowMessage("TaskbarButtonCreated");

    private readonly FocusController _c;
    private readonly TaskbarProgress _taskbar = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    /// <summary>Agrupa cambios seguidos de ajustes (p. ej. flechas de un número) en una sola escritura.</summary>
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 500 };

    private readonly TimerView _timerView = new();
    private readonly TimersView _timersView;
    private readonly DashboardView _dashboard = new();
    private readonly Panel _dashboardHost;
    private readonly SettingsView _settingsView;
    private readonly NavTab[] _tabs;
    private readonly Control[] _pages;

    public MainForm(DataPaths paths)
    {
        _c = new FocusController(paths);
        RegisterWithWindows();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _c.SaveSettings(); };
        _c.StatusChanged += text => _timerView.SetStatus(text);
        _c.NotificationRequested += Notify;
        _c.StatsChanged += RefreshStats;
        _c.TimerFinished += _ => _timersView?.RebuildRows();

        // --- Ventana ---
        Text = "FocusTimer";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        ClientSize = new Size(380, 620);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.Back;
        ForeColor = Theme.Text;
        Font = Theme.Normal;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath); } catch (Exception) { }

        // --- Pestañas ---
        _dashboardHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Back };
        _dashboard.Width = 364;
        _dashboard.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        _dashboardHost.Controls.Add(_dashboard);
        _settingsView = new SettingsView(_c.Settings, paths.Root);
        _timersView = new TimersView(_c.Timers, _c.Settings);
        _timersView.PresetsChanged += (_, _) => _c.SaveSettings();
        _timersView.BoardChanged += (_, _) => RefreshTimer();
        _pages = [_timerView, _timersView, _dashboardHost, _settingsView];
        foreach (var p in _pages) { p.Dock = DockStyle.Fill; p.Visible = false; }

        _tabs = [new NavTab("Pomodoro"), new NavTab("Timers"), new NavTab("Dashboard"), new NavTab("Settings")];
        var nav = new TableLayoutPanel { Dock = DockStyle.Top, Height = 40, ColumnCount = _tabs.Length, BackColor = Theme.Back, Margin = new Padding(0) };
        for (int i = 0; i < _tabs.Length; i++)
        {
            int index = i;
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / _tabs.Length));
            _tabs[i].Dock = DockStyle.Fill;
            _tabs[i].Margin = new Padding(0);
            _tabs[i].Click += (_, _) => ShowPage(index);
            nav.Controls.Add(_tabs[i], i, 0);
        }
        var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
        content.Controls.AddRange(_pages);
        Controls.Add(content);
        Controls.Add(nav);

        // --- Pomodoro ---
        _timerView.SetCategories(_c.Settings, _c.Settings.LastCategoryId);
        _timerView.SetRecentTasks(_c.Settings.RecentTasks, _c.Settings.LastTask);
        _timerView.SetStatus(_c.StartupNote);
        _timerView.StartClicked += (_, _) => StartFocus();
        _timerView.PauseClicked += (_, _) => { _c.TogglePause(); RefreshTimer(); };
        _timerView.StopClicked += (_, _) => { _c.Stop(); RefreshTimer(); };
        _timerView.SkipClicked += (_, _) => { _c.SkipBreak(); RefreshTimer(); };
        _settingsView.SettingsChanged += OnSettingsChanged;

        _timer.Tick += (_, _) => OnTick();
        RestorePosition();
        ShowPage(0);
        RefreshStats();
        RefreshTimer();
    }

    // ------------------------------------------------------------------ inicio / cierre

    /// <summary>Icono y nombre para los toasts, y ruta de "Iniciar con Windows" si el .exe se movió.</summary>
    private void RegisterWithWindows()
    {
        string? icon = Path.Combine(_c.Paths.Root, "icon.png");
        try
        {
            if (!File.Exists(icon))
            {
                using var src = typeof(MainForm).Assembly.GetManifestResourceStream("FocusTimer.icon.png");
                if (src is not null) { using var dst = File.Create(icon); src.CopyTo(dst); } else icon = null;
            }
        }
        catch (IOException) { icon = null; }
        Toast.Register("FocusTimer", icon);
        StartupRegistration.RefreshPathIfEnabled();
    }

    private void RestorePosition()
    {
        if (_c.Settings.WindowX is int x && _c.Settings.WindowY is int y &&
            Screen.AllScreens.Any(s => s.WorkingArea.Contains(x + 60, y + 20)))
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(x, y);
        }
        else StartPosition = FormStartPosition.CenterScreen;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.UseDarkTitleBar(Handle);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _taskbar.Init();
        RefreshTimer();
        RefreshStats(); // alturas de los paneles pintados ya con el DPI real
        AcceptButton = _timerView.StartButton;
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        BeginInvoke(RefreshStats);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        Win32.StopFlash(Handle);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ValidateChildren(); // confirma un número escrito en Settings sin haber salido del campo
        if (e.CloseReason == CloseReason.UserClosing && _c.CloseQuestion() is { } question)
        {
            var answer = MessageBox.Show(this, question,
                "FocusTimer", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) { e.Cancel = true; return; }
        }
        if (WindowState == FormWindowState.Normal)
        {
            _c.Settings.WindowX = Left;
            _c.Settings.WindowY = Top;
        }
        _saveTimer.Stop();
        _c.Shutdown(); // guarda el enfoque en curso como incompleto y los ajustes
        _timer.Stop();
        _taskbar.Dispose();
        base.OnFormClosing(e);
    }

    /// <summary>Ctrl+1…4 cambia de pestaña. Espacio pausa/reanuda el pomodoro (en la pestaña Pomodoro, sin estar escribiendo).</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is >= (Keys.Control | Keys.D1) and <= (Keys.Control | Keys.D4))
        {
            int page = (int)(keyData & ~Keys.Control) - (int)Keys.D1;
            if (page < _pages.Length) { ShowPage(page); return true; }
        }
        if (keyData == Keys.Space && _timerView.Visible && _c.Engine.Phase != Phase.Idle && !IsTyping())
        {
            _c.TogglePause();
            RefreshTimer();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>True si el foco está en un campo de texto (ahí Espacio debe escribir un espacio).</summary>
    private bool IsTyping()
    {
        Control? c = ActiveControl;
        while (c is ContainerControl { ActiveControl: { } inner }) c = inner;
        return c is TextBoxBase or ComboBox or NumericUpDown or UpDownBase;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)TaskbarButtonCreated && TaskbarButtonCreated != 0)
        {
            _taskbar.Reset();
            UpdateTaskbar();
        }
        else if (m.Msg == (int)Win32.ShowWindowMessage && Win32.ShowWindowMessage != 0)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Win32.SetForegroundWindow(Handle);
        }
        base.WndProc(ref m);
    }

    // ------------------------------------------------------------------ acciones

    private void StartFocus()
    {
        _c.StartFocus(_timerView.SelectedCategoryId, _timerView.TaskText);
        _timerView.SetRecentTasks(_c.Settings.RecentTasks, _c.Settings.LastTask);
        Win32.StopFlash(Handle);
        RefreshTimer();
    }

    private void OnTick()
    {
        _c.Tick();
        if (_timersView.Visible) _timersView.UpdateRows();
        RefreshTimer();
    }

    private void Notify(string title, string body)
    {
        if (Form.ActiveForm != this) Win32.FlashUntilFocused(Handle);
        Toast.ShowAsync(title, body, onFailure: () => Win32.MessageBeep(0x40 /* MB_ICONASTERISK */));
    }

    private void OnSettingsChanged(bool categoriesChanged)
    {
        _c.ApplySettings(); // las duraciones nuevas se aplican desde la próxima fase
        if (categoriesChanged) _timerView.SetCategories(_c.Settings, _timerView.SelectedCategoryId);
        _saveTimer.Stop();
        _saveTimer.Start();
        RefreshTimer();
    }

    // ------------------------------------------------------------------ refresco

    private void ShowPage(int index)
    {
        for (int i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visible = i == index;
            _tabs[i].SetSelected(i == index);
        }
        AcceptButton = index == 0 ? _timerView.StartButton : null;
        if (_pages[index] == _dashboardHost) RefreshStats();
        if (_pages[index] == _timersView) _timersView.RebuildRows();
    }

    private void RefreshStats()
    {
        var st = _c.ComputeStats();
        _timerView.Goals.SetData(st.Today, _c.Settings.DailyGoalPomodoros, st.Streak, st.Week, _c.Settings);
        if (_dashboardHost.Visible)
        {
            _dashboard.Width = _dashboardHost.ClientSize.Width;
            _dashboard.SetData(st.Today, st.Week, st.Streak, _c.Settings);
            // Si al crecer apareció la barra de desplazamiento, se ajusta al ancho que queda.
            if (_dashboard.Width != _dashboardHost.ClientSize.Width) _dashboard.Width = _dashboardHost.ClientSize.Width;
        }
    }

    private void RefreshTimer()
    {
        _timerView.UpdateState(_c.Engine, TimeSpan.FromMinutes(_c.Settings.FocusMinutes));
        int interval = _c.NeedsFastTick ? 500 : 30_000;
        if (_timer.Interval != interval) _timer.Interval = interval;
        if (!_timer.Enabled) _timer.Start();
        string title = _c.WindowTitle();
        if (Text != title) Text = title;
        UpdateTaskbar();
    }

    private void UpdateTaskbar()
    {
        if (!IsHandleCreated) return;
        var (state, fraction) = _c.Progress();
        _taskbar.Set(Handle, state switch
        {
            ProgressState.Focus => TaskbarState.Focus,
            ProgressState.Break => TaskbarState.Break,
            ProgressState.Paused => TaskbarState.Paused,
            _ => TaskbarState.None,
        }, fraction);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _saveTimer.Dispose(); _taskbar.Dispose(); }
        base.Dispose(disposing);
    }
}
