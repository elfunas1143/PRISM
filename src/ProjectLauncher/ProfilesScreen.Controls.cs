using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private enum InputKind { Keyboard, Mouse, Controller }
    private enum ConnectionNotice { None, Connected, Disconnected }
    private readonly Label _controllerNotice = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly PanelContainer _noticePanel = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private Label? _connectedControllersLabel;
    private readonly HashSet<int> _connectedControllers = [];
    private ConnectionNotice _connectionNotice;
    private ControlPreferences _controls = new();
    private InputKind _lastInput = InputKind.Keyboard;
    private int _lastController = -1;
    private Vector2I _mousePositionWhenHidden;
    private Godot.Timer _noticeTimer = null!;
    private AudioStreamPlayer _inputSound = null!;
    private AudioStreamWav? _clickSound;
    private DisplayPreferences _display = DisplayPreferences.Default;
    private Tween? _transition;

    private void InitializeControls()
    {
        var layer = new CanvasLayer { Name = "HintLayer", Layer = 5 };
        AddChild(layer);
        _hintLayer = layer;
        InitializeHints(layer);
        // The hint of the music shortcut comes and goes with the music.
        bool heard = false;
        _music.Changed += () =>
        {
            if (heard == _music.Active)
                return;
            heard = _music.Active;
            RefreshInputHints();
        };
        InitializeBackdrop();

        layer.AddChild(_noticePanel);
        _noticePanel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _noticePanel.GrowHorizontal = GrowDirection.Begin;
        _noticePanel.OffsetRight = -16;
        _noticePanel.OffsetTop = 16;
        _noticePanel.AddChild(_controllerNotice);

        _noticeTimer = new Godot.Timer { OneShot = true, WaitTime = NotificationQueue.Seconds };
        _noticeTimer.Timeout += () =>
        {
            _connectionNotice = ConnectionNotice.None;
            RefreshConnectionNotice();
        };
        AddChild(_noticeTimer);
        _inputSound = new AudioStreamPlayer { VolumeDb = -25 };
        AddChild(_inputSound);
        _connectedControllers.UnionWith(Input.GetConnectedJoypads());
        Input.JoyConnectionChanged += ControllerConnectionChanged;
        GetTree().NodeAdded += TrackSubwindow;
        // Every text field, also those built before this point, opens the on-screen keyboard with Confirm.
        foreach (var field in GetTree().Root.FindChildren("*", nameof(LineEdit), true, false).OfType<LineEdit>())
            TextEntry.Attach(field);
        _controlsConnected = true;
        ApplyControls(_database.Preferences.GetControls());
    }

    private bool _controlsConnected;

    public override void _ExitTree()
    {
        _downloadCancellation?.Cancel();
        _sessionCancellation?.Cancel();
        if (_controlsConnected)
        {
            Input.JoyConnectionChanged -= ControllerConnectionChanged;
            GetTree().NodeAdded -= TrackSubwindow;
        }
        if (_graphicsConnected)
            GetTree().NodeAdded -= GraphicsNodeAdded;
        // Closing the launcher always gives the desktop back, and installs an update the automatic check verified.
        LeaveConsole();
        InstallUpdateOnExit();
    }

    private void TrackSubwindow(Node node)
    {
        if (node is BaseButton or Godot.Range or LineEdit or TextEdit or ItemList or Tree or TabBar or SubViewportContainer)
            NameForAccessibility((Control)node);
        if (node is LineEdit field)
            TextEntry.Attach(field);
        // A window carried by a closing window's afterimage is already tracked, and goes away with it.
        // A tooltip (the full text or a hint shown under the mouse) is not a window: it must not dim nor blur the screen
        // (instrucción del usuario, 2026-12-14).
        if (node is Window window && IsAncestorOf(window) && _afterimages?.IsAncestorOf(window) != true && !IsTooltip(window))
        {
            window.WindowInput += TrackInput;
            TrackWindow(window);
        }
    }

    /// <summary>The engine's tooltip popup: a panel with the «TooltipPanel» theme type, created under the hovered control.</summary>
    private static bool IsTooltip(Window window) => window.GetClass() == "TooltipPanel" || window.ThemeTypeVariation == "TooltipPanel";

    /// <summary>
    /// Screen readers announce a control by its accessible name. A control without one, whose text is only a symbol
    /// (☰, ♪, ⏸) or empty, takes its tooltip, which every icon button has; the tooltip may be set after the control
    /// enters the tree, so the name is filled again on the next frame.
    /// </summary>
    private static void NameForAccessibility(Control control)
    {
        void Fill()
        {
            if (!IsInstanceValid(control) || !string.IsNullOrEmpty(control.AccessibilityName))
                return;
            if (!string.IsNullOrWhiteSpace(control.TooltipText))
                control.AccessibilityName = control.TooltipText;
            else if (control is not Button && CaptionOf(control) is { } caption)
                control.AccessibilityName = caption;
        }
        Fill();
        Callable.From(Fill).CallDeferred();
    }

    /// <summary>
    /// The text of the label shown with a field: the label just before it, or, when the field sits in a row, the
    /// label that starts the row or comes just before it.
    /// </summary>
    private static string? CaptionOf(Control control)
    {
        static string? LabelBefore(Node node)
        {
            if (node.GetParent() is not { } parent)
                return null;
            for (int index = node.GetIndex(includeInternal: true) - 1; index >= 0; index--)
            {
                var sibling = parent.GetChild(index, includeInternal: true);
                if (sibling is Label { Visible: true } label && !string.IsNullOrWhiteSpace(label.Text))
                    return label.Text.TrimEnd(':');
                if (sibling is Control { Visible: true } and not Label)
                    return null;
            }
            return null;
        }
        return LabelBefore(control) ?? (control.GetParent() is HBoxContainer row ? LabelBefore(row) : null);
    }

    public override void _Input(InputEvent input)
    {
        if (ControllerHeldBack && input is InputEventJoypadButton or InputEventJoypadMotion)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        TrackInput(input);
        if (_shortcutCapture is null && TutorialInput(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        CaptureShortcut(input);
        if (_shortcutCapture is null && GridHoldInput(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // Tab opens the universal menu, but the interface would take it first to move the focus: with no window open,
        // a shortcut on a focus key acts here, before the focus moves. Inside windows Tab keeps moving the focus.
        if (_shortcutCapture is null && !GetViewport().IsInputHandled() && _windowLayer.Count == 0
            && (input.IsActionPressed("ui_focus_next") || input.IsActionPressed("ui_focus_prev")) && LauncherInput.IsShortcutKey(input))
            _UnhandledInput(input);
    }

    // --- Holding the universal button on the Grid (2026-12-15) ----------------------------------------------------

    /// <summary>How long the universal button is held on the Grid to enter edit mode, as on a phone.</summary>
    private const double GridHoldTime = 0.55;
    /// <summary>Enters the edit mode of the interface on screen (the Grid, or the Shelf since 2026-12-17); null when it cannot be edited.</summary>
    private Action? _gridHoldStart;
    /// <summary>
    /// For an interface other than the Grid: whether holding the universal button enters its edit mode now (its
    /// selection has the focus and it is browsing). Null on the Grid, which checks its own surface.
    /// </summary>
    private Func<bool>? _holdStartReady;
    /// <summary>The Shelf's edit mode for the hints: null when it is not editing; whether a game is lifted and whether the base is in view.</summary>
    private Func<(bool Lifted, bool AtBase)?>? _shelfEditState;
    /// <summary>
    /// While the Shelf is open: a decoration moved (and made smaller if it must) to the nearest place inside its surface,
    /// a poster where the room's views show it whole, or null when there is none (2026-12-17; the regression and the
    /// gallery use it).
    /// </summary>
    private Func<ShelfDecoration, ShelfDecoration?>? _shelfFitDecoration;
    private bool _gridHoldPending;
    private double _gridHeld;

    /// <summary>
    /// On the Grid and the Shelf the universal button opens the menu when released quickly and enters edit mode when held. Returns
    /// true for the events it takes.
    /// </summary>
    private bool GridHoldInput(InputEvent input)
    {
        bool universal = input.IsAction("launcher_universal") && input is not InputEventMouse;
        if (!universal)
            return false;
        if (_gridHoldPending)
        {
            if (input.IsEcho() || input.IsPressed())
                return true;
            // Released before the time: the menu, as always.
            _gridHoldPending = false;
            if (_store.GetActiveProfile() is { } user && _back is not null && _windowLayer.Count == 0 && !UniversalMenuOpen)
                ShowUniversalMenu(user, GetViewport().GuiGetFocusOwner());
            return true;
        }
        if (!input.IsPressed() || input.IsEcho() || _gridHoldStart is null || _windowLayer.Count > 0 || UniversalMenuOpen)
            return false;
        if (_holdStartReady is { } ready ? !ready()
            : _gridSurface is not { } surface || !IsInstanceValid(surface) || !surface.HasFocus() || surface.Editing)
            return false;
        _gridHoldPending = true;
        _gridHeld = 0;
        return true;
    }

    private void GridHoldTick(double delta)
    {
        if (!_gridHoldPending)
            return;
        _gridHeld += delta;
        if (_gridHeld < GridHoldTime)
            return;
        _gridHoldPending = false;
        if (_gridHoldStart is { } start && _windowLayer.Count == 0)
            start();
    }

    // --- Held directions ------------------------------------------------------------------------------------------

    /// <summary>The pace of the Grid's own repeat, for everything else: a pause, then faster and faster.</summary>
    private const double HeldRepeatDelay = 0.34, HeldRepeatStart = 0.085, HeldRepeatFastest = 0.045;

    private static readonly StringName[] HeldDirections = ["ui_left", "ui_right", "ui_up", "ui_down"];
    private StringName? _heldDirection;
    private double _heldFor, _nextHeldRepeat;
    private int _heldRepeats;
    /// <summary>Whether the last direction pressed came from a stick, which repeats at an even pace.</summary>
    private bool _directionFromStick;

    /// <summary>
    /// A held key repeats by itself (the system sends its repeats); a controller does not. Holding a direction on the
    /// controller (D-pad or stick) repeats it here the same way in menus, windows, lists and interfaces. The repeats
    /// are marked, so whatever must not repeat (entering a submenu, the Grid's own repeat) leaves them out.
    /// </summary>
    private void RepeatHeldDirection(double delta)
    {
        StringName? held = ControllerHeldBack ? null : HeldDirections.FirstOrDefault(action => Input.IsActionPressed(action) && !HeldOnKeyboard(action));
        if (held != _heldDirection)
        {
            _heldDirection = held;
            _heldFor = 0;
            _nextHeldRepeat = _directionFromStick ? LauncherInput.StickRepeatDelay : HeldRepeatDelay;
            _heldRepeats = 0;
            return;
        }
        if (held is null)
            return;
        _heldFor += delta;
        if (_heldFor < _nextHeldRepeat)
            return;
        _heldRepeats++;
        _nextHeldRepeat = _heldFor + (_directionFromStick ? LauncherInput.StickRepeatEvery
            : Math.Max(HeldRepeatFastest, HeldRepeatStart - _heldRepeats * 0.004));
        var repeat = new InputEventAction { Action = held, Pressed = true };
        repeat.SetMeta(LauncherInput.RepeatMeta, true);
        // Straight to the windows and controls: the state of the held direction stays as the controller has it.
        GetViewport().PushInput(repeat);
    }

    private static bool HeldOnKeyboard(StringName action) => InputMap.ActionGetEvents(action).OfType<InputEventKey>()
        .Any(key => key.Keycode != Key.None ? Input.IsKeyPressed(key.Keycode) : Input.IsPhysicalKeyPressed(key.PhysicalKeycode));

    /// <summary>While a shortcut waits for its new button or key, the next press is taken for it and goes nowhere else.</summary>
    private Action<InputEvent>? _shortcutCapture;

    private void CaptureShortcut(InputEvent input)
    {
        if (_shortcutCapture is not { } capture)
            return;
        // A modifier alone waits for the key it goes with (Ctrl, then F).
        if (input is InputEventJoypadButton { Pressed: true } or InputEventMouseButton { Pressed: true }
            || input is InputEventKey { Pressed: true, Echo: false } key && (key.Keycode == Key.Escape || LauncherInput.ShortcutKey(key) is not null))
        {
            _shortcutCapture = null;
            capture(input);
        }
        if (input is InputEventJoypadButton or InputEventJoypadMotion or InputEventKey)
            GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        RepeatHeldDirection(delta);
        GridHoldTick(delta);
        PollHints(delta);
        SyncBackdrop();
        UpdateTutorial();
        UpdateAudio();
        // An exclusive popup can discard mouse events outside its bounds.
        if (_lastInput == InputKind.Controller && DisplayServer.GetName() != "headless"
            && DisplayServer.WindowIsFocused() && DisplayServer.MouseGetPosition() != _mousePositionWhenHidden)
            SetInputKind(InputKind.Mouse);
    }

    private void TrackInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true } or InputEventMouseButton { Pressed: true }
            or InputEventMouseMotion or InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f })
            _lastInputMs = Time.GetTicksMsec();
        switch (input)
        {
            case InputEventJoypadButton { Pressed: true } button:
                SetInputKind(InputKind.Controller, button.Device);
                break;
            case InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > 0.55f:
                SetInputKind(InputKind.Controller, motion.Device);
                break;
            case InputEventKey { Pressed: true }:
                SetInputKind(InputKind.Keyboard);
                break;
            case InputEventMouseButton { Pressed: true }:
            case InputEventMouseMotion motion when motion.Relative != Vector2.Zero:
                SetInputKind(InputKind.Mouse);
                break;
        }

        // R16: fast navigation shortens the animations; each input sounds with the set of the active interface.
        if (input.IsActionPressed("ui_up", true) || input.IsActionPressed("ui_down", true) || input.IsActionPressed("ui_left", true)
            || input.IsActionPressed("ui_right", true))
        {
            UniversalMotion.Navigated(Time.GetTicksMsec());
            if (!LauncherInput.IsRepeat(input))
                _directionFromStick = LauncherInput.FromStick(input);
        }
        RouteInterfaceSound(input);
    }

    /// <summary>Raised when the input changes between controller and keyboard or mouse.</summary>
    private event Action? InputKindChanged;

    private void SetInputKind(InputKind kind, int controller = -1)
    {
        if (_lastInput == kind && (kind != InputKind.Controller || _lastController == controller))
            return;
        bool cursorChanged = (_lastInput == InputKind.Controller) != (kind == InputKind.Controller);
        _lastInput = kind;
        if (kind == InputKind.Controller)
            _lastController = controller;
        if (cursorChanged && DisplayServer.GetName() != "headless")
        {
            if (kind == InputKind.Controller)
                _mousePositionWhenHidden = DisplayServer.MouseGetPosition();
            Input.MouseMode = kind == InputKind.Controller ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
        }
        RefreshInputHints();
        if (cursorChanged)
            InputKindChanged?.Invoke();
    }

    private void ControllerConnectionChanged(long device, bool connected)
    {
        int id = (int)device;
        bool changed = connected ? _connectedControllers.Add(id) : _connectedControllers.Remove(id);
        if (!changed)
            return;
        _connectionNotice = connected ? ConnectionNotice.Connected : ConnectionNotice.Disconnected;
        RefreshConnectionNotice();
        _noticeTimer.Start();
        // R16: a notification card like every other one.
        ShowToast("ControllerToast", null, _controllerNotice.Text, connected ? T($"Mandos detectados: {_connectedControllers.Count}", $"Controllers detected: {_connectedControllers.Count}")
            : T("Se usa el teclado", "The keyboard is used"), "controller");
        if (!connected && _lastInput == InputKind.Controller && _lastController == id)
            SetInputKind(InputKind.Keyboard);
        GD.Print($"Controller connection: {(connected ? "connected" : "disconnected")}; detected: {_connectedControllers.Count}.");
    }

    private void RefreshConnectionNotice()
    {
        _controllerNotice.Text = _connectionNotice switch
        {
            ConnectionNotice.Connected => T("Mando conectado", "Controller connected"),
            ConnectionNotice.Disconnected => T("Mando desconectado", "Controller disconnected"),
            _ => ""
        };
        // R16: the connection is announced by a notification card; this panel stays as the state for the accessibility name.
        _noticePanel.Visible = false;
        if (_connectedControllersLabel is not null)
            _connectedControllersLabel.Text = T($"Mandos detectados: {_connectedControllers.Count}", $"Controllers detected: {_connectedControllers.Count}");
    }

    private void ApplyControls(ControlPreferences controls)
    {
        _controls = controls;
        LauncherInput.Configure(controls, _database.Shortcuts.Get());
        RefreshInputHints();
    }

    /// <summary>Rebuilds the control hints when what they show, or what they act on, changed.</summary>
    private void RefreshInputHints()
    {
        RefreshConnectionNotice();
        var hints = CurrentHints();
        HintText = string.Join("   ", hints.Select(hint => $"{hint.Key} {hint.Text}"));
        string signature = string.Join("|", hints.Select(hint => $"{hint.Key}:{hint.Text}")) + $"#{_style.Scope}#{Theme?.DefaultFontSize}"
            + $"#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_interface)}#{_windowLayer.Active?.GetInstanceId()}"
            + $"#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_back)}#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_viewOptions)}"
            + $"#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_inspect)}"
            + $"#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_prism)}";
        if (signature == _hintSignature)
            return;
        _hintSignature = signature;
        RebuildHints(hints);
    }

    /// <summary>The symbols of the controller in use: the chosen ones, or those of the last controller.</summary>
    private ControllerSymbols CurrentSymbols() => _controls.Symbols == ControllerSymbols.Auto
        ? LauncherInput.DetectSymbols(Input.GetJoyName(_lastController))
        : _controls.Symbols;

    /// <summary>"F4 / R3": a shortcut's key and button, as the hints and tutorials name it.</summary>
    private string ShortcutHint(ShortcutAction action) => LauncherInput.Describe(action, CurrentSymbols());

    private void ShowControls(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ReturnToLauncher(active);
        AddHeading(T("Controles", "Controls"));
        _connectedControllersLabel = new Label();
        _content.AddChild(_connectedControllersLabel);
        RefreshConnectionNotice();
        var conventions = AddOptions(T("Convención", "Convention"),
            [T("Occidental", "Western"), T("Oriental", "Eastern"), T("Personalizada", "Custom")]);
        var symbols = AddOptions(T("Símbolos", "Symbols"), [T("Automático", "Automatic"), "Xbox", "PlayStation", "Nintendo"]);
        var buttons = new[] { T("Inferior", "Bottom"), T("Derecho", "Right"), T("Izquierdo", "Left"), T("Superior", "Top") };
        var confirm = AddOptions(T("Confirmar", "Confirm"), buttons);
        var back = AddOptions(T("Volver o cancelar", "Back or cancel"), buttons);
        var navigation = AddOptions(T("Navegación", "Navigation"),
            [T("Cruceta y stick", "D-pad and stick"), T("Solo cruceta", "D-pad only"), T("Solo stick", "Stick only")]);
        var sounds = new CheckBox { Text = T("Sonidos de confirmación y regreso", "Confirm and back sounds") };
        _content.AddChild(sounds);

        // Global shortcuts: a controller button and a key each. Unchanged ones follow the automatic assignment.
        var custom = new Dictionary<ShortcutAction, ShortcutBinding>(_database.Shortcuts.Get());
        _content.AddChild(new Label { Text = T("Atajos (mando y teclado)", "Shortcuts (controller and keyboard)") });
        var padButtons = new Dictionary<ShortcutAction, Button>();
        var keyButtons = new Dictionary<ShortcutAction, Button>();
        var shortcutStatus = new Label { Name = "ShortcutStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        ControlPreferences Chosen() => new((ControllerSymbols)symbols.Selected, (FaceButton)confirm.Selected,
            (FaceButton)back.Selected, (NavigationInput)navigation.Selected, sounds.ButtonPressed);
        void RefreshShortcuts()
        {
            var settings = Chosen();
            var shown = settings.Symbols == ControllerSymbols.Auto ? CurrentSymbols() : settings.Symbols;
            var inputs = ControlShortcuts.Resolve(settings, custom);
            foreach (var action in ControlShortcuts.Actions)
            {
                padButtons[action].Text = LauncherInput.ButtonName((JoyButton)inputs[action].Button, shown);
                keyButtons[action].Text = LauncherInput.KeyName((Key)inputs[action].Key);
            }
            shortcutStatus.Text = string.Join("\n", ControlShortcuts.Conflicts(settings, custom).Select(ConflictText));
        }
        void Capture(ShortcutAction action, bool pad)
        {
            var target = pad ? padButtons[action] : keyButtons[action];
            target.Text = pad ? T("Pulsa un botón… (Esc cancela)", "Press a button… (Esc cancels)") : T("Pulsa una tecla… (Esc cancela)", "Press a key… (Esc cancels)");
            _shortcutCapture = input =>
            {
                if (!IsInstanceValid(target))
                    return;
                var own = custom.GetValueOrDefault(action) ?? new ShortcutBinding();
                switch (input)
                {
                    case InputEventKey { Keycode: Key.Escape }:
                    case InputEventMouseButton:
                    case InputEventJoypadButton when !pad:
                    case InputEventKey when pad:
                        break;
                    case InputEventJoypadButton joy when (int)joy.ButtonIndex == back.Selected:
                        break;
                    case InputEventJoypadButton joy:
                        custom[action] = own with { Button = (int)joy.ButtonIndex };
                        break;
                    case InputEventKey key when LauncherInput.ShortcutKey(key) is { } code:
                        custom[action] = own with { Key = code };
                        break;
                }
                RefreshShortcuts();
                target.GrabFocus();
            };
        }
        foreach (var action in ControlShortcuts.Actions)
        {
            var row = new HBoxContainer { Name = $"Shortcut{action}" };
            row.AddChild(new Label { Text = ShortcutName(action), SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var pad = new Button { Name = $"ShortcutPad{action}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var key = new Button { Name = $"ShortcutKey{action}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            pad.TooltipText = T($"Botón del mando para {ShortcutName(action)}", $"Controller button for {ShortcutName(action)}");
            key.TooltipText = T($"Tecla para {ShortcutName(action)}", $"Key for {ShortcutName(action)}");
            pad.Pressed += () => Capture(action, pad: true);
            key.Pressed += () => Capture(action, pad: false);
            row.AddChild(pad);
            row.AddChild(key);
            padButtons[action] = pad;
            keyButtons[action] = key;
            _content.AddChild(row);
        }
        _content.AddChild(shortcutStatus);
        AddButton(T("Restablecer atajos", "Reset shortcuts"), () =>
        {
            custom.Clear();
            RefreshShortcuts();
        });
        var status = new Label();
        _content.AddChild(status);
        var save = AddButton(T("Guardar controles", "Save controls"), () =>
        {
            if (confirm.Selected == back.Selected)
            {
                status.Text = T("Usa botones distintos para confirmar y volver.", "Use different buttons to confirm and go back.");
                return;
            }

            var updated = Chosen();
            if (ControlShortcuts.Conflicts(updated, custom).Count > 0)
            {
                status.Text = T("Resuelve los conflictos de los atajos antes de guardar.", "Resolve the shortcut conflicts before saving.");
                RefreshShortcuts();
                return;
            }
            try
            {
                _database.Shortcuts.Save(updated, custom);
                ApplyControls(updated);
                ReturnToLauncher(active);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Controls save failed ({error.GetType().Name}).");
                status.Text = T("No se pudieron guardar los controles.", "Could not save controls.");
            }
        });
        AddButton(T("Valores predeterminados", "Defaults"), () =>
        {
            custom.Clear();
            Populate(new ControlPreferences());
        });
        AddButton(T("Volver", "Back"), () => ReturnToLauncher(active));

        void SelectConvention()
        {
            conventions.Select((FaceButton)confirm.Selected switch
            {
                FaceButton.Bottom when back.Selected == (int)FaceButton.Right => 0,
                FaceButton.Right when back.Selected == (int)FaceButton.Bottom => 1,
                _ => 2
            });
        }

        void Populate(ControlPreferences settings)
        {
            symbols.Select((int)settings.Symbols);
            confirm.Select((int)settings.Confirm);
            back.Select((int)settings.Back);
            navigation.Select((int)settings.Navigation);
            sounds.ButtonPressed = settings.Sounds;
            SelectConvention();
            RefreshShortcuts();
        }

        conventions.ItemSelected += index =>
        {
            if (index == 2)
            {
                confirm.GrabFocus();
                return;
            }
            confirm.Select(index == 0 ? (int)FaceButton.Bottom : (int)FaceButton.Right);
            back.Select(index == 0 ? (int)FaceButton.Right : (int)FaceButton.Bottom);
            RefreshShortcuts();
        };
        confirm.ItemSelected += _ => { SelectConvention(); RefreshShortcuts(); };
        back.ItemSelected += _ => { SelectConvention(); RefreshShortcuts(); };
        symbols.ItemSelected += _ => RefreshShortcuts();
        Populate(_controls);
        // Each shortcut row (button and key) is a row; the rest is a list.
        SetFocusCycle(_content.FindChildren("*", "BaseButton", owned: false).OfType<BaseButton>()
            .Where(button => button.Visible && button.FocusMode != FocusModeEnum.None).ToList());
        conventions.GrabFocus();
    }

    private string ShortcutName(ShortcutAction action) => action switch
    {
        ShortcutAction.Menu => T("Ajustes (atajo alternativo)", "Settings (alternative shortcut)"),
        ShortcutAction.Interfaces => T("Cambiar de interfaz (atajo alternativo)", "Switch interface (alternative shortcut)"),
        ShortcutAction.ViewOptions => T("Opciones del juego", "Game options"),
        ShortcutAction.Search => T("Buscar", "Search"),
        ShortcutAction.Inspect => T("Inspeccionar", "Inspect"),
        ShortcutAction.Music => T("Mini reproductor (menú rápido de música)", "Mini player (music quick menu)"),
        _ => T("Menú universal", "Universal menu")
    };

    private string ConflictText(ShortcutConflict conflict)
    {
        string name = ShortcutName(conflict.Action), other = conflict.Other is { } with ? ShortcutName(with) : "";
        return conflict.Kind switch
        {
            ShortcutConflictKind.SameButton => T($"«{name}» y «{other}» usan el mismo botón.", $"“{name}” and “{other}” use the same button."),
            ShortcutConflictKind.SameKey => T($"«{name}» y «{other}» usan la misma tecla.", $"“{name}” and “{other}” use the same key."),
            ShortcutConflictKind.ConfirmOrBack => T($"«{name}» usa el botón de confirmar o volver.", $"“{name}” uses the confirm or back button."),
            ShortcutConflictKind.ButtonNotAllowed => T($"«{name}» usa un botón reservado para moverse o hacer zoom (cruceta, hombros o gatillos).",
                $"“{name}” uses a button kept for moving or zooming (D-pad, shoulders or triggers)."),
            _ => T($"«{name}» usa una tecla reservada (flechas, Enter, Esc, Mayús+Tab, espacio, Retroceso, + o -, o Mayús, Ctrl o Alt solas).",
                $"“{name}” uses a reserved key (arrows, Enter, Esc, Shift+Tab, space, Backspace, + or -, or Shift, Ctrl or Alt alone).")
        };
    }

    private OptionButton AddOptions(string label, string[] values)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var picker = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string value in values)
            picker.AddItem(value);
        row.AddChild(picker);
        _content.AddChild(row);
        return picker;
    }

    private static AudioStreamWav CreateClickSound()
    {
        const int rate = 22050;
        const int length = 880;
        var data = new byte[2 * length];
        for (int i = 0; i < length; i++)
        {
            short sample = (short)(Math.Sin(2 * Math.PI * 660 * i / rate) * (length - i) * 10);
            data[2 * i] = (byte)sample;
            data[2 * i + 1] = (byte)(sample >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
