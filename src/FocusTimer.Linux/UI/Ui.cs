using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;

namespace FocusTimer.Linux.UI;

/// <summary>Colores del tema AMOLED (los mismos que la versión de Windows).</summary>
internal readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Back = new(0, 0, 0);
    public static readonly Rgb Surface = new(0x14, 0x14, 0x14);
    public static readonly Rgb Surface2 = new(0x24, 0x24, 0x24);
    public static readonly Rgb Border = new(0x3A, 0x3A, 0x3A);
    public static readonly Rgb Text = new(0xEC, 0xEC, 0xEC);
    public static readonly Rgb Muted = new(0xA6, 0xA6, 0xA6);
    public static readonly Rgb Accent = new(0xFF, 0x6B, 0x4A);
    public static readonly Rgb BreakText = new(0xFF, 0xD5, 0x4F);
    public static readonly Rgb Other = new(0x78, 0x78, 0x78);

    public static readonly Rgb[] Categories =
    [
        Accent, new(0x4F, 0xC3, 0xF7), new(0x81, 0xC7, 0x84), new(0xFF, 0xD5, 0x4F),
        new(0xBA, 0x68, 0xC8), new(0xF0, 0x62, 0x92), new(0x4D, 0xB6, 0xAC), new(0xA1, 0x88, 0x7F),
    ];

    public static Rgb Category(int index) => index < 0 ? Other : Categories[index % Categories.Length];
}

/// <summary>Atajos para crear widgets GTK con el estilo de la app.</summary>
internal static class Ui
{
    public const string Css = """
        window, headerbar, stack, scrolledwindow, viewport, box, grid, flowbox, flowboxchild, list, row {
            background-color: #000000; color: #ececec; background-image: none; text-shadow: none;
        }
        label { background-color: transparent; color: #ececec; }
        messagedialog label { color: #ececec; }
        headerbar { border: none; border-bottom: 1px solid #242424; box-shadow: none; min-height: 34px; padding: 0 6px; }
        headerbar .title, headerbar label.title { font-weight: bold; color: #ececec; background-color: transparent; }
        headerbar button.titlebutton { background: none; border: none; color: #a6a6a6; box-shadow: none; }
        headerbar button.titlebutton:hover { background-color: #242424; color: #ececec; }
        label.muted { color: #a6a6a6; }
        label.small { font-size: 8pt; color: #a6a6a6; }
        label.heading { font-weight: bold; font-size: 11pt; }
        label.section { color: #a6a6a6; margin-top: 8px; }
        label.clock { font-size: 44pt; font-weight: 300; }
        label.clock.paused { color: #a6a6a6; }
        label.phase { font-weight: bold; color: #a6a6a6; }
        label.phase.focus { color: #ff6b4a; }
        label.phase.break { color: #ffd54f; }
        label.error { color: #ff6b4a; font-size: 8pt; }
        label.timertime { font-weight: bold; font-size: 12pt; }
        label.timertime.done { color: #ff6b4a; }
        label.timertime.paused { color: #a6a6a6; }
        button {
            background-image: none; background-color: #141414; color: #ececec; border: 1px solid #3a3a3a;
            border-radius: 3px; box-shadow: none; text-shadow: none; padding: 4px 10px; min-height: 22px;
        }
        button label { background-color: transparent; color: inherit; }
        button:hover { background-color: #242424; }
        button:active, button:checked { background-color: #3a3a3a; }
        button:disabled { background-color: #0a0a0a; color: #555555; border-color: #242424; }
        button.primary { background-color: #ff6b4a; color: #000000; border-color: #ff6b4a; font-weight: bold; min-height: 30px; }
        button.primary:hover { background-color: #ff8a70; }
        button.primary:disabled { background-color: #3a1a12; color: #7a4a3e; border-color: #3a1a12; }
        button.nav { background-color: #000000; border: none; border-radius: 0; border-bottom: 3px solid transparent;
                     color: #a6a6a6; font-weight: bold; padding: 8px 4px 6px 4px; }
        button.nav:hover { background-color: #141414; }
        button.nav.selected { color: #ececec; border-bottom-color: #ff6b4a; }
        button.chip:checked { background-color: #ff6b4a; color: #000000; border-color: #ff6b4a; }
        entry, spinbutton, spinbutton entry, combobox entry {
            background-image: none; background-color: #141414; color: #ececec; border: 1px solid #3a3a3a;
            box-shadow: none; caret-color: #ececec; border-radius: 3px;
        }
        entry:focus, spinbutton:focus { border-color: #ff6b4a; }
        spinbutton button { border: none; border-left: 1px solid #3a3a3a; border-radius: 0; }
        combobox button { border-left: none; }
        checkbutton { color: #ececec; }
        checkbutton check { background-image: none; background-color: #141414; border: 1px solid #3a3a3a; }
        checkbutton check:checked { background-color: #ff6b4a; border-color: #ff6b4a; color: #000000; }
        progressbar trough { background-color: #242424; border: none; min-height: 4px; border-radius: 2px; }
        progressbar progress { background-color: #4fc3f7; border: none; min-height: 4px; border-radius: 2px; }
        progressbar.done progress { background-color: #ff6b4a; }
        progressbar.paused progress { background-color: #a6a6a6; }
        box.timerrow { background-color: #141414; border-radius: 4px; padding: 6px 8px; }
        box.timerrow label { background-color: transparent; }
        list { border: 1px solid #3a3a3a; }
        list row { padding: 4px 8px; }
        list row:selected, list row:selected label { background-color: #242424; color: #ececec; }
        menu, menuitem, .menu { background-color: #141414; color: #ececec; }
        menuitem:hover { background-color: #242424; }
        tooltip, tooltip * { background-color: #141414; color: #ececec; }
        scrollbar, scrollbar trough { background-color: #000000; border: none; }
        scrollbar slider { background-color: #3a3a3a; min-width: 6px; min-height: 6px; border: none; }
        messagedialog, messagedialog .dialog-action-area, messagedialog box { background-color: #141414; }
        """;

