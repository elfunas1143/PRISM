using Godot;
using ProjectLauncher.Core;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>A drawn piece of the panel: its texture and where it goes, in the units of the canvas.</summary>
public sealed record PanelPiece(ImageTexture Texture, Rect2 Area);

/// <summary>
/// Shared parts of the panel in the manner of the first Xbox (canvas approved 2026-12-24,
/// https://claude.ai/artifact/8REg7qD9mSSi7cFd67SBYS): its drawn pieces (Branding/panel.svgs, made by tools/panel), its two
/// letters, its colours and its background mesh. Every measure is in the units of the canvas: a frame of 1326 × 746 whose
/// corner is at (-151, 11), as the captures of the original (4:3) it was traced over.
/// </summary>
public static partial class PanelKit
{
    public static readonly Rect2 Frame = new(-151, 11, 1326, 746);

    // ---- Letters ----

    private static Font? _font;

    /// <summary>Share (SIL OFL 1.1), the free typeface closest to the panel's; a narrow one of the system when it is not included.</summary>
    public static Font Font => _font ??= LoadFont();

    /// <summary>Whether the panel writes with Share itself.</summary>
    public static bool OwnFont => Font is FontFile;

    private static Font LoadFont()
    {
        using var stream = typeof(PanelKit).Assembly.GetManifestResourceStream("Fonts.Share-Regular.ttf");
        if (stream is null)
            return new SystemFont { FontNames = ["Share", "Trebuchet MS", "Segoe UI"], Antialiasing = TextServer.FontAntialiasing.Gray, SubpixelPositioning = TextServer.SubpixelPositioning.Auto };
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return new FontFile { Data = memory.ToArray(), Antialiasing = TextServer.FontAntialiasing.Gray, SubpixelPositioning = TextServer.SubpixelPositioning.Auto };
    }

    /// <summary>The block letter of the titles: width and strokes on a grid of 4 × 5, drawn for PRISM.</summary>
    private static readonly Dictionary<char, (float Width, string Path)> Blocks = new()
    {
        ['A'] = (4, "M0 5V0H4V5M0 3H4"), ['B'] = (4, "M0 0H4V5H0ZM0 2.4H4"), ['C'] = (4, "M4 0H0V5H4"), ['D'] = (4, "M-.4 0H4V5H-.4M.6 0V5"),
        ['E'] = (4, "M4 0H0V5H4M0 2.5H3.6"), ['F'] = (4, "M4 0H0V5M0 2.5H3.6"), ['G'] = (4, "M4 0H0V5H4V2.6H2"), ['H'] = (4, "M0 0V5M4 0V5M0 2.5H4"),
        ['I'] = (3, "M0 0H3M1.5 0V5M0 5H3"), ['J'] = (3.6f, "M2 0H3.6V5H0V3.4"), ['K'] = (4, "M0 0V5M4 0L.6 2.5L4 5"), ['L'] = (4, "M0 0V5H4"),
        ['M'] = (4.6f, "M0 5V0H.5L2.3 2L4.1 0H4.6V5"), ['N'] = (4, "M0 5V0H.4L3.6 5H4V0"), ['O'] = (4, "M0 0H4V5H0Z"), ['P'] = (4, "M0 5V0H4V3H0"),
        ['Q'] = (4, "M0 0H4V5H0ZM2.4 3.4L4.4 5.6"), ['R'] = (4, "M0 5V0H4V3H0M1.8 3L4 5"), ['S'] = (4, "M4 0H0V2.5H4V5H0"), ['T'] = (4, "M0 0H4M2 0V5"),
        ['U'] = (4, "M0 0V5H4V0"), ['V'] = (4, "M0 0V2.4L2 5L4 2.4V0"), ['W'] = (4.8f, "M0 0V5H4.8V0M2.4 1.6V5"), ['X'] = (4, "M0 0L4 5M4 0L0 5"),
        ['Y'] = (4, "M0 0V2.6H4V0M2 2.6V5"), ['Z'] = (4, "M0 0H4V.4L0 4.6V5H4"),
        ['0'] = (4, "M0 0H4V5H0Z"), ['1'] = (2.4f, "M0 .4H1.4V5M0 5H2.8"), ['2'] = (4, "M0 0H4V2.5H0V5H4"), ['3'] = (4, "M0 0H4V5H0M1 2.5H4"),
        ['4'] = (4, "M0 0V3H4M3 0V5"), ['5'] = (4, "M4 0H0V2.5H4V5H0"), ['6'] = (4, "M4 0H0V5H4V2.5H0"), ['7'] = (4, "M0 0H4V5"),
        ['8'] = (4, "M0 0H4V5H0ZM0 2.5H4"), ['9'] = (4, "M4 2.5H0V0H4V5H0"), ['-'] = (3, "M0 2.5H3"), ['.'] = (0, "M0 4.9V5"),
        [':'] = (0, "M0 1.4V1.5M0 3.9V4"), ['+'] = (4, "M0 2.5H4M2 .5V4.5"), ['¿'] = (3.4f, "M3.4 5H0V3H1.7V2M1.7 0V.1"), ['?'] = (3.4f, "M0 0H3.4V2.4H1.7V3.2M1.7 4.9V5"),
        ['\''] = (0, "M0 0V1"), ['&'] = (4, "M4 5L0 1V0H3V1.6L0 3.2V5H2.6L4 3"), ['/'] = (3, "M0 5L3 0"), ['!'] = (0, "M0 0V3.2M0 4.9V5"), [','] = (0, "M0 4.8L-.5 6")
    };

