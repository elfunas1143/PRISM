using Godot;
using ProjectLauncher.Core;

internal sealed partial class GridPlayTimeFace
{
    private static readonly byte[] Segments = [0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f];
    private static readonly string[] Pixels =
        ["75557", "26227", "71147", "71317", "55711", "74317", "74757", "71111", "75757", "75717"];
    private static readonly (Vector2 From, Vector2 To)[] SegmentAxes =
    [
        (new(0.18f, 0.07f), new(0.82f, 0.07f)), (new(0.89f, 0.13f), new(0.89f, 0.43f)),
        (new(0.89f, 0.57f), new(0.89f, 0.87f)), (new(0.18f, 0.93f), new(0.82f, 0.93f)),
        (new(0.11f, 0.57f), new(0.11f, 0.87f)), (new(0.11f, 0.13f), new(0.11f, 0.43f)),
        (new(0.18f, 0.50f), new(0.82f, 0.50f))
    ];

    private void Counter(Rect2 box)
    {
        string labelled = options.Digits(_time, withUnits: true);
        switch (options.Style)
        {
            case PlayTimeStyle.Mechanical:
                Panel(box.Grow(0.015f), Color.FromHtml("0b0b0d"), 0.04f);
                Cards(box, labelled, flip: false);
                break;
            case PlayTimeStyle.Led:
                Panel(box.Grow(0.024f), Secondary.Lightened(0.12f), 0.035f);
                Panel(box.Grow(0.01f), Main, 0.023f);
                Display(box, options.Enabled("units", false) || options.Format == PlayTimeFormat.Hours
                    ? labelled : options.Digits(_time, withUnits: false), led: true);
                break;
            case PlayTimeStyle.Flip:
                Cards(box, labelled, flip: true);
                break;
            case PlayTimeStyle.GameBoy:
                Display(box, labelled, led: false);
                break;
            case PlayTimeStyle.Newspaper:
                int align = options.Choice("align", 1, 2);
                var newspaperFont = Variant == 1 ? _font : Serif;
                bool hoursOnly = options.Format == PlayTimeFormat.Hours;
                Text(newspaperFont, hoursOnly ? options.Digits(_time, false) : labelled,
                    new Rect2(box.Position, new Vector2(box.Size.X, box.Size.Y * 0.71f)), Ink, 1, align: align);
                Text(newspaperFont, hoursHeadline, new Rect2(box.Position + new Vector2(0, box.Size.Y * 0.71f),
                    new Vector2(box.Size.X, box.Size.Y * 0.29f)), Ink, 0.98f, align: align);
                break;
            case PlayTimeStyle.Crt:
                CrtText(labelled, box);
                break;
            case PlayTimeStyle.Synthwave:
                TiltedText(box, labelled, -0.07f, Level("glow"), Colour("outline", "fb52b5"), options.Choice("type", 0, 2));
                break;
            case PlayTimeStyle.PhantomThief:
                Shape(Secondary, box.Position + new Vector2(-0.02f, 0.03f), new Vector2(box.End.X + 0.02f, box.Position.Y - 0.025f),
                    box.End, new Vector2(box.Position.X + 0.015f, box.End.Y + 0.022f));
                TiltedText(box, labelled, -0.04f - Level("tilt") * 0.041f, 0, Ink, 0);
                break;
            case PlayTimeStyle.Steampunk:
                Panel(box.Grow(0.026f), Material(), 0.04f);
                Panel(box.Grow(0.010f), Secondary, 0.03f);
                Panel(box.Grow(0.004f), Material().Lightened(0.24f), 0.026f, 0.009f);
                Text(Serif, labelled, box, Ink, 0.91f);
                break;
            case PlayTimeStyle.DarkHour:
                float slant = 0.025f + Level("tilt") * 0.024f;
                Shape(new Color(Main.Darkened(0.42f), 0.92f), box.Position + new Vector2(slant, -0.01f), new Vector2(box.End.X, box.Position.Y),
                    box.End - new Vector2(slant, -0.011f), new Vector2(box.Position.X, box.End.Y));
                Text(Variant == 2 ? Serif : Slant, labelled, box, Ink, 0.92f);
                break;
            case PlayTimeStyle.Fog:
                if (Variant == 3)
                {
                    float side = Mathf.Min(R(box).Size.X, _side * (Large ? .42f : .47f));
                    var square = Vector2.One * side / _area.Size;
                    for (int i = Level("glow"); i >= 0; i--)
                        Panel(new Rect2(box.GetCenter() - square / 2, square)
                            .Grow(i * 0.017f), new Color(Colour("square", "e3293d"), 0.9f / (i + 1)), 0, 0.012f);
                    box = new Rect2(box.GetCenter() - new Vector2(square.X * .46f, box.Size.Y / 2),
                        new Vector2(square.X * .92f, box.Size.Y));
                }
                Text(Variant == 3 ? GridClockFace.Monospace : Serif, labelled, box, Ink, 0.90f);
                for (int i = 0; i < Level("wear") * 11; i++)
                {
                    Vector2 at = box.Position + new Vector2(Noise(i, 13), 0.22f + Noise(i, 18) * 0.56f) * box.Size;
                    Line(at, at + new Vector2(0.035f * Noise(i, 15), 0), new Color(Main.Darkened(0.36f), 0.66f), 0.009f);
                }
                break;
            case PlayTimeStyle.Jewel:
                GlowText(Serif, labelled, box, Ink, Level("glow"));
                break;
            default:
                Text(options.Style == PlayTimeStyle.ArcadeTicket ? GridClockFace.Monospace : _font, labelled, box, Ink, 0.91f);
                break;
        }
    }

