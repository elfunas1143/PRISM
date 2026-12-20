using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The six general styles: default, minimal, flip, LED, circular and vertical typography.</summary>
internal sealed partial class GridClockDesigns
{
    private static readonly int[] Segments = [0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F];

    /// <summary>A rounded label; y is its middle. Returns its width.</summary>
    private float Pill(Font font, string text, float x, float y, float size, Color ink, Color fill, float padX = 9, float padY = 4,
        HorizontalAlignment align = HorizontalAlignment.Left, float spacing = 0, Color? border = null, float radius = -1, float maxWidth = 0)
    {
        if (maxWidth > 0)
            size = c.Fit(font, text, size, maxWidth - padX * 2, spacing);
        float width = c.Measure(font, text, size, spacing) + padX * 2;
        float height = size * 1.1f + padY * 2;
        float left = align switch { HorizontalAlignment.Center => x - width / 2, HorizontalAlignment.Right => x - width, _ => x };
        c.Round(left, y - height / 2, width, height, radius < 0 ? height / 2 : radius, fill, border, border is null ? 0 : 1);
        c.Text(font, text, left + padX, y, size, ink, spacing: spacing);
        return width;
    }

    private void Default()
    {
        var colour = Hex(clock.DefaultColor);
        var ink = colour.Luminance > 0.62f ? Hex("151c2b") : White;
        c.Diagonal(colour.Lightened(0.28f), colour);
        bool date = !clock.HideDefaultDate;
        if (!Wide)
        {
            if (date)
            {
                Pill(Heavy, ShortDate, 16, 27, 12, ink, new Color(ink, 0.22f), spacing: 0.06f, maxWidth: 136);
                Time(Black, 16, 88, 50, ink, maxWidth: 136);
            }
            else
                Time(Black, 84, 78, 58, ink, HorizontalAlignment.Center, maxWidth: 136);
            c.Round(16, 147, 136, 5, 2.5f, new Color(ink, 0.3f));
            c.Round(16, 147, Mathf.Max(5, 136 * DayFraction), 5, 2.5f, ink);
            return;
        }
        float dial = W - 78;
        c.Circle(dial, 84, 49, new Color(ink, 0.16f));
        c.Outline(dial, 84, 46.5f, 5.6f, ink);
        for (int hour = 0; hour < 12; hour++)
        {
            var direction = Vector2.Up.Rotated(hour * Mathf.Tau / 12);
            c.Stroke(dial + direction.X * 35, 84 + direction.Y * 35, dial + direction.X * 39, 84 + direction.Y * 39, 3, ink);
        }
        float minute = (now.Minute + now.Second / 60f) / 60f;
        float hourTurn = ((now.Hour % 12) + minute) / 12f;
        var hourHand = Vector2.Up.Rotated(hourTurn * Mathf.Tau) * 24.6f;
        var minuteHand = Vector2.Up.Rotated(minute * Mathf.Tau) * 36;
        c.Stroke(dial, 84, dial + hourHand.X, 84 + hourHand.Y, 7.8f, ink);
        c.Stroke(dial, 84, dial + minuteHand.X, 84 + minuteHand.Y, 5.6f, ink);
        float room = W - 22 - 112 - 22 - 22;
        if (date)
        {
            c.Text(Heavy, MediumDate, 22, 54, 16, new Color(ink, 0.9f), maxWidth: room);
            Time(Black, 22, 100, 66, ink, maxWidth: room);
        }
        else
            Time(Black, 22, 84, 72, ink, maxWidth: room);
    }

    private void Minimal()
    {
        bool dark = clock.MinimalDark;
        Color background = dark ? Hex("0d0d0f") : White, ink = dark ? Hex("f5f5f5") : Hex("111111"), soft = dark ? Hex("a3a3a3") : Hex("6b6b6b");
        c.Fill(background);
        bool date = !clock.HideMinimalDate;
        if (!Wide)
        {
            Time(Regular, 84, date ? 67 : 76, 52, ink, HorizontalAlignment.Center, 140, -0.01f);
            c.Rect(70, date ? 98 : 108, 28, 2, ink);
            if (date)
                c.Text(Bold, ShortDate, 84, 117, 13, soft, HorizontalAlignment.Center, 140, 0.12f);
            return;
        }
        if (!date)
        {
            Time(Regular, W / 2, 84, 74, ink, HorizontalAlignment.Center, W - 44);
            return;
        }
        float time = Time(Regular, 22, 84, 68, ink, maxWidth: W * 0.56f);
        float line = 22 + time + 18;
        c.Rect(line, 40, 1, 88, dark ? new Color(1, 1, 1, 0.25f) : new Color(0, 0, 0, 0.2f));
        float room = W - line - 19 - 16;
        c.Text(Heavy, Capital(DayName), line + 19, 72, 18, ink, maxWidth: room);
        c.Text(Bold, DayAndMonth, line + 19, 96, 15, soft, maxWidth: room);
    }

