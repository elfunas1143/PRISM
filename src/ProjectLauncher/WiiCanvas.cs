using Godot;
using ProjectLauncher.Core;

/// <summary>The colours of the Wii menu for a look of the user's: the accent, the light or dark plastic, or high contrast.</summary>
public sealed class WiiInk(WiiColour colour, bool dark, bool contrast)
{
    private static readonly string[] Accents = ["34beed", "63c132", "f27fb2", "ff9f2e", "a07be8"];
    private static readonly string[] Deeps = ["1b7fa3", "3a7d18", "b03e74", "a85e06", "6a46b4"];
    private static readonly string[] Heads = ["2b93bd", "4a9a26", "cf5a90", "d97b12", "7f59cc"];
    public static readonly WiiInk Usual = new(WiiColour.Blue, false, false);
    public bool Dark { get; } = dark;
    public bool Contrast { get; } = contrast;
    public Color Accent { get; } = contrast ? Colors.Yellow : new(Accents[(int)colour]);
    /// <summary>The accent as ink over white.</summary>
    public Color Deep { get; } = contrast ? Colors.Yellow : new(Deeps[(int)colour]);
    /// <summary>The band at the top of a window.</summary>
    public Color Head { get; } = contrast ? Colors.Black : new(Heads[(int)colour]);
    public Color Tint => Contrast ? new("404000") : Colors.White.Lerp(Accent, 0.24f);
    public Color Text => Contrast ? Colors.White : new("4a4d52");
    public Color Strong => Contrast ? Colors.White : new("3c3f44");
    public Color Soft => Contrast ? Colors.White : new("5c6067");
    /// <summary>What is written on the bar of the menu.</summary>
    public Color OnBar => Contrast ? Colors.White : Dark ? new("f0f1f3") : new("7a7e86");
    public Color Edge => Contrast ? Colors.White : new("a4a7ac");
    public string[] Plastic => Contrast ? ["000000", "000000"] : ["ffffff", "f4f5f6@.48", "dfe2e5@.52", "f3f4f5"];
    public string[] Paper => Contrast ? ["000000", "000000"] : ["ffffff", "e9edf0"];
    public string[] Card => Contrast ? ["000000", "000000"] : ["cfd1d4", "f7f7f8@.34", "ffffff@.66", "e9eaec@.67", "f4f4f5"];
    public string[] Bar => Contrast ? ["000000", "000000"] : Dark ? ["6b6e74", "4b4e54@.5", "33353a"] : ["e4e6ea", "cfd2d9@.5", "b9bdc6"];
    public string[] Foot => Contrast ? ["000000", "000000"] : ["e6e8eb", "cdd0d6@.6", "b9bdc6"];

    /// <summary>The colours of the windows and the side menu over it, which are built as the Grid's (<see cref="GridKit"/>).</summary>
    public GridPalette Palette => new(new("f4f6f8"), new(0.227f, 0.235f, 0.251f, 0.95f), Accent, new("ffffff"), new("f1f8fb"), Tint, new("c3c7ce"), new("e4e7ea"), new("d3d6da"),
        new("ffffff"), new("2b2d31"), new("3c3f44"), new("5c6067"), Deep, Colors.White, Accent, new("c8402f"));
}

public enum WiiAlign { Left, Middle, Right }
public enum WiiHold { Begin, Move, End }

/// <summary>
/// The surface of the Wii menu, in the units of its canvas (1440 × 810, centred): plastic buttons, striped background and
/// letters. The places that can be chosen are declared as they are drawn, and the arrows go to the nearest one that way.
/// </summary>
public partial class WiiCanvas : Control
{
    private sealed record Spot(string Key, string Label, Rect2 Area, Transform2D Back, Action? Press, WiiCue Cue, bool Mouse, bool Drag)
    {
        public Vector2 Middle => Bounds.GetCenter();
        /// <summary>The place as it is seen, moved and grown with its group.</summary>
        public Rect2 Bounds { get; init; }
        public bool Has(Vector2 at) => Area.HasPoint(Back * at);
    }

    private static readonly Dictionary<string, Texture2D> Gradients = [];
    private static readonly Dictionary<(int, int, int, bool), StyleBoxFlat> Boxes = [];
    private List<Spot> _spots = [], _last = [];
    private readonly Dictionary<string, float> _warm = [];
    private Transform2D _base = Transform2D.Identity, _at = Transform2D.Identity;
    private float _alpha = 1;
    private Spot? _held;
    private Vector2 _heldFrom, _mouse = new(-1, -1);
    private bool _dragging;
    private ulong _missing;

