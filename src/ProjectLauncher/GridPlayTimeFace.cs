using Godot;
using ProjectLauncher.Core;

/// <summary>The same static face is drawn in the Grid, in the editor and in the style selector.</summary>
internal sealed partial class GridPlayTimeFace(GridPlayTime options, (int Width, int Height) size, string title,
    string period, string? game, string hoursHeadline)
{
    private static readonly Font Serif = new SystemFont { FontNames = ["Georgia", "Times New Roman"], FontWeight = 700 };
    private static readonly Font Slant = new SystemFont { FontNames = ["Arial Black", "Arial"], FontWeight = 900, FontItalic = true };
    private Control _canvas = null!;
    private Rect2 _area;
    private float _side;
    private Font _font = null!;
    private TimeSpan _time;
    private Texture2D? _picture;
    internal bool HasPicture => _picture is not null;
    public Texture2D? Logo { get; set; }
    public Func<TimeSpan>? Read { get; set; }
    private int Variant => options.Choice("variant", 0, options.Style == PlayTimeStyle.GameBoy ? 4 : 3);
    private bool Compact => size.Width == 1;
    private bool Wide => size.Width == 2 && size.Height == 1;
    private bool Large => size.Height == 2;
    private Color Ink => Colour("ink", Defaults(options.Style, Variant).Ink);
    private Color Main => Colour("main", Defaults(options.Style, Variant).Main);
    private Color Secondary => Colour("secondary", Defaults(options.Style, Variant).Secondary);

    internal static (string Main, string Secondary, string Ink) Defaults(PlayTimeStyle style, int variant) => (style, variant) switch
    {
        (PlayTimeStyle.Mechanical, _) => ("14171b", "888e95", "fff9ec"),
        (PlayTimeStyle.Led, _) => ("080709", "242831", "ff423b"),
        (PlayTimeStyle.Flip, _) => ("222128", "353241", "fffdf5"),
        (PlayTimeStyle.ArcadeTicket, _) => ("edbe63", "30232d", "44271d"),
        (PlayTimeStyle.Newspaper, _) => ("f3e7cf", "cbb99a", "211a14"),
        (PlayTimeStyle.GameBoy, 1) => ("bdbbb1", "b5b9a9", "2a322a"),
        (PlayTimeStyle.GameBoy, 2) => ("5f796e", "83dbcf", "173d3f"),
        (PlayTimeStyle.GameBoy, 3) => ("6d4493", "b4c68e", "303b43"),
        (PlayTimeStyle.GameBoy, 4) => ("4f62a0", "a4b7b7", "263850"),
        (PlayTimeStyle.GameBoy, _) => ("b8b4b4", "aac271", "263a27"),
        (PlayTimeStyle.Crt, 1) => ("56534a", "0c1512", "9bf6a5"),
        (PlayTimeStyle.Crt, 2) => ("271d35", "0a1211", "a9ff94"),
        (PlayTimeStyle.Crt, _) => ("3b4040", "080e0e", "a2ff9a"),
        (PlayTimeStyle.Synthwave, _) => ("291353", "ff48a5", "fff0fa"),
        (PlayTimeStyle.Steampunk, _) => ("946335", "30201c", "ffda8b"),
        (PlayTimeStyle.PhantomThief, _) => ("bd142f", "17131b", "fff9ef"),
        (PlayTimeStyle.DarkHour, 1) => ("0b251d", "639341", "e4ffba"),
        (PlayTimeStyle.DarkHour, 2) => ("121827", "394766", "f0e9ff"),
        (PlayTimeStyle.DarkHour, 3) => ("103e72", "51c9da", "effcff"),
        (PlayTimeStyle.DarkHour, _) => ("111f65", "188dc4", "eff9ff"),
        (PlayTimeStyle.Fog, 1) => ("53251f", "9c5b43", "ffe6c8"),
        (PlayTimeStyle.Fog, 2) => ("121418", "b5a788", "fff0d7"),
        (PlayTimeStyle.Fog, 3) => ("210d18", "9e152a", "fff1ed"),
        (PlayTimeStyle.Fog, _) => ("394541", "83938b", "f5f3df"),
        _ => ("8257bc", "d0bdff", "fffaff")
    };

    public bool Update()
    {
        var next = Read?.Invoke() ?? _time;
        if (next == _time)
            return false;
        _time = next;
        return true;
    }

    public void Sample() => _time = new TimeSpan(0, 128, 42, 16);

    public void SetPicture(Texture2D? texture)
    {
        _picture = texture;
        int mode = options.Style switch
        {
            PlayTimeStyle.ArcadeTicket or PlayTimeStyle.PhantomThief => options.Choice("image", 0, 1),
            PlayTimeStyle.Newspaper or PlayTimeStyle.Fog => options.Choice("image", 0, 2),
            PlayTimeStyle.GameBoy => options.Enabled("palette") ? 3 : 0,
            PlayTimeStyle.Crt => options.Enabled("colourScreen", false) ? 0 : 3,
            _ => 0
        };
        bool pixelate = options.Style == PlayTimeStyle.GameBoy && Level("pixels") > 0;
        bool diagonal = !Compact && options.Style is PlayTimeStyle.PhantomThief or PlayTimeStyle.DarkHour;
        bool round = options.Style is PlayTimeStyle.Steampunk or PlayTimeStyle.Jewel && options.Choice("imageFrame", 0, 2) == 1;
        if (texture is null || (mode == 0 && !pixelate && !diagonal && !round))
            return;
        using var image = texture.GetImage();
        if (image is null || image.IsEmpty())
            return;
        image.Convert(Image.Format.Rgba8);
        var original = image.GetSize();
        int limit = pixelate ? 88 - Level("pixels") * 22 : 320;
        var scale = Mathf.Min(1, (float)limit / Math.Max(original.X, original.Y));
        image.Resize(Math.Max(1, (int)(original.X * scale)), Math.Max(1, (int)(original.Y * scale)), Image.Interpolation.Lanczos);
        if (mode != 0 || diagonal || round)
        {
            for (int y = 0; y < image.GetHeight(); y++)
            for (int x = 0; x < image.GetWidth(); x++)
            {
                var pixel = image.GetPixel(x, y);
                float luma = pixel.Luminance;
                Color changed = mode switch
                {
                    3 when options.Style == PlayTimeStyle.GameBoy => Ink.Lerp(Secondary, Mathf.Round(luma * 4) / 4),
                    3 => (Secondary.Darkened(0.7f)).Lerp(Ink, luma),
                    2 when options.Style == PlayTimeStyle.Newspaper => new Color("392319").Lerp(new Color("fff1cc"), luma),
                    1 when options.Style == PlayTimeStyle.Fog => pixel.Lerp(new Color(luma, luma, luma), 0.74f),
                    0 => pixel,
                    _ => new Color(luma, luma, luma)
                };
                float u = (x + 0.5f) / image.GetWidth();
                float v = (y + 0.5f) / image.GetHeight();
                float mask = round ? Mathf.Clamp((0.505f - new Vector2(u - 0.5f, v - 0.5f).Length()) * 120, 0, 1)
                    : diagonal ? Mathf.Clamp(Mathf.Min(u - (1 - v) * 0.16f, 1 - u - v * 0.16f) * 110, 0, 1) : 1;
                image.SetPixel(x, y, new Color(changed, pixel.A * mask));
            }
        }
        if (pixelate)
            image.Resize(Math.Max(1, (int)(original.X * Mathf.Min(1, 384f / Math.Max(original.X, original.Y)))),
                Math.Max(1, (int)(original.Y * Mathf.Min(1, 384f / Math.Max(original.X, original.Y)))), Image.Interpolation.Nearest);
        _picture = ImageTexture.CreateFromImage(image);
    }

    // Coordinates describe a compact plate, a split landscape or a stacked square independently.
    private readonly record struct Layout(Rect2 Art, Rect2 Name, Rect2 Count, Rect2 Title, Rect2 Period);

    private Layout Compose(bool hasArt)
    {
        var style = options.Style;
        bool overlay = style is PlayTimeStyle.Crt or PlayTimeStyle.DarkHour or PlayTimeStyle.Fog;
        if (style == PlayTimeStyle.ArcadeTicket && Large)
            return new(new(.26f, .17f, .48f, .36f), new(.19f, hasArt ? .53f : .29f, .62f, .11f),
                new(.175f, hasArt ? .65f : .43f, .65f, .145f), new(.20f, .07f, .60f, .10f), new(.21f, .80f, .58f, .065f));
        if (style == PlayTimeStyle.GameBoy && Large && Variant != 4)
            return new(new(.19f, .16f, .62f, .38f), new(.12f, hasArt ? .54f : .29f, .76f, .10f),
                new(.11f, hasArt ? .64f : .40f, .78f, .16f), new(.11f, .071f, .78f, .09f), new(.17f, .80f, .66f, .075f));
        if (style == PlayTimeStyle.GameBoy && Variant == 4 && Large)
        {
            var display = hasArt ? new Rect2(.40f, .46f, .49f, .19f) : new Rect2(.15f, .39f, .70f, .23f);
            return new(new(.115f, .34f, .27f, .36f), new(hasArt ? .41f : .17f, .33f, hasArt ? .46f : .66f, .11f), display,
                new(.18f, .225f, .64f, .095f), new(.18f, .67f, .64f, .09f));
        }
        if (Compact)
        {
            float offset = style is PlayTimeStyle.ArcadeTicket or PlayTimeStyle.Newspaper ? 0.06f : 0;
            return new(new(0.11f, 0.22f, 0.22f, 0.24f), new(hasArt ? 0.35f : 0.10f, 0.23f, hasArt ? 0.55f : 0.8f, 0.20f),
                new(0.08f, 0.46f + offset, 0.84f, 0.28f), new(0.08f, 0.08f, 0.84f, 0.13f), new(0.08f, 0.79f, 0.84f, 0.12f));
        }
        if (Wide)
        {
            bool rightArt = style is PlayTimeStyle.ArcadeTicket or PlayTimeStyle.PhantomThief;
            float split = style is PlayTimeStyle.Newspaper or PlayTimeStyle.Jewel ? 0.40f : 0.35f;
            var art = overlay ? new Rect2(0.07f, 0.10f, 0.86f, 0.78f)
                : new Rect2(rightArt ? 1 - split : 0.075f, 0.14f, split - 0.10f, 0.72f);
            float left = hasArt ? (rightArt ? 0.075f : overlay ? 0.37f : split) : 0.10f;
            float width = hasArt ? (rightArt ? 0.57f : 0.92f - left) : 0.80f;
            return new(art, new(left, 0.18f, width, 0.20f), new(left, 0.40f, width, 0.34f),
                new(left, 0.07f, width, 0.11f), new(left, 0.76f, width, 0.13f));
        }
        float artWidth = style switch
        {
            PlayTimeStyle.Mechanical or PlayTimeStyle.Steampunk => 0.58f,
            PlayTimeStyle.Newspaper => 0.80f, PlayTimeStyle.PhantomThief or PlayTimeStyle.Synthwave => 0.66f, _ => 0.76f
        };
        float center = style == PlayTimeStyle.PhantomThief ? 0.41f : 0.5f;
        var cover = overlay ? new Rect2(0.08f, 0.12f, 0.84f, 0.65f) : new Rect2(center - artWidth / 2, 0.16f, artWidth, 0.38f);
        return new(cover, new(0.10f, hasArt ? 0.55f : 0.27f, 0.80f, 0.11f),
            new(0.09f, hasArt ? 0.66f : 0.39f, 0.82f, hasArt ? 0.18f : 0.29f),
            new(0.10f, 0.055f, 0.80f, 0.10f), new(0.13f, hasArt ? 0.85f : 0.76f, 0.74f, 0.085f));
    }

    public void Draw(Control canvas, Rect2 area, Font font)
    {
        if (area.Size.X < 4 || area.Size.Y < 4)
            return;
        _canvas = canvas;
        _area = area;
        _side = Mathf.Min(area.Size.X, area.Size.Y);
        _font = font;
        var layout = Compose(_picture is not null);
        Background();
        if (_picture is { } art)
            DrawGameArt(art, layout.Art);
        if (options.Style == PlayTimeStyle.Crt)
            Scanlines();
        if (options.Style == PlayTimeStyle.Newspaper && options.Enabled("masthead"))
        {
            string masthead = options.Value("mastheadName", "The Gaming Times").Trim();
            Text(Serif, masthead, layout.Title, Ink, 0.90f);
        }
        else if (options.ShowTitle)
            Text(_font, title, layout.Title, Ink, 0.74f);

        if (options.ShowName && game is { Length: > 0 })
        {
            if (options.Style is PlayTimeStyle.Mechanical or PlayTimeStyle.Steampunk or PlayTimeStyle.PhantomThief)
                Panel(layout.Name.Grow(-0.006f), options.Style == PlayTimeStyle.PhantomThief ? Secondary : Main.Darkened(0.32f), 0.025f);
            if (Logo is not null)
                Texture(Logo, R(layout.Name.Grow(-0.014f)), Colors.White);
            else
                Text(options.Style == PlayTimeStyle.Newspaper ? Serif : _font, game, layout.Name, Ink, 0.77f, ellipsis: true);
        }
        var count = layout.Count;
        if (_picture is null && game is null && options.Style != PlayTimeStyle.Newspaper && !Large)
            count.Position -= new Vector2(0, 0.07f);
        Counter(count);
        if (options.ShowPeriod)
            Text(_font, period, layout.Period, Ink, 0.73f);
        if (options.Style == PlayTimeStyle.Newspaper && options.ShowTitle && options.Enabled("masthead"))
            Text(_font, title, new Rect2(0.13f, Wide ? 0.88f : 0.93f, 0.74f, 0.055f), Ink, 0.85f);
        if (options.Style == PlayTimeStyle.Jewel)
            Characters();
        if (options.Style == PlayTimeStyle.ArcadeTicket)
            _canvas.DrawSetTransform(Vector2.Zero);
    }

    private void DrawGameArt(Texture2D art, Rect2 box)
    {
        float opacity = options.Style == PlayTimeStyle.DarkHour ? 0.3f + Level("opacity") * 0.22f : 1;
        bool overlay = !Compact && options.Style is PlayTimeStyle.Crt or PlayTimeStyle.DarkHour or PlayTimeStyle.Fog;
        if (overlay)
            opacity *= 0.54f;
        int frame = options.Choice("imageFrame", 0, 2);
        if (options.Style is PlayTimeStyle.Synthwave or PlayTimeStyle.Steampunk or PlayTimeStyle.PhantomThief or PlayTimeStyle.Jewel)
            box = Unit(Fit(art, R(box.Grow(-0.017f)))).Grow(0.021f);
        switch (options.Style)
        {
            case PlayTimeStyle.Synthwave:
                Panel(box, Secondary, 0.035f);
                Panel(box.Grow(-0.014f), Main.Darkened(0.5f), 0.026f);
                break;
            case PlayTimeStyle.Steampunk:
            case PlayTimeStyle.Jewel:
                Panel(box, options.Style == PlayTimeStyle.Steampunk ? Material() : Secondary, frame == 1 ? 0.23f : 0.035f);
                if (frame == 2)
                {
                    Star(box.Position + new Vector2(0.015f, 0.03f), 0.04f, Ink);
                    Star(box.End - new Vector2(0.015f, 0.03f), 0.04f, Ink);
                }
                break;
            case PlayTimeStyle.PhantomThief when Level("outline") > 0:
                Shape(Ink, box.Position, new Vector2(box.End.X, box.Position.Y + 0.035f), box.End, new Vector2(box.Position.X + 0.024f, box.End.Y - 0.012f));
                box = box.Grow(-0.005f - Level("outline") * 0.009f);
                break;
            case PlayTimeStyle.Fog when Variant == 3:
                Panel(box, Colour("square", Secondary.ToHtml(false)), 0, 0.013f);
                break;
        }
        Texture(art, R(box.Grow(-0.018f)), new Color(1, 1, 1, opacity));
        if (overlay)
            Panel(new Rect2(0.07f, 0.42f, 0.86f, 0.38f), new Color(Main.Darkened(0.58f), 0.7f), 0.05f);
    }

    private int Level(string key, int fallback = 1) => options.Choice(key, fallback, 3);
    private Color Colour(string key, string fallback) => new(options.Colour(key, fallback));
    private Rect2 R(Rect2 box) => new(_area.Position + box.Position * _area.Size, box.Size * _area.Size);
    private Vector2 P(Vector2 at) => _area.Position + at * _area.Size;

    private void Panel(Rect2 box, Color colour, float radius, float border = 0)
    {
        var panel = new StyleBoxFlat { BgColor = border == 0 ? colour : Colors.Transparent, BorderColor = colour, CornerDetail = 5 };
        panel.SetCornerRadiusAll(Mathf.RoundToInt(radius * _side));
        panel.SetBorderWidthAll(border == 0 ? 0 : Math.Max(1, Mathf.RoundToInt(border * _side)));
        _canvas.DrawStyleBox(panel, R(box));
    }

    private void Shape(Color colour, params Vector2[] points) => _canvas.DrawColoredPolygon([.. points.Select(P)], colour);
    private void Line(Vector2 from, Vector2 to, Color colour, float width = 0.008f) =>
        _canvas.DrawLine(P(from), P(to), colour, Mathf.Max(1, width * _side), true);
    private void Dot(Vector2 at, float radius, Color colour) => _canvas.DrawCircle(P(at), radius * _side, colour, true, -1, true);

    private void Texture(Texture2D texture, Rect2 box, Color colour)
    {
        var fitted = Fit(texture, box);
        if (fitted.Size.X > 0 && fitted.Size.Y > 0)
            _canvas.DrawTextureRect(texture, fitted, false, colour);
    }

    private static Rect2 Fit(Texture2D texture, Rect2 box)
    {
        var dimensions = texture.GetSize();
        var fitted = dimensions * Mathf.Min(box.Size.X / dimensions.X, box.Size.Y / dimensions.Y);
        return new Rect2(box.GetCenter() - fitted / 2, fitted);
    }

    private void Text(Font font, string text, Rect2 box, Color colour, float scale = 1, bool ellipsis = false, int align = 1)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        var space = R(box);
        float height = space.Size.Y * scale;
        if (ellipsis)
        {
            int pointSize = Math.Max(8, (int)(height * 0.91f));
            while (text.Length > 1 && font.GetStringSize(text, fontSize: pointSize).X > space.Size.X)
            {
                var clusters = System.Globalization.StringInfo.ParseCombiningCharacters(text);
                if (clusters.Length < 2)
                    break;
                text = text[..clusters[Math.Max(0, clusters.Length - (text.EndsWith('…') ? 2 : 1))]] + "…";
            }
        }
        if (align != 1)
        {
            GridClockFace.FitText(font, text, space.Size.X, height, out float actual);
            space.Position += new Vector2((space.Size.X - actual) * (align == 0 ? -0.5f : 0.5f), 0);
        }
        GridClockFace.Text(_canvas, font, text, space.GetCenter(), space.Size.X, height, colour);
    }

    private static float Noise(int index, int salt)
    {
        uint value = unchecked((uint)index * 374761393u + (uint)salt * 668265263u);
        value = (value ^ (value >> 13)) * 1274126177u;
        return (value & 0xffff) / 65535f;
    }

    private void Star(Vector2 center, float radius, Color colour, int tips = 4)
    {
        var points = new Vector2[tips * 2];
        for (int index = 0; index < points.Length; index++)
        {
            float angle = index * Mathf.Tau / points.Length - Mathf.Pi / 2;
            var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * _side / _area.Size;
            points[index] = center + offset * (index % 2 == 0 ? 1 : 0.32f);
        }
        Shape(colour, points);
    }
}