    /// <summary>A flip card with a lighter top half and a hinge; it folds at the hinge while it turns.</summary>
    private void Card(float x, float y, float w, float h, string text, float size, float squash = 1)
    {
        c.Round(x, y + 3, w, h, 8, new Color(0, 0, 0, 0.45f));
        float middle = y + h / 2;
        float half = h / 2 * squash;
        c.Round(x, middle - half, w, half * 2, 8, Hex("3a3d44"));
        c.Round(x, middle, w, half, 8, Hex("2e3137"));
        c.Rect(x, middle, w, Mathf.Min(8, half), Hex("2e3137"));
        c.Text(Heavy, text, x + w / 2, middle, size * squash, Hex("f4f4f4"), HorizontalAlignment.Center, w * 0.92f);
        c.Rect(x, middle - 1, w, 2, Hex("111111"));
    }

    private void Flip()
    {
        c.Fill(Hex("121316"));
        long interval = TimeSpan.TicksPerMinute;
        float phase = reduceMotion ? 1 : Mathf.Clamp((float)(now.Ticks % interval) / (TimeSpan.TicksPerMillisecond * 320), 0, 1);
        var before = now.AddMinutes(-1);
        string previous = before.ToString(Twelve ? "hhmm" : "HHmm", CultureInfo.InvariantCulture);
        string digits = Hours + Minutes;
        float secondPhase = reduceMotion ? 1 : Mathf.Clamp((float)(now.Ticks % TimeSpan.TicksPerSecond) / (TimeSpan.TicksPerMillisecond * 320), 0, 1);
        string previousSeconds = now.AddSeconds(-1).ToString("ss", CultureInfo.InvariantCulture);

        (string Text, float Squash) Turning(string current, string old, int from, int count, float at)
        {
            string shown = current.Substring(from, count), then = old.Substring(from, count);
            if (shown == then || at >= 1)
                return (shown, 1);
            return (at < 0.5f ? then : shown, Mathf.Max(0.04f, Mathf.Abs(Mathf.Cos(at * Mathf.Pi))));
        }

        if (!Wide)
        {
            var labels = new List<string>();
            if (Period.Length > 0) labels.Add(Period);
            if (clock.HasSeconds) labels.Add(Seconds + " S");
            float top = labels.Count > 0 ? 26 : 38;
            var hours = Turning(digits, previous, 0, 2, phase);
            var minutes = Turning(digits, previous, 2, 2, phase);
            Card(14, top, 66, 92, hours.Text, 44, hours.Squash);
            Card(88, top, 66, 92, minutes.Text, 44, minutes.Squash);
            if (labels.Count > 0)
                c.Text(Heavy, Upper(string.Join(" · ", labels)), 84, 135, 12, Hex("8b8f99"), HorizontalAlignment.Center, 150, 0.16f);
            return;
        }
        bool column = clock.HasSeconds || Period.Length > 0;
        float total = 58 * 4 + 16 + (column ? 34 + 5 * 8 + 6 : 4 * 8);
        float scale = Mathf.Min(1, (W - 24) / total);
        float x = (W - total * scale) / 2;
        float cardW = 58 * scale, gap = 8 * scale;
        for (int index = 0; index < 4; index++)
        {
            if (index == 2)
            {
                c.Circle(x + 8 * scale, 73, 4, Hex("e8e8e8"));
                c.Circle(x + 8 * scale, 95, 4, Hex("e8e8e8"));
                x += 16 * scale + gap;
            }
            var card = Turning(digits, previous, index, 1, phase);
            Card(x, 34, cardW, 100, card.Text, 62, card.Squash);
            x += cardW + gap;
        }
        if (!column)
            return;
        x += 6 * scale;
        float small = 34 * scale;
        if (clock.HasSeconds)
        {
            bool both = Period.Length > 0;
            float h = both ? 38 : 46;
            var tens = Turning(Seconds, previousSeconds, 0, 1, secondPhase);
            var units = Turning(Seconds, previousSeconds, 1, 1, secondPhase);
            Card(x, 35, small, h, tens.Text, 26, tens.Squash);
            Card(x, both ? 79 : 87, small, h, units.Text, 26, units.Squash);
            if (both)
                c.Text(Heavy, Period, x + small / 2, 130, 12, Hex("8b8f99"), HorizontalAlignment.Center, small + 8);
        }
        else
            Card(x, 61, small, 46, Period, 14);
    }

