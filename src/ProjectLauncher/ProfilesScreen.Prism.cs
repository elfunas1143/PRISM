using Godot;
using ProjectLauncher.Core;

/// <summary>What the violet screens of PRISM share: their board, their windows and their control hints.</summary>
public partial class ProfilesScreen
{
    private const string PrismMeta = "prism_screen";
    /// <summary>The pieces of the violet screen on show; the hints take its look while it is the one in front.</summary>
    private PrismUi? _prism;
    /// <summary>The size of the hints of that screen, in units of its board.</summary>
    private float _prismHintSize = 17, _prismHintBottom = 32;
    /// <summary>The hints of a screen that is not an interface, when they are not just Confirm and Back.</summary>
    private Func<List<ControlHint>>? _screenHints;
    private Func<bool>? _screenShortcut;
    private readonly Dictionary<ulong, PrismUi> _prismWindows = [];

    private PrismUi NewPrism() => new(GetViewportRect().Size, _display.TextPercent, _display.HighContrast, _display.ReduceMotion);

    /// <summary>The open inspection shows its hints in its own violet, over any interface.</summary>
    private bool InspectionHintsLook => _inspection is not null && _inspectionPrism is not null;
    private bool PrismHintsLook => _prism is not null && _interfaceBrowser is { } screen && IsInstanceValid(screen) && screen.HasMeta(PrismMeta);

    /// <summary>Starts a violet screen in place of the one on show. What it holds goes on the board.</summary>
    /// <param name="active">The profile whose language and appearance it takes; null keeps the ones in use.</param>
    private (PrismUi Ui, Control Board) BeginPrism(string name, Action? back, float hintSize = 17, LauncherProfile? active = null, float hintBottom = 32)
    {
        if (active is not null)
        {
            _language = active.Settings.Language;
            ApplyAppearance(active.Settings.Display);
        }
        ClearScreen();
        _settingsView = null;
        _interfaceShortcut = active is not null;
        _back = back;
        _form.Hide();
        var ui = _prism = NewPrism();
        (_prismHintSize, _prismHintBottom) = (hintSize, hintBottom);
        _style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        RenderingServer.SetDefaultClearColor(ui.Back);
        var screen = new VBoxContainer { Name = name, Theme = ui.Theme(Theme) };
        screen.SetMeta(PrismMeta, true);
        _interfaceBrowser = screen;
        AddChild(screen);
        var stage = new PrismStage(ui);
        screen.AddChild(stage);
        RefreshFormSize();
        return (ui, stage.Board);
    }

    /// <summary>
    /// A violet screen over the one on show. It is a universal window (its Back, its place in the layers and the return
    /// of the focus are the common ones) whose frame is replaced by the board.
    /// </summary>
    private (UniversalWindow Window, PrismUi Ui, Control Board) CreatePrismWindow(string name, string title, Control? opener, Window? over = null, Color? back = null)
    {
        var window = CreateUniversalWindow(name, title, opener, over);
        var ui = NewPrism();
        var dialog = window.Dialog;
        dialog.Theme = ui.Theme(Theme);
        var bounds = dialog.GetNode<Control>("Bounds");
        bounds.GetNode<Control>("Panel").Visible = false;
        var stage = new PrismStage(ui, back);
        bounds.AddChild(stage);
        stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ulong id = dialog.GetInstanceId();
        _prismWindows[id] = ui;
        dialog.TreeExiting += () =>
        {
            _prismWindows.Remove(id);
            _windowHints.Remove(id);
            _windowHintRows.Remove(id);
        };
        return (window, ui, stage.Board);
    }

    /// <summary>
    /// A window in a violet box over a darkened screen (add a game, order and filters, search for videos…), of the size
    /// given on the board; a height of zero is the one of its content. The box holds a column with the gap of the canvas.
    /// </summary>
    private (UniversalWindow Window, PrismUi Ui, VBoxContainer Column) CreatePrismBox(string name, string title, Control? opener, float width, float height, Window? over = null,
        bool heading = true)
    {
        var (window, ui, board) = CreatePrismWindow(name, title, opener, over, _display.HighContrast ? new Color(0, 0, 0, 0.88f) : new Color(9 / 255f, 7 / 255f, 18 / 255f, 0.82f));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = ui.Panel(ui.Window, 26, 2, ui.Stroke, 40, 32);
        box.Name = "Box";
        box.MouseFilter = MouseFilterEnum.Stop;
        box.CustomMinimumSize = ui.V(width, height);
        center.AddChild(box);
        var column = ui.Column(24, "BoxColumn");
        box.AddChild(column);
        if (heading)
            column.AddChild(ui.Label(title, 36, 700, line: 46, wrap: true, name: "BoxTitle"));
        return (window, ui, column);
    }