    private const string Accented = "ÁÉÍÓÚÑÜ", Plain = "AEIOUNU";
    private static readonly Dictionary<string, (Vector2[][] Lines, float Width)?> Titles = [];

    /// <summary>
    /// A title as the strokes of its letters and its width, on their grid; null when a character has no block letter, so
    /// the text is written with the other one.
    /// </summary>
    public static (Vector2[][] Lines, float Width)? Title(string text)
    {
        if (Titles.TryGetValue(text, out var cached))
            return cached;
        if (Titles.Count > 400)
            Titles.Clear();
        var lines = new List<Vector2[]>();
        float at = 0;
        foreach (char letter in text.ToUpper(CultureInfo.CurrentCulture).Replace('’', '\''))
        {
            if (letter == ' ')
            {
                at += 3.6f;
                continue;
            }
            int accent = Accented.IndexOf(letter);
            if (!Blocks.TryGetValue(accent < 0 ? letter : Plain[accent], out var block))
                return Titles[text] = null;
            Strokes(block.Path, at, lines);
            if (letter == 'Ñ')
                lines.Add([new(at + 0.6f, -1.55f), new(at + block.Width - 0.6f, -1.55f)]);
            else if (letter == 'Ü')
                Strokes("M1 -1.5V-1.4M3 -1.5V-1.4", at, lines);
            else if (accent >= 0)
                lines.Add([new(at + block.Width / 2 - 0.3f, -1.1f), new(at + block.Width / 2 + 0.7f, -2)]);
            at += block.Width + 1.95f;
        }
        return Titles[text] = (lines.ToArray(), Math.Max(1, at - 0.95f));
    }

    [GeneratedRegex(@"[MLHVZ]|-?\d*\.?\d+")]
    private static partial Regex PathParts();

    private static void Strokes(string path, float dx, List<Vector2[]> lines)
    {
        var parts = PathParts().Matches(path);
        var line = new List<Vector2>();
        float Number(int index) => float.Parse(parts[index].Value, CultureInfo.InvariantCulture);
        void End()
        {
            if (line.Count > 1)
                lines.Add([.. line]);
            line.Clear();
        }
        for (int index = 0; index < parts.Count; index++)
            switch (parts[index].Value)
            {
                case "M":
                    End();
                    line.Add(new(Number(++index) + dx, Number(++index)));
                    break;
                case "L": line.Add(new(Number(++index) + dx, Number(++index))); break;
                case "H": line.Add(new(Number(++index) + dx, line[^1].Y)); break;
                case "V": line.Add(new(line[^1].X, Number(++index))); break;
                default:
                    line.Add(line[0]);
                    End();
                    break;
            }
        End();
    }

    // ---- Colours ----

    /// <summary>
    /// A colour of the original green in the panel's tone: the hue turns as the CSS filter of the canvas, so greys and
    /// whites stay. High contrast keeps only black, white and the yellow of the selection.
    /// </summary>
    public static Color Tone(Color colour, PanelTone tone, bool contrast)
    {
        if (contrast)
        {
            if (colour.R > 0.5f && colour.G > 0.5f && colour.B < 0.36f && colour.R > colour.G * 0.86f)
                return new Color(1, 1, 0, colour.A);
            return colour.Luminance > 0.24f ? new Color(1, 1, 1, colour.A) : new Color(0, 0, 0, Math.Max(colour.A, 0.96f));
        }
        var (degrees, saturation) = tone switch { PanelTone.Amber => (-88f, 1.2f), PanelTone.Blue => (88f, 1f), PanelTone.Magenta => (190f, 1f), _ => (0f, 1f) };
        if (degrees == 0)
            return colour;
        var (sin, cos) = MathF.SinCos(Mathf.DegToRad(degrees));
        float r = colour.R, g = colour.G, b = colour.B;
        float red = r * (0.213f + cos * 0.787f - sin * 0.213f) + g * (0.715f - cos * 0.715f - sin * 0.715f) + b * (0.072f - cos * 0.072f + sin * 0.928f);
        float green = r * (0.213f - cos * 0.213f + sin * 0.143f) + g * (0.715f + cos * 0.285f + sin * 0.140f) + b * (0.072f - cos * 0.072f - sin * 0.283f);
        float blue = r * (0.213f - cos * 0.213f - sin * 0.787f) + g * (0.715f - cos * 0.715f + sin * 0.715f) + b * (0.072f + cos * 0.928f + sin * 0.072f);
        (red, green, blue) = (Mathf.Clamp(red, 0, 1), Mathf.Clamp(green, 0, 1), Mathf.Clamp(blue, 0, 1));
        float grey = red * 0.213f + green * 0.715f + blue * 0.072f;
        return new Color(Mathf.Clamp(grey + (red - grey) * saturation, 0, 1), Mathf.Clamp(grey + (green - grey) * saturation, 0, 1), Mathf.Clamp(grey + (blue - grey) * saturation, 0, 1), colour.A);
    }

