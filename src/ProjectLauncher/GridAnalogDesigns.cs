using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The analog clock designs of the Grid in 1 × 1 and 2 × 1 (2026-12-20). Each one is drawn in the units of its mock-up
/// (168 high, 168 or about 376 wide) through <see cref="GridClockCanvas"/>: the dial on the left and, in 2 × 1, something
/// of its own on the right.
/// </summary>
internal sealed partial class GridAnalogDesigns(GridAnalogClock clock, CultureInfo culture, DateTime now, bool reduceMotion)
{
    private GridClockCanvas c = null!;
    private bool Wide => c.Wide;
    private float W => c.W;
    private const float Y = 84;
    private bool Spanish => culture.TwoLetterISOLanguageName == "es";
    private string T(string spanish, string english) => Spanish ? spanish : english;
    /// <summary>The themes keep their own date option.</summary>
    private bool Date => clock.Theme is { } theme ? clock.Themes.For(theme).Enabled("date") : clock.ShowDate;
    private bool SecondHand => clock.ShowSecondHand;
    private bool Sweep => !reduceMotion && clock.ShowSecondHand && clock.Sweep;
    /// <summary>Seconds of the hour with fractions, frozen with reduced motion: drives decorative movement.</summary>
    private float Motion => reduceMotion ? 0 : (float)(now.TimeOfDay.TotalSeconds % 3600);

    private float HourAngle => (now.Hour % 12 + now.Minute / 60f + now.Second / 3600f) * 30;
    private float MinuteAngle => (now.Minute + now.Second / 60f) * 6;
    private float SecondAngle => (now.Second + (Sweep ? now.Millisecond / 1000f : 0)) * 6;

    public void Draw(Control face, Rect2 area)
    {
        c = new GridClockCanvas(face, area);
        switch (clock.Style)
        {
            case GridAnalogStyle.Classic: Classic(); break;
            case GridAnalogStyle.Minimal: Minimal(); break;
            case GridAnalogStyle.Retro: Retro(); break;
            case GridAnalogStyle.Elegant: Elegant(); break;
            case GridAnalogStyle.Skeleton: Skeleton(); break;
            case GridAnalogStyle.Neon: Neon(); break;
            case GridAnalogStyle.Pixel: Pixel(); break;
            case GridAnalogStyle.Terminal: Terminal(); break;
            case GridAnalogStyle.Astronomical: Astronomical(); break;
            case GridAnalogStyle.Steampunk: Steampunk(); break;
            case GridAnalogStyle.Holographic: Holographic(); break;
            case GridAnalogStyle.Glass: Glassy(); break;
            case GridAnalogStyle.DayNight: DayNight(); break;
            case GridAnalogStyle.Phantom: Phantom(); break;
            case GridAnalogStyle.PlayStation: PlayStation(); break;
            case GridAnalogStyle.GameBoy: GameBoy(); break;
            case GridAnalogStyle.DarkHour: DarkHour(); break;
            case GridAnalogStyle.Fog: Fog(); break;
            case GridAnalogStyle.Jewel: Jewel(); break;
            case GridAnalogStyle.WorldClock: WorldClock(); break;
            case GridAnalogStyle.Complications: Complications(); break;
            case GridAnalogStyle.MinutePie: MinutePie(); break;
            case GridAnalogStyle.RotatingRing: RotatingRing(); break;
            case GridAnalogStyle.Orbits: Orbits(); break;
            case GridAnalogStyle.Radar: Radar(); break;
            case GridAnalogStyle.Speedometer: Speedometer(); break;
            case GridAnalogStyle.Runes: Runes(); break;
            case GridAnalogStyle.Vinyl: Vinyl(); break;
            case GridAnalogStyle.Bauhaus: Bauhaus(); break;
            case GridAnalogStyle.PaperCut: PaperCut(); break;
            case GridAnalogStyle.Compass: Compass(); break;
        }
        c.Straight();
    }

