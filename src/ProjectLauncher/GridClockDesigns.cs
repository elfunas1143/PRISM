using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The digital clock designs of the Grid in 1 × 1 and 2 × 1 (2026-12-18). Each design is drawn in the units of its
/// mock-up through <see cref="GridClockCanvas"/>; a 2 × 2 widget shows the square layout larger.
/// </summary>
internal sealed partial class GridClockDesigns(GridClock clock, CultureInfo culture, DateTime now, bool reduceMotion, long frame)
{
    private GridClockCanvas c = null!;
    private bool Wide => c.Wide;
    private float W => c.W;
    private static float H => GridClockCanvas.Height;
    private bool Spanish => culture.TwoLetterISOLanguageName == "es";
    private string T(string spanish, string english) => Spanish ? spanish : english;
    private bool Twelve => !clock.Is24Hour(culture);
    /// <summary>Seconds since midnight with fractions, frozen to the second with reduced motion.</summary>
    private float Motion => reduceMotion ? 0 : (float)(now.TimeOfDay.TotalSeconds % 3600);
    private float DayFraction => (float)(now.TimeOfDay.TotalHours / 24);

    public void Draw(Control face, Rect2 area)
    {
        c = new GridClockCanvas(face, area);
        switch (clock.Style)
        {
            case GridClockStyle.Default: Default(); break;
            case GridClockStyle.Minimal: Minimal(); break;
            case GridClockStyle.Flip: Flip(); break;
            case GridClockStyle.Led: Led(); break;
            case GridClockStyle.Circular: Circular(); break;
            case GridClockStyle.Vertical: Vertical(); break;
            case GridClockStyle.DarkHour: DarkHour(); break;
            case GridClockStyle.Fog: Fog(); break;
            case GridClockStyle.Jewel: Jewel(); break;
            case GridClockStyle.DayLine: DayLine(); break;
            case GridClockStyle.Words: Words(); break;
            case GridClockStyle.Station: Station(); break;
            case GridClockStyle.Rings: Rings(); break;
            case GridClockStyle.Terminal: Terminal(); break;
            case GridClockStyle.DualZone: DualZone(); break;
            case GridClockStyle.Hud: Hud(); break;
            case GridClockStyle.Pixel: Pixel(); break;
            case GridClockStyle.Loading: Loading(); break;
            case GridClockStyle.Scoreboard: Scoreboard(); break;
            case GridClockStyle.StickyNote: StickyNote(); break;
            case GridClockStyle.Sky: Sky(); break;
        }
        c.Straight();
    }

    /// <summary>How often the design changes: continuously, every second or every minute.</summary>
    public static long Interval(GridClock clock, bool reduceMotion)
    {
        const long smooth = TimeSpan.TicksPerSecond / 24;
        var theme = clock.Theme is { } kind ? clock.Themes.For(kind) : default;
        bool animated = !reduceMotion && clock.Style switch
        {
            GridClockStyle.Flip or GridClockStyle.Station or GridClockStyle.Loading => true,
            GridClockStyle.DarkHour or GridClockStyle.Fog => theme.Enabled("animation"),
            GridClockStyle.Jewel => theme.SelectedDigital switch
            {
                0 or 3 => theme.Enabled("sparkles"),
                1 or 2 => theme.Enabled("characters"),
                7 => true,
                _ => false
            },
            _ => false
        };
        if (animated)
            return smooth;
        bool seconds = clock.HasSeconds || clock.Style is GridClockStyle.Circular or GridClockStyle.Rings or GridClockStyle.Scoreboard;
        if (clock.Style == GridClockStyle.Terminal && !reduceMotion)
            return TimeSpan.TicksPerSecond / 2;
        return seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
    }

    // ── Text of the time and date ─────────────────────────────────────────────

    private string HourMinute => now.ToString(Twelve ? "hh:mm" : "HH:mm", CultureInfo.InvariantCulture);
    private string Hours => now.ToString(Twelve ? "hh" : "HH", CultureInfo.InvariantCulture);
    private string Minutes => now.ToString("mm", CultureInfo.InvariantCulture);
    private string Seconds => now.ToString("ss", CultureInfo.InvariantCulture);
    private string Period => clock.Period(now, culture);

    private static string Trim(string text) => text.Replace(".", "").Trim();
    private string DayShort => Trim(now.ToString("ddd", culture));
    private string MonthShort => Trim(now.ToString("MMM", culture));
    private string DayName => now.ToString("dddd", culture);
    private string MonthName => now.ToString("MMMM", culture);
    private string Upper(string text) => text.ToUpper(culture);
    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    /// <summary>"MIÉ 16 DIC".</summary>
    private string ShortDate => Upper($"{DayShort} {now.Day} {MonthShort}");
    /// <summary>"miércoles 16 dic".</summary>
    private string MediumDate => $"{DayName} {now.Day} {MonthShort}";
    /// <summary>"16 de diciembre" or "December 16".</summary>
    private string DayAndMonth => Spanish ? $"{now.Day} de {MonthName}" : $"{Capital(MonthName)} {now.Day}";

