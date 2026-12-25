using Godot;

/// <summary>
/// The approved durations of the universal menus and windows (R2), in seconds. With reduced motion every change is
/// immediate. R16 decides the final animations and sounds; everything reads these values.
/// </summary>
public static class UniversalMotion
{
    public const double MenuOpen = 0.25, MenuClose = 0.20, PageChange = 0.15, WindowOpen = 0.18, WindowClose = 0.15, Selection = 0.10;
    // R16: the start (the logo fades in, stays and the launcher appears from black: about 1.5 s, never waiting for the
    // loading), the fade to black on closing and the cross-fade between the games and the music.
    public const double BootIn = 0.3, BootHold = 0.85, BootOut = 0.35, ExitFade = 0.3, CrossFade = 0.3;
    /// <summary>Directional inputs closer than this are fast navigation (a held direction or quick presses).</summary>
    public const double RapidGap = 0.18;

    /// <summary>True during fast navigation: the animations run at half their duration (R16).</summary>
    public static bool Rapid { get; private set; }
    private static ulong _lastMove;

    public static double Scaled(double seconds, bool reduceMotion) => reduceMotion ? 0 : Rapid ? seconds * 0.5 : seconds;

    /// <summary>Notes a directional input: two of them close together switch on the fast navigation until a pause.</summary>
    public static void Navigated(ulong now)
    {
        Rapid = _lastMove > 0 && now - _lastMove < RapidGap * 1000;
        _lastMove = now;
    }
}

/// <summary>
/// The line icons of the universal identity (R2): one consistent set drawn for the launcher (24 × 24, rounded strokes),
/// rasterised from SVG at the size in use, so they stay sharp from 720p to 4K. No emoji or text symbols stand in for icons.
/// </summary>
public static class UniversalIcons
{
    private const string Open = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\">";

