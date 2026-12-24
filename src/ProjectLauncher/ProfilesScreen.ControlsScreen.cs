using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Settings › Controls (look «Mando» of the canvas approved 2026-12-24): the controller drawn with what each of its
/// buttons does, and the keyboard apart. A label is pressed to give its action another button; the lines follow the
/// button an action really has, so they stay true with any convention or change.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>A place around the controller: the button its line reaches, where the label goes and the way of the line.</summary>
    public sealed record PadLine(JoyButton Button, float X, float Y, params float[] Line);

    private static readonly PadLine[] PadPlaces =
    [
        new(JoyButton.Back, 0, 36, 728, 206, 728, 36, 400, 36), new(JoyButton.Paddle1, 0, 404, 536, 390, 440, 390, 440, 404, 400, 404),
        new(JoyButton.Paddle2, 0, 500, 631, 370, 631, 500, 400, 500), new(JoyButton.Start, 1136, 36, 808, 206, 808, 36, 1136, 36),
        new(JoyButton.Y, 1136, 128, 912, 149, 912, 128, 1136, 128), new(JoyButton.B, 1136, 220, 977, 214, 1136, 220),
        new(JoyButton.A, 1136, 312, 933, 258, 1090, 258, 1090, 312, 1136, 312), new(JoyButton.X, 1136, 404, 868, 235, 868, 290, 1070, 290, 1070, 404, 1136, 404),
        new(JoyButton.RightStick, 1136, 500, 828, 374, 828, 500, 1136, 500)
    ];

    private static string ShortcutIcon(ShortcutAction action) => action switch
    {
        ShortcutAction.Menu => "settings", ShortcutAction.Interfaces => "interfaces", ShortcutAction.ViewOptions => "options", ShortcutAction.Search => "search",
        ShortcutAction.Inspect => "inspect", ShortcutAction.Music => "music", _ => "prism-grid"
    };

    /// <summary>The short name of an action, for its label beside the controller.</summary>
    private string ShortcutTitle(ShortcutAction action) => action switch
    {
        ShortcutAction.Menu => T("Ajustes", "Settings"),
        ShortcutAction.Interfaces => T("Cambiar de interfaz", "Switch interface"),
        ShortcutAction.Music => T("Mini reproductor", "Mini player"),
        _ => ShortcutName(action)
    };

    private void ShowControls(LauncherProfile active)
    {
        var (ui, board) = BeginPrism("ControlsScreen", () => ReturnToLauncher(active), active: active, hintBottom: 26);
        var page = LayPrismBoard(ui, board, T("Controles", "Controls"), " ", "Controls");
        _connectedControllersLabel = page.About;
        RefreshConnectionNotice();
        var custom = new Dictionary<ShortcutAction, ShortcutBinding>(_database.Shortcuts.Get());
        var (confirmFace, backFace) = (_controls.Confirm, _controls.Back);

        var padTab = IconChip(ui, "ControlsPadTab", T("Mando", "Controller"), "controller", true, 54);
        var keyTab = IconChip(ui, "ControlsKeyTab", T("Teclado", "Keyboard"), "keyboard", false, 54);
        page.Tools.AddChild(padTab);
        page.Tools.AddChild(keyTab);

        // ---- The controller ----
        var pad = ui.Column(20, "ControlsPad");
        pad.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.Main.AddChild(pad);
        var map = new Control { Name = "ControlsMap", CustomMinimumSize = ui.V(1536, 540), MouseFilter = MouseFilterEnum.Ignore };
        pad.AddChild(map);
        var drawing = new PrismPad(ui) { Name = "ControlsDrawing" };
        ui.At(map, drawing, 0, 0, 1536, 540);
        var padLabels = new Dictionary<ShortcutAction, PadLabel>();
        foreach (var action in ControlShortcuts.Actions)
        {
            var label = new PadLabel(ui, $"ShortcutPad{action}", ShortcutTitle(action), "", locked: false)
                { TooltipText = T($"Botón del mando para {ShortcutName(action)}", $"Controller button for {ShortcutName(action)}") };
            map.AddChild(label);
            padLabels[action] = label;
        }
        var confirmLabel = new PadLabel(ui, "ControlsConfirm", T("Confirmar", "Confirm"), "", locked: false);
        var backLabel = new PadLabel(ui, "ControlsBackButton", T("Volver o cancelar", "Back or cancel"), "", locked: false);
        map.AddChild(confirmLabel);
        map.AddChild(backLabel);
        var zoom = new PadLabel(ui, "ControlsShoulders", T("Cambiar y acercar", "Switch and zoom"), T("Hombros y gatillos", "Shoulders and triggers"), locked: true);
        var move = new PadLabel(ui, "ControlsStick", T("Moverse", "Move"), T("También la cruceta", "The D-pad too"), locked: true);
        map.AddChild(zoom);
        map.AddChild(move);
        ui.Place(zoom, 0, 92);
        ui.Place(move, 0, 184);

        var options = ui.Row(14, "ControlsOptions");
        pad.AddChild(options);
        PrismStepper Option(string name, string caption, string[] values)
        {
            var card = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 18, 14);
            SetWide(card);
            card.CustomMinimumSize = ui.V(100, 0);
            var picker = new PrismStepper(ui, name, caption, 48);
            foreach (string value in values)
                picker.AddItem(value);
            SetWide(picker);
            card.AddChild(ui.Field(caption, picker));
            options.AddChild(card);
            return picker;
        }
        var conventions = Option("ControlsConvention", T("Convención", "Convention"), [T("Occidental", "Western"), T("Oriental", "Eastern"), T("Personalizada", "Custom")]);
        var symbols = Option("ControlsSymbols", T("Símbolos", "Symbols"), [T("Automático", "Automatic"), "Xbox", "PlayStation", "Nintendo"]);
        var navigation = Option("ControlsNavigation", T("Navegación", "Navigation"), [T("Cruceta y stick", "D-pad and stick"), T("Solo cruceta", "D-pad only"), T("Solo stick", "Stick only")]);
        var sounds = new PrismToggle(ui, "ControlsSounds", T("Sonidos", "Sounds"), T("Al confirmar y volver", "On confirm and back"), _controls.Sounds, 112, 20, 18, edge: ui.EdgeLow);
        SetWide(sounds);
        options.AddChild(sounds);

        // ---- The keyboard ----
        var keys = ui.Column(22, "ControlsKeys");
        keys.SizeFlagsVertical = SizeFlags.ExpandFill;
        keys.Visible = false;
        page.Main.AddChild(keys);
        var keyGrid = PrismGrid(ui, "ControlsKeyGrid", 3, 16);
        keys.AddChild(keyGrid);
        var keyRows = new Dictionary<ShortcutAction, KeyRow>();
        ShortcutAction[] order = [ShortcutAction.Universal, ShortcutAction.Search, ShortcutAction.ViewOptions, ShortcutAction.Inspect, ShortcutAction.Music];
        foreach (var action in order.Concat(ControlShortcuts.Actions).Distinct())
        {
            var row = new KeyRow(ui, $"ShortcutKey{action}", ShortcutIcon(action), ShortcutTitle(action), 120, 54)
                { TooltipText = T($"Tecla para {ShortcutName(action)}", $"Key for {ShortcutName(action)}") };
            row.Line.AddChild(ui.Icon("edit", 20, ui.Main));
            keyGrid.AddChild(row);
            keyRows[action] = row;
        }
        for (int blank = keyRows.Count; blank % 3 != 0; blank++)
            keyGrid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        keys.AddChild(ui.Caption(T("Siempre iguales", "Always the same")));
        var fixedGrid = PrismGrid(ui, "ControlsFixedKeys", 3, 16);
        keys.AddChild(fixedGrid);
        foreach (var (title, key) in new[] { (T("Moverse", "Move"), T("Flechas", "Arrows")), (T("Confirmar", "Confirm"), "Enter"), (T("Volver", "Back"), "Esc") })
        {
            var row = new KeyRow(ui, $"ControlsFixed{key}", "lock", title, 74, 46) { Shown = key };
            row.Hold();
            fixedGrid.AddChild(row);
        }

        // ---- The foot: what is wrong, and the actions ----
        page.Main.AddChild(PrismUi.Spring(vertical: true));
        var foot = ui.Row(16);
        page.Main.AddChild(foot);
        var texts = ui.Column();
        SetWide(texts);
        foot.AddChild(texts);
        var shortcutStatus = ui.Label("", 17, 500, ui.Error, 24, wrap: true, name: "ShortcutStatus");
        var status = ui.Label("", 17, 500, ui.Error, 24, wrap: true, name: "ControlsStatus");
        texts.AddChild(shortcutStatus);
        texts.AddChild(status);
        var resetKeys = ui.Button("ControlsResetShortcuts", T("Restablecer atajos", "Reset shortcuts"), "refresh", height: 58);
        resetKeys.Visible = false;
        var defaults = ui.Button("ControlsDefaults", T("Valores predeterminados", "Defaults"), "refresh", height: 58);
        var save = ui.Button("ControlsSave", T("Guardar controles", "Save controls"), "check", PrismButton.Main, 58);
        foot.AddChild(resetKeys);
        foot.AddChild(defaults);
        foot.AddChild(save);
        var leave = ui.Back_("ControlsBack", T("Volver", "Back"));
        leave.Pressed += () => _back?.Invoke();
        page.Foot.AddChild(leave);

        ControlPreferences Chosen() => new((ControllerSymbols)symbols.Selected, confirmFace, backFace, (NavigationInput)navigation.Selected, sounds.ButtonPressed);

        foreach (var action in ControlShortcuts.Actions)
        {
            padLabels[action].Pressed += () => Capture(action, onPad: true);
            keyRows[action].Pressed += () => Capture(action, onPad: false);
        }
        confirmLabel.Pressed += () => CaptureFace(confirmLabel, confirm: true);
        backLabel.Pressed += () => CaptureFace(backLabel, confirm: false);
        padTab.Pressed += () => Tab(keyboard: false);
        keyTab.Pressed += () => Tab(keyboard: true);
        resetKeys.Pressed += () =>
        {
            custom.Clear();
            Refresh();
        };
        defaults.Pressed += () =>
        {
            custom.Clear();
            Populate(new ControlPreferences());
        };
        save.Pressed += () =>
        {
            var updated = Chosen();
            if (ControlShortcuts.Conflicts(updated, custom).Count > 0)
            {
                Refresh();
                status.Text = T("Resuelve los conflictos de los atajos antes de guardar.", "Resolve the shortcut conflicts before saving.");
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
        };
        conventions.ItemSelected += index =>
        {
            if (index == 2)
            {
                confirmLabel.GrabFocus();
                return;
            }
            (confirmFace, backFace) = index == 0 ? (FaceButton.Bottom, FaceButton.Right) : (FaceButton.Right, FaceButton.Bottom);
            Refresh();
        };
        symbols.ItemSelected += _ => Refresh();
        Populate(_controls);
        conventions.GrabFocus();
        RefreshInputHints();

        void Tab(bool keyboard)
        {
            (pad.Visible, keys.Visible) = (!keyboard, keyboard);
            (defaults.Visible, resetKeys.Visible) = (!keyboard, keyboard);
            ui.MarkChip(padTab, !keyboard);
            ui.MarkChip(keyTab, keyboard);
            padTab.Icon = UniversalIcons.Get("controller", ui.Pi(18));
            Wire();
        }

        void Populate(ControlPreferences settings)
        {
            symbols.Select((int)settings.Symbols);
            navigation.Select((int)settings.Navigation);
            (confirmFace, backFace) = (settings.Confirm, settings.Back);
            sounds.Set(settings.Sounds);
            Refresh();
        }

        void Refresh()
        {
            status.Text = "";
            conventions.Select((confirmFace, backFace) switch { (FaceButton.Bottom, FaceButton.Right) => 0, (FaceButton.Right, FaceButton.Bottom) => 1, _ => 2 });
            var settings = Chosen();
            var shown = settings.Symbols == ControllerSymbols.Auto ? CurrentSymbols() : settings.Symbols;
            var inputs = ControlShortcuts.Resolve(settings, custom);
            var labels = ControlShortcuts.Actions.Select(action => (Label: padLabels[action], Button: (JoyButton)inputs[action].Button))
                .Append((confirmLabel, (JoyButton)confirmFace)).Append((backLabel, (JoyButton)backFace)).ToList();
            var free = PadPlaces.ToList();
            var lines = new List<PadLine>();
            var homeless = new List<PadLabel>();
            foreach (var (label, button) in labels)
            {
                label.Shown = LauncherInput.ButtonName(button, shown);
                label.About = button is JoyButton.Paddle1 or JoyButton.Paddle2 or JoyButton.Paddle3 or JoyButton.Paddle4 ? T("Paleta trasera", "Back paddle") : "";
                // Each label beside the button it names; two on one button, or on one that is not drawn, take a free place without a line.
                if (free.FirstOrDefault(place => place.Button == button) is not { } place)
                {
                    homeless.Add(label);
                    continue;
                }
                free.Remove(place);
                lines.Add(place);
                ui.Place(label, place.X, place.Y - 36);
            }
            foreach (var (label, place) in homeless.Zip(free))
                ui.Place(label, place.X, place.Y - 36);
            drawing.Show(lines, button => LauncherInput.ButtonName(button, shown));
            zoom.Shown = LauncherInput.ButtonName(JoyButton.LeftShoulder, shown);
            move.Shown = "L";
            foreach (var action in ControlShortcuts.Actions)
            {
                keyRows[action].Shown = LauncherInput.KeyName((Key)inputs[action].Key);
                keyRows[action].About = T($"En el mando, {padLabels[action].Shown}", $"On the controller, {padLabels[action].Shown}");
            }
            shortcutStatus.Text = string.Join("\n", ControlShortcuts.Conflicts(settings, custom).Select(ConflictText));
            Wire();
        }

        void Wire()
        {
            Control[] tools = [padTab, keyTab], actions = [keys.Visible ? resetKeys : defaults, save];
            if (keys.Visible)
            {
                SetFocusRows(null, [tools, .. keyRows.Values.Cast<Control>().Chunk(3), actions, [leave]]);
                return;
            }
            PadLabel[] all = [.. padLabels.Values, confirmLabel, backLabel];
            var left = all.Where(label => label.Position.X < ui.Px(700)).OrderBy(label => label.Position.Y).ToArray();
            var right = all.Where(label => label.Position.X >= ui.Px(700)).OrderBy(label => label.Position.Y).ToArray();
            Control[] picks = [conventions, symbols, navigation, sounds];
            SetFocusRows(null, tools, picks, actions, [leave]);
            // The two columns of labels, between the tabs and the pickers.
            LinkFocus(left, vertical: true);
            LinkFocus(right, vertical: true);
            foreach (var (column, other, up, down) in new[] { (left, right, (Control)padTab, picks[0]), (right, left, (Control)keyTab, picks[3]) })
            {
                if (column.Length == 0)
                    continue;
                foreach (var label in column)
                {
                    var across = other.MinBy(each => Math.Abs(each.Position.Y - label.Position.Y)) ?? label;
                    label.FocusNeighborLeft = label.FocusNeighborRight = label.GetPathTo(across);
                }
                column[0].FocusNeighborTop = column[0].GetPathTo(up);
                column[^1].FocusNeighborBottom = column[^1].GetPathTo(down);
                up.FocusNeighborBottom = up.GetPathTo(column[0]);
                down.FocusNeighborTop = down.GetPathTo(column[^1]);
            }
        }

        // ---- Another button or key ----

        void Capture(ShortcutAction action, bool onPad)
        {
            Control target = onPad ? padLabels[action] : keyRows[action];
            if (onPad)
                padLabels[action].Waiting(T("Pulsa un botón… Esc cancela", "Press a button… Esc cancels"));
            else
                keyRows[action].Waiting(T("Pulsa una tecla… Esc cancela", "Press a key… Esc cancels"));
            _shortcutCapture = input =>
            {
                if (!IsInstanceValid(target))
                    return;
                var own = custom.GetValueOrDefault(action) ?? new ShortcutBinding();
                switch (input)
                {
                    case InputEventJoypadButton joy when onPad && (int)joy.ButtonIndex != (int)backFace:
                        custom[action] = own with { Button = (int)joy.ButtonIndex };
                        break;
                    case InputEventKey key when !onPad && key.Keycode != Key.Escape && LauncherInput.ShortcutKey(key) is { } code:
                        custom[action] = own with { Key = code };
                        break;
                }
                Done(target);
            };
        }

        void CaptureFace(PadLabel target, bool confirm)
        {
            target.Waiting(T("Pulsa uno de los cuatro… Esc cancela", "Press one of the four… Esc cancels"));
            _shortcutCapture = input =>
            {
                if (!IsInstanceValid(target))
                    return;
                if (input is InputEventJoypadButton joy && (int)joy.ButtonIndex is >= 0 and <= 3 and var pressed)
                {
                    // The two never share a button: taking the other one's exchanges them.
                    var face = (FaceButton)pressed;
                    if (confirm)
                        (confirmFace, backFace) = (face, face == backFace ? confirmFace : backFace);
                    else
                        (backFace, confirmFace) = (face, face == confirmFace ? backFace : confirmFace);
                }
                Done(target);
            };
        }

        void Done(Control target)
        {
            foreach (var label in padLabels.Values.Append(confirmLabel).Append(backLabel))
                label.Waiting(null);
            foreach (var row in keyRows.Values)
                row.Waiting(null);
            Refresh();
            if (target.IsVisibleInTree())
                target.GrabFocus();
        }
    }
}

