using Godot;
using ProjectLauncher.Core;

/// <summary>What the play time styles that show more than a figure read from the play history (2026-12-20).</summary>
internal sealed record PlayTimeStats(TimeSpan Previous, float[] Days, float[] Activity, TimeSpan Today, TimeSpan AllTime, string? Top, TimeSpan TopTime)
{
    public static readonly PlayTimeStats Empty = new(TimeSpan.Zero, new float[7], new float[175], TimeSpan.Zero, TimeSpan.Zero, null, TimeSpan.Zero);
}

/// <summary>
/// The play time widget (redesigned 2026-12-20): the same face is drawn in the Grid, in the editor and on the Shelf.
/// Every style is drawn in the clock's 168-unit space, as a single cell or a wide 2 × 1 one.
/// </summary>
internal sealed partial class GridPlayTimeFace(GridPlayTime options, (int Width, int Height) size, string title,
    string period, string? game, string hoursHeadline)
{
    private GridClockCanvas c = null!;
    private TimeSpan _time;
    private Texture2D? _picture;
    internal bool HasPicture => _picture is not null;
    public Texture2D? Logo { get; set; }
    public Func<TimeSpan>? Read { get; set; }
    public Func<PlayTimeStats>? Statistics { get; set; }
    public bool Spanish { get; init; } = true;
    private PlayTimeStats _stats = PlayTimeStats.Empty;
    private int Variant => options.Choice("variant", 0, options.Style == PlayTimeStyle.GameBoy ? 4 : 3);
    private bool Wide => c.Wide;
    private float W => c.W;
    private Color Ink => Colour("ink", Defaults(options.Style, Variant).Ink);
    private Color Main => Colour("main", Defaults(options.Style, Variant).Main);
    private Color Secondary => Colour("secondary", Defaults(options.Style, Variant).Secondary);
    private string? Game => options.ShowName ? game : null;
    private Texture2D? Art => options.ShowImage ? _picture : null;

    internal static (string Main, string Secondary, string Ink) Defaults(PlayTimeStyle style, int variant) => (style, variant) switch
    {
        (PlayTimeStyle.Mechanical, _) => ("1d2229", "8a929c", "fff6e4"),
        (PlayTimeStyle.Led, _) => ("0b0a0d", "2a2e37", "ff3b30"),
        (PlayTimeStyle.Flip, _) => ("24232b", "3b3846", "fffdf5"),
        (PlayTimeStyle.ArcadeTicket, _) => ("f3c45f", "35243a", "4a261b"),
        (PlayTimeStyle.Newspaper, _) => ("f3e9d2", "cbb99a", "1f1813"),
        (PlayTimeStyle.GameBoy, 1) => ("c9c7bd", "b5b9a9", "2a322a"),
        (PlayTimeStyle.GameBoy, 2) => ("5f796e", "83dbcf", "173d3f"),
        (PlayTimeStyle.GameBoy, 3) => ("6d4493", "b4c68e", "303b43"),
        (PlayTimeStyle.GameBoy, 4) => ("4f62a0", "a4b7b7", "263850"),
        (PlayTimeStyle.GameBoy, _) => ("c4c0bc", "9bbc0f", "0f380f"),
        (PlayTimeStyle.Crt, 1) => ("cfc8b6", "0c1512", "9bf6a5"),
        (PlayTimeStyle.Crt, 2) => ("271d35", "0a1211", "a9ff94"),
        (PlayTimeStyle.Crt, _) => ("3b3631", "07100d", "8dffa0"),
        (PlayTimeStyle.Synthwave, _) => ("1d0b3d", "ff3fa4", "fff0fa"),
        (PlayTimeStyle.Steampunk, _) => ("b07a3a", "2b1d16", "ffe2a0"),
        (PlayTimeStyle.PhantomThief, _) => ("d3122e", "141016", "fffaf0"),
        (PlayTimeStyle.DarkHour, 1) => ("0b251d", "639341", "e4ffba"),
        (PlayTimeStyle.DarkHour, 2) => ("121827", "394766", "f0e9ff"),
        (PlayTimeStyle.DarkHour, 3) => ("103e72", "51c9da", "effcff"),
        (PlayTimeStyle.DarkHour, _) => ("0e1a5c", "1f8fd0", "eff9ff"),
        (PlayTimeStyle.Fog, 1) => ("3a1712", "9c5b43", "ffe6c8"),
        (PlayTimeStyle.Fog, 2) => ("101114", "b5a788", "fff0d7"),
        (PlayTimeStyle.Fog, 3) => ("1c0b14", "e3293d", "fff1ed"),
        (PlayTimeStyle.Fog, _) => ("5d6661", "9aa59e", "f6f4e6"),
        (PlayTimeStyle.Goal, _) => ("f6f8fd", "2f7bff", "1c2440"),
        (PlayTimeStyle.Chart, _) => ("16213b", "4ec5ff", "ffffff"),
        (PlayTimeStyle.Calendar, _) => ("ffffff", "2fbf71", "1c2440"),
        (PlayTimeStyle.Hourglass, _) => ("27304f", "f2b84b", "ffffff"),
        (PlayTimeStyle.Medals, _) => ("1f1a33", "f2c94c", "ffffff"),
        (PlayTimeStyle.Comparison, _) => ("f6f8fd", "2fbf71", "1c2440"),
        _ => ("8257bc", "d0bdff", "fffaff")
    };

    public bool Update()
    {
        var next = Read?.Invoke() ?? _time;
        var stats = Statistics?.Invoke() ?? _stats;
        if (next == _time && stats == _stats)
            return false;
        _time = next;
        _stats = stats;
        return true;
    }

    /// <summary>The game's picture, toned for the styles that show it in their own colours.</summary>
    public void SetPicture(Texture2D? texture)
    {
        _picture = texture;
        int mode = options.Style switch
        {
            PlayTimeStyle.GameBoy when options.Enabled("palette") => 1,
            PlayTimeStyle.Crt when !options.Enabled("colourScreen", false) => 2,
            PlayTimeStyle.Newspaper => options.Choice("image", 0, 2) switch { 1 => 3, 2 => 4, _ => 0 },
            PlayTimeStyle.Fog => options.Choice("image", 0, 2) == 0 ? 0 : 3,
            PlayTimeStyle.ArcadeTicket or PlayTimeStyle.PhantomThief => options.Choice("image", 0, 1) == 1 ? 3 : 0,
            _ => 0
        };
        if (texture is null || mode == 0)
            return;
        using var image = texture.GetImage();
        if (image is null || image.IsEmpty())
            return;
        image.Convert(Image.Format.Rgba8);
        var original = image.GetSize();
        float scale = Mathf.Min(1, 320f / Math.Max(original.X, original.Y));
        image.Resize(Math.Max(1, (int)(original.X * scale)), Math.Max(1, (int)(original.Y * scale)), Image.Interpolation.Lanczos);
        for (int y = 0; y < image.GetHeight(); y++)
        for (int x = 0; x < image.GetWidth(); x++)
        {
            var pixel = image.GetPixel(x, y);
            float luma = pixel.Luminance;
            Color changed = mode switch
            {
                1 => Ink.Lerp(Secondary, Mathf.Round(luma * 3) / 3),
                2 => Secondary.Lerp(Ink, luma),
                4 => new Color("392319").Lerp(new Color("fff1cc"), luma),
                _ => new Color(luma, luma, luma)
            };
            image.SetPixel(x, y, new Color(changed, pixel.A));
        }
        _picture = ImageTexture.CreateFromImage(image);
    }

    public void Draw(Control canvas, Rect2 area, Font font)
    {
        if (area.Size.X < 4 || area.Size.Y < 4)
            return;
        if (Read is not null && _time == TimeSpan.Zero)
            Update();
        c = new GridClockCanvas(canvas, area);
        switch (options.Style)
        {
            case PlayTimeStyle.Mechanical: Mechanical(); break;
            case PlayTimeStyle.Led: Led(); break;
            case PlayTimeStyle.Flip: Flip(); break;
            case PlayTimeStyle.ArcadeTicket: Ticket(); break;
            case PlayTimeStyle.Newspaper: Newspaper(); break;
            case PlayTimeStyle.GameBoy: GameBoy(); break;
            case PlayTimeStyle.Crt: Crt(); break;
            case PlayTimeStyle.Synthwave: Synthwave(); break;
            case PlayTimeStyle.Steampunk: Steampunk(); break;
            case PlayTimeStyle.PhantomThief: Phantom(); break;
            case PlayTimeStyle.DarkHour: DarkHour(); break;
            case PlayTimeStyle.Fog: Fog(); break;
            case PlayTimeStyle.Goal: Goal(); break;
            case PlayTimeStyle.Chart: Chart(); break;
            case PlayTimeStyle.Calendar: Calendar(); break;
            case PlayTimeStyle.Hourglass: Hourglass(); break;
            case PlayTimeStyle.Medals: Medals(); break;
            case PlayTimeStyle.Comparison: Comparison(); break;
            default: Jewel(); break;
        }
        c.Straight();
    }

    // ── Shared pieces ─────────────────────────────────────────────────────────

    private static Font Black => GridClockDesigns.Black;
    private static Font Bold => GridClockDesigns.Bold;
    private static Font Serif => GridClockDesigns.SerifBold;
    private static Font Mono => GridClockDesigns.Mono;
    private static Font Condensed => GridClockDesigns.Condensed;
    private static Font Rounded => GridClockDesigns.Rounded;
    private static Color Hex(string value, float alpha = 1) => new(new Color(value), alpha);
    private Color Colour(string key, string fallback) => new(options.Colour(key, fallback));
    private int Level(string key, int fallback = 1) => options.Choice(key, fallback, 3);
    private string T(string spanish, string english) => Spanish ? spanish : english;
    private string Up(string text) => text.ToUpperInvariant();
    private long WholeHours => Math.Max(0, _time.Ticks / TimeSpan.TicksPerHour);

    /// <summary>The figure in words: «23 h 41 min», as the format asks.</summary>
    private string Spoken => options.Format switch
    {
        PlayTimeFormat.Hours => $"{WholeHours} h",
        PlayTimeFormat.Seconds => $"{WholeHours} h {_time.Minutes:00} min {_time.Seconds:00} s",
        _ => $"{WholeHours} h {_time.Minutes:00} min"
    };

    /// <summary>The figure as digits: «23:41».</summary>
    private string Digits => options.Digits(_time, withUnits: false);

    private static string Short(TimeSpan time) => time.TotalMinutes < 60
        ? $"{Math.Max(0, (int)time.TotalMinutes)} min" : time.Minutes == 0 ? $"{(long)time.TotalHours} h" : $"{(long)time.TotalHours} h {time.Minutes:00}";

    private string Label => options.ShowPeriod ? period : "";
    private string Heading => options.ShowTitle ? title : "";

    /// <summary>The name of the game the widget follows, or its logo.</summary>
    private void Name(float x, float y, float size, Color ink, float maxWidth, HorizontalAlignment align = HorizontalAlignment.Left, Font? font = null)
    {
        if (Game is not { Length: > 0 } name)
            return;
        if (options.UseLogo && Logo is { } logo)
        {
            var dimensions = logo.GetSize();
            float h = size * 1.8f, w = Mathf.Min(maxWidth, dimensions.X * h / dimensions.Y);
            h = w * dimensions.Y / dimensions.X;
            float left = align switch { HorizontalAlignment.Center => x - w / 2, HorizontalAlignment.Right => x - w, _ => x };
            c.Picture(logo, left, y - h / 2, w, h);
            return;
        }
        c.Text(font ?? Black, name, x, y, size, ink, align, maxWidth);
    }

    /// <summary>A game picture fitted inside a frame; nothing if the widget shows no picture.</summary>
    private bool Picture(float x, float y, float w, float h, float radius = 8, Color? frame = null, Color? modulate = null)
    {
        if (Art is not { } art)
            return false;
        if (frame is { } border)
            c.Round(x - 3, y - 3, w + 6, h + 6, radius + 3, border);
        c.Cover(art, x, y, w, h, 0.5f, 0.4f, modulate);
        return true;
    }

    private void Screws(Color colour, float inset = 10)
    {
        foreach (var (x, y) in new[] { (inset, inset), (W - inset, inset), (inset, 168 - inset), (W - inset, 168 - inset) })
        {
            c.Circle(x, y, 4, colour);
            c.Line(x - 2.5f, y - 2.5f, x + 2.5f, y + 2.5f, 1.2f, new Color(0, 0, 0, 0.45f));
        }
    }

    private void Stars(int count, Color colour, float top = 0, float bottom = 168)
    {
        for (int index = 0; index < count; index++)
        {
            float x = Noise(index, 3) * W, y = top + Noise(index, 7) * (bottom - top);
            c.Circle(x, y, 0.6f + Noise(index, 11) * 1.2f, new Color(colour, 0.35f + Noise(index, 5) * 0.6f));
        }
    }

    private static float Noise(int index, int salt)
    {
        uint value = unchecked((uint)index * 374761393u + (uint)salt * 668265263u);
        value = (value ^ (value >> 13)) * 1274126177u;
        return (value & 0xffff) / 65535f;
    }
}
