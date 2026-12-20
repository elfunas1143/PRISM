using Godot;
using ProjectLauncher.Core;

/// <summary>The thirteen play time styles of before, redesigned (2026-12-20).</summary>
internal sealed partial class GridPlayTimeFace
{
    private static readonly int[] Segments = [0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F];

    /// <summary>The hours, minutes and seconds the counters show as separate groups.</summary>
    private string[] Groups()
    {
        var parts = new List<string> { WholeHours.ToString("00") };
        if (options.Format >= PlayTimeFormat.Minutes)
            parts.Add(_time.Minutes.ToString("00"));
        if (options.Format == PlayTimeFormat.Seconds)
            parts.Add(_time.Seconds.ToString("00"));
        return [.. parts];
    }

    private void Mechanical()
    {
        var plate = options.Choice("material", 0, 3) switch { 1 => Hex("2b2f38"), 2 => Hex("6b4426"), 3 => Hex("5b5146"), _ => Main };
        c.Vertical(plate.Lightened(0.12f), plate.Darkened(0.25f));
        if (options.Enabled("screws"))
            Screws(Secondary);
        float left = 16;
        if (Wide && Picture(14, 30, 92, 108, 10, Hex("0b0d10")))
            left = 122;
        c.Text(Bold, Up(Heading), left, 24, 9, new Color(Ink, 0.75f), maxWidth: W - left - 18, spacing: 0.12f);
        string[] groups = Groups();
        var minute = Colour("minute", "ff9b44");
        var second = Colour("second", "ffc47d");
        int digits = groups.Sum(group => group.Length);
        float room = W - left - 16, gap = 6, cell = Mathf.Min(Wide ? 40 : 32, (room - gap * (groups.Length - 1)) / digits), h = cell * 1.45f;
        float x = left + (room - (cell * digits + gap * (groups.Length - 1))) / 2, top = Wide ? 50 : 58;
        c.Round(x - 6, top - 6, cell * digits + gap * (groups.Length - 1) + 12, h + 12, 8, Hex("0b0d10"));
        for (int group = 0; group < groups.Length; group++)
        {
            var ink = group == 0 ? Ink : group == 1 ? minute : second;
            foreach (char digit in groups[group])
            {
                c.Vertical(Hex("2c3038"), Hex("0d0f12"), x + 1, top, cell - 2, h);
                c.Vertical(new Color(1, 1, 1, 0.16f), new Color(1, 1, 1, 0), x + 1, top, cell - 2, h * 0.35f);
                c.Text(Mono, digit.ToString(), x + cell / 2, top + h / 2, cell * 0.95f, group == 0 ? Ink : ink, HorizontalAlignment.Center);
                if (options.Enabled("separators"))
                    c.Rect(x + cell - 1, top, 1.4f, h, Hex("000000", 0.6f));
                x += cell;
            }
            x += gap;
        }
        c.Rect(left, top + h / 2 - 0.6f, room, 1.2f, new Color(0, 0, 0, 0.35f));
        if (Game is not null)
            Name(left, 136, 12, Ink, room);
        else
            c.Text(Bold, Label, left, 136, 11, new Color(Ink, 0.85f), maxWidth: room);
        c.Text(Bold, Game is not null ? Label : T("horas · minutos", "hours · minutes"), left, 154, 9, new Color(Ink, 0.55f), maxWidth: room);
    }

    private void Led()
    {
        c.Fill(Secondary);
        c.Round(8, 8, W - 16, 152, 12, Main);
        var ink = Ink;
        string text = options.Choice("units", 0, 1) == 1 && options.Format >= PlayTimeFormat.Minutes ? string.Join(" ", Groups()) : Digits;
        float room = Wide ? W - 110 : W - 36;
        int digits = text.Count(char.IsDigit);
        int stops = text.Length - digits;
        float cell = Mathf.Min(Wide ? 40 : 32, room / (digits + stops * 0.4f));
        float x = 18 + (room - cell * (digits + stops * 0.4f)) / 2, top = Wide ? 44 : 50, h = cell * 1.7f;
        float thickness = 3 + Level("thickness") * 1.2f;
        bool unlit = options.Enabled("unlit");
        foreach (char ch in text)
        {
            if (!char.IsDigit(ch))
            {
                if (ch == ':')
                {
                    c.Circle(x + cell * 0.2f, top + h * 0.32f, thickness * 0.6f, ink);
                    c.Circle(x + cell * 0.2f, top + h * 0.68f, thickness * 0.6f, ink);
                }
                x += cell * 0.4f;
                continue;
            }
            Segment(x + 3, top, cell - 6, h, Segments[ch - '0'], ink, thickness, unlit);
            x += cell;
        }
        if (Level("glow") > 0)
            c.Glow(18 + room / 2, top + h / 2, room * 0.6f, h, new Color(ink, 0.08f * Level("glow")));
        c.Text(Bold, Up(Game ?? Heading), 18, 26, 9, new Color(ink, 0.7f), maxWidth: room, spacing: 0.12f);
        c.Text(Bold, Up(Label), 18, 146, 9, new Color(ink, 0.7f), maxWidth: room, spacing: 0.12f);
        if (!Wide)
            return;
        // Pilots for each period, the shown one lit.
        string[] names = [T("Hoy", "Today"), T("Semana", "Week"), T("Mes", "Month"), T("Año", "Year"), T("Total", "Total")];
        int lit = options.Period switch { PlayTimePeriod.Today => 0, PlayTimePeriod.Week => 1, PlayTimePeriod.Month => 2, PlayTimePeriod.Year => 3, _ => 4 };
        for (int index = 0; index < names.Length; index++)
        {
            float y = 36 + index * 24;
            c.Circle(W - 82, y, 4, index == lit ? ink : new Color(ink, 0.15f));
            if (index == lit)
                c.Glow(W - 82, y, 10, 10, new Color(ink, 0.4f));
            c.Text(Bold, names[index], W - 72, y, 10, index == lit ? ink : new Color(ink, 0.4f), maxWidth: 52);
        }
    }

