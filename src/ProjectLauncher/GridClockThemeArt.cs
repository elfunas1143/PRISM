using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>Original, offline layers for the three themed analog clocks; the digital ones are in GridClockDesigns.</summary>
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

    public void AnalogDate(Font font, CultureInfo culture, Color ink) =>
        Strip(0.50f, 0.65f, 0.39f, now.ToString("d MMM", culture).ToUpper(culture), font, ink);

    private int DayPart => now.Hour < 6 ? 0 : now.Hour < 12 ? 1 : now.Hour < 19 ? 2 : 3;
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
