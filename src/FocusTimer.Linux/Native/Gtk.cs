using System.Runtime.InteropServices;

namespace FocusTimer.Linux.Native;

// Enlaces mínimos a GTK 3 / GLib / Cairo / Pango (bibliotecas del sistema; nada de red).
// Los punteros a objetos GTK se manejan como nint.

internal static partial class G
{
    private const string GObject = "libgobject-2.0.so.0", GLib = "libglib-2.0.so.0", Gio = "libgio-2.0.so.0";

    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
    public static partial ulong g_signal_connect_data(nint instance, string signal, nint handler, nint data, nint destroyData, int flags);
    [LibraryImport(GObject)] public static partial void g_object_unref(nint obj);
    [LibraryImport(GObject)] public static partial int g_type_check_instance_is_a(nint instance, nuint type);
    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
    public static partial void g_object_set(nint obj, string prop, int value, nint end);

    [LibraryImport(GLib)] public static partial uint g_timeout_add(uint ms, nint fn, nint data);
    [LibraryImport(GLib)] public static partial int g_source_remove(uint id);
    [LibraryImport(GLib)] public static partial void g_list_free(nint list);
    [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)] public static partial void g_set_prgname(string name);
    [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)] public static partial void g_set_application_name(string name);

    [LibraryImport(Gio)] public static partial int g_application_run(nint app, int argc, nint argv);
    [LibraryImport(Gio)] public static partial nint g_application_get_dbus_connection(nint app);

    // D-Bus de sesión (local) y GVariant: solo para la señal LauncherEntry del panel (KDE Plasma, docks).
    [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int g_dbus_connection_emit_signal(nint connection, string? destination, string objectPath,
        string interfaceName, string signalName, nint parameters, nint error);
    [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint g_variant_new_string(string value);
    [LibraryImport(GLib)] public static partial nint g_variant_new_double(double value);
    [LibraryImport(GLib)] public static partial nint g_variant_new_boolean(int value);
    [LibraryImport(GLib)] public static partial nint g_variant_new_variant(nint value);
    [LibraryImport(GLib)] public static partial nint g_variant_new_dict_entry(nint key, nint value);
    [LibraryImport(GLib)] public static unsafe partial nint g_variant_new_array(nint childType, nint* children, nuint count);
    [LibraryImport(GLib)] public static unsafe partial nint g_variant_new_tuple(nint* children, nuint count);
}

internal static partial class Gtk
{
    private const string Lib = "libgtk-3.so.0", Gdk = "libgdk-3.so.0";

    // Aplicación y ventana
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_application_new(string id, int flags);
    [LibraryImport(Lib)] public static partial nint gtk_application_window_new(nint app);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_window_set_title(nint w, string title);
    [LibraryImport(Lib)] public static partial void gtk_window_set_default_size(nint w, int width, int height);
    [LibraryImport(Lib)] public static partial void gtk_window_set_resizable(nint w, int resizable);
    [LibraryImport(Lib)] public static partial void gtk_window_move(nint w, int x, int y);
    [LibraryImport(Lib)] public static partial void gtk_window_get_position(nint w, out int x, out int y);
    [LibraryImport(Lib)] public static partial void gtk_window_present(nint w);
    [LibraryImport(Lib)] public static partial void gtk_window_set_urgency_hint(nint w, int urgent);
    [LibraryImport(Lib)] public static partial int gtk_window_is_active(nint w);
    [LibraryImport(Lib)] public static partial nint gtk_window_get_focus(nint w);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial int gtk_window_set_icon_from_file(nint w, string file, nint error);
    [LibraryImport(Lib)] public static partial void gtk_window_set_titlebar(nint w, nint titlebar);
    [LibraryImport(Lib)] public static partial nint gtk_header_bar_new();
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_header_bar_set_title(nint bar, string title);
    [LibraryImport(Lib)] public static partial void gtk_header_bar_set_show_close_button(nint bar, int show);
    [LibraryImport(Lib)] public static partial void gtk_header_bar_set_custom_title(nint bar, nint title);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_header_bar_set_decoration_layout(nint bar, string layout);

    // Widget genérico
    [LibraryImport(Lib)] public static partial void gtk_widget_show_all(nint w);
    [LibraryImport(Lib)] public static partial void gtk_widget_destroy(nint w);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_size_request(nint w, int width, int height);
    [LibraryImport(Lib)] public static partial void gtk_widget_queue_draw(nint w);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_sensitive(nint w, int sensitive);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_visible(nint w, int visible);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_no_show_all(nint w, int value);
    [LibraryImport(Lib)] public static partial int gtk_widget_get_allocated_width(nint w);
    [LibraryImport(Lib)] public static partial int gtk_widget_get_allocated_height(nint w);
    [LibraryImport(Lib)] public static partial nint gtk_widget_get_style_context(nint w);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_halign(nint w, int align);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_valign(nint w, int align);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_hexpand(nint w, int expand);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_vexpand(nint w, int expand);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_margin_top(nint w, int m);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_margin_bottom(nint w, int m);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_margin_start(nint w, int m);
    [LibraryImport(Lib)] public static partial void gtk_widget_set_margin_end(nint w, int m);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_widget_set_tooltip_text(nint w, string? text);
    [LibraryImport(Lib)] public static partial void gtk_widget_grab_focus(nint w);
    [LibraryImport(Lib)] public static partial nint gtk_widget_create_pango_layout(nint w, nint text);
    [LibraryImport(Lib)] public static partial nint gtk_widget_get_toplevel(nint w);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_style_context_add_class(nint ctx, string cls);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_style_context_remove_class(nint ctx, string cls);

    // Contenedores
    [LibraryImport(Lib)] public static partial nint gtk_box_new(int orientation, int spacing);
    [LibraryImport(Lib)] public static partial void gtk_box_pack_start(nint box, nint child, int expand, int fill, uint padding);
    [LibraryImport(Lib)] public static partial void gtk_box_set_homogeneous(nint box, int homogeneous);
    [LibraryImport(Lib)] public static partial void gtk_box_reorder_child(nint box, nint child, int position);
    [LibraryImport(Lib)] public static partial void gtk_container_add(nint container, nint child);
    [LibraryImport(Lib)] public static partial nint gtk_container_get_children(nint container);
    [LibraryImport(Lib)] public static partial nint gtk_bin_get_child(nint bin);
    [LibraryImport(Lib)] public static partial nint gtk_scrolled_window_new(nint h, nint v);
    [LibraryImport(Lib)] public static partial void gtk_scrolled_window_set_policy(nint sw, int h, int v);
    [LibraryImport(Lib)] public static partial nint gtk_stack_new();
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_stack_add_named(nint stack, nint child, string name);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_stack_set_visible_child_name(nint stack, string name);
    [LibraryImport(Lib)] public static partial nint gtk_flow_box_new();
    [LibraryImport(Lib)] public static partial void gtk_flow_box_set_selection_mode(nint fb, int mode);
    [LibraryImport(Lib)] public static partial void gtk_flow_box_set_max_children_per_line(nint fb, uint n);
    [LibraryImport(Lib)] public static partial void gtk_flow_box_set_column_spacing(nint fb, uint s);
    [LibraryImport(Lib)] public static partial void gtk_flow_box_set_row_spacing(nint fb, uint s);
    [LibraryImport(Lib)] public static partial void gtk_flow_box_set_homogeneous(nint fb, int h);
    [LibraryImport(Lib)] public static partial nint gtk_list_box_new();
    [LibraryImport(Lib)] public static partial void gtk_list_box_insert(nint lb, nint child, int pos);
    [LibraryImport(Lib)] public static partial nint gtk_list_box_get_selected_row(nint lb);
    [LibraryImport(Lib)] public static partial nint gtk_list_box_get_row_at_index(nint lb, int index);
    [LibraryImport(Lib)] public static partial void gtk_list_box_select_row(nint lb, nint row);
    [LibraryImport(Lib)] public static partial int gtk_list_box_row_get_index(nint row);

    // Controles
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_label_new(string? text);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_label_set_text(nint l, string text);
    [LibraryImport(Lib)] public static partial void gtk_label_set_xalign(nint l, float x);
    [LibraryImport(Lib)] public static partial void gtk_label_set_line_wrap(nint l, int wrap);
    [LibraryImport(Lib)] public static partial void gtk_label_set_ellipsize(nint l, int mode);
    [LibraryImport(Lib)] public static partial void gtk_label_set_max_width_chars(nint l, int n);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_button_new_with_label(string label);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_button_set_label(nint b, string label);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_radio_button_new_with_label_from_widget(nint group, string label);
    [LibraryImport(Lib)] public static partial void gtk_toggle_button_set_mode(nint b, int drawIndicator);
    [LibraryImport(Lib)] public static partial int gtk_toggle_button_get_active(nint b);
    [LibraryImport(Lib)] public static partial void gtk_toggle_button_set_active(nint b, int active);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_check_button_new_with_label(string label);
    [LibraryImport(Lib)] public static partial nint gtk_combo_box_text_new_with_entry();
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_combo_box_text_append_text(nint c, string text);
    [LibraryImport(Lib)] public static partial void gtk_combo_box_text_remove_all(nint c);
    [LibraryImport(Lib)] public static partial nint gtk_entry_new();
    [LibraryImport(Lib)] public static partial nint gtk_entry_get_text(nint e);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_entry_set_text(nint e, string text);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_entry_set_placeholder_text(nint e, string text);
    [LibraryImport(Lib)] public static partial void gtk_entry_set_max_length(nint e, int max);
    [LibraryImport(Lib)] public static partial void gtk_entry_set_alignment(nint e, float x);
    [LibraryImport(Lib)] public static partial void gtk_entry_set_width_chars(nint e, int n);
    [LibraryImport(Lib)] public static partial nint gtk_spin_button_new_with_range(double min, double max, double step);
    [LibraryImport(Lib)] public static partial void gtk_spin_button_set_value(nint s, double v);
    [LibraryImport(Lib)] public static partial int gtk_spin_button_get_value_as_int(nint s);
    [LibraryImport(Lib)] public static partial void gtk_spin_button_update(nint s);
    [LibraryImport(Lib)] public static partial nint gtk_drawing_area_new();
    [LibraryImport(Lib)] public static partial nint gtk_progress_bar_new();
    [LibraryImport(Lib)] public static partial void gtk_progress_bar_set_fraction(nint p, double f);
    [LibraryImport(Lib)] public static partial nint gtk_menu_new();
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_menu_item_new_with_label(string label);
    [LibraryImport(Lib)] public static partial void gtk_menu_shell_append(nint shell, nint item);
    [LibraryImport(Lib)] public static partial void gtk_menu_attach_to_widget(nint menu, nint widget, nint detacher);
    [LibraryImport(Lib)] public static partial void gtk_menu_popup_at_pointer(nint menu, nint ev);

    // Diálogo de confirmación ("%s" + texto: sin formato del usuario)
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint gtk_message_dialog_new(nint parent, int flags, int type, int buttons, string format, string arg);
    [LibraryImport(Lib)] public static partial int gtk_dialog_run(nint dialog);

    // Tipos (para saber si el foco está en un campo de texto)
    [LibraryImport(Lib)] public static partial nuint gtk_entry_get_type();

    // CSS
    [LibraryImport(Lib)] public static partial nint gtk_css_provider_new();
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int gtk_css_provider_load_from_data(nint provider, string data, nint length, nint error);
    [LibraryImport(Lib)] public static partial void gtk_style_context_add_provider_for_screen(nint screen, nint provider, uint priority);
    [LibraryImport(Lib)] public static partial nint gtk_settings_get_default();

    // GDK
    [LibraryImport(Gdk)] public static partial nint gdk_screen_get_default();
    [LibraryImport(Gdk)] public static partial int gdk_event_get_keyval(nint ev, out uint keyval);
    [LibraryImport(Gdk)] public static partial int gdk_event_get_state(nint ev, out uint state);
    [LibraryImport(Gdk)] public static partial int gdk_event_get_button(nint ev, out uint button);
    [LibraryImport(Gdk)] public static partial void gdk_beep();
    [LibraryImport(Gdk)] public static partial nint gdk_display_get_default();

    /// <summary>Abre una URI con la aplicación predeterminada (GIO). No necesita xdg-utils.</summary>
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int gtk_show_uri_on_window(nint parent, string uri, uint timestamp, nint error);

    /// <summary>
    /// true si GTK dibuja en X11 (Cinnamon, KDE/GNOME en X11). En Wayland (KDE Plasma de CachyOS por defecto)
    /// la ventana no puede leer ni fijar su posición, y la marca de urgencia de X11 no existe.
    /// </summary>
    public static unsafe bool IsX11Display()
    {
        nint display = gdk_display_get_default();
        if (display == 0 || !NativeLibrary.TryLoad(Gdk, out var gdk) ||
            !NativeLibrary.TryGetExport(gdk, "gdk_x11_display_get_type", out var getType)) return false;
        return G.g_type_check_instance_is_a(display, ((delegate* unmanaged[Cdecl]<nuint>)getType)()) != 0;
    }

    public const int Horizontal = 0, Vertical = 1;
    public const int AlignFill = 0, AlignStart = 1, AlignEnd = 2, AlignCenter = 3;
    public const int PolicyAutomatic = 1, PolicyNever = 2;
    public const int EllipsizeEnd = 3;
    public const int ResponseYes = -8;
    public const uint ControlMask = 1 << 2;
    public const uint KeySpace = 0x20, Key1 = 0x31;

    public static string GetText(nint entry) => Marshal.PtrToStringUTF8(gtk_entry_get_text(entry)) ?? "";

    /// <summary>Lista de hijos de un contenedor (copia; se libera la GList).</summary>
    public static unsafe List<nint> Children(nint container)
    {
        var result = new List<nint>();
        nint list = gtk_container_get_children(container);
        for (nint node = list; node != 0; node = ((nint*)node)[1]) result.Add(((nint*)node)[0]);
        if (list != 0) G.g_list_free(list);
        return result;
    }

    public static void DestroyChildren(nint container)
    {
        foreach (var c in Children(container)) gtk_widget_destroy(c);
    }
}

internal static partial class Cairo
{
    private const string Lib = "libcairo.so.2";
    [LibraryImport(Lib)] public static partial void cairo_set_source_rgba(nint cr, double r, double g, double b, double a);
    [LibraryImport(Lib)] public static partial void cairo_rectangle(nint cr, double x, double y, double w, double h);
    [LibraryImport(Lib)] public static partial void cairo_fill(nint cr);
    [LibraryImport(Lib)] public static partial void cairo_stroke(nint cr);
    [LibraryImport(Lib)] public static partial void cairo_move_to(nint cr, double x, double y);
    [LibraryImport(Lib)] public static partial void cairo_line_to(nint cr, double x, double y);
    [LibraryImport(Lib)] public static partial void cairo_set_line_width(nint cr, double w);
    [LibraryImport(Lib)] public static partial void cairo_arc(nint cr, double xc, double yc, double r, double a1, double a2);
    [LibraryImport(Lib)] public static partial void cairo_new_sub_path(nint cr);
    [LibraryImport(Lib)] public static partial void cairo_close_path(nint cr);
    [LibraryImport(Lib)] public static partial void cairo_set_dash(nint cr, double[] dashes, int n, double offset);
}

internal static partial class Pango
{
    private const string Lib = "libpango-1.0.so.0", PangoCairo = "libpangocairo-1.0.so.0";
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint pango_font_description_from_string(string desc);
    [LibraryImport(Lib)] public static partial void pango_layout_set_font_description(nint layout, nint desc);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial void pango_layout_set_text(nint layout, string text, int length);
    [LibraryImport(Lib)] public static partial void pango_layout_get_pixel_size(nint layout, out int w, out int h);
    [LibraryImport(Lib)] public static partial void pango_layout_set_width(nint layout, int width);
    [LibraryImport(Lib)] public static partial void pango_layout_set_ellipsize(nint layout, int mode);
    [LibraryImport(Lib)] public static partial void pango_layout_set_alignment(nint layout, int align);
    [LibraryImport(PangoCairo)] public static partial void pango_cairo_show_layout(nint cr, nint layout);
}