    public static void LoadCss()
    {
        var provider = gtk_css_provider_new();
        gtk_css_provider_load_from_data(provider, Css, -1, 0);
        gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), provider, 800 /* USER */);
        // Variante oscura del tema para lo que el CSS no cubre (menús emergentes, cursores...).
        G.g_object_set(gtk_settings_get_default(), "gtk-application-prefer-dark-theme", 1, 0);
    }

    public static void AddClass(nint w, params string[] classes)
    {
        var ctx = gtk_widget_get_style_context(w);
        foreach (var c in classes) gtk_style_context_add_class(ctx, c);
    }

    public static void SetClass(nint w, string cls, bool on)
    {
        var ctx = gtk_widget_get_style_context(w);
        if (on) gtk_style_context_add_class(ctx, cls); else gtk_style_context_remove_class(ctx, cls);
    }

    public static nint Label(string text, params string[] classes)
    {
        var l = gtk_label_new(text);
        gtk_label_set_xalign(l, 0);
        AddClass(l, classes);
        return l;
    }

    public static nint WrapLabel(string text, params string[] classes)
    {
        var l = Label(text, classes);
        gtk_label_set_line_wrap(l, 1);
        gtk_label_set_max_width_chars(l, 40);
        return l;
    }

    public static nint Button(string text, Action onClick, params string[] classes)
    {
        var b = gtk_button_new_with_label(text);
        AddClass(b, classes);
        Signals.On(b, "clicked", onClick);
        return b;
    }

    public static nint VBox(int spacing = 0) => gtk_box_new(Gtk.Vertical, spacing);
    public static nint HBox(int spacing = 0) => gtk_box_new(Gtk.Horizontal, spacing);

    public static void Add(nint box, nint child, bool expand = false) => gtk_box_pack_start(box, child, expand ? 1 : 0, 1, 0);

    /// <summary>Fila de botones del mismo ancho.</summary>
    public static nint Row(int spacing, params nint[] children)
    {
        var row = HBox(spacing);
        gtk_box_set_homogeneous(row, 1);
        foreach (var c in children) Add(row, c, expand: true);
        return row;
    }

    public static void Margins(nint w, int top, int right, int bottom, int left)
    {
        gtk_widget_set_margin_top(w, top);
        gtk_widget_set_margin_end(w, right);
        gtk_widget_set_margin_bottom(w, bottom);
        gtk_widget_set_margin_start(w, left);
    }

    public static nint Scroll(nint child)
    {
        var sw = gtk_scrolled_window_new(0, 0);
        gtk_scrolled_window_set_policy(sw, PolicyNever, PolicyAutomatic);
        gtk_container_add(sw, child);
        return sw;
    }

    public static nint Spin(int min, int max, int step, Action onChange)
    {
        var s = gtk_spin_button_new_with_range(min, max, step);
        Signals.On(s, "value-changed", onChange);
        return s;
    }

    public static void Sensitive(nint w, bool on) => gtk_widget_set_sensitive(w, on ? 1 : 0);
    public static void Visible(nint w, bool on) => gtk_widget_set_visible(w, on ? 1 : 0);

    /// <summary>Cambia el texto de una etiqueta solo si es distinto (evita redibujar cada 500 ms).</summary>
    public static void SetText(nint label, ref string cache, string text)
    {
        if (cache == text) return;
        cache = text;
        gtk_label_set_text(label, text);
    }
}
