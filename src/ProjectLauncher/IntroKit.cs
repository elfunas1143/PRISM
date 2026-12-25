using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The start animations of the interfaces after a console: what each one shows at a moment of its original sound. They are
/// drawn by PRISM (no video) with the origin in the middle of the window and 1440 × 810 units always in sight.
/// </summary>
public abstract class ConsoleIntro
{
    /// <summary>The second at which it starts to leave, and how long it takes to uncover the interface.</summary>
    public abstract float Length { get; }
    public virtual float Leaving => 0.6f;
    /// <summary>Decibels that leave the sound of every console at a similar loudness.</summary>
    public virtual float Volume => -7;
    /// <summary>A button was pressed: the second to go on from, or null to leave at once.</summary>
    public virtual float? Press(float time) => null;
    public abstract void Paint(IntroPen pen, float time);
    /// <summary>Light added over the picture.</summary>
    public virtual void Light(IntroPen pen, float time) { }
    /// <summary>What goes over the light.</summary>
    public virtual void Front(IntroPen pen, float time) { }

    public static ConsoleIntro? Of(LauncherInterface type, bool spanish) => type switch
    {
        LauncherInterface.Xmb => new XmbIntro(), LauncherInterface.Panel => new PanelIntro(), LauncherInterface.Wii => new WiiIntro(spanish),
        LauncherInterface.Spiral => new SpiralIntro(), LauncherInterface.Spectrum => new SpectrumIntro(), LauncherInterface.Towers => new TowersIntro(),
        LauncherInterface.Cube => new CubeIntro(), LauncherInterface.Plaza => new PlazaIntro(), LauncherInterface.Ship => new ShipIntro(),
        LauncherInterface.Bubbles => new BubblesIntro(spanish), _ => null
    };

    /// <summary>From 0 to 1 between two moments, gently at both ends.</summary>
    protected static float Ease(float time, float from, float to)
    {
        float part = Part(time, from, to);
        return part * part * (3 - 2 * part);
    }
    protected static float Part(float time, float from, float to) => Math.Clamp((time - from) / (to - from), 0, 1);
    /// <summary>In between two moments and out between two others.</summary>
    protected static float Seen(float time, float a, float b, float c, float d) => Ease(time, a, b) * (1 - Ease(time, c, d));
    protected static Color Grey(float level, float alpha = 1) => new(level, level, level, alpha);
}

/// <summary>Draws in the units of the start animations.</summary>
public sealed class IntroPen(Control at)
{
    private static readonly Dictionary<(string, int, int), Font> Faces = [];
    private static readonly Dictionary<string, ImageTexture> Drawings = [];
    private static readonly int[] Whole = [0, 1, 2, 0, 2, 3];
    private static Texture2D? _glow;
    private Transform2D _base = Transform2D.Identity;
    public float Unit { get; private set; } = 1;
    /// <summary>Half of what the window shows.</summary>
    public Vector2 Half { get; private set; } = new(720, 405);

    public void Begin()
    {
        Unit = Math.Max(0.02f, Math.Min(at.Size.X / 1440, at.Size.Y / 810));
        Half = at.Size / Unit / 2;
        _base = new Transform2D(0, Vector2.One * Unit, 0, at.Size / 2);
        Group();
    }

    /// <summary>What follows is moved, sized and turned; with nothing, back to the window.</summary>
    public void Group(Vector2? move = null, Vector2? size = null, float turn = 0) =>
        at.DrawSetTransformMatrix(_base * new Transform2D(turn, size ?? Vector2.One, 0, move ?? Vector2.Zero));

    public void Fill(Color colour) => at.DrawRect(new Rect2(-Half, Half * 2), colour);
    public void Box(Rect2 area, Color colour) => at.DrawRect(area, colour);
    public void Dot(Vector2 middle, float radius, Color colour) => at.DrawCircle(middle, radius, colour, true, -1, true);
    public void Line(Vector2[] points, Color colour, float width) => at.DrawPolyline(points, colour, width, true);
    public void Line(Vector2[] points, Color[] colours, float width) => at.DrawPolylineColors(points, colours, width, true);