    [GeneratedRegex("#[0-9a-fA-F]{6}|#[0-9a-fA-F]{3}(?![0-9a-fA-F])")]
    private static partial Regex HexColours();

    // ---- Pieces ----

    private static readonly Lazy<Dictionary<string, string>> Shapes = new(() =>
    {
        using var stream = typeof(PanelKit).Assembly.GetManifestResourceStream("Branding.panel.svgs") ?? throw new InvalidOperationException("Missing the panel's drawings.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var shapes = new Dictionary<string, string>();
        string? name = null;
        while (reader.ReadLine() is { } line)
            if (line.StartsWith('@'))
                name = line[1..];
            else if (name is not null)
                shapes[name] = line;
        return shapes;
    });

    public static IEnumerable<string> PieceNames(string page) => Shapes.Value.Keys.Where(name => name.StartsWith(page + "-", StringComparison.Ordinal));

    /// <summary>The frame and what a taller window (4:3, 16:10) or a wider one (21:9) shows around it: lines and tubes go on there.</summary>
    private static readonly Rect2 Page = Frame.GrowIndividual(260, 200, 260, 200);

    /// <summary>Where a piece may be: the groups of the library are drawn at the top of their own space and moved to their rows.</summary>
    private static Rect2 Reach(string name) => name.StartsWith("library-head", StringComparison.Ordinal) || name.StartsWith("library-body", StringComparison.Ordinal)
        || name.StartsWith("library-plat", StringComparison.Ordinal) ? Page with { Position = new Vector2(Page.Position.X, -320) } : Page;

    private readonly record struct PieceKey(string Name, int Scale, PanelTone Tone, bool Contrast);
    private static readonly Dictionary<PieceKey, PanelPiece?> Ready = [];
    private static readonly Dictionary<PieceKey, Task<(Image Image, Rect2 Area)?>> Drawing = [];
    private static readonly ConcurrentDictionary<string, Rect2> Bounds = new();
    private static int _scaleInUse;

    /// <summary>
    /// A piece at the size of the screen; false while it is still being drawn, off the main thread. The pieces of another
    /// size of window or tone are let go as soon as a new one is asked for.
    /// </summary>
    public static bool TryPiece(string name, float scale, PanelTone tone, bool contrast, out PanelPiece? piece)
    {
        // Steps of a quarter: resizing the window does not draw everything again at each pixel.
        int step = Math.Clamp((int)MathF.Ceiling(scale * 4), 2, 16);
        if (_scaleInUse != step)
        {
            _scaleInUse = step;
            foreach (var old in Ready.Keys.Where(key => key.Scale != step).ToArray())
                Ready.Remove(old);
        }
        var key = new PieceKey(name, step, tone, contrast);
        if (Ready.TryGetValue(key, out piece))
            return true;
        if (!Shapes.Value.TryGetValue(name, out string? shape))
        {
            piece = Ready[key] = null;
            return true;
        }
        if (!Drawing.TryGetValue(key, out var task))
        {
            Drawing[key] = Task.Run(() => Rasterise(name, shape, step / 4f, tone, contrast));
            return false;
        }
        if (!task.IsCompleted)
            return false;
        Drawing.Remove(key);
        if (task.IsFaulted)
            GD.PushWarning($"Panel piece {name} could not be drawn ({task.Exception!.GetBaseException().GetType().Name}).");
        else if (task.Result is { } drawn)
            using (drawn.Image)
                piece = new PanelPiece(ImageTexture.CreateFromImage(drawn.Image), drawn.Area);
        Ready[key] = piece;
        return true;
    }

    /// <summary>Lets go of the pieces when another interface takes over.</summary>
    public static void Forget()
    {
        Ready.Clear();
        _scaleInUse = 0;
    }

    private static (Image, Rect2)? Rasterise(string name, string shape, float scale, PanelTone tone, bool contrast)
    {
        if (tone != PanelTone.Green || contrast)
            shape = HexColours().Replace(shape, match => "#" + Tone(new Color(match.Value), tone, contrast).ToHtml(false));
        // Once at a quarter of the size to know which part of the frame it takes, then only that part.
        if (!Bounds.TryGetValue(name, out var area))
        {
            var reach = Reach(name);
            using var sketch = Draw(shape, reach, 0.25f);
            var used = sketch.GetUsedRect();
            area = used.HasArea() ? new Rect2((Vector2)used.Position * 4 + reach.Position, (Vector2)used.Size * 4).Grow(5).Intersection(reach) : default;
            Bounds[name] = area;
        }
        if (!area.HasArea())
            return null;
        var image = Draw(shape, area, scale);
        // Without colour in the clear edges, they do not darken when the piece is drawn between two pixels.
        image.FixAlphaEdges();
        return (image, area);
    }

    private static Image Draw(string shape, Rect2 area, float scale)
    {
        string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        var image = new Image();
        var problem = image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(area.Size.X)}\" height=\"{N(area.Size.Y)}\" "
            + $"viewBox=\"{N(area.Position.X)} {N(area.Position.Y)} {N(area.Size.X)} {N(area.Size.Y)}\">{shape}</svg>", scale);
        if (problem != Error.Ok)
            throw new InvalidOperationException($"SVG: {problem}");
        return image;
    }
}

