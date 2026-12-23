using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Controls with the Grid's own look (instrucción del usuario, 2026-12-15) for its edit panel, edit-mode menu, colour
/// window and widget editor: light rounded cards with soft shadows, the Grid's rounded font and the cyan selection.
/// </summary>
public static class GridKit
{
    /// <summary>The colours in use: those of the Grid on screen (2026-12-23), so its windows and the side menu follow the user's look.</summary>
    public static GridPalette Palette { get; set; } = GridPalette.Usual;

    public static Color Ink => Palette.Ink;
    public static Color InkSoft => Palette.InkSoft;
    public static Color Accent => Palette.Accent;
    public static Color OnAccent => Palette.OnAccent;
    public static Color Glow => Palette.Glow;
    public static Color Card => Palette.Card;
    public static Color Line => Palette.Line;
    public static Color Hover => Palette.Hover;
    public static Color Pressed => Palette.Pressed;
    public static Color Track => Palette.Track;
    public static Color Groove => Palette.Groove;
    public static Color Raised => Palette.Raised;
    public static Color Danger => Palette.Danger;

    /// <summary>The colour of an icon or a drawing: its own in the usual look, the accent in a look with colours of its own.</summary>
    public static Color Tone(Color usual) => Palette.Own ? Accent : usual;

    public static StyleBoxFlat Box(Color fill, int radius, int border = 0, Color? borderColor = null, int margin = 10, int shadow = 0)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill, BorderColor = borderColor ?? Colors.Transparent, AntiAliasing = true,
            ShadowColor = new Color(0.1f, 0.15f, 0.3f, shadow > 0 ? 0.14f : 0), ShadowSize = shadow, ShadowOffset = new Vector2(0, shadow / 3f)
        };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border);
        box.ContentMarginLeft = box.ContentMarginRight = margin * 1.6f;
        box.ContentMarginTop = box.ContentMarginBottom = margin;
        return box;
    }

    /// <summary>The selected control: a cyan outline with a soft glow, as the Grid's selection.</summary>
    public static StyleBoxFlat Focus(int radius, int margin = 10)
    {
        var box = Box(Colors.Transparent, radius, 3, Glow, margin);
        box.ShadowColor = new Color(Glow, 0.45f);
        box.ShadowSize = 10;
        return box;
    }

    /// <summary>The theme of the Grid's windows. High contrast keeps the universal theme, made for it.</summary>
    public static Theme WindowTheme(Theme baseTheme, Font font, Font bold)
    {
        var theme = (Theme)baseTheme.Duplicate();
        int size = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        int unit = Math.Max(4, size / 4);
        theme.DefaultFont = font;
        theme.SetTypeVariation("UniversalHeader", "Label");
        theme.SetTypeVariation("UniversalCaption", "Label");
        theme.SetTypeVariation("UniversalPanel", "Panel");
        theme.SetTypeVariation("GridSection", "Label");
        theme.SetFontSize("font_size", "UniversalHeader", (int)Math.Round(size * 1.55));
        theme.SetFont("font", "UniversalHeader", bold);
        theme.SetFont("font", "GridSection", bold);
        theme.SetFontSize("font_size", "GridSection", (int)Math.Round(size * 1.08));
        theme.SetFontSize("font_size", "UniversalCaption", Math.Max(12, (int)Math.Round(size * 0.88)));
        theme.SetColor("font_color", "UniversalHeader", Ink);
        theme.SetColor("font_color", "GridSection", Ink);
        theme.SetColor("font_color", "UniversalCaption", InkSoft);
        theme.SetColor("font_color", "Label", Ink);
        theme.SetStylebox("panel", "PopupPanel", new StyleBoxEmpty());
        LauncherStyles.ReadableTooltips(theme);
        var panel = Box(Palette.Panel, 30, 2, Palette.Edge, 0);
        theme.SetStylebox("panel", "UniversalPanel", panel);
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "CheckButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, Box(Card, 22, 1, Line, unit + 2, 4));
            theme.SetStylebox("hover", type, Box(Hover, 22, 1, Line, unit + 2, 4));
            theme.SetStylebox("pressed", type, Box(Pressed, 22, 1, Glow, unit + 2, 2));
            theme.SetStylebox("hover_pressed", type, Box(Pressed, 22, 1, Glow, unit + 2, 2));
            theme.SetStylebox("disabled", type, Box(new Color(Card, 0.45f), 22, 1, Line, unit + 2));
            theme.SetStylebox("focus", type, Focus(22, unit + 2));
            foreach (string colour in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                theme.SetColor(colour, type, Ink);
            theme.SetColor("font_disabled_color", type, new Color(InkSoft, 0.55f));
            theme.SetFont("font", type, bold);
        }
        theme.SetStylebox("normal", "LineEdit", Box(Card, 14, 1, Line, unit + 2));
        theme.SetStylebox("focus", "LineEdit", Focus(14, unit + 2));
        theme.SetStylebox("read_only", "LineEdit", Box(new Color(Card, 0.6f), 14, 1, Line, unit + 2));
        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(InkSoft, 0.7f));
        theme.SetColor("caret_color", "LineEdit", Accent);
        theme.SetStylebox("panel", "PopupMenu", Box(Card, 16, 1, Line, unit + 2));
        theme.SetColor("font_color", "PopupMenu", Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Ink);
        theme.SetStylebox("hover", "PopupMenu", Box(Pressed, 10, 0, null, unit));
        theme.SetStylebox("panel", "ItemList", Box(Card, 16, 1, Line, unit));
        theme.SetStylebox("focus", "ItemList", Focus(16, unit));
        theme.SetStylebox("selected", "ItemList", Box(Pressed, 10, 0, null, unit));
        theme.SetStylebox("selected_focus", "ItemList", Box(Pressed, 10, 0, null, unit));
        theme.SetStylebox("cursor", "ItemList", Box(Colors.Transparent, 10, 2, Glow, unit));
        theme.SetStylebox("cursor_unfocused", "ItemList", new StyleBoxEmpty());
        theme.SetColor("font_color", "ItemList", Ink);
        theme.SetColor("font_selected_color", "ItemList", Ink);
        theme.SetColor("font_hovered_color", "ItemList", Ink);
        theme.SetStylebox("panel", "PanelContainer", new StyleBoxEmpty());
        theme.SetColor("font_color", "RichTextLabel", Ink);
        theme.SetColor("default_color", "RichTextLabel", Ink);
        return theme;
    }

    /// <summary>
    /// The universal menu over the Grid (2026-12-20): a light floating panel, white cards as rows, coloured icons and
    /// the Grid's glowing outline as the selection. The content and order are those of the universal menu.
    /// </summary>
    public static Theme MenuTheme(Theme baseTheme, Font font, Font bold)
    {
        var theme = WindowTheme(baseTheme, font, bold);
        int size = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        theme.SetTypeVariation("UniversalRow", "Button");
        theme.SetTypeVariation("UniversalSide", "Panel");
        theme.SetTypeVariation("SelectionIndicator", "Panel");
        var side = Box(Palette.Side, 30, 2, Palette.Edge, 0);
        side.ShadowColor = new Color(0.1f, 0.16f, 0.3f, 0.28f);
        side.ShadowSize = 28;
        theme.SetStylebox("panel", "UniversalSide", side);
        var glow = Box(Colors.Transparent, 16, 3, Glow, 0);
        glow.ShadowColor = new Color(Glow, 0.4f);
        glow.ShadowSize = 10;
        theme.SetStylebox("panel", "SelectionIndicator", glow);
        theme.SetStylebox("normal", "UniversalRow", Box(Card, 16, 1, Line, 0, 2));
        theme.SetStylebox("hover", "UniversalRow", Box(Hover, 16, 1, Line, 0, 2));
        theme.SetStylebox("pressed", "UniversalRow", Box(Pressed, 16, 1, Glow, 0, 2));
        theme.SetStylebox("hover_pressed", "UniversalRow", Box(Pressed, 16, 1, Glow, 0, 2));
        theme.SetStylebox("disabled", "UniversalRow", Box(new Color(Card, 0.5f), 16, 1, Line, 0, 2));
        // The gliding selection passes behind the cards, so the selected one draws its own outline too (2026-12-23).
        theme.SetStylebox("focus", "UniversalRow", Box(Colors.Transparent, 16, 3, Glow, 0));
        theme.SetColor("font_color", "UniversalRow", Ink);
        theme.SetColor("font_disabled_color", "UniversalRow", InkSoft);
        theme.SetFont("font", "UniversalRow", bold);
        theme.SetConstant("tinted_icons", "UniversalRow", 1);
        theme.SetFontSize("font_size", "UniversalHeader", (int)Math.Round(size * 1.4));
        var line = new StyleBoxLine { Color = Line, Thickness = 2 };
        theme.SetStylebox("separator", "HSeparator", line);
        return theme;
    }

    /// <summary>The colour of an icon in the Grid's menus: always the same for the same icon.</summary>
    public static Color IconTint(string icon)
    {
        if (Palette.Own)
            return Accent;
        Color[] palette = [new("4f7cf0"), new("2bb5a0"), new("f0a028"), new("8f6bf0"), new("ef5d7a"), new("38a8e0"), new("5bbf5a"), new("e0703a")];
        int hash = 17;
        foreach (char letter in icon)
            hash = hash * 31 + letter;
        return palette[(hash & 0x7fffffff) % palette.Length];
    }

    /// <summary>A white card that groups the controls of one option.</summary>
    public static PanelContainer CardBox(string name)
    {
        var card = new PanelContainer { Name = name, MouseFilter = Control.MouseFilterEnum.Pass };
        card.AddThemeStyleboxOverride("panel", Box(new Color(Card, 0.78f), 22, 1, Palette.Edge, 12, 6));
        return card;
    }

    public static void Paint(Control control, Color fill, int radius, Color? border = null)
    {
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            control.AddThemeStyleboxOverride(state, Box(state.Contains("hover") ? fill.Lightened(0.06f) : fill, radius, border is null ? 0 : 1, border, 6));
        control.AddThemeStyleboxOverride("focus", Focus(radius, 6));
    }
}