/// <summary>A button or a key in its small box, as it is written on it.</summary>
public sealed partial class KeyCap : PanelContainer
{
    private readonly Label _text;
    public string Text { get => _text.Text; set => _text.Text = value; }

    public KeyCap(PrismUi ui, float width, string text = "")
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        CustomMinimumSize = new Vector2(ui.Px(width), ui.Ph(46));
        AddThemeStyleboxOverride("panel", ui.Box(ui.Back, 12, 2, ui.EdgeStrong, 10));
        AddChild(_text = ui.Label(text, 18, 700, align: HorizontalAlignment.Center));
    }
}

/// <summary>The label of an action beside the controller: the button it has, its name and a pencil, or a lock when it never changes.</summary>
public sealed partial class PadLabel : PrismCard
{
    private readonly KeyCap _cap;
    private readonly Label _about;
    private readonly string _name;

    public PadLabel(PrismUi ui, string name, string title, string about, bool locked) : base(name, ui.Px(72))
    {
        _name = title;
        AccessibilityName = title;
        CustomMinimumSize = ui.V(400, 72);
        ui.Paint(this, ui.Card, locked ? ui.EdgeLow : ui.EdgeStrong, ui.Text, 16);
        Pad(ui, 16, 6, 16, 6);
        var row = ui.Row(14);
        Content.AddChild(row);
        row.AddChild(_cap = new KeyCap(ui, 64));
        var texts = ui.Two(title, about, 19);
        row.AddChild(texts);
        _about = texts.GetChild<Label>(1);
        row.AddChild(ui.Icon(locked ? "lock" : "edit", 20, locked ? ui.Faint : ui.Main));
        if (locked)
        {
            FocusMode = FocusModeEnum.None;
            MouseFilter = MouseFilterEnum.Ignore;
        }
    }

