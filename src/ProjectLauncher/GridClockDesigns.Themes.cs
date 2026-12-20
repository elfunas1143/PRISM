using Godot;
using ProjectLauncher.Core;

/// <summary>The four digital designs of Dark Hour and of Fog; their analog clocks keep their own art.</summary>
internal sealed partial class GridClockDesigns
{
    private float[] Shift(float dx, params float[] points)
    {
        for (int index = 0; index < points.Length; index += 2)
            points[index] += dx;
        return points;
    }

    /// <summary>A label on a dark slanted plate; y is its middle. Returns its width.</summary>
    private float Plate(string text, float x, float y, float size, Color fill, Color ink, HorizontalAlignment align = HorizontalAlignment.Left,
        float padX = 9, float padY = 3, float maxWidth = 0)
    {
        if (maxWidth > 0)
            size = c.Fit(Black, text, size, maxWidth - padX * 2, 0.08f);
        float width = c.Measure(Black, text, size, 0.08f) + padX * 2, height = size * 1.15f + padY * 2;
        float left = align == HorizontalAlignment.Right ? x - width : x, top = y - height / 2, lean = height * 0.18f;
        c.Poly(fill, left + lean, top, left + width + lean, top, left + width - lean, top + height, left - lean, top + height);
        c.Text(Black, text, left + padX, y, size, ink, spacing: 0.08f);
        return width;
    }

    private void DarkHour()
    {
        var options = clock.Themes.For(GridClockTheme.DarkHour);
        bool date = options.Enabled("date");
        bool animate = !reduceMotion && options.Enabled("animation");
        switch (options.SelectedDigital)
        {
            case 1: DarkMoon(date, animate); break;
            case 2: DarkCalendar(date, options.Enabled("daypart")); break;
            case 3: DarkOcean(date, animate, options.Enabled("water")); break;
            default: DarkDefault(date, animate, options.Enabled("water")); break;
        }
    }

    private void DarkDefault(bool date, bool animate, bool particles)
    {
        var deep = Hex("04123d");
        c.Fill(Hex("0a2a8a"));
        float drift = animate ? Mathf.Sin(Motion * 0.6f) * 6 : 0;
        if (!Wide)
        {
            c.Poly(Hex("0f3db8"), 0, 0, 77, 0, 37, 168, 0, 168);
            c.Poly(Hex("1a52e0"), 118, 0, 168, 0, 168, 168, 87, 168);
            c.Poly(Hex("5fd0ff", 0.5f), 64 + drift, 0, 81 + drift, 0, 30 + drift, 168, 13 + drift, 168);
        }
        else
        {
            c.Poly(Hex("0f3db8"), 0, 0, 150, 0, 90, 168, 0, 168);
            c.Poly(Hex("1a52e0"), Shift(W - 376, 240, 0, 376, 0, 376, 90, 300, 168, 200, 168));
            c.Poly(Hex("5fd0ff", 0.55f), 120 + drift, 0, 160 + drift, 0, 60 + drift, 168, 30 + drift, 168);
        }
        if (particles)
            for (int index = 0; index < 7; index++)
            {
                float rise = animate ? Motion * (6 + index) : 0;
                float y = 168 - (Noise(index, 21) * 168 + rise) % 180;
                c.Circle(Noise(index, 13) * W, y, 1.2f + Noise(index, 7) * 1.4f, Hex("9fe6ff", 0.55f));
            }
        var offset = new Vector2(3, 3);
        if (!Wide)
        {
            c.Text(Slanted, Hours, 18, date ? 44 : 56, 56, White, maxWidth: 128, shadow: deep, shadowOffset: offset);
            float minutes = c.Text(Slanted, Minutes, 18, date ? 91 : 104, 56, White, maxWidth: 128, shadow: deep, shadowOffset: offset);
            if (Period.Length > 0)
                c.Text(Black, Upper(Period), 18 + minutes + 6, date ? 101 : 114, 12, Hex("5fd0ff"));
            if (date)
                Plate(ShortDate, 18, 139, 13, deep, White, maxWidth: 136);
            return;
        }
        Time(Slanted, 28, date ? 57 : 80, 70, White, maxWidth: W - 120, shadow: deep, offset: new Vector2(4, 4), seconds: false);
        if (date)
            Plate(ShortDate, 28, 110, 16, deep, White, padX: 12, padY: 4, maxWidth: W - 60);
        if (clock.HasSeconds)
            c.Text(Slanted, Seconds, W - 24, 42, 34, Hex("5fd0ff"), HorizontalAlignment.Right);
    }

