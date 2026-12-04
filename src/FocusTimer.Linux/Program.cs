using FocusTimer.Core;
using FocusTimer.Linux.Native;
using FocusTimer.Linux.UI;

namespace FocusTimer.Linux;

internal static partial class LibC
{
    [System.Runtime.InteropServices.LibraryImport("libc", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf8)]
    public static partial int setenv(string name, string value, int overwrite);
}

internal static class Program
{
    private static int Main()
    {
        var paths = DataPaths.Default(); // ~/.local/share/FocusTimer
        paths.EnsureExists();
        Signals.OnError = e => Report(paths, e);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Report(paths, e.ExceptionObject as Exception);

        // FocusTimer no usa OpenGL: sin esto, GTK carga Mesa/LLVM solo para sondear la pantalla (+15 MB de RAM).
        // Debe ir antes de la primera llamada a GTK. Respeta un valor que ya haya puesto el usuario.
        if (Environment.GetEnvironmentVariable("GDK_GL") is null) LibC.setenv("GDK_GL", "disable", 0);

        // X11 (Cinnamon): WM_CLASS "focustimer"/"Focustimer" → StartupWMClass del .desktop.
        // Wayland (KDE Plasma, GNOME): GTK usa el id de la aplicación como app_id → io.github...FocusTimer.desktop.
        G.g_set_prgname("focustimer");
        G.g_set_application_name("FocusTimer");
        // GtkApplication = una sola instancia: abrirla otra vez trae al frente la ventana existente.
        nint app = Gtk.gtk_application_new(Desktop.AppId, 0);
        MainWindow? window = null;
        Signals.On(app, "activate", () =>
        {
            if (window is null)
            {
                Ui.LoadCss();
                Desktop.Init(app);
                window = new MainWindow(app, paths);
            }
            window.Present();
        });
        int status = G.g_application_run(app, 0, 0);
        G.g_object_unref(app);
        return status;
    }

    /// <summary>Errores inesperados: solo a un archivo local (error.log). Nunca se envía nada.</summary>
    private static void Report(DataPaths paths, Exception? ex)
    {
        try { File.AppendAllText(Path.Combine(paths.Root, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n"); }
        catch (IOException) { }
        Console.Error.WriteLine(ex);
    }
}
