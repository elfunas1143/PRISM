using Godot;
using ProjectLauncher.Core;

/// <summary>The eight digital Precious Jewel designs, with the personal illustrations of <see cref="GridClockCharacterArt"/>.</summary>
internal sealed partial class GridClockDesigns
{
    private static readonly Color Plum = new("3b2470");

    private void Jewel()
    {
        var options = clock.Themes.For(GridClockTheme.Jewel);
        int design = options.SelectedDigital;
        bool date = options.Enabled("date");
        // The hooded design may keep to the night and leave the day to Biboo Clock.
        if (design == 6 && options.Choice("hours", 0, 1) == 1 && now.Hour is >= 6 and < 22)
            design = 1;
        var gem = new Color(options.Choice("palette", 0, 5) switch
        {
            1 => "ad87e6", 2 => "e58fc7", 3 => "739ce6", 4 => "f6ecff", 5 => options.Colour("colour", "9874c8"), _ => "9b69de"
        });
        bool sparkles = !reduceMotion && options.Enabled("sparkles");
        bool characters = !reduceMotion && options.Enabled("characters");
        int glow = options.Choice("glow", 1, 2);
        switch (design)
        {
            case 1: Biboo(date, characters, gem); break;
            case 2: PebbleClock(date, characters, gem); break;
            case 3: Heart(date, sparkles, glow, gem); break;
            case 4: Stickers(date, gem); break;
            case 5: Illustration(date, options.Choice("scene", 0, 2)); break;
            case 6: Hooded(date); break;
            case 7: Animated(date); break;
            default: Crystals(date, sparkles, glow, gem); break;
        }
    }

    private void Glint(float x, float y, float size, Color colour)
    {
        float s = size, n = size * 0.22f;
        c.Poly(colour, x, y - s, x + n, y - n, x + s, y, x + n, y + n, x, y + s, x - n, y + n, x - s, y, x - n, y - n);
    }

    /// <summary>The crystals of Bijou's tiara along the top edge: tall and short shards on a gentle curve.</summary>
    private void Tiara(int count, float baseline, float tall, float low, Color gem, bool sparkles)
    {
        float step = W / count;
        // A highlight runs along the crystals in the first moments of each minute.
        float sweep = sparkles ? (now.Second + now.Millisecond / 1000f) / 1.6f * (W + 60) - 30 : -999;
        Color shard = gem.Lerp(Hex("2a1268"), 0.62f), edge = gem.Lerp(Hex("120630"), 0.8f);
        for (int index = 0; index <= count; index++)
        {
            float x = index * step, y = baseline + 6 * Mathf.Sin(Mathf.Pi * index / count);
            float h = index % 2 == 0 ? tall : low, half = step * (index % 2 == 0 ? 0.42f : 0.3f);
            c.Poly(shard, x - half, y, x, y - h, x + half, y, x, y + h * 0.35f);
            c.PolyLine(edge, 1.5f, new(x - half, y), new(x, y - h), new(x + half, y), new(x, y + h * 0.35f), new(x - half, y));
            c.Poly(Hex("ff8fd8", 0.8f), x, y - h, x + half, y, x, y + h * 0.35f);
            c.Poly(Hex("8fe6ff", 0.7f), x - half * 0.6f, y - h * 0.2f, x, y - h, x - half * 0.15f, y - h * 0.15f);
            float light = Mathf.Max(0, 1 - Mathf.Abs(x - sweep) / 30);
            if (light > 0)
                c.Poly(new Color(1, 1, 1, light * 0.55f), x - half, y, x, y - h, x + half, y, x, y + h * 0.35f);
            if (sparkles && index % 3 == 1)
            {
                float twinkle = 0.5f + Mathf.Sin(Motion * (1.3f + index * 0.1f) + index) * 0.5f;
                Glint(x, y - h, 3 + twinkle * 3, new Color(1, 1, 1, 0.3f + twinkle * 0.6f));
            }
        }
    }