    /// <summary>Whether the design moves between seconds: it is then redrawn about 30 times a second while in view.</summary>
    public static bool Animated(GridAnalogClock clock, bool reduceMotion)
    {
        if (reduceMotion)
            return false;
        if (clock.ShowSecondHand && clock.Sweep)
            return true;
        var theme = clock.Theme is { } kind ? clock.Themes.For(kind) : default;
        return clock.Style switch
        {
            GridAnalogStyle.Skeleton or GridAnalogStyle.Steampunk => clock.Toggle("gears"),
            GridAnalogStyle.Neon => clock.Toggle("rgb", false),
            GridAnalogStyle.Terminal => clock.Toggle("flicker", false),
            GridAnalogStyle.Astronomical => clock.Toggle("stars"),
            GridAnalogStyle.Holographic or GridAnalogStyle.Phantom => clock.Toggle("animation"),
            GridAnalogStyle.Radar or GridAnalogStyle.Vinyl => true,
            GridAnalogStyle.DarkHour or GridAnalogStyle.Fog => theme.Enabled("animation"),
            GridAnalogStyle.Jewel => theme.SelectedDigital switch
            {
                0 or 3 => theme.Enabled("sparkles"),
                1 or 2 => theme.Enabled("characters"),
                7 => true,
                _ => false
            },
            _ => false
        };
    }

    // ── Geometry in mock-up units: angles in degrees, clockwise from twelve ──────────────

    private static Vector2 Pol(float cx, float cy, float r, float degrees)
    {
        float angle = Mathf.DegToRad(degrees - 90);
        return new Vector2(cx + r * Mathf.Cos(angle), cy + r * Mathf.Sin(angle));
    }

    private void Ticks(float cx, float cy, float r1, float r2, int count, Color colour, float width, int skip = 0, float offset = 0)
    {
        for (int index = 0; index < count; index++)
        {
            if (skip > 0 && index % skip == 0)
                continue;
            var a = Pol(cx, cy, r1, offset + index * 360f / count);
            var b = Pol(cx, cy, r2, offset + index * 360f / count);
            c.Stroke(a.X, a.Y, b.X, b.Y, width, colour);
        }
    }

    /// <summary>Labels around a circle from twelve o'clock; empty labels are skipped.</summary>
    private void Numbers(float cx, float cy, float r, string[] labels, Font font, float size, Color colour, int every = 1)
    {
        for (int index = 0; index < labels.Length; index++)
        {
            if (index % every != 0 || labels[index].Length == 0)
                continue;
            var at = Pol(cx, cy, r, index * 360f / labels.Length);
            c.Text(font, labels[index], at.X, at.Y, size, colour, HorizontalAlignment.Center);
        }
    }

    /// <summary>A straight hand with round ends and an optional tail behind the centre.</summary>
    private void Hand(float cx, float cy, float degrees, float length, float tail, float width, Color colour)
    {
        var from = Pol(cx, cy, -tail, degrees);
        var to = Pol(cx, cy, length, degrees);
        c.Stroke(from.X, from.Y, to.X, to.Y, width, colour);
    }

    /// <summary>A shape drawn pointing up from the centre (negative y is outwards), turned to an angle.</summary>
    private void Shape(float cx, float cy, float degrees, Color colour, IReadOnlyList<Vector2> points)
    {
        float angle = Mathf.DegToRad(degrees);
        var flat = new float[points.Count * 2];
        for (int index = 0; index < points.Count; index++)
        {
            var turned = points[index].Rotated(angle);
            flat[index * 2] = cx + turned.X;
            flat[index * 2 + 1] = cy + turned.Y;
        }
        c.Poly(colour, flat);
    }

    private void ShapeOutline(float cx, float cy, float degrees, Color colour, float width, IReadOnlyList<Vector2> points)
    {
        float angle = Mathf.DegToRad(degrees);
        var turned = points.Select(point => new Vector2(cx, cy) + point.Rotated(angle)).Append(new Vector2(cx, cy) + points[0].Rotated(angle)).ToArray();
        c.PolyLine(colour, width, turned);
    }