    private string MoonName => Spanish
        ? new[] { "LUNA NUEVA", "LUNA CRECIENTE", "CUARTO CRECIENTE", "GIBOSA CRECIENTE", "LUNA LLENA", "GIBOSA MENGUANTE", "CUARTO MENGUANTE", "LUNA MENGUANTE" }[GridClockSun.MoonPhase(now)]
        : new[] { "NEW MOON", "WAXING CRESCENT", "FIRST QUARTER", "WAXING GIBBOUS", "FULL MOON", "WANING GIBBOUS", "LAST QUARTER", "WANING CRESCENT" }[GridClockSun.MoonPhase(now)];

    private void DarkMoon(bool date, bool animate)
    {
        Color top = Hex("0c1f17"), bottom = Hex("163626"), ink = Hex("e8f5b0"), city = Hex("07130e"), moon = Hex("d8f06a");
        c.Vertical(top, bottom);
        float pulse = animate ? 0.1f + Mathf.Sin(Motion * 1.3f) * 0.05f : 0.1f;
        if (!Wide)
        {
            c.Glow(130, 40, 46, 46, new Color(moon, pulse));
            c.Circle(130, 40, 26, moon);
            c.Circle(118, 34, 25, top.Lerp(bottom, 34f / 168));
            c.Poly(city, 0, 168, 0, 138, 16, 138, 16, 122, 30, 122, 30, 138, 42, 138, 42, 112, 62, 112, 62, 168);
            c.Poly(city, 110, 168, 110, 132, 128, 132, 128, 118, 144, 118, 144, 138, 168, 138, 168, 168);
            Time(Condensed, 16, date ? 80 : 88, 50, ink, maxWidth: 136);
            if (date)
                c.Text(Heavy, ShortDate, 16, 115, 12, new Color(ink, 0.85f), maxWidth: 140, spacing: 0.1f);
            return;
        }
        c.Glow(W - 58, 52, 70, 70, new Color(moon, pulse));
        c.Circle(W - 58, 52, 40, moon);
        c.Circle(W - 76, 44, 38, top.Lerp(bottom, 44f / 168));
        c.Poly(city, 0, 168, 0, 120, 20, 120, 20, 96, 38, 96, 38, 120, 52, 120, 52, 80, 76, 80, 76, 120, 96, 120, 96, 104, 126, 104, 126, 168);
        c.Poly(city, Shift(W - 376, 210, 168, 210, 118, 234, 118, 234, 96, 254, 96, 254, 126, 272, 126, 272, 80, 298, 80, 298, 168));
        Time(Condensed, 26, date ? 55 : 70, 66, ink, maxWidth: W - 140);
        if (date)
            c.Text(Heavy, ShortDate + " · " + MoonName, 26, 100, 15, new Color(ink, 0.85f), maxWidth: W - 52, spacing: 0.1f);
    }

    private void DarkCalendar(bool date, bool daypart)
    {
        Color navy = Hex("0b1c4d"), paper = Hex("bfe8ff");
        c.Fill(navy);
        string day = now.Day.ToString(culture), month = Spanish ? "/" + now.Month : " " + Upper(MonthShort);
        if (!Wide)
        {
            if (date)
            {
                c.Poly(paper, 0, 0, 168, 0, 168, 64, 0, 100);
                float width = c.Text(Condensed, day, 16, 34, 50, navy);
                c.Text(Condensed, month, 16 + width, 40, 24, navy, maxWidth: 130 - width);
            }
            Time(Condensed, 152, daypart ? (date ? 109 : 84) : (date ? 128 : 92), date ? 34 : 50, White, HorizontalAlignment.Right, 136);
            if (daypart)
                Plate(DayPartName, 152, 145, 12, White, navy, HorizontalAlignment.Right, 10, 2, 136);
            return;
        }
        if (date)
        {
            c.Poly(paper, 0, 0, 200, 0, 150, 168, 0, 168);
            float width = c.Text(Condensed, day, 22, 49, 68, navy);
            c.Text(Condensed, month, 22 + width, 58, 34, navy, maxWidth: 160 - width);
            c.Text(Black, Upper(MonthName), 22, 92, 14, navy, maxWidth: 130, spacing: 0.1f);
        }
        float right = W - 22;
        Time(Condensed, right, date ? 41 : 62, date ? 42 : 62, White, HorizontalAlignment.Right, date ? W - 200 : W - 44);
        if (date)
            c.Text(Black, Upper(DayName), right, 72, 14, White, HorizontalAlignment.Right, W - 200, 0.1f);
        if (daypart)
            Plate(DayPartName, right, 138, 14, White, navy, HorizontalAlignment.Right, 14, 3, W - 200);
    }

