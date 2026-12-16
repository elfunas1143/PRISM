using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>Live drawing state for one analog widget. All measurements are proportional to its dial.</summary>
internal sealed partial class GridAnalogFace(GridAnalogClock options, CultureInfo culture, bool reduceMotion, Action? tick, bool preview = false)
{
    private static readonly string[] Roman = ["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"];
    private static readonly string[] Metals = ["ddae58", "c1d1da", "c6805e", "dc9d99"];
    private static readonly string[] Phosphors = ["80ff9b", "ffc26d", "85ccff", "e8f2ff"];
    private static SystemFont? _retroRound;
    private static SystemFont? _retroCondensed;
    private static SystemFont? _serif;
    private DateTime _time = DateTime.Now;
    private long _frame;

    public bool Glass => options.Style == GridAnalogStyle.Glass;
    public bool Transparent => Glass || options.Style == GridAnalogStyle.Holographic;
    public bool Radio => options.Theme is { } theme && options.Themes.For(theme).Radio;
    public bool CharacterArt => options.Style == GridAnalogStyle.Jewel && options.Themes.For(GridClockTheme.Jewel).Selected is 1 or 2;
    public float Blur => options.Choice("blur", 2, 3) * 0.85f;
    public float GlassAlpha => 1 - options.Choice("opacity", 3, 5) * 0.2f;
    public Color GlassColour => Colour("face", "d8edff");
    private bool Sweep => !reduceMotion && options.ShowSecondHand && options.Sweep;

    public bool Tick()
    {
        var now = DateTime.Now;
        long elapsedSeconds = now.Ticks / TimeSpan.TicksPerSecond - _time.Ticks / TimeSpan.TicksPerSecond;
        if (options.TickSound && elapsedSeconds == 1)
            tick?.Invoke();
        _time = now;
        // Throttle decorative drawing to 30 Hz while leaving the hands synchronized to wall time.
        long frame = now.Ticks / (TimeSpan.TicksPerSecond / 30);
        if (elapsedSeconds == 0 && (frame == _frame || reduceMotion || !Animated()))
            return false;
        _frame = frame;
        return true;
    }

    private bool Animated() => Sweep || (options.Style switch
    {
        GridAnalogStyle.Skeleton => options.Toggle("gears"),
        GridAnalogStyle.Neon => options.Toggle("rgb", false),
        GridAnalogStyle.Terminal => options.Toggle("flicker", false),
        GridAnalogStyle.Astronomical => options.Toggle("stars"),
        GridAnalogStyle.Steampunk => options.Toggle("gears") || options.Toggle("steam", false),
        GridAnalogStyle.Holographic or GridAnalogStyle.Phantom => options.Toggle("animation"),
        GridAnalogStyle.PlayStation => options.Choice("design", 0, 4) is 2 or 3 && options.Toggle("animation"),
        GridAnalogStyle.GameBoy => options.Toggle("ghost", false) && options.ShowSecondHand,
        _ => options.Theme is { } theme && AnimatedTheme(options.Themes.For(theme))
    });

    private bool AnimatedTheme(GridClockThemeOptions theme) =>
        GridClockThemeArt.IsAnimated(theme, preview ? theme.Selected : theme.Variant(_time), analog: true);