    public WiiInk Ink { get; set; } = WiiInk.Usual;
    public float TextSize { get; set; } = 1;
    public Vector2 Frame { get; init; } = new(1440, 810);
    /// <summary>A channel fills its whole square, cutting what is left over.</summary>
    public bool Covers { get; init; }
    /// <summary>The shadows are whole, for shapes that leave part of them in sight below.</summary>
    public bool FullShadows { get; init; }
    public Action<WiiCanvas>? Paint { get; set; }
    public float Pixels { get; private set; } = 1;
    /// <summary>What the window shows, in the units of the canvas: more than the frame when it is not 16:9.</summary>
    public Rect2 Full { get; private set; }
    /// <summary>Nothing drawn now can be pressed: a page behind another one.</summary>
    public bool Asleep { get; set; }
    public string Selected { get; private set; } = "";
    /// <summary>The selection is seen: not when the mouse is over nothing.</summary>
    public bool Lit { get; private set; } = true;
    public string SelectedLabel => _last.Find(spot => spot.Key == Selected)?.Label ?? "";
    public Rect2 SelectedArea { get; private set; }
    public bool Dragging => _dragging;
    public Vector2 MouseAt => (_mouse - _base.Origin) / Pixels;
    public Action? Chosen { get; set; }
    public Action<WiiCue>? Pressed { get; set; }
    public Action<int>? Wheel { get; set; }
    public Action<string, Vector2, WiiHold>? Drag { get; set; }
    /// <summary>What the controller can reach, without what is only for the mouse.</summary>
    public IEnumerable<string> Stops => _last.Where(spot => !spot.Mouse).Select(spot => spot.Key);
    public IEnumerable<string> Keys => _last.Select(spot => spot.Key);
    /// <summary>Another page is about to be drawn: nothing of the one before can be pressed any more.</summary>
    public void Forget()
    {
        _last.Clear();
        QueueRedraw();
    }
    /// <summary>Where each place that the controller can reach is, for the checks of the way through a page.</summary>
    internal IEnumerable<(string Key, Vector2 Middle, Vector2 Size)> Places => _last.Where(spot => !spot.Mouse).Select(spot => (spot.Key, spot.Middle, spot.Bounds.Size));
    public Vector2 MiddleOf(string key) => _last.Find(spot => spot.Key == key)?.Middle ?? Vector2.Zero;

