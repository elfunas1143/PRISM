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

    /// <summary>The tab of distribution A (Recientes, Favoritos, Pendientes, Todos) and its change with LB and RB.</summary>
    private int _gridTab = 3;
    private Action<int>? _gridShoulders;
    private string _gridShouldersLabel = "";

    /// <summary>LB and RB over the Grid: the tabs in A, while no window is open.</summary>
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

    private static Label GridBarLabel(string text, Font font, float size, float unit, Color? ink = null)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(10, Mathf.Round(size * unit)));
        label.AddThemeColorOverride("font_color", ink ?? Colors.White);
        return label;
    }

    private static TextureRect GridBarIcon(string icon, float size, float unit, Color? tint = null) => new()
    {
        Texture = UniversalIcons.Get(icon, (int)Mathf.Round(size * unit)), MouseFilter = MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.KeepCentered,
        SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SelfModulate = tint ?? Colors.White
    };

    /// <summary>Two lines set close together: a name with its detail, or the time with the date.</summary>
    private static VBoxContainer GridBarLines(Label first, Label second, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        lines.AddThemeConstantOverride("separation", -(int)Mathf.Round(0.105f * (first.GetThemeFontSize("font_size") + second.GetThemeFontSize("font_size"))));
        first.HorizontalAlignment = second.HorizontalAlignment = align;
        lines.AddChild(first);
        lines.AddChild(second);
        return lines;
    }

    /// <summary>An icon button. With <paramref name="named"/> it opens to show its name while selected (A).</summary>
    private static GridBarButton GridIconButton(string name, string icon, string tip, Font font, float unit, float extent, float iconSize, float radius,
        Color fill, Color ink, Color? selected = null, Color? selectedInk = null, bool named = false, bool tipped = false, float lift = 0, bool shadow = false)
    {
        var button = new GridBarButton
        {
            Name = name, AccessibilityName = tip, TooltipText = tip, Unit = unit, Extent = extent, Radius = radius, Fill = fill, Ink = ink,
            SelectedFill = selected, SelectedInk = selectedInk, PadLeft = 16, PadRight = 20, Lift = lift, Shadow = shadow, Room = named ? 10 : tipped ? 6 : 0
        };
        button.Put(GridBarIcon(icon, iconSize, unit), inked: true);
        if (named)
            button.NameWhenSelected(GridBarLabel(tip, font, 18, unit));
        if (tipped)
            button.TipWhenSelected(GridBarLabel(tip, font, 17, unit));
        return button;
    }

    /// <summary>The profile picture cut as a circle inside its ring.</summary>
    private static Control GridAvatar(Texture2D? picture, float diameter, float unit, bool dark)
    {
        int side = (int)Mathf.Round(diameter * unit), ring = Math.Max(2, (int)Mathf.Round(3 * unit));
        var disc = new Panel { CustomMinimumSize = new Vector2(side, side), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var box = new StyleBoxFlat { BgColor = picture is null ? new Color("7a5bd0") : Colors.White, BorderColor = new Color(dark ? "8f7be0" : "b9a7f0"), AntiAliasing = true, CornerDetail = 20 };
        box.SetCornerRadiusAll(side / 2 + 1);
        box.SetBorderWidthAll(ring);
        disc.AddThemeStyleboxOverride("panel", box);
        int inner = picture is null ? (int)(side * 0.52f) : side - ring * 2;
        var face = new TextureRect
        {
            Texture = picture ?? UniversalIcons.Get("grid-user", inner), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Position = Vector2.One * ((side - inner) / 2f), Size = new Vector2(inner, inner)
        };
        if (picture is not null)
            face.Material = GridTile.MaskFor(face.Size, inner / 2);
        disc.AddChild(face);
        return disc;
    }

    private static GridBarButton GridAvatarButton(Texture2D? picture, string tip, float diameter, float unit, bool dark)
    {
        var button = new GridBarButton { Name = "GridProfileButton", AccessibilityName = tip, TooltipText = tip, Unit = unit, Extent = diameter, Radius = diameter / 2 };
        button.Put(GridAvatar(picture, diameter, unit, dark));
        return button;
    }

    /// <summary>The cover of the album that plays, or a note on red.</summary>
    private Control GridSongCover(float side, float radius, float unit)
    {
        var size = Vector2.One * Mathf.Round(side * unit);
        var plate = new Panel { CustomMinimumSize = size, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var picture = _music.Album is { } album && (album.Cover ?? album.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
        if (picture is null)
        {
            plate.AddThemeStyleboxOverride("panel", GridKit.Box(new Color("a3262c"), (int)(radius * unit), 0, null, 0));
            var note = GridBarIcon("grid-music", side * 0.55f, unit);
            note.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            plate.AddChild(note);
            return plate;
        }
        plate.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        plate.AddChild(new TextureRect
        {
            Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Size = size, Material = GridTile.MaskFor(size, radius * unit)
        });
        return plate;
    }

    /// <summary>The second line of the song: its album, or its artist.</summary>
    private string GridSongDetail() => _music.Album?.Title is { Length: > 0 } album ? album : _music.Track?.Artist ?? "";

    /// <summary>The colours of each shortcut in B and D: its ink and its soft plate.</summary>
    private static (Color Ink, Color Plate) GridShortcutColours(string icon)
    {
        var (ink, plate) = icon switch
        {
            "grid-search" => ("0f766b", "d8f3ee"), "grid-music" => ("c22f50", "ffe3ea"), "grid-video" => ("2f5bd8", "e0e9ff"),
            "grid-edit" => ("7443d6", "ece4ff"), "grid-collection" => ("9a5b00", "ffecc9"), _ => ("4c556e", "e6e9f2")
        };
        return (new Color(ink), new Color(plate));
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
