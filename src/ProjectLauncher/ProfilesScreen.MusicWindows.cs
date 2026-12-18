using Godot;

/// <summary>
/// The windows of the music section (instrucción del usuario, 2026-12-18): the same look as the music library, a
/// darker panel with the music badge beside the title, pill buttons and fields with a soft border, the main button in
/// the library's accent and the white outline of the focus. They stay universal windows (order, focus, Back, fades);
/// only their theme changes. High contrast keeps its own look.
/// </summary>
public partial class ProfilesScreen
{
    private (PopupPanel Dialog, VBoxContainer Body, Button Apply, Button Cancel) CreateMusicDialog(
        string name, string title, Control? opener, Window? over = null)
    {
        var window = CreateMusicWindow(name, title, opener, over);
        return (window.Dialog, window.Body, window.Apply, window.Cancel);
    }

    private UniversalWindow CreateMusicWindow(string name, string title, Control? opener, Window? over = null)
    {
        var window = CreateUniversalWindow(name, title, opener, over);
        var style = LauncherStyles.For(StyleScope.Music);
        StyleSectionWindow(window, style, style.Accent, "music", "MusicWindowBadge", new Color(0.06f, 0.03f, 0.04f), Colors.White);
        return window;
    }

    /// <summary>
    /// The look of a section's windows (Music, the game library): a darker panel, pill buttons, fields with a soft
    /// border, the section's badge beside the title and the main action in its accent. High contrast keeps its own look.
    /// </summary>
    private void StyleSectionWindow(UniversalWindow window, LauncherStyle style, Color accent, string icon, string badgeName, Color ink, Color applyText)
    {
        if (_display.HighContrast || window.Dialog.Theme is not { } theme)
            return;
        int font = theme.DefaultFontSize > 0 ? theme.DefaultFontSize : 16;
        int unit = Math.Max(4, font / 4);
        StyleSectionTheme(theme, style, new Color(0.075f, 0.075f, 0.085f, 0.98f));

        // The badge of the section beside the title.
        int side = (int)Math.Round(font * 2.4);
        var badge = new PanelContainer { Name = badgeName, CustomMinimumSize = new Vector2(side, side), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        badge.AddThemeStyleboxOverride("panel", MusicBox(accent, side * 3 / 10));
        badge.AddChild(new TextureRect { Texture = UniversalIcons.Get(icon, side / 2), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = ink });
        window.Header.AddChild(badge);
        window.Header.MoveChild(badge, 0);

        // The main action in the accent, as Play in the library.
        var apply = window.Apply;
        apply.AddThemeStyleboxOverride("normal", MusicBox(accent, 999, accent, 1, unit + 2, font));
        apply.AddThemeStyleboxOverride("hover", MusicBox(accent.Lightened(0.1f), 999, accent.Lightened(0.1f), 1, unit + 2, font));
        apply.AddThemeStyleboxOverride("pressed", MusicBox(accent.Darkened(0.1f), 999, accent.Darkened(0.1f), 1, unit + 2, font));
        apply.AddThemeStyleboxOverride("hover_pressed", MusicBox(accent.Darkened(0.1f), 999, accent.Darkened(0.1f), 1, unit + 2, font));
        apply.AddThemeStyleboxOverride("disabled", MusicBox(new Color(accent, 0.3f), 999, null, 0, unit + 2, font));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color",
                     "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color" })
            apply.AddThemeColorOverride(state, applyText);
    }

    /// <summary>The pills, fields and lists of a section's theme (its windows and pages).</summary>
    private static void StyleSectionTheme(Theme theme, LauncherStyle style, Color panel)
    {
        int font = theme.DefaultFontSize > 0 ? theme.DefaultFontSize : 16;
        int unit = Math.Max(4, font / 4);
        Color White(float alpha) => new(1, 1, 1, alpha);
        var ink = new Color(0.05f, 0.06f, 0.08f);
        theme.SetStylebox("panel", "UniversalPanel", MusicBox(panel, 22, White(0.1f), 1));
        foreach (string type in new[] { "Button", "OptionButton", "CheckBox", "CheckButton", "MenuButton" })
        {
            theme.SetStylebox("normal", type, MusicBox(White(0.07f), 999, White(0.1f), 1, unit + 2, font));
            theme.SetStylebox("hover", type, MusicBox(White(0.13f), 999, White(0.14f), 1, unit + 2, font));
            theme.SetStylebox("pressed", type, MusicBox(style.Text, 999, style.Text, 1, unit + 2, font));
            theme.SetStylebox("hover_pressed", type, MusicBox(style.Text, 999, style.Text, 1, unit + 2, font));
            theme.SetStylebox("disabled", type, MusicBox(White(0.03f), 999, White(0.05f), 1, unit + 2, font));
            theme.SetStylebox("focus", type, MusicFocus(999));
            theme.SetColor("font_pressed_color", type, ink);
            theme.SetColor("font_hover_pressed_color", type, ink);
            theme.SetColor("icon_pressed_color", type, ink);
            theme.SetColor("icon_hover_pressed_color", type, ink);
        }
        // Rows of a list (UniversalRow) keep their gliding highlight; only fields and lists change.
        theme.SetStylebox("normal", "LineEdit", MusicBox(White(0.06f), 12, White(0.1f), 1, unit + 2, font * 3 / 4));
        theme.SetStylebox("focus", "LineEdit", MusicFocus(12));
        theme.SetStylebox("read_only", "LineEdit", MusicBox(White(0.03f), 12, White(0.06f), 1, unit + 2, font * 3 / 4));
        theme.SetStylebox("normal", "TextEdit", MusicBox(White(0.06f), 12, White(0.1f), 1, unit + 2, font * 3 / 4));
        theme.SetStylebox("focus", "TextEdit", MusicFocus(12));
        theme.SetStylebox("panel", "ItemList", MusicBox(White(0.03f), 14, White(0.08f), 1, unit));
        theme.SetStylebox("selected", "ItemList", MusicBox(White(0.1f), 10, null, 0, unit));
        theme.SetStylebox("selected_focus", "ItemList", MusicBox(White(0.14f), 10, White(0.85f), 1, unit));
        theme.SetStylebox("panel", "PopupMenu", MusicBox(new Color(0.09f, 0.09f, 0.1f, 0.98f), 14, White(0.1f), 1, unit + 2));
        theme.SetStylebox("hover", "PopupMenu", MusicBox(White(0.12f), 10, null, 0, unit));
        theme.SetColor("font_color", "UniversalCaption", style.TextDim);
    }
}
