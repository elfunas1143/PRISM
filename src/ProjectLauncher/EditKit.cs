using Godot;

/// <summary>The look of an interface's own windows: its «Editar interfaz» panel and the windows it opens.</summary>
public enum EditSkin { Grid, Shelf, Xmb, Panel, Wii, Spiral, Console }

/// <summary>
/// The looks of the «Editar interfaz» panels of the Shelf and the XMB (instrucción del usuario, 2026-12-16), as the
/// Grid's panel has its own (<see cref="GridKit"/>). The Shelf's is a museum label: dark walnut glass with a brass
/// edge and warm amber selection, as the card that follows the selected box. The XMB's is the PS3 options band: a dark
/// translucent strip at the right edge, its own font, plain white text and the soft white band on the selected line.
/// </summary>
public static class EditKit
{
    public static readonly Color ShelfCream = new("f6eadb");
    public static readonly Color ShelfDim = new("c9b49c");
    public static readonly Color ShelfBrass = new("c39a4e");
    public static readonly Color ShelfAmber = new("f0b46a");
    public static readonly Color ShelfWalnut = new("2a1f18");

    private static SystemFont? _serif;

    /// <summary>The Shelf's headings: a book serif, as the labels of a library.</summary>
    public static Font ShelfSerif => _serif ??= new SystemFont { FontNames = ["Georgia", "Cambria", "Times New Roman", "serif"], FontWeight = 700 };

