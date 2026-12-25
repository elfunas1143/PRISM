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

        /// <summary>Where the selected game is on screen and how round its corners are, to keep it sharp behind its options.</summary>
        public Func<(Rect2 Rect, float Radius)?>? SelectionRect { get; init; }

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
        ArriveAt(context);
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
        _xmbHints = null;
        _panelHints = null;
        _wiiHints = null;
        _spiralHints = null;
        _consoleHints = null;
        _xmbPlayer = false;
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
            LauncherInterface.Panel => T("El menú lleva a Juegos, Música, Vídeos y Ajustes; en la biblioteca, cada plataforma es un grupo y cada juego, un círculo. ",
                "The menu leads to Games, Music, Videos and Settings; in the library, each platform is a group and each game a circle. "),
            LauncherInterface.Wii => T("Cada cuadro es un canal: ábrelo y pulsa Comenzar. Mantén pulsado un canal para moverlo; los hombros cambian de página. ",
                "Each square is a channel: open it and press Start. Hold a channel to move it; the shoulders change the page. "),
            LauncherInterface.Spiral => T("El menú lleva a Jugar, Música, Archivo, Tráileres y Ajustes; en Jugar, los hombros cambian de grupo. La tarjeta de la esquina se elige en Archivo. ",
                "The menu leads to Play, Music, File, Trailers and Settings; in Play, the shoulders change the group. The card in the corner is chosen in File. "),
            _ when type.IsConsole() => ConsoleHelp(type),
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

    private sealed record ControlHint(string Key, string Text, Action? Run)
    {
        /// <summary>The colour of its button in the XMB, which draws the keys as coloured circles.</summary>
        public Color? Tint { get; init; }
    }

    /// <summary>The XMB says itself which keys are useful where it stands (canvas approved 2026-12-23).</summary>
    private Func<List<ControlHint>>? _xmbHints;
    /// <summary>The XMB's music player is open or about to open: it names the songs itself.</summary>
    private bool _xmbPlayer;

    /// <summary>A hint of the XMB: A, B, X, Y by their place, L and R the shoulders and M the menu.</summary>
    private ControlHint XmbHint(char place, string text, Action? run = null)
    {
        bool controller = _lastInput == InputKind.Controller;
        var symbols = CurrentSymbols();
        var (key, tint) = place switch
        {
            'A' => (controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", Colors.White),
            'B' => (controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc", Colors.White),
            'X' => (HintKey(ShortcutAction.Inspect), Colors.White),
            'Y' => (HintKey(ShortcutAction.ViewOptions), Colors.White),
            'L' => (controller ? LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols) : "Q", Colors.White),
            'R' => (controller ? LauncherInput.ButtonName(JoyButton.RightShoulder, symbols) : "E", Colors.White),
            _ => (controller ? "≡" : HintKey(ShortcutAction.Universal), Colors.White)
        };
        return new ControlHint(key, text, run) { Tint = place is 'A' or 'B' or 'X' or 'Y' ? ButtonTint(key) : tint };
    }

    /// <summary>A key in an outlined circle of its button's colour and its word, in the XMB's letter.</summary>
    private static HBoxContainer XmbHintItem(ControlHint hint, float unit, float scale)
    {
        var item = new HBoxContainer { MouseFilter = hint.Run is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop,
            MouseDefaultCursorShape = hint.Run is null ? CursorShape.Arrow : CursorShape.PointingHand, TooltipText = hint.Text };
        item.AddThemeConstantOverride("separation", (int)Math.Round(7 * unit));
        int font = Math.Max(10, (int)Math.Round(13 * unit * scale)), small = Math.Max(8, (int)Math.Round(10 * unit * scale));
        float side = Math.Max(20 * unit * scale, small * 1.45f);
        var tint = hint.Tint ?? Colors.White;
        var key = XmbKit.Text("Key", small, medium: true);
        (key.Text, key.HorizontalAlignment, key.VerticalAlignment, key.TextOverrunBehavior) = (hint.Key, HorizontalAlignment.Center, VerticalAlignment.Center, TextServer.OverrunBehavior.NoTrimming);
        key.AddThemeColorOverride("font_color", tint);
        key.CustomMinimumSize = new Vector2(side, side);
        key.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var ring = XmbParts.Box(Colors.Transparent, side / 2, hint.Key.Length > 1 ? 5 * unit : 0);
        // A touch of shade keeps the colour readable over a bright picture.
        ring.BgColor = new Color(0, 0, 0, 0.18f);
        (ring.ShadowColor, ring.ShadowSize) = (new Color(0, 0, 0, 0.22f), Math.Max(2, (int)Math.Round(3 * unit)));
        ring.BorderColor = tint;
        ring.SetBorderWidthAll(Math.Max(1, (int)Math.Round(1.6f * unit)));
        key.AddThemeStyleboxOverride("normal", ring);
        var text = XmbKit.Text("Word", font, medium: true);
        (text.Text, text.VerticalAlignment, text.TextOverrunBehavior) = (hint.Text, VerticalAlignment.Center, TextServer.OverrunBehavior.NoTrimming);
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

    /// <summary>The XMB's hints over its own look; high contrast keeps the common ones.</summary>
    private bool XmbHintsLook => _style.Scope == StyleScope.Xmb && !_display.HighContrast;
    private float XmbUnit => Math.Min(GetViewportRect().Size.Y / 698f, GetViewportRect().Size.X / 1240f);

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
        // The music panel of the Grid shows its own keys, and so does a violet window over the interface.
        _hintBar.Modulate = overGrid || _gridMusicClose is not null || (_windowLayer.Active is { } front && (front.HasMeta(PrismBlurMeta) || _windowFinish.ContainsKey(front.GetInstanceId()))) ? Colors.Transparent : Colors.White;
        // Under a window opened from the side menu, the panel would cover the hints of that window: they move left
        // of the panel, over the dimmed interface.
        // In a window so small that the panel covers it all there is no room beside it, and the hints are left out
        // (the window's own buttons remain).
        float covered = _menu is { Closing: false } menu && IsInstanceValid(menu.Dialog) && menu.Dialog.Visible ? MenuWidth(GetWindow().Size) : 0;
        // The XMB's own margins (canvas approved 2026-12-23).
        _hintBar.OffsetRight = (InspectionHintsLook ? -56 * PrismUi.ScaleFor(GetViewportRect().Size) : PrismHintsLook ? -72 * PrismUi.ScaleFor(GetViewportRect().Size) : XmbHintsLook ? -46 * XmbUnit : -24) - covered;
        _hintBar.OffsetBottom = InspectionHintsLook ? -28 * PrismUi.ScaleFor(GetViewportRect().Size) : PrismHintsLook ? -_prismHintBottom * PrismUi.ScaleFor(GetViewportRect().Size) : XmbHintsLook ? -24 * XmbUnit : -14;
        float room = GetViewportRect().Size.X - (InspectionHintsLook ? 290 * PrismUi.ScaleFor(GetViewportRect().Size) : 48) - covered;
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
            if (_windowHints.TryGetValue(window.GetInstanceId(), out var own))
                return WithFinish(window, own());
            hints.Add(new(confirm, T("Seleccionar", "Select"), null));
            hints.Add(new(back, T("Cerrar", "Close"), window.Hide));
            return hints;
        }
        // The open inspection (R4) describes its own controls.
        if (_inspection is not null && _inspectionHints is { } inspection)
            return inspection();
        if (FrontInterface() is { } context)
        {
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
            if (context.Type == LauncherInterface.Xmb && _xmbHints is { } own)
                return own();
            if (context.Type == LauncherInterface.Panel && _panelHints is { } panel)
                return panel();
            if (context.Type == LauncherInterface.Wii && _wiiHints is { } wii)
                return wii();
            if (context.Type == LauncherInterface.Spiral && _spiralHints is { } spiral)
                return spiral();
            if (context.Type.IsConsole() && _consoleHints is { } console)
                return console();
            var game = context.SelectedGame();
            if (game is not null)
                hints.Add(new(confirm, T("Jugar", "Play"), null));
            if (context.CanInspect() && _inspect is { } inspect)
                hints.Add(new(HintKey(ShortcutAction.Inspect), T("Inspeccionar", "Inspect"), inspect));
            if ((game is not null || _interfaceOptions is not null) && _viewOptions is { } options)
                hints.Add(new(HintKey(ShortcutAction.ViewOptions), T("Opciones", "Options"), () => options(context.Surface)));
            if (context.Type == LauncherInterface.Grid && _gridJump is { } jump && context.Surface.HasFocus())
                hints.Add(new(GridJumpKey(), _gridJumpLabel, jump));
            if (context.Type == LauncherInterface.Grid && _gridShoulders is { } shoulders)
                hints.Add(new(_lastInput == InputKind.Controller
                        ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, CurrentSymbols())} {LauncherInput.ButtonName(JoyButton.RightShoulder, CurrentSymbols())}" : "Q E",
                    _gridShouldersLabel, () => shoulders(1)));
            if (_music.Active)
                hints.Add(new(HintKey(ShortcutAction.Music), T("Música", "Music"), () => OpenMusicControls(context.Profile)));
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
        if (_screenHints is { } screenHints)
            return screenHints();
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
        if (_wii?.Page.Night == true && style.Scope == StyleScope.Wii && !_display.HighContrast)
            style = style with { Text = new Color("e6e8eb") };
        if (_spiral?.Dark == true && style.Scope == StyleScope.Spiral && !_display.HighContrast)
            style = style with { Text = new Color("e8ecff"), HintKey = Colors.White };
        if (_consoleDeck is { } console && style.Scope == StyleScope.Console && !_display.HighContrast)
            style = style with { Text = console.HintInk, HintKey = console.HintInk };
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        _hintBar.AddThemeConstantOverride("separation", InspectionHintsLook ? _inspectionPrism!.Pi(24) : PrismHintsLook ? _prism!.Pi(25) : XmbHintsLook ? (int)Math.Round(20 * XmbUnit) : style.HintSpacing);
        foreach (var hint in hints)
            _hintBar.AddChild(InspectionHintsLook ? PrismHintItem(hint, _inspectionPrism!, 17) : PrismHintsLook ? PrismHintItem(hint, _prism!, _prismHintSize) : XmbHintsLook ? XmbHintItem(hint, XmbUnit, Math.Max(1f, size / 16f)) : HintItem(hint, style, size));
        FitHints();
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
        if (_prismWindows.TryGetValue(window.GetInstanceId(), out var prism))
        {
            foreach (var hint in hints)
                row.AddChild(PrismHintItem(hint, prism, 17));
            return;
        }
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        row.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            row.AddChild(HintItem(hint, style, size));
    }

    /// <summary>
    /// The colour of a button by its label in the symbols in use: green, red, blue and yellow on Xbox; the shapes'
    /// colours on PlayStation; the coloured buttons of the first consoles on Nintendo. Everything else, and every key of
    /// the keyboard, is white (instrucción del usuario, 2026-12-24).
    /// </summary>
    private Color ButtonTint(string key)
    {
        if (_lastInput != InputKind.Controller)
            return Colors.White;
        var symbols = CurrentSymbols();
        foreach (var button in Enum.GetValues<FaceButton>())
            if (LauncherInput.ButtonLabel(symbols, button) == key)
                return ButtonTint(symbols, button);
        return Colors.White;
    }

    private static Color ButtonTint(ControllerSymbols symbols, FaceButton button) => (symbols, button) switch
    {
        (ControllerSymbols.PlayStation, FaceButton.Bottom) => new Color("8fb4ff"),
        (ControllerSymbols.PlayStation, FaceButton.Right) => new Color("ff7b7b"),
        (ControllerSymbols.PlayStation, FaceButton.Left) => new Color("f7a3dc"),
        (ControllerSymbols.PlayStation, _) => new Color("62d9b0"),
        // Nintendo: B yellow, A red, Y green, X blue.
        (ControllerSymbols.Nintendo, FaceButton.Bottom) => XmbParts.Yellow,
        (ControllerSymbols.Nintendo, FaceButton.Right) => XmbParts.Red,
        (ControllerSymbols.Nintendo, FaceButton.Left) => XmbParts.Green,
        (ControllerSymbols.Nintendo, _) => XmbParts.Blue,
        (_, FaceButton.Bottom) => XmbParts.Green,
        (_, FaceButton.Right) => XmbParts.Red,
        (_, FaceButton.Left) => XmbParts.Blue,
        _ => XmbParts.Yellow
    };

    /// <summary>The key's outlined circle, or a pill for the longer names, in its button's colour, with its label inside.</summary>
    private static void PaintHintKey(Label key, Color tint, float side, float unit, bool highContrast, float shade)
    {
        key.HorizontalAlignment = HorizontalAlignment.Center;
        key.VerticalAlignment = VerticalAlignment.Center;
        key.CustomMinimumSize = new Vector2(side, side);
        key.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        key.AddThemeColorOverride("font_color", tint);
        var ring = XmbParts.Box(new Color(0, 0, 0, highContrast ? 1 : shade), side / 2, key.Text.Length > 1 ? 7 * unit : 0);
        (ring.ShadowColor, ring.ShadowSize) = (new Color(0, 0, 0, 0.22f), Math.Max(2, (int)Math.Round(3 * unit)));
        ring.BorderColor = tint;
        ring.SetBorderWidthAll(Math.Max(1, (int)Math.Round(1.6f * unit)));
        key.AddThemeStyleboxOverride("normal", ring);
    }

    /// <summary>
    /// A key in a circle of its button's colour and a word, as the XMB draws them, in the given style (2026-12-24: the same
    /// in the three interfaces); a click runs the action, for the mouse.
    /// </summary>
    private HBoxContainer HintItem(ControlHint hint, LauncherStyle style, int size)
    {
        var item = new HBoxContainer { MouseFilter = hint.Run is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop,
            MouseDefaultCursorShape = hint.Run is null ? CursorShape.Arrow : CursorShape.PointingHand, TooltipText = hint.Text };
        item.AddThemeConstantOverride("separation", 6);
        int font = style.HintFontSize(size);
        float unit = font / 13f;
        // Two keys of one hint (LB RB) are two buttons.
        foreach (string name in hint.Key.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: 2 } pair && pair.All(part => part.Length <= 2) ? pair : [hint.Key])
        {
            var key = new Label { Text = name, MouseFilter = MouseFilterEnum.Ignore };
            key.AddThemeFontSizeOverride("font_size", Math.Max(8, (int)Math.Round(font * 0.82f)));
            PaintHintKey(key, _display.HighContrast ? Colors.White : hint.Tint ?? ButtonTint(name), font * 1.55f, unit, _display.HighContrast, 0.62f);
            item.AddChild(key);
        }
        var text = new Label { Text = hint.Text, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        text.AddThemeColorOverride("font_color", style.Text);
        text.AddThemeFontSizeOverride("font_size", font);
        if (style.HintShadow)
        {
            text.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
            text.AddThemeConstantOverride("shadow_offset_x", 1);
            text.AddThemeConstantOverride("shadow_offset_y", 1);
        }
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
