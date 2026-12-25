using Godot;

/// <summary>The independent visual identities of the launcher (R1).</summary>
public enum StyleScope
{
    /// <summary>The Grid, inspired by iiSU and Cocoon (final design: R3).</summary>
    Grid,

    /// <summary>The 3D Shelf, stylised realism in a retro room (final design: R5).</summary>
    Shelf,

    /// <summary>The XMB, as close as possible to the PlayStation 3 (final design: R6).</summary>
    Xmb,
    /// <summary>The panel in the manner of the first Xbox: black-green glass and lime light.</summary>
    Panel,
    /// <summary>The menu of the Wii: white plastic, grey words and light blue.</summary>
    Wii,
    /// <summary>«Espiral», in the manner of the Dreamcast: a light sky, white strips and blue ink.</summary>
    Spiral,
    /// <summary>The interfaces after a console that share one frame; each brings the colour of its hints (ConsoleDeck).</summary>
    Console,

    /// <summary>Universal menus and windows, inspired by the PlayStation 5, the same over every interface (final design: R2).</summary>
    Universal,

    /// <summary>The music library, inspired by Apple Music with an identity of its own (R8).</summary>
    Music
}

/// <summary>
/// The visual properties of one identity. Each interface reads only its own style, so changing one never changes the
/// others; universal windows use <see cref="StyleScope.Universal"/> whatever interface is under them. The values are
/// provisional until each interface's phase: R1 only separates them.
/// </summary>
public sealed record LauncherStyle(
    StyleScope Scope,
    Color Background,
    Color Text,
    Color TextDim,
    Color Accent,
    Color Selection,
    Color Panel,
    int CornerRadius,
    Color HintBackground,
    Color HintKey,
    int HintSpacing,
    bool HintShadow)
{
    /// <summary>The font size of the control hints, relative to the text size of the profile.</summary>
    public int HintFontSize(int baseSize) => Math.Max(12, baseSize - 2);
}

public static class LauncherStyles
{
    private static readonly Dictionary<StyleScope, LauncherStyle> Defaults = new()
    {
        [StyleScope.Grid] = new(StyleScope.Grid, new Color("#15171c"), new Color("#f2f4f8"), new Color("#a9b0bd"), new Color("#5ad1ff"),
            new Color("#5ad1ff"), new Color("#23262e"), 14, new Color(0, 0, 0, 0.38f), new Color("#ffffff"), 18, false),
        [StyleScope.Shelf] = new(StyleScope.Shelf, new Color("#1b1410"), new Color("#f6eadb"), new Color("#c9b49c"), new Color("#f0b46a"),
            new Color("#f0b46a"), new Color("#2a1f18"), 10, new Color(0.08f, 0.05f, 0.03f, 0.55f), new Color("#ffe2b8"), 18, true),
        [StyleScope.Xmb] = new(StyleScope.Xmb, new Color("#0b1a3a"), new Color("#ffffff"), new Color("#c8d4ee"), new Color("#ffffff"),
            new Color("#87cefa"), new Color("#10224a"), 4, new Color(0, 0, 0, 0), new Color("#ffffff"), 22, true),
        [StyleScope.Panel] = new(StyleScope.Panel, new Color("#010f02"), new Color("#d3e6cf"), new Color("#8fc83a"), new Color("#a6ee4a"),
            new Color("#c6ce1e"), new Color("#04200a"), 2, new Color(0, 0, 0, 0), new Color("#a6f05a"), 20, true),
        [StyleScope.Wii] = new(StyleScope.Wii, new Color("#ececee"), new Color("#4a4d52"), new Color("#5c6067"), new Color("#1b7fa3"),
            new Color("#34beed"), new Color("#ffffff"), 22, new Color(0, 0, 0, 0), new Color("#5c6067"), 20, false),
        [StyleScope.Spiral] = new(StyleScope.Spiral, new Color("#a9c0ec"), new Color("#34406a"), new Color("#4a5788"), new Color("#c05a08"),
            new Color("#f08a1c"), new Color("#ffffff"), 26, new Color(0, 0, 0, 0), new Color("#34406a"), 20, false),
        [StyleScope.Console] = new(StyleScope.Console, new Color("#05060f"), Colors.White, new Color("#c6cbe0"), new Color("#9fd0ff"),
            new Color("#9fd0ff"), new Color("#141a33"), 14, new Color(0, 0, 0, 0), Colors.White, 20, false),
        [StyleScope.Universal] = new(StyleScope.Universal, new Color("#0d1117"), new Color("#ffffff"), new Color("#b4bcc8"), new Color("#ffffff"),
            new Color("#2f6fed"), new Color(0.08f, 0.09f, 0.12f, 0.96f), 18, new Color(0, 0, 0, 0.35f), new Color("#ffffff"), 18, false),
        // R8: near-black with warm greys and a coral accent, soft corners; not the Grid's blue.
        [StyleScope.Music] = new(StyleScope.Music, new Color("#121214"), new Color("#f5f5f7"), new Color("#98989f"), new Color("#ff5a6e"),
            new Color("#ff5a6e"), new Color("#1d1d20"), 12, new Color(0, 0, 0, 0.4f), new Color("#ffffff"), 18, false)
    };

