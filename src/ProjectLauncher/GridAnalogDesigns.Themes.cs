using Godot;
using ProjectLauncher.Core;

/// <summary>The four Dark Hour and four Fog analog designs (2026-12-20).</summary>
internal sealed partial class GridAnalogDesigns
{
    private static readonly string[][] ThemeHands =
    [
        ["0b1c55", "1d2a10", "1a1a12", "ffffff"],
        ["2f352f", "e9c9a8", "fff8e2", "ffffff"],
        ["ffffff", "3b2470", "3b2470", "ffffff", "3b2470", "ffffff", "ffffff", "3b2470"]
    ];
    private static readonly string[][] ThemeSeconds =
    [
        ["2f7bff", "5c1010", "5c1010", "ffb36b"],
        ["7a2a20", "c2402a", "ffb347", "ffd0d0"],
        ["ff7ac8", "ff7ac8", "ff7ac8", "fff27a", "ff7ac8", "ff7ac8", "ff7ac8", "ff7ac8"]
    ];

    internal static string HandColour(GridClockTheme theme, int design) => ThemeHands[(int)theme][Math.Clamp(design, 0, ThemeHands[(int)theme].Length - 1)];
    internal static string SecondColour(GridClockTheme theme, int design) => ThemeSeconds[(int)theme][Math.Clamp(design, 0, ThemeSeconds[(int)theme].Length - 1)];

    private GridClockThemeOptions Theme => clock.Themes.For(clock.Theme!.Value);
    private int Design => Theme.SelectedDigital;
    private Color ThemeHand => new(Theme.Colour("hands", HandColour(Theme.Theme, Design)));
    private Color ThemeSecond => new(Theme.Colour("seconds", SecondColour(Theme.Theme, Design)));
    private bool ThemeMotion => !reduceMotion && Theme.Enabled("animation");

    /// <summary>A city skyline along the foot, the same for each seed.</summary>
    private void City(float width, float baseline, Color colour, int seed)
    {
        float x = 0;
        int index = 0;
        while (x < width)
        {
            float building = 14 + Random(index, seed) * 22, top = baseline - 10 - Random(index, seed + 1) * 34;
            c.Rect(x, top, building, 169 - top, colour);
            x += building + 2 + Random(index, seed + 2) * 6;
            index++;
        }
        c.Rect(-1, baseline, width + 2, 170 - baseline, colour);
    }

    private void Waves(float width, float y, Color colour, float phase)
    {
        var flat = new List<float> { -1, 169 };
        for (float x = 0; x <= width + 8; x += 8)
        {
            flat.Add(x);
            flat.Add(y + Mathf.Sin(x / 22 + phase) * 4);
        }
        flat.Add(width + 8);
        flat.Add(169);
        c.Poly(colour, [.. flat]);
    }