    private void Crystals(bool date, bool sparkles, int glow, Color gem)
    {
        c.Diagonal(gem.Lerp(Hex("1c0c50"), 0.72f), gem.Lerp(Hex("8f62e6"), 0.4f), gem.Lerp(Hex("3c1c96"), 0.5f));
        var shadow = new Color(0.08f, 0, 0.24f, 0.55f);
        float halo = 0.06f + glow * 0.06f;
        if (!Wide)
        {
            Tiara(6, 38, 30, 18, gem, sparkles);
            float y = date ? 88 : 98;
            c.Glow(84, y, 80, 34, new Color(gem.Lightened(0.6f), halo));
            Time(Rounded, 84, y, 50, White, HorizontalAlignment.Center, 150, shadow: shadow, offset: new Vector2(0, 3));
            if (date)
                Pill(Black, ShortDate, 84, 130, 12, White, new Color(1, 1, 1, 0.18f), 10, 4, HorizontalAlignment.Center, 0.06f,
                    new Color(1, 1, 1, 0.35f), maxWidth: 150);
            return;
        }
        Tiara(Mathf.Max(8, Mathf.RoundToInt(W / 31.33f)), 36, 30, 18, gem, sparkles);
        float timeY = date ? 92 : 102;
        c.Glow(130, timeY, 150, 40, new Color(gem.Lightened(0.6f), halo));
        Time(Rounded, 28, timeY, 66, White, maxWidth: W - 56, shadow: shadow, offset: new Vector2(0, 4));
        if (date)
            c.Text(Heavy, Upper($"{DayName} {now.Day} {MonthShort}"), 28, 138, 15, White, maxWidth: W - 56, spacing: 0.1f);
    }

    private string Greeting => DayPart switch
    {
        1 => T("¡Buenos días!", "Good morning!"),
        2 => T("¡Buenas tardes!", "Good afternoon!"),
        3 => T("¡Buenas noches!", "Good evening!"),
        _ => T("¡A dormir!", "Bedtime!")
    };

    private void Biboo(bool date, bool characters, Color gem)
    {
        c.Diagonal(gem.Lerp(White, 0.86f), gem.Lerp(White, 0.6f));
        float bob = characters ? Mathf.Sin(Motion * 2.85f) * 2.5f : 0;
        if (!Wide)
        {
            Time(Rounded, 84, 28, 34, Plum, HorizontalAlignment.Center, 150);
            if (date)
                c.Text(Black, ShortDate, 84, 56, 11, new Color(Plum, 0.75f), HorizontalAlignment.Center, 150, 0.08f);
            if (GridClockCharacterArt.Texture(GridClockCharacterArt.Face) is { } head)
                c.Picture(head, 18, 70 + bob, 132);
            return;
        }
        c.Circle(70, 118, 110, new Color(1, 1, 1, 0.5f));
        if (GridClockCharacterArt.Texture(GridClockCharacterArt.Chibi) is { } chibi)
            c.Picture(chibi, -2, -4 + bob, h: 176);
        float right = W - 24, room = W - 24 - 168;
        Time(Rounded, right, date ? 57 : 70, 60, Plum, HorizontalAlignment.Right, room);
        if (date)
            c.Text(Black, ShortDate, right, 98, 14, Plum, HorizontalAlignment.Right, room, 0.06f);
        Pill(Black, Upper(Greeting), right, date ? 125 : 112, 12, White, Plum, 10, 4, HorizontalAlignment.Right, maxWidth: room);
    }