    private void Segment(float x, float y, float w, float h, int mask, Color ink, float t, bool unlit)
    {
        float m = h / 2;
        (float X1, float Y1, float X2, float Y2)[] bars =
        [
            (x + t, y, x + w - t, y), (x + w, y + t, x + w, y + m - t), (x + w, y + m + t, x + w, y + h - t), (x + t, y + h, x + w - t, y + h),
            (x, y + m + t, x, y + h - t), (x, y + t, x, y + m - t), (x + t, y + m, x + w - t, y + m)
        ];
        for (int index = 0; index < 7; index++)
        {
            bool on = (mask & (1 << index)) != 0;
            if (!on && !unlit)
                continue;
            var bar = bars[index];
            c.Stroke(bar.X1, bar.Y1, bar.X2, bar.Y2, t, on ? ink : new Color(ink, 0.1f));
        }
    }

    private void Flip()
    {
        c.Fill(Secondary);
        string[] groups = Groups();
        float radius = 3 + Level("radius") * 3, gapSize = 3 + Level("gap") * 2;
        bool perDigit = Wide && options.Choice("group", 0, 1) == 0;
        var cards = perDigit ? groups.SelectMany(group => group.Select(ch => ch.ToString())).ToArray() : groups;
        float room = W - 28, cw = (room - gapSize * (cards.Length - 1) - (perDigit ? 8 * (groups.Length - 1) : 0)) / cards.Length;
        float ch = Mathf.Min(Wide ? 108 : 84, cw * (perDigit ? 1.5f : 1.1f)), top = Wide ? 26 : 36, x = 14;
        int index = 0;
        for (int group = 0; group < groups.Length; group++)
        {
            int count = perDigit ? groups[group].Length : 1;
            for (int part = 0; part < count; part++, index++)
            {
                c.Shadow(x, top, cw, ch, radius, 6, new Color(0, 0, 0, 0.12f * (1 + Level("shadow"))));
                c.Round(x, top, cw, ch / 2, radius, Main.Lightened(0.06f));
                c.Round(x, top + ch / 2, cw, ch / 2, radius, Main);
                c.Text(Black, cards[index], x + cw / 2, top + ch / 2, ch * (perDigit ? 0.72f : 0.55f), Ink, HorizontalAlignment.Center, cw - 6);
                c.Rect(x, top + ch / 2 - (0.5f + Level("seam") * 0.6f) / 2, cw, 0.5f + Level("seam") * 0.6f, Secondary.Darkened(0.4f));
                c.Rect(x - 1.5f, top + ch / 2 - 4, 3, 8, Secondary.Darkened(0.5f));
                c.Rect(x + cw - 1.5f, top + ch / 2 - 4, 3, 8, Secondary.Darkened(0.5f));
                x += cw + gapSize;
            }
            if (perDigit)
                x += 8;
        }
        string units = options.Format switch { PlayTimeFormat.Hours => "h", PlayTimeFormat.Seconds => "h · min · s", _ => "h · min" };
        c.Text(Bold, Game is not null ? Game : units, 14, top + ch + 18, 11, new Color(Ink, 0.85f), maxWidth: room);
        c.Text(Bold, Up(Label), 14, top + ch + 36, 9, new Color(Ink, 0.55f), maxWidth: room, spacing: 0.1f);
    }

