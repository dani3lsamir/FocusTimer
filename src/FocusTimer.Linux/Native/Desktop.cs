using System.Runtime.InteropServices;

namespace FocusTimer.Linux.Native;

/// <summary>
/// Integración con el escritorio (todo local): notificaciones (libnotify → servidor de notificaciones
/// del escritorio por D-Bus de sesión) y progreso en la lista de ventanas de Cinnamon (libxapp).
/// Ambas bibliotecas son opcionales: si faltan, la app sigue funcionando sin esa parte.
/// </summary>
internal static unsafe class Desktop
{
    private static readonly delegate* unmanaged[Cdecl]<nint, nint, nint, nint> NotifyNew;
    private static readonly delegate* unmanaged[Cdecl]<nint, nint, int> NotifyShow;
    private static readonly delegate* unmanaged[Cdecl]<nint, int, void> XappProgress;
    private static readonly bool NotifyReady;
    private static int _lastProgress = -1;

    static Desktop()
    {
        if (NativeLibrary.TryLoad("libnotify.so.4", out var notify) &&
            NativeLibrary.TryGetExport(notify, "notify_init", out var init) &&
            NativeLibrary.TryGetExport(notify, "notify_notification_new", out var create) &&
            NativeLibrary.TryGetExport(notify, "notify_notification_show", out var show))
        {
            NotifyNew = (delegate* unmanaged[Cdecl]<nint, nint, nint, nint>)create;
            NotifyShow = (delegate* unmanaged[Cdecl]<nint, nint, int>)show;
            nint name = Marshal.StringToCoTaskMemUTF8("FocusTimer");
            NotifyReady = ((delegate* unmanaged[Cdecl]<nint, int>)init)(name) != 0;
            // libnotify guarda el puntero del nombre: no se libera.
        }
        if (NativeLibrary.TryLoad("libxapp.so.1", out var xapp) &&
            NativeLibrary.TryGetExport(xapp, "xapp_set_window_progress", out var progress))
            XappProgress = (delegate* unmanaged[Cdecl]<nint, int, void>)progress;
    }

    /// <summary>Muestra una notificación del escritorio. Devuelve false si no hay servidor de notificaciones.</summary>
    public static bool Notify(string title, string body, string icon)
    {
        if (!NotifyReady) return false;
        nint t = Marshal.StringToCoTaskMemUTF8(title), b = Marshal.StringToCoTaskMemUTF8(body), i = Marshal.StringToCoTaskMemUTF8(icon);
        try
        {
            nint n = NotifyNew(t, b, i);
            if (n == 0) return false;
            bool ok = NotifyShow(n, 0) != 0;
            G.g_object_unref(n);
            return ok;
        }
        finally
        {
            Marshal.FreeCoTaskMem(t); Marshal.FreeCoTaskMem(b); Marshal.FreeCoTaskMem(i);
        }
    }

    /// <summary>Progreso 0–100 en el botón de la lista de ventanas de Cinnamon (0 lo oculta).</summary>
    public static void SetWindowProgress(nint window, int percent)
    {
        if (XappProgress == null || percent == _lastProgress) return;
        _lastProgress = percent;
        XappProgress(window, Math.Clamp(percent, 0, 100));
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

    public static bool IsEnabled() => File.Exists(FilePath);

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            if (!enabled) { File.Delete(FilePath); return true; }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath,
                "[Desktop Entry]\nType=Application\nName=FocusTimer\nComment=Pomodoro timer\n" +
                $"Exec=\"{Exec}\"\nIcon=focustimer\nTerminal=false\nX-GNOME-Autostart-enabled=true\n");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Si el ejecutable se movió, actualiza la ruta.</summary>
    public static void RefreshPathIfEnabled()
    {
        try
        {
            if (IsEnabled() && !File.ReadAllText(FilePath).Contains($"Exec=\"{Exec}\"")) SetEnabled(true);
        }
        catch (IOException) { }
    }
}