    private void PebbleClock(bool date, bool characters, Color gem)
    {
        c.Diagonal(gem.Lerp(White, 0.92f), gem.Lerp(White, 0.72f));
        float seconds = now.Second + now.Millisecond / 1000f;
        float hop = characters ? Mathf.Sin(Motion * 2.8f) * 1.5f - (seconds < 0.6f ? Mathf.Sin(seconds / 0.6f * Mathf.Pi) * 12 : 0) : 0;
        var pebble = GridClockCharacterArt.Texture(GridClockCharacterArt.Pebble(0, false));
        if (!Wide)
        {
            c.Shadow(14, 16, 140, 64, 16, 5, new Color(0.42f, 0.25f, 0.79f, 0.15f));
            c.Round(14, 14, 140, 64, 16, White);
            Time(Rounded, 84, date ? 40 : 46, 36, Plum, HorizontalAlignment.Center, 128);
            if (date)
                c.Text(Black, ShortDate, 84, 62, 10, new Color(Plum, 0.7f), HorizontalAlignment.Center, 128, 0.08f);
            if (pebble is not null)
                c.Picture(pebble, 20, 66 + hop, 128, 128);
            return;
        }
        if (pebble is not null)
            c.Picture(pebble, W - 146, -6 + hop, 150, 150);
        c.Shadow(20, 26, 220, 108, 22, 6, new Color(0.42f, 0.25f, 0.79f, 0.15f));
        c.Round(20, 24, 220, 108, 22, White);
        Time(Rounded, 42, date ? 70 : 78, 58, Plum, maxWidth: 176);
        if (date)
            c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), 42, 105, 13, new Color(Plum, 0.75f), maxWidth: 176, spacing: 0.06f);
        for (int dot = 0; dot < 3; dot++)
            c.Circle(W - 57.5f + dot * 12, 152.5f, 3.5f, dot == now.Second % 3 && characters ? Hex("7c4fe0") : dot == 2 && !characters ? Hex("7c4fe0") : Hex("b79cf2"));
    }

    private static readonly float[][] HeartShape =
        [[50, 92], [8, 46], [20, 14], [40, 8], [50, 22], [60, 8], [80, 14], [92, 46]];

    /// <summary>The faceted heart, drawn from its 100-unit outline.</summary>
    private void HeartGem(float x, float y, float scale, Color gem, bool sparkles)
    {
        float[] Points(params float[][] corners) => corners.SelectMany(point => new[] { x + point[0] * scale, y + point[1] * scale }).ToArray();
        c.Poly(new Color(gem.Lightened(0.45f), 0.3f), Points(HeartShape));
        float shine = sparkles ? 0.14f + (Mathf.Sin(Motion * 1.2f) + 1) * 0.07f : 0.14f;
        c.Poly(new Color(1, 1, 1, shine), Points([60, 8], [80, 14], [92, 46], [50, 46]));
        var facet = new Color(Hex("ecdcff"), 0.6f);
        void Edge(float ax, float ay, float bx, float by, float width, Color colour) => c.Line(x + ax * scale, y + ay * scale, x + bx * scale, y + by * scale, width * scale, colour);
        Edge(50, 92, 20, 14, 0.5f, facet);
        Edge(50, 92, 80, 14, 0.5f, facet);
        Edge(8, 46, 92, 46, 0.5f, facet);
        Edge(40, 8, 50, 46, 0.5f, facet);
        Edge(50, 46, 60, 8, 0.5f, facet);
        for (int index = 0; index < HeartShape.Length; index++)
        {
            var from = HeartShape[index];
            var to = HeartShape[(index + 1) % HeartShape.Length];
            Edge(from[0], from[1], to[0], to[1], 0.9f, new Color(Hex("ecdcff"), 0.9f));
        }
        if (sparkles)
        {
            float twinkle = (Mathf.Sin(Motion * 1.7f) + 1) / 2;
            Glint(x + 84 * scale, y + 10 * scale, (3 + twinkle * 3) * scale, new Color(1, 1, 1, 0.5f + twinkle * 0.5f));
            Glint(x + 14 * scale, y + 40 * scale, (2 + (1 - twinkle) * 2.5f) * scale, new Color(1, 1, 1, 0.4f + (1 - twinkle) * 0.5f));
        }
    }

    private void Heart(bool date, bool sparkles, int glow, Color gem)
    {
        Color inner = gem.Lerp(Hex("4a1a8a"), 0.45f), outer = gem.Lerp(Hex("120826"), 0.86f);
        c.Fill(outer);
        var halo = new Color(gem.Lightened(0.5f), 0.08f + glow * 0.06f);
        if (!Wide)
        {
            c.Radial(84, 76, 122, 122, inner, outer);
            HeartGem(0, 0, 1.68f, gem, sparkles);
            float y = date ? 69 : 76;
            c.Glow(84, y, 60, 28, halo);
            Time(Rounded, 84, y, 44, White, HorizontalAlignment.Center, 98, shadow: new Color(0.16f, 0, 0.3f, 0.7f), offset: new Vector2(0, 2));
            if (date)
                c.Text(Black, ShortDate, 84, 102, 11, White, HorizontalAlignment.Center, 110, 0.1f);
            return;
        }
        c.Radial(W * 0.72f, 84, W * 0.62f, 130, inner, outer);
        HeartGem(W - 168, 10, 1.48f, gem, sparkles);
        if (!sparkles)
            Glint(W - 168 + 84 * 1.48f, 10 + 10 * 1.48f, 6, White);
        float timeY = date ? 65 : 84;
        c.Glow(110, timeY, 110, 34, halo);
        Time(Rounded, 28, timeY, 64, White, maxWidth: W - 210);
        if (date)
            c.Text(Heavy, ShortDate, 28, 111, 15, new Color(1, 1, 1, 0.9f), maxWidth: W - 210, spacing: 0.1f);
    }

    private void Stickers(bool date, Color gem)
    {
        c.Diagonal(Hex("e9f5ff").Lerp(gem, 0.08f), Hex("f6e9ff").Lerp(gem, 0.12f));
        (string Name, string Spanish, string English) slot = now.Hour switch
        {
            < 6 => (GridClockCharacterArt.Hanya, "MADRUGADA", "LATE NIGHT"),
            < 12 => (GridClockCharacterArt.Bonbijou, "MAÑANA", "MORNING"),
            < 16 => (GridClockCharacterArt.KiraKira, "MEDIODÍA", "MIDDAY"),
            _ => (GridClockCharacterArt.RockIn, "TARDE", "EVENING")
        };
        var sticker = GridClockCharacterArt.Texture(slot.Name);
        if (!Wide)
        {
            if (sticker is not null)
                c.Picture(sticker, 11, 2, 146, 146);
            c.Round(10, 126, 148, 32, 12, new Color(Plum, 0.82f));
            string day = date ? Upper($"{DayShort} {now.Day}") : "";
            float size = c.Fit(Rounded, HourMinute, 24, 148 - 24 - (day.Length > 0 ? c.Measure(Black, day, 11) + 6 : 0));
            float time = c.Measure(Rounded, HourMinute, size), label = day.Length > 0 ? c.Measure(Black, day, 11) + 6 : 0;
            float x = 84 - (time + label) / 2;
            c.Text(Rounded, HourMinute, x, 142, size, White);
            if (day.Length > 0)
                c.Text(Black, day, x + time + 6, 143, 11, new Color(1, 1, 1, 0.8f));
            return;
        }
        if (sticker is not null)
            c.Picture(sticker, 8, 4, 160, 160);
        float right = W - 24, room = W - 24 - 176;
        Time(Rounded, right, date ? 60 : 72, 62, Plum, HorizontalAlignment.Right, room);
        if (date)
            c.Text(Black, ShortDate, right, 102, 14, Plum, HorizontalAlignment.Right, room, 0.06f);
        Pill(Black, Spanish ? slot.Spanish : slot.English, right, date ? 129 : 112, 12, Plum, White, 10, 4, HorizontalAlignment.Right, maxWidth: room);
    }

    private void Illustration(bool date, int scene)
    {
        // Automatic: the beach from June to September, the stage the rest of the year.
        bool beach = scene == 2 || (scene == 0 && now.Month is >= 6 and <= 9);
        var picture = GridClockCharacterArt.Texture(beach ? GridClockCharacterArt.Beach : GridClockCharacterArt.Stage);
        if (picture is null)
            c.Vertical(Hex("8fb8ff"), Hex("f6e9ff"));
        if (!Wide)
        {
            if (picture is not null)
                c.Cover(picture, -1, -1, 170, 170, beach ? 0.28f : 0.5f, 0.3f);
            c.Round(10, 122, 148, 36, 12, new Color(1, 1, 1, 0.78f));
            var ink = Hex("1d3a5c");
            string day = date ? Upper($"{DayShort} {now.Day}") : "";
            float room = 128 - (day.Length > 0 ? c.Measure(Black, day, 11) + 8 : 0);
            c.Text(Rounded, HourMinute + (Period.Length > 0 ? " " + Period : ""), 20, 140, 26, ink, maxWidth: room);
            if (day.Length > 0)
                c.Text(Black, day, 148, 141, 11, ink, HorizontalAlignment.Right);
            return;
        }
        if (picture is not null)
            c.Cover(picture, -1, -1, W + 2, 170, beach ? 0.2f : 0, 0.22f);
        float panel = 150, left = W - 14 - panel;
        c.Round(left, 14, panel, 140, 16, new Color(0.16f, 0.09f, 0.35f, 0.62f));
        Time(Rounded, left + 16, date ? 73 : 84, 46, White, maxWidth: panel - 28);
        if (date)
            c.Text(Black, ShortDate, left + 16, 109, 13, White, maxWidth: panel - 28, spacing: 0.06f);
    }

    private void Hooded(bool date)
    {
        var picture = GridClockCharacterArt.Texture(GridClockCharacterArt.Hooded);
        Color neon = Hex("c56bff"), soft = Hex("e2b8ff");
        void Neon(Font font, string text, float x, float y, float size, float room)
        {
            size = c.Fit(font, text, size, room);
            foreach (var offset in new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1) })
                c.Text(font, text, x + offset.X * 1.2f, y + offset.Y * 1.2f, size, new Color(neon, 0.35f));
            c.Text(font, text, x, y, size, White);
        }
        string time = HourMinute + (Period.Length > 0 ? " " + Period : "");
        if (!Wide)
        {
            c.Fill(Hex("2b2350"));
            if (picture is not null)
                c.Cover(picture, -1, -1, 170, 170);
            c.Vertical(new Color(0.055f, 0.03f, 0.12f, 0), new Color(0.055f, 0.03f, 0.12f, 0.9f), -1, 98, 170, 71);
            Neon(Rounded, time, 12, date ? 129 : 146, 32, 144);
            if (date)
                c.Text(Black, ShortDate, 12, 152, 10, soft, maxWidth: 144, spacing: 0.1f);
            return;
        }
        c.Diagonal(Hex("120a26"), Hex("2b1a55"));
        if (picture is not null)
            c.Picture(picture, 0, 0, 168, 168);
        c.Line(170, 150, W + 2, 60, 2, new Color(Hex("e08bff"), 0.6f));
        c.Line(200, 170, W + 2, 110, 1, new Color(Hex("e08bff"), 0.4f));
        Neon(Rounded, time, 190, date ? 73 : 84, 54, W - 190 - 16);
        if (date)
            c.Text(Black, ShortDate + " · " + DayPartName, 190, 112, 13, soft, maxWidth: W - 190 - 16, spacing: 0.1f);
    }

    private void Animated(bool date)
    {
        c.Fill(White);
        var animation = GridClockCharacterArt.Animation(GridClockCharacterArt.Smug);
        Texture2D? picture = null;
        if (animation is { Frames.Length: > 0 } gif)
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
        string time = HourMinute + (Period.Length > 0 ? " " + Period : "");
        if (!Wide)
        {
            if (picture is not null)
                c.Picture(picture, 0, 22, 168, 148);
            Pill(Rounded, time, 158, 26, 24, White, Plum, 10, 4, HorizontalAlignment.Right, radius: 12, maxWidth: 140);
            return;
        }
        float x = 6;
        if (picture is not null)
            x += c.Picture(picture, -8, 0, h: 168).X - 8;
        float room = W - x - 14;
        c.Text(Rounded, time, x, date ? 58 : 70, 60, Plum, maxWidth: room);
        if (date)
            c.Text(Black, ShortDate, x, 99, 14, Plum, maxWidth: room, spacing: 0.06f);
        Pill(Black, "HMPH", x, date ? 126 : 108, 12, Plum, Hex("efe6ff"), 10, 4, maxWidth: room);
    }
}