    /// <summary>The button, as it is written on the controller.</summary>
    public string Shown
    {
        get => _cap.Text;
        set => (_cap.Text, AccessibilityName) = (value, $"{_name}: {value}");
    }

    /// <summary>Where the button is, when its place is not evident.</summary>
    public string About { set => (_about.Text, _about.Visible) = (value, value.Length > 0); }

    /// <summary>What to press while it waits for its new button; null when it no longer waits.</summary>
    public void Waiting(string? text) => About = text ?? "";
}

/// <summary>An action with its key at the end.</summary>
public sealed partial class KeyRow : PrismLine
{
    private readonly KeyCap _cap;

    public KeyRow(PrismUi ui, string name, string icon, string title, float height, float hex) : base(ui, name, icon, title, "", height, 21, hex)
    {
        Line.AddChild(_cap = new KeyCap(ui, 110));
    }

    public string Shown { get => _cap.Text; set => _cap.Text = value; }

    public void Waiting(string? text)
    {
        if (text is not null)
            About = text;
    }
}

/// <summary>The controller of the Controls screen, with the lines from its buttons to their labels.</summary>
public sealed partial class PrismPad(PrismUi ui) : Control
{
    private IReadOnlyList<ProfilesScreen.PadLine> _lines = [];
    private Func<JoyButton, string> _name = _ => "";

