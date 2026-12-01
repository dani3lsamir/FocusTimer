using System.Runtime.InteropServices;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Cairo;

namespace FocusTimer.Linux.UI;

/// <summary>Fuentes Pango (en puntos; GTK aplica el escalado de pantalla).</summary>
internal static class Fonts
{
    public static readonly nint Normal = Pango.pango_font_description_from_string("Sans 10");
    public static readonly nint Small = Pango.pango_font_description_from_string("Sans 8");
    public static readonly nint Bold = Pango.pango_font_description_from_string("Sans Bold 10");
    public static readonly nint Heading = Pango.pango_font_description_from_string("Sans Bold 11");
    public static readonly nint Stat = Pango.pango_font_description_from_string("Sans Light 15");
}

internal enum Align { Left = 0, Center = 1, Right = 2 }

/// <summary>Dibujo con Cairo + Pango para los paneles pintados a mano (metas y panel). Con cr == 0 solo mide.</summary>
internal readonly struct Painter(nint widget, nint cr)
{
    public bool Drawing => cr != 0;

    public void Fill(double x, double y, double w, double h, Rgb c)
    {
        if (cr == 0) return;
        Color(c);
        cairo_rectangle(cr, x, y, w, h);
        cairo_fill(cr);
    }

    public void Circle(double x, double y, double d, Rgb c)
    {
        if (cr == 0) return;
        Color(c);
        cairo_new_sub_path(cr);
        cairo_arc(cr, x + d / 2, y + d / 2, d / 2, 0, 2 * Math.PI);
        cairo_fill(cr);
    }

    /// <summary>Barra redondeada de progreso (fondo + relleno).</summary>
    public void Bar(double x, double y, double w, double h, double fraction, Rgb c)
    {
        if (cr == 0) return;
        Rounded(x, y, w, h, Rgb.Surface2);
        double fw = w * Math.Clamp(fraction, 0, 1);
        if (fw > 0) Rounded(x, y, Math.Max(fw, h), h, c);
    }

    private void Rounded(double x, double y, double w, double h, Rgb c)
    {
        double r = h / 2;
        Color(c);
        cairo_new_sub_path(cr);
        cairo_arc(cr, x + w - r, y + r, r, -Math.PI / 2, Math.PI / 2);
        cairo_arc(cr, x + r, y + r, r, Math.PI / 2, 3 * Math.PI / 2);
        cairo_close_path(cr);
        cairo_fill(cr);
    }

    public void Line(double x1, double y1, double x2, double y2, Rgb c, bool dashed = false)
    {
        if (cr == 0) return;
        Color(c);
        cairo_set_line_width(cr, 1);
        cairo_set_dash(cr, dashed ? [4, 3] : [], dashed ? 2 : 0, 0);
        cairo_move_to(cr, x1 + 0.5, y1 + 0.5);
        cairo_line_to(cr, x2 + 0.5, y2 + 0.5);
        cairo_stroke(cr);
        cairo_set_dash(cr, [], 0, 0);
    }

    /// <summary>Texto en una caja (centrado vertical, con "…" si no cabe).</summary>
    public void Text(string text, nint font, double x, double y, double w, double h, Rgb c, Align align = Align.Left)
    {
        if (cr == 0) return;
        nint layout = Layout(text, font);
        Pango.pango_layout_set_width(layout, (int)(w * 1024));
        Pango.pango_layout_set_ellipsize(layout, Gtk.EllipsizeEnd);
        Pango.pango_layout_set_alignment(layout, (int)align);
        Pango.pango_layout_get_pixel_size(layout, out _, out int th);
        Color(c);
        cairo_move_to(cr, x, y + (h - th) / 2);
        Pango.pango_cairo_show_layout(cr, layout);
        G.g_object_unref(layout);
    }

    public int Measure(string text, nint font)
    {
        nint layout = Layout(text, font);
        Pango.pango_layout_get_pixel_size(layout, out int w, out _);
        G.g_object_unref(layout);
        return w;
    }

    private nint Layout(string text, nint font)
    {
        nint layout = Gtk.gtk_widget_create_pango_layout(widget, 0);
        Pango.pango_layout_set_font_description(layout, font);
        Pango.pango_layout_set_text(layout, text, -1);
        return layout;
    }

    private void Color(Rgb c) => cairo_set_source_rgba(cr, c.R / 255.0, c.G / 255.0, c.B / 255.0, 1);
}
