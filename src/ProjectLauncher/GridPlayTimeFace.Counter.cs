using Godot;
using ProjectLauncher.Core;

/// <summary>Six play time styles that show more than a figure, from the play history (2026-12-20).</summary>
internal sealed partial class GridPlayTimeFace
{
    internal static readonly int[] GoalHours = [5, 10, 15, 20, 30, 40, 60, 100];
    internal static readonly int[] LimitMinutes = [30, 60, 90, 120, 180, 240, 300];
    private static readonly int[] Milestones = [1, 10, 50, 100, 250, 500, 750, 1000, 2000, 5000];

    private void Goal()
    {
        c.Fill(Main);
        int hours = GoalHours[options.Choice("goal", 4, GoalHours.Length - 1)];
        bool limit = options.Enabled("limit", false);
        float share = (float)(_time.TotalHours / hours);
        var accent = limit && share >= 1 ? Hex("f2a53a") : Secondary;
        if (!Wide)
        {
            float cx = 84, cy = 74, r = 46;
            c.Outline(cx, cy, r, 12, new Color(accent, 0.15f));
            c.Arc(cx, cy, r, 0, Mathf.Clamp(share, 0, 1), 12, accent);
            c.Text(Black, $"{Mathf.RoundToInt(share * 100)} %", cx, cy - 4, 22, Ink, HorizontalAlignment.Center, 70);
            c.Text(Bold, T($"de {hours} h", $"of {hours} h"), cx, cy + 16, 10, new Color(Ink, 0.6f), HorizontalAlignment.Center, 70);
            c.Text(Black, Short(_time), cx, 140, 14, Ink, HorizontalAlignment.Center, 140);
            c.Text(Bold, Up(Game ?? Label), cx, 156, 8, new Color(Ink, 0.55f), HorizontalAlignment.Center, 140, 0.1f);
            return;
        }
        c.Text(Bold, Up(Game ?? Label), 18, 26, 9, new Color(Ink, 0.6f), maxWidth: W - 36, spacing: 0.12f);
        c.Text(Black, Short(_time), 18, 60, 32, Ink, maxWidth: W - 150);
        c.Text(Bold, T(limit ? $"límite: {hours} h" : $"meta: {hours} h", limit ? $"limit: {hours} h" : $"goal: {hours} h"), W - 18, 62, 12, new Color(Ink, 0.6f), HorizontalAlignment.Right, 120);
        c.Round(18, 92, W - 36, 14, 7, new Color(accent, 0.15f));
        c.Round(18, 92, Mathf.Max(14, (W - 36) * Mathf.Clamp(share, 0, 1)), 14, 7, accent);
        var left = TimeSpan.FromHours(hours) - _time;
        int daysLeft = options.Period switch
        {
            PlayTimePeriod.Week => 7 - ((int)DateTime.Today.DayOfWeek + 6) % 7 - 1,
            PlayTimePeriod.Month => DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month) - DateTime.Today.Day,
            PlayTimePeriod.Year => (new DateTime(DateTime.Today.Year, 12, 31) - DateTime.Today).Days,
            _ => -1
        };
        string remaining = left.Ticks > 0
            ? T($"Te faltan {Short(left)}", $"{Short(left)} to go") + (daysLeft >= 0 ? T($" · quedan {daysLeft} días", $" · {daysLeft} days left") : "")
            : limit ? T("Has llegado al límite", "You reached the limit") : T("¡Meta cumplida!", "Goal reached!");
        c.Text(Bold, remaining, 18, 132, 11, Ink, maxWidth: W - 36);
    }

    private void Chart()
    {
        c.Vertical(Main.Lightened(0.06f), Main.Darkened(0.15f));
        string[] names = Spanish ? ["L", "M", "X", "J", "V", "S", "D"] : ["M", "T", "W", "T", "F", "S", "S"];
        int today = ((int)DateTime.Today.DayOfWeek + 6) % 7;
        float max = Math.Max(0.5f, _stats.Days.Max());
        float top = Wide ? 46 : 58, bottom = 140, left = 14, room = W - 28;
        c.Text(Black, Short(_time), 14, 24, Wide ? 20 : 16, Ink, maxWidth: Wide ? W / 2 : W - 28);
        c.Text(Bold, Up(Game ?? T("Esta semana", "This week")), 14, 44, 8, new Color(Ink, 0.6f), maxWidth: Wide ? W / 2 : W - 28, spacing: 0.1f);
        if (Wide)
        {
            int best = Array.IndexOf(_stats.Days, _stats.Days.Max());
            string[] full = Spanish ? ["lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"] : ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
            if (_stats.Days.Max() > 0)
                c.Text(Bold, T($"Máximo: {full[best]}, {Short(TimeSpan.FromHours(_stats.Days[best]))}", $"Most: {full[best]}, {Short(TimeSpan.FromHours(_stats.Days[best]))}"),
                    W - 14, 24, 10, new Color(Ink, 0.75f), HorizontalAlignment.Right, W / 2 - 20);
            top = 54;
        }
        float step = room / 7, bar = step * 0.56f;
        for (int index = 0; index < 7; index++)
        {
            float x = left + index * step + (step - bar) / 2;
            float h = Mathf.Max(3, (bottom - top) * _stats.Days[index] / max);
            c.Round(x, bottom - h, bar, h, Mathf.Min(4, bar / 2), index == today ? Secondary : new Color(Ink, 0.25f));
            c.Text(Bold, names[index], x + bar / 2, bottom + 14, 9, index == today ? Secondary : new Color(Ink, 0.6f), HorizontalAlignment.Center);
        }
    }

    private void Calendar()
    {
        c.Fill(Main);
        var today = DateTime.Today;
        var green = Secondary;
        Color Shade(float minutes) => minutes <= 0 ? Hex("e8ecf3") : new Color(green, Mathf.Clamp(0.3f + minutes / 180f, 0.3f, 1));
        int days = _stats.Activity.Length;
        if (!Wide)
        {
            var first = new DateTime(today.Year, today.Month, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7, count = DateTime.DaysInMonth(today.Year, today.Month);
            string month = first.ToString("MMMM", Spanish ? new System.Globalization.CultureInfo("es-ES") : System.Globalization.CultureInfo.InvariantCulture);
            c.Text(Black, char.ToUpper(month[0]) + month[1..], 14, 20, 13, Ink, maxWidth: 140);
            float cell = 18, gap = 2.6f;
            int played = 0;
            for (int day = 1; day <= count; day++)
            {
                int slot = offset + day - 1, back = (today - new DateTime(today.Year, today.Month, day)).Days;
                float minutes = back >= 0 && back < days ? _stats.Activity[days - 1 - back] : 0;
                played += minutes > 0 ? 1 : 0;
                c.Round(14 + slot % 7 * (cell + gap), 34 + slot / 7 * (cell + gap), cell, cell, 4, back < 0 ? Hex("f4f6fa") : Shade(minutes));
                if (day == today.Day)
                    c.Round(13 + slot % 7 * (cell + gap), 33 + slot / 7 * (cell + gap), cell + 2, cell + 2, 5, Colors.Transparent, Ink, 1.4f);
            }
            c.Text(Bold, T($"{played} días con partidas", $"{played} days played"), 14, 156, 9, new Color(Ink, 0.7f), maxWidth: 140);
            return;
        }
        int weeks = 25, todaySlot = ((int)today.DayOfWeek + 6) % 7;
        float size = Mathf.Min(14, (W - 28) / weeks - 2.4f), spacing = size + 2.4f;
        int total = 0;
        for (int week = 0; week < weeks; week++)
            for (int weekday = 0; weekday < 7; weekday++)
            {
                int back = (weeks - 1 - week) * 7 + (todaySlot - weekday);
                if (back < 0)
                    continue;
                float minutes = back < days ? _stats.Activity[days - 1 - back] : 0;
                total += minutes > 0 ? 1 : 0;
                c.Round(14 + week * spacing, 40 + weekday * spacing, size, size, 2.5f, Shade(minutes));
            }
        c.Text(Black, T($"{total} días con partidas", $"{total} days played"), 14, 22, 12, Ink, maxWidth: W / 2);
        c.Text(Bold, Up(Game ?? T("Últimas 25 semanas", "Last 25 weeks")), W - 14, 22, 8, new Color(Ink, 0.6f), HorizontalAlignment.Right, W / 2 - 20, 0.1f);
    }

    private void Hourglass()
    {
        c.Vertical(Main.Lightened(0.1f), Main.Darkened(0.2f));
        int limit = LimitMinutes[options.Choice("limit", 4, LimitMinutes.Length - 1)];
        float used = Mathf.Clamp((float)(_stats.Today.TotalMinutes / limit), 0, 1);
        float cx = Wide ? 64 : 84, top = 18, bottom = Wide ? 150 : 122, mid = (top + bottom) / 2, half = Wide ? 34 : 30;
        var glass = new Color(1, 1, 1, 0.25f);
        c.Rect(cx - half - 6, top - 6, half * 2 + 12, 6, Hex("8a5a2b"));
        c.Rect(cx - half - 6, bottom, half * 2 + 12, 6, Hex("8a5a2b"));
        c.Poly(glass, cx - half, top, cx + half, top, cx + 3, mid, cx - 3, mid);
        c.Poly(glass, cx - 3, mid, cx + 3, mid, cx + half, bottom, cx - half, bottom);
        // The sand above is what is left of today's limit; below, what has been played.
        float upper = (1 - used) * (mid - top - 6);
        if (upper > 1)
        {
            float y = mid - upper, w = (mid - y) / (mid - top) * half;
            c.Poly(Secondary, cx - w, y, cx + w, y, cx + 3, mid, cx - 3, mid);
        }
        float lower = used * (bottom - mid - 4);
        if (lower > 1)
        {
            float w = half * (lower / (bottom - mid)) + 6;
            c.Poly(Secondary, cx - half, bottom, cx + half, bottom, cx + Mathf.Min(half, w), bottom - lower, cx - Mathf.Min(half, w), bottom - lower);
        }
        if (used is > 0 and < 1)
            c.Line(cx, mid, cx, bottom - lower, 1.5f, Secondary);
        string left = Short(TimeSpan.FromMinutes(Math.Max(0, limit - _stats.Today.TotalMinutes)));
        if (!Wide)
        {
            c.Text(Black, T($"Hoy: {Short(_stats.Today)}", $"Today: {Short(_stats.Today)}"), 84, 142, 12, Ink, HorizontalAlignment.Center, 150);
            c.Text(Bold, T($"de {Short(TimeSpan.FromMinutes(limit))}", $"of {Short(TimeSpan.FromMinutes(limit))}"), 84, 158, 9, new Color(Ink, 0.65f), HorizontalAlignment.Center, 150);
            return;
        }
        float x = 128, room = W - x - 16;
        c.Text(Bold, Up(Game ?? T("Tiempo de juego de hoy", "Play time today")), x, 34, 9, new Color(Ink, 0.65f), maxWidth: room, spacing: 0.1f);
        c.Text(Black, Short(_stats.Today), x, 72, 32, Ink, maxWidth: room);
        c.Text(Bold, used >= 1 ? T("Has llegado a tu límite", "You reached your limit")
            : T($"Te quedan {left} de tu límite de {Short(TimeSpan.FromMinutes(limit))}", $"{left} left of your {Short(TimeSpan.FromMinutes(limit))} limit"),
            x, 112, 10, used >= 1 ? Hex("ffb86b") : new Color(Ink, 0.85f), maxWidth: room);
    }

    private void Medals()
    {
        c.Diagonal(Main, Main.Darkened(0.35f));
        var total = Game is not null ? _time : _stats.AllTime;
        double hours = total.TotalHours;
        int reached = Milestones.Count(mark => hours >= mark) - 1;
        int next = Math.Min(reached + 1, Milestones.Length - 1);
        void Medal(float x, float y, float r, int mark, bool on)
        {
            var gold = on ? Secondary : new Color(1, 1, 1, 0.18f);
            c.Poly(on ? Hex("d3313d") : new Color(1, 1, 1, 0.1f), x - r * 0.5f, y - r * 1.9f, x - r * 0.1f, y - r * 0.8f, x - r * 0.6f, y - r * 0.8f);
            c.Poly(on ? Hex("2f6fd3") : new Color(1, 1, 1, 0.1f), x + r * 0.5f, y - r * 1.9f, x + r * 0.1f, y - r * 0.8f, x + r * 0.6f, y - r * 0.8f);
            c.Circle(x, y, r, gold);
            c.Outline(x, y, r * 0.78f, 1.4f, on ? Secondary.Darkened(0.25f) : new Color(1, 1, 1, 0.25f));
            c.Text(Black, mark.ToString(), x, y, r * (mark >= 1000 ? 0.62f : 0.8f), on ? Hex("4a3510") : new Color(1, 1, 1, 0.5f), HorizontalAlignment.Center, r * 1.6f);
        }
        string remaining = reached >= Milestones.Length - 1 ? T("¡Todas las medallas!", "Every medal!")
            : T($"Próxima: {Milestones[next]} h · faltan {Math.Max(0, Milestones[next] - (int)hours)} h", $"Next: {Milestones[next]} h · {Math.Max(0, Milestones[next] - (int)hours)} h to go");
        if (!Wide)
        {
            Medal(84, 70, 30, Milestones[Math.Max(0, reached)], reached >= 0);
            c.Text(Black, reached >= 0 ? T($"{Milestones[reached]} horas", $"{Milestones[reached]} hours") : T("Sin medallas aún", "No medals yet"), 84, 122, 13, Ink, HorizontalAlignment.Center, 150);
            c.Text(Bold, remaining, 84, 144, 8.5f, new Color(Ink, 0.7f), HorizontalAlignment.Center, 150);
            return;
        }
        int first = Math.Clamp(reached - 2, 0, Milestones.Length - 5);
        for (int index = 0; index < 5; index++)
        {
            int at = first + index;
            float x = 40 + index * (W - 80) / 4;
            Medal(x, 72, 22, Milestones[at], at <= reached);
            c.Text(Bold, Up(T($"{Milestones[at]} horas", $"{Milestones[at]} hours")), x, 110, 7, new Color(Ink, at <= reached ? 0.85f : 0.4f), HorizontalAlignment.Center, 64);
        }
        c.Text(Bold, $"{(long)hours} h · " + remaining, W / 2, 142, 10, Ink, HorizontalAlignment.Center, W - 28);
    }

    private void Comparison()
    {
        c.Fill(Main);
        var before = _stats.Previous;
        var difference = _time - before;
        bool more = difference.Ticks >= 0;
        bool inverted = options.Enabled("invert", false);
        var colour = more != inverted ? Secondary : Hex("e5484d");
        float percent = before.Ticks > 0 ? (float)(difference.TotalMinutes / before.TotalMinutes * 100) : 100;
        string arrow = more ? "▲" : "▼";
        string current = Label.Length > 0 ? Label : T("Este periodo", "This period");
        string previousName = options.Period switch
        {
            PlayTimePeriod.Today => T("Ayer", "Yesterday"), PlayTimePeriod.Month => T("Mes anterior", "Last month"),
            PlayTimePeriod.Year => T("Año anterior", "Last year"), _ => T("Semana anterior", "Last week")
        };
        if (!Wide)
        {
            c.Text(Bold, Up(Game ?? current), 14, 24, 8, new Color(Ink, 0.6f), maxWidth: 140, spacing: 0.1f);
            c.Text(Black, Short(_time), 14, 56, 24, Ink, maxWidth: 140);
            Pill(14, 92, $"{arrow} {Math.Abs(percent):0} %", colour);
            c.Text(Bold, T($"Anterior: {Short(before)}", $"Before: {Short(before)}"), 14, 140, 10, new Color(Ink, 0.65f), maxWidth: 140);
            return;
        }
        c.Text(Black, Short(_time), 18, 40, 30, Ink, maxWidth: 170);
        Pill(18, 76, $"{arrow} {Short(TimeSpan.FromTicks(Math.Abs(difference.Ticks)))} {(more ? T("más", "more") : T("menos", "less"))}", colour);
        float max = (float)Math.Max(1, Math.Max(_time.TotalMinutes, before.TotalMinutes));
        float barLeft = 200, room = W - barLeft - 18;
        c.Text(Bold, Up(current), barLeft, 34, 8, new Color(Ink, 0.7f), maxWidth: room, spacing: 0.1f);
        c.Round(barLeft, 44, Mathf.Max(10, room * (float)_time.TotalMinutes / max), 22, 6, colour);
        c.Text(Bold, Up(previousName), barLeft, 96, 8, new Color(Ink, 0.7f), maxWidth: room, spacing: 0.1f);
        c.Round(barLeft, 106, Mathf.Max(10, room * (float)before.TotalMinutes / max), 22, 6, new Color(Ink, 0.2f));
        c.Text(Bold, Short(before), barLeft + 6, 117, 10, Ink, maxWidth: room - 12);
        if (Game is not null)
            c.Text(Bold, Game, 18, 140, 10, new Color(Ink, 0.65f), maxWidth: 170);
    }

    private void Pill(float x, float y, string text, Color fill)
    {
        float width = c.Measure(Black, text, 11) + 18;
        c.Round(x, y - 12, width, 24, 12, fill);
        c.Text(Black, text, x + 9, y, 11, Colors.White);
    }
}