    /// <summary>Four corners in order, each with its colour.</summary>
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        Vector2[] points = [a, b, c, d];
        Color[] colours = [ca, cb, cc, cd];
        RenderingServer.CanvasItemAddTriangleArray(at.GetCanvasItem(), Whole, points, colours);
    }
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour, bool smooth = false)
    {
        Quad(a, b, c, d, colour, colour, colour, colour);
        if (smooth)
            at.DrawPolyline([a, b, c, d, a], colour, 1, true);
    }

    /// <summary>A star-shaped outline around a middle.</summary>
    public void Fan(Vector2 middle, Vector2[] rim, Color inside, Color outside, bool smooth = false)
    {
        var points = new Vector2[rim.Length + 1];
        var colours = new Color[rim.Length + 1];
        var corners = new int[rim.Length * 3];
        (points[0], colours[0]) = (middle, inside);
        for (int index = 0; index < rim.Length; index++)
        {
            (points[index + 1], colours[index + 1]) = (rim[index], outside);
            (corners[index * 3], corners[index * 3 + 1], corners[index * 3 + 2]) = (0, index + 1, (index + 1) % rim.Length + 1);
        }
        RenderingServer.CanvasItemAddTriangleArray(at.GetCanvasItem(), corners, points, colours);
        if (smooth)
            at.DrawPolyline([.. rim, rim[0]], outside, 1.4f, true);
    }

    public void Glow(Vector2 middle, Vector2 radius, Color colour)
    {
        _glow ??= new GradientTexture2D
        {
            Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(0.5f, 0.5f), FillTo = new(1, 0.5f),
            Gradient = new Gradient
            {
                Offsets = [0, 0.15f, 0.35f, 0.6f, 0.8f, 1],
                Colors = [Colors.White, new(1, 1, 1, 0.78f), new(1, 1, 1, 0.42f), new(1, 1, 1, 0.14f), new(1, 1, 1, 0.035f), new(1, 1, 1, 0)]
            }
        };
        if (colour.A > 0.002f)
            at.DrawTextureRect(_glow, new Rect2(middle - radius, radius * 2), false, colour);
    }
    public void Glow(Vector2 middle, float radius, Color colour) => Glow(middle, Vector2.One * radius, colour);

    /// <summary>A line of text around a middle; with a width, stretched or narrowed to it.</summary>
    public void Text(string text, Vector2 middle, float size, Color colour, string font = "Archivo", int weight = 500, float width = 0, int spacing = 0, float tall = 1)
    {
        if (colour.A <= 0.004f)
            return;
        int pixels = Math.Max(4, (int)MathF.Round(size * Unit));
        var face = Face(font, weight, spacing == 0 ? 0 : Math.Max(1, (int)MathF.Round(spacing * Unit)));
        var measure = face.GetStringSize(text, HorizontalAlignment.Left, -1, pixels) / Unit;
        float wide = width > 0 ? width / measure.X : 1;
        var from = new Vector2(middle.X - measure.X * wide / 2, middle.Y + size * 0.36f * tall);
        at.DrawSetTransformMatrix(_base * new Transform2D(0, new Vector2(wide, tall) / Unit, 0, from));
        at.DrawString(face, Vector2.Zero, text, HorizontalAlignment.Left, -1, pixels, colour);
        Group();
    }

    public static float Measure(string text, float size, string font, int weight) => Face(font, weight, 0).GetStringSize(text, HorizontalAlignment.Left, -1, 100).X * size / 100;

    private static Font Face(string name, int weight, int spacing)
    {
        if (Faces.TryGetValue((name, weight, spacing), out var known))
            return known;
        var face = new FontVariation { BaseFont = XmbKit.LoadFont($"Fonts.{name}.ttf"), SpacingGlyph = spacing };
        if (name is "Archivo" or "OpenSans" or "Jost")
            face.VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight };
        return Faces[(name, weight, spacing)] = face;
    }

    /// <summary>A drawing of PRISM's own in SVG, made a texture once.</summary>
    public static ImageTexture Drawing(string key, Func<string> body, float width, float height, float scale = 2)
    {
        if (Drawings.TryGetValue(key, out var known))
            return known;
        var image = new Image();
        string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        if (image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(width)}\" height=\"{N(height)}\" viewBox=\"0 0 {N(width)} {N(height)}\">{body()}</svg>", scale) != Error.Ok)
            GD.PushError($"The drawing {key} could not be made.");
        image.GenerateMipmaps();
        return Drawings[key] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>A texture around a middle, with its height in units.</summary>
    public void Picture(Texture2D texture, Vector2 middle, float height, Color colour)
    {
        var size = new Vector2(height * texture.GetWidth() / texture.GetHeight(), height);
        if (colour.A > 0.002f)
            at.DrawTextureRect(texture, new Rect2(middle - size / 2, size), false, colour);
    }
    public void Picture(Texture2D texture, Rect2 area, Color colour) => at.DrawTextureRect(texture, area, false, colour);
}

