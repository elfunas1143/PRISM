using Godot;
using ProjectLauncher.Core;

/// <summary>The eight analog Precious Jewel designs, with the personal illustrations of <see cref="GridClockCharacterArt"/> (2026-12-20).</summary>
internal sealed partial class GridAnalogDesigns
{
    private static readonly Color Plum = new("3b2470");
    private static readonly string[] ShardColours = ["ff8fd8", "a98bff", "8fe6ff"];

    private void Jewel()
    {
        var options = Theme;
        int design = options.SelectedDigital;
        if (design == 6 && options.Choice("hours", 0, 1) == 1 && now.Hour is >= 6 and < 22)
            design = 1;
        var gem = new Color(options.Choice("palette", 0, 5) switch
        {
            1 => "ad87e6", 2 => "e58fc7", 3 => "739ce6", 4 => "f6ecff", 5 => options.Colour("colour", "9874c8"), _ => "a98bff"
        });
        bool sparkles = !reduceMotion && options.Enabled("sparkles");
        bool characters = !reduceMotion && options.Enabled("characters");
        bool date = Date;
        switch (design)
        {
            case 1: BibooDial(date, characters, gem); break;
            case 2: PebbleDial(date, characters, gem, options.Choice("pebbles", 3, 3) + 1); break;
            case 3: HeartDial(date, sparkles, gem); break;
            case 4: StickerDial(gem); break;
            case 5: SceneDial(date, options.Choice("scene", 0, 2)); break;
            case 6: HoodedDial(date); break;
            case 7: SmugDial(); break;
            default: CrystalDial(date, sparkles, gem); break;
        }
    }

    /// <summary>Hands that end in a gem, with a crystal at the centre.</summary>
    private void GemHands(float cx, float cy, float r, Color ink, Color gem, Color? second = null, float alpha = 1)
    {
        ink = new Color(ink, alpha);
        Shape(cx, cy, HourAngle, ink, [new(-2.6f, 6), new(-2.6f, -r * 0.36f), new(0, -r * 0.5f), new(2.6f, -r * 0.36f), new(2.6f, 6)]);
        Shape(cx, cy, HourAngle, gem, [new(0, -r * 0.36f), new(3.4f, -r * 0.43f), new(0, -r * 0.52f), new(-3.4f, -r * 0.43f)]);
        Shape(cx, cy, MinuteAngle, ink, [new(-2, 6), new(-2, -r * 0.62f), new(0, -r * 0.78f), new(2, -r * 0.62f), new(2, 6)]);
        Shape(cx, cy, MinuteAngle, gem, [new(0, -r * 0.62f), new(2.8f, -r * 0.69f), new(0, -r * 0.8f), new(-2.8f, -r * 0.69f)]);
        if (SecondHand)
            Hand(cx, cy, SecondAngle, r * 0.84f, 10, 1.1f, second ?? ThemeSecond);
        c.Poly(gem, cx, cy - 5, cx + 4, cy, cx, cy + 5, cx - 4, cy);
        c.PolyLine(White, 1, new(cx, cy - 5), new(cx + 4, cy), new(cx, cy + 5), new(cx - 4, cy), new(cx, cy - 5));
    }

    private void Gleam(float x, float y, float size, Color colour)
    {
        float n = size * 0.22f;
        c.Poly(colour, x, y - size, x + n, y - n, x + size, y, x + n, y + n, x, y + size, x - n, y + n, x - size, y, x - n, y - n);
    }