/// <summary>How the mesh is seen from a screen of the panel: each looks at the same cylinder from another place.</summary>
public sealed record PanelView(float Yaw = 0, float Pitch = 0, float Cell = 0.052f, float Turn = 0, float X = 512, float Y = 330, float Bright = 1,
    string Line = "0b8f12", string Near = "000f02", string Middle = "011a03", string Far = "022c06");

/// <summary>
/// The background: pentagons on a cylinder seen from inside, as the original's wires. The tiling repeats, so the distance
/// to its nearest edge is worked out once for one tile and the shader only bends it.
/// </summary>
public partial class PanelMesh : ColorRect
{
    private const int TileSize = 256;
    private static ImageTexture? _tile;
    private static Task<Image>? _making;
    private static Shader? _shader;
    private readonly ShaderMaterial _material = new();
    private readonly float[] _values = new float[7];
    private readonly Color[] _colours = new Color[4];
    private double _drift;

    public PanelView View { get; private set; } = new();
    public PanelTone Tone { get; set; }
    public bool Contrast { get; set; }
    /// <summary>The mesh drifts slowly; otherwise it stays as in the canvas.</summary>
    public bool Moving { get; set; }
    /// <summary>How far the view has turned inside the sphere, in radians: the way to the player goes to its right.</summary>
    public float Turned { get; set; }
    /// <summary>
    /// The two spheres of the way from a screen to another, over black: their centre and radius in the units of the canvas.
    /// Null inside a sphere, where the mesh fills the window.
    /// </summary>
    public (Vector3 Leaving, Vector3 Entering)? Spheres { get; set; }
    /// <summary>The radius from which a sphere fills the whole window.</summary>
    public float Reach => PanelKit.Frame.Size.X / 2 * Math.Max(1, Size.Length() / Math.Max(1, Size.Y) / (PanelKit.Frame.Size.Length() / PanelKit.Frame.Size.Y)) * 1.2f;