    private static Vector2[] Baton(float length, float width, float tail = 0)
    {
        float half = width / 2;
        var points = new List<Vector2> { new(-half, tail), new(half, tail), new(half, -length + half) };
        for (int step = 1; step < 8; step++)
        {
            float angle = Mathf.Pi * step / 8;
            points.Add(new Vector2(half * Mathf.Cos(angle), -length + half - half * Mathf.Sin(angle)));
        }
        points.Add(new Vector2(-half, -length + half));
        return [.. points];
    }

    private static Vector2[] Leaf(float length, float width)
    {
        var points = new List<Vector2>();
        Cubic(points, new(0, length * 0.18f), new(width, 0), new(width, -length * 0.55f), new(0, -length));
        Cubic(points, new(0, -length), new(-width, -length * 0.55f), new(-width, 0), new(0, length * 0.18f));
        return [.. points];
    }

    private static void Cubic(List<Vector2> points, Vector2 a, Vector2 b, Vector2 c2, Vector2 d)
    {
        for (int step = 0; step < 12; step++)
        {
            float t = step / 12f, u = 1 - t;
            points.Add(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c2 + t * t * t * d);
        }
    }

    private static Vector2[] Dauphine(float length, float width) => [new(0, length * 0.12f), new(width, 0), new(0, -length), new(-width, 0)];

    /// <summary>A plain polygon outline of a gear with its hub.</summary>
    private void Gear(float x, float y, float r, int teeth, Color fill, float rotation, Color hub, float inner = 0.86f, float hubSize = 0.55f)
    {
        var flat = new float[teeth * 4];
        for (int index = 0; index < teeth * 2; index++)
        {
            var at = Pol(x, y, index % 2 == 1 ? r : r * inner, rotation + index * 180f / teeth);
            flat[index * 2] = at.X;
            flat[index * 2 + 1] = at.Y;
        }
        c.Poly(fill, flat);
        c.Circle(x, y, r * hubSize, hub);
    }

    /// <summary>A round plate lit from the upper left, kept inside its circle.</summary>
    private void Disc(float cx, float cy, float r, Color light, Color shade)
    {
        c.Circle(cx, cy, r, shade);
        c.Glow(cx - r * 0.12f, cy - r * 0.18f, r * 0.78f, r * 0.78f, light);
    }

    /// <summary>A filled sector from one angle to another, as a polygon.</summary>
    private void Pie(float cx, float cy, float r, float from, float to, Color colour)
    {
        if (to - from <= 0.01f)
            return;
        int steps = Math.Max(2, (int)((to - from) / 4));
        var flat = new List<float> { cx, cy };
        for (int step = 0; step <= steps; step++)
        {
            var at = Pol(cx, cy, r, from + (to - from) * step / steps);
            flat.Add(at.X);
            flat.Add(at.Y);
        }
        c.Poly(colour, [.. flat]);
    }

    /// <summary>An arc between two angles in degrees.</summary>
    private void ArcDegrees(float cx, float cy, float r, float from, float to, float width, Color colour) =>
        c.Arc(cx, cy, r, from / 360f, to / 360f, width, colour);

    /// <summary>Stars that twinkle when allowed, the same every time for a seed.</summary>
    private void Stars(float width, int count, int seed, bool twinkle)
    {
        for (int index = 0; index < count; index++)
        {
            float alpha = 0.35f + Random(index, seed + 3) * 0.6f;
            if (twinkle)
                alpha *= 0.65f + 0.35f * Mathf.Sin(Motion * (0.8f + Random(index, seed + 4)) + index);
            c.Circle(Random(index, seed) * width, Random(index, seed + 1) * 168, 0.5f + Random(index, seed + 2) * 1.1f, new Color(1, 1, 1, alpha));
        }
    }

    /// <summary>The pseudo-random numbers of the mock-ups, so every widget draws the same stars and buildings.</summary>
    private static float Random(int index, int seed)
    {
        double value = Math.Sin(index * 12.9898 + seed * 78.233) * 43758.5453;
        return (float)(value - Math.Floor(value));
    }

