using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The perspective of a frame of the panel: its rows open towards one side, as the flat faces of the original seen at an
/// angle. Texts, titles and boxes drawn through it follow it.
/// </summary>
public readonly record struct PanelWarp(float Middle, float Open, float From)
{
    public Vector2 At(float x, float y) => new(x, Middle + (y - Middle) * Size(x));
    public float Size(float x) => 1 + Open * (x - From);
    public float Slope(float y) => (y - Middle) * Open;
    public Vector2[] Points(params float[] pairs)
    {
        var points = new Vector2[pairs.Length / 2];
        for (int index = 0; index < points.Length; index++)
            points[index] = At(pairs[index * 2], pairs[index * 2 + 1]);
        return points;
    }
}

public enum PanelAlign { Left, Middle, Right }

/// <summary>
/// The surface of the panel: it draws its pieces, letters and pictures in the units of the canvas (1326 × 746, centred in
/// the window) and remembers, as they are drawn, the places the mouse can press.
/// </summary>
public partial class PanelCanvas : Control
{
    private sealed record Spot(Rect2 Area, Action? Hover, Action? Press);

    private readonly List<Spot> _zones = [];
    private readonly HashSet<string> _pending = [];
    private Vector2 _origin;
    private float _scale = 1;
    private Vector2 _groupAt;
    private float _groupSize = 1;
    private float _alpha = 1;
    private Spot? _over;
    private Vector2 _lastMouse = new(-1, -1);

    public PanelTone Tone { get; set; }
    public bool Contrast { get; set; }
    /// <summary>Larger small texts, when the profile asks for them.</summary>
    public float TextSize { get; set; } = 1;
    public Action<PanelCanvas>? Paint { get; set; }
    /// <summary>The wheel over the panel: -1 up and 1 down.</summary>
    public Action<int>? Wheel { get; set; }
    /// <summary>Whether every piece asked for in the last frame was ready.</summary>
    public bool Complete { get; private set; }
    public float Pixels => _scale;
    /// <summary>How much of the page a window taller than 16:9 shows above and below the frame, in its units.</summary>
    public float Spare => Math.Max(0, (Size.Y / _scale - PanelKit.Frame.Size.Y) / 2);
    /// <summary>
    /// How much the page is widened, and around which place: its coordinates are those of the captures of the original
    /// (4:3) and this takes them to 16:9. Letters, circles and discs keep their proportions.
    /// </summary>
    public (float Size, float About) Wide { get; set; } = (1, 512);