    public static StyleBoxFlat Box(Color fill, int radius, int border = 0, Color? borderColor = null, float margin = 10)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = borderColor ?? Colors.Transparent, AntiAliasing = true };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border);
        box.ContentMarginLeft = box.ContentMarginRight = margin * 1.5f;
        box.ContentMarginTop = box.ContentMarginBottom = margin;
        return box;
    }

    /// <summary>The colour of a stepper's arrows on the panel's own background.</summary>
    public static Color Arrow(EditSkin skin) => skin switch
    {
        EditSkin.Shelf => ShelfAmber,
        EditSkin.Xmb => Colors.White,
        EditSkin.Panel => PanelLime,
        _ => GridKit.Ink
    };

    /// <summary>The theme of the panel and of the windows it opens. High contrast keeps the universal theme, made for it.</summary>
    public static Theme WindowTheme(EditSkin skin, Theme baseTheme) => skin switch
    {
        EditSkin.Xmb => XmbTheme(baseTheme), EditSkin.Panel => PanelGlass(XmbTheme(baseTheme)), _ => ShelfTheme(baseTheme)
    };

    public static readonly Color PanelLime = new("a6ee4a");
    private static readonly Color PanelInk = new("d3e6cf");

    /// <summary>
    /// The windows and the side menu over the panel: the plain lines of the XMB's in black-green glass, with the panel's
    /// letter, lime edges and its yellow light on the selection.
    /// </summary>
    private static Theme PanelGlass(Theme theme)
    {
        static Color Green(Color colour) => colour.R > 0.5f ? PanelLime with { A = colour.A } : new Color(0.005f, 0.075f, 0.02f, Math.Max(colour.A, colour.A > 0.8f ? 0.96f : colour.A));
        foreach (string type in theme.GetStyleboxTypeList())
            foreach (string name in theme.GetStyleboxList(type))
                if (type != "TooltipPanel" && theme.GetStylebox(name, type) is StyleBoxFlat flat)
                {
                    var box = (StyleBoxFlat)flat.Duplicate();
                    (box.BgColor, box.BorderColor, box.ShadowColor) = (Green(box.BgColor), Green(box.BorderColor), new Color(0, 0, 0, box.ShadowColor.A));
                    if (name is "focus")
                        (box.BgColor, box.BorderColor) = (new Color("858d00") with { A = 0.62f }, new Color("dfe63a"));
                    theme.SetStylebox(name, type, box);
                }
        foreach (string type in theme.GetColorTypeList())
            foreach (string name in theme.GetColorList(type))
                if (type != "TooltipLabel" && theme.GetColor(name, type) is { R: > 0.95f, G: > 0.95f, B: > 0.95f } white)
                    theme.SetColor(name, type, PanelInk with { A = white.A });
        foreach (string type in theme.GetFontTypeList())
            foreach (string name in theme.GetFontList(type))
                theme.SetFont(name, type, PanelKit.Font);
        theme.DefaultFont = PanelKit.Font;
        return theme;
    }

    /// <summary>The yellow light of the selected option in the panel's side menu.</summary>
    private static StyleBoxFlat PanelLight()
    {
        var box = Box(new Color("858d00") with { A = 0.72f }, 2, 1, new Color("dfe63a"), 0);
        (box.ShadowColor, box.ShadowSize) = (new Color("d4dc2a") with { A = 0.2f }, 6);
        return box;
    }

    /// <summary>
    /// The side menu over the Shelf and the XMB (instrucción del usuario, 2026-12-23), as <see cref="GridKit.MenuTheme"/>
    /// is the Grid's. Shelf: a floating walnut panel bound in brass, options as book spines and an amber selection.
    /// XMB: the console's options band from top to bottom, plain lines and a white light that fades along the selected one.
    /// </summary>
    public static Theme MenuTheme(EditSkin skin, Theme baseTheme)
    {
        var theme = WindowTheme(skin, LauncherStyles.UniversalTheme(baseTheme, false));
        int size = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        theme.SetStylebox("focus", "UniversalRow", new StyleBoxEmpty());
        if (skin is EditSkin.Xmb or EditSkin.Panel)
        {
            theme.SetStylebox("panel", "UniversalSide", new StyleBoxFlat
            {
                BgColor = new Color(0.01f, 0.02f, 0.05f, 0.94f), BorderColor = new Color(1, 1, 1, 0.22f), BorderWidthLeft = 1,
                ShadowColor = new Color(0, 0, 0, 0.4f), ShadowSize = 28
            });
            theme.SetStylebox("panel", "SelectionIndicator", XmbLight());
            theme.SetStylebox("normal", "UniversalRow", XmbLine(0));
            theme.SetStylebox("disabled", "UniversalRow", XmbLine(0));
            theme.SetStylebox("hover", "UniversalRow", XmbLine(0.05f));
            theme.SetStylebox("pressed", "UniversalRow", XmbLine(0.14f));
            theme.SetStylebox("hover_pressed", "UniversalRow", XmbLine(0.14f));
            theme.SetColor("font_color", "UniversalRow", Colors.White);
            theme.SetColor("font_disabled_color", "UniversalRow", new Color(1, 1, 1, 0.62f));
            theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(1, 1, 1, 0.22f), Thickness = 1 });
            if (skin == EditSkin.Panel)
            {
                PanelGlass(theme);
                theme.SetStylebox("panel", "SelectionIndicator", PanelLight());
                theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = PanelLime with { A = 0.3f }, Thickness = 1 });
            }
            return theme;
        }
        var side = Box(new Color(0.125f, 0.08f, 0.052f, 0.98f), 14, 2, ShelfBrass, 0);
        side.ShadowColor = new Color(0, 0, 0, 0.5f);
        side.ShadowSize = 24;
        theme.SetStylebox("panel", "UniversalSide", side);
        var lamp = Box(new Color(ShelfAmber, 0.1f), 8, 2, ShelfAmber, 0);
        lamp.ShadowColor = new Color(ShelfAmber, 0.14f);
        lamp.ShadowSize = 8;
        theme.SetStylebox("panel", "SelectionIndicator", lamp);
        theme.SetStylebox("normal", "UniversalRow", ShelfSpine(0.05f, 0.45f));
        theme.SetStylebox("disabled", "UniversalRow", ShelfSpine(0.02f, 0.2f));
        theme.SetStylebox("hover", "UniversalRow", ShelfSpine(0.09f, 0.7f));
        theme.SetStylebox("pressed", "UniversalRow", ShelfSpine(0.16f, 1));
        theme.SetStylebox("hover_pressed", "UniversalRow", ShelfSpine(0.16f, 1));
        theme.SetColor("font_color", "UniversalRow", ShelfCream);
        theme.SetColor("font_disabled_color", "UniversalRow", ShelfDim);
        theme.SetColor("icon_color", "UniversalRow", ShelfAmber);
        theme.SetFont("title_font", "UniversalRow", ShelfSerif);
        theme.SetFontSize("font_size", "UniversalRow", (int)Math.Round(size * 1.08));
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(ShelfBrass, 0.55f), Thickness = 1 });
        return theme;
    }

    /// <summary>An option of the Shelf's menu: a dark card with a thicker brass edge on its left, as the spine of a book.</summary>
    public static StyleBoxFlat ShelfSpine(float fill, float edge, int spine = 4)
    {
        var box = Box(new Color(1, 0.9f, 0.75f, fill), 7, 1, new Color(ShelfBrass, edge), 0);
        box.BorderWidthLeft = spine;
        return box;
    }

    /// <summary>A line of the XMB's menu: nothing but the hairline under it.</summary>
    public static StyleBoxFlat XmbLine(float fill, bool rule = true) => new()
    {
        BgColor = new Color(1, 1, 1, fill), BorderColor = new Color(1, 1, 1, 0.12f), BorderWidthBottom = rule ? 1 : 0
    };

    /// <summary>The selected line of the XMB: a bright edge on the left and a white light that fades to the right.</summary>
    public static StyleBox XmbLight(float margin = 0) => new StyleBoxTexture
    {
        Texture = new GradientTexture2D
        {
            Width = 512, Height = 4, FillFrom = Vector2.Zero, FillTo = Vector2.Right,
            Gradient = new Gradient
            {
                Offsets = [0, 0.007f, 0.012f, 0.5f, 1],
                Colors = [new Color(1, 1, 1, 0.95f), new Color(1, 1, 1, 0.95f), new Color(1, 1, 1, 0.36f), new Color(1, 1, 1, 0.17f), new Color(1, 1, 1, 0.02f)]
            }
        },
        ContentMarginLeft = margin * 1.5f, ContentMarginRight = margin * 1.5f, ContentMarginTop = margin, ContentMarginBottom = margin
    };

    /// <summary>
    /// The heading of a group in the menu: in the Shelf the brass plate of its shelves, with its two rivets; in the XMB
    /// a quiet word; both with a rule to the right edge.
    /// </summary>
    public static Control MenuHeading(EditSkin skin, Label label, int height, Func<float, int> px)
    {
        var line = new HBoxContainer { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", px(10));
        Control words = label;
        if (skin == EditSkin.Shelf)
        {
            label.AddThemeFontOverride("font", ShelfSerif);
            label.AddThemeColorOverride("font_color", ShelfWalnut);
            var plate = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            plate.AddThemeStyleboxOverride("panel", Box(ShelfBrass, 3, 1, ShelfAmber, px(2)));
            var inside = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            inside.AddThemeConstantOverride("separation", px(8));
            Control Rivet()
            {
                var rivet = new Panel { CustomMinimumSize = new Vector2(px(4), px(4)), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
                rivet.AddThemeStyleboxOverride("panel", Box(ShelfWalnut, px(2), 0, null, 0));
                return rivet;
            }
            inside.AddChild(Rivet());
            inside.AddChild(label);
            inside.AddChild(Rivet());
            plate.AddChild(inside);
            words = plate;
        }
        else
        {
            label.AddThemeFontOverride("font", skin == EditSkin.Panel ? PanelKit.Font : XmbKit.Medium);
            label.AddThemeColorOverride("font_color", skin == EditSkin.Panel ? PanelLime : new Color(1, 1, 1, 0.75f));
        }
        words.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        line.AddChild(words);
        // The rule meets the middle of the words, which sit at the foot of the heading.
        var rule = new ColorRect
        {
            Color = skin == EditSkin.Shelf ? new Color(ShelfBrass, 0.45f) : new Color(1, 1, 1, 0.22f), CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var lift = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore };
        lift.AddThemeConstantOverride("margin_bottom", px(skin == EditSkin.Shelf ? 8 : 9));
        lift.AddChild(rule);
        line.AddChild(lift);
        return line;
    }

    private static Theme ShelfTheme(Theme baseTheme)
    {
        var theme = (Theme)baseTheme.Duplicate();
        int size = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        int unit = Math.Max(4, size / 4);
        Labels(theme, size, ShelfCream, ShelfDim, new Color("ffe2b8"), ShelfSerif, null);
        theme.SetStylebox("panel", "PopupPanel", new StyleBoxEmpty());
        LauncherStyles.ReadableTooltips(theme);
        var panel = Box(new Color(0.07f, 0.052f, 0.038f, 0.94f), 12, 1, new Color(ShelfBrass, 0.55f), 0);
        panel.BorderWidthLeft = 4;
        panel.BorderColor = ShelfBrass;
        panel.ShadowColor = new Color(0, 0, 0, 0.45f);
        panel.ShadowSize = 18;
        theme.SetStylebox("panel", "UniversalPanel", panel);
        var focus = Box(new Color(ShelfAmber, 0.12f), 8, 2, ShelfAmber, unit + 2);
        focus.ShadowColor = new Color(ShelfAmber, 0.35f);
        focus.ShadowSize = 8;
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "CheckButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, Box(new Color(0.17f, 0.12f, 0.085f, 0.92f), 8, 1, new Color(ShelfBrass, 0.4f), unit + 2));
            theme.SetStylebox("hover", type, Box(new Color(0.22f, 0.16f, 0.11f, 0.95f), 8, 1, new Color(ShelfBrass, 0.7f), unit + 2));
            theme.SetStylebox("pressed", type, Box(new Color(0.3f, 0.21f, 0.12f, 0.95f), 8, 1, ShelfAmber, unit + 2));
            theme.SetStylebox("hover_pressed", type, Box(new Color(0.34f, 0.24f, 0.13f, 0.95f), 8, 1, ShelfAmber, unit + 2));
            theme.SetStylebox("disabled", type, Box(new Color(0.12f, 0.09f, 0.07f, 0.5f), 8, 1, new Color(ShelfBrass, 0.2f), unit + 2));
            theme.SetStylebox("focus", type, focus);
            foreach (string colour in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                theme.SetColor(colour, type, ShelfCream);
            theme.SetColor("font_disabled_color", type, new Color(ShelfDim, 0.45f));
        }
        Fields(theme, unit, Box(new Color(0.11f, 0.08f, 0.06f, 0.95f), 8, 1, new Color(ShelfBrass, 0.4f), unit + 2), focus, ShelfCream, ShelfDim, ShelfAmber);
        return theme;
    }

    private static Theme XmbTheme(Theme baseTheme)
    {
        var theme = (Theme)baseTheme.Duplicate();
        int size = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        int unit = Math.Max(4, size / 4);
        theme.DefaultFont = XmbKit.Regular;
        var dim = new Color(1, 1, 1, 0.62f);
        Labels(theme, size, Colors.White, dim, Colors.White, XmbKit.Medium, XmbKit.Regular);
        theme.SetStylebox("panel", "PopupPanel", new StyleBoxEmpty());
        LauncherStyles.ReadableTooltips(theme);
        // The band of the PS3 options menu: no corners, a hairline on its left edge and a long soft shadow.
        var panel = new StyleBoxFlat
        {
            BgColor = new Color(0.01f, 0.02f, 0.05f, 0.9f), BorderColor = new Color(1, 1, 1, 0.18f), BorderWidthLeft = 1,
            ShadowColor = new Color(0, 0, 0, 0.4f), ShadowSize = 28,
            // The band reaches the bottom edge, where the screen's control hints are: its buttons stand above them.
            ContentMarginBottom = size * 4
        };
        theme.SetStylebox("panel", "UniversalPanel", panel);
        // The selected line: a white band that fades out, with a brighter edge on its left, as on the console.
        var lit = new StyleBoxFlat
        {
            BgColor = new Color(1, 1, 1, 0.16f), BorderColor = new Color(1, 1, 1, 0.6f), BorderWidthLeft = 3,
            ShadowColor = new Color(1, 1, 1, 0.12f), ShadowSize = 10,
            ContentMarginLeft = unit * 3, ContentMarginRight = unit * 3, ContentMarginTop = unit + 2, ContentMarginBottom = unit + 2
        };
        StyleBoxFlat Plain(float alpha) => new()
        {
            BgColor = new Color(1, 1, 1, alpha), BorderColor = new Color(1, 1, 1, 0.22f), BorderWidthBottom = 1,
            ContentMarginLeft = unit * 3, ContentMarginRight = unit * 3, ContentMarginTop = unit + 2, ContentMarginBottom = unit + 2
        };
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "CheckButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, Plain(0.04f));
            theme.SetStylebox("hover", type, Plain(0.1f));
            theme.SetStylebox("pressed", type, Plain(0.14f));
            theme.SetStylebox("hover_pressed", type, Plain(0.18f));
            theme.SetStylebox("disabled", type, Plain(0));
            theme.SetStylebox("focus", type, lit);
            foreach (string colour in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                theme.SetColor(colour, type, Colors.White);
            theme.SetColor("font_disabled_color", type, new Color(1, 1, 1, 0.35f));
            theme.SetFont("font", type, XmbKit.Regular);
        }
        Fields(theme, unit, Plain(0.06f), lit, Colors.White, dim, Colors.White);
        return theme;
    }

    private static void Labels(Theme theme, int size, Color text, Color dim, Color heading, Font headingFont, Font? captionFont)
    {
        foreach (string variation in new[] { "UniversalHeader", "UniversalCaption", "GridSection" })
            theme.SetTypeVariation(variation, "Label");
        theme.SetTypeVariation("UniversalPanel", "Panel");
        theme.SetFontSize("font_size", "UniversalHeader", (int)Math.Round(size * 1.5));
        theme.SetFont("font", "UniversalHeader", headingFont);
        theme.SetFont("font", "GridSection", headingFont);
        if (captionFont is not null)
            theme.SetFont("font", "UniversalCaption", captionFont);
        theme.SetFontSize("font_size", "GridSection", (int)Math.Round(size * 1.08));
        theme.SetFontSize("font_size", "UniversalCaption", Math.Max(12, (int)Math.Round(size * 0.88)));
        theme.SetColor("font_color", "UniversalHeader", heading);
        theme.SetColor("font_color", "GridSection", heading);
        theme.SetColor("font_color", "UniversalCaption", dim);
        theme.SetColor("font_color", "Label", text);
    }

    private static void Fields(Theme theme, int unit, StyleBox field, StyleBox focus, Color text, Color dim, Color accent)
    {
        theme.SetStylebox("normal", "LineEdit", field);
        theme.SetStylebox("focus", "LineEdit", focus);
        theme.SetColor("font_color", "LineEdit", text);
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(dim, 0.7f));
        theme.SetColor("caret_color", "LineEdit", accent);
        theme.SetStylebox("panel", "PopupMenu", field);
        theme.SetColor("font_color", "PopupMenu", text);
        theme.SetColor("font_hover_color", "PopupMenu", text);
        theme.SetStylebox("panel", "ItemList", field);
        theme.SetStylebox("focus", "ItemList", focus);
        theme.SetColor("font_color", "ItemList", text);
        theme.SetColor("font_selected_color", "ItemList", text);
        theme.SetColor("font_hovered_color", "ItemList", text);
        theme.SetStylebox("panel", "PanelContainer", new StyleBoxEmpty());
        theme.SetColor("font_color", "RichTextLabel", text);
        theme.SetColor("default_color", "RichTextLabel", text);
        _ = unit;
    }

    /// <summary>The box that groups the controls of one option.</summary>
    public static PanelContainer CardBox(EditSkin skin, string name)
    {
        var card = new PanelContainer { Name = name, MouseFilter = Control.MouseFilterEnum.Pass };
        StyleBox style = skin is EditSkin.Xmb or EditSkin.Panel
            // A group of lines, as the PS3 settings: only a hairline under it.
            ? new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color(1, 1, 1, 0.14f), BorderWidthBottom = 1, ContentMarginBottom = 12, ContentMarginTop = 4 }
            : Box(new Color(1, 0.93f, 0.82f, 0.045f), 10, 1, new Color(ShelfBrass, 0.28f), 12);
        card.AddThemeStyleboxOverride("panel", style);
        return card;
    }

    /// <summary>A category tab: the chosen one stands out in the interface's own way.</summary>
    public static void PaintTab(Button tab, EditSkin skin, bool on)
    {
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
        {
            StyleBox box;
            if (skin is EditSkin.Xmb or EditSkin.Panel)
                box = new StyleBoxFlat
                {
                    BgColor = Colors.Transparent, BorderColor = on ? Colors.White : new Color(1, 1, 1, state.Contains("hover") ? 0.3f : 0),
                    BorderWidthBottom = on ? 2 : 1, ShadowColor = on ? new Color(1, 1, 1, 0.18f) : Colors.Transparent, ShadowSize = on ? 6 : 0,
                    ContentMarginLeft = 3, ContentMarginRight = 3, ContentMarginTop = 4, ContentMarginBottom = 6
                };
            else
            {
                var flat = Box(on ? ShelfAmber : new Color(0.2f, 0.14f, 0.1f, state.Contains("hover") ? 0.95f : 0.75f), 6, 1,
                    on ? ShelfAmber : new Color(ShelfBrass, 0.4f), 3);
                if (on)
                {
                    flat.ShadowColor = new Color(ShelfAmber, 0.35f);
                    flat.ShadowSize = 6;
                }
                box = flat;
            }
            tab.AddThemeStyleboxOverride(state, box);
        }
        var ink = skin is EditSkin.Xmb or EditSkin.Panel ? new Color(1, 1, 1, on ? 1 : 0.5f) : on ? ShelfWalnut : ShelfCream;
        foreach (string colour in new[] { "font_color", "font_pressed_color", "font_hover_pressed_color", "font_hover_color", "font_focus_color" })
            tab.AddThemeColorOverride(colour, ink);
        tab.AddThemeFontOverride("font", skin is EditSkin.Xmb or EditSkin.Panel ? (skin == EditSkin.Panel ? PanelKit.Font : on ? XmbKit.Medium : XmbKit.Regular) : ShelfSerif);
        // A little smaller than the text, so every category's whole name fits in the row (once: the size read is the theme's).
        if (!tab.HasThemeFontSizeOverride("font_size"))
            tab.AddThemeFontSizeOverride("font_size", Math.Max(12, tab.GetThemeFontSize("font_size") * 7 / 8));
    }

    /// <summary>The badge of a shoulder button beside the tabs (LB, RB, Q, E).</summary>
    public static Label Badge(EditSkin skin, string name)
    {
        var badge = new Label { Name = name, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var box = skin is EditSkin.Xmb or EditSkin.Panel
            ? Box(new Color(1, 1, 1, 0.14f), 4, 1, new Color(1, 1, 1, 0.5f), 4)
            : Box(ShelfBrass, 6, 0, null, 4);
        badge.AddThemeStyleboxOverride("normal", box);
        badge.AddThemeColorOverride("font_color", skin is EditSkin.Xmb or EditSkin.Panel ? Colors.White : ShelfWalnut);
        badge.AddThemeFontOverride("font", skin is EditSkin.Xmb or EditSkin.Panel ? XmbKit.Medium : ShelfSerif);
        return badge;
    }
}