    /// <summary>High contrast replaces every identity with the same black, white and yellow, so it reads everywhere.</summary>
    private static LauncherStyle HighContrast(StyleScope scope) => new(scope, Colors.Black, Colors.White, Colors.White, Colors.Yellow,
        Colors.Yellow, Colors.Black, 0, Colors.Black, Colors.Yellow, 18, false);

    public static LauncherStyle For(StyleScope scope, bool highContrast = false) => highContrast ? HighContrast(scope) : Defaults[scope];

    public static StyleScope ScopeOf(ProjectLauncher.Core.LauncherInterface type) => type switch
    {
        ProjectLauncher.Core.LauncherInterface.Shelf => StyleScope.Shelf,
        ProjectLauncher.Core.LauncherInterface.Xmb => StyleScope.Xmb,
        ProjectLauncher.Core.LauncherInterface.Panel => StyleScope.Panel,
        ProjectLauncher.Core.LauncherInterface.Wii => StyleScope.Wii,
        ProjectLauncher.Core.LauncherInterface.Spiral => StyleScope.Spiral,
        _ when ProjectLauncher.Core.LauncherInterfaces.IsConsole(type) => StyleScope.Console,
        _ => StyleScope.Grid
    };

    /// <summary>
    /// The engine's tooltip takes the popup's panel, which the windows leave empty: without a panel of its own, its text
    /// floated over whatever was under it (instrucción del usuario, 2026-12-18).
    /// </summary>
    public static void ReadableTooltips(Theme theme, bool highContrast = false)
    {
        var box = new StyleBoxFlat
        {
            BgColor = highContrast ? Colors.Black : new Color(0.07f, 0.08f, 0.12f, 0.97f),
            BorderColor = highContrast ? Colors.Yellow : new Color(1, 1, 1, 0.16f),
            BorderWidthLeft = highContrast ? 2 : 1, BorderWidthTop = highContrast ? 2 : 1, BorderWidthRight = highContrast ? 2 : 1, BorderWidthBottom = highContrast ? 2 : 1,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        };
        theme.SetStylebox("panel", "TooltipPanel", box);
        theme.SetColor("font_color", "TooltipLabel", Colors.White);
    }