    private void Ticket()
    {
        c.Fill(Secondary);
        float tilt = options.Choice("tilt", 1, 4) switch { 0 => -5, 1 => -2.5f, 3 => 2.5f, 4 => 5, _ => 0 };
        c.Turn(tilt, W / 2, 84);
        float x = 12, y = 22, w = W - 24, h = 124;
        c.Round(x, y, w, h, 6, Main);
        if (Variant > 0)
            for (int index = 0; index < 30 * Variant; index++)
                c.Circle(x + Noise(index, 2) * w, y + Noise(index, 9) * h, 0.8f + Noise(index, 4) * 1.6f, new Color(Ink, 0.08f));
        // Notches on both sides, and the edge the user chose.
        c.Circle(x, y + h / 2, 10, Secondary);
        c.Circle(x + w, y + h / 2, 10, Secondary);
        int edge = options.Choice("edge", 2, 2);
        if (edge > 0)
            for (float at = x + 8; at < x + w - 4; at += 8)
            {
                if (edge == 2)
                    c.Circle(at, y + 4, 1.4f, Secondary);
                else
                    c.Poly(Secondary, at - 4, y, at, y + 4, at + 4, y);
            }
        c.Rect(x + 12, y + 8, w - 24, 1.4f, new Color(Ink, 0.35f));
        c.Rect(x + 12, y + h - 9, w - 24, 1.4f, new Color(Ink, 0.35f));
        float left = x + 18, room = w - 36;
        if (Wide && Picture(x + w - 112, y + 16, 94, h - 32, 4))
            room -= 106;
        c.Text(Black, Up(T("Entrada · ", "Admit one · ") + (Game ?? Heading)), left, y + 22, 9, Ink, maxWidth: room, spacing: 0.12f);
        c.Text(Black, WholeHours + (options.Format == PlayTimeFormat.Hours ? " h" : $" h {_time.Minutes:00}"), left, y + 60, Wide ? 40 : 32, Ink, maxWidth: room);
        c.Text(Bold, Label, left, y + 88, 10, new Color(Ink, 0.75f), maxWidth: room);
        if (options.Enabled("barcode"))
            for (int index = 0; index < 26; index++)
                c.Rect(left + index * 3.4f, y + 98, Noise(index, 1) > 0.5f ? 2.2f : 1, 16, Ink);
        if (options.Enabled("stars", false))
            Stars(8, Ink, y + 10, y + h - 10);
        c.Straight();
    }

    private void Newspaper()
    {
        var paper = Main;
        c.Fill(paper);
        for (int index = 0; index < 40 * Level("grain"); index++)
            c.Circle(Noise(index, 3) * W, Noise(index, 8) * 168, 0.6f, new Color(Ink, 0.08f));
        var align = options.Choice("align", 1, 2) switch { 0 => HorizontalAlignment.Left, 2 => HorizontalAlignment.Right, _ => HorizontalAlignment.Center };
        float x = align switch { HorizontalAlignment.Left => 12, HorizontalAlignment.Right => W - 12, _ => W / 2 };
        if (options.Enabled("masthead"))
        {
            string masthead = options.Value("mastheadName", "The Gaming Times").Trim();
            c.Text(options.Choice("variant", 0, 2) == 1 ? Black : GridClockDesigns.SerifBold, masthead, W / 2, 20, 17, Ink, HorizontalAlignment.Center, W - 24);
        }
        c.Rect(10, 33, W - 20, 1.5f, Ink);
        string edition = DateTime.Now.ToString(Spanish ? "ddd d MMM" : "ddd d MMM", Spanish ? new System.Globalization.CultureInfo("es-ES") : System.Globalization.CultureInfo.InvariantCulture);
        c.Text(Bold, Up($"{edition} · {Label}"), W / 2, 42, 7.5f, new Color(Ink, 0.75f), HorizontalAlignment.Center, W - 24, 0.08f);
        if (options.Enabled("rules"))
            c.Rect(10, 49, W - 20, 0.8f, Ink);
        float room = W - 24, photoLeft = W;
        if (Wide && Art is not null)
        {
            photoLeft = W - 124;
            Picture(photoLeft, 58, 112, 82, 0);
            c.Text(GridClockDesigns.SerifItalic, Game ?? "", photoLeft, 152, 8, new Color(Ink, 0.75f), maxWidth: 112);
            room = photoLeft - 24;
            x = align switch { HorizontalAlignment.Left => 12, HorizontalAlignment.Right => photoLeft - 12, _ => 12 + room / 2 };
        }
        c.Text(Serif, Spoken, x, Wide ? 80 : 76, Wide ? 32 : 26, Ink, align, room);
        float change = _stats.Previous.Ticks > 0 ? (float)((_time - _stats.Previous).TotalMinutes / _stats.Previous.TotalMinutes * 100) : 0;
        string sentence = T(" jugadas", " played") + (Game is { } name ? T($" en {name}", $" in {name}") : "")
            + (_stats.Previous.Ticks > 0 ? T($", un {Math.Abs(change):0} % {(change >= 0 ? "más" : "menos")} que el periodo anterior",
                $", {Math.Abs(change):0}% {(change >= 0 ? "more" : "less")} than the previous period") : "");
        Paragraph(GridClockDesigns.Serif, sentence.TrimStart(), x, Wide ? 108 : 100, 10, Ink, room, align, 3);
        if (_stats.Top is { } top && Game is null)
            c.Text(GridClockDesigns.SerifItalic, T($"El récord: {top}, {Short(_stats.TopTime)}.", $"Top game: {top}, {Short(_stats.TopTime)}."),
                x, 156, 8.5f, new Color(Ink, 0.8f), align, room);
    }

