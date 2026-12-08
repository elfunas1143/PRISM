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

    /// <summary>Universal menus and windows, inspired by the PlayStation 5, the same over every interface (final design: R2).</summary>
    Universal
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
        [StyleScope.Universal] = new(StyleScope.Universal, new Color("#0d1117"), new Color("#ffffff"), new Color("#b4bcc8"), new Color("#ffffff"),
            new Color("#2f6fed"), new Color(0.08f, 0.09f, 0.12f, 0.96f), 18, new Color(0, 0, 0, 0.35f), new Color("#ffffff"), 18, false)
    };

    /// <summary>High contrast replaces every identity with the same black, white and yellow, so it reads everywhere.</summary>
    private static LauncherStyle HighContrast(StyleScope scope) => new(scope, Colors.Black, Colors.White, Colors.White, Colors.Yellow,
        Colors.Yellow, Colors.Black, 0, Colors.Black, Colors.Yellow, 18, false);

    public static LauncherStyle For(StyleScope scope, bool highContrast = false) => highContrast ? HighContrast(scope) : Defaults[scope];

    public static StyleScope ScopeOf(ProjectLauncher.Core.LauncherInterface type) => type switch
    {
        ProjectLauncher.Core.LauncherInterface.Shelf => StyleScope.Shelf,
        ProjectLauncher.Core.LauncherInterface.Xmb => StyleScope.Xmb,
        _ => StyleScope.Grid
    };

    /// <summary>
    /// The theme of universal windows: the base theme of the profile (text size, high contrast) with the universal
    /// panels and buttons on top. With high contrast the base theme is kept as it is.
    /// </summary>
    public static Theme UniversalTheme(Theme baseTheme, bool highContrast)
    {
        var theme = (Theme)baseTheme.Duplicate();
        if (highContrast)
            return theme;
        var style = For(StyleScope.Universal);
        StyleBoxFlat Box(Color color, int border = 0, Color? borderColor = null, int radius = -1, int margin = 10)
        {
            var box = new StyleBoxFlat { BgColor = color, BorderColor = borderColor ?? Colors.Transparent };
            box.SetCornerRadiusAll(radius < 0 ? style.CornerRadius : radius);
            box.SetBorderWidthAll(border);
            box.ContentMarginLeft = box.ContentMarginRight = margin + 4;
            box.ContentMarginTop = box.ContentMarginBottom = margin - 4;
            return box;
        }
        theme.SetStylebox("panel", "PopupPanel", Box(style.Panel, 1, new Color(1, 1, 1, 0.08f), margin: 0));
        theme.SetStylebox("panel", "PopupMenu", Box(style.Panel, 1, new Color(1, 1, 1, 0.08f), radius: 10, margin: 6));
        foreach (string type in new[] { "Button", "OptionButton" })
        {
            theme.SetStylebox("normal", type, Box(new Color(1, 1, 1, 0.06f), radius: 12));
            theme.SetStylebox("hover", type, Box(new Color(1, 1, 1, 0.14f), radius: 12));
            theme.SetStylebox("pressed", type, Box(style.Selection.Darkened(0.2f), radius: 12));
            theme.SetStylebox("disabled", type, Box(new Color(1, 1, 1, 0.03f), radius: 12));
            theme.SetStylebox("focus", type, Box(Colors.Transparent, 2, Colors.White, radius: 12));
            theme.SetColor("font_color", type, style.Text);
            theme.SetColor("font_focus_color", type, style.Text);
            theme.SetColor("font_hover_color", type, style.Text);
            theme.SetColor("font_disabled_color", type, style.TextDim with { A = 0.6f });
        }
        theme.SetColor("font_color", "Label", style.Text);
        theme.SetStylebox("normal", "LineEdit", Box(new Color(1, 1, 1, 0.08f), radius: 10));
        theme.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, 2, Colors.White, radius: 10));
        return theme;
    }
}
