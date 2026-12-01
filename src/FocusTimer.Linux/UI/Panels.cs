using FocusTimer.Core;
using FocusTimer.Linux.Native;
using static FocusTimer.Linux.Native.Gtk;

namespace FocusTimer.Linux.UI;

/// <summary>Progreso hacia las metas, en la pestaña Pomodoro.</summary>
internal sealed class GoalsPanel
{
    private readonly record struct Line(string Label, string Value, double Fraction, Rgb Color);
    private const int RowHeight = 34;
    private readonly List<Line> _rows = [];
    public nint Widget { get; } = gtk_drawing_area_new();

    public GoalsPanel() => Signals.OnDraw(Widget, Draw);

    public void SetData(StatsSnapshot st, AppSettings s)
    {
        _rows.Clear();
        int goal = s.DailyGoalPomodoros;
        _rows.Add(new("Today", $"{st.Today.CompletedPomodoros} / {goal} pomodoros · {DurationText.Minutes(st.Today.FocusMinutes)}",
            (double)st.Today.CompletedPomodoros / goal, Rgb.Accent));
        _rows.Add(new("Streak", st.Streak == 1 ? "1 day" : $"{st.Streak} days", -1, Rgb.Accent));
        foreach (var g in st.Week.Goals)
            _rows.Add(new($"{g.Category} (week)", $"{DurationText.Minutes(g.ActualMinutes)} / {DurationText.Minutes(g.GoalMinutes)}",
                g.Fraction, Rgb.Category(s.Categories.FindIndex(c => c.Name == g.Category))));
        gtk_widget_set_size_request(Widget, -1, _rows.Count * RowHeight + 4);
        gtk_widget_queue_draw(Widget);
    }

    private void Draw(nint cr, int width, int height)
    {
        var p = new Painter(Widget, cr);
        int y = 0;
        foreach (var r in _rows)
        {
            bool done = r.Fraction >= 1;
            p.Text(r.Label, Fonts.Normal, 0, y, width, 20, Rgb.Muted);
            p.Text(done ? "✓ " + r.Value : r.Value, Fonts.Normal, 0, y, width, 20, done ? r.Color : Rgb.Text, Align.Right);
            if (r.Fraction >= 0) p.Bar(0, y + 22, width, 5, r.Fraction, r.Color);
            y += RowHeight;
        }
    }
}

/// <summary>Panel: hoy, gráfico semanal apilado por categoría, metas semanales y racha (igual que en Windows).</summary>
internal sealed class DashboardPanel
{
    private static readonly string[] DayNames = ["M", "T", "W", "T", "F", "S", "S"];
    private StatsSnapshot? _st;
    private int _dailyGoal, _focusMin, _lastWidth = 380;
    private List<(string Name, Rgb Color)> _legend = [];
    public nint Widget { get; } = gtk_drawing_area_new();

    public DashboardPanel() => Signals.OnDraw(Widget, (cr, w, _) =>
    {
        if (w != _lastWidth) { _lastWidth = w; Resize(); }
        Render(new Painter(Widget, cr), w);
    });

    public void SetData(StatsSnapshot st, AppSettings s)
    {
        _st = st;
        _dailyGoal = s.DailyGoalPomodoros;
        _focusMin = s.FocusMinutes;
        _legend = s.Categories.Select((c, i) => (c.Name, Rgb.Category(i))).ToList();
        foreach (var name in st.Week.Days.SelectMany(d => d.MinutesByCategory.Keys).Concat(st.Today.MinutesByCategory.Keys).Distinct())
            if (_legend.All(l => l.Name != name)) _legend.Add((name, Rgb.Other));
        Resize();
        gtk_widget_queue_draw(Widget);
    }

    private void Resize() => gtk_widget_set_size_request(Widget, -1, Render(new Painter(Widget, 0), _lastWidth));

