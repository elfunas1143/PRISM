using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The colours of the Grid's windows (Personalizar, widgets, menus) and of the side menu over it, taken from the look the
/// user gave the Grid (2026-12-23), as its music panel does. The usual look keeps the colours the windows always had.
/// </summary>
public sealed record GridPalette(Color Panel, Color Side, Color Edge, Color Card, Color Hover, Color Pressed, Color Line, Color Track, Color Groove, Color Raised,
    Color Rail, Color Ink, Color InkSoft, Color Accent, Color OnAccent, Color Glow, Color Danger)
{
    public static readonly GridPalette Usual = new(new(0.972f, 0.98f, 0.995f, 0.97f), new(0.965f, 0.975f, 0.995f, 0.97f), new(1, 1, 1, 0.95f), new("ffffff"),
        new("f4f8fe"), new("e4f5fc"), new("dfe6f1"), new("eef1f7"), new("dde3ee"), new("ffffff"), new("1f2434"), new("26304a"), new("5d6782"), new("5b6cf0"),
        new("ffffff"), new("38c8f0"), new("d6303a"));

    /// <summary>Whether the user's look has colours of its own.</summary>
    public bool Own => this != Usual;

    public static GridPalette From(GridAppearance look, bool dark, bool highContrast)
    {
        var plain = GridAppearance.Default;
        // High contrast has its own universal theme.
        if (highContrast || look.Color == plain.Color && look.Color2 == plain.Color2 && look.SelectionColor.Length == 0)
            return Usual;
        var music = GridMusicColours.From(look, dark, highContrast);
        var glow = look.SelectionColor.Length > 0 ? music.Accent : Usual.Glow;
        if (dark)
            return new(new Color(music.Panel, 0.97f), new Color(music.Panel, 0.97f), new Color(music.Line, 0.9f), music.Card, music.Card.Lerp(music.Ink, 0.08f),
                music.Card.Lerp(music.Accent, 0.3f), music.Line, music.Panel.Darkened(0.28f), music.Line, music.Card.Lerp(music.Ink, 0.14f), music.Panel.Darkened(0.4f),
                music.Ink, music.Soft, music.Accent, music.OnAccent, glow, new Color("ff8a94"));
        var card = music.Panel.Lerp(Colors.White, 0.55f);
        return new(new Color(music.Panel.Lerp(music.Card, 0.45f), 0.97f), new Color(music.Panel.Lerp(music.Card, 0.55f), 0.97f), new Color(card, 0.95f), card,
            card.Lerp(music.Card, 0.4f), card.Lerp(music.Accent, 0.16f), music.Line, music.Card, music.Line, card, music.Ink.Darkened(0.12f),
            music.Ink, music.Soft, music.Accent, music.OnAccent, glow, Usual.Danger);
    }
}