    private static readonly Dictionary<string, string> Shapes = new()
    {
        ["search"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"M16.5 16.5L21 21\"/>",
        ["library"] = "<rect x=\"3\" y=\"4\" width=\"4\" height=\"16\" rx=\"1\"/><rect x=\"9\" y=\"4\" width=\"4\" height=\"16\" rx=\"1\"/><path d=\"M15.2 5.3l3.8-1 3 14.6-3.8 1z\"/>",
        ["music"] = "<path d=\"M9 18V5l12-2v13\"/><circle cx=\"6\" cy=\"18\" r=\"3\"/><circle cx=\"18\" cy=\"16\" r=\"3\"/>",
        ["interfaces"] = "<rect x=\"3\" y=\"3\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"14\" y=\"3\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"3\" y=\"14\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"14\" y=\"14\" width=\"7\" height=\"7\" rx=\"1.5\"/>",
        ["options"] = "<path d=\"M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1\"/><circle cx=\"15\" cy=\"6\" r=\"2\"/><circle cx=\"9\" cy=\"12\" r=\"2\"/><circle cx=\"17\" cy=\"18\" r=\"2\"/>",
        // A gear with eight teeth and a hub: the usual sign of settings.
        ["settings"] = "<path d=\"M10.32 5.00 L10.55 2.31 L13.45 2.31 L13.68 5.00 L15.76 5.86 L17.83 4.12 L19.88 6.17 L18.14 8.24 L19.00 10.32 L21.69 10.55 L21.69 13.45 L19.00 13.68 L18.14 15.76 L19.88 17.83 L17.83 19.88 L15.76 18.14 L13.68 19.00 L13.45 21.69 L10.55 21.69 L10.32 19.00 L8.24 18.14 L6.17 19.88 L4.12 17.83 L5.86 15.76 L5.00 13.68 L2.31 13.45 L2.31 10.55 L5.00 10.32 L5.86 8.24 L4.12 6.17 L6.17 4.12 L8.24 5.86Z\"/><circle cx=\"12\" cy=\"12\" r=\"3.2\"/>",
        ["user"] = "<circle cx=\"12\" cy=\"8\" r=\"4\"/><path d=\"M4 21c0-4 3.6-6.5 8-6.5s8 2.5 8 6.5\"/>",
        ["user-add"] = "<circle cx=\"10\" cy=\"8\" r=\"4\"/><path d=\"M2 21c0-4 3.6-6.5 8-6.5 1.6 0 3.1.3 4.3.9M19 14v6M16 17h6\"/>",
        ["apps"] = "<circle cx=\"6\" cy=\"6\" r=\"1.6\"/><circle cx=\"12\" cy=\"6\" r=\"1.6\"/><circle cx=\"18\" cy=\"6\" r=\"1.6\"/><circle cx=\"6\" cy=\"12\" r=\"1.6\"/><circle cx=\"12\" cy=\"12\" r=\"1.6\"/><circle cx=\"18\" cy=\"12\" r=\"1.6\"/><circle cx=\"6\" cy=\"18\" r=\"1.6\"/><circle cx=\"12\" cy=\"18\" r=\"1.6\"/><circle cx=\"18\" cy=\"18\" r=\"1.6\"/>",
        ["quick"] = "<path d=\"M13 2L4 14h7l-1 8 9-12h-7z\"/>",
        ["download"] = "<path d=\"M12 3v12M7 10l5 5 5-5M4 20h16\"/>",
        ["desktop"] = "<rect x=\"2\" y=\"4\" width=\"20\" height=\"13\" rx=\"2\"/><path d=\"M8 21h8M12 17v4\"/>",
        ["power"] = "<path d=\"M12 2v10\"/><path d=\"M6.3 6.3a8 8 0 1 0 11.4 0\"/>",
        ["back"] = "<path d=\"M15 18l-6-6 6-6\"/>",
        ["chevron"] = "<path d=\"M9 6l6 6-6 6\"/>",
        ["up"] = "<path d=\"M6 15l6-6 6 6\"/>",
        ["down"] = "<path d=\"M6 9l6 6 6-6\"/>",
        ["play"] = "<path d=\"M7 4l13 8-13 8z\"/>",
        ["inspect"] = "<path d=\"M12 2l9 5v10l-9 5-9-5V7z\"/><path d=\"M3 7l9 5 9-5M12 12v10\"/>",
        ["info"] = "<circle cx=\"12\" cy=\"12\" r=\"9.5\"/><path d=\"M12 11v6M12 7.5v.01\"/>",
        ["image"] = "<rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"2\"/><circle cx=\"8.5\" cy=\"8.5\" r=\"1.5\"/><path d=\"M21 15l-5-5L5 21\"/>",
        ["video"] = "<rect x=\"2\" y=\"6\" width=\"14\" height=\"12\" rx=\"2\"/><path d=\"M16 10l6-3v10l-6-3\"/>",
        ["disc"] = "<circle cx=\"12\" cy=\"12\" r=\"9.5\"/><circle cx=\"12\" cy=\"12\" r=\"2.5\"/>",
        ["star"] = "<path d=\"M12 3l2.8 5.7 6.2.9-4.5 4.4 1.1 6.2L12 17.3l-5.6 2.9 1.1-6.2L3 9.6l6.2-.9z\"/>",
        ["star-filled"] = "<path fill=\"#ffffff\" d=\"M12 3l2.8 5.7 6.2.9-4.5 4.4 1.1 6.2L12 17.3l-5.6 2.9 1.1-6.2L3 9.6l6.2-.9z\"/>",
        ["heart"] = "<path fill=\"#ffffff\" stroke=\"none\" d=\"M12 20.6s-7.6-4.6-9.4-9.2C1.3 8 3.5 4.4 7 4.4c2 0 3.6 1.1 5 3 1.4-1.9 3-3 5-3 3.5 0 5.7 3.6 4.4 7-1.8 4.6-9.4 9.2-9.4 9.2z\"/>",
        ["clock"] = "<circle cx=\"12\" cy=\"12\" r=\"9.5\"/><path d=\"M12 6.5V12l3.5 2.5\"/>",
        ["hourglass"] = "<path d=\"M6 2.5h12M6 21.5h12M7 2.5c0 5 5 6.5 5 9.5s-5 4.5-5 9.5M17 2.5c0 5-5 6.5-5 9.5s5 4.5 5 9.5\"/>",
        ["edit"] = "<path d=\"M4 20h4L19 9l-4-4L4 16z\"/><path d=\"M13.5 6.5l4 4\"/>",
        ["resize"] = "<path d=\"M14 4h6v6M10 20H4v-6M20 4l-7 7M4 20l7-7\"/>",
        ["gap"] = "<rect x=\"4\" y=\"4\" width=\"16\" height=\"16\" rx=\"3\" stroke-dasharray=\"3 3\"/>",
        ["folder"] = "<path d=\"M3 7a2 2 0 0 1 2-2h4l2 2.5h8a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z\"/>",
        ["trash"] = "<path d=\"M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v6M14 11v6\"/>",
        ["audio"] = "<path d=\"M4 9h4l5-4v14l-5-4H4z\"/><path d=\"M17 9a4 4 0 0 1 0 6M19.5 6.5a8 8 0 0 1 0 11\"/>",
        ["mute"] = "<path d=\"M4 9h4l5-4v14l-5-4H4z\"/><path d=\"M17 9.5l5 5M22 9.5l-5 5\"/>",
        ["gauge"] = "<path d=\"M4 16a8 8 0 1 1 16 0M12 16l4-5M3 19.5h18\"/>",
        ["monitor"] = "<rect x=\"2\" y=\"4\" width=\"20\" height=\"13\" rx=\"2\"/><path d=\"M8 21h8M12 17v4M6 8h12\"/>",
        ["windows"] = "<rect x=\"3\" y=\"4\" width=\"18\" height=\"16\" rx=\"2\"/><path d=\"M3 9h18M6.5 6.5h.01M9 6.5h.01\"/>",
        ["warning"] = "<path d=\"M12 3l10 18H2z\"/><path d=\"M12 10v5M12 18v.01\"/>",
        ["error"] = "<circle cx=\"12\" cy=\"12\" r=\"9.5\"/><path d=\"M9 9l6 6M15 9l-6 6\"/>",
        ["check"] = "<path d=\"M5 12.5l4.5 4.5L19 7\"/>",
        ["plus"] = "<path d=\"M12 5v14M5 12h14\"/>",
        ["layers"] = "<path d=\"M12 3l9 4.8-9 4.8-9-4.8z\"/><path d=\"M3 12.2l9 4.8 9-4.8\"/><path d=\"M3 16.4l9 4.8 9-4.8\"/>",
        ["home"] = "<path d=\"M3 11l9-7.5 9 7.5\"/><path d=\"M5.5 9.5V20h5v-5.5h3V20h5V9.5\"/>",
        ["eye"] = "<path d=\"M2 12s3.6-6.5 10-6.5S22 12 22 12s-3.6 6.5-10 6.5S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/>",
        // A finish flag: the last step of the assistant.
        ["flag"] = "<path d=\"M5 21V4\"/><path d=\"M5 4.5c2.3-1.4 4.7-1.4 7 0s4.7 1.4 7 0v9c-2.3 1.4-4.7 1.4-7 0s-4.7-1.4-7 0\"/><path fill=\"#ffffff\" stroke=\"none\" d=\"M8.5 3.6h3.5v4.6H8.5zM12 8.2h3.5v4.6H12zM15.5 3.9H19v4.3h-3.5zM5 8.2h3.5v4.6H5z\"/>",
        ["letter"] = "<path d=\"M5 20L12 4l7 16M7.6 14.2h8.8\"/>",
        ["controller"] = "<path d=\"M7 8h10a5 5 0 0 1 5 5v1.5a2.5 2.5 0 0 1-4.5 1.5L16 14H8l-1.5 2a2.5 2.5 0 0 1-4.5-1.5V13a5 5 0 0 1 5-5z\"/><path d=\"M7 10.5v3M5.5 12h3M15.5 11.5h.01M17.5 13h.01\"/>",
        ["chip"] = "<rect x=\"6\" y=\"6\" width=\"12\" height=\"12\" rx=\"1.5\"/><path d=\"M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4\"/>",
        ["document"] = "<path d=\"M6 2h8l4 4v16H6z\"/><path d=\"M14 2v4h4M9 12h6M9 16h6\"/>",
        ["storage"] = "<ellipse cx=\"12\" cy=\"5.5\" rx=\"8\" ry=\"3\"/><path d=\"M4 5.5v13c0 1.7 3.6 3 8 3s8-1.3 8-3v-13M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3\"/>",
        ["stats"] = "<path d=\"M4 20V11M10 20V4M16 20v-8M21 20H3\"/>",
        ["import"] = "<path d=\"M12 21V9M7 14l5-5 5 5M4 4h16\"/>",
        ["grid"] = "<rect x=\"3\" y=\"3\" width=\"5\" height=\"5\" rx=\"1\"/><rect x=\"9.5\" y=\"3\" width=\"5\" height=\"5\" rx=\"1\"/><rect x=\"16\" y=\"3\" width=\"5\" height=\"5\" rx=\"1\"/><rect x=\"3\" y=\"10\" width=\"18\" height=\"11\" rx=\"1.5\"/>",
        ["shelf"] = "<rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"1.5\"/><path d=\"M3 12h18M7 6v6M10 6v6M14 15v6M17 15v6\"/>",
        ["panel"] = "<circle cx=\"8.5\" cy=\"12\" r=\"6\"/><path d=\"M6 9.5l5 5M11 9.5l-5 5M17 7h5M18 12h4M17 17h5\"/>",
        ["spiral"] = "<path d=\"M12 12.2c.9-1.3 2.9-.4 2.9 1.2 0 2-2.2 3.2-4.2 2.6-2.6-.8-3.7-3.6-2.700-6 1.200-3 4.800-4 7.700-2.600 3.500 1.700 4.500 5.900 2.800 9.200-1.300 2.500-3.900 4-6.700 4.100\"/>",
        ["spectrum"] = "<path d=\"M3 7c3-3 6 2 9 0s6-2 9 0M3 12c3-3 6 2 9 0s6-2 9 0M3 17c3-3 6 2 9 0s6-2 9 0\"/>",
        ["towers"] = "<path d=\"M3 21V12h4v9M10 21V4h4v17M17 21V9h4v12M2 21h20\"/>",
        ["plaza"] = "<circle cx=\"7\" cy=\"8\" r=\"3\"/><circle cx=\"17\" cy=\"8\" r=\"3\"/><path d=\"M2 20c0-5 2-7 5-7s5 2 5 7M12 20c0-5 2-7 5-7s5 2 5 7\"/>",
        ["cube"] = "<path d=\"M12 2l9 5v10l-9 5-9-5V7zM3 7l9 5 9-5M12 12v10\"/>",
        ["ship"] = "<circle cx=\"12\" cy=\"12\" r=\"5.5\"/><path d=\"M7.5 15.500C3.500 17.500 1.500 18.500 2 16.500c.6-1.700 5-5 10-7.200s9.500-3.300 10-2c.4 1.200-2 3.200-5 5\"/>",
        ["bubbles"] = "<circle cx=\"8\" cy=\"8.500\" r=\"5.500\"/><circle cx=\"17.500\" cy=\"14\" r=\"4\"/><circle cx=\"9\" cy=\"18.500\" r=\"2.500\"/>",
        ["wii"] = "<rect x=\"2.5\" y=\"4\" width=\"8.5\" height=\"5.5\" rx=\"1.6\"/><rect x=\"13\" y=\"4\" width=\"8.5\" height=\"5.5\" rx=\"1.6\"/><rect x=\"2.5\" y=\"11.5\" width=\"8.5\" height=\"5.5\" rx=\"1.6\"/><rect x=\"13\" y=\"11.5\" width=\"8.5\" height=\"5.5\" rx=\"1.6\"/><path d=\"M2 20.5h20\"/>",
        ["xmb"] = "<path d=\"M2 8h20\"/><circle cx=\"12\" cy=\"8\" r=\"2.2\"/><path d=\"M12 13v.01M12 16.5v.01M12 20v.01\"/>",
        ["pause"] = "<path d=\"M8 5v14M16 5v14\"/>",
        ["next"] = "<path d=\"M5 5l10 7-10 7z\"/><path d=\"M19 5v14\"/>",
        ["previous"] = "<path d=\"M19 19L9 12l10-7z\"/><path d=\"M5 5v14\"/>",
        ["queue"] = "<path d=\"M8 6h13M8 12h13M8 18h13M3.5 6h.01M3.5 12h.01M3.5 18h.01\"/>",
        ["exit"] = "<path d=\"M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9\"/>",
        ["sleep"] = "<path d=\"M20.5 13.2A8.5 8.5 0 1 1 10.8 3.5a6.6 6.6 0 0 0 9.7 9.7z\"/>",
        ["restart"] = "<path d=\"M3 12a9 9 0 1 0 2.6-6.4L3 8\"/><path d=\"M3 3v5h5\"/>",
        ["hibernate"] = "<path d=\"M12 2v20M3.3 7l17.4 10M3.3 17L20.7 7M9 4l3 2 3-2M9 20l3-2 3 2\"/>",
        ["palette"] = "<path d=\"M12 3a9 9 0 1 0 0 18c1.1 0 1.6-.8 1.6-1.6 0-1.3-1-1.6-1-2.6 0-.9.7-1.6 1.6-1.6H17a4 4 0 0 0 4-4C21 6.6 17 3 12 3z\"/><circle cx=\"7.5\" cy=\"11\" r=\"1\"/><circle cx=\"10\" cy=\"7\" r=\"1\"/><circle cx=\"15\" cy=\"7.5\" r=\"1\"/>",
        ["backup"] = "<rect x=\"3\" y=\"4\" width=\"18\" height=\"4\" rx=\"1\"/><path d=\"M5 8v11h14V8M10 12h4\"/>",
        ["globe"] = "<circle cx=\"12\" cy=\"12\" r=\"9.5\"/><path d=\"M2.5 12h19M12 2.5c2.6 2.6 3.8 6 3.8 9.5s-1.2 6.9-3.8 9.5c-2.6-2.6-3.8-6-3.8-9.5s1.2-6.9 3.8-9.5z\"/>",
        ["wizard"] = "<path d=\"M4 20L15 9M13 7l2-2 4 4-2 2z\"/><path d=\"M6 3v3M4.5 4.5h3M19 14v3M17.5 15.5h3\"/>",
        ["collection"] = "<path d=\"M12 3l9.5 4.5L12 12 2.5 7.5z\"/><path d=\"M2.5 12L12 16.5 21.5 12M2.5 16.5L12 21l9.5-4.5\"/>",
        ["move"] = "<path d=\"M12 3v18M3 12h18M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3\"/>",
        ["text"] = "<path d=\"M4 6V4h16v2M12 4v16M9 20h6\"/>",
        ["refresh"] = "<path d=\"M20 12a8 8 0 0 1-14.3 4.9M4 12A8 8 0 0 1 18.3 7.1\"/><path d=\"M18.5 3v4.3h-4.3M5.5 21v-4.3h4.3\"/>",
        ["keyboard"] = "<rect x=\"2\" y=\"6\" width=\"20\" height=\"12\" rx=\"2\"/><path d=\"M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10\"/>",
        ["shuffle"] = "<path d=\"M3 7h3.5c2 0 3.2 1 4.3 2.7l2.4 4.6c1.1 1.7 2.3 2.7 4.3 2.7H21\"/><path d=\"M3 17h3.5c1.4 0 2.4-.5 3.2-1.4M14.3 8.4c.8-.9 1.8-1.4 3.2-1.4H21\"/><path d=\"M18 4l3 3-3 3M18 14l3 3-3 3\"/>",
        ["repeat"] = "<path d=\"M4 11V9a3 3 0 0 1 3-3h13\"/><path d=\"M17 3l3 3-3 3\"/><path d=\"M20 13v2a3 3 0 0 1-3 3H4\"/><path d=\"M7 21l-3-3 3-3\"/>",
        ["repeat-one"] = "<path d=\"M4 11V9a3 3 0 0 1 3-3h13\"/><path d=\"M17 3l3 3-3 3\"/><path d=\"M20 13v2a3 3 0 0 1-3 3H4\"/><path d=\"M7 21l-3-3 3-3\"/><path d=\"M11.5 10.5l1.5-1v5\"/>",
        ["cloud"] = "<path d=\"M7 18h10.5a4 4 0 0 0 .6-7.95A6 6 0 0 0 6.4 9.1 4.5 4.5 0 0 0 7 18z\"/>",
        ["offline"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v8M8.5 11.5L12 15l3.5-3.5\"/>",
        ["fullscreen"] = "<path d=\"M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5\"/>",
        ["lock"] = "<rect x=\"5\" y=\"11\" width=\"14\" height=\"10\" rx=\"2\"/><path d=\"M8 11V8a4 4 0 0 1 8 0v3\"/>",
        // The bars of the Grid (canvas approved 2026-12-23): the same family with a thicker stroke.
        ["grid-music"] = "<g stroke-width=\"2.1\"><path d=\"M9 18V5l12-2v13\"/><circle cx=\"6\" cy=\"18\" r=\"3\"/><circle cx=\"18\" cy=\"16\" r=\"3\"/></g>",
        ["grid-video"] = "<g stroke-width=\"2.1\"><rect x=\"2.5\" y=\"4.5\" width=\"19\" height=\"15\" rx=\"4\"/><path d=\"M10 9l5.2 3-5.2 3z\" fill=\"#ffffff\"/></g>",
        ["grid-search"] = "<g stroke-width=\"2.1\"><circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"M20.5 20.5L16 16\"/></g>",
        ["grid-collection"] = "<g stroke-width=\"2.1\"><path d=\"M12 3l9 5-9 5-9-5z\"/><path d=\"M3 12.5l9 5 9-5\"/><path d=\"M3 17l9 5 9-5\"/></g>",
        ["grid-edit"] = "<g stroke-width=\"2.1\"><path d=\"M4 20l1-4.5L16.5 4a2.1 2.1 0 0 1 3 0l.5.5a2.1 2.1 0 0 1 0 3L8.5 19z\"/><path d=\"M14 6.5l3.5 3.5\"/></g>",
        ["grid-home"] = "<g stroke-width=\"2.1\"><path d=\"M3.5 11L12 3.5 20.5 11\"/><path d=\"M5.5 9.5V20h13V9.5\"/><path d=\"M10 20v-6h4v6\"/></g>",
        ["grid-more"] = "<g stroke-width=\"2.1\"><circle cx=\"5\" cy=\"12\" r=\"1.6\" fill=\"#ffffff\"/><circle cx=\"12\" cy=\"12\" r=\"1.6\" fill=\"#ffffff\"/><circle cx=\"19\" cy=\"12\" r=\"1.6\" fill=\"#ffffff\"/></g>",
        ["grid-down"] = "<g stroke-width=\"2.1\"><path d=\"M6 9l6 6 6-6\"/></g>",
        ["grid-user"] = "<g stroke-width=\"2.1\"><circle cx=\"12\" cy=\"8.5\" r=\"4\"/><path d=\"M4.5 20.5c1-4 4-6 7.5-6s6.5 2 7.5 6\"/></g>",
        // The Grid's music panel (canvas approved 2026-12-23).
        ["music-shuffle"] = "<g stroke-width=\"2.1\"><path d=\"M3 7h3.5c2 0 3.2 1 4.2 2.6l2.6 4.8C14.3 16 15.5 17 17.5 17H21\"/><path d=\"M3 17h3.5c1.5 0 2.6-.6 3.5-1.7\"/><path d=\"M14 8.7C14.9 7.6 16 7 17.5 7H21\"/><path d=\"M18.5 4.5L21 7l-2.5 2.5M18.5 14.5L21 17l-2.5 2.5\"/></g>",
        ["music-previous"] = "<g stroke-width=\"2.1\"><path d=\"M18.5 6v12L9 12z\" fill=\"#ffffff\"/><path d=\"M5.5 5.5v13\"/></g>",
        ["music-next"] = "<g stroke-width=\"2.1\"><path d=\"M5.5 6v12L15 12z\" fill=\"#ffffff\"/><path d=\"M18.5 5.5v13\"/></g>",
        ["music-pause"] = "<g stroke-width=\"2.1\"><path d=\"M8.5 5.5v13M15.5 5.5v13\" stroke-width=\"4\"/></g>",
        ["music-play"] = "<g stroke-width=\"2.1\"><path d=\"M8 5.5v13l11-6.5z\" fill=\"#ffffff\"/></g>",
        ["music-repeat"] = "<g stroke-width=\"2.1\"><path d=\"M4 11V9.5A3.5 3.5 0 0 1 7.5 6H20\"/><path d=\"M17 3l3 3-3 3\"/><path d=\"M20 13v1.5a3.5 3.5 0 0 1-3.5 3.5H4\"/><path d=\"M7 21l-3-3 3-3\"/></g>",
        ["music-volume"] = "<g stroke-width=\"2.1\"><path d=\"M4 9.5v5h3.5L12 18.5v-13L7.5 9.5z\" fill=\"#ffffff\"/><path d=\"M15.5 9a4.2 4.2 0 0 1 0 6\"/><path d=\"M18 6.5a7.8 7.8 0 0 1 0 11\"/></g>",
        ["music-library"] = "<g stroke-width=\"2.1\"><path d=\"M4 4v16M8.5 4v16\"/><path d=\"M13 5l3.5-1 4 15-3.5 1z\"/></g>",
        ["music-list"] = "<g stroke-width=\"2.1\"><path d=\"M4 6.5h16M4 12h16M4 17.5h10\"/></g>",
        ["music-heart"] = "<g stroke-width=\"2.1\"><path d=\"M12 20S3.5 15 3.5 9A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8.5 2c0 6-8.5 11-8.5 11z\"/></g>",
        ["music-repeat-one"] = "<g stroke-width=\"2.1\"><path d=\"M4 11V9.5A3.5 3.5 0 0 1 7.5 6H20\"/><path d=\"M17 3l3 3-3 3\"/><path d=\"M20 13v1.5a3.5 3.5 0 0 1-3.5 3.5H4\"/><path d=\"M7 21l-3-3 3-3\"/><path d=\"M11.2 10.8l1.3-.9v4.4\"/></g>",
        // The violet screens of PRISM (canvas approved 2026-12-23): arrows and a tick with a thicker stroke.
        ["prism-heart"] = "<path d=\"M12 20.6s-7.6-4.6-9.4-9.2C1.3 8 3.5 4.4 7 4.4c2 0 3.6 1.1 5 3 1.4-1.9 3-3 5-3 3.5 0 5.7 3.6 4.4 7-1.8 4.6-9.4 9.2-9.4 9.2z\"/>",
        ["prism-pages"] = "<path stroke-width=\"2\" d=\"M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z\"/>",
        ["prism-zoom"] = "<path stroke-width=\"2\" d=\"M10.5 4a6.5 6.5 0 1 1 0 13a6.5 6.5 0 0 1 0 -13zM15.3 15.3L21 21M10.5 7.8v5.4M7.8 10.5h5.4\"/>",
        ["prism-note"] = "<path stroke-width=\"2.25\" d=\"M6.75 18.75V4.5l11.25-2.25v13.5\"/><circle cx=\"4.125\" cy=\"18.75\" r=\"2.85\" fill=\"#ffffff\" stroke=\"none\"/><circle cx=\"15.375\" cy=\"15.75\" r=\"2.85\" fill=\"#ffffff\" stroke=\"none\"/>",
        ["prism-close"] = "<path stroke-width=\"2.2\" d=\"M6 6l12 12M18 6L6 18\"/>",
        ["prism-triangle"] = "<path fill=\"#ffffff\" stroke=\"none\" d=\"M8 5l12 7-12 7z\"/>",
        ["prism-run"] = "<path d=\"M7 4l13 8-13 8z\"/>",
        ["prism-grid"] = "<path d=\"M4 3h3a1 1 0 0 1 1 1v3a1 1 0 0 1 -1 1h-3a1 1 0 0 1 -1 -1v-3a1 1 0 0 1 1 -1z M10.5 3h3a1 1 0 0 1 1 1v3a1 1 0 0 1 -1 1h-3a1 1 0 0 1 -1 -1v-3a1 1 0 0 1 1 -1z M17 3h3a1 1 0 0 1 1 1v3a1 1 0 0 1 -1 1h-3a1 1 0 0 1 -1 -1v-3a1 1 0 0 1 1 -1z M4.5 10h15a1.5 1.5 0 0 1 1.5 1.5v8a1.5 1.5 0 0 1 -1.5 1.5h-15a1.5 1.5 0 0 1 -1.5 -1.5v-8a1.5 1.5 0 0 1 1.5 -1.5z\"/>",
        ["prism-back"] = "<path stroke-width=\"2.2\" d=\"M15 5l-7 7 7 7\"/>",
        ["prism-next"] = "<path stroke-width=\"2.2\" d=\"M9 5l7 7-7 7\"/>",
        ["rotate-left"] = "<path stroke-width=\"2\" d=\"M4 4v6h6M4.5 10a8 8 0 1 1-.5 4\"/>",
        ["rotate-right"] = "<path stroke-width=\"2\" d=\"M20 4v6h-6M19.5 10a8 8 0 1 0 .5 4\"/>",
        ["prism-arrow"] = "<path stroke-width=\"2.2\" d=\"M5 12h13M13 6l6 6-6 6\"/>",
        ["prism-minus"] = "<path stroke-width=\"2.4\" d=\"M6 12h12\"/>",
        ["prism-plus"] = "<path stroke-width=\"2.4\" d=\"M12 6v12M6 12h12\"/>",
        ["prism-tick"] = "<path stroke-width=\"3.4\" d=\"M5 13l5 5 9-11\"/>",
        ["prism-star"] = "<path d=\"M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 16.9l-5.2 2.8 1-5.9L3.500 9.700l5.900-.8z\"/>",
        ["prism-star-full"] = "<path fill=\"#ffffff\" d=\"M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 16.9l-5.2 2.8 1-5.9L3.500 9.700l5.900-.8z\"/>",
        ["prism-play"] = "<path fill=\"#ffffff\" stroke=\"none\" d=\"M7 4.5v15l12-7.5z\"/>",
        ["heart-line"] = "<path d=\"M12 20.6s-7.6-4.6-9.4-9.2C1.3 8 3.5 4.4 7 4.4c2 0 3.6 1.1 5 3 1.4-1.9 3-3 5-3 3.5 0 5.7 3.6 4.4 7-1.8 4.6-9.4 9.2-9.4 9.2z\"/>",
        ["prism-exit"] = "<path d=\"M10 4H5v16h5M9 12h11M16 8l4 4-4 4\"/>",
        ["sets"] = "<rect x=\"3\" y=\"3\" width=\"8\" height=\"8\" rx=\"1.5\"/><rect x=\"13\" y=\"3\" width=\"8\" height=\"8\" rx=\"1.5\"/><rect x=\"3\" y=\"13\" width=\"8\" height=\"8\" rx=\"1.5\"/><circle cx=\"17\" cy=\"17\" r=\"4\"/>"
    };

    private static readonly Dictionary<(string, int), Texture2D> Cache = [];

    public static bool Has(string name) => Shapes.ContainsKey(name);

    /// <summary>The icon at <paramref name="size"/> pixels; an unknown name gives the information icon.</summary>
    public static Texture2D Get(string name, int size)
    {
        size = Math.Clamp(size, 8, 256);
        if (!Shapes.ContainsKey(name))
            name = "info";
        if (Cache.TryGetValue((name, size), out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        var image = new Image();
        image.LoadSvgFromString(Open + Shapes[name] + "</svg>", size / 24f);
        var texture = ImageTexture.CreateFromImage(image);
        Cache[(name, size)] = texture;
        return texture;
    }
}

/// <summary>
/// The dimmed, blurred layer behind universal windows (R2). It is one shader on the screen texture, drawn once on top
/// of the interface: the interface keeps moving and the music keeps playing behind it, the 3D Shelf blurs like the 2D
/// interfaces, and nested windows share it instead of stacking blurs. Clicking it closes the universal menu.
/// </summary>
public sealed partial class UniversalBackdrop : ColorRect
{
    private const string ShaderCode = """
        shader_type canvas_item;
        uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
        uniform float amount : hint_range(0.0, 1.0) = 0.0;
        uniform float dim : hint_range(0.0, 1.0) = 0.45;
        // The selected item, left sharp and lit (2026-12-24): its centre, half its size and its corners, in pixels.
        uniform vec4 keep = vec4(0.0);
        uniform float keep_radius = 0.0;
        varying vec2 at;
        void vertex() {
            at = VERTEX;
        }
        void fragment() {
            // A moderate blur and dimming: the interface stays recognisable behind the windows.
            float lod = amount * 2.2;
            vec2 step = SCREEN_PIXEL_SIZE * 4.0 * amount;
            vec3 color = textureLod(screen_texture, SCREEN_UV, lod).rgb * 0.36;
            color += textureLod(screen_texture, SCREEN_UV + vec2(step.x, step.y), lod).rgb * 0.16;
            color += textureLod(screen_texture, SCREEN_UV + vec2(-step.x, step.y), lod).rgb * 0.16;
            color += textureLod(screen_texture, SCREEN_UV + vec2(step.x, -step.y), lod).rgb * 0.16;
            color += textureLod(screen_texture, SCREEN_UV + vec2(-step.x, -step.y), lod).rgb * 0.16;
            vec3 tint = vec3(0.02, 0.03, 0.06);
            color = mix(color, tint, dim * amount);
            if (keep.z > 0.0) {
                vec2 q = abs(at - keep.xy) - keep.zw + keep_radius;
                float away = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - keep_radius;
                color = mix(textureLod(screen_texture, SCREEN_UV, 0.0).rgb, color, smoothstep(-0.75, 0.75, away));
            }
            COLOR = vec4(color, 1.0);
        }
        """;

    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = ShaderCode } };
    private Tween? _tween;

    /// <summary>Raised by a click outside the windows.</summary>
    public event Action? Clicked;

    public float Amount { get; private set; }

    public override void _Ready()
    {
        Name = "UniversalBackdrop";
        Material = _material;
        Color = Colors.White;
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
            {
                AcceptEvent();
                Clicked?.Invoke();
            }
        };
    }

    /// <summary>The part of the screen left sharp and lit (the selected game behind its options), or none.</summary>
    public Rect2? Keep { get; private set; }

    public void KeepSharp(Rect2? rect, float radius)
    {
        Keep = rect;
        var half = (rect?.Size ?? Vector2.Zero) / 2;
        var centre = rect?.GetCenter() ?? Vector2.Zero;
        _material.SetShaderParameter("keep", new Vector4(centre.X, centre.Y, half.X, half.Y));
        _material.SetShaderParameter("keep_radius", Math.Min(radius, Math.Min(half.X, half.Y)));
    }

    /// <summary>Fades the dimming and blur in or out; an interrupted fade continues from where it is.</summary>
    public void FadeTo(bool shown, double seconds, bool highContrast)
    {
        _tween?.Kill();
        _material.SetShaderParameter("dim", highContrast ? 0.72f : 0.45f);
        float target = shown ? 1 : 0;
        if (shown)
            Visible = true;
        if (seconds <= 0 || !IsInsideTree())
        {
            SetAmount(target);
            Visible = shown;
            return;
        }
        _tween = CreateTween();
        _tween.TweenMethod(Callable.From<float>(SetAmount), Amount, target, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (!shown)
            _tween.TweenCallback(Callable.From(() => Visible = Amount > 0));
    }

    private void SetAmount(float value)
    {
        Amount = value;
        _material.SetShaderParameter("amount", value);
    }
}

/// <summary>
/// The selection of universal lists (R2): a soft rounded highlight that glides to the focused row in 100 ms, so the
/// selection is always clearly visible without the boxy focus frame of the engine. It follows scrolling as well.
/// </summary>
public sealed partial class SelectionIndicator : Panel
{
    private Control? _target;
    private Tween? _tween;

    /// <summary>The rows it may follow: the focused control must be inside this one.</summary>
    public Control? Scope { get; set; }

    public bool ReduceMotion { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        var focused = GetViewport().GuiGetFocusOwner();
        if (focused is null || Scope is null || !IsInstanceValid(Scope) || !Scope.IsAncestorOf(focused) || !focused.IsVisibleInTree())
        {
            Visible = false;
            _target = null;
            return;
        }
        var parent = GetParent<Control>();
        var rect = focused.GetGlobalRect();
        // Clipped by the scroll area, so it never shows over the header or the footer.
        var clip = Scope.GetGlobalRect();
        var visible = rect.Intersection(clip);
        if (visible.Size.Y <= 2)
        {
            Visible = false;
            return;
        }
        var goal = new Rect2(visible.Position - parent.GetGlobalRect().Position, visible.Size);
        if (focused != _target || !Visible)
        {
            bool first = !Visible || _target is null;
            _target = focused;
            Visible = true;
            _tween?.Kill();
            if (first || ReduceMotion)
            {
                Position = goal.Position;
                Size = goal.Size;
            }
            else
            {
                _tween = CreateTween().SetParallel();
                _tween.TweenProperty(this, "position", goal.Position, UniversalMotion.Selection).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                _tween.TweenProperty(this, "size", goal.Size, UniversalMotion.Selection).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            }
            return;
        }
        if (_tween is null || !_tween.IsRunning())
        {
            Position = goal.Position;
            Size = goal.Size;
        }
    }
}