    /// <summary>Dibuja (si el painter tiene cairo) y devuelve la altura total.</summary>
    private int Render(Painter p, int width)
    {
        if (_st is null) return 0;
        var (today, week, streak) = (_st.Today, _st.Week, _st.Streak);
        int pad = 16, w = Math.Max(160, width - 2 * pad), y = 8;

        Heading(p, "Today", pad, ref y, w);
        int col = w / 3;
        StatBlock(p, DurationText.Minutes(today.FocusMinutes), "focus", pad, y, col, Rgb.Text);
        StatBlock(p, $"{today.CompletedPomodoros} / {_dailyGoal}", "pomodoros", pad + col, y, col,
            today.CompletedPomodoros >= _dailyGoal ? Rgb.Accent : Rgb.Text);
        StatBlock(p, streak.ToString(), "day streak", pad + 2 * col, y, col, Rgb.Text);
        y += 58;

        var cats = today.MinutesByCategory.Where(kv => kv.Value > 0).ToList();
        if (cats.Count == 0)
        {
            p.Text("No sessions yet today.", Fonts.Normal, pad, y, w, 20, Rgb.Muted);
            y += 24;
        }
        else
        {
            double max = cats.Max(kv => kv.Value);
            foreach (var (name, min) in cats)
            {
                p.Text(name, Fonts.Normal, pad, y, w, 18, Rgb.Text);
                p.Text(DurationText.Minutes(min), Fonts.Normal, pad, y, w, 18, Rgb.Muted, Align.Right);
                p.Bar(pad, y + 21, w, 5, min / max, ColorOf(name));
                y += 32;
            }
        }

        y += 8;
        Heading(p, "This week · " + DurationText.Minutes(week.TotalMinutes), pad, ref y, w);
        const int chartH = 140;
        if (p.Drawing) Chart(p, pad, y, w, chartH, week, today.Date);
        y += chartH + 26;

        int x = pad;
        foreach (var (name, color) in _legend)
        {
            int tw = p.Measure(name, Fonts.Small) + 22;
            if (x > pad && x + tw > pad + w) { x = pad; y += 18; }
            p.Circle(x, y + 5, 8, color);
            p.Text(name, Fonts.Small, x + 12, y, tw, 18, Rgb.Muted);
            x += tw;
        }
        y += 28;

        Heading(p, "Weekly goals", pad, ref y, w);
        if (week.Goals.Count == 0)
        {
            p.Text("No category goals yet. Add them in Settings.", Fonts.Normal, pad, y, w, 20, Rgb.Muted);
            y += 24;
        }
        foreach (var goal in week.Goals)
        {
            bool done = goal.Fraction >= 1;
            p.Text(goal.Category, Fonts.Normal, pad, y, w, 18, Rgb.Text);
            p.Text((done ? "✓ " : "") + $"{DurationText.Minutes(goal.ActualMinutes)} / {DurationText.Minutes(goal.GoalMinutes)} · {goal.Fraction * 100:0}%",
                Fonts.Normal, pad, y, w, 18, done ? ColorOf(goal.Category) : Rgb.Muted, Align.Right);
            p.Bar(pad, y + 21, w, 5, goal.Fraction, ColorOf(goal.Category));
            y += 32;
        }
        return y + 12;
    }

    private void Chart(Painter p, int left, int top, int width, int height, WeekSummary week, DateOnly today)
    {
        var days = week.Days;
        double goalMinutes = _dailyGoal * _focusMin;
        double max = Math.Max(Math.Max(days.Max(d => d.FocusMinutes), goalMinutes), 30) * 1.1;
        const int labelH = 16;
        int plotTop = top + labelH, plotH = height - labelH, bottom = plotTop + plotH;
        int slot = width / 7, barW = (int)(slot * 0.56);
        p.Line(left, bottom, left + width, bottom, Rgb.Border);

        int gy = bottom - (int)Math.Round(goalMinutes / max * plotH);
        p.Line(left, gy, left + width, gy, Rgb.Muted, dashed: true);

        for (int i = 0; i < 7; i++)
        {
            var day = days[i];
            int x = left + i * slot + (slot - barW) / 2, b = bottom;
            foreach (var (name, color) in _legend)
            {
                double m = day.MinutesByCategory.GetValueOrDefault(name);
                if (m <= 0) continue;
                int h = Math.Max(1, (int)Math.Round(m / max * plotH));
                p.Fill(x, b - h, barW, h, color);
                b -= h;
            }
            if (day.FocusMinutes > 0)
                p.Text(((int)Math.Round(day.FocusMinutes)).ToString(), Fonts.Small, x - 10, b - labelH, barW + 20, labelH, Rgb.Muted, Align.Center);
            bool isToday = day.Date == today;
            p.Text(DayNames[i], isToday ? Fonts.Bold : Fonts.Small, left + i * slot, bottom + 4, slot, 18,
                isToday ? Rgb.Accent : Rgb.Muted, Align.Center);
        }

        // Etiqueta de la meta: en el extremo con la barra más baja y con fondo negro, para no tapar números.
        string label = $"goal {goalMinutes:0} min";
        int lw = p.Measure(label, Fonts.Small) + 4;
        bool atLeft = days[0].FocusMinutes <= days[6].FocusMinutes;
        int lx = atLeft ? left : left + width - lw, ly = Math.Max(top, gy - labelH);
        p.Fill(lx, ly, lw, labelH, Rgb.Back);
        p.Text(label, Fonts.Small, lx, ly, lw, labelH, Rgb.Muted, Align.Center);
    }

    private static void Heading(Painter p, string text, int x, ref int y, int w)
    {
        p.Text(text, Fonts.Heading, x, y, w, 24, Rgb.Text);
        y += 30;
    }

    private static void StatBlock(Painter p, string value, string label, int x, int y, int w, Rgb color)
    {
        p.Text(value, Fonts.Stat, x, y, w, 34, color);
        p.Text(label, Fonts.Small, x, y + 34, w, 18, Rgb.Muted);
    }

    private Rgb ColorOf(string name)
    {
        foreach (var (n, c) in _legend) if (n == name) return c;
        return Rgb.Other;
    }
}