    // ── Text ───────────────────────────────────────────────────────────────────

    private string HourMinute => now.ToString(culture.DateTimeFormat.ShortTimePattern.Contains('H') ? "HH:mm" : "h:mm", CultureInfo.InvariantCulture);
    private static string Trim(string text) => text.Replace(".", "").Trim();
    private string DayShort => Trim(now.ToString("ddd", culture));
    private string MonthShort => Trim(now.ToString("MMM", culture));
    private string DayName => now.ToString("dddd", culture);
    private string MonthName => now.ToString("MMMM", culture);
    private string Upper(string text) => text.ToUpper(culture);
    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    /// <summary>"MIÉ 16 DIC".</summary>
    private string ShortDate => Upper($"{DayShort} {now.Day} {MonthShort}");
    /// <summary>"16 de diciembre" or "December 16".</summary>
    private string DayAndMonth => Spanish ? $"{now.Day} de {MonthName}" : $"{Capital(MonthName)} {now.Day}";
    private int DayPart => now.Hour < 6 ? 0 : now.Hour < 12 ? 1 : now.Hour < 19 ? 2 : 3;
    private string DayPartName => (Spanish ? new[] { "Madrugada", "Mañana", "Tarde", "Noche" } : new[] { "Late night", "Morning", "Afternoon", "Evening" })[DayPart];
    private int WeekOfYear => ISOWeek.GetWeekOfYear(now);
    private float YearFraction => (now.DayOfYear - 1 + (float)now.TimeOfDay.TotalDays) / (DateTime.IsLeapYear(now.Year) ? 366 : 365);
    private float DayFraction => (float)(now.TimeOfDay.TotalHours / 24);
    private string SunText(TimeSpan time) => DateTime.Today.Add(time).ToString(culture.DateTimeFormat.ShortTimePattern.Contains('H') ? "HH:mm" : "h:mm", CultureInfo.InvariantCulture);

    /// <summary>A rounded label; y is its middle. Returns its width.</summary>
    private float Pill(Font font, string text, float x, float y, float size, Color ink, Color fill, float padX = 9, float padY = 4,
        HorizontalAlignment align = HorizontalAlignment.Left, float spacing = 0, float maxWidth = 0, float radius = -1)
    {
        if (maxWidth > 0)
            size = c.Fit(font, text, size, maxWidth - padX * 2, spacing);
        float width = c.Measure(font, text, size, spacing) + padX * 2;
        float height = size * 1.1f + padY * 2;
        float left = align switch { HorizontalAlignment.Center => x - width / 2, HorizontalAlignment.Right => x - width, _ => x };
        c.Round(left, y - height / 2, width, height, radius < 0 ? height / 2 : radius, fill);
        c.Text(font, text, left + padX, y, size, ink, spacing: spacing);
        return width;
    }

    /// <summary>The free space on the right of a 2 × 1 dial.</summary>
    private float Room(float left = 178, float right = 18) => Math.Max(20, W - left - right);

    private static Color Hex(string value) => new(value);
    private static Color Hex(string value, float alpha) => new(new Color(value), alpha);
    private Color Colour(string option, string fallback) => new(clock.Colour(option, fallback));
    private static readonly Color White = Colors.White;

    private static Font Black => GridClockDesigns.Black;
    private static Font Bold => GridClockDesigns.Bold;
    private static Font Heavy => GridClockDesigns.Heavy;
    private static Font Light => GridClockDesigns.Light;
    private static Font Serif => GridClockDesigns.Serif;
    private static Font SerifBold => GridClockDesigns.SerifBold;
    private static Font Mono => GridClockDesigns.Mono;
    private static Font Typewriter => GridClockDesigns.Typewriter;
    private static Font Condensed => GridClockDesigns.Condensed;
    private static Font Rounded => GridClockDesigns.Rounded;

    private static readonly string[] Arabic = ["12", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"];
    private static readonly string[] Roman = ["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"];
    private static readonly string[] Quarters = ["12", "", "", "3", "", "", "6", "", "", "9", "", ""];
}