    /// <summary>
    /// The theme of universal menus and windows (R2): the identity inspired by the PlayStation 5, the same over every
    /// interface. Dark, slightly blue panels with moderate transparency over a blurred background, rounded corners, white
    /// text with grey descriptions, pill buttons and rows whose selection is a soft highlight (drawn by
    /// <see cref="SelectionIndicator"/>, type <c>SelectionIndicator</c>). Sizes follow the base theme, so the text size
    /// of the profile and the window scale apply. With high contrast the base theme is kept, with the same structure.
    /// </summary>
    public static Theme UniversalTheme(Theme baseTheme, bool highContrast)
    {
        var theme = (Theme)baseTheme.Duplicate();
        int font = baseTheme.DefaultFontSize > 0 ? baseTheme.DefaultFontSize : 16;
        int unit = Math.Max(4, font / 4);
        theme.SetTypeVariation("UniversalRow", "Button");
        theme.SetTypeVariation("UniversalHeader", "Label");
        theme.SetTypeVariation("UniversalCaption", "Label");
        theme.SetTypeVariation("UniversalPanel", "Panel");
        theme.SetTypeVariation("UniversalSide", "Panel");
        theme.SetTypeVariation("SelectionIndicator", "Panel");
        // Slightly larger than the interfaces' text, for a television at a distance; it grows with the text size of
        // the accessibility settings, which scales the base font.
        theme.SetFontSize("font_size", "UniversalHeader", (int)Math.Round(font * 1.55));
        theme.SetFontSize("font_size", "UniversalCaption", Math.Max(12, (int)Math.Round(font * 0.9)));
        theme.SetFontSize("font_size", "UniversalRow", (int)Math.Round(font * 1.15));
        if (highContrast)
        {
            theme.SetStylebox("panel", "PopupPanel", new StyleBoxEmpty());
            ReadableTooltips(theme, highContrast);
            theme.SetStylebox("panel", "UniversalPanel", Flat(Colors.Black, 2, Colors.Yellow, 0, 0));
            theme.SetStylebox("panel", "UniversalSide", Flat(Colors.Black, 2, Colors.Yellow, 0, 0));
            theme.SetStylebox("panel", "SelectionIndicator", Flat(new Color(1, 1, 0, 0.18f), 3, Colors.Yellow, 0, 0));
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                theme.SetStylebox(state, "UniversalRow", new StyleBoxEmpty());
            theme.SetColor("font_color", "UniversalRow", Colors.White);
            theme.SetColor("font_disabled_color", "UniversalRow", new Color(0.85f, 0.85f, 0.85f));
            theme.SetColor("font_color", "UniversalCaption", Colors.White);
            return theme;
        }
        var style = For(StyleScope.Universal);
        var white = (float alpha) => new Color(1, 1, 1, alpha);
        // Windows draw their own rounded panel inside a transparent popup, so the panel fades with the content.
        theme.SetStylebox("panel", "PopupPanel", new StyleBoxEmpty());
        ReadableTooltips(theme, highContrast);
        // No drop shadow: the popup clips it to its rectangle, which left dark squares around the rounded corners.
        // A faint border separates the panel instead, and the dimmed window underneath (R2) sets the active one apart.
        var panel = Flat(style.Panel, 1, white(0.12f), 20, 0);
        theme.SetStylebox("panel", "UniversalPanel", panel);
        var side = Flat(new Color(0.045f, 0.055f, 0.08f, 0.9f), 0, white(0.08f), 0, 0);
        side.BorderWidthLeft = 1;
        theme.SetStylebox("panel", "UniversalSide", side);
        theme.SetStylebox("panel", "SelectionIndicator", Flat(white(0.12f), 2, white(0.88f), 14, 0));
        theme.SetStylebox("panel", "PopupMenu", Flat(new Color(0.09f, 0.1f, 0.14f, 0.98f), 1, white(0.1f), 12, unit + 2));
        theme.SetStylebox("hover", "PopupMenu", Flat(white(0.14f), 0, null, 8, unit));

        // Rows: no box of their own; hover is a faint wash, the focus highlight glides between them.
        theme.SetStylebox("normal", "UniversalRow", new StyleBoxEmpty());
        theme.SetStylebox("hover", "UniversalRow", Flat(white(0.05f), 0, null, 14, 0));
        theme.SetStylebox("pressed", "UniversalRow", Flat(white(0.16f), 0, null, 14, 0));
        theme.SetStylebox("hover_pressed", "UniversalRow", Flat(white(0.16f), 0, null, 14, 0));
        theme.SetStylebox("disabled", "UniversalRow", new StyleBoxEmpty());
        theme.SetStylebox("focus", "UniversalRow", new StyleBoxEmpty());
        theme.SetColor("font_color", "UniversalRow", style.Text);
        theme.SetColor("font_disabled_color", "UniversalRow", style.TextDim);
        theme.SetColor("font_color", "UniversalCaption", style.TextDim);
        theme.SetColor("font_color", "UniversalHeader", style.Text);

        // Buttons are pills; the focused one has a white outline, the pressed one the accent.
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "CheckButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, Flat(white(0.08f), 0, null, 22, unit + 2));
            theme.SetStylebox("hover", type, Flat(white(0.14f), 0, null, 22, unit + 2));
            theme.SetStylebox("pressed", type, Flat(style.Selection.Darkened(0.15f), 0, null, 22, unit + 2));
            theme.SetStylebox("hover_pressed", type, Flat(style.Selection, 0, null, 22, unit + 2));
            theme.SetStylebox("disabled", type, Flat(white(0.03f), 0, null, 22, unit + 2));
            theme.SetStylebox("focus", type, Flat(Colors.Transparent, 2, white(0.92f), 22, unit + 2));
            theme.SetColor("font_color", type, style.Text);
            theme.SetColor("font_focus_color", type, style.Text);
            theme.SetColor("font_hover_color", type, style.Text);
            theme.SetColor("font_pressed_color", type, style.Text);
            theme.SetColor("font_hover_pressed_color", type, style.Text);
            theme.SetColor("font_disabled_color", type, style.TextDim with { A = 0.6f });
        }
        theme.SetColor("font_color", "Label", style.Text);
        theme.SetStylebox("normal", "LineEdit", Flat(white(0.08f), 1, white(0.12f), 12, unit + 2));
        theme.SetStylebox("focus", "LineEdit", Flat(Colors.Transparent, 2, white(0.92f), 12, unit + 2));
        theme.SetStylebox("read_only", "LineEdit", Flat(white(0.04f), 0, null, 12, unit + 2));
        theme.SetStylebox("normal", "TextEdit", Flat(white(0.08f), 1, white(0.12f), 12, unit + 2));
        theme.SetStylebox("focus", "TextEdit", Flat(Colors.Transparent, 2, white(0.92f), 12, unit + 2));
        theme.SetStylebox("panel", "ItemList", Flat(white(0.04f), 1, white(0.08f), 12, unit));
        theme.SetStylebox("focus", "ItemList", Flat(Colors.Transparent, 2, white(0.6f), 12, unit));
        theme.SetStylebox("selected", "ItemList", Flat(white(0.14f), 0, null, 8, unit));
        theme.SetStylebox("selected_focus", "ItemList", Flat(white(0.22f), 1, white(0.85f), 8, unit));
        theme.SetStylebox("cursor", "ItemList", Flat(Colors.Transparent, 1, white(0.5f), 8, unit));
        theme.SetStylebox("cursor_unfocused", "ItemList", new StyleBoxEmpty());
        theme.SetStylebox("hovered", "ItemList", Flat(white(0.06f), 0, null, 8, unit));
        // Slim scroll bars, like a console menu.
        foreach (string bar in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", bar, Flat(white(0.04f), 0, null, 6, 0, 4));
            theme.SetStylebox("grabber", bar, Flat(white(0.32f), 0, null, 6, 0, 4));
            theme.SetStylebox("grabber_highlight", bar, Flat(white(0.5f), 0, null, 6, 0, 4));
            theme.SetStylebox("grabber_pressed", bar, Flat(white(0.65f), 0, null, 6, 0, 4));
        }
        theme.SetStylebox("separator", "HSeparator", Flat(white(0.1f), 0, null, 0, 0, 1));
        return theme;
    }

    private static StyleBoxFlat Flat(Color color, int border, Color? borderColor, int radius, int margin, int thickness = 0)
    {
        var box = new StyleBoxFlat { BgColor = color, BorderColor = borderColor ?? Colors.Transparent };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border);
        box.ContentMarginLeft = box.ContentMarginRight = margin * 2;
        box.ContentMarginTop = box.ContentMarginBottom = margin;
        if (thickness > 0)
            box.ContentMarginLeft = box.ContentMarginRight = box.ContentMarginTop = box.ContentMarginBottom = thickness;
        box.AntiAliasing = true;
        return box;
    }
}
