using System.Runtime.InteropServices;

namespace FocusTimer.Linux.Native;

/// <summary>
/// Integración con el escritorio (todo local, por el D-Bus de sesión):
/// - Notificaciones con libnotify (Cinnamon, KDE Plasma, GNOME, XFCE...).
/// - Progreso en el botón de la ventana: libxapp en Cinnamon y la señal LauncherEntry
///   (com.canonical.Unity.LauncherEntry) en KDE Plasma, Dash to Dock, Plank, Latte...
/// - Marca de "requiere atención": la de X11 la pone GTK; LauncherEntry también funciona en Wayland.
/// libnotify y libxapp son opcionales: si faltan, la app sigue funcionando sin esa parte.
/// </summary>
internal static unsafe class Desktop
{
    public const string AppId = "io.github.dani3lsamir.FocusTimer";
    public const string DesktopFileId = AppId + ".desktop";

    private const string LauncherInterface = "com.canonical.Unity.LauncherEntry";
    private const string LauncherPath = "/io/github/dani3lsamir/FocusTimer/LauncherEntry";

    private static readonly delegate* unmanaged[Cdecl]<nint, nint, nint, nint> NotifyNew;
    private static readonly delegate* unmanaged[Cdecl]<nint, nint, int> NotifyShow;
    private static readonly delegate* unmanaged[Cdecl]<nint, nint, nint, void> NotifySetHintString;
    private static readonly delegate* unmanaged[Cdecl]<nint, int, void> XappProgress;
    private static readonly bool NotifyReady;

    private static nint _bus;
    private static int _xappProgress = -1, _launcherProgress = -1;
    private static bool _launcherUrgent;

    static Desktop()
    {
        if (NativeLibrary.TryLoad("libnotify.so.4", out var notify) &&
            NativeLibrary.TryGetExport(notify, "notify_init", out var init) &&
            NativeLibrary.TryGetExport(notify, "notify_notification_new", out var create) &&
            NativeLibrary.TryGetExport(notify, "notify_notification_show", out var show))
        {
            NotifyNew = (delegate* unmanaged[Cdecl]<nint, nint, nint, nint>)create;
            NotifyShow = (delegate* unmanaged[Cdecl]<nint, nint, int>)show;
            if (NativeLibrary.TryGetExport(notify, "notify_notification_set_hint_string", out var hint))
                NotifySetHintString = (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)hint;
            nint name = Marshal.StringToCoTaskMemUTF8("FocusTimer");
            NotifyReady = ((delegate* unmanaged[Cdecl]<nint, int>)init)(name) != 0;
            // libnotify guarda el puntero del nombre: no se libera.
        }
        if (NativeLibrary.TryLoad("libxapp.so.1", out var xapp) &&
            NativeLibrary.TryGetExport(xapp, "xapp_set_window_progress", out var progress))
            XappProgress = (delegate* unmanaged[Cdecl]<nint, int, void>)progress;
    }

    /// <summary>Usa la conexión D-Bus de sesión de la GtkApplication (ya abierta para la instancia única).</summary>
    public static void Init(nint app) => _bus = G.g_application_get_dbus_connection(app);

    /// <summary>Muestra una notificación del escritorio. Devuelve false si no hay servidor de notificaciones.</summary>
    public static bool Notify(string title, string body, string icon)
    {
        if (!NotifyReady) return false;
        nint t = Marshal.StringToCoTaskMemUTF8(title), b = Marshal.StringToCoTaskMemUTF8(body), i = Marshal.StringToCoTaskMemUTF8(icon);
        nint key = Marshal.StringToCoTaskMemUTF8("desktop-entry"), value = Marshal.StringToCoTaskMemUTF8(AppId);
        try
        {
            nint n = NotifyNew(t, b, i);
            if (n == 0) return false;
            // KDE Plasma y GNOME agrupan la notificación con la app (nombre e icono del .desktop).
            if (NotifySetHintString != null) NotifySetHintString(n, key, value);
            bool ok = NotifyShow(n, 0) != 0;
            G.g_object_unref(n);
            return ok;
        }
        finally
        {
            Marshal.FreeCoTaskMem(t); Marshal.FreeCoTaskMem(b); Marshal.FreeCoTaskMem(i);
            Marshal.FreeCoTaskMem(key); Marshal.FreeCoTaskMem(value);
        }
    }

    /// <summary>Progreso 0–100 en el botón de la ventana (0 lo oculta). Solo avisa cuando cambia el porcentaje.</summary>
    public static void SetWindowProgress(nint window, int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        if (XappProgress != null && percent != _xappProgress)
        {
            _xappProgress = percent;
            XappProgress(window, percent);
        }
        if (percent != _launcherProgress)
        {
            _launcherProgress = percent;
            EmitLauncher(progress: true, urgent: false);
        }
    }

    /// <summary>Marca (o quita) "requiere atención" en el panel por LauncherEntry. Funciona en Wayland.</summary>
    public static void SetUrgent(bool urgent)
    {
        if (urgent == _launcherUrgent) return;
        _launcherUrgent = urgent;
        EmitLauncher(progress: false, urgent: true);
    }

    /// <summary>
    /// com.canonical.Unity.LauncherEntry.Update("application://&lt;id&gt;.desktop", a{sv}).
    /// Es una señal de difusión en el bus de sesión: si ningún panel la escucha (p. ej. Cinnamon), no pasa nada.
    /// </summary>
    private static void EmitLauncher(bool progress, bool urgent)
    {
        if (_bus == 0) return;
        nint* entries = stackalloc nint[3];
        int count = 0;
        if (progress)
        {
            entries[count++] = Entry("progress", G.g_variant_new_double(Math.Max(0, _launcherProgress) / 100.0));
            entries[count++] = Entry("progress-visible", G.g_variant_new_boolean(_launcherProgress > 0 ? 1 : 0));
        }
        if (urgent) entries[count++] = Entry("urgent", G.g_variant_new_boolean(_launcherUrgent ? 1 : 0));

        nint* args = stackalloc nint[2];
        args[0] = G.g_variant_new_string("application://" + DesktopFileId);
        args[1] = G.g_variant_new_array(0, entries, (nuint)count);
        nint parameters = G.g_variant_new_tuple(args, 2); // flotante: emit_signal se queda con él
        G.g_dbus_connection_emit_signal(_bus, null, LauncherPath, LauncherInterface, "Update", parameters, 0);

        static nint Entry(string key, nint value) =>
            G.g_variant_new_dict_entry(G.g_variant_new_string(key), G.g_variant_new_variant(value));
    }
}

/// <summary>"Start at login": ~/.config/autostart/focustimer.desktop (estándar XDG, solo tu usuario).</summary>
internal static class Autostart
{
    private static string Dir => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x ? x
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart");

    private static string FilePath => Path.Combine(Dir, "focustimer.desktop");
    private static string Exec => Environment.ProcessPath ?? "focustimer";

    private static string Content() =>
        "[Desktop Entry]\nType=Application\nName=FocusTimer\nComment=Pomodoro timer\n" +
        $"Exec=\"{Exec}\"\nIcon={Desktop.AppId}\nTerminal=false\nX-GNOME-Autostart-enabled=true\n";

    public static bool IsEnabled() => File.Exists(FilePath);

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            if (!enabled) { File.Delete(FilePath); return true; }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, Content());
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Si el ejecutable se movió (p. ej. de ~/.local/bin a /usr/bin al instalar el paquete), lo actualiza.</summary>
    public static void RefreshPathIfEnabled()
    {
        try
        {
            if (IsEnabled() && File.ReadAllText(FilePath) != Content()) SetEnabled(true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
