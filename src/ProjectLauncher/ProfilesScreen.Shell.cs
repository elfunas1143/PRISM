using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The shell shared by the three interfaces (R1): each interface fills the whole window with its own background and
/// style, with no shared toolbar; the universal shortcuts reach the selected game through the interface context; the
/// control hints follow the context; and every floating window goes through the common window layer, which holds the
/// interface underneath and gives the focus back when the window closes.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What the open interface offers the universal shortcuts, menus and hints.</summary>
    private sealed record InterfaceContext(
        LauncherProfile Profile,
        LauncherInterface Type,
        Control Surface,
        Func<GameEntry?> SelectedGame,
        Func<bool> CanInspect,
        Action? OpenDetails,
        Func<Action> ReturnToSelection)
    {
        /// <summary>Plays (or installs) the selected game the way the interface does it.</summary>
        public Action? Play { get; init; }

        /// <summary>The interface's own way to watch the selected game's videos (the Shelf television, the Grid player).</summary>
        public Action<Control>? Videos { get; init; }

        /// <summary>
        /// The interface's own actions now: the interface options (universal menu) and the organisation of the
        /// selected game (game options), from the control that opens them.
        /// </summary>
        public Func<Control, InterfaceActionSet>? InterfaceActions { get; init; }

        /// <summary>The interface's own «Editar interfaz» panel, opened over it from the universal menu (the Grid 2026-12-15, the Shelf and the XMB 2026-12-16).</summary>
        public Action<Control?>? EditInterface { get; init; }

        /// <summary>
        /// The same panel opened at a category: where it comes back to after one of its modes or windows (2026-12-17).
        /// </summary>
        public Action<string>? EditInterfaceAt { get; init; }

        /// <summary>The interface's own options menu for Y, when it has one (the XMB's PS3 side menu, R6).</summary>
        public Action<Control?>? Options { get; init; }

        /// <summary>True while the interface shows a player of its own (the XMB's PS3 player), so the mini player steps aside.</summary>
        public Func<bool>? HidesMiniPlayer { get; init; }

        /// <summary>The interface's own full-screen player for the mini player's last button (the XMB's PS3 player).</summary>
        public Action<Control>? FullPlayer { get; init; }
    }

    /// <summary>What an interface offers now: its own options, and the organisation of the selected game.</summary>
    private sealed record InterfaceActionSet(IReadOnlyList<(string Text, Action Run)> Interface, IReadOnlyList<(string Text, Action Run)> Game);

    private readonly WindowLayer _windowLayer = new();
    private InterfaceContext? _interface;

    /// <summary>Opens the interface's own options (layout, collections, room, waves): the options page of the universal menu.</summary>
    private Action<Control?>? _interfaceOptions;

    /// <summary>The style of what is on screen: the open interface's own, or the universal one.</summary>
    private LauncherStyle _style = LauncherStyles.For(StyleScope.Universal);

    /// <param name="type">The interface, for its own style; null for a full-window section with the universal style (music).</param>
    private VBoxContainer BeginInterface(LauncherProfile active, string name, LauncherInterface? type, StyleScope? scope = null)
    {
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        ClearScreen();
        // R12: an interface on screen means Settings was left; the screens of Settings return through ReturnToLauncher.
        _settingsView = null;
        if (type is not null)
        {
            _settingsReturn = null;
            _settingsExit = null;
        }
        _style = LauncherStyles.For(scope ?? (type is { } own ? LauncherStyles.ScopeOf(own) : StyleScope.Universal), active.Settings.Display.HighContrast);
        RenderingServer.SetDefaultClearColor(_style.Background);
        // R2: Back at the top level of an interface does nothing; the interfaces wrap it for their own levels.
        _back = () => { };
        _interfaceShortcut = true;
        _form.Hide();
        // The interface takes the whole window: no frame, no margins and no shared background around it.
        var browser = new VBoxContainer { Name = name, ClipContents = true };
        browser.AddThemeConstantOverride("separation", 0);
        var background = _style.Background;
        browser.Draw += () => browser.DrawRect(new Rect2(Vector2.Zero, browser.Size), background);
        _interfaceBrowser = browser;
        AddChild(browser);
        RefreshFormSize();
        RefreshInputHints();
        return browser;
    }

    /// <summary>Called by each interface once built, so the universal shortcuts reach its selection.</summary>
    private void RegisterInterface(InterfaceContext context)
    {
        _interface = context;
        _lastInterfaceType = context.Type;
        // An interface with a panel of its own (the Shelf and the XMB, 2026-12-16) opens it; the Grid sets its own menu.
        _interfaceOptions = context.EditInterface ?? (opener => ShowUniversalMenu(context.Profile, opener ?? context.Surface, "options"));
        // Y opens the options of the selected game; overlays (inspection, vinyl, player) replace it while they are open.
        // On anything else (a folder, a widget, an empty cell) it opens the interface's options in the universal menu.
        _viewOptions = opener =>
        {
            if (context.Options is { } own)
                own(opener);
            else if (context.SelectedGame() is { } game)
                ShowGameOptions(context, game, opener ?? context.Surface);
            else
                _interfaceOptions?.Invoke(opener ?? context.Surface);
        };
        RefreshInputHints();
    }

    /// <summary>Leaves the shell state of the previous screen; the universal style returns for other screens.</summary>
    private void ClearShell()
    {
        // The way back to the interface being left, with its selection, for screens that return to it.
        if (_interface is { } leaving && IsInstanceValid(leaving.Surface))
        {
            _lastInterfaceReturn = leaving.ReturnToSelection();
            _lastInterfaceType = leaving.Type;
        }
        // A menu left open over the interface being replaced goes with it (a screen opened from the menu closed it
        // already and keeps its way back).
        if (_menu is { } menu)
            FinishMenuClose(menu);
        _interface = null;
        _interfaceOptions = null;
        _gridHoldStart = null;
        _holdStartReady = null;
        _shelfEditState = null;
        _shelfFitDecoration = null;
        _gridHoldPending = false;
        _gridOpenWidgetEditor = null;
        _style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        RenderingServer.SetDefaultClearColor(_display.HighContrast ? Colors.Black : _style.Background);
    }

    /// <summary>The interface context while the interface itself is in front (not an inspection or a player).</summary>
    private InterfaceContext? FrontInterface() =>
        _interface is { } context && _interfaceShortcut && _inspection is null && IsInstanceValid(context.Surface) && context.Surface.IsInsideTree()
            ? context : null;

    // --- Universal shortcuts ------------------------------------------------------------------------------------

    /// <summary>
    /// The universal shortcuts. Typing in a text field never triggers them, and while a window is open its own input
    /// handles the press, so one press never acts on both a window and the interface underneath.
    /// </summary>
    private bool HandleUniversalShortcut(InputEvent input)
    {
        if (_windowLayer.Count > 0)
            return input.IsActionPressed("launcher_universal") || input.IsActionPressed("launcher_search");
        if (input.IsActionPressed("launcher_search") && FrontInterface() is { } searching)
        {
            OpenSearch(searching);
            return true;
        }
        return false;
    }

    /// <summary>The search shortcut opens the global search over the interface (R13); Back leaves the interface as it was.</summary>
    private void OpenSearch(InterfaceContext context) =>
        ShowGlobalSearch(context.Profile, GetViewport().GuiGetFocusOwner() ?? context.Surface, context.Type);

    /// <summary>The first-use tutorial of an interface, with the shortcuts in effect.</summary>
    private string InterfaceTutorialText(LauncherInterface type)
    {
        string inspect = ShortcutHint(ShortcutAction.Inspect), options = ShortcutHint(ShortcutAction.ViewOptions),
            search = ShortcutHint(ShortcutAction.Search), menu = ShortcutHint(ShortcutAction.Universal);
        string specific = type switch
        {
            LauncherInterface.Shelf => T("Arriba y abajo cambian de estante; izquierda y derecha recorren los juegos. Los hombros, + y - cambian el zoom. ",
                "Up and down change shelves; left and right browse games. The shoulders, + and - change the zoom. "),
            LauncherInterface.Xmb => T("Izquierda y derecha cambian de categoría; arriba y abajo recorren sus elementos. ",
                "Left and right change category; up and down browse its items. "),
            _ => T("Muévete entre los juegos para ver su presentación. ", "Move between games to see their presentation. ")
        };
        return specific + T(
            $"Confirma para jugar. {inspect} inspecciona, {options} abre las opciones del juego y {search} busca en la biblioteca. "
            + $"{menu} abre el menú universal: biblioteca, música, opciones de {InterfaceName(type)}, cambio de interfaz, usuario y ajustes.",
            $"Confirm to play. {inspect} inspects, {options} opens the game options and {search} searches the library. "
            + $"{menu} opens the universal menu: library, music, {InterfaceName(type)} options, interface switching, user and settings.");
    }

    // --- Windows and focus ----------------------------------------------------------------------------------------

    private void TrackWindow(Window window) => window.VisibilityChanged += () =>
    {
        if (!IsInstanceValid(window))
            return;
        if (window.Visible)
        {
            _windowLayer.Opened(window, GetViewport().GuiGetFocusOwner());
            UpdateBackdrop();
            RefreshInputHints();
            return;
        }
        var (opener, below) = _windowLayer.Closed(window);
        UpdateBackdrop();
        // The window's own handlers run first; the focus is only repaired if they left the controller lost.
        Callable.From(() => AfterWindowClosed(opener, below)).CallDeferred();
    };

    private void AfterWindowClosed(Control? opener, Window? below)
    {
        if (!IsInsideTree())
            return;
        if (below is not null && IsInstanceValid(below) && below.Visible)
        {
            // The window's own handler gave the focus back to its opener; otherwise the selection the window below
            // had when it was covered, then its first control.
            var held = HeldFocus(below);
            if (!WindowLayer.CanTakeFocus(below.GuiGetFocusOwner()))
                (held ?? WindowLayer.FirstFocusable(below))?.GrabFocus();
        }
        else if (_windowLayer.Count == 0 && !WindowLayer.CanTakeFocus(GetViewport().GuiGetFocusOwner()))
            RestoreFocus(opener);
        RefreshInputHints();
    }

    /// <summary>
    /// Gives the focus back to <paramref name="opener"/> when it can still take it; otherwise to a control inside it,
    /// to the interface, or to the first control of the screen, so the controller is never left without focus.
    /// </summary>
    private void RestoreFocus(Control? opener)
    {
        Node? fallback = _interface is { } context && IsInstanceValid(context.Surface) && context.Surface.IsInsideTree() ? context.Surface
            : _inspection is not null ? _inspection
            : _interfaceBrowser is not null ? _interfaceBrowser : _content;
        WindowLayer.FocusTarget(opener, fallback)?.GrabFocus();
    }

    // --- Control hints --------------------------------------------------------------------------------------------

    private sealed record ControlHint(string Key, string Text, Action? Run);

    private readonly HBoxContainer _hintBar = new() { Name = "ControlHints", MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
    private string _hintSignature = "";
    private double _hintClock;

    /// <summary>The hints as text, as they read on screen.</summary>
    private string HintText { get; set; } = "";

    private void InitializeHints(CanvasLayer layer)
    {
        layer.AddChild(_hintBar);
        _hintBar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _hintBar.GrowVertical = GrowDirection.Begin;
        _hintBar.OffsetLeft = 24;
        _hintBar.OffsetRight = -24;
        _hintBar.OffsetBottom = -14;
        GetViewport().GuiFocusChanged += _ => RefreshInputHints();
        GetViewport().SizeChanged += FitHints;
    }

    /// <summary>
    /// Keeps the hints inside narrow windows: first the words go (the keys stay, with the word as a tooltip), then the
    /// first hints, so the menu and search hints at the end always remain.
    /// </summary>
    private const float HintRoomBesideMenu = 240;

    /// <summary>Personalizar Cuadrícula › Texto: the button help is hidden over the Grid itself (windows keep theirs).</summary>
    private bool _gridHintsHidden;

    private void FitHints()
    {
        bool overGrid = _gridHintsHidden && _gridSurface is { } grid && IsInstanceValid(grid) && grid.IsVisibleInTree() && _windowLayer.Count == 0
            && !(_menu is { Closing: false } open && IsInstanceValid(open.Dialog) && open.Dialog.Visible) && _interfaceBrowser is not null;
        _hintBar.Modulate = overGrid ? Colors.Transparent : Colors.White;
        // Under a window opened from the side menu, the panel would cover the hints of that window: they move left
        // of the panel, over the dimmed interface.
        // In a window so small that the panel covers it all there is no room beside it, and the hints are left out
        // (the window's own buttons remain).
        float covered = _menu is { Closing: false } menu && IsInstanceValid(menu.Dialog) && menu.Dialog.Visible ? MenuWidth(GetWindow().Size) : 0;
        _hintBar.OffsetRight = -24 - covered;
        float room = GetViewportRect().Size.X - 48 - covered - (covered > 0 ? 0 : MiniPlayerWidth);
        if (covered > 0 && room < HintRoomBesideMenu)
        {
            _hintBar.Visible = false;
            return;
        }
        var items = _hintBar.GetChildren().OfType<HBoxContainer>().ToList();
        foreach (var item in items)
        {
            item.Visible = true;
            item.GetChild<Control>(1).Visible = true;
        }
        if (_hintBar.GetCombinedMinimumSize().X > room)
        {
            foreach (var item in items)
                item.GetChild<Control>(1).Visible = false;
            for (int index = 0; index < items.Count - 1 && _hintBar.GetCombinedMinimumSize().X > room; index++)
                items[index].Visible = false;
        }
        // Anchored to the bottom, the bar grows upwards at once, so a larger text never pushes it off the window.
        _hintBar.OffsetTop = _hintBar.OffsetBottom - _hintBar.GetCombinedMinimumSize().Y;
    }

    /// <summary>The selection inside an interface can change without moving the focus, so the hints are checked often.</summary>
    private void PollHints(double delta)
    {
        _hintClock += delta;
        if (_hintClock < 0.2)
            return;
        _hintClock = 0;
        RefreshInputHints();
    }

    private string HintKey(ShortcutAction action) => _lastInput == InputKind.Controller
        ? LauncherInput.ButtonName(LauncherInput.Button(action), CurrentSymbols())
        : LauncherInput.KeyName(LauncherInput.KeyOf(action));

    /// <summary>The actions that make sense now, with the symbols of the device in use and the user's assignments.</summary>
    private List<ControlHint> CurrentHints()
    {
        bool controller = _lastInput == InputKind.Controller;
        var symbols = CurrentSymbols();
        string confirm = controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
        string back = controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
        var hints = new List<ControlHint>();
        if (_windowLayer.Active is { } window)
        {
            // The universal menu shows its own hints at the foot of the panel.
            if (_menu is { } menu && menu.Dialog == window)
                return hints;
            if (_characterWindow is { } characters && characters == window)
                return CharacterAvatarHints(confirm, back, characters);
            if (_windowHints.TryGetValue(window.GetInstanceId(), out var own))
                return own();
            hints.Add(new(confirm, T("Seleccionar", "Select"), null));
            hints.Add(new(back, T("Cerrar", "Close"), window.Hide));
            return hints;
        }
        // The open inspection (R4) describes its own controls.
        if (_inspection is not null && _inspectionHints is { } inspection)
            return inspection();
        if (FrontInterface() is { } context)
        {
            // Inside the mini player its buttons are selected; Back returns to the interface.
            if (MiniPlayerFocused)
            {
                hints.Add(new(confirm, T("Seleccionar", "Select"), null));
                hints.Add(new(back, T("Volver", "Back"), LeaveMiniPlayer));
                return hints;
            }
            // The Grid's edit mode: Confirm lifts and drops, Options opens the edit menu, Back ends it.
            if (_gridEditing && _gridSurface is { } editing && IsInstanceValid(editing) && editing.IsVisibleInTree())
            {
                hints.Add(new(confirm, editing.Holding is null ? T("Levantar", "Lift") : T("Soltar", "Drop"), null));
                if (_viewOptions is { } editMenu)
                    hints.Add(new(HintKey(ShortcutAction.ViewOptions), T("Añadir y editar", "Add and edit"), () => editMenu(context.Surface)));
                hints.Add(new(back, editing.Holding is null ? T("Terminar", "Done") : T("Cancelar", "Cancel"), null));
                return hints;
            }
            // The Shelf's edit mode (2026-12-17): the same keys, the menu adds and edits the decorations.
            if (context.Type == LauncherInterface.Shelf && _shelfEditState?.Invoke() is var (lifted, atBase))
            {
                hints.Add(new(confirm, lifted ? T("Soltar", "Drop") : atBase ? T("Colocar", "Place") : T("Levantar", "Lift"), null));
                if (_viewOptions is { } editMenu)
                    hints.Add(new(HintKey(ShortcutAction.ViewOptions), T("Añadir y editar", "Add and edit"), () => editMenu(context.Surface)));
                hints.Add(new(back, lifted ? T("Cancelar", "Cancel") : T("Terminar", "Done"), null));
                return hints;
            }
            var game = context.SelectedGame();
            if (game is not null)
                hints.Add(new(confirm, T("Jugar", "Play"), null));
            if (context.CanInspect() && _inspect is { } inspect)
                hints.Add(new(HintKey(ShortcutAction.Inspect), T("Inspeccionar", "Inspect"), inspect));
            if ((game is not null || _interfaceOptions is not null) && _viewOptions is { } options)
                hints.Add(new(HintKey(ShortcutAction.ViewOptions), T("Opciones", "Options"), () => options(context.Surface)));
            if (context.Type == LauncherInterface.Grid && _gridJump is { } jump && context.Surface.HasFocus())
                hints.Add(new(GridJumpKey(), _gridJumpLabel, jump));
            if (context.Type == LauncherInterface.Grid && _gridShoulders is { } shoulders && _lastInput == InputKind.Controller)
                hints.Add(new($"{LauncherInput.ButtonName(JoyButton.LeftShoulder, CurrentSymbols())} {LauncherInput.ButtonName(JoyButton.RightShoulder, CurrentSymbols())}",
                    _gridShouldersLabel, () => shoulders(1)));
            if (MiniPlayerShown)
                hints.Add(new(HintKey(ShortcutAction.Music), T("Música", "Music"), EnterMiniPlayer));
            hints.Add(new(HintKey(ShortcutAction.Search), T("Buscar", "Search"), () => OpenSearch(context)));
            if (context.Type is LauncherInterface.Grid or LauncherInterface.Shelf && _gridHoldStart is { } editGrid
                && (controller ? context.Surface.HasFocus() : GridEditKeyAvailable) && (_holdStartReady?.Invoke() ?? true))
            {
                string menuButton = HintKey(ShortcutAction.Universal);
                string editKey = controller ? T($"Mantén {menuButton}", $"Hold {menuButton}") : LauncherInput.KeyName(GridEditKey);
                hints.Add(new(editKey, T("Modo edición", "Edit mode"), editGrid));
            }
            hints.Add(new(HintKey(ShortcutAction.Universal), T("Menú", "Menu"), () => ShowUniversalMenu(context.Profile, context.Surface)));
            return hints;
        }
        hints.Add(new(confirm, T("Confirmar", "Confirm"), null));
        if (_back is { } leave)
            hints.Add(new(back, T("Volver", "Back"), leave));
        if (_viewOptions is { } contextual)
            hints.Add(new(HintKey(ShortcutAction.ViewOptions), T("Opciones", "Options"), () => contextual(GetViewport().GuiGetFocusOwner())));
        // Only where the key opens it: with a profile (not in the first setup, before one exists).
        if (_back is not null && _store.GetActiveProfile() is not null)
            hints.Add(new(HintKey(ShortcutAction.Universal), T("Menú", "Menu"), () =>
            {
                if (_store.GetActiveProfile() is { } profile)
                    ShowUniversalMenu(profile, GetViewport().GuiGetFocusOwner());
            }));
        return hints;
    }

    private void RebuildHints(List<ControlHint> hints)
    {
        foreach (Node child in _hintBar.GetChildren())
        {
            _hintBar.RemoveChild(child);
            child.QueueFree();
        }
        var style = _style;
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        _hintBar.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            _hintBar.AddChild(HintItem(hint, style, size));
        FitHints();
        MirrorCharacterHints(hints);
        MirrorWindowHints(hints);
    }

    /// <summary>Full screens that cover the hint bar and show the same hints at their own foot, by window.</summary>
    private readonly Dictionary<ulong, HBoxContainer> _windowHintRows = [];

    private void MirrorWindowHints(List<ControlHint> hints)
    {
        if (_windowLayer.Active is not { } window || !_windowHintRows.TryGetValue(window.GetInstanceId(), out var row) || !IsInstanceValid(row))
            return;
        foreach (Node child in row.GetChildren())
        {
            row.RemoveChild(child);
            child.QueueFree();
        }
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        row.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            row.AddChild(HintItem(hint, style, size));
    }

    /// <summary>A discreet key and a word, in the given style; a click runs the action, for the mouse.</summary>
    private static HBoxContainer HintItem(ControlHint hint, LauncherStyle style, int size)
    {
        var item = new HBoxContainer { MouseFilter = hint.Run is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop,
            MouseDefaultCursorShape = hint.Run is null ? CursorShape.Arrow : CursorShape.PointingHand, TooltipText = hint.Text };
        item.AddThemeConstantOverride("separation", 6);
        var key = new Label { Text = hint.Key, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        var chip = new StyleBoxFlat { BgColor = style.HintBackground, BorderColor = style.HintKey };
        chip.SetBorderWidthAll(1);
        chip.SetCornerRadiusAll(Math.Max(4, style.CornerRadius / 2));
        chip.ContentMarginLeft = chip.ContentMarginRight = 7;
        chip.ContentMarginTop = chip.ContentMarginBottom = 1;
        key.AddThemeStyleboxOverride("normal", chip);
        key.AddThemeColorOverride("font_color", style.HintKey);
        var text = new Label { Text = hint.Text, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        text.AddThemeColorOverride("font_color", style.Text);
        foreach (var label in new[] { key, text })
        {
            label.AddThemeFontSizeOverride("font_size", style.HintFontSize(size));
            if (style.HintShadow)
            {
                label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
                label.AddThemeConstantOverride("shadow_offset_x", 1);
                label.AddThemeConstantOverride("shadow_offset_y", 1);
            }
        }
        item.AddChild(key);
        item.AddChild(text);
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