/// <summary>
/// One value chosen by moving left and right while it is selected (or by clicking its arrows): XS S M L XL, the
/// scrolling, the icon format. Up and down leave it as any other control.
/// </summary>
public partial class GridStepper : Button
{
    private IReadOnlyList<string> _values = [];
    private int _index;

    public event Action<int>? Changed;
    public bool Wraps { get; set; }

    /// <summary>The colour of the arrows, for the panels of the Shelf and the XMB on their dark backgrounds.</summary>
    public Color ArrowColor { get; set; } = GridKit.Ink;

    /// <summary>
    /// Every value side by side as one segmented control, the chosen one raised (Personalizar Cuadrícula, 2026-12-20);
    /// the controller still steps with left and right.
    /// </summary>
    public bool Segmented
    {
        get => _segmented;
        set
        {
            _segmented = value;
            Index = _index;
            // Button measures itself natively, so the height is given as the custom minimum.
            if (value)
                CustomMinimumSize = new Vector2(0, 40);
        }
    }
    private bool _segmented;


    public int Index
    {
        get => _index;
        set
        {
            _index = Math.Clamp(value, 0, Math.Max(0, _values.Count - 1));
            Text = _segmented ? "" : _values.Count > 0 ? _values[_index] : "";
            QueueRedraw();
        }
    }