/// <summary>PRISM written as each console wrote its own name.</summary>
public static class IntroLetters
{
    private const string Slab = """
        <path fill-rule="evenodd" d="M0 0H72C104 0 118 12 118 31S104 62 72 62H46V86H62V100H0V86H16V14H0Z M46 14V48H66C80 48 86 42 86 31S80 14 66 14Z"/>
        <path transform="translate(126 0)" fill-rule="evenodd" d="M0 0H74C104 0 118 10 118 28C118 42 109 51 93 54L112 86H126V100H90L62 57H46V86H62V100H0V86H16V14H0Z M46 14V44H68C81 44 87 39 87 29S81 14 68 14Z"/>
        <path transform="translate(260 0)" d="M0 0H62V14H46V86H62V100H0V86H16V14H0Z"/>
        <path transform="translate(328 0)" d="M88 2V34H76C72 19 62 12 49 12C38 12 31 16 31 23C31 31 40 33 56 37C82 43 99 50 99 70C99 89 83 101 58 101C46 101 35 98 28 91L23 99H9V65H22C27 80 40 88 55 88C66 88 72 84 72 77C72 69 62 66 46 62C20 56 5 47 5 29C5 11 20 -1 44 -1C56 -1 66 3 73 9L77 2Z"/>
        <path transform="translate(436 0)" d="M0 0H44L75 60L106 0H150V14H136V86H150V100H92V86H108V32L80 92H66L36 32V86H52V100H0V86H16V14H0Z"/>
        """;
    private const string Roman = """
        <path fill-rule="evenodd" d="M0 0H50C76 0 88 11 88 30S76 60 50 60H36V93L50 96V100H0V96L14 93V7L0 4Z M36 7V53H47C60 53 65 45 65 30S60 7 47 7Z"/>
        <path transform="translate(92 0)" fill-rule="evenodd" d="M0 0H52C77 0 87 10 87 27C87 40 80 48 67 52L92 92L106 96V100H76L45 54H36V93L50 96V100H0V96L14 93V7L0 4Z M36 7V47H48C60 47 65 40 65 27S60 7 48 7Z"/>
        <path transform="translate(200 0)" d="M0 0H50V4L36 7V93L50 96V100H0V96L14 93V7L0 4Z"/>
        <path transform="translate(318 0)" d="M0 0H32L64 66L96 0H128V4L114 7V93L128 96V100H78V96L92 93V30L62 96H56L24 28V93L38 96V100H0V96L14 93V7L0 4Z"/>
        """;
    private const string Flame = "M52 -52C18 -38 2 -8 10 22C15 42 32 56 33 82C34 106 22 128 -4 146C34 140 62 116 62 82C62 52 40 36 35 12C31 -8 36 -32 52 -52Z";

    /// <summary>The heavy slab letters over the diamond: 586 × 104.</summary>
    public static ImageTexture Diamond => IntroPen.Drawing("prism-slab", () => $"<g fill=\"#0b2148\" transform=\"translate(0 2)\">{Slab}</g>", 586, 104);

    /// <summary>The roman letters with a flame for an S: 450 × 206, the letters between 54 and 154.</summary>
    public static ImageTexture Ring(bool metal) => IntroPen.Drawing(metal ? "prism-roman-metal" : "prism-roman", () => $"""
        <defs><linearGradient id="a" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{(metal ? "#eef3f8" : "#d2142c")}"/><stop offset=".42" stop-color="{(metal ? "#c3ced9" : "#a50f22")}"/><stop offset=".62" stop-color="{(metal ? "#9fafbf" : "#14060a")}"/><stop offset="1" stop-color="{(metal ? "#d6e0ea" : "#000000")}"/></linearGradient></defs>
        <g transform="translate(2 54)" fill="{(metal ? "#b9c6d3" : "#0a0a0c")}">{Roman}<path transform="translate(254 0)" fill="url(#a)" d="{Flame}"/></g>
        """, 450, 206);