    public PanelCanvas()
    {
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _Draw()
    {
        _scale = Math.Max(0.05f, Math.Min(Size.X / PanelKit.Frame.Size.X, Size.Y / PanelKit.Frame.Size.Y));
        _origin = Size / 2 - PanelKit.Frame.GetCenter() * _scale;
        (_groupAt, _groupSize, _alpha) = (Vector2.Zero, 1, 1);
        _zones.Clear();
        _pending.Clear();
        Paint?.Invoke(this);
        Complete = _pending.Count == 0;
    }

    /// <summary>What is drawn until it is disposed goes in this transformed group, and as clear as <paramref name="alpha"/>.</summary>
    public Restore Group(float x = 0, float y = 0, float size = 1, float alpha = 1)
    {
        var back = new Restore(this, _groupAt, _groupSize, _alpha);
        _groupAt += new Vector2(x, y) * _groupSize;
        _groupSize *= size;
        _alpha *= alpha;
        return back;
    }

    public readonly struct Restore(PanelCanvas canvas, Vector2 at, float size, float alpha) : IDisposable
    {
        public void Dispose() => (canvas._groupAt, canvas._groupSize, canvas._alpha) = (at, size, alpha);
    }

    private Vector2 Widen(Vector2 point) => new(Wide.About + (point.X - Wide.About) * Wide.Size, point.Y);
    private Vector2 Screen(Vector2 point) => _origin + Widen(_groupAt + point * _groupSize) * _scale;
    private float Unit => _scale * _groupSize;
    /// <summary>A place of the page (with no group) on the screen.</summary>
    public Rect2 OnScreen(Rect2 area) => new(GlobalPosition + _origin + Widen(area.Position) * _scale, area.Size * new Vector2(Wide.Size, 1) * _scale);
    /// <summary>Where the mouse is across the page.</summary>
    public float MouseX => Wide.About + ((GetLocalMousePosition().X - _origin.X) / _scale - Wide.About) / Wide.Size;
    /// <summary>A place of the current group, on the canvas.</summary>
    private Rect2 Place(Rect2 area) => new(Widen(_groupAt + area.Position * _groupSize), area.Size * _groupSize * new Vector2(Wide.Size, 1));

    public Color Colour(string hex, float alpha = 1) => Colour(new Color(hex), alpha);
    private Color Colour(Color colour, float alpha)
    {
        var toned = PanelKit.Tone(colour, Tone, Contrast);
        return toned with { A = toned.A * alpha * _alpha };
    }

    // ---- Pieces ----

    /// <summary>Draws a piece where the canvas has it. The pieces carry their own group's place, so only the offset counts.</summary>
    public void Piece(string name, float alpha = 1, float x = 0, float y = 0, float turn = 0, Vector2 about = default, float size = 1)
    {
        if (!PanelKit.TryPiece(name, _scale, Tone, Contrast, out var piece))
        {
            _pending.Add(name);
            return;
        }
        if (piece is null)
            return;
        var area = new Rect2(_origin + (piece.Area.Position + new Vector2(x * Wide.Size, y)) * _scale, piece.Area.Size * _scale);
        var colour = new Color(1, 1, 1, alpha * _alpha);
        if (turn == 0 && size == 1)
        {
            DrawTextureRect(piece.Texture, area, false, colour);
            return;
        }
        var pivot = _origin + Widen(about) * _scale;
        DrawSetTransform(pivot, turn, Vector2.One * size);
        DrawTextureRect(piece.Texture, new Rect2(area.Position - pivot, area.Size), false, colour);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>A panel drawn at one height, stretched to another by its middle; <paramref name="x"/> and <paramref name="y"/> move it.</summary>
    public void Tall(string name, float y, float extra, float cap)
    {
        if (!PanelKit.TryPiece(name, _scale, Tone, Contrast, out var piece))
        {
            _pending.Add(name);
            return;
        }
        if (piece is null)
            return;
        var texture = piece.Texture;
        float ratio = texture.GetHeight() / piece.Area.Size.Y, width = piece.Area.Size.X * _scale;
        var at = _origin + (piece.Area.Position + new Vector2(0, y)) * _scale;
        float middle = piece.Area.Size.Y - cap * 2;
        void Part(float from, float height, float to, float shown) => DrawTextureRectRegion(texture, new Rect2(at.X, at.Y + to * _scale, width, shown * _scale),
            new Rect2(0, from * ratio, texture.GetWidth(), height * ratio), new Color(1, 1, 1, _alpha));
        Part(0, cap, 0, cap);
        Part(cap, middle, cap, middle + extra);
        Part(cap + middle, cap, cap + middle + extra, cap);
    }

    /// <summary>The pieces that go after the elements of a page, in the order they were drawn.</summary>
    public void Rest(string page)
    {
        foreach (string name in PanelKit.PieceNames(page).Where(name => name.StartsWith(page + "-z", StringComparison.Ordinal)).OrderBy(name => int.Parse(name[(page.Length + 2)..])))
            Piece(name);
    }

    // ---- Letters ----

    public float Text(float x, float y, string text, float size, string colour, PanelAlign align = PanelAlign.Left, float slope = 0, float wide = 1, float max = 0, float alpha = 1)
    {
        if (text.Length == 0)
            return 0;
        if (size < 25)
            size = Math.Min(25, size * TextSize);
        // The narrow letters of the captures were the 4:3 picture's: here they keep their own width.
        wide = Math.Max(wide, 1);
        (slope, max) = (slope / Wide.Size, max * Wide.Size);
        var font = PanelKit.Font;
        // Measured at one size: the letter keeps its shape whatever the window's.
        float Span(string words) => font.GetStringSize(words, HorizontalAlignment.Left, -1, 64).X / 64 * size * wide;
        float width = Span(text);
        if (max > 0 && width > max)
        {
            float narrow = Math.Max(0.8f, max / width);
            (size, width) = (size * narrow, width * narrow);
            if (width > max + 0.5f)
            {
                int keep = Math.Max(1, (int)(text.Length * max / width));
                while (keep > 1 && Span(text[..keep].TrimEnd() + "…") > max)
                    keep--;
                text = text[..keep].TrimEnd() + "…";
                width = Span(text);
            }
        }
        float left = align switch { PanelAlign.Middle => -width / 2, PanelAlign.Right => -width, _ => 0 };
        float pixels = Math.Max(1, size * Unit);
        int whole = Math.Max(1, (int)MathF.Round(pixels));
        float fit = pixels / whole;
        DrawSetTransformMatrix(new Transform2D(new Vector2(wide * fit, slope * wide * fit), new Vector2(0, fit), Screen(new Vector2(x, y)) + new Vector2(left, slope * left) * Unit));
        DrawString(font, Vector2.Zero, text, HorizontalAlignment.Left, -1, whole, Colour(colour, alpha));
        DrawSetTransformMatrix(Transform2D.Identity);
        return width / Wide.Size;
    }

    public void Text(PanelWarp warp, float x, float y, string text, float size, string colour, PanelAlign align = PanelAlign.Left, float wide = 1, float max = 0)
    {
        var at = warp.At(x, y);
        Text(at.X, at.Y, text, size * warp.Size(x), colour, align, warp.Slope(y), wide, max);
    }

    /// <summary>A title in the block letters; a text with characters they do not have goes in the other letter.</summary>
    public void Title(float x, float y, string text, float height, string colour, PanelAlign align = PanelAlign.Left, float slope = 0, float wide = 1, float max = 0,
        float stroke = 1.05f, float turn = 0)
    {
        if (PanelKit.Title(text) is not { } title)
        {
            Text(x, y, text.ToUpper(System.Globalization.CultureInfo.CurrentCulture), height * 1.25f, colour, align, slope, 0.95f, max);
            return;
        }
        (slope, max) = (slope / Wide.Size, max * Wide.Size);
        float unit = height / 6, width = title.Width * unit * wide;
        if (max > 0 && width > max)
        {
            float narrow = max / width;
            wide *= Math.Max(0.6f, narrow);
            if (narrow < 0.6f)
                unit *= narrow / 0.6f;
            width = title.Width * unit * wide;
        }
        float left = align switch { PanelAlign.Middle => -width / 2, PanelAlign.Right => -width, _ => 0 };
        var (place, size) = (Screen(new Vector2(x, y)), Unit);
        var across = new Vector2(unit * wide, slope * unit * wide);
        var down = new Vector2(0, unit);
        var start = new Vector2(left + 0.5f * unit * wide, -5.5f * unit + slope * left);
        var ink = Colour(colour);
        float thick = Math.Max(1.1f, stroke * unit * MathF.Sqrt(Math.Max(0.4f, wide)) * Unit);
        foreach (var line in title.Lines)
        {
            var points = new Vector2[line.Length];
            for (int index = 0; index < line.Length; index++)
            {
                var point = start + across * line[index].X + down * line[index].Y;
                if (turn != 0)
                    point = point.Rotated(turn);
                points[index] = place + point * size;
            }
            bool closed = points.Length > 3 && points[0].IsEqualApprox(points[^1]);
            if (closed)
            {
                // Closed letters start in the middle of a side, so their corners all meet.
                var middle = (points[0] + points[1]) / 2;
                points = [middle, .. points[1..^1], points[0], middle];
            }
            else
            {
                // Square ends, as the original's.
                points[0] += (points[0] - points[1]).Normalized() * thick / 2;
                points[^1] += (points[^1] - points[^2]).Normalized() * thick / 2;
            }
            DrawPolyline(points, ink, thick, true);
        }
    }

    public void Title(PanelWarp warp, float x, float y, string text, float height, string colour, float wide = 1, float max = 0)
    {
        var at = warp.At(x, y);
        Title(at.X, at.Y, text, height, colour, slope: warp.Slope(y), wide: wide, max: max);
    }

    // ---- Shapes and pictures ----

    public void Fill(string colour, float alpha, params Vector2[] points) => DrawColoredPolygon([.. points.Select(Screen)], Colour(colour, alpha));

    public void Line(string colour, float width, params Vector2[] points) => DrawPolyline([.. points.Select(Screen)], Colour(colour), Math.Max(1, width * Unit), true);

    /// <summary>A closed line around a place, as far from it at each point as <paramref name="reach"/> says; it stays round.</summary>
    public void Loop(Vector2 centre, float[] reach, float turn, float width, string colour, float alpha = 1)
    {
        var points = new Vector2[reach.Length + 1];
        for (int index = 0; index <= reach.Length; index++)
            points[index] = Screen(centre) + Vector2.Up.Rotated(turn + index * MathF.Tau / reach.Length) * reach[index % reach.Length] * Unit;
        DrawPolyline(points, Colour(colour, alpha), Math.Max(1, width * Unit), true);
    }

    /// <summary>A line outwards from a place, at an angle from the top.</summary>
    public void Ray(Vector2 centre, float angle, float from, float to, float width, string colour, float alpha = 1)
    {
        var way = Vector2.Up.Rotated(angle) * Unit;
        DrawLine(Screen(centre) + way * from, Screen(centre) + way * to, Colour(colour, alpha), Math.Max(1, width * Unit), true);
    }

    public void Ring(Vector2 centre, float radius, float width, string colour, float alpha = 1) =>
        DrawArc(Screen(centre), radius * Unit, 0, MathF.Tau, 64, Colour(colour, alpha), Math.Max(1, width * Unit), true);

    public void Dot(Vector2 centre, float radius, string colour, float alpha = 1) => DrawCircle(Screen(centre), radius * Unit, Colour(colour, alpha), true, -1, true);

    /// <summary>A sample of colour, in the very colour it names.</summary>
    public void Sample(Vector2 centre, float radius, string colour, bool chosen)
    {
        DrawCircle(Screen(centre), radius * Unit, new Color(colour) with { A = _alpha }, true, -1, true);
        DrawArc(Screen(centre), radius * Unit, 0, MathF.Tau, 48, new Color(chosen ? "f4f7d0" : "0b2a0c") with { A = _alpha }, 4 * Unit, true);
    }

    /// <summary>The game's or the album's own colours are kept, whatever the tone of the panel.</summary>
    public void Disc(Texture2D texture, Vector2 centre, float radius, float flat = 1, float slope = 0)
    {
        const int sides = 48;
        var points = new Vector2[sides];
        var places = new Vector2[sides];
        var crop = Cover(texture, 1);
        for (int index = 0; index < sides; index++)
        {
            var round = Vector2.Right.Rotated(index * MathF.Tau / sides);
            points[index] = Screen(centre) + new Vector2(round.X * radius, round.Y * radius * flat + round.X * radius * slope) * Unit;
            places[index] = crop.Position + (round / 2 + Vector2.One / 2) * crop.Size;
        }
        DrawPolygon(points, new Color[] { new(1, 1, 1, _alpha) }, places, texture);
    }

    /// <summary>A picture filling a shape; it is cropped to the proportion of the shape's own box.</summary>
    public void Picture(Texture2D texture, Vector2[] shape, float proportion = 0, float alpha = 1)
    {
        var box = new Rect2(shape[0], Vector2.Zero);
        foreach (var point in shape)
            box = box.Expand(point);
        var crop = Cover(texture, proportion > 0 ? proportion : box.Size.X * Wide.Size / box.Size.Y);
        DrawPolygon(shape.Select(Screen).ToArray(), new Color[] { new(1, 1, 1, alpha * _alpha) }, shape.Select(point => crop.Position + (point - box.Position) / box.Size * crop.Size).ToArray(), texture);
    }

    /// <summary>The part of a picture that covers a proportion, in texture coordinates; a tall cover shows its upper part.</summary>
    private static Rect2 Cover(Texture2D texture, float proportion)
    {
        float own = texture.GetWidth() / (float)Math.Max(1, texture.GetHeight());
        return own > proportion ? new Rect2((1 - proportion / own) / 2, 0, proportion / own, 1) : new Rect2(0, (1 - own / proportion) * 0.3f, 1, own / proportion);
    }

    // ---- The mouse ----

    /// <summary>A place the mouse selects when it moves over it and uses when it presses it.</summary>
    public void Zone(float x, float y, float width, float height, Action? hover, Action? press) =>
        _zones.Add(new(Place(new Rect2(x, y, width, height)), hover, press));

    private Spot? Find(Vector2 mouse)
    {
        var at = (mouse - _origin) / _scale;
        return _zones.LastOrDefault(zone => zone.Area.HasPoint(at));
    }

    /// <summary>Handles the mouse; false for any other input.</summary>
    public bool Mouse(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion:
                if (motion.Position.DistanceSquaredTo(_lastMouse) < 1)
                    return true;
                _lastMouse = motion.Position;
                var found = Find(motion.Position);
                MouseDefaultCursorShape = found?.Press is null ? CursorShape.Arrow : CursorShape.PointingHand;
                if (found is not null && found.Area != _over?.Area)
                    found.Hover?.Invoke();
                _over = found;
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press:
                GrabFocus();
                var zone = Find(press.Position);
                zone?.Hover?.Invoke();
                zone?.Press?.Invoke();
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                Wheel?.Invoke(wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
                return true;
            default:
                return input is InputEventMouse;
        }
    }
}