    private void Cards(Rect2 box, string labelled, bool flip)
    {
        bool grouped = flip && options.Enabled("group", false);
        var parts = grouped ? labelled.Split(' ') : labelled.Replace(" ", "").Select(c => c.ToString()).ToArray();
        int separation = flip ? Level("gap") : options.Enabled("separators") ? 1 : 0;
        var space = R(box);
        float cell = Mathf.Min(space.Size.X / (labelled.Replace(" ", "").Length + 0.12f * separation * parts.Length),
            space.Size.Y * 0.59f);
        float width = parts.Sum(part => part.Length * cell);
        float gap = cell * separation * 0.105f;
        float x = space.GetCenter().X - (width + gap * (parts.Length - 1)) / 2;
        float height = Mathf.Min(space.Size.Y, cell * 1.8f);
        float y = space.GetCenter().Y - height / 2;
        var ink = Ink;
        foreach (var part in parts)
        {
            float cardWidth = cell * part.Length;
            var rect = new Rect2(x, y, cardWidth, height);
            if (!char.IsDigit(part[0]) && !grouped)
                GridClockFace.Text(_canvas, GridClockFace.Monospace, part, rect.GetCenter(), rect.Size.X, rect.Size.Y * 0.42f, ink);
            else
            {
                float radius = flip ? 0.004f + Level("radius") * 0.014f : 0.012f;
                if (flip && Level("shadow") > 0)
                    Panel(Unit(rect.Grow(Level("shadow") * _side * 0.012f)), new Color(0, 0, 0, 0.42f), radius);
                Panel(Unit(rect), Main, radius);
                Panel(Unit(new Rect2(x, y, cardWidth, height * 0.49f)), Main.Lightened(0.105f), radius);
                GridClockFace.Text(_canvas, GridClockFace.Monospace, part, rect.GetCenter(), rect.Size.X * 0.95f, rect.Size.Y * 0.96f, ink);
                _canvas.DrawLine(new Vector2(x, rect.GetCenter().Y), new Vector2(x + cardWidth, rect.GetCenter().Y),
                    new Color(0, 0, 0, flip ? 0.76f : 0.22f), flip ? 1 + Level("seam") * _side * 0.006f : 1);
            }
            if (part.EndsWith('h'))
                ink = flip ? Ink : Colour("minute", "ff9b44");
            else if (part.EndsWith('m'))
                ink = flip ? Ink : Colour("second", "ffc47d");
            x += cardWidth + gap;
        }
    }

    private Rect2 Unit(Rect2 pixels) => new((pixels.Position - _area.Position) / _area.Size, pixels.Size / _area.Size);

    private void Display(Rect2 box, string text, bool led)
    {
        var space = R(box);
        float total = text.Sum(c => char.IsDigit(c) ? 1f : c == ' ' ? 0.20f : 0.44f);
        float width = Mathf.Min(space.Size.X / total, space.Size.Y * (led ? 0.62f : 0.67f));
        float height = width / (led ? 0.62f : 0.67f);
        float x = space.GetCenter().X - total * width / 2;
        float y = space.GetCenter().Y - height / 2;
        Color ink = led ? Ink : Ink.Lerp(Secondary, (3 - Level("contrast", 2)) * 0.17f);
        foreach (char character in text)
        {
            var digit = new Rect2(x, y, width * 0.91f, height);
            if (character is >= '0' and <= '9')
            {
                if (led)
                    LedDigit(digit, Segments[character - '0'], ink);
                else
                    PixelDigit(digit, Pixels[character - '0'], ink);
                x += width;
            }
            else
            {
                if (character == ':')
                {
                    _canvas.DrawCircle(new Vector2(x + width * 0.16f, y + height * 0.35f), width * 0.085f, ink);
                    _canvas.DrawCircle(new Vector2(x + width * 0.16f, y + height * 0.65f), width * 0.085f, ink);
                }
                else if (character != ' ')
                    GridClockFace.Text(_canvas, GridClockFace.Monospace, character.ToString(), new Vector2(x + width * 0.19f, y + height * 0.78f),
                        width * 0.38f, height * 0.45f, ink);
                x += width * (character == ' ' ? 0.20f : 0.44f);
            }
        }
    }