    public void Show(IReadOnlyList<ProfilesScreen.PadLine> lines, Func<JoyButton, string> name)
    {
        (_lines, _name) = (lines, name);
        QueueRedraw();
    }

    public override void _Draw()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Vector2 P(float x, float y) => new(ui.Px(x), ui.Px(y));
        void Shape(Vector2[] points, Color fill, Color? edge, float width)
        {
            DrawColoredPolygon(points, fill);
            if (edge is { } color)
                DrawPolyline([.. points, points[0]], color, ui.Px(width), true);
        }
        Vector2[] Rounded(float x, float y, float w, float h, float r)
        {
            var points = new List<Vector2>();
            foreach (var (cx, cy, from) in new[] { (x + r, y + r, 180), (x + w - r, y + r, 270), (x + w - r, y + h - r, 0), (x + r, y + h - r, 90) })
                for (int step = 0; step <= 8; step++)
                {
                    float angle = Mathf.DegToRad(from + step * 90 / 8f);
                    points.Add(P(cx + MathF.Cos(angle) * r, cy + MathF.Sin(angle) * r));
                }
            return [.. points];
        }
        void Disc(float x, float y, float radius, Color fill, Color? edge = null, float width = 3)
        {
            DrawCircle(P(x, y), ui.Px(radius), fill, true, -1, true);
            if (edge is { } color)
                DrawArc(P(x, y), ui.Px(radius), 0, MathF.Tau, 48, color, ui.Px(width), true);
        }