    /// <summary>A seven-segment digit leaning six degrees: unlit segments stay faintly visible.</summary>
    private void Digit(char digit, float x, float y, float w, float h, Color on, Color off, bool glow = true)
    {
        float t = w * 0.2f, g = t * 0.18f, lean = 0.105f, centre = y + h / 2;
        float left = x + t / 2, right = x + w - t / 2, top = y + t / 2, middle = y + h / 2, bottom = y + h - t / 2;
        int lit = digit is >= '0' and <= '9' ? Segments[digit - '0'] : 0;
        (float, float, float, float)[] parts =
        [
            (left + g, top, right - g, top), (right, top + g, right, middle - g), (right, middle + g, right, bottom - g),
            (left + g, bottom, right - g, bottom), (left, middle + g, left, bottom - g), (left, top + g, left, middle - g),
            (left + g, middle, right - g, middle)
        ];
        for (int pass = 0; pass < 2; pass++)
            for (int index = 0; index < 7; index++)
            {
                bool shown = (lit & (1 << index)) != 0;
                if (pass == 0 && !(shown && glow))
                    continue;
                float half = pass == 0 ? t * 0.95f : t / 2;
                var colour = pass == 0 ? new Color(on, 0.16f) : shown ? on : off;
                var (x1, y1, x2, y2) = parts[index];
                bool across = y1 == y2;
                Vector2[] points = across
                    ? [new(x1, y1), new(x1 + half, y1 - half), new(x2 - half, y2 - half), new(x2, y2), new(x2 - half, y2 + half), new(x1 + half, y1 + half)]
                    : [new(x1, y1), new(x1 + half, y1 + half), new(x2 + half, y2 - half), new(x2, y2), new(x2 - half, y2 - half), new(x1 - half, y1 + half)];
                var flat = new float[points.Length * 2];
                for (int point = 0; point < points.Length; point++)
                {
                    flat[point * 2] = points[point].X + (centre - points[point].Y) * lean;
                    flat[point * 2 + 1] = points[point].Y;
                }
                c.Poly(colour, flat);
            }
    }

    /// <summary>A row of seven-segment digits with a colon; returns the width.</summary>
    private float LedRow(string text, float x, float y, float w, float h, float gap, Color on, Color off)
    {
        float start = x;
        foreach (char letter in text)
        {
            if (letter == ':')
            {
                float r = w * 0.1f, lean = h * 0.18f * 0.105f;
                c.Circle(x + w * 0.2f + lean, y + h * 0.32f, r, on);
                c.Circle(x + w * 0.2f - lean, y + h * 0.68f, r, on);
                x += w * 0.4f + gap;
                continue;
            }
            Digit(letter, x, y, w, h, on, off);
            x += w + gap;
        }
        return x - gap - start;
    }