    private void LedDigit(Rect2 digit, int mask, Color ink)
    {
        float thickness = digit.Size.X * (0.085f + Level("thickness") * 0.027f);
        bool rounded = options.Enabled("rounded", false);
        for (int index = 0; index < SegmentAxes.Length; index++)
        {
            bool lit = (mask & 1 << index) != 0;
            if (!lit && !options.Enabled("unlit"))
                continue;
            var axis = SegmentAxes[index];
            var from = digit.Position + axis.From * digit.Size;
            var to = digit.Position + axis.To * digit.Size;
            int glow = lit ? Level("glow") : 0;
            for (int step = glow; step > 0; step--)
                _canvas.DrawLine(from, to, new Color(ink, 0.08f), thickness * (1 + step * 0.65f), true);
            var color = lit ? ink : new Color(ink, 0.12f);
            if (rounded)
            {
                _canvas.DrawLine(from, to, color, thickness, true);
                _canvas.DrawCircle(from, thickness / 2, color, true, -1, true);
                _canvas.DrawCircle(to, thickness / 2, color, true, -1, true);
            }
            else
            {
                var along = (to - from).Normalized() * thickness / 2;
                var across = along.Orthogonal();
                _canvas.DrawColoredPolygon([from - along, from + across, to + across, to + along, to - across, from - across], color);
            }
        }
    }

    private void PixelDigit(Rect2 digit, string rows, Color ink)
    {
        var pixel = digit.Size / new Vector2(3, 5);
        float gap = 0.025f + Level("pixels") * 0.062f;
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < 3; x++)
        {
            var at = digit.Position + new Vector2(x, y) * pixel;
            bool light = ((rows[y] - '0') & (1 << (2 - x))) != 0;
            _canvas.DrawRect(new Rect2(at, pixel * (1 - gap)), light ? ink : new Color(ink, 0.075f));
        }
    }

    private void GlowText(Font font, string text, Rect2 box, Color colour, int glow)
    {
        for (int i = glow; i > 0; i--)
            Text(font, text, box.Grow(i * 0.008f), new Color(colour, 0.16f), 0.90f);
        Text(font, text, box, colour, 0.90f);
    }

    private void CrtText(string text, Rect2 box)
    {
        var font = GridClockFace.Monospace;
        var area = R(box);
        int fontSize = GridClockFace.FitText(font, text, area.Size.X * 0.97f, area.Size.Y * 0.90f, out float width);
        var baseline = area.GetCenter() + new Vector2(-width / 2, (font.GetAscent(fontSize) - font.GetDescent(fontSize)) / 2);
        var ink = Ink;
        // All passes share the same glyph metrics. The glow expands the outline, not the string.
        int glow = Level("glow");
        for (int layer = glow; layer > 0; layer--)
            _canvas.DrawStringOutline(font, baseline, text, HorizontalAlignment.Left, -1, fontSize,
                Math.Max(1, Mathf.RoundToInt(layer * _side * 0.012f)), new Color(ink, 0.11f));
        int aberration = Level("aberration");
        if (aberration > 0)
        {
            var fringe = new Vector2(Mathf.Clamp(fontSize * 0.025f, 0.5f, 2f) * aberration / 3, 0);
            _canvas.DrawString(font, baseline + fringe, text, HorizontalAlignment.Left, -1, fontSize, new Color("f9557a", 0.33f));
            _canvas.DrawString(font, baseline - fringe, text, HorizontalAlignment.Left, -1, fontSize, new Color("56e3ed", 0.33f));
        }
        _canvas.DrawString(font, baseline, text, HorizontalAlignment.Left, -1, fontSize, ink);
    }

    private void TiltedText(Rect2 box, string text, float angle, int glow, Color outline, int face)
    {
        var center = P(box.GetCenter());
        _canvas.DrawSetTransform(center - center.Rotated(angle), angle);
        for (int step = glow; step > 0; step--)
            Text(Slant, text, box.Grow(step * 0.011f), new Color(outline, 0.16f), 0.89f);
        if (options.Style == PlayTimeStyle.Synthwave)
        {
            var area = R(box);
            int fontSize = GridClockFace.FitText(Slant, text, area.Size.X * 0.97f, area.Size.Y * 0.88f, out float width);
            var baseline = area.GetCenter() + new Vector2(-width / 2, (Slant.GetAscent(fontSize) - Slant.GetDescent(fontSize)) / 2);
            int stroke = Math.Max(2, (int)(_side * (face == 2 ? 0.032f : 0.019f)));
            _canvas.DrawStringOutline(Slant, baseline, text, HorizontalAlignment.Left, -1, fontSize, stroke, outline);
            var fill = face switch { 1 => Ink.Lerp(new Color("a1bdec"), 0.42f), 2 => Main.Darkened(0.73f), _ => Ink };
            _canvas.DrawString(Slant, baseline, text, HorizontalAlignment.Left, -1, fontSize, fill);
            if (face == 1)
                _canvas.DrawStringOutline(Slant, baseline - new Vector2(0, 1), text,
                    HorizontalAlignment.Left, -1, fontSize, 1, new Color(Colors.White, 0.47f));
        }
        else
            Text(Slant, text, box, Ink, 0.91f);
        _canvas.DrawSetTransform(Vector2.Zero);
    }
}
