using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private enum InputKind { Keyboard, Mouse, Controller }
    private enum ConnectionNotice { None, Connected, Disconnected }
    private readonly Label _inputHints = new();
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
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        layer.AddChild(_inputHints);
        _inputHints.MouseFilter = MouseFilterEnum.Ignore;
        _inputHints.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _inputHints.GrowVertical = GrowDirection.Begin;
        _inputHints.OffsetLeft = 16;
        _inputHints.OffsetRight = -16;
        _inputHints.OffsetBottom = -12;

        layer.AddChild(_noticePanel);
        _noticePanel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _noticePanel.GrowHorizontal = GrowDirection.Begin;
        _noticePanel.OffsetRight = -16;
        _noticePanel.OffsetTop = 16;
        _noticePanel.AddChild(_controllerNotice);

        _noticeTimer = new Godot.Timer { OneShot = true, WaitTime = 7 };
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
        // Closing the launcher always gives the desktop back.
        LeaveConsole();
    }

    private void TrackSubwindow(Node node)
    {
        if (node is Window window && IsAncestorOf(window))
            window.WindowInput += TrackInput;
    }

    public override void _Input(InputEvent input) => TrackInput(input);

    public override void _Process(double delta)
    {
        // An exclusive popup can discard mouse events outside its bounds.
        if (_lastInput == InputKind.Controller && DisplayServer.GetName() != "headless"
            && DisplayServer.WindowIsFocused() && DisplayServer.MouseGetPosition() != _mousePositionWhenHidden)
            SetInputKind(InputKind.Mouse);
    }

    private void TrackInput(InputEvent input)
    {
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

        if (_controls.Sounds && (input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel")))
        {
            _inputSound.Stream ??= _clickSound ??= CreateClickSound();
            _inputSound.Play();
        }
    }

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
        _noticePanel.Visible = _connectionNotice != ConnectionNotice.None;
        if (_connectedControllersLabel is not null)
            _connectedControllersLabel.Text = T($"Mandos detectados: {_connectedControllers.Count}", $"Controllers detected: {_connectedControllers.Count}");
    }

    private void ApplyControls(ControlPreferences controls)
    {
        _controls = controls;
        LauncherInput.Configure(controls);
        RefreshInputHints();
    }

    private void RefreshInputHints()
    {
        RefreshConnectionNotice();
        if (_lastInput == InputKind.Controller)
        {
            var symbols = _controls.Symbols == ControllerSymbols.Auto
                ? LauncherInput.DetectSymbols(Input.GetJoyName(_lastController))
                : _controls.Symbols;
            var confirm = LauncherInput.ButtonLabel(symbols, _controls.Confirm);
            var back = LauncherInput.ButtonLabel(symbols, _controls.Back);
            string menu = symbols switch
            {
                ControllerSymbols.PlayStation => "Options",
                ControllerSymbols.Nintendo => "+",
                _ => "Menu"
            };
            _inputHints.Text = T($"{confirm} Confirmar   {back} Volver   {menu} Menú", $"{confirm} Confirm   {back} Back   {menu} Menu");
        }
        else
        {
            _inputHints.Text = _lastInput == InputKind.Mouse
                ? T("Clic para seleccionar   F1 Menú", "Click to select   F1 Menu")
                : T("Enter Confirmar   Esc Volver   F1 Menú", "Enter Confirm   Esc Back   F1 Menu");
        }
    }

    private void ShowControls(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ShowProfiles(active);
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
        var status = new Label();
        _content.AddChild(status);
        var save = AddButton(T("Guardar controles", "Save controls"), () =>
        {
            if (confirm.Selected == back.Selected)
            {
                status.Text = T("Usa botones distintos para confirmar y volver.", "Use different buttons to confirm and go back.");
                return;
            }

            var updated = new ControlPreferences((ControllerSymbols)symbols.Selected, (FaceButton)confirm.Selected,
                (FaceButton)back.Selected, (NavigationInput)navigation.Selected, sounds.ButtonPressed);
            try
            {
                _database.Preferences.SaveControls(updated);
                ApplyControls(updated);
                ShowProfiles(active);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Controls save failed ({error.GetType().Name}).");
                status.Text = T("No se pudieron guardar los controles.", "Could not save controls.");
            }
        });
        AddButton(T("Valores predeterminados", "Defaults"), () => Populate(new ControlPreferences()));
        AddButton(T("Volver", "Back"), () => ShowProfiles(active));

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
        };
        confirm.ItemSelected += _ => SelectConvention();
        back.ItemSelected += _ => SelectConvention();
        Populate(_controls);
        conventions.GrabFocus();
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
