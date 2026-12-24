using Godot;

/// <summary>
/// The universal floating windows (R2): one look inspired by the PlayStation 5 whatever interface is underneath, a
/// rounded dark panel over the dimmed and blurred interface, sized to its content inside the window, with a fade in
/// (180 ms) and out (150 ms). Every window goes through the common window layer of R1 (order, focus, input).
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The parts of a universal window, for windows that need more than a title, a body and two buttons.</summary>
    private sealed record UniversalWindow(PopupPanel Dialog, VBoxContainer Frame, HBoxContainer Header, Label Title,
        ScrollContainer Scroll, VBoxContainer Body, HBoxContainer Actions, Button Apply, Button Cancel);

    private const string WindowMaximumMeta = "universal_maximum";
    /// <summary>A window that stands at the left side instead of the centre, so the scene behind it stays in view.</summary>
    private const string WindowSideMeta = "universal_side";
    private const string WindowSideRightMeta = "universal_side_right";
    /// <summary>A list that opens down from a button: where the button is.</summary>
    private const string WindowBelowMeta = "universal_below";
    private const string WindowTopRightMeta = "universal_top_right";
    /// <summary>A band along the whole right edge, as the PS3 options menu (the XMB's «Editar interfaz»).</summary>
    private const string WindowBandMeta = "universal_band";
    /// <summary>A band along the whole left edge (Personalizar Cuadrícula, 2026-12-20), the Grid in view at its right.</summary>
    private const string WindowBandLeftMeta = "universal_band_left";
    /// <summary>A window beside a rectangle on screen (the game options balloon beside the Grid's selected game).</summary>
    private const string WindowBesideMeta = "universal_beside";

    /// <param name="over">
    /// A window that stays open under this one (a secondary window, R1). Without it, a window opened while another is
    /// open nests over the active one, so the first keeps its state and Back returns to it (R2).
    /// </param>
    private (PopupPanel Dialog, VBoxContainer Body, Button Apply, Button Cancel) CreatePreferencesDialog(
        string name, string title, Control? opener, Window? over = null)
    {
        var window = CreateUniversalWindow(name, title, opener, over);
        return (window.Dialog, window.Body, window.Apply, window.Cancel);
    }

    private UniversalWindow CreateUniversalWindow(string name, string title, Control? opener, Window? over = null)
    {
        var dialog = new PopupPanel
        {
            Name = name, Exclusive = true, Transient = true, WrapControls = false, Transparent = true, TransparentBg = true,
            // Over a violet screen or window, the common windows take its colours.
            Theme = PrismHintsLook || _windowLayer.Active is { } front && _prismWindows.ContainsKey(front.GetInstanceId())
                ? NewPrism().Theme(Theme) : LauncherStyles.UniversalTheme(Theme, _display.HighContrast)
        };
        _windowLayer.Declare(dialog, opener);
        var bounds = new Control { Name = "Bounds" };
        var panel = new PanelContainer { Name = "Panel", ThemeTypeVariation = "UniversalPanel" };
        var margin = new MarginContainer { Name = "Margin" };
        int pad = Math.Max(16, (Theme?.DefaultFontSize ?? 16) + 4);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{edge}", pad);
        var frame = new VBoxContainer { Name = "Frame" };
        frame.AddThemeConstantOverride("separation", 12);
        var header = new HBoxContainer { Name = "Header" };
        header.AddThemeConstantOverride("separation", 14);
        var heading = new Label { Name = "Heading", Text = title, ThemeTypeVariation = "UniversalHeader", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        header.AddChild(heading);
        frame.AddChild(header);
        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            FollowFocus = true,
            FocusMode = FocusModeEnum.None
        };
        var body = new VBoxContainer { Name = "Body", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(body);
        frame.AddChild(scroll);

        var actions = new HBoxContainer { Name = "Actions", Alignment = BoxContainer.AlignmentMode.End };
        actions.AddThemeConstantOverride("separation", 10);
        var cancel = new Button { Name = "Cancel", Text = T("Cancelar", "Cancel") };
        var apply = new Button { Name = "Apply", Text = T("Aplicar", "Apply") };
        actions.AddChild(cancel);
        actions.AddChild(apply);
        frame.AddChild(actions);
        margin.AddChild(frame);
        panel.AddChild(margin);
        bounds.AddChild(panel);
        dialog.AddChild(bounds);
        over ??= _windowLayer.Active is { Visible: true } active && IsInstanceValid(active) && !active.IsQueuedForDeletion() ? active : null;
        if (over is not null && IsInstanceValid(over) && over.Visible)
            over.AddChild(dialog);
        else
            AddChild(dialog);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var parts = new UniversalWindow(dialog, frame, header, heading, scroll, body, actions, apply, cancel);
        _universalWindows[dialog.GetInstanceId()] = parts;

        cancel.Pressed += dialog.Hide;
        dialog.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel") && !body.FindChildren("*", "OptionButton", owned: false)
                .OfType<OptionButton>().Any(option => option.GetPopup().Visible))
            {
                dialog.SetInputAsHandled();
                if (LeaveFinish(dialog))
                    return;
                // A window can take Back for itself first (the resource manager leaves its preview).
                if (_windowBack.TryGetValue(dialog.GetInstanceId(), out var back) && back())
                    return;
                dialog.Hide();
            }
        };
        dialog.AboutToPopup += () => FadeWindowIn(bounds);
        dialog.PopupHide += () =>
        {
            _universalWindows.Remove(dialog.GetInstanceId());
            _windowBack.Remove(dialog.GetInstanceId());
            LeaveAfterimage(dialog, bounds);
            dialog.QueueFree();
            // The common layer validates the opener: a row, a hidden or a freed control hands the focus elsewhere.
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                RestoreFocus(opener);
        };
        return parts;
    }

    /// <summary>
    /// Live preview for the options of an interface (instrucción del usuario, 2026-12-12): every change of a choice, a
    /// box, a slider or a colour in <paramref name="body"/> is shown at once with <paramref name="preview"/>; closing
    /// the window without Apply puts things back with <paramref name="revert"/>. Text fields (image paths) apply with
    /// Apply as before. Call it once the fields are built, before the window opens. Returns the way to keep the changes
    /// for other buttons that save and close (a preset, a restore).
    /// </summary>
    private Action LivePreview(PopupPanel dialog, Control body, Button apply, Action preview, Action revert)
    {
        bool applied = false, previewed = false, pending = false;
        apply.Pressed += () => applied = true;
        void Schedule()
        {
            if (pending)
                return;
            pending = true;
            Callable.From(() =>
            {
                pending = false;
                if (!IsInstanceValid(dialog) || !dialog.Visible || applied)
                    return;
                try
                {
                    preview();
                    previewed = true;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    GD.Print($"Live preview skipped: {error.GetType().Name}");
                }
            }).CallDeferred();
        }
        void Watch(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                switch (child)
                {
                    case OptionButton option:
                        option.ItemSelected += _ => Schedule();
                        break;
                    case ColorPickerButton picker:
                        picker.ColorChanged += _ => Schedule();
                        break;
                    case BaseButton { ToggleMode: true } toggle:
                        toggle.Toggled += _ => Schedule();
                        break;
                    case Godot.Range range:
                        range.ValueChanged += _ => Schedule();
                        break;
                }
                Watch(child);
            }
        }
        Watch(body);
        // Apply's own handler runs first and closes the window: the check waits until it has finished.
        dialog.PopupHide += () => Callable.From(() =>
        {
            if (!applied && previewed)
                revert();
        }).CallDeferred();
        return () => applied = true;
    }

    private readonly Dictionary<ulong, UniversalWindow> _universalWindows = [];
    private readonly Dictionary<ulong, Func<bool>> _windowBack = [];
    private const string WindowFullMeta = "universal_full";

    /// <summary>A universal window that covers the whole launcher window (the resource manager, R7).</summary>
    private void OpenFullScreenWindow(PopupPanel dialog, Control initialFocus)
    {
        dialog.SetMeta(WindowFullMeta, true);
        // Not a popup for Godot: its own Back would close it before the window can leave its preview first.
        // The universal Back of CreateUniversalWindow closes it; nothing lies outside it to click.
        dialog.PopupWindow = false;
        dialog.PopupOnParent(new Rect2I(Vector2I.Zero, GetWindow().Size));
        initialFocus.GrabFocus();
        // As with the other windows, the size given to the popup is settled once it is shown.
        Callable.From(() => FitWindow(dialog)).CallDeferred();
        GetTree().CreateTimer(0.05).Timeout += () => FitWindow(dialog);
    }

    private void OpenPreferencesDialog(PopupPanel dialog, Vector2I maximum, Control initialFocus)
    {
        dialog.SetMeta(WindowMaximumMeta, maximum);
        var viewport = GetWindow().Size;
        var size = new Vector2I(Mathf.Clamp(viewport.X - 24, 1, maximum.X), Mathf.Clamp(viewport.Y - 24, 1, maximum.Y));
        if (dialog.HasMeta(WindowBandMeta) || dialog.HasMeta(WindowBandLeftMeta))
            size.Y = viewport.Y;
        dialog.PopupOnParent(new Rect2I(PreferencesOrigin(dialog, viewport - size, size), size));
        initialFocus.GrabFocus();
        // The size of wrapped text is known once laid out at the final width: the window then shrinks to its content.
        Callable.From(() => FitWindow(dialog)).CallDeferred();
        GetTree().CreateTimer(0.05).Timeout += () => FitWindow(dialog);
    }

    /// <summary>
    /// Sizes a universal window to its content within its maximum and the window of the launcher, centred: few options
    /// make a small window, long contents scroll. Called again when the launcher window changes size.
    /// </summary>
    private void FitWindow(PopupPanel dialog)
    {
        if (!IsInstanceValid(dialog) || !dialog.Visible || !_universalWindows.TryGetValue(dialog.GetInstanceId(), out var parts))
            return;
        if (dialog.HasMeta(WindowFullMeta))
        {
            if (dialog.Size != GetWindow().Size || dialog.Position != Vector2I.Zero)
            {
                dialog.Size = GetWindow().Size;
                dialog.Position = Vector2I.Zero;
            }
            return;
        }
        var maximum = dialog.HasMeta(WindowMaximumMeta) ? dialog.GetMeta(WindowMaximumMeta).AsVector2I() : dialog.Size;
        var viewport = GetWindow().Size;
        int width = Mathf.Clamp(viewport.X - 24, 1, Math.Max(maximum.X, ScaledWidth(maximum.X)));
        float chrome = dialog.Size.Y - parts.Scroll.Size.Y;
        float needed = chrome + parts.Body.GetCombinedMinimumSize().Y;
        int height = Mathf.Clamp((int)Math.Ceiling(needed), 1, Math.Min(viewport.Y - 24, Math.Max(maximum.Y, (int)chrome + 60)));
        if (dialog.HasMeta(WindowBandMeta) || dialog.HasMeta(WindowBandLeftMeta))
            height = viewport.Y;
        var size = new Vector2I(width, height);
        var position = PreferencesOrigin(dialog, viewport - size, size);
        if (dialog.Size != size || dialog.Position != position)
        {
            dialog.Size = size;
            dialog.Position = position;
        }
    }

    /// <summary>The first control inside <paramref name="body"/> that takes the focus, whether or not its window is open yet.</summary>
    private static Control? FirstOption(Control body)
    {
        foreach (var child in body.GetChildren().OfType<Control>().Where(child => child.Visible))
            if ((child is not ScrollContainer && child.FocusMode == FocusModeEnum.All ? child : FirstOption(child)) is { } found)
                return found;
        return null;
    }

    private static Vector2I PreferencesOrigin(Window dialog, Vector2I space, Vector2I size = default)
    {
        if (dialog.HasMeta(WindowBandMeta))
            return new Vector2I(Math.Max(0, space.X), 0);
        if (dialog.HasMeta(WindowBandLeftMeta))
            return Vector2I.Zero;
        if (dialog.HasMeta(WindowBesideMeta))
        {
            // At the right of the item, or at its left when there is no room; level with it, inside the window.
            var item = dialog.GetMeta(WindowBesideMeta).AsRect2();
            var viewport = space + size;
            float x = item.End.X + 18;
            if (x + size.X > viewport.X - 12)
                x = item.Position.X - size.X - 18;
            float y = item.GetCenter().Y - size.Y / 2f;
            return new Vector2I(Mathf.Clamp((int)x, 12, Math.Max(12, space.X - 12)), Mathf.Clamp((int)y, 12, Math.Max(12, space.Y - 12)));
        }
        if (dialog.HasMeta(WindowBelowMeta))
        {
            var button = dialog.GetMeta(WindowBelowMeta).AsRect2();
            return new Vector2I(Mathf.Clamp((int)button.Position.X, 0, Math.Max(0, space.X)), Mathf.Clamp((int)button.End.Y + 10, 0, Math.Max(0, space.Y)));
        }
        if (dialog.HasMeta(WindowTopRightMeta))
            return new Vector2I(Math.Max(0, space.X - 24), Mathf.Clamp(space.Y, 0, 24));
        if (dialog.HasMeta(WindowSideMeta))
            return new Vector2I(Mathf.Clamp(space.X, 0, 24), space.Y / 2);
        if (dialog.HasMeta(WindowSideRightMeta))
            return new Vector2I(Math.Max(0, space.X - 24), space.Y / 2);
        return space / 2;
    }

    /// <summary>Widths given for the reference text size grow with larger text, so nothing is cut at 4K or large text.</summary>
    private int ScaledWidth(int width)
    {
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        return (int)Math.Round(width * Math.Max(1f, font / 16f));
    }

    /// <summary>Keeps the open universal windows centred and inside the launcher window when it changes size.</summary>
    private void FitOpenWindows()
    {
        foreach (var parts in _universalWindows.Values.ToArray())
            FitWindow(parts.Dialog);
        LayoutUniversalMenu();
    }

    private void FadeWindowIn(Control content)
    {
        double seconds = UniversalMotion.Scaled(UniversalMotion.WindowOpen, _display.ReduceMotion);
        if (seconds <= 0)
        {
            content.Modulate = Colors.White;
            return;
        }
        content.Modulate = new Color(1, 1, 1, 0);
        content.CreateTween().TweenProperty(content, "modulate:a", 1f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    /// <summary>
    /// A closed window fades out (150 ms): its content moves, untouchable, to a layer above the interface where it
    /// fades and is freed. The window itself is already gone, so the focus and the input are back at once.
    /// </summary>
    private void LeaveAfterimage(Window dialog, Control content)
    {
        double seconds = UniversalMotion.Scaled(UniversalMotion.WindowClose, _display.ReduceMotion);
        if (seconds <= 0 || !IsInsideTree() || !IsInstanceValid(content) || content.GetParent() != dialog || _afterimages is null)
            return;
        // A live scene (a 3D preview, a video) or an inner window is not moved: it would leave and enter the tree again
        // and its own clean-up would run twice. Those windows just close at once.
        if (content.FindChildren("*", "SubViewportContainer", owned: false).Count > 0 || content.FindChildren("*", "Window", owned: false)
                .OfType<Window>().Any(window => window is not PopupMenu))
            return;
        var ghost = new Control
        {
            Name = "WindowAfterimage", MouseFilter = MouseFilterEnum.Ignore, ProcessMode = ProcessModeEnum.Disabled,
            Theme = dialog.Theme, Position = dialog.Position, Size = dialog.Size, FocusMode = FocusModeEnum.None
        };
        dialog.RemoveChild(content);
        foreach (var control in content.FindChildren("*", "Control", owned: false).OfType<Control>().Prepend(content))
        {
            control.MouseFilter = MouseFilterEnum.Ignore;
            control.FocusMode = FocusModeEnum.None;
        }
        ghost.AddChild(content);
        _afterimages.AddChild(ghost);
        var tween = _afterimages.CreateTween();
        tween.TweenProperty(ghost, "modulate:a", 0f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(ghost.QueueFree));
    }

    private static void SetPreferencesFocus(Button apply, Button cancel, params Control[] fields)
    {
        Control[] route = [.. fields.Where(field => field is not BaseButton { Disabled: true }), .. new[] { cancel, apply }.Where(button => !button.Disabled)];
        // Coming down to the window's buttons selects Apply, as before.
        SetFocusCycle(route, apply.Disabled ? cancel : apply);
    }

    /// <summary>One visual row of a focus route: the controls of one HBox, or of one row of a grid.</summary>
    private sealed record FocusRow(object Key, GridContainer? Grid, List<(Control Control, int Order)> Items)
    {
        /// <summary>The control of this row that comes first in the route: where a row is entered from a lone control.</summary>
        public Control First { get; set; } = null!;
    }

    /// <summary>
    /// The controller's route through a window, as the controls are laid out: left and right move along a row (round
    /// a row of buttons; in a grid, on to the next row, in reading order), up and down move to the row above or below,
    /// to the same column in a grid and to the nearest place in other rows, round from the last row to the first.
    /// <paramref name="entry"/>, when given, is selected when a row containing it is entered from another row (Apply
    /// among the window's buttons). Tab goes through the route in reading order.
    /// </summary>
    private static void SetFocusCycle(IReadOnlyList<Control> route, Control? entry = null)
    {
        if (route.Count == 0)
            return;
        // A universal window's buttons are entered through Apply, as everywhere else.
        entry ??= route.FirstOrDefault(control => control is Button { Disabled: false } apply && apply.Name == "Apply"
            && apply.GetParent()?.Name == "Actions");
        for (int index = 0; index < route.Count; index++)
        {
            var element = route[index];
            element.FocusPrevious = element.GetPathTo(route[(index + route.Count - 1) % route.Count]);
            element.FocusNext = element.GetPathTo(route[(index + 1) % route.Count]);
        }

        var rows = new List<FocusRow>();
        foreach (var element in route)
        {
            var (key, grid, order) = FocusRowOf(element);
            var row = rows.FirstOrDefault(candidate => Equals(candidate.Key, key));
            if (row is null)
                rows.Add(row = new FocusRow(key, grid, []) { First = element });
            row.Items.Add((element, order));
        }
        // A field beside a route button (the path beside Browse…) is part of its row, so the row is whole.
        foreach (var row in rows.Where(row => row.Key is HBoxContainer or HFlowContainer))
            foreach (var sibling in ((Node)row.Key).GetChildren().OfType<Control>())
                if (sibling.Visible && sibling.FocusMode == FocusModeEnum.All && row.Items.All(item => item.Control != sibling) && !route.Contains(sibling))
                    row.Items.Add((sibling, sibling.GetIndex()));
        foreach (var row in rows)
            row.Items.Sort((first, second) => first.Order.CompareTo(second.Order));
        WireFocusRows(rows, entry);
    }

    /// <summary>
    /// The same route for controls whose rows the containers do not show (cards side by side, each a column): the rows
    /// are given in order, each from left to right; hidden controls and empty rows are left out (a disabled button
    /// keeps its place, as it may be enabled later).
    /// </summary>
    private static void SetFocusRows(Control? entry, params IEnumerable<Control?>[] rows)
    {
        var given = rows.Select(row => row.OfType<Control>().Where(control => control.Visible).ToList())
            .Where(row => row.Count > 0).ToList();
        var route = given.SelectMany(row => row).ToList();
        if (route.Count == 0)
            return;
        for (int index = 0; index < route.Count; index++)
        {
            route[index].FocusPrevious = route[index].GetPathTo(route[(index + route.Count - 1) % route.Count]);
            route[index].FocusNext = route[index].GetPathTo(route[(index + 1) % route.Count]);
        }
        WireFocusRows(given.Select(row => new FocusRow(new object(), null, row.Select((control, index) => (control, index)).ToList()) { First = row[0] }).ToList(),
            entry);
    }

    private static void WireFocusRows(List<FocusRow> rows, Control? entry)
    {
        var gridOrder = rows.Where(row => row.Grid is not null).GroupBy(row => row.Grid!)
            .ToDictionary(group => group.Key, group => group.SelectMany(row => row.Items.Select(item => item.Control)).ToList());

        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var above = rows[(r + rows.Count - 1) % rows.Count];
            var below = rows[(r + 1) % rows.Count];
            for (int i = 0; i < row.Items.Count; i++)
            {
                var element = row.Items[i].Control;
                Control left, right;
                if (row.Grid is { } grid)
                {
                    var sequence = gridOrder[grid];
                    int at = sequence.IndexOf(element);
                    left = sequence[Math.Max(at - 1, 0)];
                    right = sequence[Math.Min(at + 1, sequence.Count - 1)];
                }
                else
                {
                    left = row.Items[(i + row.Items.Count - 1) % row.Items.Count].Control;
                    right = row.Items[(i + 1) % row.Items.Count].Control;
                }
                element.FocusNeighborLeft = element.GetPathTo(left);
                element.FocusNeighborRight = element.GetPathTo(right);
                element.FocusNeighborTop = element.GetPathTo(rows.Count == 1 ? element : RowTarget(row, i, above, entry));
                element.FocusNeighborBottom = element.GetPathTo(rows.Count == 1 ? element : RowTarget(row, i, below, entry));
            }
        }
    }

    /// <summary>Where up or down from the <paramref name="index"/>th control of <paramref name="from"/> lands in <paramref name="to"/>.</summary>
    private static Control RowTarget(FocusRow from, int index, FocusRow to, Control? entry)
    {
        var items = to.Items;
        if (from.Grid is not null && from.Grid == to.Grid)
            return items[Math.Min(index, items.Count - 1)].Control;
        if (entry is not null && items.Any(item => item.Control == entry))
            return entry;
        if (items.Count == 1 || from.Items.Count == 1)
            return to.First;
        return items[(int)Math.Round(index * (items.Count - 1) / (double)(from.Items.Count - 1))].Control;
    }

    /// <summary>
    /// The row a control belongs to: the HBox that holds it, or its row in a grid. A control in a vertical list (or on
    /// its own) is a row by itself.
    /// </summary>
    private static (object Key, GridContainer? Grid, int Order) FocusRowOf(Control control)
    {
        Node child = control;
        for (var parent = control.GetParent(); parent is not null and not Window; child = parent, parent = parent.GetParent())
        {
            switch (parent)
            {
                case GridContainer grid:
                    int index = 0;
                    foreach (var sibling in grid.GetChildren())
                    {
                        if (sibling == child)
                            break;
                        if (sibling is Control { Visible: true })
                            index++;
                    }
                    return ((grid, index / Math.Max(grid.Columns, 1)), grid, index);
                case HBoxContainer or HFlowContainer:
                    return (parent, null, child.GetIndex());
                case VBoxContainer or VFlowContainer or ScrollContainer:
                    return (control, null, 0);
            }
        }
        return (control, null, 0);
    }

    // --- Backdrop -------------------------------------------------------------------------------------------------

    private CanvasLayer? _backdropLayer;
    private UniversalBackdrop? _backdrop;
    private CanvasLayer? _afterimages;
    private CanvasLayer? _hintLayer;
    private bool _backdropShown;

    /// <summary>On a window: the part of the interface left sharp behind it, and its corners.</summary>
    private const string WindowKeepMeta = "window_keep", WindowKeepRadiusMeta = "window_keep_radius";

    private static void KeepSelection(Window dialog, InterfaceContext context)
    {
        if (context.SelectionRect?.Invoke() is not { } kept)
            return;
        dialog.SetMeta(WindowKeepMeta, kept.Rect);
        dialog.SetMeta(WindowKeepRadiusMeta, kept.Radius);
    }

    /// <summary>
    /// Windows that preview their changes on the interface keep it visible: only a light dimming, no blur, while they
    /// are the active window. The «Editar interfaz» panels and their colour window are marked live by themselves.
    /// </summary>
    private static readonly HashSet<string> LiveWindows =
    [
        "XmbGamePresentation", "AppearancePreview", "InterfacePreview", "VinylColor"
    ];

    private void InitializeBackdrop()
    {
        // Above the interfaces and the video player (40), below the windows, which the engine draws above every layer.
        _backdropLayer = new CanvasLayer { Name = "UniversalBackdropLayer", Layer = 45 };
        AddChild(_backdropLayer);
        _backdrop = new UniversalBackdrop();
        _backdropLayer.AddChild(_backdrop);
        _backdrop.Clicked += () =>
        {
            if (_menu is { } menu && _windowLayer.Active == menu.Dialog)
                CloseUniversalMenu();
        };
        _afterimages = new CanvasLayer { Name = "WindowAfterimages", Layer = 47 };
        AddChild(_afterimages);
        GetViewport().SizeChanged += FitOpenWindows;
    }

    /// <summary>The backdrop follows the windows: one blur for any number of nested windows.</summary>
    private void UpdateBackdrop()
    {
        if (_backdrop is null)
            return;
        var active = _windowLayer.Active;
        bool menu = _menu is { } open && active == open.Dialog;
        bool shown = BackdropWanted(active);
        double seconds = UniversalMotion.Scaled(shown ? menu ? UniversalMotion.MenuOpen : UniversalMotion.WindowOpen
            : UniversalMotion.WindowClose, _display.ReduceMotion);
        // The game whose options are open stays sharp, also under the windows opened from them.
        if (shown)
        {
            var kept = _windowLayer.Windows.LastOrDefault(window => window.Visible && window.HasMeta(WindowKeepMeta));
            _backdrop.KeepSharp(kept is null || active != kept ? null : kept.GetMeta(WindowKeepMeta).AsRect2(),
                kept?.GetMeta(WindowKeepRadiusMeta).AsSingle() ?? 0);
        }
        if (shown != _backdropShown)
        {
            _backdropShown = shown;
            _backdrop.FadeTo(shown, seconds, _display.HighContrast);
        }
        // The hints stay readable above the blur while a window is open; the menu shows its own.
        if (_hintLayer is not null)
            _hintLayer.Layer = active is not null ? 46 : 5;
        _hintBar.Visible = !menu;
        UpdateWindowStack(active);
        FitHints();
    }

    /// <summary>
    /// Dimmed and blurred while a window is open, except the violet ones (they darken the screen themselves), a live preview and the side menu on its way out (it fades the
    /// backdrop itself as it slides away, and must not bring it back).
    /// </summary>
    private bool BackdropWanted(Window? active) =>
        active is not null && (!_prismWindows.ContainsKey(active.GetInstanceId()) || active.HasMeta(PrismBlurMeta)) && !LiveWindows.Contains(active.Name) && !active.HasMeta(WindowLiveMeta) && !(_menu is { Closing: true } closing && active == closing.Dialog);

    /// <summary>
    /// The backdrop is updated when a window shows or hides; a window can also leave with the screen it belonged to
    /// (freed, never hidden), and then nothing would take the dimming and the blur away. Checked every frame.
    /// </summary>
    private void SyncBackdrop()
    {
        if (_backdrop is null)
            return;
        var active = _windowLayer.Active;
        if (BackdropWanted(active) != _backdropShown || _hintLayer is not null && (_hintLayer.Layer == 46) != (active is not null))
            UpdateBackdrop();
    }

    /// <summary>The selection a window had when another opened over it, to give back when it is on top again.</summary>
    private readonly Dictionary<ulong, Control> _heldFocus = [];

    private const float InactiveWindowShade = 0.5f;

    /// <summary>
    /// Only the active window looks active (R2): the windows under it are dimmed and show no selection, and the
    /// side menu hides its control hints while a window over it has the controls. The control each one had selected
    /// is kept and selected again when it is on top once more.
    /// </summary>
    private void UpdateWindowStack(Window? active)
    {
        foreach (var window in _windowLayer.Windows)
        {
            bool on = window == active;
            foreach (var content in window.GetChildren().OfType<Control>())
            {
                float shade = on ? 1f : InactiveWindowShade;
                content.Modulate = new Color(shade, shade, shade, content.Modulate.A);
            }
            if (_menu is { } menu && window == menu.Dialog && IsInstanceValid(menu.Hints))
                menu.Hints.Visible = on;
            if (!on && window.GuiGetFocusOwner() is { } focused && window.IsAncestorOf(focused))
            {
                _heldFocus[window.GetInstanceId()] = focused;
                focused.ReleaseFocus();
            }
        }
        foreach (ulong id in _heldFocus.Keys.ToArray())
            if (!IsInstanceIdValid(id) || InstanceFromId(id) is not Window { Visible: true })
                _heldFocus.Remove(id);
    }

    /// <summary>The control <paramref name="window"/> had selected before another window covered it, if it still can take the focus.</summary>
    private Control? HeldFocus(Window window) =>
        _heldFocus.Remove(window.GetInstanceId(), out var held) && WindowLayer.CanTakeFocus(held) ? held : null;
}