    private void DarkHour()
    {
        Color hand = ThemeHand, second = ThemeSecond;
        float motion = ThemeMotion ? Motion : 0;
        switch (Design)
        {
            case 1:
            {
                // The green moon is the dial, over the city.
                void Moon(float cx, float cy, float r)
                {
                    c.Glow(cx, cy, r + 18, r + 18, Hex("d8f36a", 0.18f));
                    Disc(cx, cy, r, Hex("f4ff9a"), Hex("b9d84a"));
                    c.Circle(cx, cy, r, new Color(0, 0, 0, 0));
                    c.Circle(cx - r * 0.3f, cy - r * 0.2f, r * 0.12f, Hex("a6c23a", 0.5f));
                    c.Circle(cx + r * 0.25f, cy + r * 0.3f, r * 0.16f, Hex("a6c23a", 0.45f));
                    Ticks(cx, cy, r - 8, r - 2, 12, hand, 2.2f);
                    Hand(cx, cy, HourAngle, r * 0.5f, 0, 4.2f, hand);
                    Hand(cx, cy, MinuteAngle, r * 0.76f, 0, 2.8f, hand);
                    if (SecondHand)
                        Hand(cx, cy, SecondAngle, r * 0.82f, 10, 1.1f, second);
                    c.Circle(cx, cy, 3.6f, hand);
                }
                c.Vertical(Hex("0c1a12"), Hex("173323"));
                if (!Wide)
                {
                    MoonDisc(84, 74, 56);
                    Moon(84, 74, 56);
                    City(168, 150, Hex("060c08"), 1);
                    return;
                }
                MoonDisc(80, 76, 54);
                Moon(80, 76, 54);
                City(W, 152, Hex("060c08"), 2);
                int phase = GridClockSun.MoonPhase(now);
                string[] names = Spanish
                    ? ["Luna nueva", "Creciente", "Cuarto creciente", "Gibosa creciente", "Luna llena", "Gibosa menguante", "Cuarto menguante", "Menguante"]
                    : ["New moon", "Waxing crescent", "First quarter", "Waxing gibbous", "Full moon", "Waning gibbous", "Last quarter", "Waning crescent"];
                var ink = Hex("e6f7a0");
                float right = W - 22, room = W - 180;
                c.Text(Black, Upper(names[phase]), right, 40, 11, new Color(ink, 0.75f), HorizontalAlignment.Right, room, 0.1f);
                if (Date)
                    c.Text(Condensed, ShortDate, right, 72, 40, ink, HorizontalAlignment.Right, room);
                var left = TimeSpan.FromDays(1) - now.TimeOfDay;
                c.Text(Black, T($"Medianoche en {(int)left.TotalHours} h {left.Minutes} min", $"Midnight in {(int)left.TotalHours} h {left.Minutes} min"),
                    right, 104, 13, new Color(ink, 0.85f), HorizontalAlignment.Right, room);
                return;
            }
            case 2:
            {
                // The tower with its clock on top; at midnight the windows shine brighter.
                float shine = now.Hour == 0 ? 0.95f : 0.55f;
                void Tower(float x, float w, float top, float r)
                {
                    c.Poly(Hex("0d1612"), x - w / 2, 169, x - w / 2, top + 40, x - w / 2 + 6, top + 30, x - w / 2 + 6, top, x, top - 26,
                        x + w / 2 - 6, top, x + w / 2 - 6, top + 30, x + w / 2, top + 40, x + w / 2, 169);
                    for (int index = 0; index < 5; index++)
                    {
                        float flicker = motion > 0 ? 0.85f + 0.15f * Mathf.Sin(motion * 2 + index * 1.7f) : 1;
                        c.Rect(x - w / 2 + 8 + index * (w - 16) / 5, top + 78 + index % 2 * 14, 4, 9, Hex("cfe86a", shine * flicker));
                    }
                    c.Circle(x, top + 22, r + 3, Hex("3a4a2a"));
                    c.Circle(x, top + 22, r, Hex("e9e3c8"));
                    Ticks(x, top + 22, r - 4, r - 1, 12, hand, 1.6f);
                    Hand(x, top + 22, HourAngle, r * 0.5f, 0, 2.6f, hand);
                    Hand(x, top + 22, MinuteAngle, r * 0.78f, 0, 1.8f, hand);
                    if (SecondHand)
                        Hand(x, top + 22, SecondAngle, r * 0.84f, 4, 0.8f, second);
                    c.Circle(x, top + 22, 2, hand);
                }
                c.Fill(Hex("08100a"));
                if (!Wide)
                {
                    c.Glow(84, 50, 110, 110, Hex("2b4a20"));
                    c.Glow(84, 46, 60, 60, Hex("cfe86a", 0.08f));
                    Tower(84, 96, 34, 30);
                    return;
                }
                c.Glow(96, 50, 200, 140, Hex("2b4a20"));
                c.Glow(96, 40, 70, 70, Hex("cfe86a", 0.08f));
                City(W, 160, Hex("0d1612"), 5);
                Tower(96, 104, 32, 32);
                var cream = Hex("e9e3c8");
                float room = Room(178, 20);
                if (Date)
                    c.Text(Black, Upper($"{DayName} {now.Day} {MonthShort}"), 178, 42, 11, Hex("cfe86a"), maxWidth: room, spacing: 0.1f);
                c.Text(Condensed, HourMinute, 178, 72, 38, cream, maxWidth: room);
                c.Round(178, 96, room, 6, 3, Hex("cfe86a", 0.18f));
                c.Round(178, 96, room * DayFraction, 6, 3, Hex("cfe86a"));
                c.Text(Black, T($"{Mathf.RoundToInt(DayFraction * 100)} % del día · la torre se ilumina a las 0:00",
                    $"{Mathf.RoundToInt(DayFraction * 100)} % of the day · the tower lights up at 0:00"), 178, 116, 12, new Color(cream, 0.8f), maxWidth: room);
                return;
            }
            case 3:
            {
                void Bubbles(float width)
                {
                    for (int index = 0; index < 8; index++)
                    {
                        float y = 70 + Random(index, 32) * 90 - (motion > 0 ? (motion * 8 + index * 20) % 90 : 0);
                        if (y < 10)
                            y += 90;
                        c.Outline(Random(index, 31) * width, y, 1.5f + Random(index, 33) * 3, 1, Hex("bfe8ff", 0.7f));
                    }
                }
                void Dial(float cx, float r)
                {
                    c.Circle(cx, Y, r, new Color(1, 1, 1, 0.08f));
                    c.Outline(cx, Y, r, 1.6f, Hex("e8f6ff"));
                    Ticks(cx, Y, r - 8, r - 3, 12, Hex("e8f6ff"), 2);
                    Numbers(cx, Y, r - 17, Arabic, Light, 10, Hex("e8f6ff"), 3);
                    Hand(cx, Y, HourAngle, r * 0.5f, 0, 3.4f, hand);
                    Hand(cx, Y, MinuteAngle, r * 0.78f, 0, 2, hand);
                    if (SecondHand)
                        Hand(cx, Y, SecondAngle, r * 0.84f, 10, 1, second);
                    c.Circle(cx, Y, 3, hand);
                }
                c.Vertical(Hex("1d6fd0"), Hex("0a2f6b"));
                Waves(W, 26, new Color(1, 1, 1, 0.08f), motion * 0.8f);
                Waves(W, Wide ? 128 : 120, Hex("0a2a5e"), 1 + motion * 1.2f);
                bool water = Theme.Enabled("water");
                if (water)
                    Bubbles(W);
                Dial(84, 66);
                if (!Wide)
                    return;
                c.Text(Light, HourMinute, 182, 62, 44, Hex("e8f6ff"), maxWidth: Room(182));
                if (Date)
                    c.Text(Black, Upper($"{DayShort} {now.Day} {MonthShort}"), 182, 96, 13, Hex("e8f6ff"), maxWidth: Room(182), spacing: 0.1f);
                return;
            }
            default:
            {
                void Stripes(float width)
                {
                    float shift = motion > 0 ? Mathf.Sin(motion * 0.6f) * 6 : 0;
                    c.Poly(Hex("2f7bff", 0.55f), width * 0.35f + shift, -1, width * 0.55f + shift, -1, width * 0.3f + shift, 169, width * 0.1f + shift, 169);
                    c.Poly(Hex("8fc2ff", 0.5f), width * 0.62f - shift, -1, width * 0.68f - shift, -1, width * 0.43f - shift, 169, width * 0.37f - shift, 169);
                }
                void Dial(float cx, float r)
                {
                    c.Circle(cx, Y, r, Hex("f4f7ff"));
                    c.Outline(cx, Y, r, 4, hand);
                    Ticks(cx, Y, r - 8, r - 3, 60, hand, 1, 5);
                    Numbers(cx, Y, r - 18, Arabic, Condensed, 14, hand, 3);
                    for (int index = 0; index < 12; index++)
                        if (index % 3 != 0)
                        {
                            var a = Pol(cx, Y, r - 12, index * 30);
                            var b = Pol(cx, Y, r - 3, index * 30);
                            c.Stroke(a.X, a.Y, b.X, b.Y, 3, hand);
                        }
                    Shape(cx, Y, HourAngle, hand, [new(-4, 8), new(-4, -r * 0.44f), new(0, -r * 0.52f), new(4, -r * 0.44f), new(4, 8)]);
                    Shape(cx, Y, MinuteAngle, hand, [new(-3, 8), new(-3, -r * 0.74f), new(0, -r * 0.82f), new(3, -r * 0.74f), new(3, 8)]);
                    if (SecondHand)
                        Hand(cx, Y, SecondAngle, r * 0.84f, 12, 1.4f, second);
                    c.Circle(cx, Y, 4, second);
                }
                c.Fill(Hex("1043c8"));
                Stripes(W);
                if (!Wide)
                {
                    Dial(84, 64);
                    if (Date)
                    {
                        c.Turn(-6, 40, 154);
                        Pill(Condensed, Upper($"{DayShort} {now.Day}"), 10, 154, 12, White, Hex("0b1c55"), 8, 2, radius: 0, spacing: 0.08f);
                        c.Straight();
                    }
                    return;
                }
                Dial(84, 66);
                float right = W - 22;
                c.Text(Condensed, now.ToString("dd/MM", culture), right, 58, 58, White, HorizontalAlignment.Right, Room(176, 22));
                if (Date)
                {
                    c.Turn(-6, right - 60, 108);
                    Pill(Condensed, Upper(DayName), right, 108, 15, Hex("0b1c55"), White, 12, 3, HorizontalAlignment.Right, 0.12f, radius: 0);
                    c.Straight();
                }
                return;
            }
        }
    }

