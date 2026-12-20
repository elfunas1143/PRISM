using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The pieces the four Grid layouts share (2026-12-20): the shortcut buttons (music, videos, search, collection, edit
/// and menu) in a bar, a rail or a row of round buttons, and the jump out of the library with L3 or F6.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Where L3 takes the focus from the library: the game's actions, the bar, the rail or the round buttons.</summary>
    private Action? _gridJump;
    /// <summary>Opens Personalizar Cuadrícula from the Grid on screen (the gallery uses it).</summary>
    private Action<Control?>? _gridCustomize;
    private string _gridJumpLabel = "";
    /// <summary>The stick button chosen in Personalizar Cuadrícula › Barra y botones (L3 by default).</summary>
    private static GridJumpButton _gridJumpButton = GridJumpButton.L3;
    private GridTypography _gridTypography = GridTypography.Rounded;

    /// <summary>
    /// L3 (or R3, as chosen; F6 on the keyboard) jumps out of the library, unless the user gave that button to a
    /// shortcut. «Ninguno» leaves only F6 and the D-pad at the edges.
    /// </summary>
    internal static bool GridJumpPressed(InputEvent input)
    {
        if (!input.IsPressed() || input.IsEcho())
            return false;
        if (input is InputEventKey { Keycode: Key.F6 })
            return true;
        var button = _gridJumpButton switch { GridJumpButton.R3 => JoyButton.RightStick, GridJumpButton.None => JoyButton.Invalid, _ => JoyButton.LeftStick };
        return button != JoyButton.Invalid && input is InputEventJoypadButton joypad && joypad.ButtonIndex == button
            && !LauncherInput.Shortcuts.Values.Any(shortcut => shortcut.Button == (int)button);
    }

    /// <summary>The label of the jump in the control hints, by layout.</summary>
    private string GridJumpLabel(GridDistribution layout) => layout switch
    {
        GridDistribution.Full => T("Barra", "Bar"),
        GridDistribution.Panel => T("Panel", "Panel"),
        GridDistribution.Handheld => T("Accesos", "Shortcuts"),
        _ => T("Acciones", "Actions")
    };

    private string GridJumpKey() => _lastInput != InputKind.Controller || _gridJumpButton == GridJumpButton.None ? "F6"
        : _gridJumpButton == GridJumpButton.R3 ? "R3" : "L3";

    /// <summary>A button of the Grid's bars: a pill with a glyph and a word, or a round button with the word below.</summary>
    private static Button GridShortcut(string name, string glyph, string text, bool round, bool dark, Font font, float unit)
    {
        var button = new Button
        {
            Name = name, Text = round ? glyph : $"{glyph}  {text}", TooltipText = text, AccessibilityName = text,
            FocusMode = FocusModeEnum.All, ClipText = false
        };
        int radius = round ? 200 : 40;
        var fill = dark ? new Color(1, 1, 1, 0.14f) : new Color(1, 1, 1, 0.92f);
        var hover = dark ? new Color(1, 1, 1, 0.24f) : Colors.White;
        var ink = dark ? Colors.White : GridKit.Ink;
        button.AddThemeStyleboxOverride("normal", GridKit.Box(fill, radius, 0, null, round ? 6 : 14, 6));
        button.AddThemeStyleboxOverride("hover", GridKit.Box(hover, radius, 0, null, round ? 6 : 14, 8));
        button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Accent, radius, 0, null, round ? 6 : 14, 4));
        button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Accent, radius, 0, null, round ? 6 : 14, 4));
        button.AddThemeStyleboxOverride("focus", GridKit.Focus(radius, round ? 6 : 14));
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_focus_color" })
            button.AddThemeColorOverride(colour, ink);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(14, (round ? 30 : 20) * unit));
        if (round)
            button.CustomMinimumSize = new Vector2(64, 64) * unit;
        return button;
    }

    /// <summary>The small caption under a round button of the handheld layout.</summary>
    private static Label GridShortcutCaption(string text, Color ink, Font font, float unit)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(12, 16 * unit));
        label.AddThemeColorOverride("font_color", ink);
        return label;
    }

    /// <summary>The tab of distribution A (Recientes, Favoritos, Pendientes, Todos) and its change with LB and RB.</summary>
    private int _gridTab = 3;
    private Action<int>? _gridShoulders;
    private string _gridShouldersLabel = "";

    /// <summary>LB and RB over the Grid: the tabs in A and the icon size in D, while no window is open.</summary>
    private sealed partial class GridShoulderKeys : Control
    {
        public Func<bool>? Enabled { get; set; }
        public Action<int>? Step { get; set; }

        public override void _Input(InputEvent input)
        {
            if (input is not InputEventJoypadButton { Pressed: true } button || !IsVisibleInTree() || Enabled?.Invoke() == false)
                return;
            int step = button.ButtonIndex switch { JoyButton.LeftShoulder => -1, JoyButton.RightShoulder => 1, _ => 0 };
            if (step == 0 || Step is null)
                return;
            GetViewport().SetInputAsHandled();
            Step(step);
        }
    }

    /// <summary>The soft diagonal stripes behind the handheld layout (D).</summary>
    private sealed partial class GridStripes : Control
    {
        public Color Ink { get; set; } = Colors.Black;

        public override void _Notification(int what)
        {
            if (what == NotificationResized)
                QueueRedraw();
        }

        public override void _Draw()
        {
            float step = Mathf.Max(14, Size.Y / 60f);
            var colour = new Color(Ink, 0.035f);
            for (float x = -Size.Y; x < Size.X; x += step * 2)
                DrawColoredPolygon([new Vector2(x, Size.Y), new Vector2(x + step, Size.Y), new Vector2(x + step + Size.Y, 0), new Vector2(x + Size.Y, 0)], colour);
        }
    }

    private static void PaintGridButton(Button button, Color fill, Color ink, int radius, int padX, Color? hover = null)
    {
        button.AddThemeStyleboxOverride("normal", GridKit.Box(fill, radius, 0, null, padX, 4));
        button.AddThemeStyleboxOverride("hover", GridKit.Box(hover ?? fill.Lightened(0.12f), radius, 0, null, padX, 4));
        button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Accent, radius, 0, null, padX, 4));
        button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Accent, radius, 0, null, padX, 4));
        button.AddThemeStyleboxOverride("focus", GridKit.Focus(radius, padX));
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_focus_color" })
            button.AddThemeColorOverride(colour, ink);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        button.AddThemeColorOverride("icon_normal_color", Colors.White);
    }

    /// <summary>A round icon button (the top bar of A, the bar of B, the round shortcuts of D).</summary>
    private static Button GridRoundIcon(string name, string glyph, string tip, Color fill, Color ink, Font font, float unit, float diameter = 52)
    {
        var button = new Button { Name = name, Text = glyph, TooltipText = tip, AccessibilityName = tip, FocusMode = FocusModeEnum.All };
        PaintGridButton(button, fill, ink, 200, 0);
        button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(12, diameter * 0.42f * unit));
        button.CustomMinimumSize = new Vector2(diameter, diameter) * unit;
        return button;
    }

    /// <summary>A pill with text (the collection, the music playing).</summary>
    private static Button GridPillButton(string name, string text, string tip, Color fill, Color ink, Font font, float unit, float height = 52)
    {
        var button = new Button { Name = name, Text = text, TooltipText = tip, AccessibilityName = tip, FocusMode = FocusModeEnum.All };
        PaintGridButton(button, fill, ink, 200, (int)(20 * unit));
        button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(12, 19 * unit));
        button.CustomMinimumSize = new Vector2(0, height * unit);
        return button;
    }

    /// <summary>The profile picture as a round button: it opens the universal menu.</summary>
    private static Button GridAvatarButton(string name, Texture2D? picture, string tip, Color ring, float unit, float diameter = 52)
    {
        var button = new Button { Name = name, Icon = picture, ExpandIcon = true, TooltipText = tip, AccessibilityName = tip, FocusMode = FocusModeEnum.All,
            IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center };
        PaintGridButton(button, ring, Colors.White, 200, 3);
        button.AddThemeConstantOverride("icon_max_width", (int)((diameter - 6) * unit));
        button.CustomMinimumSize = new Vector2(diameter, diameter) * unit;
        if (picture is null)
            button.Text = "☺";
        return button;
    }

    /// <summary>An item of the side rail of C: the glyph over a small word, white on the dark rail.</summary>
    private static Button GridRailButton(string name, string glyph, string caption, Font font, float unit, bool active = false)
    {
        var button = new Button { Name = name, TooltipText = caption, AccessibilityName = caption, FocusMode = FocusModeEnum.All };
        PaintGridButton(button, active ? GridKit.Accent : new Color(1, 1, 1, 0), Colors.White, (int)(16 * unit), 4, new Color(1, 1, 1, 0.12f));
        button.CustomMinimumSize = new Vector2(84, 76) * unit;
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        button.AddChild(column);
        foreach (var (words, size) in new[] { (glyph, 28f), (caption, 14f) })
        {
            var label = new Label { Text = words, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", font);
            label.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(10, size * unit));
            label.AddThemeColorOverride("font_color", Colors.White);
            column.AddChild(label);
        }
        return button;
    }

    /// <summary>Links a row or a column of buttons to each other and back to the library on its far side.</summary>
    private static void LinkGridButtons(IReadOnlyList<Control> buttons, Control library, bool vertical, GridSurface.Side libraryAt)
    {
        var shown = buttons.Where(button => button.Visible).ToList();
        for (int index = 0; index < shown.Count; index++)
        {
            var button = shown[index];
            var previous = shown[Math.Max(0, index - 1)];
            var next = shown[Math.Min(shown.Count - 1, index + 1)];
            var self = new NodePath(".");
            var toLibrary = button.GetPathTo(library);
            if (vertical)
            {
                button.FocusNeighborTop = button.GetPathTo(previous);
                button.FocusNeighborBottom = button.GetPathTo(next);
                button.FocusNeighborLeft = libraryAt == GridSurface.Side.Left ? toLibrary : self;
                button.FocusNeighborRight = libraryAt == GridSurface.Side.Right ? toLibrary : self;
            }
            else
            {
                button.FocusNeighborLeft = button.GetPathTo(previous);
                button.FocusNeighborRight = button.GetPathTo(next);
                button.FocusNeighborTop = libraryAt == GridSurface.Side.Up ? toLibrary : self;
                button.FocusNeighborBottom = libraryAt == GridSurface.Side.Down ? toLibrary : self;
            }
            button.FocusNext = button.GetPathTo(next);
            button.FocusPrevious = button.GetPathTo(previous);
        }
    }
}