        Shape(Rounded(560, 84, 112, 44, 18), ui.Badge, null, 0);
        Shape(Rounded(864, 84, 112, 44, 18), ui.Badge, null, 0);
        // The body, by its curves.
        float[][] curves =
        [
            [936, 108, 1000, 108, 1022, 160, 1040, 260], [1040, 260, 1056, 350, 1062, 452, 1008, 462], [1008, 462, 956, 470, 938, 396, 896, 382],
            [896, 382, 853, 382, 683, 382, 640, 382], [640, 382, 598, 396, 580, 470, 528, 462], [528, 462, 474, 452, 480, 350, 496, 260], [496, 260, 514, 160, 536, 108, 600, 108]
        ];
        var body = new List<Vector2>();
        foreach (var c in curves)
            for (int step = 0; step < 16; step++)
                body.Add(P(c[0], c[1]).BezierInterpolate(P(c[2], c[3]), P(c[4], c[5]), P(c[6], c[7]), step / 16f));
        Shape([.. body], ui.PanelLight, ui.Stroke, 3);
        Shape([P(768, 130), P(806, 152), P(768, 174), P(730, 152)], ui.Badge, null, 0);
        Disc(630, 216, 42, ui.Back, ui.Stroke);
        Disc(630, 216, 25, ui.Badge);
        Shape([P(682, 296), P(710, 296), P(710, 320), P(734, 320), P(734, 348), P(710, 348), P(710, 372), P(682, 372), P(682, 348), P(658, 348), P(658, 320), P(682, 320)], ui.Back, ui.Stroke, 2.5f);
        Disc(828, 338, 36, ui.Back, ui.Stroke);
        Disc(828, 338, 22, ui.Badge);
        Shape(Rounded(712, 206, 32, 18, 8.9f), ui.Back, ui.Stroke, 2);
        Shape(Rounded(792, 206, 32, 18, 8.9f), ui.Back, ui.Stroke, 2);
        var font = PrismUi.Face(700);
        int size = ui.Fs(19);
        foreach (var (button, x, y) in new[] { (JoyButton.Y, 912f, 170f), (JoyButton.X, 868f, 214f), (JoyButton.B, 956f, 214f), (JoyButton.A, 912f, 258f) })
        {
            Disc(x, y, 21, ui.Back, ui.Stroke, 2.5f);
            string text = _name(button);
            var measure = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
            DrawString(font, P(x, y) + new Vector2(-measure.X / 2, (font.GetAscent(size) - font.GetDescent(size)) / 2), text, HorizontalAlignment.Left, -1, size, ui.Text);
        }
        // The paddles are at the back: only their outline shows.
        foreach (var (x, y) in new[] { (536f, 380f), (600f, 350f) })
        {
            var outline = Rounded(x, y, 62, 20, 9.9f);
            for (int index = 0; index < outline.Length; index += 4)
                DrawLine(outline[index], outline[(index + 1) % outline.Length], ui.Faint, ui.Px(2.5f), true);
            DrawDashedLine(P(x + 10, y), P(x + 52, y), ui.Faint, ui.Px(2.5f), ui.Px(6));
            DrawDashedLine(P(x + 10, y + 20), P(x + 52, y + 20), ui.Faint, ui.Px(2.5f), ui.Px(6));
        }
        foreach (var points in _lines.Select(line => line.Line).Append([572, 94, 460, 94, 460, 128, 400, 128]).Append([588, 216, 400, 220]))
        {
            Vector2[] placed = [.. Enumerable.Range(0, points.Length / 2).Select(index => P(points[index * 2], points[index * 2 + 1]))];
            DrawPolyline(placed, ui.Bar, ui.Px(2.5f), true);
            DrawCircle(placed[0], ui.Px(6), ui.Main, true, -1, true);
        }
    }
}