    public void Draw(Control face, Rect2 area, Font font)
    {
        if (options.Theme is { } theme)
        {
            DrawTheme(face, area, font, options.Themes.For(theme));
            return;
        }
        var dial = new Dial(face, area, font);
        float animation = reduceMotion ? 0 : (float)(_time.TimeOfDay.TotalSeconds % 3600);
        Color ink;
        Color second;
        float weight = 0.052f;
        float glow = 0;
        bool pointed = false;
        switch (options.Style)
        {
            case GridAnalogStyle.Classic:
                ink = Colour("hand", "131313");
                second = Colour("second", "b62534");
                dial.Plate(Colour("face", "ffffff"), Colour("frame", "b3bac3"), options.Toggle("rim") ? 0.031f : 0);
                dial.Scale(Colors.Black, options.Choice("numbers", 0, 1) == 1 ? Roman : Arabic,
                    minutes: true, font: options.Choice("numbers", 0, 1) == 1 ? Serif : null);
                break;
            case GridAnalogStyle.Minimal:
                ink = second = Colour("hand", "17191b");
                dial.Plate(Colour("face", "ffffff"));
                if (options.Toggle("ticks"))
                    dial.Scale(Colour("marks", "777c85"));
                weight = 0.023f + options.Choice("weight", 1, 2) * 0.015f;
                break;
            case GridAnalogStyle.Retro:
                ink = new Color("38251e");
                second = new Color("a54b32");
                Color plastic = Colour("frame", "b74e25");
                dial.Plate(Colour("face", "f4dfb0"), plastic, 0.13f, true);
                if (options.Toggle("patina"))
                    dial.Patina(new Color("795339"), 1);
                Font retro = options.Choice("font", 0, 2) switch
                {
                    1 => _retroCondensed ??= new SystemFont { FontNames = ["Impact", "Arial Narrow"], FontWeight = 700 },
                    2 => Serif,
                    _ => _retroRound ??= new SystemFont { FontNames = ["Cooper Black", "Arial Rounded MT Bold", "Georgia"], FontWeight = 800 }
                };
                dial.Scale(ink, Arabic, font: retro, numeralsSize: 0.29f);
                weight = 0.090f;
                break;
            case GridAnalogStyle.Elegant:
                ink = new Color(Metals[options.Choice("metal", 0, 3)]);
                second = ink.Lightened(0.45f);
                bool polish = options.Toggle("reflections");
                dial.Plate(Colour("face", "151317"), ink, 0.078f, polish);
                dial.Arc(0.84f, 0, 1, new Color(ink, 0.43f), 0.012f);
                dial.Scale(ink, Roman, font: Serif);
                if (options.ShowDate)
                    dial.Date(_time.ToString("dd", CultureInfo.InvariantCulture), new Vector2(0.42f, 0), ink, new Color("14131a"));
                pointed = true;
                break;
            case GridAnalogStyle.Skeleton:
                ink = Colour("hand", "f4ede0");
                second = ink.Lightened(0.35f);
                Color metal = new(Metals[options.Choice("metal", 0, 2)]);
                dial.Plate(Colour("face", "292417"), metal.Darkened(0.24f), 0.063f, true);
                dial.Mechanism(metal, options.Toggle("gears") ? animation : 0);
                dial.Scale(metal, null, minutes: true);
                break;
            case GridAnalogStyle.Neon:
                ink = options.Toggle("rgb", false) ? Color.FromHsv((animation / 18 + Colour("neon", "51e9fc").H) % 1, 0.69f, 1)
                    : Colour("neon", "51e9fc");
                second = ink.Lightened(0.36f);
                glow = 0.035f + options.Choice("glow", 1, 2) * 0.040f;
                dial.Plate(new Color("070811"));
                dial.Arc(0.91f, 0, 1, new Color(ink, 0.13f), glow);
                dial.Arc(0.91f, 0, 1, new Color(ink, 0.7f), 0.014f);
                dial.Scale(ink, options.Toggle("numbers", false) ? Arabic : null, glow: glow);
                weight = 0.037f;
                break;
            case GridAnalogStyle.Pixel:
            case GridAnalogStyle.GameBoy:
                DrawPixel(dial, animation);
                return;
            case GridAnalogStyle.Terminal:
                ink = new Color(Phosphors[options.Choice("phosphor", 0, 3)]);
                second = ink.Lightened(0.24f);
                glow = 0.018f + options.Choice("glow", 1, 2) * 0.023f;
                dial.Plate(ink.Darkened(0.935f), ink.Darkened(0.62f), 0.07f);
                dial.Arc(0.86f, 0, 1, new Color(ink, 0.27f), 0.014f);
                dial.Scale(ink, Arabic, true, Mono, 0.20f, glow * 0.5f);
                dial.Label("CHRONO", new Vector2(0, -0.40f), 0.29f, 0.085f, new Color(ink, 0.71f), Mono);
                break;
            case GridAnalogStyle.Astronomical:
                ink = Colour("hand", "f1cb7c");
                second = ink.Lightened(0.35f);
                Color night = new("0a1a3d");
                if (options.Toggle("daycolour", false))
                {
                    float sun = Mathf.Max(0, Mathf.Sin((float)(_time.TimeOfDay.TotalHours - 6) * Mathf.Tau / 24));
                    night = night.Lerp(new Color("255480"), sun * 0.85f);
                }
                dial.Plate(night, new Color("494974"), 0.053f);
                dial.Stars(0.86f, options.Toggle("stars") ? animation : 0, 1);
                if (options.Toggle("constellations"))
                    dial.Constellations(new Color("8faee1"));
                if (options.Toggle("moon"))
                    dial.Moon(new Vector2(0, 0.35f), 0.17f, MoonPhase(_time), night.Darkened(0.35f));
                dial.Scale(new Color("f2d6a0"), Roman, font: Serif, numeralsSize: 0.19f);
                pointed = true;
                break;
            case GridAnalogStyle.Steampunk:
                string[] materials = ["b9754d", "a88758", "c5a654", "81878d"];
                Color rim = new(materials[options.Choice("metal", 0, 3)]);
                ink = new Color("3b251f");
                second = new Color("832e29");
                int age = options.Choice("age", 1, 2);
                dial.Plate(new Color("f8dfab").Darkened(age * 0.11f), rim, 0.12f, true);
                dial.Patina(new Color("573a26"), age);
                for (int index = 0; index < 8; index++)
                    dial.Rivet(Direction(index / 8f + 0.06f) * 0.94f, rim);
                float gearTime = options.Toggle("gears") ? animation : 0;
                dial.Gear(new Vector2(0, 0.29f), 0.24f, 12, gearTime * 0.30f, rim.Darkened(0.27f));
                dial.Gear(new Vector2(0.31f, 0.27f), 0.12f, 8, -gearTime * 0.45f, rim);
                if (options.Toggle("steam", false))
                    dial.Steam(animation);
                dial.Scale(ink, Roman, font: Serif);
                pointed = true;
                break;
            case GridAnalogStyle.Holographic:
                ink = Colour("main", "69eeff");
                second = Colour("accent", "a08bff");
                dial.Face.DrawRect(dial.Area, new Color(new Color("0b1221"), 1 - options.Choice("opacity", 2, 5) * 0.2f));
                dial.Hologram(ink, second, options.Toggle("animation") ? animation : 0);
                if (options.Toggle("digital"))
                    dial.Label(_time.ToString("HH:mm", CultureInfo.InvariantCulture), new Vector2(0, 0.35f), 0.65f, 0.19f, ink, Mono);
                glow = 0.033f;
                weight = 0.036f;
                break;
            case GridAnalogStyle.Glass:
                ink = Colour("hand", "283d67");
                second = ink.Lightened(0.25f);
                dial.Arc(0.979f, 0, 1, new Color(Colors.White, 0.67f), 0.024f);
                if (options.Toggle("reflections"))
                {
                    dial.Arc(0.914f, -0.19f, 0.20f, new Color(Colors.White, 0.72f), 0.039f);
                    dial.Arc(0.916f, 0.38f, 0.20f, new Color(Colors.White, 0.26f), 0.015f);
                }
                dial.Scale(new Color(ink, 0.68f));
                weight = 0.034f;
                break;
            case GridAnalogStyle.DayNight:
                DrawSky(dial, animation);
                return;
            case GridAnalogStyle.Phantom:
                ink = Colors.White;
                second = Colour("main", "e21a38").Lightened(0.33f);
                dial.Phantom(Colour("main", "e21a38"), options.Toggle("collage"), options.Toggle("animation") ? animation : 0);
                if (options.ShowDate)
                    dial.AngledDate(_time.ToString("ddd d", culture).ToUpper(culture), Colour("main", "e21a38"));
                pointed = true;
                weight = 0.076f;
                break;
            case GridAnalogStyle.PlayStation:
                ink = dial.PlayStation(options.Choice("design", 0, 4), options.Toggle("colour"), options.Toggle("logo"),
                    options.Toggle("animation") ? animation : 0);
                second = new Color("4687e8");
                weight = 0.038f;
                break;
            default:
                return;
        }
        DrawHands(dial, ink, second, weight, glow, pointed, options.Style == GridAnalogStyle.Elegant && options.Toggle("reflections"));
        if (options.Style == GridAnalogStyle.Terminal)
            dial.Screen(options.Toggle("scan"), options.Toggle("flicker", false) && !reduceMotion ? animation : 0);
        if (options.Style == GridAnalogStyle.Phantom && options.Toggle("mask"))
            dial.Mask(Colour("main", "e21a38"));
    }