    public WiiCanvas()
    {
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _Draw()
    {
        var scale = Size / Frame;
        Pixels = Math.Max(0.02f, Covers ? Math.Max(scale.X, scale.Y) : Math.Min(scale.X, scale.Y));
        _base = new Transform2D(0, Vector2.One * Pixels, 0, (Size - Frame * Pixels) / 2);
        Full = new Rect2(-_base.Origin / Pixels, Size / Pixels);
        (_at, _alpha, Asleep) = (Transform2D.Identity, 1, false);
        _spots = [];
        Apply();
        Paint?.Invoke(this);
        DrawSetTransformMatrix(Transform2D.Identity);
        _last = _spots;
        var chosen = _last.Find(spot => spot.Key == Selected);
        // What was chosen may still be coming in, moving. If it is no longer there, what is nearest to where it was.
        if (chosen is not null || Selected.Length == 0)
            _missing = 0;
        else if (_missing == 0)
            _missing = Time.GetTicksMsec();
        if (chosen is null && Selected.Length > 0 && Time.GetTicksMsec() - _missing < 400)
            Callable.From(QueueRedraw).CallDeferred();
        else if (chosen is null && _last.Where(spot => !spot.Mouse).MinBy(spot => spot.Middle.DistanceSquaredTo(SelectedArea.GetCenter())) is { } near)
            (Selected, chosen) = (near.Key, near);
        if (chosen is not null)
            SelectedArea = chosen.Back.AffineInverse() * chosen.Area;
    }

    // ---- Groups ----

    public readonly struct Restore(WiiCanvas canvas, Transform2D at, float alpha) : IDisposable
    {
        public void Dispose()
        {
            (canvas._at, canvas._alpha) = (at, alpha);
            canvas.Apply();
        }
    }

    /// <summary>What is drawn until it is disposed is moved, turned, sized around its own origin and made clearer.</summary>
    public Restore Group(float x = 0, float y = 0, float size = 1, float turn = 0, float alpha = 1, float tall = 0)
    {
        var back = new Restore(this, _at, _alpha);
        _at *= new Transform2D(turn, new Vector2(size, tall == 0 ? size : tall), 0, new Vector2(x, y));
        _alpha *= alpha;
        Apply();
        return back;
    }

    private void Apply() => DrawSetTransformMatrix(_base * _at);
    private Color Seen(Color colour, float alpha = 1) => colour with { A = colour.A * _alpha * alpha };
    public Rect2 OnScreen(Rect2 area) => new(GlobalPosition + _base * area.Position, area.Size * Pixels);

    // ---- Shapes ----

    /// <summary>Colours from top to bottom, each with its place: "ffffff@.4".</summary>
    private static Texture2D Gradient(string[] stops)
    {
        string key = string.Join(' ', stops);
        if (Gradients.TryGetValue(key, out var made))
            return made;
        var places = new (float At, Color Colour)[stops.Length];
        for (int index = 0; index < stops.Length; index++)
        {
            string[] parts = stops[index].Split('@');
            places[index] = (parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : index / (float)Math.Max(1, stops.Length - 1), new Color(parts[0]));
        }
        var image = Image.CreateEmpty(1, 128, false, Image.Format.Rgba8);
        for (int y = 0; y < 128; y++)
        {
            float at = y / 127f;
            int next = Math.Max(1, Array.FindIndex(places, place => place.At >= at));
            var (from, to) = (places[next - 1], places[next]);
            image.SetPixel(0, y, from.Colour.Lerp(to.Colour, Math.Clamp((at - from.At) / Math.Max(0.0001f, to.At - from.At), 0, 1)));
        }
        return Gradients[key] = ImageTexture.CreateFromImage(image);
    }

    public static Vector2[] Rounded(Rect2 area, float radius)
    {
        radius = Math.Min(radius, Math.Min(area.Size.X, area.Size.Y) / 2);
        if (radius <= 0.5f)
            return [area.Position, new(area.End.X, area.Position.Y), area.End, new(area.Position.X, area.End.Y)];
        int steps = Math.Clamp((int)(radius / 4), 4, 14);
        var points = new Vector2[(steps + 1) * 4];
        Vector2[] corners = [new(area.End.X - radius, area.Position.Y + radius), area.End - Vector2.One * radius, new(area.Position.X + radius, area.End.Y - radius), area.Position + Vector2.One * radius];
        for (int corner = 0; corner < 4; corner++)
            for (int step = 0; step <= steps; step++)
                points[corner * (steps + 1) + step] = corners[corner] + Vector2.Up.Rotated((corner + step / (float)steps) * MathF.PI / 2) * radius;
        // Two corners that meet share a point, and a polygon with it repeated is not filled.
        return [.. points.Where((point, index) => point.DistanceSquaredTo(points[(index + 1) % points.Length]) > 0.0001f)];
    }

    public void Fill(Rect2 area, float radius, Color colour)
    {
        if (radius <= 0.5f)
            DrawRect(area, Seen(colour));
        else
            Shape(Rounded(area, radius), colour, smooth: true);
    }

    public void Fill(Rect2 area, float radius, string[] stops) => Shape(Rounded(area, radius), stops);

    public void Shape(Vector2[] points, string[] stops)
    {
        float top = points.Min(point => point.Y), tall = Math.Max(0.001f, points.Max(point => point.Y) - top);
        DrawPolygon(points, (Color[])[Seen(Colors.White)], points.Select(point => new Vector2(0.5f, 0.004f + (point.Y - top) / tall * 0.992f)).ToArray(), Gradient(stops));
    }

    public void Shape(Vector2[] points, Color colour, bool smooth = false)
    {
        DrawColoredPolygon(points, Seen(colour));
        if (smooth && colour.A >= 1)
            DrawPolyline([.. points, points[0]], Seen(colour), 1.2f, true);
    }

    /// <summary>A shape with a colour for each of its points.</summary>
    public void Mesh(Vector2[] points, Color[] colours) => DrawPolygon(points, [.. colours.Select(colour => Seen(colour))]);

    public void Edge(Rect2 area, float radius, float width, Color colour)
    {
        var points = Rounded(area, radius);
        Line([.. points, points[0], points[1]], width, colour);
    }

    public void Line(Vector2[] points, float width, Color colour) => DrawPolyline(points, Seen(colour), width, true);
    public void Dot(float x, float y, float radius, Color colour) => DrawCircle(new Vector2(x, y), radius, Seen(colour), true, -1, true);
    public void Ring(float x, float y, float radius, float width, Color colour) => DrawArc(new Vector2(x, y), radius, 0, MathF.Tau, 72, Seen(colour), width, true);

    /// <summary>A soft shadow under a shape.</summary>
    public void Shadow(Rect2 area, float radius, float size, float alpha, float down = 6)
    {
        if (Ink.Contrast)
            return;
        var key = ((int)radius, (int)size, (int)(alpha * _alpha * 100), FullShadows);
        if (!Boxes.TryGetValue(key, out var box))
        {
            var shade = new Color(0.1f, 0.12f, 0.15f, key.Item3 / 100f);
            box = new StyleBoxFlat { DrawCenter = FullShadows, BgColor = shade, ShadowSize = key.Item2, ShadowColor = shade };
            box.SetCornerRadiusAll(key.Item1);
            Boxes[key] = box;
        }
        DrawStyleBox(box, new Rect2(area.Position + new Vector2(0, down), area.Size));
    }

    /// <summary>The part of a picture that fills a proportion.</summary>
    public static Rect2 Cover(Vector2 picture, float proportion, float top = 0.5f)
    {
        float own = picture.X / Math.Max(1, picture.Y);
        return own > proportion ? new Rect2((1 - proportion / own) / 2, 0, proportion / own, 1) : new Rect2(0, (1 - own / proportion) * top, 1, own / proportion);
    }

    public void Picture(Texture2D texture, Rect2 area, float radius = 0, Rect2? part = null, float alpha = 1)
    {
        var shown = part ?? Cover(texture.GetSize(), area.Size.X / Math.Max(0.01f, area.Size.Y));
        if (radius <= 0.5f)
        {
            DrawTextureRectRegion(texture, area, new Rect2(shown.Position * texture.GetSize(), shown.Size * texture.GetSize()), Seen(Colors.White, alpha));
            return;
        }
        var points = Rounded(area, radius);
        DrawPolygon(points, (Color[])[Seen(Colors.White, alpha)], points.Select(point => shown.Position + (point - area.Position) / area.Size * shown.Size).ToArray(), texture);
    }

    /// <summary>A whole picture inside a place, without cutting it; returns where it went.</summary>
    public Rect2 Fit(Texture2D texture, Rect2 area, Color? tint = null)
    {
        var size = texture.GetSize();
        size *= Math.Min(area.Size.X / Math.Max(1, size.X), area.Size.Y / Math.Max(1, size.Y));
        var place = new Rect2(area.GetCenter() - size / 2, size);
        DrawTextureRect(texture, place, false, Seen(tint ?? Colors.White));
        return place;
    }

    /// <summary>A part of a picture, in its own pixels, with a light of its own.</summary>
    public void Region(Texture2D texture, Rect2 area, Rect2 part, Color tint) => DrawTextureRectRegion(texture, area, part, Seen(tint));

    /// <summary>A picture over a wall seen turned: the wall says where each part of it is, from 0 to 1.</summary>
    public void Wall(Texture2D texture, Func<float, float, Vector2> at, Color tint)
    {
        const int side = 10;
        var part = Cover(texture.GetSize(), 1);
        var points = new Vector2[(side + 1) * (side + 1)];
        var places = new Vector2[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            var own = new Vector2(index % (side + 1), index / (side + 1)) / side;
            (points[index], places[index]) = (at(own.X, own.Y), part.Position + own * part.Size);
        }
        var corners = new int[side * side * 6];
        for (int cell = 0; cell < side * side; cell++)
        {
            int first = cell / side * (side + 1) + cell % side;
            ReadOnlySpan<int> own = [first, first + 1, first + side + 2, first, first + side + 2, first + side + 1];
            own.CopyTo(corners.AsSpan(cell * 6));
        }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), corners, points, [.. Enumerable.Repeat(Seen(tint), points.Length)], places, texture: texture.GetRid());
    }

    public void Disc(Texture2D? texture, float x, float y, float radius, float turn, Color fallback)
    {
        var points = new Vector2[56];
        var places = new Vector2[56];
        var part = texture is null ? default : Cover(texture.GetSize(), 1, 0.3f);
        for (int index = 0; index < points.Length; index++)
        {
            var round = Vector2.Right.Rotated(index * MathF.Tau / points.Length);
            points[index] = new Vector2(x, y) + round * radius;
            places[index] = part.Position + (round.Rotated(-turn) / 2 + Vector2.One / 2) * part.Size;
        }
        if (texture is null)
            DrawColoredPolygon(points, Seen(fallback));
        else
            DrawPolygon(points, new[] { Seen(Colors.White) }, places, texture);
    }

    // ---- Letters ----

    public static Font Face(bool bold) => bold ? PrismUi.Face(700) : XmbKit.Medium;
    public static float Width(string text, float size, bool bold = false) => Face(bold).GetStringSize(text, HorizontalAlignment.Left, -1, 64).X / 64 * size;

    /// <summary>The letters of the console drawn, when they are not the usual ones.</summary>
    public Font? Plain { get; set; }
    public Font? Strong { get; set; }
    private Font Letter(bool bold) => (bold ? Strong : Plain) ?? Face(bold);
    public float Wide(string text, float size, bool bold = false) => Letter(bold).GetStringSize(text, HorizontalAlignment.Left, -1, 64).X / 64 * size;

    /// <summary>Text from its middle line; larger than its place, it shrinks a little and then ends in dots.</summary>
    public float Text(float x, float y, string text, float size, Color colour, WiiAlign align = WiiAlign.Left, bool bold = false, float max = 0, float halo = 0, Color? rim = null)
    {
        if (text.Length == 0)
            return 0;
        if (size < 27)
            size = Math.Min(27, size * TextSize);
        float width = Wide(text, size, bold);
        if (max > 0 && width > max)
        {
            size *= Math.Max(0.78f, max / width);
            width = Wide(text, size, bold);
            if (width > max + 0.5f)
            {
                int keep = Math.Max(1, (int)(text.Length * max / width));
                while (keep > 1 && Wide(text[..keep].TrimEnd() + "…", size, bold) > max)
                    keep--;
                text = text[..keep].TrimEnd() + "…";
                width = Wide(text, size, bold);
            }
        }
        var font = Letter(bold);
        var place = _base * _at;
        float pixels = size * Math.Max(0.01f, place.Scale.X);
        // Large letters go by steps, so a title that grows does not draw its letters anew at every size.
        int whole = Math.Clamp(pixels < 40 ? (int)MathF.Round(pixels) : (int)MathF.Ceiling(pixels / 8) * 8, 1, 320);
        float fit = size / whole;
        float left = align switch { WiiAlign.Middle => -width / 2, WiiAlign.Right => -width, _ => 0 };
        DrawSetTransformMatrix(place * new Transform2D(0, Vector2.One * fit, 0, new Vector2(x + left, y + size * 0.36f)));
        if (halo > 0)
            DrawStringOutline(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, whole, Math.Max(1, (int)(halo * 2 / fit)), Seen(rim ?? new Color(0, 0, 0, 0.45f)));
        DrawString(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, whole, Seen(colour));
        Apply();
        return width;
    }

    /// <summary>Lines of words within a width; returns how many were drawn.</summary>
    public int Words(float x, float y, float width, string text, float size, Color colour, int lines, WiiAlign align = WiiAlign.Middle, bool bold = false, float gap = 1.3f)
    {
        var made = new List<string>();
        foreach (string part in text.ReplaceLineEndings("\n").Split('\n'))
        {
            string line = "";
            foreach (string word in part.Split(' '))
            {
                if (line.Length > 0 && Wide(line + " " + word, size, bold) > width)
                {
                    made.Add(line);
                    line = word;
                }
                else
                    line = line.Length == 0 ? word : line + " " + word;
            }
            made.Add(line);
        }
        if (made.Count > lines)
            made = [.. made.Take(lines - 1), string.Join(' ', made.Skip(lines - 1))];
        for (int index = 0; index < made.Count; index++)
            Text(x, y + index * size * gap, made[index], size, colour, align, bold, width);
        return made.Count;
    }

    // ---- Choosing ----

    /// <summary>Declares a place that can be chosen and pressed; says whether it is the one chosen now.</summary>
    public bool Target(string key, Rect2 area, string label, Action? press, WiiCue cue = WiiCue.Select, bool mouse = false, bool drag = false)
    {
        if (Asleep)
            return false;
        _spots.Add(new(key, label, area, _at.AffineInverse(), press, cue, mouse, drag) { Bounds = _at * area });
        return Lit && Selected == key;
    }

    /// <summary>From 0 to 1, how far a chosen place has come out.</summary>
    public float Warm(string key, bool on)
    {
        float now = _warm.GetValueOrDefault(key), step = Math.Min(0.05f, (float)GetProcessDeltaTime()) * 9;
        return _warm[key] = Mathf.MoveToward(now, on ? 1 : 0, step);
    }

    public void Choose(string key, bool sound = false)
    {
        bool other = Selected != key;
        (Selected, Lit) = (key, true);
        if (other)
        {
            if (sound)
                Pressed?.Invoke(WiiCue.Hover);
            Chosen?.Invoke();
        }
    }

    /// <summary>
    /// What it costs to go from one place to another in a direction, measured between their edges: first what is straight
    /// ahead. Left and right stay at their height; up and down go to the next thing there is, even to one side. Null when it is not that way.
    /// </summary>
    internal static float? Cost(Rect2 from, Rect2 to, int x, int y)
    {
        (float start, float end, float side, float length, Vector2 middle, Vector2 other) = (0, 0, 0, 0, from.GetCenter(), to.GetCenter());
        if (x != 0)
            (start, end, side, length) = (x > 0 ? from.End.X : -from.Position.X, x > 0 ? to.Position.X : -to.End.X, Math.Max(from.Position.Y - to.End.Y, to.Position.Y - from.End.Y), Math.Min(from.Size.X, to.Size.X));
        else
            (start, end, side, length) = (y > 0 ? from.End.Y : -from.Position.Y, y > 0 ? to.Position.Y : -to.End.Y, Math.Max(from.Position.X - to.End.X, to.Position.X - from.End.X), Math.Min(from.Size.Y, to.Size.Y));
        float ahead = end - start, along = x != 0 ? (other.X - middle.X) * x : (other.Y - middle.Y) * y, across = Math.Abs(x != 0 ? other.Y - middle.Y : other.X - middle.X);
        // Beside it, or under it, is not further on.
        if (along < 12 || ahead < -length * 0.45f)
            return null;
        (ahead, side) = (Math.Max(0, ahead), Math.Max(0, side));
        if (x != 0 && side > Math.Max(16, ahead * 0.6f))
            return null;
        return ahead + side * (x != 0 ? 3 : 0.8f) + across * 0.12f;
    }

    /// <summary>One place is that way from another.</summary>
    public bool Ahead(string from, string to, int x, int y) => _last.Find(spot => spot.Key == from) is { } start && _last.Find(spot => spot.Key == to) is { } end && Cost(start.Bounds, end.Bounds, x, y) is not null;

    /// <summary>The nearest place that way; false when there is none.</summary>
    public bool Go(int x, int y)
    {
        var from = _last.Find(spot => spot.Key == Selected);
        if (from is null or { Mouse: true })
        {
            // From something that is gone, or that is only for the mouse, to what is nearest.
            var middle = (from?.Bounds ?? _base * SelectedArea).GetCenter();
            if (_last.Where(spot => !spot.Mouse).MinBy(spot => spot.Middle.DistanceSquaredTo(middle)) is not { } near)
                return false;
            Choose(near.Key);
            return true;
        }
        if (!Lit)
        {
            Lit = true;
            Chosen?.Invoke();
            return true;
        }
        Spot? best = null;
        float least = float.MaxValue;
        foreach (var spot in _last)
            if (!spot.Mouse && spot != from && Cost(from.Bounds, spot.Bounds, x, y) is { } cost && cost < least)
                (best, least) = (spot, cost);
        if (best is null)
            return false;
        Choose(best.Key);
        return true;
    }

    public void Press()
    {
        if (_last.Find(spot => spot.Key == Selected) is not { Press: { } press } spot)
            return;
        Lit = true;
        Pressed?.Invoke(spot.Cue);
        press();
    }

    /// <summary>Handles the mouse; false for any other input.</summary>
    public bool Mouse(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion:
                bool moved = motion.Position.DistanceSquaredTo(_mouse) >= 1;
                _mouse = motion.Position;
                if (!moved)
                    return true;
                if (_held is { Drag: true } held)
                {
                    if (!_dragging && MouseAt.DistanceTo(_heldFrom) > 8)
                    {
                        _dragging = true;
                        Drag?.Invoke(held.Key, _heldFrom, WiiHold.Begin);
                    }
                    if (_dragging)
                        Drag?.Invoke(held.Key, MouseAt, WiiHold.Move);
                    return true;
                }
                var over = _last.FindLast(spot => spot.Has(MouseAt));
                if (over is null)
                    Lit = false;
                else if (over.Key != Selected || !Lit)
                    Choose(over.Key, sound: true);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press:
                GrabFocus();
                _mouse = press.Position;
                if (_last.FindLast(spot => spot.Has(MouseAt)) is not { } found)
                    return true;
                Choose(found.Key);
                (_held, _heldFrom, _dragging) = (found, MouseAt, false);
                if (!found.Drag)
                    Press();
                return true;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left }:
                var (was, dragged) = (_held, _dragging);
                (_held, _dragging) = (null, false);
                if (was is { Drag: true })
                {
                    if (dragged)
                        Drag?.Invoke(was.Key, MouseAt, WiiHold.End);
                    else if (Selected == was.Key)
                        Press();
                }
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                Wheel?.Invoke(wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
                return true;
            default:
                return input is InputEventMouse;
        }
    }

    // ---- The pieces of the console ----

    /// <summary>The striped plastic behind everything.</summary>
    public void Stripes(bool dark, bool black = false)
    {
        string[] pair = Ink.Contrast ? ["000000", "000000"] : black ? ["18181a", "050506"] : dark ? ["262628", "1c1c1e"] : ["f1f1f2", "e6e6e8"];
        float line = black ? 4 : 3;
        DrawRect(Full, Seen(new Color(pair[1])));
        // In pixels, so every stripe is as thick as the others.
        float step = Math.Max(2, MathF.Round(line * 2 * Pixels)) / Pixels;
        for (float y = Full.Position.Y; y < Full.End.Y; y += step)
            DrawRect(new Rect2(Full.Position.X, y, Full.Size.X, step / 2), Seen(new Color(pair[0])));
    }

    public void Pill(string key, float x, float y, float width, float height, string text, float size, Action press, WiiCue cue = WiiCue.Select, string? label = null, string value = "")
    {
        var area = new Rect2(x, y, width, height);
        float warm = Warm(key, Target(key, area, label ?? (value.Length > 0 ? $"{text}: {value}" : text), press, cue));
        using var _ = Group(x + width / 2, y + height / 2, 1 + 0.05f * warm);
        var own = new Rect2(-width / 2, -height / 2, width, height);
        Shadow(own, height / 2, 9, 0.28f, 5);
        Fill(own, height / 2, Ink.Plastic);
        Edge(own.Grow(-4), height / 2 - 4, 3, Ink.Contrast ? Colors.Black : Colors.White);
        Edge(own.Grow(-1), height / 2, 4 + 1.5f * warm, Ink.Accent);
        if (value.Length == 0)
            Text(0, 0, text, size, Ink.Text, WiiAlign.Middle, max: width - height * 0.7f);
        else
        {
            float taken = Text(width / 2 - 46, 0, value, size, Ink.Contrast ? Colors.Yellow : Ink.Deep.Darkened(0.2f), WiiAlign.Right, bold: true, max: width * 0.5f);
            Text(-width / 2 + 46, 0, text, size, Ink.Text, max: width - taken - 112);
        }
    }

    public void Round(string key, float x, float y, float size, string label, Action press, Action<WiiCanvas> face, WiiCue cue = WiiCue.Select)
    {
        float warm = Warm(key, Target(key, new Rect2(x - size / 2, y - size / 2, size, size), label, press, cue)), radius = size / 2;
        using var _ = Group(x, y, 1 + 0.06f * warm);
        if (!Ink.Contrast)
        {
            Shadow(new Rect2(-radius - 4, -radius - 4, size + 8, size + 8), radius, 14, 0.22f, 5);
            Dot(0, 0, radius + 11, new Color(1, 1, 1, 0.42f));
        }
        Fill(new Rect2(-radius, -radius, size, size), radius, Ink.Contrast ? Ink.Plastic : ["ffffff", "eceef0@.5", "d2d5da"]);
        Ring(0, 0, radius - 2.5f, 5 + 1.5f * warm, Ink.Accent);
        face(this);
    }

    /// <summary>A square button of the options of a channel.</summary>
    public void Card(string key, float x, float y, float width, float height, string text, float size, Action press, WiiCue cue = WiiCue.Select, bool on = false)
    {
        float warm = Warm(key, Target(key, new Rect2(x, y, width, height), text, press, cue));
        using var _ = Group(x + width / 2, y + height / 2, 1 + 0.04f * warm);
        var own = new Rect2(-width / 2, -height / 2, width, height);
        Fill(own, 8, on && !Ink.Contrast ? [Ink.Tint.ToHtml(false), "ffffff@.6", Ink.Tint.ToHtml(false)] : Ink.Card);
        Edge(own.Grow(-2.5f), 7, 5 + warm, Ink.Accent);
        Text(0, 0, text, size, Ink.Text, WiiAlign.Middle, max: width - 30);
    }

    /// <summary>One of several choices; the one in use is tinted.</summary>
    public float Choice(string key, float x, float y, float height, string text, bool on, Action press, float size = 27, float width = 0)
    {
        if (width == 0)
            width = Width(text, size, true) + 60;
        float warm = Warm(key, Target(key, new Rect2(x, y, width, height), text, press));
        var own = new Rect2(x, y, width, height).Grow(warm * 2);
        Fill(own, 17, Ink.Contrast ? on ? Ink.Tint : Colors.Black : on ? Ink.Tint : Colors.White);
        Edge(own.Grow(-2), 16, 4, warm > 0.5f || on ? Ink.Contrast ? Colors.Yellow : Ink.Accent.Darkened(on ? 0.12f : 0) : Ink.Contrast ? Colors.White : new Color("c3c7ce"));
        Text(x + width / 2, y + height / 2, text, size, Ink.Contrast ? Colors.White : Ink.Deep.Darkened(0.25f), WiiAlign.Middle, bold: true, max: width - 24);
        return width;
    }

    /// <summary>The blue arrows at the sides, only for the hand: the arrows and shoulders turn the page by themselves.</summary>
    public void Arrow(string key, bool right, float x, float y, string label, Action press, double clock)
    {
        float warm = Warm(key, Target(key, new Rect2(x, y, 64, 100), label, press, WiiCue.Page, mouse: true));
        using var _ = Group(x + 32 + (right ? 3 : -3) * MathF.Sin((float)clock * 3.9f), y + 50, 1 + 0.1f * warm);
        float side = right ? 1 : -1;
        Vector2[] points = [new(-20 * side, -42), new(22 * side, 0), new(-20 * side, 42)];
        Shape(points, Ink.Contrast ? Colors.Black : Colors.White.Lerp(Ink.Accent, 0.48f));
        Line([.. points, points[0], points[1]], 5, Ink.Contrast ? Colors.Yellow : Ink.Accent.Darkened(0.15f));
    }

    /// <summary>The bar at the foot of a page, with its line of light.</summary>
    public void Foot(float y)
    {
        Fill(new Rect2(Full.Position.X, y, Full.Size.X, Full.End.Y - y), 0, Ink.Foot);
        Fill(new Rect2(Full.Position.X, y, Full.Size.X, 5), 0, Ink.Accent);
    }

    public void Slider(string key, float x, float y, float width, float value, string label, Action<float> set)
    {
        bool on = Target(key, new Rect2(x - 14, y - 24, width + 28, 48), label, null, drag: true);
        Fill(new Rect2(x, y - 4, width, 8), 4, Ink.Contrast ? Colors.White : new Color("4a4d52"));
        Fill(new Rect2(x, y - 4, Math.Max(8, width * value), 8), 4, Ink.Accent);
        float warm = Warm(key, on);
        Dot(x + width * value, y, 13 + 5 * warm, Colors.White);
        Ring(x + width * value, y, 12 + 5 * warm, 5, Ink.Accent.Darkened(0.12f));
        Sliders[key] = (x, width, set);
    }

    /// <summary>
    /// A slider as wide as its row, with its name and its value: it is seen from afar when it is chosen, and its arrows say
    /// that left and right change it.
    /// </summary>
    public void SliderRow(string key, Rect2 area, string text, string shown, float value, float names, Action<float> set)
    {
        float warm = Warm(key, Target(key, area, $"{text}: {shown}", null, drag: true)), round = area.Size.Y / 2, y = area.GetCenter().Y;
        Fill(area, round, Ink.Contrast ? Colors.Black : Colors.White.Lerp(Ink.Tint, warm * 0.6f));
        Edge(area.Grow(-1.5f + warm), round, 3 + 3 * warm, warm > 0.05f ? Ink.Accent : Ink.Contrast ? Colors.White : new Color("c3c7ce"));
        float size = Math.Min(29, area.Size.Y * 0.5f), left = area.Position.X + 28 + Math.Max(names, Width(text, size)) + 44, right = area.End.X - 46 - Width("100 %", size);
        if (area.Size.X < 450)
            right = area.End.X - 40 - Width("100", size);
        Text(area.Position.X + 28, y, text, size, Ink.Strong);
        Text(area.End.X - 24, y, shown, size, Ink.Contrast ? Colors.Yellow : Ink.Deep.Darkened(0.2f), WiiAlign.Right, bold: true);
        right -= 24;
        value = Math.Clamp(value, 0, 1);
        Fill(new Rect2(left, y - 4, right - left, 8), 4, Ink.Contrast ? Colors.White : new Color("9aa0a8"));
        Fill(new Rect2(left, y - 4, Math.Max(8, (right - left) * value), 8), 4, Ink.Accent);
        Dot(left + (right - left) * value, y, 12 + 4 * warm, Colors.White);
        Ring(left + (right - left) * value, y, 11 + 4 * warm, 5, Ink.Accent.Darkened(0.12f));
        if (warm > 0.3f)
            foreach (int side in new[] { -1, 1 })
            {
                float x = side < 0 ? left - 24 : right + 24;
                Shape([new(x - 5 * side, y - 9), new(x + 6 * side, y), new(x - 5 * side, y + 9)], Ink.Contrast ? Colors.Yellow : Ink.Deep);
            }
        Sliders[key] = (left, right - left, set);
    }

    /// <summary>The sliders on the page: where each is and what takes its value.</summary>
    public Dictionary<string, (float X, float Width, Action<float> Set)> Sliders { get; } = [];
}
