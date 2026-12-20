using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>The sixteen general analog styles, redesigned with their options (2026-12-20).</summary>
internal sealed partial class GridAnalogDesigns
{
    private static readonly string[] Metals = ["d9b25f", "c8d2dc", "c9875e", "e3a6a0"];

    private void Classic()
    {
        Color face = Colour("face", "ffffff"), ink = Colour("hand", "16191d"), second = Colour("second", "c62a3a");
        bool roman = clock.Choice("numbers", 0, 1) == 1;
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, face);
            if (clock.Toggle("rim"))
                c.Outline(cx, Y, r, 3, Colour("frame", "c9d0d8"));
            Ticks(cx, Y, r - 6, r - 3, 60, Hex("5b636e"), 1, 5);
            Ticks(cx, Y, r - 10, r - 3, 12, ink.Darkened(0.3f), 3.2f);
            Numbers(cx, Y, r - 21, roman ? Roman : Arabic, roman ? Serif : Black, roman ? 10 : r > 66 ? 13 : 12, ink.Lerp(Hex("1b1f24"), 0.5f));
            Shape(cx, Y, HourAngle, ink, Baton(r * 0.5f, 5.5f, 8));
            Shape(cx, Y, MinuteAngle, ink, Baton(r * 0.76f, 4, 8));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.84f, 16, 1.6f, second);
            c.Circle(cx, Y, 4.5f, SecondHand ? second : ink);
            c.Circle(cx, Y, 1.6f, White);
        }
        if (!Wide)
        {
            c.Fill(face.Lerp(Hex("eef1f4"), 0.85f));
            Dial(84, 74);
            return;
        }
        c.Fill(face);
        c.Rect(-1, -1, 174, 170, face.Lerp(Hex("eef1f4"), 0.85f));
        Dial(84, 72);
        if (!Date)
            return;
        c.Text(Black, Upper(DayName), 178, 48, 12, second, maxWidth: Room(), spacing: 0.12f);
        c.Text(Black, $"{now.Day} {MonthShort}", 178, 86, 44, Hex("1b1f24"), maxWidth: Room());
        c.Text(Bold, T($"Semana {WeekOfYear} del año", $"Week {WeekOfYear} of the year"), 178, 122, 14, Hex("5b636e"), maxWidth: Room());
    }

    private void Minimal()
    {
        Color face = Colour("face", "f4f1ea"), ink = Colour("hand", "1d1d1b");
        float weight = clock.Choice("weight", 1, 2);
        void Dial(float cx, float r, Color background, Color hands)
        {
            c.Circle(cx, Y, r, background);
            if (clock.Toggle("ticks"))
                Ticks(cx, Y, r - 9, r - 2, 4, Colour("marks", hands.ToHtml(false)), 2.4f);
            Shape(cx, Y, HourAngle, hands, Baton(r * 0.5f, 2.8f + weight * 1.2f));
            Shape(cx, Y, MinuteAngle, hands, Baton(r * 0.82f, 1.6f + weight * 0.8f));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.84f, 8, 0.9f, Hex("e25b3c"));
            c.Circle(cx, Y, 3.2f, Hex("e25b3c"));
        }
        if (!Wide)
        {
            c.Fill(face);
            Dial(84, 76, face, ink);
            return;
        }
        // The wide clock turns the colours round: the dial colour becomes the ink.
        c.Fill(ink);
        Dial(84, 66, ink, face);
        if (!Date)
            return;
        c.Text(Light, DayName, 178, 70, 34, face, maxWidth: Room());
        c.Text(GridClockDesigns.Regular, DayAndMonth, 178, 102, 15, new Color(face, 0.6f), maxWidth: Room());
        c.Round(178, 118, 22, 3, 1.5f, Hex("e25b3c"));
    }

    private void Retro()
    {
        Color cream = Colour("face", "f4e4bd"), plastic = Colour("frame", "8a6a3a"), ink = Hex("3a2a12");
        Font numerals = clock.Choice("font", 1, 2) switch { 0 => Rounded, 2 => Serif, _ => Condensed };
        bool patina = clock.Toggle("patina");
        void Dial(float cx, float r)
        {
            Disc(cx, Y, r, cream.Lightened(0.35f), cream.Darkened(patina ? 0.22f : 0.08f));
            c.Outline(cx, Y, r - 1, 2, plastic);
            Ticks(cx, Y, r - 7, r - 4, 60, Hex("6d5330"), 1, 5);
            Numbers(cx, Y, r - 18, Arabic, numerals, 13, Hex("4a3518"));
            c.Text(Condensed, T("AUTOMÁTICO", "AUTOMATIC"), cx, Y + r * 0.38f, 7, plastic, HorizontalAlignment.Center, spacing: 0.2f);
            Shape(cx, Y, HourAngle, ink, Leaf(r * 0.52f, 5));
            Shape(cx, Y, MinuteAngle, ink, Leaf(r * 0.78f, 4.2f));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.82f, 14, 1.2f, Hex("a33c1c"));
            c.Circle(cx, Y, 3.5f, ink);
        }
        if (!Wide)
        {
            c.Fill(Hex("2f2416"));
            Dial(84, 76);
            return;
        }
        c.Diagonal(Hex("3a2c18"), Hex("22190e"));
        Dial(84, 72);
        if (!Date)
            return;
        float x = 178;
        foreach (string part in new[] { Upper(DayShort), now.Day.ToString(culture), Upper(MonthShort) })
        {
            float width = c.Measure(Condensed, part, 22) + 16;
            c.Round(x, 56, width, 32, 4, Hex("f6e9c8"));
            c.Rect(x, 85, width, 3, new Color(0, 0, 0, 0.15f));
            c.Text(Condensed, part, x + 8, 72, 22, ink);
            x += width + 6;
        }
        c.Text(Condensed, Upper($"{DayPartName} · {HourMinute}"), 178, 108, 13, new Color(Hex("f0dfb8"), 0.75f), maxWidth: Room(), spacing: 0.2f);
    }

    private void Elegant()
    {
        var metal = new Color(Metals[clock.Choice("metal", 0, 3)]);
        bool reflections = clock.Toggle("reflections");
        void Dial(float cx, float r)
        {
            Disc(cx, Y, r, Hex("20304a"), Hex("0b1220"));
            c.Outline(cx, Y, r, 2.5f, metal);
            Ticks(cx, Y, r - 6, r - 4, 60, Hex("7d8aa3"), 0.8f, 5);
            for (int index = 0; index < 12; index++)
            {
                if (index == 3 && Date)
                    continue;
                float length = index % 3 == 0 ? 22 : 18;
                Shape(cx, Y, index * 30, metal, [new(-2, -r + 8), new(2, -r + 8), new(2, -r + length), new(-2, -r + length)]);
            }
            if (Date)
            {
                c.Round(cx + r * 0.52f, Y - 6, 18, 12, 1.5f, Hex("f4efe2"), metal, 1);
                c.Text(SerifBold, now.Day.ToString(culture), cx + r * 0.52f + 9, Y, 8.5f, Hex("0b1220"), HorizontalAlignment.Center);
            }
            Shape(cx, Y, HourAngle, metal, Dauphine(r * 0.5f, 4.5f));
            Shape(cx, Y, MinuteAngle, metal, Dauphine(r * 0.78f, 3.6f));
            if (reflections)
            {
                Shape(cx, Y, HourAngle, metal.Lightened(0.45f), [new(0, r * 0.06f), new(4.5f, 0), new(0, -r * 0.5f)]);
                Shape(cx, Y, MinuteAngle, metal.Lightened(0.45f), [new(0, r * 0.09f), new(3.6f, 0), new(0, -r * 0.78f)]);
            }
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.84f, 12, 1, Hex("f4efe2"));
            c.Circle(cx, Y, 3, metal);
        }
        if (!Wide)
        {
            c.Fill(Hex("0b1220"));
            Dial(84, 76);
            return;
        }
        c.Horizontal(Hex("0b1220"), Hex("16233a"), -1, -1, W + 2, 170);
        Dial(84, 72);
        c.Text(Serif, Capital(DayName), 178, 66, 30, Hex("f4efe2"), maxWidth: Room());
        c.Text(Serif, DayAndMonth, 178, 96, 16, metal, maxWidth: Room());
        c.Horizontal(metal, new Color(metal, 0), 178, 112, 150, 1);
    }

    private void Skeleton()
    {
        var finish = new Color(Metals[clock.Choice("metal", 0, 2)]);
        float turn = clock.Toggle("gears") ? Motion * 12 : 0;
        Color dark = Hex("141414"), steel = Hex("d8d8d8");
        void Gears(float cx)
        {
            Gear(cx - 20, 66, 30, 18, new Color(finish.Darkened(0.2f), 0.55f), 5 + turn, new Color(dark, 0.9f));
            Gear(cx + 24, 104, 22, 14, new Color(finish, 0.55f), -turn * 1.36f, new Color(dark, 0.9f));
            Gear(cx + 16, 52, 14, 10, new Color(finish.Darkened(0.35f), 0.55f), turn * 2.1f, new Color(dark, 0.9f));
            Gear(cx - 26, 116, 16, 11, new Color(finish, 0.55f), 8 - turn * 1.9f, new Color(dark, 0.9f));
        }
        void Dial(float cx, float r)
        {
            Gears(cx);
            c.Outline(cx, Y, r, 7, steel);
            c.Outline(cx, Y, r - 4, 1, Hex("111111"));
            Ticks(cx, Y, r - 3.5f, r + 2, 12, Hex("111111"), 2.4f);
            Color hand = Colour("hand", "e9e9e9");
            Shape(cx, Y, HourAngle, hand, [new(-3, 8), new(3, 8), new(1.5f, -r * 0.5f), new(-1.5f, -r * 0.5f)]);
            ShapeOutline(cx, Y, HourAngle, Hex("111111"), 0.8f, [new(-3, 8), new(3, 8), new(1.5f, -r * 0.5f), new(-1.5f, -r * 0.5f)]);
            Shape(cx, Y, MinuteAngle, hand, [new(-2.5f, 8), new(2.5f, 8), new(1, -r * 0.8f), new(-1, -r * 0.8f)]);
            ShapeOutline(cx, Y, MinuteAngle, Hex("111111"), 0.8f, [new(-2.5f, 8), new(2.5f, 8), new(1, -r * 0.8f), new(-1, -r * 0.8f)]);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 14, 1.2f, Hex("e0443a"));
            c.Circle(cx, Y, 4, steel);
            c.Circle(cx - 24, 58, 2, Hex("c2213a"));
            c.Circle(cx + 30, 98, 2, Hex("c2213a"));
        }
        c.Fill(dark);
        if (!Wide)
        {
            Dial(84, 72);
            return;
        }
        float stretch = W / 376;
        Gear(232 * stretch, 64, 32, 20, new Color(finish.Darkened(0.2f), 0.8f), 3 - turn, dark);
        Gear(292 * stretch, 112, 24, 16, new Color(finish, 0.8f), turn * 1.33f, dark);
        Gear(346 * stretch, 54, 18, 12, new Color(finish.Darkened(0.35f), 0.8f), -turn * 1.8f, dark);
        Gear(196 * stretch, 128, 14, 10, new Color(finish, 0.8f), turn * 2.3f, dark);
        Dial(84, 70);
        if (!Date)
            return;
        float width = Math.Max(c.Measure(Black, Upper($"{now.Day} {MonthShort}"), 22), c.Measure(Black, Upper(DayName), 11)) + 20;
        c.Round(W - 14 - width, 110, width, 46, 10, new Color(dark, 0.85f));
        c.Text(Black, Upper(DayName), W - 24, 122, 11, new Color(Hex("e9e9e9"), 0.7f), HorizontalAlignment.Right, spacing: 0.1f);
        c.Text(Black, Upper($"{now.Day} {MonthShort}"), W - 24, 142, 22, Hex("e9e9e9"), HorizontalAlignment.Right);
    }

    private void Neon()
    {
        var tube = Colour("neon", "51e9fc");
        var pink = Hex("ff4fd8");
        if (clock.Toggle("rgb", false))
        {
            float hue = Motion / 20 % 1;
            tube = Color.FromHsv(hue, 0.7f, 1);
            pink = Color.FromHsv((hue + 0.33f) % 1, 0.7f, 1);
        }
        float glow = 0.12f + clock.Choice("glow", 1, 2) * 0.08f;
        bool numbers = clock.Toggle("numbers", false);
        void Glowing(Action<Color, float> draw, Color colour)
        {
            draw(new Color(colour, glow), 5);
            draw(new Color(colour, glow * 1.6f), 2.5f);
            draw(colour, 0);
        }
        void Dial(float cx, float r)
        {
            Glowing((col, extra) => c.Outline(cx, Y, r, 2.5f + extra, col), tube);
            Glowing((col, extra) => Ticks(cx, Y, r - 12, r - 6, 12, col, 2.4f + extra), tube);
            if (numbers)
                Numbers(cx, Y, r - 20, Quarters, Bold, 11, tube);
            Glowing((col, extra) => Hand(cx, Y, HourAngle, r * 0.48f, 0, 4 + extra, col), pink);
            Glowing((col, extra) => Hand(cx, Y, MinuteAngle, r * 0.74f, 0, 3 + extra, col), tube);
            if (SecondHand)
                Glowing((col, extra) => Hand(cx, Y, SecondAngle, r * 0.8f, 10, 1.4f + extra, col), Hex("fff27a"));
            c.Circle(cx, Y, 3, White);
        }
        if (!Wide)
        {
            c.Fill(Hex("07060f"));
            c.Glow(84, 84, 110, 110, Hex("1a1035"));
            Dial(84, 66);
            return;
        }
        c.Fill(Hex("07060f"));
        c.Glow(94, 84, 190, 140, Hex("1a1035"));
        Dial(84, 62);
        if (!Date)
            return;
        string day = Upper($"{DayShort} {now.Day}");
        for (int pass = 2; pass >= 0; pass--)
            c.Text(Black, day, 178 + (pass == 0 ? 0 : 0), 76, 34, pass == 0 ? White : new Color(pink, 0.25f * pass), maxWidth: Room(), spacing: 0.04f);
        c.Text(Black, Upper(MonthName), 178, 108, 14, tube, maxWidth: Room(), spacing: 0.12f);
    }

    private static readonly string[][] PixelPalettes =
    [
        ["7fd0ff", "2b2b45", "fffbe8", "ff5d73", "9aa0c8"], ["a8d8ff", "3a2a6b", "f8f0ff", "e04a7a", "b29ad6"],
        ["1a1a2e", "e6e6e6", "2e2e4e", "ff3b30", "6c6c9c"], ["2a5a8a", "f4f4d8", "1c3c5c", "ffd23f", "7aa0c0"]
    ];

    private void Pixel()
    {
        int choice = clock.Choice("palette", 0, 4);
        string[] palette = choice < 4 ? PixelPalettes[choice]
            : [clock.Colour("face", "20204a"), clock.Colour("hand", "f8dec1"), clock.Colour("face", "20204a"), clock.Colour("accent", "ee6580"), clock.Colour("hand", "f8dec1")];
        Color sky = Hex(palette[0]), ink = Hex(palette[1]), dial = Hex(palette[2]), accent = Hex(palette[3]), soft = Hex(palette[4]);
        const float cell = 6;
        bool square = clock.Choice("shape", 0, 1) == 1;
        void Cell(float x, float y, Color colour) => c.Rect(Mathf.Floor(x / cell) * cell, Mathf.Floor(y / cell) * cell, cell, cell, colour);
        void Ring(float cx, float r, float thick, Color colour)
        {
            for (float y = 0; y < 168; y += cell)
                for (float x = cx - r - cell; x < cx + r + cell; x += cell)
                {
                    float d = square ? Math.Max(Math.Abs(x + cell / 2 - cx), Math.Abs(y + cell / 2 - Y)) : new Vector2(x + cell / 2 - cx, y + cell / 2 - Y).Length();
                    if (d <= r && d > r - thick)
                        c.Rect(x, y, cell, cell, colour);
                }
        }
        void PixelHand(float cx, float degrees, float length, Color colour)
        {
            for (float t = 0; t <= length; t += cell / 2)
            {
                var at = Pol(cx, Y, t, degrees);
                Cell(at.X, at.Y, colour);
            }
        }
        void Dial(float cx)
        {
            Ring(cx, 72, 7, ink);
            Ring(cx, 65, 60, dial);
            for (int index = 0; index < 12; index++)
            {
                var at = Pol(cx, Y, 56, index * 30);
                Cell(at.X, at.Y, index % 3 == 0 ? accent : soft);
            }
            PixelHand(cx, HourAngle, 30, ink);
            PixelHand(cx, MinuteAngle, 46, ink);
            if (SecondHand)
                PixelHand(cx, now.Second * 6, 50, accent);
        }
        c.Fill(sky);
        if (!Wide)
            Dial(84);
        else
        {
            c.Rect(180, 132, W - 180, 37, Hex("58b84a"));
            c.Rect(180, 126, 60, 6, Hex("58b84a"));
            c.Rect(W - 76, 120, 76, 12, Hex("58b84a"));
            c.Rect(W - 70, 36, 24, 6, White);
            c.Rect(W - 78, 42, 44, 6, White);
            Dial(84);
            if (Date)
            {
                c.Text(Mono, Upper($"{DayShort} {now.Day}"), 184, 66, 20, ink, maxWidth: Room(184));
                c.Text(Mono, Upper(MonthName), 184, 92, 12, ink, maxWidth: Room(184), spacing: 0.1f);
            }
        }
        if (clock.Toggle("crt", false))
            for (float y = 0; y < 168; y += 3)
                c.Rect(-1, y, W + 2, 1, new Color(0, 0, 0, 0.12f));
    }

    private static readonly string[] Phosphors = ["80ff9b", "ffc26d", "85ccff", "e8f2ff"];

    private void Terminal()
    {
        var green = Hex(Phosphors[clock.Choice("phosphor", 0, 3)]);
        float flicker = clock.Toggle("flicker", false) ? 0.85f + 0.15f * Mathf.Sin(Motion * 23) * Mathf.Sin(Motion * 7) : 1;
        green = new Color(green, flicker);
        float glow = 0.08f + clock.Choice("glow", 1, 2) * 0.06f;
        void Dial(float cx, float r)
        {
            c.Outline(cx, Y, r + 2, 6, new Color(green, glow));
            c.Outline(cx, Y, r, 2, new Color(green, 0.9f));
            Ticks(cx, Y, r - 6, r - 1, 60, new Color(green, 0.55f), 0.8f, 5);
            Ticks(cx, Y, r - 10, r - 1, 12, green, 2);
            Numbers(cx, Y, r - 19, Quarters, Mono, 10, green);
            Hand(cx, Y, HourAngle, r * 0.5f, 0, 6.4f, new Color(green, glow));
            Hand(cx, Y, HourAngle, r * 0.5f, 0, 3.4f, green);
            Hand(cx, Y, MinuteAngle, r * 0.76f, 0, 2.2f, green);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.82f, 0, 1, new Color(green, 0.8f));
            c.Circle(cx, Y, 3, green);
        }
        c.Fill(Hex("061009"));
        c.Glow(Wide ? 110 : 84, 84, Wide ? 220 : 110, 120, Hex("0f2a16"));
        if (!Wide)
            Dial(84, 68);
        else
        {
            Dial(84, 64);
            float room = Room();
            string[] lines =
            [
                $"> {T("HORA", "TIME")}....{HourMinute}",
                $"> {T("FECHA", "DATE")}...{now:dd.MM.yy}",
                $"> {T("DÍA", "DAY")}.....{Upper(DayName)}"
            ];
            for (int index = 0; index < lines.Length; index++)
                c.Text(Mono, lines[index], 178, 48 + index * 22, 13, green, maxWidth: room);
            for (int index = 0; index < 10; index++)
                c.Rect(178 + index * 15, 112, 12, 8, index < Mathf.RoundToInt(DayFraction * 10) ? green : new Color(green, 0.2f));
        }
        if (clock.Toggle("scan"))
            for (float y = 0; y < 168; y += 3)
                c.Rect(-1, y, W + 2, 1, new Color(0, 0, 0, 0.28f));
    }

    private void Astronomical()
    {
        bool twinkle = clock.Toggle("stars"), constellations = clock.Toggle("constellations"), moon = clock.Toggle("moon");
        Color gold = Hex("c8b27a"), cream = Hex("e8d9a8");
        var sky = clock.Toggle("daycolour", false) && now.Hour is >= 7 and < 19 ? Hex("2f5aa8") : Hex("0a1030");
        void Moon(float x, float y, float r)
        {
            c.Circle(x, y, r, Hex("f3e9c6"));
            float phase = (float)(GridClockSun.MoonAge(now) / 29.530588853);
            // The shadow leaves to the left while it waxes and comes back from the right while it wanes.
            float offset = phase < 0.5f ? -4 * r * phase : 4 * r * (1 - phase);
            if (Mathf.Abs(offset) < r * 2)
                c.Circle(x + offset, y, r * 1.02f, new Color(Hex("14204a"), 0.85f));
        }
        void Dial(float cx, float r)
        {
            c.Radial(cx, Y, r, r, Hex("1f2f6e"), Hex("0a1030"));
            c.Outline(cx, Y, r, 2, gold);
            c.Outline(cx, Y, r - 13, 0.6f, new Color(gold, 0.6f));
            if (constellations)
            {
                Vector2[] stars = [new(-30, 62), new(-14, 54), new(2, 60), new(18, 50), new(-4, 74)];
                var line = new Color(Hex("9fb6ff"), 0.7f);
                c.Line(cx - 30, 62, cx - 14, 54, 0.7f, line);
                c.Line(cx - 14, 54, cx + 2, 60, 0.7f, line);
                c.Line(cx + 2, 60, cx + 18, 50, 0.7f, line);
                c.Line(cx + 2, 60, cx - 4, 74, 0.7f, line);
                foreach (var star in stars)
                    c.Circle(cx + star.X, star.Y, 1.4f, White);
            }
            if (moon)
                Moon(cx, Y + r * 0.42f, 9);
            Numbers(cx, Y, r - 6.5f, Roman, Serif, 7, cream);
            Shape(cx, Y, HourAngle, cream, Leaf(r * 0.48f, 4));
            Shape(cx, Y, MinuteAngle, cream, Leaf(r * 0.74f, 3.2f));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 10, 0.9f, Hex("ffcf6b"));
            Star(cx, Y, 4.5f, Hex("ffcf6b"));
        }
        if (!Wide)
        {
            c.Fill(sky);
            Stars(168, 20, 1, twinkle);
            Dial(84, 76);
            return;
        }
        c.Horizontal(sky, sky.Lerp(Hex("16245a"), 0.8f), -1, -1, W + 2, 170);
        Stars(W, 40, 3, twinkle);
        Dial(84, 72);
        int phaseIndex = GridClockSun.MoonPhase(now);
        string[] phases = Spanish
            ? ["Luna nueva", "Creciente", "Cuarto creciente", "Gibosa creciente", "Luna llena", "Gibosa menguante", "Cuarto menguante", "Menguante"]
            : ["New moon", "Waxing crescent", "First quarter", "Waxing gibbous", "Full moon", "Waning gibbous", "Last quarter", "Waning crescent"];
        float lit = (float)(1 - Math.Cos(GridClockSun.MoonAge(now) / 29.530588853 * Math.Tau)) / 2;
        c.Text(Black, Upper($"{phases[phaseIndex]} · {Mathf.RoundToInt(lit * 100)} %"), 178, 54, 11, Hex("9fb6ff"), maxWidth: Room(), spacing: 0.08f);
        if (Date)
            c.Text(Serif, $"{Capital(DayName)} {now.Day}", 178, 82, 26, cream, maxWidth: Room());
        var (rise, set) = GridClockSun.Today(now);
        float x = 178 + c.Text(Black, "☀ " + SunText(rise), 178, 112, 13, cream);
        c.Text(Black, "☾ " + SunText(set), x + 14, 112, 13, new Color(cream, 0.7f));
    }

    private void Star(float x, float y, float r, Color colour)
    {
        var flat = new float[20];
        for (int index = 0; index < 10; index++)
        {
            var at = Pol(x, y, index % 2 == 0 ? r : r * 0.45f, index * 36);
            flat[index * 2] = at.X;
            flat[index * 2 + 1] = at.Y;
        }
        c.Poly(colour, flat);
    }

    private static readonly string[] SteamMetals = ["b87333", "a97142", "c99a4a", "6b6e72"];

    private void Steampunk()
    {
        var brass = Hex(SteamMetals[clock.Choice("metal", 2, 3)]);
        int age = clock.Choice("age", 1, 2);
        float turn = clock.Toggle("gears") ? Motion * 10 : 0;
        Color iron = Hex("2a1a0c");
        Color paper = Hex("f3e3bb").Darkened(age * 0.06f);
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, brass);
            for (int index = 0; index < 12; index++)
            {
                var at = Pol(cx, Y, r - 4, index * 30 + 15);
                c.Circle(at.X, at.Y, 1.6f, brass.Darkened(0.45f));
            }
            Disc(cx, Y, r - 9, paper, paper.Darkened(0.18f));
            Ticks(cx, Y, r - 14, r - 10, 60, Hex("5a3d18"), 0.8f, 5);
            Numbers(cx, Y, r - 22, Roman, SerifBold, 9, Hex("3a2610"));
            Gear(cx + 15, 100, 13, 12, brass.Darkened(0.15f), 8 + turn, iron, 0.84f, 0.3f);
            Gear(cx - 6, 112, 8, 9, brass.Darkened(0.3f), -turn * 1.6f, iron, 0.84f, 0.3f);
            Shape(cx, Y, HourAngle, iron, Spade(r));
            Shape(cx, Y, MinuteAngle, iron, [new(-1.6f, 6), new(-1.6f, -r * 0.62f), new(0, -r * 0.76f), new(1.6f, -r * 0.62f), new(1.6f, 6)]);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.7f, 10, 1, Hex("8a2a14"));
            c.Circle(cx, Y, 3.5f, brass);
        }
        c.Diagonal(Hex("3a2614"), Hex("1c1209"));
        if (!Wide)
        {
            Dial(84, 76);
            Steam(84);
            return;
        }
        float right = W - 58;
        Gear(214, 46, 30, 18, brass.Darkened(0.3f), 4 - turn, iron, 0.84f, 0.3f);
        Gear(262, 86, 20, 14, brass.Darkened(0.15f), turn * 1.5f, iron, 0.84f, 0.3f);
        c.Line(180, 150, W + 2, 150, 10, brass.Darkened(0.4f));
        c.Line(180, 150, W + 2, 150, 3, brass);
        Dial(84, 72);
        // A pressure gauge for the seconds.
        c.Circle(right, 66, 42.5f, brass);
        c.Circle(right, 66, 40, Hex("efe0b8"));
        for (int index = 0; index <= 8; index++)
        {
            var a = Pol(right, 70, 26, -120 + index * 30);
            var b = Pol(right, 70, 32, -120 + index * 30);
            c.Line(a.X, a.Y, b.X, b.Y, 1.4f, Hex("3a2610"));
        }
        ArcDegrees(right, 70, 34, 60, 120, 3, new Color(Hex("8a2a14"), 0.8f));
        float needle = -120 + (now.Second + (Sweep ? now.Millisecond / 1000f : 0)) / 60f * 240;
        Shape(right, 70, needle, iron, [new(-1.4f, 4), new(0, -30), new(1.4f, 4)]);
        c.Circle(right, 70, 3, brass);
        c.Text(Serif, T("SEGUNDOS", "SECONDS"), right, 96, 8, Hex("3a2610"), HorizontalAlignment.Center);
        if (Date)
            c.Text(SerifBold, $"{Capital(DayName)} {DayAndMonth}", 186, 132, 15, Hex("f3e3bb"), maxWidth: W - 200);
        Steam(right);
    }

    private static Vector2[] Spade(float r) =>
    [
        new(-2, 6), new(-2, -r * 0.3f), new(-6, -r * 0.34f), new(-5, -r * 0.44f), new(0, -r * 0.5f),
        new(5, -r * 0.44f), new(6, -r * 0.34f), new(2, -r * 0.3f), new(2, 6)
    ];

    private void Steam(float x)
    {
        if (!clock.Toggle("steam", false))
            return;
        for (int index = 0; index < 4; index++)
        {
            float rise = (Motion * 14 + index * 30) % 120;
            c.Glow(x + Mathf.Sin(rise / 18 + index) * 10, 160 - rise, 10 + rise * 0.12f, 10 + rise * 0.12f, new Color(1, 1, 1, 0.22f * (1 - rise / 120)));
        }
    }

    private void Holographic()
    {
        Color cyan = Colour("main", "61f2ff"), pink = Colour("accent", "ff6bd6");
        float spin = clock.Toggle("animation") ? Motion * 6 : 0;
        float alpha = 1 - clock.Choice("opacity", 2, 5) * 0.12f;
        void Dial(float cx, float r)
        {
            c.Outline(cx, Y, r, 1, new Color(cyan, 0.5f));
            for (int index = 0; index < 48; index++)
            {
                float from = spin + index * 7.5f;
                ArcDegrees(cx, Y, r - 6, from, from + 2.5f, 3, new Color(cyan, 0.8f));
            }
            ArcDegrees(cx, Y, r - 14, 0, MinuteAngle, 3, new Color(pink, 0.85f));
            c.Circle(cx, Y, r - 22, new Color(cyan, 0.06f));
            Ticks(cx, Y, r - 26, r - 20, 12, cyan, 1.6f);
            Hand(cx, Y, HourAngle, r * 0.42f, 0, 3, cyan);
            Hand(cx, Y, MinuteAngle, r * 0.66f, 0, 2, White);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.78f, 0, 1, pink);
            c.Circle(cx, Y, 3, cyan);
            if (clock.Toggle("digital"))
                c.Text(Mono, now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), cx, Y + r * 0.42f, 9, new Color(cyan, 0.9f), HorizontalAlignment.Center);
        }
        c.Fill(new Color(Hex("0b1221"), alpha));
        c.Glow(84, 84, 120, 120, new Color(Hex("122046"), alpha * 0.8f));
        if (!Wide)
        {
            Dial(84, 74);
            return;
        }
        Dial(84, 72);
        float room = Room();
        c.Round(178, 40, room, 88, 8, new Color(cyan, 0.06f), new Color(cyan, 0.45f), 1);
        c.Text(Mono, T("FECHA", "DATE"), 190, 56, 10, new Color(cyan, 0.7f), spacing: 0.2f);
        c.Text(Mono, Upper($"{DayShort} {now:dd.MM}"), 190, 80, 20, White, maxWidth: room - 24);
        c.Round(190, 98, room - 24, 4, 2, new Color(cyan, 0.2f));
        c.Round(190, 98, (room - 24) * DayFraction, 4, 2, pink);
        c.Text(Mono, T($"DÍA {Mathf.RoundToInt(DayFraction * 100)} %", $"DAY {Mathf.RoundToInt(DayFraction * 100)} %"), 190, 114, 10, new Color(cyan, 0.7f));
    }

    private void Glassy()
    {
        var tint = Colour("face", "d8edff");
        bool reflections = clock.Toggle("reflections");
        void Blobs(float width)
        {
            c.Glow(width * 0.2f, 40, 70, 70, new Color(Hex("ff8ab3"), 0.55f));
            c.Glow(width * 0.75f, 130, 85, 85, new Color(Hex("7aa8ff"), 0.55f));
            c.Glow(width * 0.5f, 20, 50, 50, new Color(Hex("ffd36b"), 0.55f));
        }
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, new Color(tint, 0.28f));
            c.Outline(cx, Y, r, 1.5f, new Color(1, 1, 1, 0.7f));
            if (reflections)
                ArcDegrees(cx, Y, r - 5, 290, 340, 4, new Color(1, 1, 1, 0.45f));
            Ticks(cx, Y, r - 10, r - 4, 12, White, 2.4f);
            Shape(cx, Y, HourAngle, White, Baton(r * 0.48f, 5));
            Shape(cx, Y, MinuteAngle, White, Baton(r * 0.74f, 3.6f));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 10, 1.4f, Hex("ff4f87"));
            c.Circle(cx, Y, 4, White);
        }
        // The Grid shows through the frosted glass (see GridTile); the coloured blobs float in it.
        c.Fill(new Color(tint.Lerp(Hex("c9b6ff"), 0.5f), 0.25f));
        Blobs(W);
        if (!Wide)
        {
            Dial(84, 72);
            return;
        }
        Dial(84, 70);
        float room = Room();
        c.Round(178, 30, room, 108, 18, new Color(1, 1, 1, 0.3f), new Color(1, 1, 1, 0.7f), 1);
        var shade = new Color(0.24f, 0.16f, 0.47f, 0.35f);
        c.Text(Black, Upper(DayName), 194, 62, 13, White, maxWidth: room - 32, spacing: 0.1f, shadow: shade, shadowOffset: new Vector2(0, 1));
        c.Text(Black, $"{now.Day} {MonthShort}", 194, 96, 38, White, maxWidth: room - 32, shadow: shade, shadowOffset: new Vector2(0, 1));
    }

    private void DayNight()
    {
        bool sunMoon = clock.Toggle("sunmoon");
        int art = clock.Choice("art", 1, 2);
        var (rise, set) = GridClockSun.Today(now);
        void Dial(float cx, float r)
        {
            // A 24-hour dial with noon at the top: the day is the upper half and the night the lower one.
            float sun = ((float)now.TimeOfDay.TotalHours - 12) * 15;
            c.Circle(cx, Y, r, Hex("13204d"));
            var sky = new List<float>();
            for (int step = 0; step <= 24; step++)
            {
                var at = Pol(cx, Y, r, -90 + step * 7.5f);
                sky.Add(at.X);
                sky.Add(at.Y);
            }
            c.Poly(Hex(art switch { 0 => "a8d8ff", 2 => "3f9be8", _ => "7cc4ff" }), [.. sky]);
            c.Vertical(new Color(Hex("ffd7a8"), 0), new Color(Hex("ffd7a8"), 0.7f), cx - r * 0.86f, Y - r * 0.4f, r * 1.72f, r * 0.4f);
            for (int index = 0; index < 14; index++)
                c.Circle(cx - r * 0.8f + Random(index, 21) * r * 1.6f, 92 + Random(index, 22) * r * 0.62f, 0.6f + Random(index, 23),
                    new Color(1, 1, 1, 0.4f + Random(index, 24) * 0.6f));
            c.Line(cx - r, Y, cx + r, Y, 1, new Color(1, 1, 1, 0.6f));
            c.Outline(cx, Y, r, 2.5f, White);
            Ticks(cx, Y, r - 4, r, 24, White, 1.2f);
            string[] hours = ["12", "", "", "", "", "", "18", "", "", "", "", "", "0", "", "", "", "", "", "6", "", "", "", "", ""];
            Numbers(cx, Y, r - 13, hours, Black, 9, White);
            Hand(cx, Y, sun, r * 0.6f, 0, 2.4f, White);
            var at2 = Pol(cx, Y, r * 0.6f, sun);
            if (sunMoon)
            {
                bool day = Math.Abs(sun) < 90;
                c.Circle(at2.X, at2.Y, 8.5f, White);
                c.Circle(at2.X, at2.Y, 7, day ? Hex("ffd34d") : Hex("f3e9c6"));
                if (!day)
                    c.Circle(at2.X + 3, at2.Y - 2, 5.5f, Hex("13204d"));
            }
            Hand(cx, Y, MinuteAngle, r * 0.84f, 0, 1.6f, new Color(1, 1, 1, 0.9f));
            c.Circle(cx, Y, 3.5f, White);
        }
        if (!Wide)
        {
            c.Fill(Hex("13204d"));
            Dial(84, 76);
            return;
        }
        c.Vertical(Hex("8fd0ff"), Hex("d9f0ff"));
        c.Poly(Hex("7fc47a"), 172, 130, 270, 112, W, 122, W, 169, 172, 169);
        c.Poly(Hex("5aa85a"), 172, 142, 280, 128, W, 140, W, 169, 172, 169);
        Dial(84, 72);
        var ink = Hex("13204d");
        c.Text(Black, Upper(DayPartName), 178, 40, 12, ink, maxWidth: Room(), spacing: 0.12f);
        c.Text(Black, HourMinute, 178, 66, 30, ink, maxWidth: Room());
        c.Text(Black, $"☀ {SunText(rise)} → {SunText(set)}", 178, 92, 13, new Color(ink, 0.75f), maxWidth: Room());
    }

    private void Phantom()
    {
        var red = Colour("main", "e21a38");
        bool collage = clock.Toggle("collage"), mask = clock.Toggle("mask");
        float shake = clock.Toggle("animation") ? Mathf.Sin(Motion * 3) * 1.5f : 0;
        void Dial(float cx, float r)
        {
            var star = new float[28];
            for (int index = 0; index < 14; index++)
            {
                var at = Pol(cx, Y, r - (index % 2 == 1 ? 6 : 0) - Random(index, 4) * 6, index * 360f / 14 + shake);
                star[index * 2] = at.X;
                star[index * 2 + 1] = at.Y;
            }
            c.Poly(White, star);
            var inner = new float[24];
            for (int index = 0; index < 12; index++)
            {
                var at = Pol(cx, Y, r - 14 - Random(index, 7) * 5, index * 30 + 8);
                inner[index * 2] = at.X;
                inner[index * 2 + 1] = at.Y;
            }
            c.Poly(Hex("111111"), inner);
            if (collage)
            {
                (string Text, float Angle, Color Fill, Color Ink)[] cuts =
                    [("12", 0, White, Hex("111111")), ("3", 90, red, White), ("6", 180, White, Hex("111111")), ("9", 270, Hex("ffe14a"), Hex("111111"))];
                for (int index = 0; index < cuts.Length; index++)
                {
                    var at = Pol(cx, Y, r - 24, cuts[index].Angle);
                    c.Turn(index % 2 == 1 ? -8 : 6, at.X, at.Y);
                    c.Rect(at.X - 8, at.Y - 9, 16, 18, cuts[index].Fill);
                    c.Text(Condensed, cuts[index].Text, at.X, at.Y, 14, cuts[index].Ink, HorizontalAlignment.Center);
                    c.Straight();
                }
            }
            else
                Ticks(cx, Y, r - 26, r - 18, 12, White, 2);
            Vector2[] hour = [new(-5, 8), new(-3, -r * 0.42f), new(0, -r * 0.52f), new(3, -r * 0.42f), new(5, 8)];
            Shape(cx, Y, HourAngle, red, hour);
            ShapeOutline(cx, Y, HourAngle, White, 1.4f, hour);
            Vector2[] minute = [new(-3.5f, 8), new(-2, -r * 0.7f), new(0, -r * 0.8f), new(2, -r * 0.7f), new(3.5f, 8)];
            Shape(cx, Y, MinuteAngle, White, minute);
            ShapeOutline(cx, Y, MinuteAngle, Hex("111111"), 1, minute);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 10, 1.2f, red);
            if (mask)
            {
                c.Poly(Hex("111111"), cx - 11, Y - 3, cx - 4, Y - 5, cx, Y - 2, cx + 4, Y - 5, cx + 11, Y - 3, cx + 8, Y + 4, cx + 2, Y + 3, cx, Y + 1, cx - 2, Y + 3, cx - 8, Y + 4);
                c.Circle(cx - 5, Y - 0.5f, 1.4f, White);
                c.Circle(cx + 5, Y - 0.5f, 1.4f, White);
            }
            else
                c.Circle(cx, Y, 4, red);
        }
        c.Fill(red);
        if (!Wide)
        {
            c.Poly(Hex("111111"), -1, -1, 169, -1, 169, 36, -1, 70);
            Dial(84, 72);
            return;
        }
        c.Poly(Hex("111111"), -1, -1, 210, -1, 150, 169, -1, 169);
        c.Poly(new Color(Hex("111111"), 0.25f), 230, -1, W + 1, -1, W + 1, 40, 200, 169, 180, 169);
        Dial(84, 70);
        c.Turn(-4, 196, 34);
        Pill(Condensed, T("TARJETA DE AVISO", "CALLING CARD"), 196, 34, 13, Hex("111111"), White, 10, 3, radius: 0, spacing: 0.06f);
        float x = 196;
        string letters = Upper(DayShort) + " " + now.Day.ToString(culture);
        for (int index = 0; index < letters.Length; index++)
        {
            if (letters[index] == ' ')
            {
                x += 6;
                continue;
            }
            string letter = letters[index].ToString();
            float width = c.Measure(Condensed, letter, 28) + 10;
            bool dark = index % 2 == 1;
            c.Turn(dark ? 1 : -8, x + width / 2, 74);
            c.Rect(x, 56, width, 36, dark ? Hex("111111") : White);
            c.Text(Condensed, letter, x + 5, 74, 28, dark ? White : Hex("111111"));
            c.Straight();
            c.Turn(-4, 196, 34);
            x += width + 3;
        }
        c.Text(Black, Upper(MonthName), 196, 112, 13, White, spacing: 0.12f);
        c.Straight();
    }

    private static readonly string[][] ConsoleColours =
    [
        ["1a2238", "070a12", "2b3550", "0d111c"], ["101a4a", "05081c", "24306a", "0a1030"], ["202020", "050505", "3a3a3a", "121212"],
        ["0d1f3a", "040a16", "1f3a66", "081424"], ["f2f4f8", "c9d0dc", "ffffff", "e1e6ef"]
    ];

    private void PlayStation()
    {
        int design = clock.Choice("design", 0, 4);
        string[] tones = ConsoleColours[design];
        bool light = design == 4;
        bool coloured = clock.Toggle("colour");
        Color hand = light ? Hex("1b2440") : Hex("e9eefc"), blue = Hex("5aa8ff");
        float wave = clock.Toggle("animation") ? Motion : 0;
        void Symbols(float cx, float r)
        {
            Color Tint(string colour) => coloured ? Hex(colour) : hand.Lerp(Hex("8fa0c8"), 0.4f);
            var top = Pol(cx, Y, r - 14, 0);
            c.PolyLine(Tint("3ddc97"), 2.4f, new(top.X, top.Y - 6), new(top.X + 6, top.Y + 4.5f), new(top.X - 6, top.Y + 4.5f), new(top.X, top.Y - 6));
            var right = Pol(cx, Y, r - 14, 90);
            c.Outline(right.X, right.Y, 6, 2.4f, Tint("ff5a6e"));
            var bottom = Pol(cx, Y, r - 14, 180);
            c.Stroke(bottom.X - 5, bottom.Y - 5, bottom.X + 5, bottom.Y + 5, 2.4f, Tint("5aa8ff"));
            c.Stroke(bottom.X + 5, bottom.Y - 5, bottom.X - 5, bottom.Y + 5, 2.4f, Tint("5aa8ff"));
            var left = Pol(cx, Y, r - 14, 270);
            c.PolyLine(Tint("e78cff"), 2.4f, new(left.X - 5.5f, left.Y - 5.5f), new(left.X + 5.5f, left.Y - 5.5f), new(left.X + 5.5f, left.Y + 5.5f),
                new(left.X - 5.5f, left.Y + 5.5f), new(left.X - 5.5f, left.Y - 5.5f));
        }
        void Dial(float cx, float r)
        {
            c.Radial(cx, Y, r, r, Hex(tones[2]), Hex(tones[3]));
            c.Outline(cx, Y, r, 2, light ? Hex("c9d0dc") : Hex("3a4462"));
            Ticks(cx, Y, r - 6, r - 3, 12, Hex("8fa0c8"), 1.4f, 3);
            Symbols(cx, r);
            Shape(cx, Y, HourAngle, hand, Baton(r * 0.46f, 5, 6));
            Shape(cx, Y, MinuteAngle, hand, Baton(r * 0.72f, 3.6f, 6));
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.8f, 10, 1.3f, blue);
            c.Circle(cx, Y, 3.6f, blue);
        }
        c.Diagonal(Hex(tones[0]), Hex(tones[1]));
        if (!Wide)
        {
            Dial(84, 74);
            return;
        }
        var path = new List<Vector2>();
        var second = new List<Vector2>();
        for (float x = 172; x <= W; x += 6)
        {
            path.Add(new(x, 116 + 10 * Mathf.Sin((x - 172) / 40 + wave * 0.6f)));
            second.Add(new(x, 130 + 8 * Mathf.Sin((x - 172) / 34 + wave * 0.45f + 1)));
        }
        c.PolyLine(new Color(blue, 0.5f), 1.5f, [.. path]);
        c.PolyLine(new Color(Hex("e78cff"), 0.4f), 1.2f, [.. second]);
        Dial(84, 70);
        if (Date)
            c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), 178, 44, 12, Hex("8fa0c8"), maxWidth: Room(), spacing: 0.1f);
        c.Outline(189, 72, 10, 2, blue);
        c.Stroke(185, 68, 193, 76, 2, blue);
        c.Stroke(193, 68, 185, 76, 2, blue);
        c.Text(Black, T("Continuar", "Continue"), 206, 72, 15, hand, maxWidth: Room(206));
    }

    private static readonly string[][] GameBoyScreens =
    [
        ["0f380f", "306230", "8bac0f", "9bbc0f"], ["1e2a1e", "4b5a3c", "9aa58a", "c4cfa1"], ["0c2a35", "1f5f6c", "4fb5a3", "8fe6d2"],
        ["2b1b54", "5f4b9a", "e0a0c8", "f8e8f0"], ["202a44", "4a5a8a", "9fb0d8", "dfe8ff"]
    ];
    private static readonly string[] GameBoyFrames = ["c4c0b8", "b8b8b8", "d4c68a", "7a3fa0", "5a4fb0"];
    internal static string GameBoyFrame(int design) => GameBoyFrames[Math.Clamp(design, 0, GameBoyFrames.Length - 1)];

    private void GameBoy()
    {
        int design = clock.Choice("design", 0, 4);
        string[] screen = GameBoyScreens[design];
        int contrast = clock.Choice("contrast", 2, 4);
        Color darkest = Hex(screen[0]).Lerp(Hex(screen[3]), (2 - contrast) * 0.12f), dark = Hex(screen[1]), back = Hex(screen[3]);
        var frame = Colour("frame", GameBoyFrame(design));
        bool rim = clock.Toggle("rim");
        const float cell = 5;
        void Cell(float x, float y, Color colour) => c.Rect(Mathf.Floor(x / cell) * cell, Mathf.Floor(y / cell) * cell, cell, cell, colour);
        void Lcd(float ox, float oy, float w, float h, float cx, float cy)
        {
            c.Rect(ox, oy, w, h, back);
            for (float y = oy; y < oy + h; y += cell)
                for (float x = cx - 60; x < cx + 60; x += cell)
                {
                    float d = new Vector2(x + cell / 2 - cx, y + cell / 2 - cy).Length();
                    if (d <= 52 && d > 47)
                        c.Rect(x, y, cell, cell, darkest);
                }
            for (int index = 0; index < 4; index++)
            {
                var at = Pol(cx, cy, 42, index * 90);
                Cell(at.X, at.Y, dark);
            }
            void Line(float degrees, float length, Color colour)
            {
                for (float t = 0; t <= length; t += cell / 2)
                {
                    var at = Pol(cx, cy, t, degrees);
                    Cell(at.X, at.Y, colour);
                }
            }
            if (SecondHand && clock.Toggle("ghost", false))
                Line((now.Second - 1) * 6, 40, new Color(dark, 0.35f));
            Line(HourAngle, 22, darkest);
            Line(MinuteAngle, 36, darkest);
            if (SecondHand)
                Line(now.Second * 6, 40, dark);
            if (clock.Toggle("grid"))
            {
                for (float x = ox; x <= ox + w; x += cell)
                    c.Rect(x, oy, 0.5f, h, new Color(0, 0, 0, 0.06f));
                for (float y = oy; y <= oy + h; y += cell)
                    c.Rect(ox, y, w, 0.5f, new Color(0, 0, 0, 0.06f));
            }
        }
        c.Fill(rim ? frame : Hex("5f5d6e"));
        float right = Wide ? W - 12 : 156;
        c.Round(12, 10, right - 12, 148, 8, Hex("5f5d6e"));
        if (!Wide)
        {
            Lcd(25, 22, 118, 118, 84, 81);
            c.Circle(26, 150, 2, Hex("d22c4f"));
            c.Text(Black, T("BOLSILLO", "POCKET"), 84, 150, 7, frame, HorizontalAlignment.Center, spacing: 0.15f);
            return;
        }
        Lcd(25, 22, right - 37, 118, 84, 81);
        c.Rect(160, 50, Math.Min(160, right - 190), 2, dark);
        c.Rect(160, 110, Math.Min(160, right - 190), 2, dark);
        c.Circle(26, 150, 2, Hex("d22c4f"));
        c.Text(Mono, Upper($"{DayShort} {now.Day} {MonthShort}"), 166, 72, 16, darkest, maxWidth: right - 190);
        c.Text(Mono, T("▶ PULSA START", "▶ PRESS START"), 166, 94, 10, dark, maxWidth: right - 190);
    }
}