    private static readonly string[] Arabic = ["12", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"];
    private static Font Serif => _serif ??= new SystemFont { FontNames = ["Georgia", "Times New Roman"], FontWeight = 700 };
    private static Font Mono => GridClockFace.Monospace;
    private Color Colour(string key, string fallback) => new(options.Colour(key, fallback));
    private float Seconds => _time.Second + (Sweep ? (float)_time.Millisecond / 1000 : 0);
    private static Vector2 Direction(float turn) => Vector2.FromAngle(Mathf.Tau * turn - Mathf.Pi / 2);

    private void DrawHands(Dial dial, Color ink, Color second, float weight, float glow, bool pointed, bool polished)
    {
        dial.Hand((_time.Hour + _time.Minute / 60f) / 12, 0.49f, weight * 1.28f, ink, glow, pointed, polished);
        dial.Hand((_time.Minute + Seconds / 60f) / 60, 0.67f, weight, ink, glow, pointed, polished);
        if (options.ShowSecondHand)
            dial.Hand(Seconds / 60, 0.77f, Mathf.Max(0.015f, weight * 0.43f), second, glow, false, false);
        dial.Circle(Vector2.Zero, Mathf.Max(0.035f, weight * 0.9f), ink);
        dial.Circle(Vector2.Zero, 0.018f, second);
    }

    // Mean lunation referenced to the January 2000 new moon (NASA GSFC lunar phase tables).
    private static float MoonPhase(DateTime time)
    {
        const double lunation = 29.530588;
        var epoch = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        double turns = (time.ToUniversalTime() - epoch).TotalDays / lunation;
        return (float)(turns - Math.Floor(turns));
    }

    private sealed partial class Dial(Control face, Rect2 area, Font font)
    {
        public Control Face { get; } = face;
        public Rect2 Area { get; } = area;
        public Vector2 Center { get; } = area.GetCenter();
        public float Radius { get; } = Mathf.Min(area.Size.X, area.Size.Y) * 0.46f;
        public Vector2 Point(Vector2 point) => Center + point * Radius;

        public void Plate(Color fill, Color? ring = null, float rim = 0, bool polished = false)
        {
            Face.DrawRect(Area, fill.Darkened(fill.Luminance > 0.45f ? 0.13f : 0.24f));
            if (rim > 0 && ring is { } edge)
            {
                Circle(Vector2.Zero, 1, edge.Darkened(0.33f));
                Circle(Vector2.Zero, 0.986f, edge);
                Arc(1 - rim * 0.45f, 0.03f, 0.46f, edge.Darkened(0.21f), rim * 0.45f);
                if (polished)
                    Arc(1 - rim * 0.40f, -0.29f, 0.53f, edge.Lightened(0.56f), rim * 0.27f);
            }
            Circle(Vector2.Zero, 1 - rim, fill);
        }

        public void Circle(Vector2 at, float radius, Color ink) => Face.DrawCircle(Point(at), Radius * radius, ink, antialiased: true);
        public void Arc(float radius, float start, float sweep, Color ink, float width) =>
            Face.DrawArc(Center, Radius * radius, (start - 0.25f) * Mathf.Tau, (start + sweep - 0.25f) * Mathf.Tau,
                Mathf.Max(5, (int)(sweep * 92)), ink, Mathf.Max(1, width * Radius), true);
        public void Line(Vector2 from, Vector2 to, Color ink, float width) =>
            Face.DrawLine(Point(from), Point(to), ink, Mathf.Max(1, Radius * width), true);
        public void Polygon(Color ink, params Vector2[] points) => Face.DrawColoredPolygon(points.Select(Point).ToArray(), ink);
        public void Label(string text, Vector2 at, float width, float size, Color ink, Font? type = null) =>
            GridClockFace.Text(Face, type ?? font, text, Point(at), width * Radius, size * Radius, ink);

        public void Scale(Color ink, string[]? digits = null, bool minutes = false, Font? font = null, float numeralsSize = 0.23f, float glow = 0)
        {
            int count = minutes ? 60 : 12;
            for (int index = 0; index < count; index++)
            {
                bool hour = !minutes || index % 5 == 0;
                var direction = Direction((float)index / count);
                var from = direction * (hour ? 0.81f : 0.88f);
                var to = direction * 0.895f;
                if (glow > 0 && hour)
                    Line(from, to, new Color(ink, 0.25f), glow);
                Line(from, to, hour ? ink : new Color(ink, 0.48f), hour ? 0.025f : 0.011f);
                if (hour && digits is not null)
                    Label(digits[minutes ? index / 5 : index], direction * 0.666f, 0.39f, numeralsSize, ink, font);
            }
        }

        public void Hand(float turn, float length, float width, Color ink, float glow, bool pointed, bool polished)
        {
            var radial = Direction(turn);
            var tangent = radial.Orthogonal() * width * 0.5f;
            if (glow > 0)
            {
                Line(-radial * 0.14f, radial * length, new Color(ink, 0.14f), width + glow * 1.85f);
                Line(-radial * 0.13f, radial * length, new Color(ink, 0.28f), width + glow * 0.92f);
            }
            if (pointed)
                Polygon(ink, -radial * 0.12f, radial * 0.25f - tangent * 1.22f, radial * length, radial * 0.25f + tangent * 1.22f);
            else
                Line(-radial * 0.11f, radial * length, ink, width);
            if (polished)
                Line(radial * 0.09f + tangent * 0.31f, radial * length * 0.77f, ink.Lightened(0.55f), width * 0.23f);
        }

        public void Date(string label, Vector2 at, Color border, Color fill)
        {
            var box = new Rect2(Point(at - new Vector2(0.13f, 0.10f)), new Vector2(0.26f, 0.20f) * Radius);
            Face.DrawRect(box, fill);
            Face.DrawRect(box, border, false, Mathf.Max(1, Radius * 0.013f));
            Label(label, at, 0.22f, 0.16f, border);
        }
    }
}