    public GridStepper(string name, IReadOnlyList<string> values, int index)
    {
        Name = name;
        _values = values;
        Alignment = HorizontalAlignment.Center;
        CustomMinimumSize = new Vector2(220, 0);
        SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        Index = index;
    }

    public void Step(int direction)
    {
        int next = Wraps ? (_index + direction + _values.Count) % Math.Max(1, _values.Count) : Math.Clamp(_index + direction, 0, _values.Count - 1);
        if (next == _index)
            return;
        Index = next;
        Changed?.Invoke(_index);
    }

    /// <summary>Goes straight to a value, as a click on it would (a mouse wheel or the controller regression).</summary>
    public void Choose(int index)
    {
        index = Math.Clamp(index, 0, Math.Max(0, _values.Count - 1));
        if (index == _index)
            return;
        Index = index;
        Changed?.Invoke(_index);
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true) || input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
        {
            AcceptEvent();
            Step(input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true) ? -1 : 1);
        }
        else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            AcceptEvent();
            GrabFocus();
            if (_segmented && _values.Count > 0)
                Choose(Math.Clamp((int)(click.Position.X / Math.Max(1, Size.X) * _values.Count), 0, _values.Count - 1));
            else
                Step(click.Position.X < Size.X / 2 ? -1 : 1);
        }
        else if (input.IsActionPressed("ui_accept", allowEcho: false, exactMatch: true))
        {
            // Confirm moves on to the next value too, round to the first after the last.
            AcceptEvent();
            int next = (_index + 1) % Math.Max(1, _values.Count);
            if (next != _index)
            {
                Index = next;
                Changed?.Invoke(_index);
            }
        }
    }

    public override void _Draw()
    {
        if (_segmented)
        {
            DrawSegments();
            return;
        }
        float h = Size.Y;
        float s = Mathf.Clamp(h * 0.2f, 5, 12);
        var left = new Color(ArrowColor, _index > 0 || Wraps ? 0.85f : 0.2f);
        var right = new Color(ArrowColor, _index < _values.Count - 1 || Wraps ? 0.85f : 0.2f);
        float pad = Mathf.Max(14, h * 0.45f);
        DrawColoredPolygon([new Vector2(pad, h / 2), new Vector2(pad + s, h / 2 - s), new Vector2(pad + s, h / 2 + s)], left);
        DrawColoredPolygon([new Vector2(Size.X - pad, h / 2), new Vector2(Size.X - pad - s, h / 2 - s), new Vector2(Size.X - pad - s, h / 2 + s)], right);
    }

    private void DrawSegments()
    {
        if (_values.Count == 0)
            return;
        var area = new Rect2(Vector2.Zero, Size);
        var track = new StyleBoxFlat { BgColor = GridKit.Track, AntiAliasing = true };
        track.SetCornerRadiusAll((int)(Size.Y / 2.6f));
        DrawStyleBox(track, area);
        var font = GetThemeFont("font");
        int size = GetThemeFontSize("font_size");
        float width = (Size.X - 8) / _values.Count;
        for (int index = 0; index < _values.Count; index++)
        {
            var cell = new Rect2(4 + index * width, 4, width, Size.Y - 8);
            bool chosen = index == _index;
            if (chosen)
            {
                var raised = new StyleBoxFlat { BgColor = GridKit.Raised, ShadowColor = new Color(0.1f, 0.14f, 0.3f, 0.16f), ShadowSize = 4, AntiAliasing = true };
                raised.SetCornerRadiusAll((int)(cell.Size.Y / 2.6f));
                DrawStyleBox(raised, cell);
            }
            var colour = chosen ? GridKit.Accent : new Color(GridKit.Ink, 0.72f);
            float textWidth = font.GetStringSize(_values[index], HorizontalAlignment.Left, -1, size).X;
            float x = cell.Position.X + Mathf.Max(0, (cell.Size.X - textWidth) / 2);
            float y = cell.Position.Y + (cell.Size.Y - font.GetHeight(size)) / 2 + font.GetAscent(size);
            DrawString(font, new Vector2(x, y), _values[index], HorizontalAlignment.Left, cell.Size.X - 4, size, colour);
        }
    }
}

