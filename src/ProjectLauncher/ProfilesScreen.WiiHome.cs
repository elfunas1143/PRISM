using Godot;

/// <summary>
/// The side menu over the Wii menu with the look of the console's HOME menu (instrucción del usuario, 2026-12-24): black
/// bands above and below, grey glass between them, white buttons framed in blue and the remote showing at the foot.
/// </summary>
public partial class ProfilesScreen
{
    private Theme WiiMenuTheme()
    {
        var theme = GridKit.MenuTheme(Theme, XmbKit.Medium, PrismUi.Face(700));
        theme.SetStylebox("panel", "UniversalSide", GridKit.Box(GridKit.Palette.Side, 0, margin: 0));
        int round = MenuPx(26);
        theme.SetStylebox("normal", "UniversalRow", GridKit.Box(GridKit.Card, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("hover", "UniversalRow", GridKit.Box(GridKit.Hover, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("pressed", "UniversalRow", GridKit.Box(GridKit.Pressed, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("hover_pressed", "UniversalRow", GridKit.Box(GridKit.Pressed, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("disabled", "UniversalRow", GridKit.Box(new Color("b9bdc4"), round, 2, new Color("8b9099"), 0, 2));
        theme.SetStylebox("focus", "UniversalRow", GridKit.Box(new Color(GridKit.Glow, 0.16f), round, 4, GridKit.Glow, 0));
        // The rows draw their own selection: nothing glides under the pills.
        theme.SetStylebox("panel", "SelectionIndicator", new StyleBoxEmpty());
        theme.SetStylebox("separator", "HSeparator", new StyleBoxEmpty());
        return theme;
    }

    private sealed partial class WiiHomeFrame : Control
    {
        public Control? Top { get; set; }
        public Control? Bottom { get; set; }
        public Color Accent { get; init; }
        private (float, float) _drawn;

        public WiiHomeFrame() => MouseFilter = MouseFilterEnum.Ignore;

        private (float Top, float Bottom) Edges() => (Top is { } top ? top.GlobalPosition.Y - GlobalPosition.Y + top.Size.Y / 2 : 0,
            Bottom is { Visible: true } bottom ? bottom.GlobalPosition.Y - GlobalPosition.Y - 9 : Size.Y - 60);

        public override void _Process(double delta)
        {
            if (Edges() != _drawn)
                QueueRedraw();
        }

        public override void _Draw()
        {
            var (top, bottom) = _drawn = Edges();
            var (black, line) = (new Color("050506"), new Color("8b9099"));
            DrawRect(new Rect2(0, 0, Size.X, top), black);
            DrawRect(new Rect2(0, bottom, Size.X, Size.Y - bottom), black);
            DrawRect(new Rect2(0, top - 1.5f, Size.X, 3), line);
            DrawRect(new Rect2(0, bottom - 1.5f, Size.X, 3), line);
            DrawRect(new Rect2(0, 0, 2, Size.Y), line);
            // The head of the remote, coming up from the foot.
            float unit = Math.Clamp(Size.X / 520, 0.8f, 2.4f);
            var body = new StyleBoxFlat { BgColor = new Color("f1f2f4"), CornerRadiusTopLeft = (int)(9 * unit), CornerRadiusTopRight = (int)(9 * unit), AntiAliasing = true };
            var at = new Vector2(24 * unit, Size.Y - 40 * unit);
            DrawStyleBox(body, new Rect2(at, new Vector2(46, 40) * unit));
            foreach (var bar in new[] { new Rect2(18, 10, 10, 26), new Rect2(10, 18, 26, 10) })
                DrawRect(new Rect2(at + bar.Position * unit, bar.Size * unit), new Color("c3c7ce"));
            DrawRect(new Rect2(at + new Vector2(20, 12) * unit, new Vector2(6, 22) * unit), Colors.White);
            DrawRect(new Rect2(at + new Vector2(12, 20) * unit, new Vector2(22, 6) * unit), Colors.White);
        }
    }
}
