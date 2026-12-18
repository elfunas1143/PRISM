using Godot;

/// <summary>
/// The windows of the game library and the game details (instrucción del usuario, 2026-12-18): the same look as the
/// library, with the controller badge beside the title and the main action in the library's blue, as Play. They stay
/// universal windows (order, focus, Back, fades); only their theme changes. High contrast keeps its own look.
/// </summary>
public partial class ProfilesScreen
{
    private static readonly Color GameInk = new(0.03f, 0.06f, 0.12f);

    private (PopupPanel Dialog, VBoxContainer Body, Button Apply, Button Cancel) CreateGameDialog(
        string name, string title, Control? opener, Window? over = null)
    {
        var window = CreateGameWindow(name, title, opener, over);
        return (window.Dialog, window.Body, window.Apply, window.Cancel);
    }

    private UniversalWindow CreateGameWindow(string name, string title, Control? opener, Window? over = null)
    {
        var window = CreateUniversalWindow(name, title, opener, over);
        StyleSectionWindow(window, LauncherStyles.For(StyleScope.Universal), LibraryAccent, "controller", "GameWindowBadge", GameInk, GameInk);
        return window;
    }

    /// <summary>
    /// The pages of the game library (import, store games, batch metadata, videos, soundtracks, resources) in the
    /// library's look: the pills, fields and lists of its windows and the badge in its blue.
    /// </summary>
    private void StyleLibraryPage(Control browser, PanelContainer badge)
    {
        if (_display.HighContrast || browser.Theme is not { } theme)
            return;
        StyleSectionTheme(theme, LauncherStyles.For(StyleScope.Universal), new Color(0.075f, 0.08f, 0.1f, 0.98f));
        badge.AddThemeStyleboxOverride("panel", MusicBox(LibraryAccent, LibraryPx(14)));
        foreach (var icon in badge.GetChildren().OfType<TextureRect>())
            icon.Modulate = GameInk;
    }

    /// <summary>The main pill of a page in the library's blue, with dark ink.</summary>
    private void StyleLibraryPrimary(Button button)
    {
        if (_display.HighContrast)
            return;
        StyleLibraryPill(button, primary: true);
    }
}
