using Godot;

/// <summary>
/// Draws a digital clock in the units of its mock-ups: a widget is 168 units tall, and as wide as its shape allows
/// (168 for a square, about 376 for a 2 × 1 widget). Larger squares scale the square layout.
/// </summary>
internal sealed class GridClockCanvas
{
    public const float Height = 168;
    private readonly Control _face;
    private readonly Vector2 _origin;
    public readonly float K;
    public readonly float W;
    public readonly bool Wide;
    public float H => Height;

    /// <param name="stretch">Uses the whole area at any proportion (pictures in 2 × 2 and 3 × 2): 168 high and as wide as it is.</param>
    public GridClockCanvas(Control face, Rect2 area, bool stretch = false)
    {
        _face = face;
        Wide = stretch ? area.Size.X > area.Size.Y * 1.2f : area.Size.X > area.Size.Y * 1.5f;
        K = (Wide || stretch ? area.Size.Y : Mathf.Min(area.Size.X, area.Size.Y)) / Height;
        W = Wide || stretch ? area.Size.X / K : Height;
        // A square layout stays centred if the area is not exactly square.
        _origin = area.Position + (Wide || stretch ? Vector2.Zero : (area.Size - new Vector2(Height, Height) * K) / 2);
    }

    public Vector2 P(float x, float y) => _origin + new Vector2(x, y) * K;
    private Vector2 P(Vector2 point) => _origin + point * K;

    public void Fill(Color colour) => Rect(-1, -1, W + 2, H + 2, colour);

    public void Rect(float x, float y, float w, float h, Color colour) => _face.DrawRect(new Rect2(P(x, y), new Vector2(w, h) * K), colour);