/// <summary>
/// A card with a small drawing of what an option does and its name underneath (the distribution and how folders
/// open). The chosen one has the accent ring.
/// </summary>
public partial class GridPreviewCard : Button
{
    public enum Picture { Presentation, Full, FolderInline, FolderWindow, FolderFullScreen, Panel, Handheld, Glow, Ring, Lift, Pulse }

    private readonly Picture _picture;
    private readonly string _caption;
    private readonly Font _font;
    private bool _chosen;

    public bool Chosen
    {
        get => _chosen;
        set
        {
            _chosen = value;
            QueueRedraw();
        }
    }

    public GridPreviewCard(string name, Picture picture, string caption, Font font)
    {
        Name = name;
        _picture = picture;
        _caption = caption;
        _font = font;
        AccessibilityName = caption;
        TooltipText = caption;
        CustomMinimumSize = new Vector2(150, 150);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            AddThemeStyleboxOverride(state, GridKit.Box(state.Contains("hover") ? GridKit.Hover : GridKit.Card, 22, 1, GridKit.Line, 10, 4));
        var focus = GridKit.Focus(22);
        AddThemeStyleboxOverride("focus", focus);
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        // The name at the foot; the drawing takes the area above it.
        int fontSize = Math.Max(12, GetThemeFontSize("font_size"));
        float caption = fontSize * 1.9f + 6;
        float textWidth = _font.GetStringSize(_caption, HorizontalAlignment.Left, -1, fontSize).X;
        DrawString(_font, new Vector2(Mathf.Max(8, (Size.X - textWidth) / 2), Size.Y - caption * 0.42f), _caption, HorizontalAlignment.Left,
            Size.X - 16, fontSize, _chosen ? GridKit.Accent : GridKit.Ink);
        var area = new Rect2(14, 14, Size.X - 28, Mathf.Max(20, Size.Y - caption - 18));
        var screen = GridKit.Box(GridKit.Palette.Own ? GridKit.Track : new Color("eef3fb"), 12, 1, GridKit.Line, 0);
        DrawStyleBox(screen, area);
        // The drawings keep their pale blues in the usual look and mix the theme's own colours in the others.
        static Color Mix(string usual, float faint) => GridKit.Palette.Own ? GridKit.InkSoft.Lerp(GridKit.Track, faint) : new Color(usual);
        var tile = Mix("9fb2d6", 0.45f);
        var soft = Mix("c9d6ee", 0.7f);
        var accent = new Color(GridKit.Glow, 0.9f);
        float pad = area.Size.X * 0.07f;
        var inner = area.Grow(-pad);

        void Tiles(Rect2 zone, int columns, int rows, Color color, int highlight = -1)
        {
            float gap = zone.Size.X * 0.04f;
            float side = Mathf.Min((zone.Size.X - gap * (columns - 1)) / columns, (zone.Size.Y - gap * (rows - 1)) / rows);
            float width = columns * side + (columns - 1) * gap;
            var origin = zone.Position + new Vector2((zone.Size.X - width) / 2, 0);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    var rect = new Rect2(origin + new Vector2(c * (side + gap), r * (side + gap)), new Vector2(side, side));
                    DrawStyleBox(GridKit.Box(r * columns + c == highlight ? accent : color, (int)(side * 0.22f), 0, null, 0), rect);
                }
        }