    /// <summary>A violet window that lets the interface show through, blurred.</summary>
    private const string PrismBlurMeta = "prism_blur";
    /// <summary>A window that takes the place of a screen: the library's own, the videos', the soundtracks'.</summary>
    private const string PrismPageMeta = "prism_page";

    /// <summary>
    /// Opens a violet box as a page over the screen on show. Closing it runs <paramref name="closed"/> once, unless the
    /// screen under it was replaced in the meantime (a game launched, the profile changed).
    /// </summary>
    private void OpenPrismPage(UniversalWindow window, Control focus, Action? closed)
    {
        var under = _interfaceBrowser;
        window.Dialog.SetMeta(PrismPageMeta, true);
        window.Dialog.PopupHide += () => Callable.From(() =>
        {
            if (_interfaceBrowser == under && IsInsideTree())
                closed?.Invoke();
        }).CallDeferred();
        OpenFullScreenWindow(window.Dialog, focus);
    }

    /// <summary>A scroll area as tall as what it holds, up to a height; what is longer scrolls.</summary>
    private static Control FitScroll(PrismUi ui, ScrollContainer scroll, Control content, float maximum)
    {
        var inset = ui.Inset(content, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        scroll.SizeFlagsVertical = SizeFlags.Fill;
        void Fit() => scroll.CustomMinimumSize = new Vector2(0, Math.Min(ui.Px(maximum), inset.GetCombinedMinimumSize().Y));
        inset.MinimumSizeChanged += Fit;
        Fit();
        var room = ScrollRoom(ui, scroll);
        room.SizeFlagsVertical = SizeFlags.Fill;
        return room;
    }

    /// <summary>A row of choices under its caption; they go on to the next line when they do not fit.</summary>
    private static (VBoxContainer Group, HFlowContainer Flow) ChipGroup(PrismUi ui, string caption, string name)
    {
        var group = ui.Column(10);
        group.AddChild(ui.Label(caption, 20, 700, ui.Soft, 28));
        var flow = new HFlowContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("h_separation", ui.Pi(8));
        flow.AddThemeConstantOverride("v_separation", ui.Pi(8));
        group.AddChild(flow);
        return (group, flow);
    }

    /// <summary>The picture of a game in a violet screen: its cover, or the faces of the prism until it arrives.</summary>
    private PrismPicture GamePicture(PrismUi ui, long game, float width, float height, float radius, int pixels, ResourceKind[]? kinds = null)
    {
        var picture = new PrismPicture(ui, null, width, height, radius, ui.PanelMid) { Name = "Picture", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        RequestGameArt(null, game, kinds ?? [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], pixels, (texture, _) =>
        {
            if (!IsInstanceValid(picture))
                return;
            picture.Show(texture ?? UniversalIcons.Get("controller", 64));
            picture.Fit = texture is null;
        });
        return picture;
    }

    /// <summary>The hints of a violet window, kept in the row given.</summary>
    private void PrismWindowHints(PopupPanel dialog, HBoxContainer row, Func<string, string, List<ControlHint>> hints)
    {
        ulong id = dialog.GetInstanceId();
        _windowHintRows[id] = row;
        _windowHints[id] = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            return hints(controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc");
        };
    }

    private HBoxContainer PrismHintRow(PrismUi ui, string name)
    {
        var row = ui.Row(25, name);
        row.Alignment = BoxContainer.AlignmentMode.End;
        return row;
    }

    /// <summary>The key of a pair of buttons that go back and forward: the shoulders of the controller, or two keys.</summary>
    private string PairKeys(string first, string second) => _lastInput == InputKind.Controller
        ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, CurrentSymbols())}|{LauncherInput.ButtonName(JoyButton.RightShoulder, CurrentSymbols())}" : $"{first}|{second}";