    /// <summary>A soft halo for the moon dial, drawn before it.</summary>
    private void MoonDisc(float cx, float cy, float r) => c.Circle(cx, cy, r + 2, Hex("1d2a10", 0.4f));

    private void Fog()
    {
        Color hand = ThemeHand, second = ThemeSecond;
        float motion = ThemeMotion ? Motion : 0;
        bool numbers = Theme.Enabled("numbers");
        switch (Design)
        {
            case 1:
            {
                void Grid(float width)
                {
                    float pulse = motion > 0 ? 0.65f + 0.2f * Mathf.Sin(motion * 0.9f) : 0.8f;
                    for (float k = -168; k < width + 168; k += 20)
                    {
                        c.Line(k, 0, k + 168, 168, 2, Hex("5b2016", pulse));
                        c.Line(k + 168, 0, k, 168, 2, Hex("5b2016", pulse));
                    }
                }
                void Dial(float cx, float r)
                {
                    c.Circle(cx, Y, r, Hex("2a0c08"));
                    for (int index = 0; index < 24; index++)
                        ArcDegrees(cx, Y, r, index * 15, index * 15 + (index % 2 == 0 ? 10 : 6), 5, Hex("8a3a22"));
                    Ticks(cx, Y, r - 12, r - 5, 12, Hex("e9c9a8"), 2.4f);
                    if (numbers)
                        Numbers(cx, Y, r - 20, Quarters, Typewriter, 12, Hex("e9c9a8"));
                    float rust = motion > 0 ? 0.45f + 0.2f * Mathf.Sin(motion * 1.3f) : 0.6f;
                    c.Circle(cx + 14, 70, 7, Hex("5b2016", rust));
                    c.Circle(cx - 20, 104, 5, Hex("5b2016", rust * 0.85f));
                    Shape(cx, Y, HourAngle, hand, [new(-3, 6), new(-2, -r * 0.46f), new(2, -r * 0.46f), new(3, 6)]);
                    Shape(cx, Y, MinuteAngle, hand, [new(-2, 6), new(-1.2f, -r * 0.72f), new(1.2f, -r * 0.72f), new(2, 6)]);
                    if (SecondHand)
                        Hand(cx, Y, SecondAngle, r * 0.8f, 8, 1, second);
                    c.Circle(cx, Y, 3, Hex("8a3a22"));
                }
                c.Fill(Hex("1a0605"));
                c.Glow(Wide ? 94 : 84, 84, Wide ? 200 : 110, 120, Hex("7a2a16"));
                Grid(W);
                Dial(84, 66);
                if (!Wide)
                    return;
                var shadow = new Color(0, 0, 0, 0.8f);
                c.Text(Typewriter, HourMinute, 176, 66, 40, Hex("e9c9a8"), maxWidth: Room(176), shadow: shadow, shadowOffset: new Vector2(1, 2));
                if (Date)
                    c.Text(Typewriter, ShortDate, 176, 100, 15, Hex("e9c9a8"), maxWidth: Room(176), spacing: 0.08f, shadow: shadow, shadowOffset: new Vector2(1, 2));
                return;
            }
            case 2:
            {
                int beam = Theme.Choice("beam", 1, 2), size = Theme.Choice("beamSize", 1, 2);
                void Dial(float cx, float r, Vector2 light)
                {
                    c.Fill(Hex("050505"));
                    // The dial is only seen where the beam falls: a few soft circles of light.
                    float reach = 46 + size * 16;
                    c.Circle(cx, Y, r, Hex("181612"));
                    c.Glow(light.X, light.Y, reach, reach, Hex("e8e2cc", 0.55f + beam * 0.15f));
                    float strength = 0.4f + beam * 0.2f;
                    for (int index = 0; index < 60; index++)
                    {
                        var a = Pol(cx, Y, r - (index % 5 == 0 ? 11 : 7), index * 6);
                        var b = Pol(cx, Y, r - 2, index * 6);
                        float lit = Mathf.Clamp(1 - (a - light).Length() / reach, 0, 1) * strength;
                        if (lit > 0.02f)
                            c.Stroke(a.X, a.Y, b.X, b.Y, index % 5 == 0 ? 2.6f : 0.8f, new Color(Hex("222222"), lit * 2));
                    }
                    if (numbers)
                        for (int index = 0; index < 12; index++)
                        {
                            var at = Pol(cx, Y, r - 20, index * 30);
                            float lit = Mathf.Clamp(1 - (at - light).Length() / reach, 0, 1) * strength * 2;
                            if (lit > 0.02f)
                                c.Text(Black, Arabic[index], at.X, at.Y, 11, new Color(Hex("222222"), lit), HorizontalAlignment.Center);
                        }
                    Hand(cx, Y, HourAngle, r * 0.5f, 6, 4, new Color(hand, 0.9f));
                    Hand(cx, Y, MinuteAngle, r * 0.76f, 6, 2.6f, new Color(hand, 0.9f));
                    if (SecondHand)
                        Hand(cx, Y, SecondAngle, r * 0.8f, 8, 1, second);
                    c.Circle(cx, Y, 3, hand);
                }
                float drift = motion > 0 ? motion * 0.35f : 0;
                if (!Wide)
                {
                    Dial(84, 72, new Vector2(66 + Mathf.Sin(drift) * 18, 64 + Mathf.Cos(drift * 1.3f) * 14));
                    return;
                }
                Dial(84, 70, new Vector2(68 + Mathf.Sin(drift) * 18, 76 + Mathf.Cos(drift * 1.3f) * 14));
                var cream = Hex("fff8e2");
                float right = W - 24;
                if (Date)
                    c.Text(Black, ShortDate, right, 58, 15, new Color(cream, 0.75f), HorizontalAlignment.Right, Room(), 0.18f);
                // The battery runs down through the day.
                int bars = 4 - Mathf.Clamp(Mathf.FloorToInt(DayFraction * 4), 0, 3);
                for (int index = 0; index < 4; index++)
                    c.Round(right - (4 - index) * 16 + 4, 88, 12, 18, 2, index < bars ? cream : new Color(cream, 0.15f));
                c.Text(Black, T("PILA", "BATTERY"), right - 70, 97, 11, new Color(cream, 0.6f), HorizontalAlignment.Right);
                return;
            }
            case 3:
            {
                int glow = Theme.Choice("glow", 1, 2);
                void Box(float x, float s)
                {
                    float pulse = motion > 0 ? 0.9f + 0.1f * Mathf.Sin(motion * 2.4f) : 1;
                    c.Glow(x + s / 2, Y, s * 0.9f, s * 0.9f, Hex("ff2020", (0.08f + glow * 0.07f) * pulse));
                    c.Rect(x, Y - s / 2, s, s, Hex("c4161c"));
                    for (int k = 0; k < 4; k++)
                    {
                        float inset = k * 3 + 1.5f;
                        var line = new Color(0, 0, 0, 0.16f - k * 0.035f);
                        c.PolyLine(line, 3, new(x + inset, Y - s / 2 + inset), new(x + s - inset, Y - s / 2 + inset), new(x + s - inset, Y + s / 2 - inset),
                            new(x + inset, Y + s / 2 - inset), new(x + inset, Y - s / 2 + inset));
                    }
                }
                void Dial(float cx, float r)
                {
                    c.Outline(cx, Y, r, 1.2f, new Color(1, 1, 1, 0.7f));
                    Ticks(cx, Y, r - 7, r, 12, White, 2.4f);
                    Numbers(cx, Y, r - 15, Quarters, Typewriter, 11, White);
                    Hand(cx, Y, HourAngle, r * 0.48f, 0, 3.4f, hand);
                    Hand(cx, Y, MinuteAngle, r * 0.74f, 0, 2.2f, hand);
                    if (SecondHand)
                        Hand(cx, Y, SecondAngle, r * 0.8f, 8, 1, second);
                    c.Circle(cx, Y, 3, hand);
                }
                c.Fill(Hex("0a0303"));
                c.Glow(Wide ? 84 : 84, 84, Wide ? 180 : 110, 110, Hex("3a0606"));
                Box(20, 128);
                Dial(84, 54);
                if (!Wide)
                    return;
                float room = Room(172);
                c.Text(Typewriter, T("¿Guardar la partida?", "Save your game?"), 172, 50, 16, White, maxWidth: room);
                c.Text(Typewriter, T("▸ Sí", "▸ Yes"), 172, 78, 16, White, maxWidth: room);
                c.Text(Typewriter, "  No", 172, 106, 16, new Color(1, 1, 1, 0.55f), maxWidth: room);
                if (Date)
                    c.Text(Typewriter, $"{ShortDate} · {HourMinute}", 172, 132, 12, new Color(1, 1, 1, 0.7f), maxWidth: room);
                return;
            }
            default:
            {
                int mist = Theme.Choice("mist", 1, 2);
                void Post(float x, float cy, float r)
                {
                    c.Rect(x - 3, cy + r, 6, 168 - cy - r, Hex("2f352f"));
                    c.Circle(x, cy, r + 4, Hex("2f352f"));
                    c.Circle(x, cy, r, Hex("dcdcd0"));
                    Ticks(x, cy, r - 5, r - 1, 12, Hex("2f352f"), 1.8f);
                    if (numbers)
                        Numbers(x, cy, r - 12, Arabic, Condensed, 8, Hex("2f352f"), 3);
                    Hand(x, cy, HourAngle, r * 0.5f, 0, 3, hand);
                    Hand(x, cy, MinuteAngle, r * 0.76f, 0, 2, hand);
                    if (SecondHand)
                        Hand(x, cy, SecondAngle, r * 0.8f, 6, 0.9f, second);
                    c.Circle(x, cy, 2.4f, hand);
                }
                void FogLayer(float width, float y, float alpha, float shift)
                {
                    var flat = new List<float> { -1, 169 };
                    for (float x = -1; x <= width + 8; x += 8)
                    {
                        flat.Add(x);
                        flat.Add(y + Mathf.Sin((x + shift) / width * Mathf.Tau) * 7 - 3);
                    }
                    flat.Add(width + 8);
                    flat.Add(169);
                    c.Poly(new Color(Hex("e6eae2"), alpha), [.. flat]);
                }
                c.Vertical(Hex("a7b0a6"), Hex("6f786f"));
                float drift = motion * 6;
                if (!Wide)
                {
                    c.Poly(Hex("59625a", 0.6f), -1, 169, -1, 40, 26, 40, 26, 22, 44, 22, 44, 169);
                    c.Poly(Hex("59625a", 0.6f), 128, 169, 128, 52, 150, 52, 150, 70, 169, 70, 169, 169);
                    Post(84, 70, 44);
                    FogLayer(168, 130, 0.45f + mist * 0.15f, drift);
                    return;
                }
                c.Poly(Hex("59625a", 0.6f), -1, 169, -1, 40, 40, 40, 40, 20, 70, 20, 70, 169);
                c.Poly(Hex("59625a", 0.6f), W - 86, 169, W - 86, 50, W - 56, 50, W - 56, 70, W + 1, 70, W + 1, 169);
                Post(110, 70, 46);
                FogLayer(W, 132, 0.45f + mist * 0.15f, drift);
                float right = W - 28;
                c.Text(Condensed, HourMinute, right, 62, 40, Hex("2f352f"), HorizontalAlignment.Right, Room(170, 28), 0.06f);
                if (Date)
                    c.Text(Condensed, ShortDate, right, 92, 15, Hex("2f352f"), HorizontalAlignment.Right, Room(170, 28), 0.35f);
                return;
            }
        }
    }
}