    /// <summary>A gentle wave across the widget, filled below it.</summary>
    private void Wave(float y, float amplitude, float period, float phase, Color fill, bool line = false)
    {
        var points = new List<Vector2>();
        for (float x = -2; x <= W + 8; x += 6)
            points.Add(new Vector2(x, y - amplitude * Mathf.Sin((x + phase) * Mathf.Tau / period)));
        if (line)
        {
            c.PolyLine(fill, 2, [.. points]);
            return;
        }
        for (int index = 0; index < points.Count - 1; index++)
            c.Poly(fill, points[index].X, points[index].Y, points[index + 1].X, points[index + 1].Y, points[index + 1].X, H + 1, points[index].X, H + 1);
    }

    private void DarkOcean(bool date, bool animate, bool water)
    {
        c.Vertical(Hex("1e6fb8"), Hex("0a2f6a"));
        float phase = animate ? Motion * 14 : 0;
        var deep = new Color(0.02f, 0.1f, 0.24f, 0.5f);
        if (water && Wide)
            Wave(40, 3.5f, 188, phase * 0.6f, new Color(1, 1, 1, 0.25f), true);
        Wave(130, Wide ? 3.5f : 5, Wide ? 188 : 84, phase, deep);
        if (water)
        {
            (float X, float Y, float R)[] bubbles = Wide ? [(W - 56, 60, 5), (W - 40, 88, 3), (W - 66, 108, 7)] : [(140, 40, 5), (150, 64, 3), (128, 92, 4)];
            foreach (var (x, y, r) in bubbles)
            {
                float rise = animate ? (y + Motion * 9 * (1 + r / 10)) % 150 : y;
                float by = animate ? 150 - rise : y;
                c.Outline(x + (animate ? Mathf.Sin(Motion + r) * 2 : 0), by, r, 1, new Color(1, 1, 1, 0.5f));
            }
        }
        if (!Wide)
        {
            Time(Light, 16, date ? 62 : 80, 50, White, maxWidth: 120);
            if (date)
                c.Text(Heavy, ShortDate, 16, 99, 12, new Color(1, 1, 1, 0.85f), maxWidth: 140, spacing: 0.1f);
            return;
        }
        Time(Light, 26, date ? 64 : 82, 66, White, maxWidth: W - 120);
        if (date)
            c.Text(Heavy, ShortDate, 26, 110, 15, new Color(1, 1, 1, 0.85f), maxWidth: W - 120, spacing: 0.1f);
    }

    private void Fog()
    {
        var options = clock.Themes.For(GridClockTheme.Fog);
        bool date = options.Enabled("date");
        bool animate = !reduceMotion && options.Enabled("animation");
        int design = options.SelectedDigital;
        switch (design)
        {
            case 1: Otherworld(date, animate); break;
            case 2: Flashlight(date, animate, options.Choice("beam", 1, 2), options.Choice("beamSize", 1, 2)); break;
            case 3: SavePoint(date, animate, options.Choice("glow", 1, 2)); break;
            default: Street(date, animate, options.Choice("mist", 1, 2)); break;
        }
        if (design < 3)
        {
            int wear = options.Choice("wear", 1, 2);
            for (int index = 0; index < wear * 7; index++)
            {
                float x = Noise(index, 70) * W, y = Noise(index, 27) * H;
                c.Line(x, y, x + 4 + Noise(index, 5) * 8, y + (Noise(index, 9) - 0.5f) * 3, 0.8f, new Color(0.12f, 0.1f, 0.1f, 0.4f));
            }
            if (animate && options.Enabled("flicker", false))
                c.Fill(new Color(0, 0, 0, Noise((int)(frame % 9973), 31) * 0.18f));
        }
        if (options.Enabled("film"))
        {
            int seed = animate ? (int)(frame % 9973) : 0;
            for (int index = 0; index < (Wide ? 60 : 30); index++)
                c.Rect(Noise(index + seed * 61, 2) * W, Noise(index + seed * 61, 4) * H, 1, 1,
                    Noise(index, 8) > 0.5f ? new Color(1, 1, 1, 0.12f) : new Color(0, 0, 0, 0.14f));
        }
    }