        switch (_picture)
        {
            case Picture.Presentation:
            {
                var hero = new Rect2(inner.Position, new Vector2(inner.Size.X, inner.Size.Y * 0.46f));
                DrawStyleBox(GridKit.Box(Mix("b7c6e4", 0.62f), 8, 0, null, 0), hero);
                DrawRect(new Rect2(hero.Position + new Vector2(hero.Size.X * 0.08f, hero.Size.Y * 0.3f), new Vector2(hero.Size.X * 0.36f, hero.Size.Y * 0.18f)), GridKit.Ink);
                DrawRect(new Rect2(hero.Position + new Vector2(hero.Size.X * 0.08f, hero.Size.Y * 0.58f), new Vector2(hero.Size.X * 0.24f, hero.Size.Y * 0.1f)), new Color(GridKit.Ink, 0.4f));
                Tiles(new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.56f), new Vector2(inner.Size.X, inner.Size.Y * 0.44f)), 5, 1, tile, 0);
                break;
            }
            case Picture.Full:
            {
                var pill = new Rect2(inner.Position + new Vector2(inner.Size.X * 0.3f, 0), new Vector2(inner.Size.X * 0.4f, inner.Size.Y * 0.1f));
                DrawStyleBox(GridKit.Box(GridKit.Raised, 20, 1, GridKit.Line, 0), pill);
                Tiles(new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.18f), new Vector2(inner.Size.X, inner.Size.Y * 0.82f)), 5, 3, tile, 0);
                break;
            }
            case Picture.Panel:
            {
                var rail = new Rect2(inner.Position, new Vector2(inner.Size.X * 0.12f, inner.Size.Y));
                DrawStyleBox(GridKit.Box(GridKit.Raised, 8, 1, GridKit.Line, 0), rail);
                for (int dot = 0; dot < 4; dot++)
                    DrawCircle(rail.Position + new Vector2(rail.Size.X / 2, rail.Size.Y * (0.18f + dot * 0.2f)), rail.Size.X * 0.22f, soft);
                var feature = new Rect2(inner.Position + new Vector2(inner.Size.X * 0.17f, 0), new Vector2(inner.Size.X * 0.83f, inner.Size.Y * 0.42f));
                DrawStyleBox(GridKit.Box(Mix("b7c6e4", 0.62f), 8, 0, null, 0), feature);
                DrawRect(new Rect2(feature.Position + feature.Size * new Vector2(0.06f, 0.55f), feature.Size * new Vector2(0.3f, 0.14f)), GridKit.Ink);
                Tiles(new Rect2(inner.Position + new Vector2(inner.Size.X * 0.17f, inner.Size.Y * 0.52f), new Vector2(inner.Size.X * 0.83f, inner.Size.Y * 0.48f)), 5, 2, tile, 0);
                break;
            }
            case Picture.Handheld:
            {
                DrawRect(new Rect2(inner.Position, new Vector2(inner.Size.X, inner.Size.Y * 0.08f)), GridKit.Ink);
                var top = new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.12f), new Vector2(inner.Size.X, inner.Size.Y * 0.36f));
                DrawStyleBox(GridKit.Box(Mix("b7c6e4", 0.62f), 6, 0, null, 0), top);
                DrawRect(new Rect2(top.Position + new Vector2(0, top.Size.Y * 0.7f), new Vector2(top.Size.X, top.Size.Y * 0.3f)), GridKit.Raised);
                for (int dot = 0; dot < 6; dot++)
                    DrawCircle(inner.Position + new Vector2(inner.Size.X * (0.14f + dot * 0.144f), inner.Size.Y * 0.57f), inner.Size.Y * 0.045f, accent);
                Tiles(new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.67f), new Vector2(inner.Size.X, inner.Size.Y * 0.33f)), 7, 2, Mix("aab4c4", 0.45f), 0);
                break;
            }
            case Picture.FolderInline:
            {
                var top = new Rect2(inner.Position, new Vector2(inner.Size.X, inner.Size.Y * 0.3f));
                Tiles(top, 4, 1, tile, 1);
                var band = new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.36f), new Vector2(inner.Size.X, inner.Size.Y * 0.34f));
                DrawStyleBox(GridKit.Box(Mix("dbe4f3", 0.82f), 10, 0, null, 0), band);
                Tiles(band.Grow(-band.Size.Y * 0.15f), 5, 1, soft);
                Tiles(new Rect2(inner.Position + new Vector2(0, inner.Size.Y * 0.76f), new Vector2(inner.Size.X, inner.Size.Y * 0.24f)), 4, 1, tile);
                break;
            }
            case Picture.FolderWindow:
            {
                Tiles(inner, 4, 3, new Color(tile, 0.45f));
                var window = new Rect2(inner.Position + inner.Size * new Vector2(0.18f, 0.16f), inner.Size * new Vector2(0.64f, 0.68f));
                DrawStyleBox(GridKit.Box(GridKit.Raised, 12, 1, GridKit.Line, 0, 6), window);
                Tiles(window.Grow(-window.Size.X * 0.1f), 3, 2, tile, 0);
                break;
            }
            case Picture.Glow or Picture.Ring or Picture.Lift or Picture.Pulse:
            {
                // One icon in the middle, marked as the selection style marks it.
                float side = Mathf.Min(inner.Size.X, inner.Size.Y) * 0.62f;
                var icon = new Rect2(inner.GetCenter() - new Vector2(side, side) / 2, new Vector2(side, side));
                var teal = GridKit.Tone(new Color("2bb5c8"));
                if (_picture == Picture.Glow)
                    for (int ring = 4; ring >= 1; ring--)
                        DrawStyleBox(GridKit.Box(Colors.Transparent, (int)(side * 0.24f) + ring * 3, 3, new Color(GridKit.Glow, 0.18f * (5 - ring) / 4), 0), icon.Grow(ring * 3.5f));
                if (_picture == Picture.Ring)
                    DrawStyleBox(GridKit.Box(Colors.Transparent, (int)(side * 0.3f), 3, GridKit.Accent, 0), icon.Grow(6));
                if (_picture == Picture.Lift)
                {
                    icon = new Rect2(icon.Position - new Vector2(0, side * 0.1f), icon.Size * 1.04f);
                    var shadow = GridKit.Box(new Color(0, 0, 0, 0), (int)(side * 0.22f), 0, null, 0);
                    shadow.ShadowColor = new Color(0.1f, 0.14f, 0.3f, 0.35f);
                    shadow.ShadowSize = 12;
                    shadow.ShadowOffset = new Vector2(0, 8);
                    DrawStyleBox(shadow, icon);
                }
                if (_picture == Picture.Pulse)
                    DrawStyleBox(GridKit.Box(new Color(GridKit.Glow, 0.3f), (int)(side * 0.32f), 0, null, 0), icon.Grow(side * 0.1f));
                DrawStyleBox(GridKit.Box(teal, (int)(side * 0.22f), 3, Colors.White, 0), icon);
                if (_picture == Picture.Glow)
                    DrawStyleBox(GridKit.Box(Colors.Transparent, (int)(side * 0.26f), 3, GridKit.Glow, 0), icon.Grow(3));
                break;
            }
            case Picture.FolderFullScreen:
            {
                DrawStyleBox(GridKit.Box(GridKit.Raised, 10, 1, GridKit.Line, 0), inner);
                var name = new Rect2(inner.Position + new Vector2(inner.Size.X * 0.08f, inner.Size.Y * 0.08f), new Vector2(inner.Size.X * 0.34f, inner.Size.Y * 0.1f));
                DrawRect(name, GridKit.Ink);
                Tiles(new Rect2(inner.Position + new Vector2(inner.Size.X * 0.06f, inner.Size.Y * 0.28f), new Vector2(inner.Size.X * 0.88f, inner.Size.Y * 0.66f)), 4, 2, tile, 0);
                break;
            }
        }
        if (_chosen)
        {
            var ring = GridKit.Box(Colors.Transparent, 24, 3, GridKit.Accent, 0);
            DrawStyleBox(ring, new Rect2(Vector2.Zero, Size).Grow(-2));
            // A small check in the corner.
            var centre = new Vector2(Size.X - 22, 22);
            DrawCircle(centre, 12, GridKit.Accent);
            DrawPolyline([centre + new Vector2(-6, 0), centre + new Vector2(-1.5f, 4.5f), centre + new Vector2(6, -4)], GridKit.OnAccent, 2.5f, true);
        }
    }
}

