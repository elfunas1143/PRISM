using Godot;
using ProjectLauncher.Core;

/// <summary>The colours of the Grid's music panel, taken from the theme of the Grid: its background, its selection and nothing fixed.</summary>
public sealed record GridMusicColours(Color Panel, Color Card, Color Line, Color Ink, Color Soft, Color Accent, Color OnAccent, Color Halo, Color Border)
{
    public static GridMusicColours From(GridAppearance look, bool dark, bool highContrast)
    {
        if (highContrast)
            return new(Colors.Black, new Color("262626"), new Color("666666"), Colors.White, Colors.White, Colors.Yellow, Colors.Black, Colors.Transparent, Colors.White);
        Color first = new(look.Color), second = new(look.Color2), panel, card, line, ink, soft;
        // A solid background has no second colour.
        if (look.Background == GridBackgroundKind.Solid)
            second = first.Darkened(0.07f);
        if (dark)
        {
            panel = first.Darkened(0.22f);
            while (panel.Luminance > 0.2f)
                panel = panel.Darkened(0.1f);
            panel.ToHsv(out float hue, out float saturation, out float value);
            card = Color.FromHsv(hue, saturation * 0.92f, value + 0.1f);
            line = Color.FromHsv(hue, saturation * 0.78f, value + 0.21f);
            ink = Colors.White;
            soft = Color.FromHsv(hue, Math.Min(saturation, 0.18f), 0.88f);
        }
        else
        {
            panel = first.Lerp(Colors.White, 0.6f);
            while (panel.Luminance < 0.9f)
                panel = panel.Lerp(Colors.White, 0.2f);
            first.ToHsv(out float hue, out float saturation, out _);
            var plate = second.Luminance < 0.6f ? panel.Darkened(0.1f) : second;
            card = plate.Lerp(panel, 0.5f);
            line = plate.Darkened(0.05f);
            // The usual pale blue keeps the launcher's ink; a theme with a colour of its own tints it.
            ink = saturation < 0.05f ? GridPalette.Usual.Ink : Color.FromHsv(hue, 0.54f, 0.24f);
            soft = saturation < 0.05f ? GridPalette.Usual.InkSoft : Color.FromHsv(hue, 0.45f, 0.4f);
        }
        bool own = look.SelectionColor.Length > 0;
        var accent = own ? new Color(look.SelectionColor) : GridPalette.Usual.Accent;
        for (int step = 0; step < 12 && Contrast(accent, panel) < 3; step++)
            accent = accent.Lerp(ink, 0.12f);
        var night = new Color("0c111f");
        var on = Contrast(Colors.White, accent) >= 3.5f || Contrast(Colors.White, accent) >= Contrast(night, accent) ? Colors.White : night;
        var halo = look.Selection == GridSelectionStyle.Ring ? Colors.Transparent : own ? new Color(accent, 0.36f) : new Color(0.306f, 0.769f, 0.98f, 0.38f);
        return new(panel, card, line, ink, soft, accent, on, halo, Colors.Transparent);
    }

    /// <summary>The panel over the Shelf: walnut glass bound in brass, amber where the selection is.</summary>
    public static GridMusicColours Shelf => new(new Color(0.125f, 0.08f, 0.052f, 0.98f), new Color("3b2a1f"), new Color("5a4433"), EditKit.ShelfCream, EditKit.ShelfDim,
        EditKit.ShelfAmber, EditKit.ShelfWalnut, new Color(EditKit.ShelfAmber, 0.16f), EditKit.ShelfBrass);

    /// <summary>The panel over the XMB: the console's dark band, plain white.</summary>
    public static GridMusicColours Xmb => new(new Color(0.01f, 0.02f, 0.05f, 0.94f), new Color("1b2130"), new Color("3a4254"), Colors.White, new Color("b9c0cf"),
        Colors.White, new Color("0b1120"), new Color(1, 1, 1, 0.14f), new Color(1, 1, 1, 0.22f));

    /// <summary>The panel over an interface whose windows already have colours of their own; its accent is made to be seen.</summary>
    public static GridMusicColours Of(GridPalette look, Color? panel = null, Color? border = null)
    {
        var back = panel ?? look.Panel;
        var accent = look.Accent;
        for (int step = 0; step < 12 && Contrast(accent, back with { A = 1 }) < 3; step++)
            accent = accent.Lerp(look.Ink, 0.12f);
        return new(back, look.Card, look.Line, look.Ink, look.InkSoft, accent, Contrast(look.OnAccent, accent) >= 3 ? look.OnAccent : accent.Luminance > 0.4f ? new Color("0c111f") : Colors.White, new Color(accent, 0.28f), border ?? look.Edge);
    }