    private void CrystalDial(bool date, bool sparkles, Color gem)
    {
        void Dial(float cx, float r)
        {
            for (int index = 0; index < 24; index++)
            {
                float angle = index * 15, h = index % 2 == 1 ? 16 * 0.6f : 16, w = index % 2 == 1 ? 4 : 6;
                // A highlight travels around the crown once a minute.
                float light = sparkles ? Mathf.Max(0, 1 - Mathf.Abs(Mathf.PosMod(SecondAngle - angle + 180, 360) - 180) / 24) : 0;
                var colour = Hex(ShardColours[index % 3]).Lerp(White, light * 0.6f);
                var at = Pol(cx, Y, r - 4, angle);
                Shape(at.X, at.Y, angle, colour, [new(0, 0), new(w, -h * 0.35f), new(0, -h), new(-w, -h * 0.35f)]);
                ShapeOutline(at.X, at.Y, angle, Hex("2a1660"), 0.8f, [new(0, 0), new(w, -h * 0.35f), new(0, -h), new(-w, -h * 0.35f)]);
            }
            Disc(cx, Y, r - 4, gem.Lerp(Hex("7b4fe0"), 0.6f), Hex("2a1660"));
            c.Outline(cx, Y, r - 4, 1.4f, Hex("d9c6ff"));
            Ticks(cx, Y, r - 13, r - 8, 12, Hex("f1e6ff"), 2);
            Numbers(cx, Y, r - 22, Arabic, Rounded, 11, Hex("f1e6ff"), 3);
            GemHands(cx, Y, r - 8, White, Hex("8fe6ff"));
        }
        if (!Wide)
        {
            c.Diagonal(Hex("2a1660"), Hex("5b34b8"));
            Dial(84, 78);
            return;
        }
        c.Diagonal(Hex("2a1660"), Hex("8f62e6"), Hex("5b34b8"));
        Dial(84, 76);
        var shade = new Color(0.08f, 0, 0.24f, 0.6f);
        c.Text(Rounded, HourMinute, 184, date ? 62 : 84, 44, White, maxWidth: Room(184), shadow: shade, shadowOffset: new Vector2(0, 3));
        if (date)
            c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), 184, 100, 14, White, maxWidth: Room(184), spacing: 0.1f);
        if (sparkles)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Motion * 2);
            Gleam(W - 30, 30, 5 + pulse * 3, new Color(1, 1, 1, 0.5f + pulse * 0.4f));
        }
    }

    private string Greeting => DayPart switch
    {
        0 => T("¡Buenas noches!", "Good night!"),
        1 => T("¡Buenos días!", "Good morning!"),
        2 => T("¡Buenas tardes!", "Good afternoon!"),
        _ => T("¡Buenas noches!", "Good evening!")
    };

    private void PlainDial(float cx, float r, Color fill, Color rim, float rimWidth, Color ink, float size = 11)
    {
        c.Circle(cx, Y, r, fill);
        c.Outline(cx, Y, r, rimWidth, rim);
        Ticks(cx, Y, r - 8, r - 3, 12, ink, 2.2f);
        Numbers(cx, Y, r - 16, Arabic, Rounded, size, ink, 3);
    }

    private void BibooDial(bool date, bool characters, Color gem)
    {
        float bob = characters ? Mathf.Sin(Motion * 2.85f) * 2.5f : 0;
        c.Diagonal(gem.Lerp(White, 0.86f), gem.Lerp(White, 0.6f));
        if (!Wide)
        {
            PlainDial(84, 74, new Color(1, 1, 1, 0.7f), White, 3, Plum);
            if (GridClockCharacterArt.Texture(GridClockCharacterArt.Face) is { } head)
                c.Picture(head, 44, 92 + bob, 80);
            GemHands(84, Y, 70, Plum, gem);
            return;
        }
        c.Circle(70, 118, 110, new Color(1, 1, 1, 0.5f));
        if (GridClockCharacterArt.Texture(GridClockCharacterArt.Chibi) is { } chibi)
            c.Picture(chibi, -6, -4 + bob, h: 176);
        float cx = W - 84;
        PlainDial(cx, 70, new Color(1, 1, 1, 0.85f), White, 3, Plum);
        GemHands(cx, Y, 66, Plum, gem);
        float room = cx - 70 - 150;
        if (room > 40)
            Pill(Black, Upper(Greeting), 150, 26, 12, White, Plum, 10, 4, maxWidth: room + 20);
        if (date && room > 40)
            c.Text(Black, ShortDate, 150, 150, 11, new Color(Plum, 0.8f), maxWidth: room, spacing: 0.08f);
    }

    private void PebbleDial(bool date, bool characters, Color gem, int count)
    {
        c.Diagonal(gem.Lerp(White, 0.92f), gem.Lerp(White, 0.72f));
        var pebble = GridClockCharacterArt.Texture(GridClockCharacterArt.Pebble(0, false));
        float seconds = now.Second + now.Millisecond / 1000f;
        float hop = characters && seconds < 0.6f ? -Mathf.Sin(seconds / 0.6f * Mathf.Pi) * 5 : 0;
        void Dial(float cx, float r)
        {
            c.Circle(cx, Y, r, White);
            c.Outline(cx, Y, r, 4, gem.Lerp(White, 0.45f));
            for (int index = 0; index < 12; index++)
                if (index % 3 != 0)
                {
                    var at = Pol(cx, Y, r - 9, index * 30);
                    c.Circle(at.X, at.Y, 2.4f, gem.Lerp(White, 0.2f));
                }
            if (pebble is not null)
            {
                int[] order = [0, 2, 1, 3];
                for (int step = 0; step < count; step++)
                {
                    var at = Pol(cx, Y, r - 13, order[step] * 90);
                    var size = pebble.GetSize();
                    float h = 22 * size.Y / size.X;
                    c.Picture(pebble, at.X - 11, at.Y - h / 2 + hop, 22);
                }
            }
            GemHands(cx, Y, r - 12, Plum, gem);
        }
        if (!Wide)
        {
            Dial(84, 76);
            return;
        }
        Dial(84, 74);
        if (pebble is not null)
        {
            float bob = characters ? Mathf.Sin(Motion * 2.8f) * 1.5f : 0;
            var size = pebble.GetSize();
            float width = 118, height = width * size.Y / size.X;
            c.Picture(pebble, W - 10 - width, 176 - height + bob, width);
        }
        float room = Math.Max(40, W - 180 - 118);
        c.Text(Rounded, HourMinute, 180, 48, 40, Plum, maxWidth: room + 40);
        if (date)
            c.Text(Black, ShortDate, 180, 80, 12, new Color(Plum, 0.75f), maxWidth: room + 40, spacing: 0.08f);
    }

    private void HeartDial(bool date, bool sparkles, Color gem)
    {
        void Heart(float x, float y, float s)
        {
            Vector2 P(float px, float py) => new(x + px * s, y + py * s);
            Vector2[] outline = [P(50, 94), P(6, 46), P(18, 12), P(38, 6), P(50, 20), P(62, 6), P(82, 12), P(94, 46)];
            c.Poly(gem.Lerp(Hex("5b2bb8"), 0.4f), outline.SelectMany(point => new[] { point.X, point.Y }).ToArray());
            var light = gem.Lightened(0.3f);
            c.Poly(new Color(light, 0.45f), P(6, 46).X, P(6, 46).Y, P(18, 12).X, P(18, 12).Y, P(38, 6).X, P(38, 6).Y, P(50, 20).X, P(50, 20).Y, P(50, 46).X, P(50, 46).Y);
            c.Poly(new Color(1, 1, 1, 0.16f), P(62, 6).X, P(62, 6).Y, P(82, 12).X, P(82, 12).Y, P(94, 46).X, P(94, 46).Y, P(50, 46).X, P(50, 46).Y);
            c.Poly(new Color(Hex("2a0c60"), 0.35f), P(50, 94).X, P(50, 94).Y, P(50, 46).X, P(50, 46).Y, P(94, 46).X, P(94, 46).Y);
            c.PolyLine(Hex("ecdcff"), 1.4f, [.. outline, outline[0]]);
            var faint = new Color(Hex("ecdcff"), 0.6f);
            c.Line(P(50, 94).X, P(50, 94).Y, P(18, 12).X, P(18, 12).Y, 0.7f, faint);
            c.Line(P(50, 94).X, P(50, 94).Y, P(82, 12).X, P(82, 12).Y, 0.7f, faint);
            c.Line(P(6, 46).X, P(6, 46).Y, P(94, 46).X, P(94, 46).Y, 0.7f, faint);
            c.PolyLine(faint, 0.7f, P(38, 6), P(50, 46), P(62, 6));
        }
        void Sparkle(float x, float y)
        {
            if (!sparkles)
                return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Motion * 2.2f);
            Gleam(x, y, 4 + pulse * 3, new Color(1, 1, 1, 0.4f + pulse * 0.5f));
        }
        if (!Wide)
        {
            c.Fill(Hex("120826"));
            c.Radial(84, 76, 126, 126, Hex("4a1a8a"), Hex("120826"));
            Heart(6, 4, 1.56f);
            Ticks(84, 72, 40, 45, 12, White, 1.6f);
            GemHands(84, 72, 50, White, Hex("ff8fd8"), Hex("fff27a"));
            Sparkle(140, 26);
            return;
        }
        c.Fill(Hex("120826"));
        c.Radial(W * 0.7f, 76, W * 0.75f, 126, Hex("4a1a8a"), Hex("120826"));
        float hx = W - 170;
        Heart(hx, 6, 1.6f);
        Ticks(hx + 80, 76, 42, 47, 12, White, 1.6f);
        GemHands(hx + 80, 76, 52, White, Hex("ff8fd8"), Hex("fff27a"));
        Sparkle(hx + 140, 24);
        float room = Math.Max(40, hx - 36);
        c.Text(Rounded, HourMinute, 26, date ? 66 : 84, 46, White, maxWidth: room);
        if (date)
            c.Text(Black, ShortDate, 26, 104, 14, new Color(1, 1, 1, 0.9f), maxWidth: room, spacing: 0.1f);
    }

    private (string Name, string Label) Sticker => now.Hour switch
    {
        < 6 => (GridClockCharacterArt.Hanya, T("Madrugada", "Late night")),
        < 12 => (GridClockCharacterArt.Bonbijou, T("Mañana", "Morning")),
        < 16 => (GridClockCharacterArt.KiraKira, T("Mediodía", "Midday")),
        _ => (GridClockCharacterArt.RockIn, T("Tarde", "Evening"))
    };

    private void StickerDial(Color gem)
    {
        c.Diagonal(Hex("e9f5ff").Lerp(gem, 0.08f), Hex("f6e9ff").Lerp(gem, 0.12f));
        var (name, label) = Sticker;
        var sticker = GridClockCharacterArt.Texture(name);
        void Ring(float cx, float r)
        {
            c.Circle(cx, Y, r, new Color(1, 1, 1, 0.75f));
            c.Outline(cx, Y, r, 3, White);
            Ticks(cx, Y, r - 7, r - 2, 12, Plum, 2);
            Numbers(cx, Y, r - 14, Arabic, Rounded, 10, Plum, 3);
        }
        if (!Wide)
        {
            Ring(84, 76);
            if (sticker is not null)
                c.Picture(sticker, 44, 40, 80, 80, new Color(1, 1, 1, 0.95f));
            GemHands(84, Y, 68, Plum, gem);
            return;
        }
        Ring(84, 74);
        GemHands(84, Y, 66, Plum, gem);
        if (sticker is not null)
        {
            c.Turn(6, W - 90, 84);
            c.Picture(sticker, W - 184, -10, 190, 190);
            c.Straight();
        }
        Pill(Black, Upper(label), 172, 136, 12, White, Plum, 10, 4);
    }

    private void SceneDial(bool date, int scene)
    {
        bool beach = scene == 2 || (scene == 0 && now.Month is >= 6 and <= 9);
        var picture = GridClockCharacterArt.Texture(beach ? GridClockCharacterArt.Beach : GridClockCharacterArt.Stage);
        if (picture is null)
            c.Vertical(Hex("8fb8ff"), Hex("f6e9ff"));
        void Glass(float cx, float r)
        {
            c.Circle(cx + 1, Y + 3, r + 1, new Color(0.12f, 0.08f, 0.31f, 0.3f));
            c.Circle(cx, Y, r, new Color(1, 1, 1, 0.28f));
            c.Outline(cx, Y, r, 2, new Color(1, 1, 1, 0.85f));
            Ticks(cx, Y, r - 7, r - 2, 12, White, 2);
            GemHands(cx, Y, r - 4, White, Hex("8fe6ff"));
        }
        if (!Wide)
        {
            if (picture is not null)
                c.Cover(picture, -1, -1, 170, 170, beach ? 0.28f : 0.38f, 0.3f);
            Glass(118, 40);
            return;
        }
        if (picture is not null)
            c.Cover(picture, -1, -1, W + 2, 170, beach ? 0.2f : 0.3f, 0.3f);
        c.Horizontal(new Color(0.12f, 0.08f, 0.31f, 0), new Color(0.12f, 0.08f, 0.31f, 0.55f), W - 150, -1, 151, 170);
        Glass(W - 70, 56);
        if (date)
            c.Text(Black, ShortDate, W - 22, 154, 12, White, HorizontalAlignment.Right, spacing: 0.1f);
    }

    private void HoodedDial(bool date)
    {
        var picture = GridClockCharacterArt.Texture(GridClockCharacterArt.Hooded);
        Color neon = Hex("c99bff");
        void Dial(float cx, float r)
        {
            foreach (float extra in new[] { 4f, 2f })
                c.Outline(cx, Y, r, 2 + extra, new Color(Hex("b26bff"), 0.18f));
            c.Outline(cx, Y, r, 2, neon);
            Ticks(cx, Y, r - 8, r - 2, 12, Hex("e6d2ff"), 2);
            Hand(cx, Y, HourAngle, r * 0.5f, 0, 6, new Color(Hex("b26bff"), 0.3f));
            Hand(cx, Y, HourAngle, r * 0.5f, 0, 3.4f, White);
            Hand(cx, Y, MinuteAngle, r * 0.76f, 0, 2.2f, White);
            if (SecondHand)
                Hand(cx, Y, SecondAngle, r * 0.84f, 8, 1, Hex("ff7ac8"));
            c.Circle(cx, Y, 3, White);
        }
        if (!Wide)
        {
            c.Diagonal(Hex("1a1030"), Hex("3a2068"));
            if (picture is not null)
                c.Picture(picture, -20, 40, 150);
            Dial(130, 36);
            return;
        }
        c.Diagonal(Hex("1a1030"), Hex("3a2068"));
        if (picture is not null)
            c.Picture(picture, -6, -12, h: 200);
        c.Line(180, 168, 260, 0, 1, new Color(neon, 0.5f));
        c.Line(200, 168, W, 40, 1, Hex("ff7ac8", 0.45f));
        Dial(W - 80, 62);
        if (date)
            c.Text(Black, Upper($"{DayShort} {now.Day} {MonthShort} · {DayPartName}"), W - 22, 14, 11, Hex("e6d2ff"), HorizontalAlignment.Right, W - 200, 0.1f);
    }

    private void SmugDial()
    {
        c.Fill(White);
        Texture2D? picture = null;
        if (GridClockCharacterArt.Animation(GridClockCharacterArt.Smug) is { Frames.Length: > 0 } gif)
        {
            int index = 0;
            if (!reduceMotion)
            {
                double total = gif.Delays.Sum(), at = now.TimeOfDay.TotalSeconds % Math.Max(0.01, total);
                while (index < gif.Delays.Length - 1 && at >= gif.Delays[index])
                    at -= gif.Delays[index++];
            }
            picture = gif.Frames[index];
        }
        void Ring(float cx, float r)
        {
            c.Outline(cx, Y, r, 5, Hex("e3d6ff"));
            Ticks(cx, Y, r - 4, r + 3, 12, Plum, 2);
        }
        if (!Wide)
        {
            if (picture is not null)
                c.Picture(picture, 26, 30, 116);
            Ring(84, 74);
            GemHands(84, Y, 66, Plum, Hex("a98bff"), alpha: 0.92f);
            return;
        }
        if (picture is not null)
            c.Picture(picture, 0, 0, h: 168);
        float cx = W - 86;
        Ring(cx, 66);
        GemHands(cx, Y, 60, Plum, Hex("a98bff"));
        Pill(Black, "HMPH", cx - 90, 150, 12, Plum, Hex("f1eaff"), 10, 4);
    }
}