/// <summary>A colour to choose: a theme (two colours) or one colour, drawn as a rounded swatch.</summary>
public partial class GridSwatch : Button
{
    private Color _first;
    private Color _second;
    private bool _chosen;

    public void SetColours(Color first, Color second)
    {
        _first = first;
        _second = second;
        QueueRedraw();
    }

    public bool Chosen
    {
        get => _chosen;
        set
        {
            _chosen = value;
            QueueRedraw();
        }
    }

    public GridSwatch(string name, Color first, Color second, string accessible)
    {
        Name = name;
        _first = first;
        _second = second;
        AccessibilityName = accessible;
        TooltipText = accessible;
        CustomMinimumSize = new Vector2(58, 58);
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        AddThemeStyleboxOverride("focus", GridKit.Focus(18, 0));
    }

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size).Grow(-4);
        // Rounded gradient from the first colour (top) to the second (bottom).
        var outline = GridKit.Box(_first, 16, 2, new Color(1, 1, 1, 0.95f), 0, 4);
        DrawStyleBox(outline, area);
        var lower = new Rect2(area.Position + new Vector2(0, area.Size.Y / 2), new Vector2(area.Size.X, area.Size.Y / 2)).Grow(-2);
        var bottom = GridKit.Box(_second, 14, 0, null, 0);
        bottom.CornerRadiusTopLeft = bottom.CornerRadiusTopRight = 0;
        DrawStyleBox(bottom, lower);
        if (_chosen)
        {
            DrawStyleBox(GridKit.Box(Colors.Transparent, 18, 3, GridKit.Accent, 0), new Rect2(Vector2.Zero, Size).Grow(-1));
            var centre = area.GetCenter();
            DrawCircle(centre, 11, GridKit.Accent);
            DrawPolyline([centre + new Vector2(-5.5f, 0), centre + new Vector2(-1.5f, 4), centre + new Vector2(5.5f, -4)], GridKit.OnAccent, 2.5f, true);
        }
    }
}

