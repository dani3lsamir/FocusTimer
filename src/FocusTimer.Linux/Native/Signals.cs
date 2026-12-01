using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FocusTimer.Linux.Native;

/// <summary>
/// Conecta señales de GTK a delegados de C#. Cada conexión guarda su delegado en una tabla; GTK avisa
/// (destroy notify) cuando el widget se destruye y la entrada se borra, así no quedan delegados huérfanos.
/// Ninguna excepción cruza a código nativo: se registran en error.log.
/// </summary>
internal static unsafe class Signals
{
    private static readonly Dictionary<nint, object> Handlers = [];
    private static nint _nextId = 1;

    /// <summary>Se llama con cualquier excepción ocurrida dentro de un callback.</summary>
    public static Action<Exception>? OnError;

    private static nint Store(object handler)
    {
        nint id = _nextId++;
        Handlers[id] = handler;
        return id;
    }

    /// <summary>Señales sin argumentos: clicked, toggled, changed, value-changed, activate.</summary>
    public static void On(nint widget, string signal, Action action) =>
        G.g_signal_connect_data(widget, signal, (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&Void2,
            Store(action), (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&Release, 0);

    /// <summary>Señales con un argumento puntero y valor de retorno bool (eventos: key-press, button-press, delete, focus-in).</summary>
    public static void OnEvent(nint widget, string signal, Func<nint, bool> handler) =>
        G.g_signal_connect_data(widget, signal, (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&Bool3,
            Store(handler), (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&Release, 0);

    /// <summary>Señal "draw" de un GtkDrawingArea: (cairo_t*, ancho, alto).</summary>
    public static void OnDraw(nint widget, Action<nint, int, int> draw) =>
        G.g_signal_connect_data(widget, "draw", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&Draw3,
            Store(draw), (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&Release, 0);

    /// <summary>Temporizador de GLib en el hilo de la UI. Devolver false lo detiene.</summary>
    public static uint Timeout(uint ms, Func<bool> tick) =>
        G.g_timeout_add(ms, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&Timeout1, Store(tick));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Void2(nint widget, nint data)
    {
        try { if (Handlers.TryGetValue(data, out var h)) ((Action)h)(); }
        catch (Exception e) { OnError?.Invoke(e); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Bool3(nint widget, nint ev, nint data)
    {
        try { return Handlers.TryGetValue(data, out var h) && ((Func<nint, bool>)h)(ev) ? 1 : 0; }
        catch (Exception e) { OnError?.Invoke(e); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Draw3(nint widget, nint cr, nint data)
    {
        try
        {
            if (Handlers.TryGetValue(data, out var h))
                ((Action<nint, int, int>)h)(cr, Gtk.gtk_widget_get_allocated_width(widget), Gtk.gtk_widget_get_allocated_height(widget));
        }
        catch (Exception e) { OnError?.Invoke(e); }
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Timeout1(nint data)
    {
        bool again = false;
        try { again = Handlers.TryGetValue(data, out var h) && ((Func<bool>)h)(); }
        catch (Exception e) { OnError?.Invoke(e); again = true; }
        if (!again) Handlers.Remove(data);
        return again ? 1 : 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Release(nint data, nint closure) => Handlers.Remove(data);
}
