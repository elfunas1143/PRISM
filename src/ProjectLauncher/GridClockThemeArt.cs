using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>Original, offline layers for the three styles shared by the digital and analog clocks.</summary>
internal sealed partial class GridClockThemeArt(Control face, Rect2 area, GridClockThemeOptions options, DateTime now, int variant, bool reduceMotion,
    bool analogFace = false)
{
    private readonly float _side = Mathf.Min(area.Size.X, area.Size.Y);
    private readonly float _motion = reduceMotion ? 0 : (float)(now.TimeOfDay.TotalSeconds % 1200);
    private float Motion => options.Enabled("animation") ? _motion : 0;
    public Color Jewel => new(options.Choice("palette", 0, 5) switch
    {
        1 => "ad87e6", 2 => "e58fc7", 3 => "739ce6", 4 => "f6ecff", 5 => options.Colour("colour", "9874c8"), _ => "9b69de"
    });

    public static string HandColour(GridClockTheme theme, int design) => (theme, design) switch
    {
        (GridClockTheme.DarkHour, 1) => "d6f5ae",
        (GridClockTheme.DarkHour, 2) => "d5b978",
        (GridClockTheme.Fog, 0) => "131c19",
        (GridClockTheme.Fog, 1) => "e3d5aa",
        (GridClockTheme.Jewel, 1 or 2) => "50317d",
        _ => "f7f5ff"
    };

    public static string SecondColour(GridClockTheme theme, int design) => (theme, design) switch
    {
        (GridClockTheme.Fog, 3) => "4e1014",
        (GridClockTheme.Fog, _) => "a84843",
        (GridClockTheme.Jewel, 1 or 2) => "8357a9",
        (GridClockTheme.Jewel, _) => "cf9bfa",
        _ => "89e8ff"
    };

    public static bool IsAnimated(GridClockThemeOptions state, int design, bool analog = false) => state.Theme switch
    {
        GridClockTheme.DarkHour => state.Enabled("animation"),
        GridClockTheme.Fog => state.Enabled("animation") && (design == 0 || design >= 2 || state.Enabled("flicker", false) || state.Enabled("film")),
        _ => state.Enabled("sparkles") || (analog && state.Enabled("reflections")) || (design is 1 or 2 && state.Enabled("characters"))
    };
    private bool Reflects => analogFace ? options.Enabled("reflections") : options.Enabled("sparkles");

    public void Background(bool analog)
    {
        switch (options.Theme)
        {
            case GridClockTheme.DarkHour:
                DarkBackground(analog);
                break;
            case GridClockTheme.Fog:
                FogBackground(analog);
                break;
            case GridClockTheme.Jewel:
                JewelBackground();
                break;
        }
    }

    public void Digital(Font font, CultureInfo culture, string digits, string period)
    {
        Background(false);
        string date = now.ToString("ddd d MMM", culture).Trim().ToUpper(culture);
        bool showDate = options.Enabled("date");
        bool spanish = culture.TwoLetterISOLanguageName == "es";
        if (options.Theme == GridClockTheme.DarkHour && variant == 2)
        {
            Calendar(font, culture, digits, period, showDate, spanish);
            return;
        }
        var ink = new Color(options.Theme switch
        {
            GridClockTheme.DarkHour when variant == 1 => "deffc6",
            GridClockTheme.Fog when variant == 1 => "fff0cd",
            GridClockTheme.Jewel when variant is 1 or 2 => "422662",
            _ => "fffaff"
        });
        Font type = options.Theme switch
        {
            GridClockTheme.DarkHour => variant == 0 ? Slant : variant == 3 ? Light : Serif,
            GridClockTheme.Fog => variant == 3 ? GridClockFace.Monospace : Serif,
            GridClockTheme.Jewel when variant == 3 => Light,
            _ => font
        };
        float x = 0.5f;
        bool showPeriod = period.Length > 0;
        float y = showPeriod ? (showDate ? 0.40f : 0.44f) : (showDate ? 0.43f : 0.49f);
        float width = 0.85f;
        float size = 0.32f;
        bool savePoint = options.Theme == GridClockTheme.Fog && variant == 3;
        if (savePoint)
            width = SaveWidth() * 0.86f;
        if (options.Theme == GridClockTheme.Jewel && variant == 1)
        {
            Bijou(new Vector2(0.245f, 0.56f), 0.34f);
            x = 0.71f;
            width = 0.49f;
            size = 0.28f;
        }
        if (options.Theme == GridClockTheme.Jewel && variant == 2)
        {
            y = showPeriod ? 0.29f : 0.31f;
            Rounded(new Rect2(0.07f, 0.12f, 0.86f, 0.76f), new Color("f2e6ff"), 0.10f);
            int count = 1 + options.Choice("pebbles", 2, 7);
            for (int index = 0; index < count; index++)
                Pebble(new Vector2((index + 1f) / (count + 1), 0.75f), Mathf.Min(0.12f, area.Size.X / _side * 0.84f / count), index);
        }
        bool softGlow = options.Theme == GridClockTheme.Jewel && variant is 0 or 3;
        if (softGlow)
        {
            float halo = 0.12f + options.Choice("glow", 1, 2) * 0.10f;
            Label(type, digits, x, y + 0.012f, width, size, new Color(Jewel.Lightened(0.5f), halo), shadow: false);
        }
        float periodOffset = size * 0.47f + 0.026f;
        float compactBy = 0;
        if (savePoint && showPeriod)
        {
            int fittedSize = GridClockFace.FitText(type, digits, width * area.Size.X, size * _side, out _);
            float fittedOffset = 0.067f + fittedSize / area.Size.Y * 0.40f;
            compactBy = Mathf.Max(0, periodOffset - fittedOffset);
            y += compactBy / 2;
        }
        Time(type, font, digits, period, x, y, width, size, ink, periodOffset - compactBy);
        if (options.Theme == GridClockTheme.Fog && variant < 2)
        {
            int wear = options.Choice("wear", 1, 2);
            for (int index = 0; index < wear * 7; index++)
            {
                var at = new Vector2(x + (Noise(index, 70) - 0.5f) * width * 0.78f, y + (Noise(index, 27) - 0.5f) * size * 0.60f);
                Line(at, at + new Vector2(0.015f * _side / area.Size.X, 0.003f), new Color(0.15f, 0.12f, 0.12f, 0.46f), 0.005f);
            }
        }
        if (showDate)
        {
            bool dateStrip = options.Theme == GridClockTheme.DarkHour && variant == 0;
            // The angled strip extends above the date text and needs more clearance from AM/PM.
            float dateY = y + (showPeriod ? (dateStrip ? 0.32f : 0.285f) - compactBy : 0.184f);
            if (options.Theme == GridClockTheme.Fog && variant == 0)
                date = string.Join("\u2009", date.ToCharArray());
            if (dateStrip)
                Strip(x, dateY, 0.62f, date, font, ink);
            else
                Label(font, date, x, dateY, width, 0.101f, ink);
        }
    }

    public void AnalogDate(Font font, CultureInfo culture, Color ink) =>
        Strip(0.50f, 0.65f, 0.39f, now.ToString("d MMM", culture).ToUpper(culture), font, ink);

    private void Calendar(Font font, CultureInfo culture, string digits, string period, bool date, bool spanish)
    {
        float timeX = date ? 0.718f : 0.50f;
        if (date)
        {
            string calendar = now.ToString(culture.TwoLetterISOLanguageName == "es" ? "dd/MM" : "MM/dd", culture);
            Label(Slant, calendar, 0.255f, 0.435f, 0.39f, 0.34f, new Color("083865"), false);
            Label(font, now.ToString("MMMM", culture).ToUpper(culture), 0.255f, 0.66f, 0.38f, 0.10f, new Color("254f7d"), false);
        }
        bool showPeriod = period.Length > 0;
        Time(Slant, font, digits, period, timeX, showPeriod ? 0.36f : 0.41f,
            date ? 0.47f : 0.80f, 0.29f, Colors.White, periodOffset: 0.162f);
        if (date)
            Label(font, now.ToString("dddd", culture).ToUpper(culture), timeX, showPeriod ? 0.65f : 0.63f, 0.44f, 0.103f, new Color("c3efff"));
        if (options.Enabled("daypart"))
        {
            string[] names = spanish ? ["MADRUGADA", "MAÑANA", "TARDE", "NOCHE"] : ["LATE NIGHT", "MORNING", "AFTERNOON", "EVENING"];
            Strip(0.5f, 0.83f, 0.72f, names[DayPart], font, Colors.White);
        }
    }

    private int DayPart => now.Hour < 6 ? 0 : now.Hour < 12 ? 1 : now.Hour < 19 ? 2 : 3;
    private void Time(Font numberFont, Font labelFont, string digits, string period, float x, float y, float width, float size, Color ink,
        float periodOffset)
    {
        Label(numberFont, digits, x, y, width, size, ink);
        if (period.Length > 0)
            Label(labelFont, period, x, y + periodOffset, width * 0.57f, 0.113f, ink);
    }

    private void Strip(float x, float y, float width, string text, Font font, Color ink)
    {
        float left = x - width / 2;
        float right = x + width / 2;
        Poly(new Color("06192f"), new(left + 0.032f, y - 0.067f), new(right, y - 0.085f),
            new(right - 0.035f, y + 0.065f), new(left, y + 0.079f));
        Label(font, text, x, y, width * 0.83f, 0.101f, ink, false);
    }

    private void Label(Font font, string text, float x, float y, float width, float size, Color ink, bool shadow = true)
    {
        var point = Point(new Vector2(x, y));
        if (shadow && ink.Luminance > 0.28f)
            GridClockFace.Text(face, font, text, center: point + Vector2.One * Mathf.Max(1, _side * 0.008f),
                width: width * area.Size.X, height: size * _side, ink: new Color(0.035f, 0.035f, 0.08f, 0.77f));
        GridClockFace.Text(face, font, text, point, width * area.Size.X, size * _side, ink);
    }

    private void Gradient(Color top, Color bottom) => face.DrawPolygon(
        [area.Position, area.Position + new Vector2(area.Size.X, 0), area.End, area.Position + new Vector2(0, area.Size.Y)], [top, top, bottom, bottom]);
    private void Poly(Color colour, params Vector2[] points) => face.DrawColoredPolygon(points.Select(Point).ToArray(), colour);
    private void Line(Vector2 from, Vector2 to, Color colour, float width) =>
        face.DrawLine(Point(from), Point(to), colour, Mathf.Max(1, width * _side), true);
    private void Circle(Vector2 at, float radius, Color colour, float outline = 0) =>
        face.DrawCircle(Point(at), radius * _side, colour, filled: outline == 0, width: outline > 0 ? outline * _side : -1, antialiased: true);
    private void Rect(Rect2 relative, Color colour) => face.DrawRect(PixelRect(relative), colour);
    private void Rounded(Rect2 relative, Color colour, float radius) =>
        face.DrawStyleBox(GridKit.Box(colour, Mathf.RoundToInt(_side * radius), 0, null, 0, 0), PixelRect(relative));
    private Rect2 PixelRect(Rect2 value) => new(Point(value.Position), value.Size * area.Size);
    private Vector2 Point(Vector2 point) => area.Position + point * area.Size;

    private static float Noise(int index, int salt)
    {
        uint seed = unchecked((uint)(index * 8021 + salt * 52237));
        seed ^= seed >> 16;
        seed = unchecked(seed * 0x45d9f3bu);
        seed ^= seed >> 16;
        return (seed & 65535) / 65535f;
    }

    private static FontVariation? _slant;
    private static SystemFont? _light;
    private static SystemFont? _serif;
    internal static Font Slant => _slant ??= new FontVariation
    {
        BaseFont = new SystemFont { FontNames = ["Arial Black", "Segoe UI"], FontWeight = 900 },
        VariationTransform = new Transform2D(Vector2.Right, new Vector2(-0.19f, 1), Vector2.Zero)
    };
    private static Font Light => _light ??= new SystemFont { FontNames = ["Segoe UI Light", "Segoe UI"], FontWeight = 300 };
    internal static Font Serif => _serif ??= new SystemFont { FontNames = ["Georgia", "Times New Roman"], FontWeight = 700 };
}