    /// <summary>Words wrapped into lines of a given width; returns the lines used.</summary>
    private int Paragraph(Font font, string text, float x, float y, float size, Color ink, float width, HorizontalAlignment align, int lines)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = "";
        int used = 0;
        foreach (string word in words)
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (c.Measure(font, next, size) > width && line.Length > 0)
            {
                c.Text(font, used == lines - 1 ? line + "…" : line, x, y + used * size * 1.35f, size, ink, align, width);
                if (++used == lines)
                    return used;
                line = word;
            }
            else
                line = next;
        }
        if (line.Length > 0)
            c.Text(font, line, x, y + used++ * size * 1.35f, size, ink, align, width);
        return used;
    }

    private void GameBoy()
    {
        bool frame = options.Enabled("frame");
        c.Fill(frame ? Main : Secondary);
        float sx = frame ? 14 : 0, sy = frame ? 14 : 0, sw = frame ? (Wide ? W - 120 : W - 28) : W, sh = frame ? (Wide ? 140 : 108) : 168;
        if (frame)
        {
            c.Round(sx - 6, sy - 6, sw + 12, sh + 12, 8, Hex("4b4f5e"));
            c.Circle(sx + 2, sy + sh / 2, 2.2f, Hex("ff3b30"));
        }
        c.Rect(sx + 8, sy + 6, sw - 16, sh - 12, Secondary);
        var dark = Ink;
        float contrast = 0.25f + Level("contrast", 2) * 0.25f;
        var ink = Secondary.Lerp(dark, contrast);
        float left = sx + 16, room = sw - 32;
        if (Art is not null && Picture(left, sy + 14, Wide ? 70 : 34, Wide ? sh - 28 : 34, 0))
        {
            float shift = Wide ? 80 : 0;
            left += shift;
            room -= shift;
        }
        c.Text(Mono, Up(Game ?? T("Tiempo", "Time")), Wide ? left : left + (Art is not null ? 42 : 0), sy + 28, 10, ink, maxWidth: room - (Art is not null && !Wide ? 42 : 0));
        c.Text(Mono, WholeHours + "H" + (options.Format >= PlayTimeFormat.Minutes ? _time.Minutes.ToString("00") + (Wide ? "M" : "") : ""),
            left, sy + sh / 2 + 6, Wide ? 34 : 28, ink, maxWidth: room);
        c.Text(Mono, "▶ " + Up(Label), left, sy + sh - 22, 9, ink, maxWidth: room);
        if (!frame || !options.Enabled("buttons"))
            return;
        if (Wide)
        {
            c.Circle(W - 70, 100, 13, Hex("a2275c"));
            c.Circle(W - 38, 84, 13, Hex("a2275c"));
            c.Text(Black, "B", W - 70, 122, 8, Hex("3b3e4a"), HorizontalAlignment.Center);
            c.Text(Black, "A", W - 38, 106, 8, Hex("3b3e4a"), HorizontalAlignment.Center);
            c.Text(Bold, "PRISM", W - 54, 40, 11, Hex("3b3e4a"), HorizontalAlignment.Center);
            return;
        }
        c.Rect(22, 140, 22, 7, Hex("2d2f38"));
        c.Rect(29.5f, 132.5f, 7, 22, Hex("2d2f38"));
        c.Circle(W - 48, 146, 8, Hex("a2275c"));
        c.Circle(W - 26, 138, 8, Hex("a2275c"));
    }

    private void Crt()
    {
        var body = Main;
        c.Vertical(body.Lightened(0.08f), body.Darkened(0.2f));
        float sw = Wide ? W - 116 : W - 28, sh = Wide ? 140 : 124;
        float curve = 10 + Level("curve") * 8;
        c.Round(14, 14, sw, sh, curve, Hex("0a0a0a"));
        c.Round(20, 20, sw - 12, sh - 12, curve - 3, Secondary);
        bool colour = options.Enabled("colourScreen", false);
        if (Art is { } art)
            c.Cover(art, 20, 20, sw - 12, sh - 12, 0.5f, 0.4f, new Color(1, 1, 1, colour ? 0.45f : 0.3f));
        var ink = Ink;
        float cx = 14 + sw / 2;
        if (Level("aberration") > 0)
        {
            c.Text(Mono, Digits, cx - Level("aberration"), 20 + (sh - 12) / 2, Wide ? 44 : 34, new Color(1, 0.2f, 0.3f, 0.5f), HorizontalAlignment.Center, sw - 36);
            c.Text(Mono, Digits, cx + Level("aberration"), 20 + (sh - 12) / 2, Wide ? 44 : 34, new Color(0.2f, 0.6f, 1, 0.5f), HorizontalAlignment.Center, sw - 36);
        }
        c.Glow(cx, 20 + (sh - 12) / 2, sw * 0.45f, sh * 0.4f, new Color(ink, 0.12f * (1 + Level("glow"))));
        c.Text(Mono, Digits, cx, 20 + (sh - 12) / 2, Wide ? 44 : 34, ink, HorizontalAlignment.Center, sw - 36);
        c.Text(Mono, Up(Game ?? (Wide ? T("Canal 3 · ", "Channel 3 · ") + Label : Label)), cx, 36, 9, new Color(ink, 0.8f), HorizontalAlignment.Center, sw - 36);
        c.Text(Mono, Up(options.Format == PlayTimeFormat.Hours ? T("horas", "hours") : T("horas : minutos", "hours : minutes")), cx, sh - 6, 8, new Color(ink, 0.7f), HorizontalAlignment.Center, sw - 36);
        for (float y = 21; y < 14 + sh - 6; y += 4 - Level("scanlines"))
            c.Rect(20, y, sw - 12, 1, new Color(0, 0, 0, 0.12f + Level("scanlines") * 0.05f));
        c.Radial(cx, 14 + sh / 2, sw * 0.62f, sh * 0.62f, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.35f));
        if (!options.Enabled("buttons"))
            return;
        if (Wide)
        {
            c.Circle(W - 58, 46, 16, Hex("1b1b1b"));
            c.Line(W - 58, 46, W - 50, 36, 3, Hex("8d8d8d"));
            c.Circle(W - 58, 88, 12, Hex("1b1b1b"));
            for (int row = 0; row < 5; row++)
                c.Rect(W - 82, 112 + row * 7, 48, 3, Hex("1b1b1b", 0.6f));
            return;
        }
        c.Circle(W - 26, 156, 4, Hex("1b1b1b"));
        c.Circle(W - 40, 156, 4, Hex("1b1b1b"));
        c.Circle(24, 156, 2.5f, ink);
    }

    private void Synthwave()
    {
        var (sky, sun) = options.Choice("palette", 0, 3) switch
        {
            1 => (Hex("071a3d"), Hex("2fd6ff")),
            2 => (Hex("2a0a0a"), Hex("ff7a2f")),
            3 => (Main, Secondary),
            _ => (Hex("1d0b3d"), Hex("ff3fa4"))
        };
        c.Vertical(sky, sky.Lerp(sun, 0.55f), -1, -1, W + 2, 112);
        c.Rect(-1, 110, W + 2, 60, sky.Darkened(0.4f));
        if (options.Enabled("stars", true))
            Stars(24, Colors.White, 0, 70);
        float sunX = Wide ? W - 84 : W / 2;
        if (options.Enabled("sun"))
        {
            c.Circle(sunX, 92, Wide ? 40 : 34, sun);
            c.Glow(sunX, 92, 70, 60, new Color(sun, 0.25f));
            for (int stripe = 0; stripe < 5; stripe++)
                c.Rect(sunX - 44, 92 + stripe * 6, 88, 1.5f + stripe * 0.6f, sky.Lerp(sun, 0.55f));
        }
        if (options.Enabled("mountains"))
        {
            c.Poly(sky.Darkened(0.2f), -1, 112, W * 0.18f, 84, W * 0.36f, 112);
            c.Poly(sky.Darkened(0.1f), W * 0.6f, 112, W * 0.82f, 78, W + 1, 112);
            c.PolyLine(sun, 1.2f, new Vector2(-1, 112), new Vector2(W * 0.18f, 84), new Vector2(W * 0.36f, 112));
            c.PolyLine(sun, 1.2f, new Vector2(W * 0.6f, 112), new Vector2(W * 0.82f, 78), new Vector2(W + 1, 112));
        }
        if (options.Enabled("grid"))
        {
            for (int row = 0; row < 6; row++)
            {
                float line = 112 + row * row * 1.8f + row * 2;
                c.Rect(-1, line, W + 2, 1, new Color(sun, 0.7f));
            }
            for (int column = -8; column <= 8; column++)
                c.Line(W / 2 + column * 6, 112, W / 2 + column * W / 7, 170, 1, new Color(sun, 0.6f));
        }
        float left = Wide ? 16 : W / 2;
        var align = Wide ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        float room = Wide ? W - 170 : W - 24;
        if (Wide && Picture(16, 18, 70, 70, 6, sun))
        {
            left = 98;
            room = W - 196;
        }
        var outline = Colour("outline", "fb52b5");
        int type = options.Choice("type", 0, 2);
        string figure = options.Format == PlayTimeFormat.Hours ? $"{WholeHours} h" : Digits;
        float y = Wide ? 56 : 52, sizeText = Wide ? 40 : 34;
        c.Text(Black, figure, left, y + 2, sizeText, new Color(outline, 0.6f + Level("glow") * 0.1f), align, room);
        c.Text(Black, figure, left, y, sizeText, type == 2 ? sky : type == 1 ? Hex("dfe8ff") : Ink, align, room);
        c.Text(Bold, Up(Game ?? Label), left, Wide ? 90 : 18, 9, Ink, align, room, 0.14f);
        if (Wide && Game is not null)
            c.Text(Bold, Up(Label), left, 106, 8, new Color(Ink, 0.8f), align, room, 0.14f);
    }

    private void Steampunk()
    {
        var metal = options.Choice("material", 1, 4) switch
        {
            0 => Hex("b8693a"), 2 => Hex("9a6b3a"), 3 => Hex("6f7378"), 4 => Hex("7a4f2a"), _ => Main
        };
        c.Vertical(Secondary.Lightened(0.08f), Secondary.Darkened(0.2f));
        if (options.Enabled("pipes"))
        {
            c.Rect(-1, 20, W + 2, 8, metal.Darkened(0.2f));
            c.Rect(Wide ? W - 30 : W - 22, -1, 8, 170, metal.Darkened(0.25f));
        }
        float gx = Wide ? 70 : 84, gy = Wide ? 88 : 80, r = Wide ? 58 : 54;
        c.Circle(gx, gy, r + 6, metal.Darkened(0.3f));
        c.Circle(gx, gy, r, metal);
        c.Circle(gx, gy, r - 6, Hex("f4e7c6"));
        // A gauge that fills up to forty hours of the period.
        for (int tick = 0; tick <= 8; tick++)
        {
            float angle = Mathf.DegToRad(-225 + tick * 33.75f);
            c.Line(gx + Mathf.Cos(angle) * (r - 10), gy + Mathf.Sin(angle) * (r - 10), gx + Mathf.Cos(angle) * (r - 18), gy + Mathf.Sin(angle) * (r - 18), 2, Hex("3a2a1a"));
        }
        float share = Mathf.Clamp((float)_time.TotalHours / 40f, 0, 1);
        float needle = Mathf.DegToRad(-225 + 270 * share);
        c.Line(gx, gy, gx + Mathf.Cos(needle) * (r - 14), gy + Mathf.Sin(needle) * (r - 14), 2.5f, Hex("a3201c"));
        c.Circle(gx, gy, 5, metal.Darkened(0.3f));
        c.Text(Black, Short(_time), gx, gy + r * 0.45f, 11, Hex("3a2a1a"), HorizontalAlignment.Center, r);
        for (int gear = 0; gear < options.Choice("gears", 3, 6) && !Wide; gear++)
            c.Outline(14 + gear * 10, 154, 5, 2, new Color(metal, 0.7f));
        if (!Wide)
        {
            c.Text(Bold, Up(Game ?? Label), 84, 158, 8, Ink, HorizontalAlignment.Center, 120, 0.1f);
            return;
        }
        float px = 140, pw = W - 182;
        c.Round(px, 36, pw, 96, 8, metal);
        c.Round(px + 6, 42, pw - 12, 84, 6, metal.Darkened(0.35f));
        if (options.Enabled("rivets"))
            foreach (var (x, y) in new[] { (px + 6, 42f), (px + pw - 6, 42f), (px + 6, 126f), (px + pw - 6, 126f) })
                c.Circle(x, y, 3, metal.Lightened(0.25f));
        c.Text(Mono, Digits.PadLeft(options.Format == PlayTimeFormat.Hours ? 4 : 7, '0'), px + pw / 2, 78, 26, Ink, HorizontalAlignment.Center, pw - 24);
        c.Text(Bold, Up(Game ?? Label), px + pw / 2, 108, 9, new Color(Ink, 0.85f), HorizontalAlignment.Center, pw - 24, 0.1f);
        if (Art is not null)
            Picture(px + pw - 40, 140, 28, 22, 4, metal);
    }

    private void Phantom()
    {
        c.Fill(Secondary);
        c.Poly(Main, -1, -1, W * 0.62f, -1, W * 0.38f, 169, -1, 169);
        if (options.Enabled("paper"))
            for (int index = 0; index < 6; index++)
                c.Poly(new Color(1, 1, 1, 0.08f), Noise(index, 1) * W, Noise(index, 2) * 168, Noise(index, 3) * W, Noise(index, 4) * 168, Noise(index, 5) * W, Noise(index, 6) * 168);
        if (Wide && Art is { } art)
        {
            c.Poly(Hex("ffffff"), W - 140, 8, W - 8, 14, W - 14, 160, W - 150, 152);
            c.Cover(art, W - 136, 16, 116, 132, 0.5f, 0.4f);
        }
        // Each character cut out of a different scrap of paper.
        string text = options.Format == PlayTimeFormat.Hours ? $"{WholeHours}h" : $"{WholeHours}h{_time.Minutes:00}" + (Wide ? "m" : "");
        float x = 14, cell = Mathf.Min(Wide ? 34 : 28, (Wide && Art is not null ? W - 180 : W - 28) / text.Length), tilt = 4 + Level("tilt") * 3;
        for (int index = 0; index < text.Length; index++)
        {
            bool odd = index % 2 == 1;
            float angle = (Noise(index, 13) - 0.5f) * tilt * 2;
            c.Turn(angle, x + cell / 2, 70);
            c.Rect(x + 1, 70 - cell * 0.62f, cell - 2, cell * 1.24f, odd ? Hex("ffffff") : index % 3 == 0 ? Hex("111111") : Main.Darkened(0.2f));
            c.Text(index % 3 == 1 ? GridClockDesigns.SerifBold : Black, text[index].ToString(), x + cell / 2, 70, cell * 0.85f,
                odd ? Hex("111111") : Ink, HorizontalAlignment.Center);
            c.Straight();
            x += cell;
        }
        c.Poly(Hex("111111"), 10, 118, Wide ? 230 : 158, 112, Wide ? 226 : 154, 140, 14, 144);
        c.Text(Black, Up(T("Horas robadas", "Hours stolen")), 20, 124, 10, Ink, maxWidth: Wide ? 200 : 130, spacing: 0.1f);
        c.Text(Bold, Up(Game ?? Label), 20, 136, 8, Main.Lightened(0.3f), maxWidth: Wide ? 200 : 130, spacing: 0.1f);
        if (options.Enabled("stars", false))
            Stars(10, Ink);
    }

    private void DarkHour()
    {
        c.Fill(Main);
        float gradient = 0.15f + Level("gradient") * 0.12f;
        c.Vertical(new Color(Secondary, gradient), new Color(0, 0, 0, gradient), -1, -1, W + 2, 170);
        if (options.Enabled("rules"))
            for (int stripe = -4; stripe < W / 14; stripe++)
                c.Poly(new Color(Secondary, 0.12f), stripe * 28, 169, stripe * 28 + 14, 169, stripe * 28 + 60, -1, stripe * 28 + 46, -1);
        if (Art is { } art)
            c.Cover(art, 0, 0, W, 168, 0.5f, 0.4f, new Color(1, 1, 1, 0.18f + Level("opacity") * 0.12f));
        if (Variant == 1 && options.Enabled("moon"))
        {
            c.Circle(W - 34, 34, 22, Hex("c8f07a"));
            c.Glow(W - 34, 34, 50, 50, Hex("c8f07a", 0.3f));
        }
        if (Variant == 3 && options.Enabled("bubbles"))
            for (int index = 0; index < 8; index++)
                c.Outline(Noise(index, 4) * W, 40 + Noise(index, 8) * 120, 2 + Noise(index, 3) * 4, 1, new Color(Ink, 0.35f));
        if (Variant == 2)
            c.Rect(W - 36, 20, 16, 130, new Color(Secondary, 0.5f));
        float size = Wide ? 60 : 44;
        c.Text(Condensed, $"{WholeHours}", 14, 70, size, Ink, maxWidth: Wide ? 110 : 70);
        float hoursWidth = c.Measure(Condensed, $"{WholeHours}", size);
        c.Text(Condensed, "h", 16 + Mathf.Min(hoursWidth, Wide ? 110 : 70), 82, size * 0.4f, Ink);
        if (options.Format >= PlayTimeFormat.Minutes)
            c.Text(Condensed, $"{_time.Minutes:00} min", Wide ? 160 : 14, Wide ? 70 : 112, Wide ? 40 : 26, new Color(Ink, 0.9f), maxWidth: Wide ? W - 180 : W - 28);
        float tilt = -4 - Level("tilt") * 2;
        c.Turn(tilt, 80, 148);
        c.Rect(8, 138, Wide ? 210 : 150, 20, Ink);
        c.Text(Black, Up(Game ?? Label), 16, 148, 10, Main, maxWidth: Wide ? 196 : 136, spacing: 0.1f);
        c.Straight();
    }

    private void Fog()
    {
        var sky = Main;
        c.Vertical(sky.Lightened(0.2f), sky.Darkened(0.1f));
        if (Art is { } art)
            c.Cover(art, 0, 0, W, 168, 0.5f, 0.4f, new Color(1, 1, 1, 0.25f));
        // Grey buildings behind the drifting fog.
        float x = -4;
        for (int index = 0; x < W; index++)
        {
            float w = 22 + Noise(index, 3) * 30, h = 40 + Noise(index, 5) * 70;
            c.Rect(x, 168 - h, w, h, new Color(Secondary.Darkened(0.4f), 0.65f));
            for (int window = 0; window < 3; window++)
                if (Noise(index * 7 + window, 9) > 0.6f)
                    c.Rect(x + 5 + window * 7, 168 - h + 10, 3, 4, new Color(Hex("ffd98a"), Variant == 2 ? 0.6f : 0.2f));
            x += w + 3;
        }
        if (Variant == 1)
            c.Vertical(new Color(0.5f, 0.1f, 0.05f, 0), new Color(0.5f, 0.1f, 0.05f, 0.2f + Level("rust") * 0.1f));
        if (Variant == 2)
        {
            c.Fill(new Color(0, 0, 0, 0.55f));
            c.Glow(W / 2, 70, 60 + Level("beamSize") * 20, 50 + Level("beamSize") * 14, new Color(Hex("fff3d0"), 0.18f + Level("beam") * 0.08f));
        }
        float mist = Variant == 0 ? 0.2f + Level("mist") * 0.12f : 0.25f;
        c.Vertical(new Color(1, 1, 1, 0), new Color(0.9f, 0.9f, 0.9f, mist), -1, 90, W + 2, 80);
        if (Variant == 3)
        {
            c.Round(W / 2 - 26, 18, 52, 52, 4, Colour("square", "e3293d"));
            c.Glow(W / 2, 44, 50, 50, new Color(Colour("square", "e3293d"), 0.15f * (1 + Level("glow"))));
        }
        for (int index = 0; index < 30 * Level("grain"); index++)
            c.Circle(Noise(index, 21) * W, Noise(index, 22) * 168, 0.6f, new Color(1, 1, 1, 0.12f));
        string figure = options.Format == PlayTimeFormat.Hours ? $"{WholeHours}" : Digits;
        float y = Variant == 3 ? 100 : 76;
        c.Text(GridClockDesigns.Serif, figure, W / 2 + 1, y + 1, Wide ? 48 : 38, new Color(0, 0, 0, 0.35f), HorizontalAlignment.Center, W - 30);
        c.Text(GridClockDesigns.Serif, figure, W / 2, y, Wide ? 48 : 38, new Color(Ink, 1 - Level("wear") * 0.1f), HorizontalAlignment.Center, W - 30);
        c.Text(Bold, Up(Game ?? (Wide ? T("Horas en la niebla · ", "Hours in the fog · ") + Label : Label)), W / 2, y + 36, 9, new Color(Ink, 0.85f),
            HorizontalAlignment.Center, W - 30, 0.2f);
    }

    private void Jewel()
    {
        c.Diagonal(Colour("background", "301b56"), Main.Darkened(0.4f), Colour("background", "301b56").Lightened(0.08f));
        int crystals = options.Choice("crystals", 4, 9);
        for (int index = 0; index < crystals; index++)
        {
            float x = Noise(index, 31) * W, y = Noise(index, 32) * 168, s = 6 + Noise(index, 33) * 10;
            var colour = index % 2 == 0 ? Main : Secondary;
            c.Poly(new Color(colour, 0.7f), x, y - s, x + s * 0.6f, y, x, y + s, x - s * 0.6f, y);
        }
        if (options.Enabled("stars", true))
            Stars(14, Colors.White);
        if (Level("glow") > 0)
            c.Glow(W * 0.3f, 60, 80, 60, new Color(Secondary, 0.1f * Level("glow")));
        var chibi = GridClockCharacterArt.Texture(GridClockCharacterArt.Chibi);
        var pebble = GridClockCharacterArt.Texture(GridClockCharacterArt.Pebble(0, false));
        float left = 16, room = Wide ? W - 170 : W - 32;
        if (Art is not null && Picture(16, 16, Wide ? 52 : 36, Wide ? 52 : 36, 10, Secondary))
        {
            left = Wide ? 80 : 60;
            room -= Wide ? 64 : 44;
        }
        if (!Wide && Art is not null)
            c.Text(Rounded, Up(Game ?? Label), left, 34, 9, Ink, maxWidth: room, spacing: 0.1f);
        c.Text(Rounded, Short(_time), 16, Wide ? 86 : 82, Wide ? 34 : 30, Ink, maxWidth: Wide ? W - 170 : W - 32,
            shadow: new Color(Main.Darkened(0.5f), 0.6f), shadowOffset: new Vector2(0, 2));
        c.Text(Rounded, Up(Wide ? T("Jugadas · ", "Played · ") + Label : (Art is null ? Game ?? Label : Label)), 16, Wide ? 116 : 112, 9, new Color(Ink, 0.85f),
            maxWidth: Wide ? W - 170 : W - 32, spacing: 0.1f);
        if (Wide)
        {
            if (Game is not null && Art is null)
                c.Text(Rounded, Up(Game), 16, 40, 10, Ink, maxWidth: W - 170, spacing: 0.08f);
            if (chibi is not null)
                c.Picture(chibi, W - 160, 6, h: 168);
            c.Round(W - 154, 16, 74, 22, 11, Hex("ffffff"));
            c.Text(Rounded, T("¡Bien jugado!", "Well played!"), W - 117, 27, 9, Hex("5a2f9e"), HorizontalAlignment.Center, 66);
        }
        else if (pebble is not null)
            c.Picture(pebble, W - 62, 112, h: 52);
    }
}