    /// <summary>A gradient from the top edge to the bottom edge of a rectangle.</summary>
    public void Vertical(Color top, Color bottom, float x = -1, float y = -1, float w = -1, float h = -1)
    {
        if (w < 0) { x = -1; y = -1; w = W + 2; h = H + 2; }
        _face.DrawPolygon([P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h)], [top, top, bottom, bottom]);
    }

    public void Horizontal(Color left, Color right, float x, float y, float w, float h) =>
        _face.DrawPolygon([P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h)], [left, right, right, left]);

    /// <summary>A diagonal gradient over the whole widget, from the top left to the bottom right, through an optional middle colour.</summary>
    public void Diagonal(Color from, Color to, Color? middle = null)
    {
        var centre = middle ?? from.Lerp(to, 0.5f);
        Vector2 a = P(-1, -1), b = P(W + 1, -1), c = P(W + 1, H + 1), d = P(-1, H + 1);
        _face.DrawPolygon([a, b, c, d], [from, centre, to, centre]);
    }

    /// <summary>A radial gradient as a fan of triangles: an ellipse that fades from its centre outwards.</summary>
    public void Radial(float x, float y, float rx, float ry, Color inner, Color outer, int segments = 48)
    {
        var centre = P(x, y);
        for (int index = 0; index < segments; index++)
        {
            float a = index * Mathf.Tau / segments, b = (index + 1) * Mathf.Tau / segments;
            _face.DrawPolygon([centre, P(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry), P(x + Mathf.Cos(b) * rx, y + Mathf.Sin(b) * ry)],
                [inner, outer, outer]);
        }
    }

    /// <summary>A soft glow: the radial gradient with a transparent edge.</summary>
    public void Glow(float x, float y, float rx, float ry, Color colour) => Radial(x, y, rx, ry, colour, new Color(colour, 0));

    public void Round(float x, float y, float w, float h, float radius, Color fill, Color? border = null, float borderWidth = 0)
    {
        var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
        box.SetCornerRadiusAll(Mathf.RoundToInt(radius * K));
        if (border is { } edge && borderWidth > 0)
        {
            box.BorderColor = edge;
            box.SetBorderWidthAll(Mathf.Max(1, Mathf.RoundToInt(borderWidth * K)));
        }
        _face.DrawStyleBox(box, new Rect2(P(x, y), new Vector2(w, h) * K));
    }

    /// <summary>A blurred shadow under a rounded box, as a few widening translucent layers.</summary>
    public void Shadow(float x, float y, float w, float h, float radius, float blur, Color colour)
    {
        for (int layer = 3; layer >= 1; layer--)
        {
            float grow = blur * layer / 3;
            Round(x - grow, y - grow, w + grow * 2, h + grow * 2, radius + grow, new Color(colour, colour.A / 3));
        }
    }

    public void Circle(float x, float y, float r, Color colour) => _face.DrawCircle(P(x, y), r * K, colour, true, -1, true);

    public void Outline(float x, float y, float r, float width, Color colour) =>
        _face.DrawArc(P(x, y), r * K, 0, Mathf.Tau, 64, colour, Mathf.Max(1, width * K), true);

    /// <summary>An arc from an angle in turns, clockwise from twelve o'clock.</summary>
    public void Arc(float x, float y, float r, float from, float to, float width, Color colour, int points = 64)
    {
        if (to - from <= 0.0001f)
            return;
        float start = -Mathf.Pi / 2 + from * Mathf.Tau, end = -Mathf.Pi / 2 + to * Mathf.Tau;
        _face.DrawArc(P(x, y), r * K, start, end, Mathf.Max(4, (int)(points * (to - from))), colour, Mathf.Max(1, width * K), true);
    }

    public void Line(float x1, float y1, float x2, float y2, float width, Color colour) =>
        _face.DrawLine(P(x1, y1), P(x2, y2), colour, Mathf.Max(1, width * K), true);

    /// <summary>A line with round ends.</summary>
    public void Stroke(float x1, float y1, float x2, float y2, float width, Color colour)
    {
        Line(x1, y1, x2, y2, width, colour);
        Circle(x1, y1, width / 2, colour);
        Circle(x2, y2, width / 2, colour);
    }

    public void Poly(Color colour, params float[] points)
    {
        var vertices = new Vector2[points.Length / 2];
        for (int index = 0; index < vertices.Length; index++)
            vertices[index] = P(points[index * 2], points[index * 2 + 1]);
        _face.DrawColoredPolygon(vertices, colour);
    }

    public void PolyLine(Color colour, float width, params Vector2[] points)
    {
        var vertices = points.Select(P).ToArray();
        _face.DrawPolyline(vertices, colour, Mathf.Max(1, width * K), true);
    }

    /// <summary>
    /// Text placed by the middle of its capital letters: what a mock-up's line box centres. Returns its width in units.
    /// The size shrinks to fit <paramref name="maxWidth"/>; spacing is extra space between letters, in ems.
    /// </summary>
    public float Text(Font font, string text, float x, float y, float size, Color colour, HorizontalAlignment align = HorizontalAlignment.Left,
        float maxWidth = 0, float spacing = 0, Color? shadow = null, Vector2? shadowOffset = null)
    {
        if (text.Length == 0 || size <= 0)
            return 0;
        float width = Measure(font, text, size, spacing);
        if (maxWidth > 0 && width > maxWidth)
        {
            size *= maxWidth / width;
            width = Measure(font, text, size, spacing);
        }
        float left = align switch { HorizontalAlignment.Center => x - width / 2, HorizontalAlignment.Right => x - width, _ => x };
        if (shadow is { } dark)
            Draw(font, text, left + (shadowOffset?.X ?? 0), y + (shadowOffset?.Y ?? 0), size, spacing, dark);
        Draw(font, text, left, y, size, spacing, colour);
        return width;
    }

    /// <summary>The size at which text fits a width, no larger than <paramref name="size"/>.</summary>
    public float Fit(Font font, string text, float size, float maxWidth, float spacing = 0)
    {
        float width = Measure(font, text, size, spacing);
        return width > maxWidth && width > 0 ? size * maxWidth / width : size;
    }

    public float Measure(Font font, string text, float size, float spacing = 0)
    {
        int pixels = Pixels(size);
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, pixels).X / K;
        return width + (spacing > 0 ? spacing * size * Math.Max(0, text.Length - 1) : 0);
    }

    private int Pixels(float size) => Mathf.Max(1, Mathf.RoundToInt(size * K));

    private void Draw(Font font, string text, float x, float y, float size, float spacing, Color colour)
    {
        int pixels = Pixels(size);
        // The middle of the capitals sits on y: the baseline is half a cap height below.
        float baseline = y + Cap(font, pixels) / K / 2;
        if (spacing <= 0)
        {
            _face.DrawString(font, P(x, baseline), text, HorizontalAlignment.Left, -1, pixels, colour);
            return;
        }
        float at = x;
        foreach (char letter in text)
        {
            string glyph = letter.ToString();
            _face.DrawString(font, P(at, baseline), glyph, HorizontalAlignment.Left, -1, pixels, colour);
            at += font.GetStringSize(glyph, HorizontalAlignment.Left, -1, pixels).X / K + spacing * size;
        }
    }

    private static readonly Dictionary<(ulong, int), float> Caps = [];

    /// <summary>The height of a capital letter, measured once per font and size.</summary>
    private static float Cap(Font font, int pixels)
    {
        var key = (font.GetRid().Id, pixels);
        if (Caps.TryGetValue(key, out float cap))
            return cap;
        var glyph = font.GetCharSize('H', pixels);
        // The ascent includes space above capitals; about 0.72 of it is the capital height of the system fonts used.
        cap = font.GetAscent(pixels) * 0.72f;
        if (Caps.Count > 512)
            Caps.Clear();
        Caps[key] = glyph.Y > 0 ? Math.Min(cap, glyph.Y) : cap;
        return Caps[key];
    }

    /// <summary>A picture covering a rectangle, cropped around a focus point between 0 and 1.</summary>
    public void Cover(Texture2D texture, float x, float y, float w, float h, float focusX = 0.5f, float focusY = 0.5f, Color? modulate = null)
    {
        var size = texture.GetSize();
        float scale = Mathf.Max(w / size.X, h / size.Y);
        var visible = new Vector2(w, h) / scale;
        var start = new Vector2((size.X - visible.X) * focusX, (size.Y - visible.Y) * focusY);
        _face.DrawTextureRectRegion(texture, new Rect2(P(x, y), new Vector2(w, h) * K), new Rect2(start, visible), modulate ?? Colors.White);
    }

    /// <summary>A picture at a given width or height, keeping its proportions; returns its size in units.</summary>
    public Vector2 Picture(Texture2D texture, float x, float y, float w = 0, float h = 0, Color? modulate = null)
    {
        var size = texture.GetSize();
        if (w <= 0) w = h * size.X / size.Y;
        if (h <= 0) h = w * size.Y / size.X;
        _face.DrawTextureRect(texture, new Rect2(P(x, y), new Vector2(w, h) * K), false, modulate ?? Colors.White);
        return new Vector2(w, h);
    }

    /// <summary>Turns what is drawn next around a point; <see cref="Straight"/> ends it.</summary>
    public void Turn(float degrees, float x, float y)
    {
        var pivot = P(x, y);
        _face.DrawSetTransformMatrix(new Transform2D(Mathf.DegToRad(degrees), pivot) * new Transform2D(0, -pivot));
    }

    public void Straight() => _face.DrawSetTransformMatrix(Transform2D.Identity);
}