    public PanelMesh()
    {
        Name = "PanelMesh";
        MouseFilter = MouseFilterEnum.Ignore;
        _making ??= _tile is null ? Task.Run(MakeTile) : null;
        _material.Shader = _shader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform sampler2D tile : repeat_enable, filter_linear;
                uniform float ready = 0.0;
                uniform vec2 frame_origin;
                uniform vec2 frame_size;
                uniform float yaw; uniform float pitch; uniform float cell; uniform float turn; uniform vec2 centre; uniform float bright;
                uniform float journey = 0.0; uniform vec3 leaving; uniform vec3 entering; uniform float reach = 800.0; uniform vec2 middle;
                uniform vec4 line_colour; uniform vec4 near_colour; uniform vec4 middle_colour; uniform vec4 far_colour;
                void fragment() {
                    vec2 raw = frame_origin + UV * frame_size, at = raw;
                    float pixel = frame_size.x * length(vec2(dFdx(UV.x), dFdy(UV.x)));
                    vec3 ball = vec3(middle, reach);
                    float edge = -reach;
                    if (journey > 0.5) {
                        float first = length(raw - leaving.xy) - leaving.z, second = length(raw - entering.xy) - entering.z;
                        ball = second < first ? entering : leaving;
                        edge = min(first, second);
                        // The nearer to its edge, the more of the inside is seen, as through glass.
                        vec2 v = (raw - ball.xy) / max(ball.z, 1.0);
                        float bend = 1.0 / sqrt(max(0.12, 1.0 - dot(v, v) * 0.86));
                        at = middle + v * reach * mix(bend, 1.0, smoothstep(0.35, 1.0, ball.z / reach));
                    }
                    float away = length(at - vec2(500.0, 330.0)) / 760.0;
                    vec3 back = away < 0.5 ? mix(near_colour.rgb, middle_colour.rgb, away * 2.0) : mix(middle_colour.rgb, far_colour.rgb, clamp(away * 2.0 - 1.0, 0.0, 1.0));
                    vec2 p = (at - centre) / 360.0;
                    float angle = atan(p.x) + asin(clamp(p.x * 0.26 / sqrt(1.0 + p.x * p.x), -1.0, 1.0));
                    float z = cos(angle) + 0.26;
                    vec2 q = vec2(angle - yaw, p.y * z - pitch) / cell;
                    float s = sin(turn), c = cos(turn);
                    q = vec2(c * q.x + s * q.y, c * q.y - s * q.x);
                    // The lattice of the flowers: 4·e0 + e1 and 4·e1 + e2, with e at 60 degrees.
                    vec2 a = vec2(4.5, 0.8660254), b = vec2(1.5, 4.3301270);
                    float area = a.x * b.y - a.y * b.x;
                    vec2 uv = vec2(q.x * b.y - q.y * b.x, a.x * q.y - a.y * q.x) / area;
                    vec2 far = texture(tile, uv).rg * 1.2;
                    // Canvas units per unit of the tiling, from how much the lattice moves across a pixel.
                    vec2 dx = dFdx(q), dy = dFdy(q);
                    float unit = (frame_size.x * length(vec2(dFdx(UV.x), dFdy(UV.x)))) / max(0.00001, sqrt(abs(dx.x * dy.y - dx.y * dy.x)));
                    float depth = min(1.0, length((at - vec2(512.0, 330.0)) / vec2(700.0, 520.0))) * 4.4;
                    float alpha = 0.0;
                    for (int i = 0; i < 2; i++) {
                        float level = min(5.0, depth - 0.4 + (i == 0 ? 1.0 : 0.0));
                        float wide = (0.9 + max(level, 0.0) * 0.32) * 0.5 * 0.94;
                        float d = (i == 0 ? far.r : far.g) * unit;
                        alpha = max(alpha, (0.10 + max(level, 0.0) * 0.105) * (1.0 - smoothstep(wide - pixel * 0.6, wide + pixel * 0.6, d)));
                    }
                    vec3 col = mix(back, line_colour.rgb, clamp(alpha * bright, 0.0, 1.0) * ready);
                    if (journey > 0.5) {
                        float away_ = 1.0 - clamp(ball.z / reach, 0.0, 1.0);
                        vec3 light = mix(line_colour.rgb, vec3(1.0, 1.0, 0.75), 0.25);
                        // From outside, the sphere is lit from within, with a bright skin and a glow in the dark around it.
                        float inner = clamp(-edge / max(ball.z, 1.0), 0.0, 1.0);
                        col += line_colour.rgb * away_ * (0.55 * pow(1.0 - inner, 3.0) + 0.22 * inner);
                        col += light * away_ * exp(-abs(edge) / (2.0 + ball.z * 0.02)) * 0.9;
                        // Both glows add up, so the dark between them has no edge.
                        vec3 dark = vec3(0.0);
                        for (int i = 0; i < 2; i++) {
                            vec3 one = i == 0 ? leaving : entering;
                            dark += line_colour.rgb * (1.0 - clamp(one.z / reach, 0.0, 1.0)) * 0.38 * exp(-max(length(raw - one.xy) - one.z, 0.0) / (12.0 + one.z * 0.35)) * smoothstep(0.0, 60.0, one.z);
                        }
                        // A thread of light joins both spheres.
                        vec2 line = entering.xy - leaving.xy;
                        float along = clamp(dot(raw - leaving.xy, line) / max(1.0, dot(line, line)), 0.0, 1.0);
                        dark += line_colour.rgb * 0.3 * exp(-length(raw - leaving.xy - line * along) / 5.0) * step(1.0, min(leaving.z, entering.z));
                        col = mix(col, dark, smoothstep(-pixel, pixel, edge));
                    }
                    COLOR = vec4(col, 1.0);
                }
                """
        };
        Material = _material;
        Look(View, instant: true);
    }

    /// <summary>Looks at the mesh from a screen; the change glides unless <paramref name="instant"/>.</summary>
    public void Look(PanelView view, bool instant)
    {
        View = view;
        if (instant)
            Glide(1);
    }

    private void Glide(float part)
    {
        float[] to = [View.Yaw, View.Pitch, View.Cell, View.Turn, View.X, View.Y, View.Bright];
        for (int index = 0; index < to.Length; index++)
            _values[index] = Mathf.Lerp(_values[index], to[index], part);
        string[] colours = [View.Line, View.Near, View.Middle, View.Far];
        for (int index = 0; index < colours.Length; index++)
            _colours[index] = _colours[index].Lerp(new Color(colours[index]), part);
    }

    public override void _Process(double delta)
    {
        if (_tile is null && _making is { IsCompleted: true })
        {
            if (_making.IsCompletedSuccessfully)
                using (var image = _making.Result)
                    _tile = ImageTexture.CreateFromImage(image);
            _making = null;
        }
        if (_tile is not null)
        {
            _material.SetShaderParameter("tile", _tile);
            _material.SetShaderParameter("ready", Contrast ? 0f : 1f);
        }
        if (Moving)
        {
            _drift += delta;
            Glide(1 - MathF.Exp(-(float)delta * 6));
        }
        else
            Glide(1);
        // The frame of the canvas, fitted inside the window; the mesh goes on past it.
        float scale = Math.Max(0.01f, Math.Min(Size.X / PanelKit.Frame.Size.X, Size.Y / PanelKit.Frame.Size.Y));
        var whole = Size / scale;
        _material.SetShaderParameter("frame_origin", PanelKit.Frame.GetCenter() - whole / 2);
        _material.SetShaderParameter("frame_size", whole);
        _material.SetShaderParameter("yaw", _values[0] + Turned + (float)(_drift * 0.006));
        _material.SetShaderParameter("pitch", _values[1] + 0.02f * MathF.Sin((float)_drift * 0.07f));
        _material.SetShaderParameter("journey", Spheres is null ? 0f : 1f);
        if (Spheres is { } spheres)
        {
            _material.SetShaderParameter("leaving", spheres.Leaving);
            _material.SetShaderParameter("entering", spheres.Entering);
            _material.SetShaderParameter("reach", Reach);
            _material.SetShaderParameter("middle", PanelKit.Frame.GetCenter());
        }
        _material.SetShaderParameter("cell", _values[2]);
        _material.SetShaderParameter("turn", Mathf.DegToRad(_values[3]));
        _material.SetShaderParameter("centre", new Vector2(_values[4], _values[5]));
        _material.SetShaderParameter("bright", _values[6]);
        string[] names = ["line_colour", "near_colour", "middle_colour", "far_colour"];
        for (int index = 0; index < names.Length; index++)
            _material.SetShaderParameter(names[index], Contrast ? Colors.Black : PanelKit.Tone(_colours[index], Tone, false));
    }

    /// <summary>One tile of the lattice: the distance to the nearest edge from a flower's centre (red) and to the others (green).</summary>
    private static Image MakeTile()
    {
        var e = Enumerable.Range(0, 6).Select(index => Vector2.Right.Rotated(index * MathF.PI / 3)).ToArray();
        Vector2 a = 4 * e[0] + e[1], b = 4 * e[1] + e[2];
        var spokes = new List<(Vector2 From, Vector2 To)>();
        var others = new List<(Vector2 From, Vector2 To)>();
        for (int i = -1; i <= 2; i++)
            for (int j = -1; j <= 2; j++)
                for (int k = 0; k < 6; k++)
                {
                    Vector2 c = i * a + j * b, p = c + 2 * e[k], q = p + e[(k + 1) % 6], r = q + e[(k + 2) % 6], s = c + 2 * e[(k + 1) % 6];
                    spokes.Add((c, p));
                    others.Add((p, q));
                    others.Add((q, r));
                    others.Add((r, s));
                }
        var data = new byte[TileSize * TileSize * 2];
        static byte Nearest(Vector2 at, List<(Vector2 From, Vector2 To)> edges)
        {
            float best = float.MaxValue;
            foreach (var (from, to) in edges)
            {
                var along = to - from;
                float part = Math.Clamp((at - from).Dot(along) / along.LengthSquared(), 0, 1);
                best = Math.Min(best, at.DistanceSquaredTo(from + along * part));
            }
            return (byte)Math.Round(Math.Clamp(MathF.Sqrt(best) / 1.2f, 0, 1) * 255);
        }
        Parallel.For(0, TileSize, y =>
        {
            for (int x = 0; x < TileSize; x++)
            {
                var at = (x + 0.5f) / TileSize * a + (y + 0.5f) / TileSize * b;
                data[(y * TileSize + x) * 2] = Nearest(at, spokes);
                data[(y * TileSize + x) * 2 + 1] = Nearest(at, others);
            }
        });
        return Image.CreateFromData(TileSize, TileSize, false, Image.Format.Rg8, data);
    }
}

/// <summary>The moments with a sound: the original has its own way in and out of each part.</summary>
public enum PanelCue
{
    Move, BarDown, BarUp, Confirm, Back, Page, PageBack, GamesIn, GamesOut, LibraryIn, LibraryOut, MusicIn, MusicOut, PlayerIn, PlayerOut,
    SettingsIn, SettingsOut, LookIn, LookOut, Key, Launch, Error
}

/// <summary>
/// The panel's sounds. As the XMB's, the originals of the personal installation come with the program (personal-panel, beside
/// the executable; never in Git nor in a public distribution); PRISM's own, in the same manner, stand in for the ones missing.
/// </summary>
public partial class PanelSounds : Node
{
    private const int Rate = 32000;
    /// <summary>The level of every original against the rest of the launcher; between them they keep the original's balance.</summary>
    private const float OriginalDb = -9, CueDb = -13;
    /// <summary>The ambient volume starts at 30 % and the interface's at 70 %: with this, both keep the original's balance as they come.</summary>
    private const float AmbienceDb = OriginalDb + 7;
    private static readonly Dictionary<PanelCue, AudioStreamWav> Streams = [];
    private static readonly Dictionary<string, AudioStream?> Originals = [];
    private static AudioStreamWav? _hum;

    internal static string PersonalFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-panel"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-panel");

    /// <summary>The original's own file for each cue, with the moment and the volume its scripts give it.</summary>
    private static (string File, float Volume) Original(PanelCue cue) => cue switch
    {
        PanelCue.Move => ("Global Scroll Beep", 0.85f),
        PanelCue.BarDown => ("Global Main MenuFwd3ver2", 0.9f),
        PanelCue.BarUp => ("Global Main MenuBack3ver2", 0.9f),
        PanelCue.Confirm => ("Global A Button Select", 0.92f),
        PanelCue.Back => ("Global B Button Back", 0.92f),
        PanelCue.Key => ("Global Keyboard Stroke 1", 0.9f),
        PanelCue.Error => ("Global Error Message B", 0.85f),
        PanelCue.Page => ("Games Info Screen In MSurr", 0.92f),
        PanelCue.PageBack => ("Games Info Screen Out MSurr", 0.92f),
        PanelCue.GamesIn => ("Games Main Menu In_LR", 0.92f),
        PanelCue.GamesOut => ("Games Main Menu Out_LR", 0.92f),
        PanelCue.LibraryIn => ("Games Sub Menu In_LR", 0.92f),
        PanelCue.LibraryOut => ("Games Sub Menu Out_LR", 0.92f),
        PanelCue.MusicIn => ("Music Main Menu In_LR", 0.92f),
        PanelCue.MusicOut => ("Music Main Menu Out_LR", 0.92f),
        PanelCue.PlayerIn => ("Music Select Track In_LR", 0.92f),
        PanelCue.PlayerOut => ("Music Select Track Out_LR", 0.92f),
        PanelCue.SettingsIn => ("Settings Main Menu In_LR", 0.92f),
        PanelCue.SettingsOut => ("Settings Main Menu Out_LR", 0.92f),
        PanelCue.LookIn => ("Settings Sub Menu In_LR", 0.92f),
        PanelCue.LookOut => ("Settings Sub Menu Out_LR", 0.92f),
        _ => ("Memory Games Select", 0.9f)
    };

    /// <summary>The three backgrounds of the original, one of them at random.</summary>
    private static readonly string[] Backgrounds = ["AMB_12_HYDROTHUNDER_LR", "AMB_06_COMMUNICATION_LR", "AMB_05_ENGINEROOM_LR"];

    /// <summary>
    /// The sounds that break in now and then, as in the original: steam, far voices, radio talk with its static and the
    /// control room, each group with its own wait in seconds and up to how many more, at random. The waits are about 1.6 times
    /// the original ones (instrucción del usuario, 2026-12-24).
    /// </summary>
    private static readonly (float Wait, float More, float Volume, string[] Files)[] Occasional =
    [
        (100, 35, 0.8f, [.. Enumerable.Range(1, 7).Select(index => $"AMB_EC_Steam{index}")]),
        (200, 50, 0.8f, [.. Enumerable.Range(1, 12).Select(index => $"AMB_EC_Voices{index}")]),
        (75, 25, 0.85f, [.. Enumerable.Range(1, 9).Select(index => $"comm voice {index}"), .. Enumerable.Range(1, 4).Select(index => $"comm static {index}")]),
        (480, 100, 0.85f, ["AMB_EC_Pinger1", "Control Room Loop", "Control Room Loop ver2"])
    ];

    /// <summary>Every original the panel knows how to use, for the check of an installation.</summary>
    internal static IEnumerable<string> Known => Enum.GetValues<PanelCue>().Select(cue => Original(cue).File).Concat(Backgrounds).Concat(Occasional.SelectMany(group => group.Files));

    /// <summary>One of the originals, read the first time it is needed; nothing when it did not come with the program.</summary>
    internal static AudioStream? Load(string name)
    {
        if (Originals.TryGetValue(name, out var known))
            return known;
        AudioStream? stream = null;
        foreach (string extension in new[] { ".ogg", ".wav" })
        {
            string file = Path.Combine(PersonalFolder, name + extension);
            try
            {
                if (stream is not null || !File.Exists(file) || new FileInfo(file).Length > 32 * 1024 * 1024)
                    continue;
                byte[] bytes = File.ReadAllBytes(file);
                stream = extension == ".wav" ? AudioStreamWav.LoadFromBuffer(bytes) : AudioStreamOggVorbis.LoadFromBuffer(bytes);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                GD.Print($"Panel sound unavailable: {error.GetType().Name}");
            }
        }
        return Originals[name] = stream;
    }

    private readonly AudioStreamPlayer[] _players = [new(), new(), new(), new(), new(), new()];
    private readonly AudioStreamPlayer _background = new() { Name = "PanelAmbience", Bus = AmbientMusic.Bus, VolumeDb = -80 };
    private readonly AudioStreamPlayer _event = new() { Name = "PanelAmbientEvent", Bus = AmbientMusic.Bus };
    private readonly double[] _waits = [.. Occasional.Select(Wait)];
    private int _next;
    private ulong _lastMove;

    public bool Enabled { get; set; } = true;
    /// <summary>The background and the sounds that break in, apart from the clicks of the menu.</summary>
    public bool Ambience { get; set; } = true;
    /// <summary>Asked every frame: the ambience gives way to music, videos and games.</summary>
    public Func<bool> Quiet { get; set; } = () => false;
    public PanelCue? LastCue { get; private set; }
    internal bool Sounding => _background.Playing;

    public PanelSounds()
    {
        Name = "PanelSounds";
        foreach (var player in _players)
            AddChild(player);
        AddChild(_background);
        AddChild(_event);
        _background.Finished += () => _background.Play();
    }

    private static double Wait((float Wait, float More, float, string[]) group) => group.Wait + Random.Shared.NextDouble() * group.More;

    public void Play(PanelCue cue)
    {
        if (!Enabled || !IsInsideTree())
            return;
        if (cue is PanelCue.Move or PanelCue.BarDown or PanelCue.BarUp)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _lastMove < 45)
                return;
            _lastMove = now;
        }
        var player = _players[_next];
        _next = (_next + 1) % _players.Length;
        var custom = SoundPacks.Custom("panel", Pack(cue));
        var (file, volume) = Original(cue);
        var original = custom is null ? Load(file) : null;
        SoundPacks.Prepare(player, original is null ? CueDb : OriginalDb + Mathf.LinearToDb(volume));
        player.Stream = custom ?? original ?? (Streams.TryGetValue(cue, out var stream) ? stream : Streams[cue] = Make(cue));
        player.Play();
        LastCue = cue;
    }

    /// <summary>The name of a cue in a custom pack, which has one for every way in and out.</summary>
    private static string Pack(PanelCue cue) => cue switch
    {
        PanelCue.Key or PanelCue.BarDown or PanelCue.BarUp => "move",
        PanelCue.Move or PanelCue.Confirm or PanelCue.Back or PanelCue.Launch or PanelCue.Error => cue.ToString().ToLowerInvariant(),
        _ => "open"
    };

    public override void _Process(double delta)
    {
        bool on = Enabled && Ambience && !Quiet();
        bool original = _background.Playing ? _background.Stream != _hum : Backgrounds.Any(name => Originals.GetValueOrDefault(name) is not null);
        if (on && !_background.Playing)
        {
            // Another one each time the panel comes back, as the original.
            var found = Load(Backgrounds[Random.Shared.Next(Backgrounds.Length)]);
            original = found is not null;
            if (found is AudioStreamOggVorbis endless)
                endless.Loop = true;
            _background.Stream = found ?? (_hum ??= Hum());
            _background.Play();
        }
        float level = on ? original ? AmbienceDb + Mathf.LinearToDb(0.95f) : -34 : -80;
        // Two seconds to come in or out.
        _background.VolumeDb = Mathf.MoveToward(Math.Max(_background.VolumeDb, on ? -50 : -80), level, (float)delta * 25);
        if (!on)
        {
            if (_background.Playing && _background.VolumeDb <= -60)
                (_background.VolumeDb, _background.Playing) = (-80, false);
            _event.VolumeDb = Mathf.MoveToward(_event.VolumeDb, -80, (float)delta * 40);
            if (_event.Playing && _event.VolumeDb <= -60)
                _event.Stop();
            return;
        }
        for (int group = 0; group < _waits.Length; group++)
        {
            // The clocks run on; one that is due waits for the sound in course to end.
            _waits[group] = Math.Max(0, _waits[group] - delta);
            if (_waits[group] > 0 || _event.Playing)
                continue;
            var (_, _, volume, files) = Occasional[group];
            _waits[group] = Wait(Occasional[group]);
            if (Load(files[Random.Shared.Next(files.Length)]) is not { } sound)
                continue;
            (_event.Stream, _event.VolumeDb) = (sound, AmbienceDb + Mathf.LinearToDb(volume));
            _event.Play();
        }
    }

    private static AudioStreamWav Make(PanelCue cue) => cue switch
    {
        PanelCue.Move or PanelCue.BarDown or PanelCue.BarUp or PanelCue.Key => Sound(0.07, t => Tone(420, t) * Decay(t, 0.012) * 0.5 + Air(t) * Decay(t, 0.006) * 0.35),
        PanelCue.Confirm => Sound(0.34, t => Tone(196 + 150 * Math.Min(1, t * 9), t) * Decay(t, 0.07) * 0.55 + Air(t) * Decay(t, 0.03) * 0.3 + Tone(588, t) * Decay(t, 0.05) * 0.16),
        PanelCue.Back => Sound(0.3, t => Tone(330 - 160 * Math.Min(1, t * 7), t) * Decay(t, 0.065) * 0.5 + Air(t) * Decay(t, 0.03) * 0.25),
        PanelCue.Error => Sound(0.26, t => (Tone(130, t) + Tone(138, t)) * Decay(t, 0.08) * 0.4),
        PanelCue.Launch => Sound(1.3, t => (Tone(98, t) + Tone(147, t) * 0.7 + Tone(196, t) * 0.5) * Decay(t, 0.42) * 0.4 + Air(t) * Decay(t, 0.2) * 0.2),
        _ => Sound(0.55, t => Air(t) * Math.Sin(Math.Min(1, t / 0.5) * Math.PI) * 0.22 + Tone(98, t) * Decay(t, 0.16) * 0.4)
    };

    /// <summary>Four seconds that join their own beginning: every tone fits a whole number of times.</summary>
    private static AudioStreamWav Hum()
    {
        var hum = Sound(4, t => 0.3 * Tone(55, t) + 0.16 * Tone(110.25, t) * (1 + 0.5 * Tone(0.25, t)) + 0.07 * Tone(164.75, t) * (1 + Tone(0.5, t)) + 0.03 * Tone(330, t) * (1 + Tone(0.75, t)), fade: false);
        (hum.LoopMode, hum.LoopBegin, hum.LoopEnd) = (AudioStreamWav.LoopModeEnum.Forward, 0, 4 * Rate);
        return hum;
    }

    private static double Tone(double hertz, double t) => Math.Sin(2 * Math.PI * hertz * t);
    private static double Decay(double t, double length) => Math.Exp(-t / length);
    /// <summary>Soft noise: the same every time, without its highest part.</summary>
    private static double Air(double t)
    {
        double at = t * 5200;
        int step = (int)at;
        static double Grain(int index) => ((uint)(index * 2654435761u) >> 8) / 8388608.0 - 1;
        return Mathf.Lerp(Grain(step), Grain(step + 1), at - step);
    }

    private static AudioStreamWav Sound(double seconds, Func<double, double> wave, bool fade = true)
    {
        int length = (int)(seconds * Rate);
        var data = new byte[length * 2];
        for (int index = 0; index < length; index++)
        {
            double t = index / (double)Rate;
            double edge = fade ? Math.Min(1, t / 0.002) * Math.Min(1, (seconds - t) / 0.02) : 1;
            int sample = Math.Clamp((int)(wave(t) * edge * 20000), short.MinValue, short.MaxValue);
            data[index * 2] = (byte)sample;
            data[index * 2 + 1] = (byte)(sample >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
    }
}
