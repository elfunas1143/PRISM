using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The twelve new styles proposed in the 2026-12-18 mock-ups.</summary>
internal sealed partial class GridClockDesigns
{
    // A 5 × 7 dot font for the station board and the pixel styles; the colon is one column wide.
    private static readonly Dictionary<char, string[]> DotFont = new()
    {
        ['0'] = ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["01110", "10001", "00001", "00010", "00100", "01000", "11111"],
        ['3'] = ["11111", "00010", "00100", "00010", "00001", "10001", "01110"],
        ['4'] = ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
        ['5'] = ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
        ['6'] = ["00110", "01000", "10000", "11110", "10001", "10001", "01110"],
        ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
        ['9'] = ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
        [':'] = ["0", "0", "1", "0", "1", "0", "0"]
    };

    private static float DotWidth(string text) => text.Sum(letter => DotFont[letter][0].Length + 1) - 1;

    /// <summary>Text in the dot font: round dots, or square pixels. Unlit cells are drawn only when given a colour.</summary>
    private float Dots(string text, float x, float y, float cell, Color on, Color? off, bool square = false)
    {
        float start = x;
        foreach (char letter in text)
        {
            var glyph = DotFont[letter];
            for (int row = 0; row < 7; row++)
                for (int column = 0; column < glyph[row].Length; column++)
                {
                    bool lit = glyph[row][column] == '1';
                    float cx = x + (column + 0.5f) * cell, cy = y + (row + 0.5f) * cell;
                    if (square)
                    {
                        if (lit)
                            c.Rect(x + column * cell, y + row * cell, cell + 0.05f, cell + 0.05f, on);
                        continue;
                    }
                    if (lit)
                    {
                        c.Circle(cx, cy, cell * 0.62f, new Color(on, 0.14f));
                        c.Circle(cx, cy, cell * 0.38f, on);
                    }
                    else if (off is { } dim)
                        c.Circle(cx, cy, cell * 0.38f, dim);
                }
            x += (glyph[0].Length + 1) * cell;
        }
        return x - cell - start;
    }

    private (TimeSpan Rise, TimeSpan Set) Sun => _sun ??= GridClockSun.Today(now);
    private (TimeSpan Rise, TimeSpan Set)? _sun;
    private string Clock(TimeSpan time) => DateTime.Today.Add(time).ToString(Twelve ? "h:mm tt" : "HH:mm", culture);

    /// <summary>A 24-hour bar: night, dawn, day and dusk, with a mark at the current time.</summary>
    private void DayBar(float x, float y, float w, float h, Color background)
    {
        Color night = Hex("1b2350"), dawn = Hex("ff9d5c"), day = Hex("7cc8ff"), dusk = Hex("ff8a5c");
        float rise = (float)Sun.Rise.TotalHours, set = Mathf.Max(rise + 3, (float)Sun.Set.TotalHours);
        (float Hour, Color Colour)[] stops =
        [
            (0, night), (Mathf.Max(0, rise - 0.75f), night), (rise, dawn), (Mathf.Min(set, rise + 1.25f), day),
            (Mathf.Max(rise + 1.25f, set - 1.25f), day), (set, dusk), (Mathf.Min(24, set + 0.75f), night), (24, night)
        ];
        float cap = h / 2;
        c.Circle(x + cap, y + cap, cap, night);
        c.Circle(x + w - cap, y + cap, cap, night);
        float span = w - h;
        for (int index = 0; index < stops.Length - 1; index++)
        {
            float from = x + cap + span * stops[index].Hour / 24, to = x + cap + span * stops[index + 1].Hour / 24;
            if (to > from)
                c.Horizontal(stops[index].Colour, stops[index + 1].Colour, from, y, to - from, h);
        }
        float mark = x + cap + span * DayFraction;
        c.Round(mark - 4, y - 6, 8, h + 12, 3, background);
        c.Round(mark - 2, y - 4, 4, h + 8, 2, Hex("1b2440"));
    }

