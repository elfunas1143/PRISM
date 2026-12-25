using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The mouse as the hand of the Wii remote: it leans with the movement and closes to hold something. It is the system's
/// own cursor, so it also goes over the windows and hides with the controller as the usual one.
/// </summary>
public partial class WiiPointer : Node
{
    private const int Lean = 4;
    private static readonly string[] Fills = ["8fd6f7", "ff9d9d", "9fe39a", "ffe08a"], Numbers = ["1c8ed6", "d8322a", "2c9a35", "b87a00"];
    private readonly Dictionary<(int, bool), Texture2D> _drawn = [];
    private float _tilt, _last = float.NaN;
    private int _size;
    private (int Lean, bool Fist)? _shown;
    private bool _worn;

    private int _colour;
    public Func<bool> Holding { get; set; } = () => false;
    public Func<bool> Wanted { get; set; } = () => true;
    /// <summary>The size of a unit of the canvas.</summary>
    public Func<float> Pixels { get; set; } = () => 1;
    public bool Still { get; set; }

    public void Wear(WiiHand colour)
    {
        _colour = (int)colour;
        _drawn.Clear();
        _shown = null;
    }

    public override void _Process(double delta)
    {
        if (!Wanted())
        {
            Drop();
            return;
        }
        int size = Math.Clamp((int)(101 * Pixels()), 40, 170);
        if (size != _size)
        {
            _size = size;
            _drawn.Clear();
            _shown = null;
        }
        float x = GetWindow().GetMousePosition().X;
        float move = float.IsNaN(_last) || delta <= 0 ? 0 : (x - _last) / Math.Max(0.2f, Pixels()) / (float)(delta * 60);
        _last = x;
        _tilt = Mathf.Lerp(_tilt, Still ? 0 : Math.Clamp(move * 0.6f, -16, 16), 1 - MathF.Exp(-(float)delta * 14));
        var now = ((int)MathF.Round(_tilt / Lean), Holding());
        if (now == _shown)
            return;
        _shown = now;
        _worn = true;
        if (!_drawn.TryGetValue(now, out var texture))
            _drawn[now] = texture = Draw(now.Item1 * Lean, now.Item2);
        var tip = new Vector2(texture.GetWidth() / 2f, texture.GetHeight() * 0.22f).Round();
        foreach (var shape in new[] { Input.CursorShape.Arrow, Input.CursorShape.PointingHand })
            Input.SetCustomMouseCursor(texture, shape, tip);
    }

    public override void _ExitTree() => Drop();

    private void Drop()
    {
        if (!_worn)
            return;
        (_worn, _shown) = (false, null);
        foreach (var shape in new[] { Input.CursorShape.Arrow, Input.CursorShape.PointingHand })
            Input.SetCustomMouseCursor(null, shape);
    }

    private static readonly Dictionary<WiiHand, Texture2D> Samples = [];

    /// <summary>The hand on a drawing: the small menu of the settings.</summary>
    public static void Paint(WiiCanvas canvas, Vector2 tip, WiiHand colour)
    {
        if (!Samples.TryGetValue(colour, out var texture))
            Samples[colour] = texture = Render(0, false, (int)colour, 1);
        const float side = 150;
        canvas.Picture(texture, new Rect2(tip - new Vector2(side / 2, side * 0.22f), new Vector2(side, side)), 0, new Rect2(0, 0, 1, 1));
    }

    private Texture2D Draw(int lean, bool fist) => Render(lean, fist, _colour, _size / 84f);

    /// <summary>The hand turned around the tip of its finger, which is always at the same place of the picture.</summary>
    private static Texture2D Render(int lean, bool fist, int colour, float scale)
    {
        const string open = "M17 46V13a8 8 0 0 1 16 0v18q2-5 8-4t6 6q3-4 8-2t5 7v19c0 10-5 13-6 19H21C19 68 7 58 5 49c-1-6 7-9 12-3Z",
            closed = "M13 46V34q1-7 9-6t7 4q3-5 9-4t6 5q4-3 8-1t5 6v20c0 9-4 13-5 18H20C18 68 7 60 6 52q0-6 7-6Z";
        string shape = fist ? closed : open, turn = $"rotate({lean} 25 5)";
        // The number of the remote, drawn: the picture reader has no letters.
        string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-37 -22 124 124\" width=\"124\" height=\"124\"><defs><linearGradient id=\"h\" x2=\"0\" y2=\"1\"><stop offset=\".45\" stop-color=\"#fff\"/>"
            + $"<stop offset=\"1\" stop-color=\"#{Fills[colour]}\"/></linearGradient></defs><g transform=\"translate(4 6) {turn}\" fill=\"#000\" stroke=\"#000\" stroke-width=\"4.5\" opacity=\".22\"><path d=\"{shape}\"/></g>"
            + $"<g transform=\"{turn}\"><path d=\"{shape}\" fill=\"url(#h)\" stroke=\"#1a1a1a\" stroke-width=\"4.5\" stroke-linejoin=\"round\"/><path d=\"M31 53l6-4v18\" fill=\"none\" stroke=\"#{Numbers[colour]}\" stroke-width=\"5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></g></svg>";
        var image = new Image();
        image.LoadSvgFromString(svg, scale);
        return ImageTexture.CreateFromImage(image);
    }
}