    private void Led()
    {
        Color on = Hex("3dff6e"), off = Hex("0f2a14"), dim = Hex("1d4a26");
        c.Fill(Hex("050806"));
        if (!Wide)
        {
            LedRow(Hours, 30, 25, 30, 54, 8, on, off);
            LedRow(Minutes, 30, 89, 30, 54, 8, on, off);
            bool morning = now.Hour < 12;
            c.Text(Mono, Upper(DayShort), 118, 63, 11, on, maxWidth: 40);
            c.Text(Mono, "AM", 118, 84, 11, morning ? on : dim);
            c.Text(Mono, "PM", 118, 105, 11, morning ? dim : on);
            return;
        }
        float width = LedRow(HourMinute, 26, 22, 36, 64, 10, on, off);
        if (clock.HasSeconds)
            LedRow(Seconds, 26 + width + 12, 54, 18, 32, 5, on, off);
        string[] days = Spanish ? ["L", "M", "X", "J", "V", "S", "D"] : ["M", "T", "W", "T", "F", "S", "S"];
        int today = ((int)now.DayOfWeek + 6) % 7;
        float x = 20;
        for (int index = 0; index < 7; index++)
            x += c.Text(Mono, days[index], x, 144, 13, index == today ? on : dim) + 12;
        string date = Spanish ? now.ToString("dd'·'MM", CultureInfo.InvariantCulture) : now.ToString("MM'·'dd", CultureInfo.InvariantCulture);
        float dateWidth = c.Text(Mono, date, W - 20, 144, 13, on, HorizontalAlignment.Right);
        if (Period.Length > 0)
            c.Text(Mono, Upper(Period), W - 20 - dateWidth - 12, 144, 13, on, HorizontalAlignment.Right);
    }

    /// <summary>Sixty marks around a circle; those up to the current second are lit.</summary>
    private void Ticks(float x, float y, float inner, float outer, float width, Color lit, Color unlit)
    {
        for (int index = 0; index < 60; index++)
        {
            var direction = Vector2.Up.Rotated(index * Mathf.Tau / 60);
            c.Stroke(x + direction.X * inner, y + direction.Y * inner, x + direction.X * outer, y + direction.Y * outer, width,
                index <= now.Second ? lit : unlit);
        }
    }

    private void Circular()
    {
        bool light = clock.CircularLight;
        var ring = Hex(clock.RingColor);
        Color background = light ? White : Hex("0d0f14"), ink = light ? Hex("111111") : White, off = light ? Hex("e3e7ef") : Hex("262a35");
        var accent = light && ring.Luminance > 0.6f ? ring.Darkened(0.25f) : ring;
        c.Fill(background);
        if (!Wide)
        {
            Ticks(84, 84, 66, 75, 3.6f, accent, off);
            Time(Black, 84, 80, 40, ink, HorizontalAlignment.Center, 104);
            c.Text(Heavy, Upper($"{DayShort} {now.Day}"), 84, 106, 12, accent, HorizontalAlignment.Center, 100, 0.1f);
            return;
        }
        Ticks(84, 84, 53, 62, 3.2f, accent, off);
        c.Text(Black, Seconds, 84, 80, 36, ink, HorizontalAlignment.Center);
        c.Text(Heavy, T("SEG", "SEC"), 84, 104, 11, light ? Hex("7a8190") : Hex("8f96a6"), HorizontalAlignment.Center, spacing: 0.1f);
        Time(Black, 176, 76, 58, ink, maxWidth: W - 176 - 20, seconds: false);
        c.Text(Heavy, MediumDate, 176, 114, 15, light ? Hex("5c6372") : Hex("a6adbb"), maxWidth: W - 176 - 20);
    }

    private void Vertical()
    {
        var background = Hex(clock.VerticalBackground);
        var ink = Hex(clock.VerticalInk);
        c.Fill(background);
        Font type = clock.Typeface switch
        {
            GridClockTypeface.Serif => SerifBold,
            GridClockTypeface.Monospace => Mono,
            _ => Black
        };
        if (!Wide)
        {
            c.Text(type, Hours, 22, 55, 72, ink, maxWidth: 124);
            c.Text(type, Minutes, 22, 114, 72, new Color(ink, ink.A * 0.55f), maxWidth: 124);
            if (Period.Length > 0)
                c.Text(Heavy, Upper(Period), 146, 146, 14, new Color(ink, 0.7f), HorizontalAlignment.Right);
            return;
        }
        float hours = c.Text(type, Hours, 26, 84, 104, ink, maxWidth: W * 0.5f);
        float x = 26 + hours + 18;
        float room = W - x - 20;
        c.Text(clock.Typeface == GridClockTypeface.Serif ? SerifItalic : type, Minutes, x, 62, 56, ink, maxWidth: room);
        c.Rect(x, 92, Mathf.Min(room, 112), 1, new Color(ink, 0.3f));
        string info = Upper((Period.Length > 0 ? Period + " · " : "") + $"{DayShort} {now.Day}");
        c.Text(Heavy, info, x, 110, 13, ink, maxWidth: room, spacing: 0.08f);
    }
}