    /// <summary>The contrast between two colours, from 1 to 21 (WCAG).</summary>
    public static float Contrast(Color one, Color other)
    {
        float a = one.SrgbToLinear().Luminance, b = other.SrgbToLinear().Luminance;
        return (Math.Max(a, b) + 0.05f) / (Math.Min(a, b) + 0.05f);
    }
}

/// <summary>A rounded bar for the song or the volume; the mouse can press or drag along it.</summary>
public sealed partial class GridMusicBar : Control
{
    private float _value;
    private bool _dragging;

    public int Thickness { get; init; } = 8;
    public Color Track { get; init; }
    public Color Fill { get; init; }
    public Action<float>? Picked { get; init; }

    public float Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(value, 0, 1);
            if (Mathf.IsEqualApprox(value, _value))
                return;
            _value = value;
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // Taller than what it draws, so it is easy to press.
        CustomMinimumSize = new Vector2(0, Thickness * 3);
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } press)
            _dragging = press.Pressed;
        else if (input is not InputEventMouseMotion || !_dragging)
            return;
        if (_dragging && input is InputEventMouse at && Size.X > 0)
            Picked?.Invoke(Math.Clamp(at.Position.X / Size.X, 0, 1));
        AcceptEvent();
    }

    public override void _Draw()
    {
        var area = new Rect2(0, (Size.Y - Thickness) / 2, Size.X, Thickness);
        DrawStyleBox(GridKit.Box(Track, Thickness / 2 + 1, 0, null, 0), area);
        if (_value > 0)
            DrawStyleBox(GridKit.Box(Fill, Thickness / 2 + 1, 0, null, 0), new Rect2(area.Position, Math.Max(Thickness, Size.X * _value), Thickness));
    }
}

/// <summary>Runs something on every frame while the control it belongs to is on screen.</summary>
public sealed partial class MusicFrame : Node
{
    public Action? Frame { get; set; }

    public override void _Process(double delta) => Frame?.Invoke();
}

/// <summary>The record that shows behind the cover.</summary>
public sealed partial class GridVinyl : Control
{
    public Color Label { get; init; }
    public Color Hole { get; init; }
    /// <summary>A compact disc, for the consoles that read them.</summary>
    public bool Silver { get; init; }

    public override void _Draw()
    {
        var centre = Size / 2;
        float radius = Size.X / 2, unit = radius / 116;
        if (Silver)
        {
            DrawCircle(centre, radius, new Color("c9d0dc"), true, -1, true);
            string[] shine = ["bfe9ff", "e6d2ff", "d6ffe6", "fff3c8"];
            for (int ray = 0; ray < 8; ray++)
            {
                float turn = ray * Mathf.Tau / 8 + 0.3f;
                DrawPolygon([centre, centre + Vector2.Right.Rotated(turn) * radius, centre + Vector2.Right.Rotated(turn + 0.16f) * radius, centre + Vector2.Right.Rotated(turn + 0.32f) * radius],
                    [Colors.White with { A = 0.3f }, new Color(shine[ray % 4], 0), new Color(shine[ray % 4], 0.95f), new Color(shine[ray % 4], 0)]);
            }
            DrawArc(centre, radius - unit, 0, Mathf.Tau, 96, new Color(1, 1, 1, 0.8f), 2 * unit, true);
            DrawCircle(centre, 36 * unit, new Color("eef1f6"), true, -1, true);
            DrawArc(centre, 36 * unit, 0, Mathf.Tau, 64, Label, 4 * unit, true);
            DrawCircle(centre, 15 * unit, Hole, true, -1, true);
            return;
        }
        DrawCircle(centre, radius, new Color("16181f"), true, -1, true);
        for (float groove = 42; groove < 113; groove += 5)
            DrawArc(centre, groove * unit, 0, Mathf.Tau, 96, new Color("2c303d"), Math.Max(1, 1.6f * unit), true);
        DrawCircle(centre, 36 * unit, Label, true, -1, true);
        DrawCircle(centre, 5 * unit, Hole, true, -1, true);
    }
}