    /// <summary>Squared letters in thick strokes: 562 × 104.</summary>
    public static ImageTexture Square => IntroPen.Drawing("prism-square", () => """
        <g transform="translate(2 2)" fill="none" stroke="#fff" stroke-width="22"><path d="M11 100V11H99V63H30"/><path transform="translate(122 0)" d="M11 100V11H99V59H30M58 59L101 100"/>
        <path transform="translate(246 0)" d="M11 0V100"/><path transform="translate(280 0)" d="M108 11H11V50H99V89H0"/><path transform="translate(402 0)" d="M11 100V11H78V100M78 11H145V100"/></g>
        """, 562, 104);

    /// <summary>The green angular letters under the X: 520 × 100.</summary>
    public static ImageTexture Angular => IntroPen.Drawing("prism-angular", () => """
        <g transform="translate(6 6)" fill="none" stroke="#fff" stroke-width="12"><path d="M6 94V0M-6 6H70Q92 8 96 28Q92 50 70 52H20"/><path transform="translate(118 0)" d="M6 94V0M-6 6H70Q92 8 96 28Q92 48 70 50H20M56 50L104 94"/>
        <path transform="translate(244 0)" d="M6 0V94"/><path transform="translate(272 0)" d="M104 6H28Q8 8 6 27Q8 44 28 45H82Q100 48 101 67Q98 86 82 88H0"/><path transform="translate(396 0)" d="M6 94V2L56 60L106 2V94"/></g>
        """, 520, 106);

    private static string Mark(string stem, string side, string gold, string goldSide, string teal, string blue, string dark) => $"""
        <path fill="{goldSide}" d="M155 295L159 318C166 328 180 334 215 337L272 326V300Z"/><path fill="{gold}" d="M196 270L165 282C156 287 153 296 158 306C164 320 184 327 215 327L272 317V289L232 300C214 303 201 300 202 293C203 288 214 284 240 277Z"/>
        <path fill="{teal}" d="M196 270L226 249L272 236V268L240 277Z"/>
        <path fill="{dark}" d="M457 280V297L395 340L337 362V346Z"/><path fill="{blue}" d="M337 260L372 251C416 246 452 256 457 278C458 289 455 295 450 301L404 290C410 274 398 268 372 273L337 283Z"/>
        <path fill="{teal}" d="M404 290L450 301C440 313 420 320 394 328L350 312C375 305 396 300 404 290Z"/><path fill="{gold}" d="M350 312L394 328L337 350V316Z"/>
        <path fill="{side}" d="M330 104L340 116V354L330 365Z"/><path fill="{side}" d="M352 228L360 236L380 240L398 238Z"/>
        <path fill="{stem}" d="M272 54C330 62 380 76 407 97C424 112 431 135 430 170C428 215 412 240 376 240L352 229V125C352 110 344 103 337 104C331 105 330 112 330 122V365L272 350Z"/>
        """;
    /// <summary>The upright letter over the lying one, in its colours: 320 × 330.</summary>
    public static ImageTexture Standing => IntroPen.Drawing("prism-standing", () => $"<g transform=\"translate(-146 -44)\">{Mark("#ff0a05", "#7a120a", "#e6ad00", "#a87800", "#2f9c8c", "#3a62b0", "#1f5e62")}</g>", 320, 330);
    public static ImageTexture StandingWhite => IntroPen.Drawing("prism-standing-white", () => $"""
        <g transform="translate(-146 -44)" fill="#fff"><path d="M272 236V268L232 283C212 290 206 297 216 300C228 303 246 298 272 289V318C238 328 190 330 164 318C146 308 152 288 176 275C196 264 230 250 272 236Z"/>
        <path d="M341 262C384 246 436 246 454 266C468 284 448 304 412 318L341 344V312L398 291C416 284 416 277 402 275C388 274 372 278 341 289Z"/>
        <path d="M272 54C330 62 380 76 407 97C424 112 431 135 430 170C428 215 412 240 376 240L352 229V125C352 110 344 103 337 104C331 105 330 112 330 122V365L272 350Z"/></g>
        """, 320, 330);
}
