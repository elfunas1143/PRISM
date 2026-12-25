using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The look of the music window (R3) over each interface (instrucción del usuario, 2026-12-25): the same three tabs and the
/// same library button everywhere, in the colours, the letter and the sign of what is under it.
/// </summary>
public partial class ProfilesScreen
{
    /// <param name="Corners">How round everything is, from 0 (straight) to 1 (the Grid's).</param>
    /// <param name="Band">A strip from top to bottom instead of a floating window.</param>
    /// <param name="Silver">The disc behind the cover is a compact disc and not a record.</param>
    /// <param name="Motif">The sign of the interface, faint behind the content.</param>
    private sealed record MusicStyle(GridMusicColours Colours, float Corners, Func<int, Font> Face, bool Band = false, bool Silver = false, Action<Control, float>? Motif = null);

    private MusicStyle MusicStyleOf(LauncherInterface over)
    {
        bool contrast = _display.HighContrast;
        var plain = GridMusicColours.From(GridAppearance.Default, true, true);
        static Font Usual(int weight) => PrismUi.Face(weight);
        switch (over)
        {
            case LauncherInterface.Shelf:
                return new(contrast ? plain : GridMusicColours.Shelf, 0.45f, weight => weight >= 800 ? EditKit.ShelfSerif : PrismUi.Face(weight));
            case LauncherInterface.Xmb:
                return new(contrast ? plain : GridMusicColours.Xmb, 0.18f, weight => weight >= 700 ? XmbKit.Medium : XmbKit.Regular, Band: true);
            case LauncherInterface.Panel when _panel is { } panel:
            {
                Color Tone(string colour) => PanelKit.Tone(new Color(colour), panel.Look.Tone, false);
                var lime = Tone("a6ee4a");
                var colours = new GridMusicColours(Tone("021a08") with { A = 0.97f }, Tone("0b3314"), Tone("2f6a2c"), Colors.White, Tone("cfe6c4"), Tone("dfe63a"), Tone("0a1f04"), Tone("dfe63a") with { A = 0.22f }, lime);
                return contrast ? new(plain, 0, _ => PanelKit.Font, Band: true) : new(colours, 0.1f, _ => PanelKit.Font, Band: true, Motif: (canvas, u) =>
                {
                    var area = MusicArea(canvas);
                    float side = 46 * u;
                    for (int row = 0; row < 4; row++)
                        for (int column = 0; column < 9; column++)
                        {
                            var at = new Vector2(area.Position.X + column * side * 1.74f + row % 2 * side * 0.87f, area.End.Y - row * side * 1.5f);
                            canvas.DrawPolyline([.. Enumerable.Range(0, 7).Select(point => at + Vector2.Up.Rotated(point * Mathf.Tau / 6) * side * 0.94f)], lime with { A = 0.16f - row * 0.035f }, 1.5f * u, true);
                        }
                });
            }
            case LauncherInterface.Wii when _wii is { } wii:
            {
                var palette = wii.Canvas.Ink.Palette;
                var accent = wii.Canvas.Ink.Accent;
                return contrast ? new(plain, 1, Usual) : new(GridMusicColours.Of(palette, new Color("f4f6f8"), accent), 1.1f, Usual, Silver: true, Motif: (canvas, u) =>
                {
                    // The stripes of its plastic and the blue line of the foot.
                    var area = MusicArea(canvas).Grow(-3 * u);
                    for (float y = area.Position.Y + 34 * u; y < area.End.Y - 34 * u; y += 6 * u)
                        canvas.DrawRect(new Rect2(area.Position.X, y, area.Size.X, 3 * u), new Color("dfe2e6", 0.5f));
                    var wave = new Vector2[33];
                    for (int step = 0; step < wave.Length; step++)
                        wave[step] = new(area.Position.X + area.Size.X * step / 32, area.End.Y - 150 * u - 16 * u * MathF.Sin(step / 32f * Mathf.Pi));
                    canvas.DrawPolyline(wave, accent, 4 * u, true);
                });
            }
            case LauncherInterface.Spiral when _spiral is { } spiral:
                return contrast ? new(plain, 1, Usual) : new(GridMusicColours.Of(spiral.Ink.Palette, new Color("f4f6fd"), Colors.White), 1.1f, Usual, Silver: true, Motif: (canvas, u) =>
                {
                    var area = MusicArea(canvas);
                    var points = new Vector2[120];
                    for (int step = 0; step < points.Length; step++)
                        points[step] = new Vector2(area.End.X - 130 * u, area.End.Y - 250 * u) + Vector2.Right.Rotated(step * 0.16f) * (4 + step * 1.55f) * u;
                    canvas.DrawPolyline(points, new Color("f08a1c", 0.16f), 17 * u, true);
                });
            default:
                if (!over.IsConsole() || _consoleDeck is not { } deck)
                    return new(GridMusicColours.From(_gridMusicLook.Look, _gridMusicLook.Dark, _gridMusicLook.HighContrast), 1, GridFont);
                break;
        }

        var skin = _consoleDeck!.Skin;
        var letters = skin.Letters;
        Font Own(int weight) => contrast ? PrismUi.Face(weight) : weight >= 700 ? letters.Strong : letters.Plain;
        var tones = contrast ? plain : GridMusicColours.Of(skin.Palette);
        return over switch
        {
            LauncherInterface.Spectrum => new(tones, 0, Own, Band: true, Silver: true, Motif: contrast ? null : (canvas, u) =>
            {
                // The torn colours of its words, along the edge, over the points of its blue.
                var area = MusicArea(canvas);
                for (float y = area.Position.Y + 20 * u; y < area.End.Y; y += 44 * u)
                    for (float x = area.Position.X + 30 * u; x < area.End.X; x += 44 * u)
                        canvas.DrawRect(new Rect2(x, y, 3 * u, 3 * u), new Color("6a74f0", 0.22f));
                string[] hues = ["1fd13a", "e8f020", "ff3b1f", "ff28c8", "2be0d0", "43e02a", "ffb31f", "d32bff"];
                float tall = area.Size.Y / 64;
                for (int part = 0; part < 64; part++)
                    canvas.DrawRect(new Rect2(area.Position, new Vector2((7 + part * 37 % 5 * 1.6f) * u, tall + 1)) with { Position = new(area.Position.X, area.Position.Y + part * tall) }, new Color(hues[part / 4 % 8]).Lerp(new Color(hues[(part / 4 + 1) % 8]), part % 4 / 4f));
            }),
            LauncherInterface.Towers => new(tones, 0.3f, Own, Silver: true, Motif: contrast ? null : (canvas, u) =>
            {
                var area = MusicArea(canvas).Grow(-14 * u);
                for (int tower = 0; tower < 17; tower++)
                {
                    float wide = area.Size.X / 17, tall = (60 + tower * 73 % 190) * u;
                    var place = new Rect2(area.Position.X + tower * wide, area.End.Y - tall, wide - 5 * u, tall);
                    canvas.DrawRect(place, new Color("9aa6ff", 0.1f));
                    canvas.DrawRect(place with { Size = new(place.Size.X, 3 * u) }, new Color("74d4ff", 0.35f));
                }
            }),
            LauncherInterface.Cube => new(tones, 0.08f, Own, Silver: true, Motif: contrast ? null : (canvas, u) =>
            {
                var area = MusicArea(canvas).Grow(-2 * u);
                for (float x = area.Position.X + 40 * u; x < area.End.X; x += 40 * u)
                    canvas.DrawRect(new Rect2(x, area.Position.Y, 1.2f * u, area.Size.Y), new Color("8c8cff", 0.14f));
                for (float y = area.Position.Y + 40 * u; y < area.End.Y; y += 40 * u)
                    canvas.DrawRect(new Rect2(area.Position.X, y, area.Size.X, 1.2f * u), new Color("8c8cff", 0.14f));
            }),
            LauncherInterface.Plaza => new(tones, 1.1f, Own, Silver: true, Motif: contrast ? null : (canvas, u) =>
            {
                // People at the foot of the window.
                var area = MusicArea(canvas).Grow(-20 * u);
                for (int person = 0; person < 12; person++)
                {
                    var colour = Color.FromHsv(person * 0.137f % 1, 0.45f, 0.85f, 0.3f);
                    var at = new Vector2(area.Position.X + (person + 0.5f) * area.Size.X / 12, area.End.Y - (132 + person * 31 % 26) * u);
                    canvas.DrawCircle(at, 9 * u, colour, true, -1, true);
                    canvas.DrawRect(new Rect2(at.X - 7 * u, at.Y + 9 * u, 14 * u, 20 * u), colour);
                }
            }),
            LauncherInterface.Ship => new(tones, 0.55f, Own, Silver: true, Motif: contrast ? null : (canvas, u) =>
            {
                var area = MusicArea(canvas).Grow(-16 * u);
                for (int star = 0; star < 90; star++)
                    canvas.DrawCircle(area.Position + new Vector2(star * 73.13f % 100 / 100 * area.Size.X, star * 41.71f % 100 / 100 * area.Size.Y), (0.8f + star % 5 * 0.4f) * u, new Color(0.85f, 0.94f, 1, 0.16f + star % 4 * 0.1f));
            }),
            _ => new(tones, 0.4f, Own, Motif: contrast ? null : (canvas, u) =>
            {
                var area = MusicArea(canvas).Grow(-2 * u);
                for (int wave = 0; wave < 4; wave++)
                    canvas.DrawPolyline([.. Enumerable.Range(0, 41).Select(step => new Vector2(area.Position.X + step / 40f * area.Size.X, area.Position.Y + area.Size.Y * (0.66f + wave * 0.05f) + MathF.Sin(step / 40f * 3.4f + wave * 0.8f) * 60 * u))],
                        new Color("96d7ff", 0.3f - wave * 0.06f), 3 * u, true);
            })
        };
    }

    /// <summary>The whole window, seen from what is drawn behind its content.</summary>
    private static Rect2 MusicArea(Control behind) => new(-behind.Position, (behind.GetParent() as Control)?.Size ?? behind.Size);
}