    private void DayLine()
    {
        Color background = Hex("fbf7f0"), ink = Hex("1b2440"), soft = Hex("8a7f6e");
        c.Fill(background);
        if (!Wide)
        {
            c.Text(Black, ShortDate, 16, 23, 12, soft, maxWidth: 136, spacing: 0.08f);
            Time(Black, 16, 74, 48, ink, maxWidth: 136, spacing: -0.01f);
            DayBar(16, 116, 136, 10, background);
            c.Text(Heavy, Clock(Sun.Rise), 16, 144, 11, soft);
            c.Text(Heavy, Clock(Sun.Set), 152, 144, 11, soft, HorizontalAlignment.Right);
            return;
        }
        c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), 22, 26, 14, soft, maxWidth: W * 0.55f, spacing: 0.08f);
        Time(Black, 22, 66, 60, ink, maxWidth: W * 0.55f, spacing: -0.01f);
        var time = now.TimeOfDay;
        (string First, string Second) light;
        if (time < Sun.Rise)
            light = (T("Amanece a las", "Sunrise at"), Clock(Sun.Rise));
        else if (time < Sun.Set)
        {
            var left = Sun.Set - time;
            string amount = $"{(int)left.TotalHours} h {left.Minutes} m";
            light = Spanish ? ("Quedan " + amount, "de luz") : (amount, "of daylight left");
        }
        else
            light = (T("Anocheció a las", "Sunset was at"), Clock(Sun.Set));
        float room = W * 0.36f;
        c.Text(Black, light.First, W - 22, 36, 13, ink, HorizontalAlignment.Right, room);
        c.Text(Heavy, light.Second, W - 22, 54, 13, soft, HorizontalAlignment.Right, room);
        DayBar(22, 116, W - 44, 12, background);
        for (int mark = 0; mark <= 4; mark++)
        {
            float x = 22 + 6 + (W - 56) * mark / 4;
            var align = mark == 0 ? HorizontalAlignment.Left : mark == 4 ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            c.Text(Heavy, (mark * 6).ToString(CultureInfo.InvariantCulture), mark == 0 ? 22 : mark == 4 ? W - 22 : x, 146, 11, soft, align);
        }
    }

    private void Words()
    {
        c.Fill(Hex("111214"));
        int extra = now.Minute % 5;
        if (!Wide)
        {
            var grid = Spanish ? GridClockWords.SpanishGrid : GridClockWords.EnglishGrid;
            var lit = GridClockWords.Lit(now, Spanish);
            float cellW = 128f / 11, cellH = 128f / 10;
            for (int row = 0; row < 10; row++)
                for (int column = 0; column < 11; column++)
                {
                    float x = 20 + (column + 0.5f) * cellW, y = 20 + (row + 0.5f) * cellH;
                    bool on = lit.Contains((row, column));
                    if (on)
                        c.Glow(x, y, cellW * 0.9f, cellH * 0.9f, new Color(1, 1, 1, 0.12f));
                    c.Text(Mono, grid[row][column].ToString(), x, y, 10.5f, on ? White : Hex("34363c"), HorizontalAlignment.Center);
                }
            // The minutes past the last five light the corners, as on a classic word clock.
            (float, float)[] corners = [(10, 10), (158, 10), (158, 158), (10, 158)];
            for (int index = 0; index < 4; index++)
                c.Circle(corners[index].Item1, corners[index].Item2, 2.6f, index < extra ? Hex("ffcf5a") : Hex("2a2b30"));
            return;
        }
        var (first, second) = GridClockWords.Sentence(now, Spanish);
        float room = W - 48;
        float size = Mathf.Min(36, Mathf.Min(c.Fit(Black, first, 36, room), c.Fit(Black, second, 36, room)));
        c.Text(Black, first, 24, 40, size, Hex("f2f2f2"));
        c.Text(Black, second, 24, 40 + size * 1.05f, size, Hex("ffcf5a"));
        for (int index = 0; index < 4; index++)
            c.Circle(28.5f + index * 15, 140, 4.5f, index < extra ? Hex("ffcf5a") : Hex("333333"));
        c.Text(Heavy, ShortDate, W - 24, 140, 13, Hex("9a9a9a"), HorizontalAlignment.Right, W - 110, 0.06f);
    }

    private void Station()
    {
        Color on = Hex("ffb020"), off = Hex("1f1604"), label = Hex("8a6414");
        c.Fill(Hex("120c02"));
        if (!Wide)
        {
            bool period = Period.Length > 0;
            float dot = period ? 7.6f : 8.3f;
            float span = DotWidth("10") * dot, top = period ? 14 : 22;
            Dots(Hours, 84 - span / 2, top, dot, on, off);
            Dots(Minutes, 84 - span / 2, top + 8 * dot, dot, on, off);
            if (period)
                c.Text(Mono, Upper(Period), 84, 150, 11, on, HorizontalAlignment.Center, spacing: 0.12f);
            return;
        }
        c.Text(Mono, T("HORA LOCAL", "LOCAL TIME"), 20, 24, 12, label, spacing: 0.1f);
        c.Text(Mono, T("ANDÉN 1", "PLATFORM 1"), W - 20, 24, 12, label, HorizontalAlignment.Right, spacing: 0.1f);
        float cell = Mathf.Min(9, (W - 40 - (clock.HasSeconds ? 78 : 0)) / DotWidth("10:16"));
        float width = Dots(HourMinute, 20, 52, cell, on, off);
        if (clock.HasSeconds)
            Dots(Seconds, 20 + width + 12, 52 + 7 * cell - 42, 6, on, off);
        else if (Period.Length > 0)
            c.Text(Mono, Upper(Period), 20 + width + 14, 52 + 7 * cell - 8, 14, on);
        // The date runs as a sign, fading at the edges.
        string sign = Upper(Spanish ? $"{DayName} {now.Day} de {MonthName} · {now.Year}" : $"{DayName}, {MonthName} {now.Day} · {now.Year}") + "        ";
        float size = 13, spacing = 0.14f;
        float lap = c.Measure(Mono, sign, size, spacing) + spacing * size;
        float offset = reduceMotion ? 0 : Motion * 22 % lap;
        float left = 20, right = W - 20;
        for (int copy = 0; copy < 3; copy++)
        {
            float x = left - offset + copy * lap;
            foreach (char letter in sign)
            {
                string glyph = letter.ToString();
                float advance = c.Measure(Mono, glyph, size) + spacing * size;
                if (x >= left && x + advance <= right + 1)
                {
                    float fade = Mathf.Clamp(Mathf.Min(x - left, right - x - advance) / 14, 0, 1);
                    c.Text(Mono, glyph, x, 142, size, new Color(on, reduceMotion ? 1 : 0.25f + fade * 0.75f));
                }
                x += advance;
            }
        }
    }

    private void Rings()
    {
        c.Fill(Hex("0b0c10"));
        (float Part, Color Colour, Color Track, string Label)[] rings =
        [
            (((now.Hour % 12) + now.Minute / 60f) / 12f, Hex("ff6b6b"), Hex("2a1416"),
                T($"{(Twelve ? now.Hour % 12 is 0 ? 12 : now.Hour % 12 : now.Hour)} horas", $"{(Twelve ? now.Hour % 12 is 0 ? 12 : now.Hour % 12 : now.Hour)} hours")),
            ((now.Minute + now.Second / 60f) / 60f, Hex("b8f25a"), Hex("1f2a12"), T($"{now.Minute} minutos", $"{now.Minute} minutes")),
            (now.Second / 60f, Hex("4fd8f0"), Hex("0f2a30"), T($"{now.Second} segundos", $"{now.Second} seconds"))
        ];
        float x = Wide ? 87 : 84, scale = Wide ? 1.5f : 1.68f;
        for (int index = 0; index < 3; index++)
        {
            float radius = (42 - index * 10) * scale, width = 7 * scale;
            c.Outline(x, 84, radius, width, rings[index].Track);
            float part = Mathf.Max(0.004f, rings[index].Part);
            c.Arc(x, 84, radius, 0, part, width, rings[index].Colour);
            var start = Vector2.Up * radius;
            var end = Vector2.Up.Rotated(part * Mathf.Tau) * radius;
            c.Circle(x + start.X, 84 + start.Y, width / 2, rings[index].Colour);
            c.Circle(x + end.X, 84 + end.Y, width / 2, rings[index].Colour);
        }
        if (!Wide)
        {
            c.Text(Black, HourMinute, 84, 84, 20, White, HorizontalAlignment.Center, 54);
            return;
        }
        float left = 184, room = W - left - 22;
        Time(Black, left, 52, 50, White, maxWidth: room, seconds: false);
        for (int index = 0; index < 3; index++)
        {
            c.Circle(left + 5, 92 + index * 20, 5, rings[index].Colour);
            c.Text(Heavy, rings[index].Label, left + 18, 92 + index * 20, 14, White, maxWidth: room - 18);
        }
    }

    private void Terminal()
    {
        Color ink = Hex("cfe8c6"), dim = Hex("6c8a62");
        c.Fill(Hex("0c0f0a"));
        bool cursor = reduceMotion || now.Millisecond < 500;
        if (!Wide)
        {
            c.Text(MonoRegular, T("$ hora", "$ time"), 16, 22, 12, dim);
            Time(Mono, 16, 84, 40, ink, maxWidth: 136, suffixFont: MonoRegular);
            float width = c.Text(MonoRegular, MediumDate, 16, 146, 12, ink, maxWidth: 124);
            if (cursor)
                c.Rect(16 + width + 4, 139, 8, 14, ink);
            return;
        }
        c.Rect(-1, -1, W + 2, 27, Hex("1a1f17"));
        c.Circle(16.5f, 13, 4.5f, Hex("ff6058"));
        c.Circle(31.5f, 13, 4.5f, Hex("ffbd2e"));
        c.Circle(46.5f, 13, 4.5f, Hex("28c940"));
        c.Text(MonoRegular, T("prism — cuadrícula", "prism — grid"), 62, 13, 11, dim);
        string user = T("prism@cuadricula", "prism@grid");
        float x = 18 + c.Text(MonoRegular, user, 18, 48, 13, Hex("7fd46a"));
        x += c.Text(MonoRegular, ":~$", x, 48, 13, dim);
        c.Text(MonoRegular, T(" hora", " time"), x, 48, 13, ink);
        Time(Mono, 18, 86, 46, ink, maxWidth: W - 36, suffixFont: MonoRegular);
        float line = c.Text(MonoRegular, $"{DayName} {now.Day} {MonthShort} {now.Year}", 18, 124, 13, ink, maxWidth: W - 52);
        if (cursor)
            c.Rect(18 + line + 6, 116, 8, 15, ink);
    }

    private static bool Daylight(DateTime time) => time.Hour is >= 7 and < 19;

    /// <summary>A sun, or a crescent moon cut by the colour behind it.</summary>
    private void SkyIcon(float x, float y, bool day, Color behind, float scale = 1)
    {
        if (day)
        {
            for (int ray = 0; ray < 8; ray++)
            {
                var direction = Vector2.Up.Rotated(ray * Mathf.Tau / 8);
                c.Stroke(x + direction.X * 7.5f * scale, y + direction.Y * 7.5f * scale, x + direction.X * 10 * scale, y + direction.Y * 10 * scale,
                    2 * scale, Hex("f0a020"));
            }
            c.Circle(x, y, 4.5f * scale, Hex("ffc83d"));
            return;
        }
        c.Circle(x, y, 8 * scale, Hex("ffe08a"));
        c.Circle(x + 4.5f * scale, y - 3.5f * scale, 7 * scale, behind);
    }

    private void DualZone()
    {
        var city = GridClockZones.Cities[clock.ZoneCity];
        string name = Upper(Spanish ? city.Spanish : city.English);
        var other = GridClockZones.Time(clock.ZoneCity, now);
        string difference = GridClockZones.Difference(now, other, culture);
        string otherTime = other.ToString(Twelve ? "hh:mm" : "HH:mm", CultureInfo.InvariantCulture);
        string otherPeriod = Twelve ? other.ToString("tt", culture) : "";
        bool hereDay = Daylight(now), thereDay = Daylight(other);
        Color DayTop = Hex("bfe3ff"), DayBottom = Hex("f1f8ff"), NightTop = Hex("141a38"), NightBottom = Hex("2b2f6a");
        if (!Wide)
        {
            c.Fill(hereDay ? White : NightTop);
            var here = hereDay ? Hex("14233f") : White;
            c.Text(Black, T("AQUÍ", "HERE"), 16, 22, 12, hereDay ? Hex("7a8190") : Hex("9fb4ff"), spacing: 0.08f);
            Time(Black, 16, 62, 44, here, maxWidth: 136, seconds: false);
            var band = thereDay ? Hex("dbeeff") : Hex("1d2340");
            var bandInk = thereDay ? Hex("14233f") : White;
            c.Rect(-1, 110, W + 2, 60, band);
            c.Text(Heavy, name, 16, 124, 11, new Color(bandInk, 0.7f), maxWidth: 96);
            float width = c.Text(Black, otherTime, 16, 146, 22, bandInk);
            if (otherPeriod.Length > 0)
                c.Text(Heavy, otherPeriod, 16 + width + 3, 149, 10, new Color(bandInk, 0.7f));
            c.Text(Black, difference, 152, 136, 13, thereDay ? Hex("3a6fe0") : Hex("9fb4ff"), HorizontalAlignment.Right);
            return;
        }
        float half = W / 2;
        void Side(float x, bool day, string label, DateTime time, string clockText, string period, string date)
        {
            Color top = day ? DayTop : NightTop, bottom = day ? DayBottom : NightBottom;
            c.Vertical(top, bottom, x, -1, half + (x > 0 ? 1 : 0), H + 2);
            var labelInk = day ? Hex("3a5a80") : Hex("9fb4ff");
            var ink = day ? Hex("14233f") : White;
            c.Text(Black, label, x + 20, 28, 13, labelInk, maxWidth: half - 64, spacing: 0.06f);
            SkyIcon(x + half - 32, 28, day, top);
            float room = half - 40;
            float size = c.Fit(Black, clockText + (period.Length > 0 ? " " + period : ""), 50, room);
            float width = c.Text(Black, clockText, x + 20, 104, size, ink);
            if (period.Length > 0)
                c.Text(Heavy, period, x + 20 + width + 4, 104 + size * 0.22f, size * 0.36f, new Color(ink, 0.75f));
            c.Text(Heavy, date, x + 20, 140, 13, labelInk, maxWidth: room);
        }
        Side(0, hereDay, T("AQUÍ", "HERE"), now, HourMinute, Period, Trim(now.ToString("ddd d MMM", culture)));
        Side(half, thereDay, name, other, otherTime, otherPeriod, Trim(other.ToString("ddd d MMM", culture)) + " · " + difference);
    }

    /// <summary>Skewed bar segments, lit from the left.</summary>
    private void Segmented(float x, float y, float w, float h, int lit, Color on)
    {
        const int count = 8;
        float gap = 4, segment = (w - gap * (count - 1)) / count, lean = h * 0.36f;
        for (int index = 0; index < count; index++)
        {
            float left = x + index * (segment + gap);
            c.Poly(index < lit ? on : Hex("2a2d3a"), left + lean, y, left + segment + lean, y, left + segment, y + h, left, y + h);
        }
    }

    private void Hud()
    {
        c.Diagonal(Hex("1a1d2b"), Hex("0b0c14"));
        float dayLeft = 1 - DayFraction;
        float weekLeft = 1 - (((int)now.DayOfWeek + 6) % 7 + DayFraction) / 7;
        int Lit(float part) => Mathf.Clamp(Mathf.CeilToInt(part * 8), 0, 8);
        string day = T($"DÍA {now.DayOfYear}", $"DAY {now.DayOfYear}");
        var shadow = Hex("e8364f");
        if (!Wide)
        {
            c.Text(Black, day, 16, 22, 12, Hex("ffd84d"), spacing: 0.08f);
            c.Text(Black, Upper(DayShort), 152, 22, 12, new Color(1, 1, 1, 0.6f), HorizontalAlignment.Right, spacing: 0.08f);
            Time(Slanted, 16, 84, 56, White, maxWidth: 132, shadow: shadow, offset: new Vector2(3, 3), seconds: false);
            Segmented(16, 140, 136, 12, Lit(dayLeft), Hex("57e389"));
            return;
        }
        float x = 22 + c.Text(Black, day, 22, 27, 13, Hex("ffd84d"), spacing: 0.08f);
        c.Text(Black, " · " + ShortDate, x, 27, 13, new Color(1, 1, 1, 0.6f), maxWidth: W * 0.6f - x, spacing: 0.08f);
        float time = Time(Slanted, 22, 108, 74, White, maxWidth: W * 0.52f, shadow: shadow, offset: new Vector2(4, 4), seconds: false);
        float left = Mathf.Max(22 + time + 24, W * 0.56f), room = W - 22 - left;
        void Meter(float y, string label, float part, Color colour)
        {
            c.Text(Black, label, left, y, 11, White, spacing: 0.08f);
            c.Text(Black, $"{Mathf.RoundToInt(part * 100)} %", left + room, y, 11, colour, HorizontalAlignment.Right);
            Segmented(left, y + 9, room, 12, Lit(part), colour);
        }
        Meter(60, T("DÍA", "DAY"), dayLeft, Hex("57e389"));
        Meter(102, T("SEMANA", "WEEK"), weekLeft, Hex("4fb6ff"));
    }

    private void Pixel()
    {
        // The sky follows the time: blue by day, orange at dawn and dusk, starry at night.
        float hour = (float)now.TimeOfDay.TotalHours;
        bool night = hour < 6 || hour >= 20;
        bool golden = !night && (hour < 8 || hour >= 18);
        var sky = night ? Hex("1b2350") : golden ? Hex("ff9a5c") : Hex("6cc4ff");
        var hill = night ? Hex("24602c") : Hex("3fae4a");
        var ground = night ? Hex("184520") : Hex("2b7e35");
        var digits = night ? White : Hex("1b2440");
        c.Fill(sky);
        float units = Wide ? 188 : 84;
        float sx = W / units, sy = H / 84;
        void Block(float x, float y, float w, float h, Color colour) => c.Rect(x * sx, y * sy, w * sx + 0.3f, h * sy + 0.3f, colour);
        if (night)
        {
            for (int star = 0; star < (Wide ? 18 : 9); star++)
                Block(Mathf.Floor(Noise(star, 3) * (units - 2)), Mathf.Floor(Noise(star, 9) * 40), 1, 1, new Color(1, 1, 1, 0.5f + Noise(star, 5) * 0.5f));
        }
        else if (Wide)
        {
            Block(124, 12, 16, 4, White);
            Block(120, 16, 26, 4, White);
        }
        // The sun crosses from 6:00 to 20:00 along a low arc; the moon from 20:00 to 6:00.
        float part = night ? ((hour + 4) % 24) / 10 : (hour - 6) / 14;
        float bodyX = Mathf.Lerp(4, units - 18, part), bodyY = 26 - Mathf.Sin(part * Mathf.Pi) * 20;
        var body = night ? Hex("f4f1de") : Hex("ffe14d");
        Block(bodyX + 2, bodyY, 12, 12, body);
        Block(bodyX, bodyY + 2, 16, 8, body);
        if (night)
            Block(bodyX + 7, bodyY, 7, 9, sky);
        int[] hills = Wide
            ? [0, 68, 20, 62, 34, 58, 46, 64, 64, 68, 86, 62, 100, 56, 116, 62, 136, 66, 160, 62, 172, 68, 188, 68]
            : [0, 68, 12, 64, 20, 60, 30, 64, 40, 68, 54, 62, 64, 58, 76, 62, 84, 62];
        for (int index = 0; index + 2 < hills.Length; index += 2)
            Block(hills[index], hills[index + 1], hills[index + 2] - hills[index], 84 - hills[index + 1], hill);
        Block(0, 76, units, 8, ground);
        if (!Wide)
        {
            float cell = 8.2f, width = DotWidth("10") * cell;
            Dots(Hours, 84 - width / 2, 14, cell, digits, null, true);
            Dots(Minutes, 84 - width / 2, 14 + 8 * cell, cell, digits, null, true);
            return;
        }
        float big = Mathf.Min(10, (W - 48) / DotWidth("10:16"));
        Dots(HourMinute, 24, 26, big, digits, null, true);
        if (Period.Length > 0)
            c.Text(Mono, Upper(Period), 24 + DotWidth("10:16") * big + 10, 26 + 7 * big - 8, 14, digits);
        c.Text(Mono, ShortDate, 24, 152, 12, White, spacing: 0.1f);
    }

    private static float Noise(int index, int salt)
    {
        uint seed = unchecked((uint)(index * 8021 + salt * 52237));
        seed ^= seed >> 16;
        seed = unchecked(seed * 0x45d9f3bu);
        seed ^= seed >> 16;
        return (seed & 65535) / 65535f;
    }

    private static readonly (string Spanish, string English)[] Tips =
    [
        ("Consejo: pulsa F4 o mantén Start para editar el diseño", "Tip: press F4 or hold Start to edit the layout"),
        ("Consejo: Menú › Editar interfaz cambia la Cuadrícula", "Tip: Menu › Edit interface changes the Grid"),
        ("Consejo: los widgets de imagen también aceptan GIF", "Tip: picture widgets also take GIFs"),
        ("Consejo: las colecciones se comparten con el Librero y la XMB", "Tip: collections are shared with the Bookshelf and the XMB"),
        ("Consejo: Opciones del juego › Organizar cambia su icono", "Tip: Game options › Organise changes its icon"),
        ("Consejo: cada widget de reloj tiene varios estilos", "Tip: every clock widget has several styles")
    ];

    private void Spinner(float x, float y, float r, float width)
    {
        c.Outline(x, y, r, width, Hex("262626"));
        float turn = reduceMotion ? 0 : Motion * 1.1f % 1;
        c.Arc(x, y, r, turn, turn + 0.25f, width, White, 24);
    }

    private void Loading()
    {
        c.Fill(Colors.Black);
        int percent = Mathf.FloorToInt(DayFraction * 100);
        if (!Wide)
        {
            Spinner(29, 29, 9.5f, 3.2f);
            Time(Black, 16, 88, 48, White, maxWidth: 136);
            c.Rect(16, 130, 136, 4, Hex("262626"));
            c.Rect(16, 130, 136 * DayFraction, 4, White);
            c.Text(Heavy, Capital(DayName), 16, 146, 11, new Color(1, 1, 1, 0.7f), maxWidth: 96);
            c.Text(Heavy, $"{percent} %", 152, 146, 11, new Color(1, 1, 1, 0.7f), HorizontalAlignment.Right);
            return;
        }
        string loading = Spanish ? $"Cargando {DayName} {now.Day} de {MonthName}…" : $"Loading {Capital(DayName)}, {Capital(MonthName)} {now.Day}…";
        c.Text(Heavy, loading, 22, 30, 13, new Color(1, 1, 1, 0.75f), maxWidth: W - 44 - 40);
        Spinner(W - 34, 30, 9, 3);
        Time(Black, 22, 82, 64, White, maxWidth: W - 44);
        float bar = W - 44;
        c.Rect(22, 126, bar, 6, Hex("262626"));
        if (DayFraction > 0)
            c.Horizontal(Hex("7c5cff"), Hex("7c5cff").Lerp(Hex("4fd8f0"), 1), 22, 126, bar * DayFraction, 6);
        var tip = Tips[now.Hour % Tips.Length];
        c.Text(Heavy, Spanish ? tip.Spanish : tip.English, 22, 147, 12, new Color(1, 1, 1, 0.75f), maxWidth: bar - 50);
        c.Text(Heavy, $"{percent} %", W - 22, 147, 12, new Color(1, 1, 1, 0.75f), HorizontalAlignment.Right);
    }

    private void Scoreboard()
    {
        Color red = Hex("ff4848"), label = Hex("9aa0ab");
        c.Fill(Hex("15171c"));
        string period = Period.Length > 0 ? Upper(Period) : DayPartName;
        if (!Wide)
        {
            c.Text(Black, $"{period} · {Upper(DayShort)}", 84, 21, 11, label, HorizontalAlignment.Center, 140, 0.12f);
            foreach (var (x, text, name) in new[] { (14f, Hours, T("HORA", "HOUR")), (87f, Minutes, "MIN") })
            {
                c.Round(x, 34, 67, 120, 8, Colors.Black);
                c.Text(Condensed, text, x + 33.5f, 84, 54, red, HorizontalAlignment.Center, 60);
                c.Text(Black, name, x + 33.5f, 132, 10, label, HorizontalAlignment.Center);
            }
            return;
        }
        float panel = (W - 36 - 96 - 20) / 2;
        foreach (var (x, text, name) in new[] { (18f, Hours, T("HORA", "HOUR")), (W - 18 - panel, Minutes, "MIN") })
        {
            c.Round(x, 14, panel, 140, 10, Colors.Black);
            c.Text(Black, name, x + panel / 2, 36, 11, label, HorizontalAlignment.Center, spacing: 0.12f);
            c.Text(Condensed, text, x + panel / 2, 96, 76, red, HorizontalAlignment.Center, panel - 12);
        }
        float middle = W / 2;
        c.Text(Black, T("PERIODO", "PERIOD"), middle, 32, 11, label, HorizontalAlignment.Center, 96, 0.1f);
        c.Text(Condensed, period, middle, 84, 22, Hex("ffd84d"), HorizontalAlignment.Center, 92);
        Pill(Mono, "00:" + Seconds, middle, 134, 18, Hex("57e389"), Colors.Black, 10, 4, HorizontalAlignment.Center, radius: 6);
    }

    private void StickyNote()
    {
        Color[] papers = [Hex("ffe76a"), Hex("ffb8d2"), Hex("bdeeb0"), Hex("b5dcff")];
        float[] squareTilt = [-4, 3, -2.5f, 2], wideTilt = [-1.5f, 1.2f, -1, 1.6f];
        int paper = Math.Clamp(clock.NotePaper, 0, 3);
        var ink = Hex("2a2a2a");
        c.Fill(Hex("e9edf4"));
        float w = Wide ? Mathf.Min(320, W - 40) : 134, h = Wide ? 128 : 134;
        float x = (W - w) / 2, y = (H - h) / 2;
        c.Turn(Wide ? wideTilt[paper] : squareTilt[paper], W / 2, H / 2);
        c.Shadow(x + 2, y + 8, w - 4, h - 4, 2, 7, new Color(0, 0, 0, 0.16f));
        c.Rect(x, y, w, h, papers[paper]);
        // A light fold at the foot, as paper lifting from the wall.
        c.Vertical(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.06f), x, y + h * 0.7f, w, h * 0.3f);
        if (!Wide)
        {
            c.Poly(new Color(1, 1, 1, 0.65f), x + 42, y - 11, x + 92, y - 8, x + 91, y + 10, x + 41, y + 7);
            Time(Hand, x + w / 2, y + 58, 50, ink, HorizontalAlignment.Center, w - 16, seconds: false);
            c.Text(Hand, $"{DayName} {now.Day}", x + w / 2, y + 98, 22, ink, HorizontalAlignment.Center, w - 16);
            return;
        }
        c.Poly(new Color(1, 1, 1, 0.65f), x + w * 0.4f, y - 8, x + w * 0.4f + 60, y - 11, x + w * 0.4f + 61, y + 7, x + w * 0.4f + 1, y + 10);
        float time = Time(Hand, x + 24, y + 62, 68, ink, maxWidth: w * 0.56f, seconds: false);
        float right = x + 24 + time + 20, room = x + w - 20 - right;
        c.Text(Hand, DayName, right, y + 44, 26, ink, maxWidth: room);
        c.Text(Hand, Spanish ? $"{now.Day} de {MonthShort}." : $"{Capital(MonthShort)} {now.Day}", right, y + 72, 26, ink, maxWidth: room);
        float line = Mathf.Min(90, room);
        c.PolyLine(ink, 2, Enumerable.Range(0, 13).Select(index =>
        {
            float t = index / 12f;
            return new Vector2(right + 2 + t * line, y + 92 + Mathf.Sin(t * Mathf.Tau * 1.2f) * 2.4f);
        }).ToArray());
    }

    private void Sky()
    {
        float hour = (float)now.TimeOfDay.TotalHours;
        // Key colours of the sky through the day, from the top and the horizon.
        (float Hour, string Top, string Bottom)[] keys =
        [
            (0, "0e1638", "26306a"), (5.5f, "0e1638", "26306a"), (7, "5a7fd6", "ffc79a"), (9, "4aa3ff", "bfe3ff"),
            (16.5f, "4aa3ff", "bfe3ff"), (18.5f, "ff8a3d", "ffd27a"), (20, "0e1638", "26306a"), (24, "0e1638", "26306a")
        ];
        int at = 0;
        while (at < keys.Length - 2 && hour >= keys[at + 1].Hour)
            at++;
        float mix = Mathf.Clamp((hour - keys[at].Hour) / Mathf.Max(0.01f, keys[at + 1].Hour - keys[at].Hour), 0, 1);
        var top = Hex(keys[at].Top).Lerp(Hex(keys[at + 1].Top), mix);
        var bottom = Hex(keys[at].Bottom).Lerp(Hex(keys[at + 1].Bottom), mix);
        c.Vertical(top, bottom);
        bool night = hour < 6 || hour >= 20;
        if (night)
            for (int star = 0; star < (Wide ? 22 : 12); star++)
                c.Circle(6 + Noise(star, 4) * (W - 12), 6 + Noise(star, 8) * 110, 0.7f + Noise(star, 2), new Color(1, 1, 1, 0.4f + Noise(star, 6) * 0.5f));
        float cx = Wide ? W - 76 : 84, cy = Wide ? 168 : 150, r = Wide ? 90 : 70;
        for (int dash = 0; dash < 40; dash++)
        {
            float a = Mathf.Pi + dash / 40f * Mathf.Pi, b = Mathf.Pi + (dash + 0.45f) / 40f * Mathf.Pi;
            c.Line(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, cx + Mathf.Cos(b) * r, cy + Mathf.Sin(b) * r, 2, new Color(1, 1, 1, 0.55f));
        }
        float part = night ? ((hour + 4) % 24) / 10 : (hour - 6) / 14;
        float angle = Mathf.Pi + Mathf.Clamp(part, 0, 1) * Mathf.Pi;
        float bx = cx + Mathf.Cos(angle) * r, by = cy + Mathf.Sin(angle) * r, size = Wide ? 14 : 11;
        if (night)
        {
            c.Glow(bx, by, size * 2, size * 2, new Color(1, 1, 1, 0.2f));
            c.Circle(bx, by, size, Hex("f4f1de"));
            c.Circle(bx + size * 0.5f, by - size * 0.35f, size * 0.85f, top.Lerp(bottom, Mathf.Clamp(by / H, 0, 1)));
        }
        else
        {
            c.Circle(bx, by, size * 1.7f, new Color(Hex("fff6c2"), 0.3f));
            c.Circle(bx, by, size, Hex("fff6c2"));
        }
        var shadow = new Color(0, 0.24f, 0.55f, 0.3f);
        if (!Wide)
        {
            Time(Black, 16, 34, 44, White, maxWidth: 136, shadow: shadow, offset: new Vector2(0, 2), seconds: false);
            c.Text(Black, ShortDate, 16, 62, 12, White, maxWidth: 136, spacing: 0.08f);
            return;
        }
        var hills = new List<Vector2>();
        for (int index = 0; index <= 24; index++)
        {
            float t = index / 24f;
            hills.Add(new Vector2(t * W, 150 - Mathf.Sin(t * Mathf.Tau * 1.5f) * 6));
        }
        for (int index = 0; index < hills.Count - 1; index++)
            c.Poly(new Color(1, 1, 1, 0.35f), hills[index].X, hills[index].Y, hills[index + 1].X, hills[index + 1].Y,
                hills[index + 1].X, H + 1, hills[index].X, H + 1);
        Time(Black, 24, 58, 64, White, maxWidth: W * 0.6f, shadow: shadow, offset: new Vector2(0, 2), seconds: false);
        c.Text(Black, ShortDate, 24, 96, 14, White, maxWidth: W * 0.6f, spacing: 0.08f);
    }
}