    /// <summary>−1, 1 or 0: whether an input goes to the previous or the next group of a violet screen.</summary>
    private static int PairStep(InputEvent input, bool letters = true, bool held = false) => input switch
    {
        InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pageup } => -1,
        InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pagedown } => 1,
        InputEventKey { Pressed: true, Keycode: Key.Q } key when letters && (held || !key.Echo) => -1,
        InputEventKey { Pressed: true, Keycode: Key.E } key when letters && (held || !key.Echo) => 1,
        _ => 0
    };

    /// <summary>
    /// A scroll area cuts the ring of the selection at its edges, so it reaches a little further than its column; what
    /// it holds leaves that much room inside.
    /// </summary>
    private static MarginContainer ScrollRoom(PrismUi ui, ScrollContainer scroll)
    {
        var room = ui.Inset(scroll, -6, 0, -6, 0);
        room.SizeFlagsVertical = SizeFlags.ExpandFill;
        room.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return room;
    }

    private static void SetWide(Control control)
    {
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        control.SizeFlagsStretchRatio = 1;
    }

    /// <summary>Links controls in a line, left to right or top to bottom; the ends stay unless <paramref name="around"/>.</summary>
    private static void LinkFocus(IReadOnlyList<Control> controls, bool vertical, bool around = false)
    {
        for (int index = 0; index < controls.Count; index++)
        {
            int before = around ? (index + controls.Count - 1) % controls.Count : Math.Max(0, index - 1);
            int after = around ? (index + 1) % controls.Count : Math.Min(controls.Count - 1, index + 1);
            var (previous, next) = (controls[index].GetPathTo(controls[before]), controls[index].GetPathTo(controls[after]));
            if (vertical)
                (controls[index].FocusNeighborTop, controls[index].FocusNeighborBottom) = (previous, next);
            else
                (controls[index].FocusNeighborLeft, controls[index].FocusNeighborRight) = (previous, next);
        }
    }

    /// <summary>
    /// The directions by the lines the controls are drawn in, block after block: left and right along a line, up and down to
    /// the nearest of the next one; past the left end, <paramref name="aside"/>. Nothing leads out of the last lines.
    /// </summary>
    private static void LinkLines(Control? aside, params IEnumerable<Control>[] blocks)
    {
        var lines = new List<Control[]>();
        foreach (var block in blocks)
        {
            var shown = block.Where(control => IsInstanceValid(control) && control.IsVisibleInTree() && control.FocusMode == FocusModeEnum.All
                && control is not BaseButton { Disabled: true }).OrderBy(control => control.GlobalPosition.Y).ToList();
            while (shown.Count > 0)
            {
                float limit = shown[0].GlobalPosition.Y + shown[0].Size.Y * 0.5f;
                var line = shown.TakeWhile(control => control.GlobalPosition.Y < limit).ToList();
                shown.RemoveRange(0, line.Count);
                lines.Add([.. line.OrderBy(control => control.GlobalPosition.X)]);
            }
        }
        static float Middle(Control control) => control.GlobalPosition.X + control.Size.X / 2;
        static Control Nearest(Control[] line, Control to) => line.MinBy(control => Math.Abs(Middle(control) - Middle(to)))!;
        for (int at = 0; at < lines.Count; at++)
            for (int index = 0; index < lines[at].Length; index++)
            {
                var control = lines[at][index];
                control.FocusNeighborLeft = control.GetPathTo(index > 0 ? lines[at][index - 1] : aside ?? control);
                control.FocusNeighborRight = control.GetPathTo(lines[at][Math.Min(lines[at].Length - 1, index + 1)]);
                control.FocusNeighborTop = control.GetPathTo(at > 0 ? Nearest(lines[at - 1], control) : control);
                control.FocusNeighborBottom = control.GetPathTo(at < lines.Count - 1 ? Nearest(lines[at + 1], control) : control);
            }
    }

    /// <summary>The keys as small outlined boxes and their word, as on the canvas. A bar in the key separates two keys.</summary>
    private static HBoxContainer PrismHintItem(ControlHint hint, PrismUi ui, float size)
    {
        var item = ui.Row(size > 17 ? 10 : 9);
        item.TooltipText = hint.Text;
        item.MouseFilter = hint.Run is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        item.MouseDefaultCursorShape = hint.Run is null ? CursorShape.Arrow : CursorShape.PointingHand;
        var keys = ui.Row(size > 17 ? 10 : 9, "Keys");
        item.AddChild(keys);
        foreach (string text in hint.Key.Split('|'))
        {
            var box = ui.Panel(Colors.Transparent, 8, 1.5f, ui.Faint, size > 17 ? 9 : 8);
            box.CustomMinimumSize = new Vector2(size > 17 ? ui.Px(32) : 0, ui.Ph(size > 17 ? 32 : 28));
            box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            box.AddChild(ui.Label(text, size - 2, 500, align: HorizontalAlignment.Center));
            keys.AddChild(box);
        }
        item.AddChild(ui.Label(hint.Text, size, 400, ui.Faint));
        if (hint.Run is { } run)
            item.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    item.AcceptEvent();
                    run();
                }
            };
        return item;
    }
}