    private int DayPart => now.Hour < 6 ? 0 : now.Hour < 12 ? 1 : now.Hour < 19 ? 2 : 3;
    private string DayPartName => (Spanish ? new[] { "MADRUGADA", "MAÑANA", "TARDE", "NOCHE" } : new[] { "LATE NIGHT", "MORNING", "AFTERNOON", "EVENING" })[DayPart];

    /// <summary>
    /// The hours and minutes, followed by smaller seconds and AM/PM when they are shown. Returns the width.
    /// </summary>
    private float Time(Font font, float x, float y, float size, Color ink, HorizontalAlignment align = HorizontalAlignment.Left,
        float maxWidth = 0, float spacing = 0, Color? shadow = null, Vector2? offset = null, bool seconds = true, float suffixAlpha = 0.72f,
        Font? suffixFont = null)
    {
        var small = suffixFont ?? font;
        string suffix = (seconds && clock.HasSeconds ? ":" + Seconds : "") + (Period.Length > 0 ? " " + Period : "");
        float suffixSize = size * 0.4f;
        float main = c.Measure(font, HourMinute, size, spacing);
        float tail = suffix.Length > 0 ? c.Measure(small, suffix, suffixSize) + size * 0.04f : 0;
        if (maxWidth > 0 && main + tail > maxWidth)
        {
            float scale = maxWidth / (main + tail);
            size *= scale;
            suffixSize *= scale;
            main *= scale;
            tail *= scale;
        }
        float left = align switch { HorizontalAlignment.Center => x - (main + tail) / 2, HorizontalAlignment.Right => x - main - tail, _ => x };
        c.Text(font, HourMinute, left, y, size, ink, spacing: spacing, shadow: shadow, shadowOffset: offset);
        if (suffix.Length > 0)
        {
            // The suffix shares the baseline of the large digits.
            float lift = (size - suffixSize) * 0.36f;
            c.Text(small, suffix, left + main + size * 0.04f, y + lift, suffixSize, new Color(ink, ink.A * suffixAlpha));
        }
        return main + tail;
    }

    private static Color Hex(string value) => new(value);
    private static Color Hex(string value, float alpha) => new(new Color(value), alpha);

    // ── Fonts available on every Windows 10 and 11 installation ──────────────────────

    private static readonly Dictionary<string, Font> Fonts = [];
    private static Font System(string key, string[] names, int weight, bool italic = false, int stretch = 100)
    {
        if (!Fonts.TryGetValue(key, out var font))
            Fonts[key] = font = new SystemFont { FontNames = names, FontWeight = weight, FontItalic = italic, FontStretch = stretch };
        return font;
    }
    internal static Font Black => System("black", ["Segoe UI Black", "Segoe UI"], 900);
    internal static Font Bold => System("bold", ["Segoe UI"], 700);
    internal static Font Heavy => System("heavy", ["Segoe UI"], 800);
    internal static Font Regular => System("regular", ["Segoe UI"], 400);
    internal static Font Semilight => System("semilight", ["Segoe UI Semilight", "Segoe UI"], 350);
    internal static Font Light => System("light", ["Segoe UI Light", "Segoe UI"], 300);
    internal static Font Serif => System("serif", ["Georgia", "Times New Roman"], 400);
    internal static Font SerifItalic => System("serif-italic", ["Georgia", "Times New Roman"], 400, italic: true);
    internal static Font SerifBold => System("serif-bold", ["Georgia", "Times New Roman"], 700);
    internal static Font Mono => System("mono", ["Consolas", "Courier New"], 700);
    internal static Font MonoRegular => System("mono-regular", ["Consolas", "Courier New"], 400);
    internal static Font Typewriter => System("typewriter", ["Courier New", "Consolas"], 700);
    internal static Font Hand => System("hand", ["Ink Free", "Segoe Print", "Segoe Script"], 700);
    internal static Font Condensed => System("condensed", ["Bahnschrift SemiBold Condensed", "Bahnschrift", "Arial Narrow"], 700, stretch: 75);
    internal static Font Rounded => System("rounded", ["Segoe UI Variable Display", "Segoe UI"], 700);

    private static FontVariation? _slanted;
    /// <summary>The condensed face leaning forward, for the action-game styles.</summary>
    private static Font Slanted => _slanted ??= new FontVariation
    {
        BaseFont = Condensed,
        VariationTransform = new Transform2D(Vector2.Right, new Vector2(-0.18f, 1), Vector2.Zero)
    };

    private static readonly Color White = Colors.White;
}