    private void Street(bool date, bool animate, int mist)
    {
        var ink = Hex("2f352f");
        c.Vertical(Hex("a7b0a6"), Hex("6f786f"));
        if (!Wide)
        {
            c.Poly(Hex("59625a", 0.55f), 0, 168, 0, 70, 24, 70, 24, 52, 42, 52, 42, 168);
            c.Poly(Hex("59625a", 0.55f), 128, 168, 128, 60, 146, 60, 146, 76, 168, 76, 168, 168);
        }
        else
        {
            c.Poly(Hex("4c544d", 0.4f), 80, 168, 80, 90, 104, 90, 104, 168);
            c.Poly(Hex("4c544d", 0.4f), Shift(W - 376, 250, 168, 250, 80, 280, 80, 280, 168));
            c.Poly(Hex("59625a", 0.55f), 0, 168, 0, 60, 40, 60, 40, 40, 70, 40, 70, 168);
            c.Poly(Hex("59625a", 0.55f), Shift(W - 376, 300, 168, 300, 50, 330, 50, 330, 70, 376, 70, 376, 168));
        }
        float[] alpha = [0.35f, 0.6f, 0.8f];
        Wave(Wide ? 122 : 118, 3, 120, animate ? Motion * 6 : 0, new Color(0.9f, 0.92f, 0.886f, alpha[mist]));
        if (!Wide)
        {
            Time(Heavy, 84, date ? 62 : 80, 40, ink, HorizontalAlignment.Center, 150, 0.06f);
            if (date)
                c.Text(Heavy, ShortDate, 84, 106, 12, ink, HorizontalAlignment.Center, 150, 0.36f);
            return;
        }
        Time(Heavy, W / 2, date ? 68 : 84, 62, ink, HorizontalAlignment.Center, W - 60, 0.1f);
        if (date)
            c.Text(Heavy, ShortDate, W / 2, 115, 15, ink, HorizontalAlignment.Center, W - 40, 0.45f);
    }

    private void Otherworld(bool date, bool animate)
    {
        var ink = Hex("e9c9a8");
        var warm = Hex("7a2a16").Lerp(Hex("8e3a1e"), animate ? (Mathf.Sin(Motion * 0.9f) + 1) / 2 : 0);
        c.Fill(Hex("1a0605"));
        if (Wide)
            c.Radial(W * 0.3f, 84, W * 0.8f, 134, warm, Hex("1a0605"));
        else
            c.Radial(67, 76, 118, 118, warm, Hex("1a0605"));
        float step = (Wide ? 18 : 14) * Mathf.Sqrt2;
        for (float k = 0; k < W + H; k += step)
        {
            c.Line(k, 0, k - H, H, 2, Hex("5b2016", 0.8f));
            c.Line(k - H, 0, k, H, 2, Hex("5b2016", 0.8f));
        }
        var shadow = new Color(0, 0, 0, 0.8f);
        if (!Wide)
        {
            Time(Typewriter, 16, date ? 71 : 84, 46, ink, maxWidth: 140, shadow: shadow, offset: new Vector2(1.5f, 2));
            if (date)
                c.Text(Typewriter, ShortDate, 16, 107, 13, ink, maxWidth: 140, spacing: 0.08f, shadow: shadow, shadowOffset: new Vector2(1, 1));
            return;
        }
        Time(Typewriter, 26, date ? 60 : 84, 62, ink, maxWidth: W - 80, shadow: shadow, offset: new Vector2(2, 2));
        if (date)
            c.Text(Typewriter, ShortDate, 26, 107, 16, ink, maxWidth: W - 80, spacing: 0.1f, shadow: shadow, shadowOffset: new Vector2(1, 1));
        c.Circle(W - 21, 21, 5, Hex("8a3a22"));
        c.Circle(W - 21, 147, 5, Hex("8a3a22"));
    }