/// <summary>A choice of a Grid window: a large row with a title, a detail and a check mark when it is the chosen one.</summary>
public partial class GridChoiceRow : Button
{
    private readonly string _title;
    private readonly string _detail;
    private readonly Font _bold;
    private readonly Font _regular;

    public bool Chosen { get; private set; }
    public Texture2D? Thumbnail { get; set; }

    public GridChoiceRow(string name, string title, string detail, bool chosen, Font bold, Font regular)
    {
        Name = name;
        _title = title;
        _detail = detail;
        _bold = bold;
        _regular = regular;
        Chosen = chosen;
        AccessibilityName = chosen ? $"{title}, {detail} ✓" : $"{title}, {detail}";
        TooltipText = title;
        CustomMinimumSize = new Vector2(0, 64);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public override void _Draw()
    {
        float height = Size.Y;
        var ink = Chosen ? GridKit.OnAccent : GridKit.Ink;
        float left = 18;
        if (Thumbnail is { } thumbnail)
        {
            var box = new Rect2(10, 8, 48, height - 16);
            var dimensions = thumbnail.GetSize();
            var fitted = dimensions * Mathf.Min(box.Size.X / dimensions.X, box.Size.Y / dimensions.Y);
            DrawTextureRect(thumbnail, new Rect2(box.GetCenter() - fitted / 2, fitted), false);
            left = 68;
        }
        DrawString(_bold, new Vector2(left, height * 0.45f), _title, HorizontalAlignment.Left, Size.X - left - 62, 20, ink);
        DrawString(_regular, new Vector2(left, height * 0.78f), _detail, HorizontalAlignment.Left, Size.X - left - 62, 15, Chosen ? new Color(GridKit.OnAccent, 0.82f) : GridKit.InkSoft);
        if (Chosen)
        {
            var centre = new Vector2(Size.X - 34, height / 2);
            DrawCircle(centre, 13, GridKit.OnAccent);
            DrawPolyline([centre + new Vector2(-6, 0), centre + new Vector2(-1.5f, 5), centre + new Vector2(6.5f, -5)], GridKit.Accent, 3, true);
        }
    }

    public override void _Ready()
    {
        SetChosen(Chosen);
    }

    public void SetChosen(bool chosen)
    {
        Chosen = chosen;
        AccessibilityName = chosen ? $"{_title}, {_detail} ✓" : $"{_title}, {_detail}";
        foreach (string state in new[] { "normal", "hover", "pressed" })
        {
            if (GetThemeStylebox(state) is StyleBoxFlat && chosen)
                AddThemeStyleboxOverride(state, GridKit.Box(GridKit.Accent, 18, 0, null, 0, 5));
            else
                RemoveThemeStyleboxOverride(state);
        }
        QueueRedraw();
    }
}