    private void Flashlight(bool date, bool animate, int beam, int beamSize)
    {
        var ink = Hex("fff8e2");
        var light = Hex("fff6d6");
        c.Fill(Hex("050505"));
        float strength = new[] { 0.6f, 1f, 1.35f }[beam], size = new[] { 0.75f, 1f, 1.3f }[beamSize];
        float dx = animate ? Mathf.Sin(Motion * 0.7f) * 10 : 0, dy = animate ? Mathf.Cos(Motion * 0.5f) * 6 : 0;
        if (!Wide)
        {
            c.Glow(76 + dx, 76 + dy, 84 * size, 84 * size, new Color(light, Mathf.Min(1, 0.5f * strength)));
            Time(Black, 84, date ? 70 : 86, 44, ink, HorizontalAlignment.Center, 150);
            if (date)
                c.Text(Heavy, ShortDate, 84, 110, 12, new Color(ink, 0.7f), HorizontalAlignment.Center, 150, 0.18f);
            return;
        }
        float cx = W * 0.32f + dx, cy = 84 + dy;
        c.Glow(cx, cy, W * 0.45f * size, 76 * size, new Color(light, Mathf.Min(1, 0.22f * strength)));
        c.Glow(cx, cy, W * 0.27f * size, 46 * size, new Color(light, Mathf.Min(1, 0.36f * strength)));
        Time(Black, 30, date ? 63 : 84, 64, ink, maxWidth: W - 60);
        if (date)
            c.Text(Heavy, ShortDate, 30, 109, 15, new Color(ink, 0.75f), maxWidth: W - 60, spacing: 0.18f);
    }

    private void SavePoint(bool date, bool animate, int glow)
    {
        c.Fill(Hex("0a0303"));
        float strength = new[] { 0.45f, 0.7f, 0.95f }[glow] * (animate ? 0.8f + Mathf.Sin(Motion * 2) * 0.2f : 1);
        float x = Wide ? 20 : 20, middle = x + 64;
        c.Glow(middle, 84, 104, 104, new Color(0.86f, 0.12f, 0.12f, strength));
        c.Rect(x, 20, 128, 128, Hex("c4161c"));
        for (int ring = 0; ring < 5; ring++)
        {
            float inset = ring * 3, alpha = 0.14f - ring * 0.025f;
            var shade = new Color(0, 0, 0, alpha);
            c.Rect(x + inset, 20 + inset, 128 - inset * 2, 3, shade);
            c.Rect(x + inset, 145 - inset, 128 - inset * 2, 3, shade);
            c.Rect(x + inset, 23 + inset, 3, 122 - inset * 2, shade);
            c.Rect(x + 125 - inset, 23 + inset, 3, 122 - inset * 2, shade);
        }
        bool period = Period.Length > 0;
        float y = period ? (date ? 66 : 74) : (date ? 74 : 84);
        c.Text(Typewriter, HourMinute + (clock.HasSeconds ? ":" + Seconds : ""), middle, y, 36, White, HorizontalAlignment.Center, 112);
        if (period)
            c.Text(Typewriter, Upper(Period), middle, y + 26, 13, White, HorizontalAlignment.Center);
        if (date)
            c.Text(Typewriter, ShortDate, middle, y + (period ? 44 : 28), 11, White, HorizontalAlignment.Center, 112, 0.06f);
        if (!Wide)
            return;
        float left = 170, room = W - left - 18;
        c.Text(Typewriter, T("¿Guardar la partida?", "Save your game?"), left, 46, 16, Hex("d9c6c6"), maxWidth: room);
        c.Text(Typewriter, T("▸ Sí", "▸ Yes"), left, 71, 16, White, maxWidth: room);
        c.Text(Typewriter, "No", left + 14, 96, 16, new Color(1, 1, 1, 0.6f), maxWidth: room);
    }
}
