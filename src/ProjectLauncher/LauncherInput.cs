using Godot;
using ProjectLauncher.Core;

internal static class LauncherInput
{
    private static readonly (StringName Action, JoyButton Button, JoyAxis Axis, float Value)[] Directions =
    [
        ("ui_left", JoyButton.DpadLeft, JoyAxis.LeftX, -1), ("ui_right", JoyButton.DpadRight, JoyAxis.LeftX, 1),
        ("ui_up", JoyButton.DpadUp, JoyAxis.LeftY, -1), ("ui_down", JoyButton.DpadDown, JoyAxis.LeftY, 1)
    ];

    public static void Configure(ControlPreferences settings, IReadOnlyDictionary<ShortcutAction, ShortcutBinding>? custom = null)
    {
        ReplaceButton("ui_accept", (JoyButton)settings.Confirm);
        ReplaceButton("ui_cancel", (JoyButton)settings.Back);
        foreach (var (action, button, axis, value) in Directions)
        {
            ClearControllerEvents(action);
            if (settings.Navigation != NavigationInput.Stick)
                BindButton(action, button);
            if (settings.Navigation != NavigationInput.Dpad)
                InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Device = -1, Axis = axis, AxisValue = value });
        }

        Shortcuts = ControlShortcuts.Resolve(settings, custom ?? new Dictionary<ShortcutAction, ShortcutBinding>());
        foreach (var (action, input) in Shortcuts)
        {
            StringName name = ActionName(action);
            if (!InputMap.HasAction(name))
                InputMap.AddAction(name);
            Input.ActionRelease(name);
            InputMap.ActionEraseEvents(name);
            BindButton(name, (JoyButton)input.Button);
            InputMap.ActionAddEvent(name, KeyEvent(input.Key));
        }
        // Guide stays a second way to the universal menu while no shortcut takes it (Windows may keep it for itself).
        if (ControlShortcuts.GuideOpensUniversal(Shortcuts))
            BindButton(ActionName(ShortcutAction.Universal), JoyButton.Guide);
    }

    /// <summary>The shortcuts in effect since the last <see cref="Configure"/>.</summary>
    public static IReadOnlyDictionary<ShortcutAction, ShortcutInput> Shortcuts { get; private set; } =
        ControlShortcuts.Resolve(new ControlPreferences(), new Dictionary<ShortcutAction, ShortcutBinding>());

    public static JoyButton Button(ShortcutAction action) => (JoyButton)Shortcuts[action].Button;

    public static Key KeyOf(ShortcutAction action) => (Key)Shortcuts[action].Key;

    /// <summary>The input action of a shortcut: launcher_menu, launcher_interfaces and so on.</summary>
    public static StringName ActionName(ShortcutAction action) => action switch
    {
        ShortcutAction.Menu => "launcher_menu",
        ShortcutAction.Interfaces => "launcher_interfaces",
        ShortcutAction.ViewOptions => "launcher_view_options",
        ShortcutAction.Inspect => "launcher_inspect",
        ShortcutAction.Music => "launcher_music",
        ShortcutAction.Search => "launcher_search",
        _ => "launcher_universal"
    };

    /// <summary>"F4 / R3": how to press a shortcut, for the hints and tutorials.</summary>
    public static string Describe(ShortcutAction action, ControllerSymbols symbols) =>
        $"{KeyName(KeyOf(action))} / {ButtonName(Button(action), symbols)}";

    public static string KeyName(Key key) => OS.GetKeycodeString(key);

    /// <summary>
    /// A held left stick repeats at an even pace, without the speeding up of the D-pad and the keys: a stick is held
    /// slightly off centre and has no click, so a growing pace runs past the game the player wanted (instrucción del
    /// usuario, 2026-12-18). Seconds to the first repeat and between repeats.
    /// </summary>
    public const double StickRepeatDelay = 0.42, StickRepeatEvery = 0.2;

    /// <summary>Whether a direction press comes from a stick rather than the D-pad or a key.</summary>
    public static bool FromStick(InputEvent input) => input is InputEventJoypadMotion;

    /// <summary>Marks the repeats of a held controller direction, which the controller itself never sends.</summary>
    public static readonly StringName RepeatMeta = "launcher_repeat";

    /// <summary>A repeated direction: a held key (the system repeats it) or a held controller direction.</summary>
    public static bool IsRepeat(InputEvent input) => input.IsEcho() || input.HasMeta(RepeatMeta);

    /// <summary>The key event of a shortcut key: its physical code and the modifiers it needs (Ctrl+F).</summary>
    public static InputEventKey KeyEvent(long key) => new()
    {
        PhysicalKeycode = (Key)(key & ControlShortcuts.KeyCodeMask),
        CtrlPressed = (key & ControlShortcuts.KeyMaskCtrl) != 0,
        ShiftPressed = (key & ControlShortcuts.KeyMaskShift) != 0,
        AltPressed = (key & ControlShortcuts.KeyMaskAlt) != 0,
        MetaPressed = (key & ControlShortcuts.KeyMaskMeta) != 0
    };

    /// <summary>A pressed key as a shortcut key: its code with the modifiers held, or null for a modifier alone.</summary>
    public static long? ShortcutKey(InputEventKey key)
    {
        var code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (code is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta)
            return null;
        return (long)code | ((long)key.GetModifiersMask() & (ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyMaskShift
            | ControlShortcuts.KeyMaskAlt | ControlShortcuts.KeyMaskMeta));
    }

    /// <summary>
    /// Whether a key press is exactly one of the shortcuts. Tab is also the focus key of the interface, so a shortcut
    /// on it has to act before the focus moves.
    /// </summary>
    public static bool IsShortcutKey(InputEvent input) =>
        input is InputEventKey { Pressed: true } && ControlShortcuts.Actions.Any(action => input.IsActionPressed(ActionName(action), false, true));

    /// <summary>A controller button's name in the symbols in use (face buttons) or its usual name.</summary>
    public static string ButtonName(JoyButton button, ControllerSymbols symbols) => button switch
    {
        <= JoyButton.Y => ButtonLabel(symbols, (FaceButton)(int)button),
        JoyButton.Back => symbols == ControllerSymbols.PlayStation ? "Share" : symbols == ControllerSymbols.Nintendo ? "−" : "View",
        JoyButton.Guide => symbols == ControllerSymbols.PlayStation ? "PS" : symbols == ControllerSymbols.Nintendo ? "Home" : "Xbox",
        JoyButton.Start => symbols == ControllerSymbols.PlayStation ? "Options" : symbols == ControllerSymbols.Nintendo ? "+" : "Menu",
        JoyButton.LeftShoulder => symbols == ControllerSymbols.PlayStation ? "L1" : symbols == ControllerSymbols.Nintendo ? "L" : "LB",
        JoyButton.RightShoulder => symbols == ControllerSymbols.PlayStation ? "R1" : symbols == ControllerSymbols.Nintendo ? "R" : "RB",
        JoyButton.LeftStick => "L3",
        JoyButton.RightStick => "R3",
        JoyButton.Misc1 => symbols == ControllerSymbols.Nintendo ? "Capture" : symbols == ControllerSymbols.PlayStation ? "Mic" : "Share",
        JoyButton.Touchpad => "Touchpad",
        >= JoyButton.Paddle1 and <= JoyButton.Paddle4 => $"P{(int)button - (int)JoyButton.Paddle1 + 1}",
        _ => button.ToString()
    };

    /// <summary>A trigger's name in the symbols in use: L2 / R2, ZL / ZR or LT / RT.</summary>
    public static string TriggerName(bool left, ControllerSymbols symbols) => symbols switch
    {
        ControllerSymbols.PlayStation => left ? "L2" : "R2",
        ControllerSymbols.Nintendo => left ? "ZL" : "ZR",
        _ => left ? "LT" : "RT"
    };

    private static void ReplaceButton(StringName action, JoyButton button)
    {
        ClearControllerEvents(action);
        BindButton(action, button);
    }

    private static void ClearControllerEvents(StringName action)
    {
        Input.ActionRelease(action);
        foreach (var input in InputMap.ActionGetEvents(action))
        {
            if (input is InputEventJoypadButton or InputEventJoypadMotion)
                InputMap.ActionEraseEvent(action, input);
        }
    }

    private static void BindButton(StringName action, JoyButton button) =>
        InputMap.ActionAddEvent(action, new InputEventJoypadButton { Device = -1, ButtonIndex = button });

    public static ControllerSymbols DetectSymbols(string controllerName)
    {
        if (controllerName.Contains("playstation", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("dualshock", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("dualsense", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("sony", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("ps4", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("ps5", StringComparison.OrdinalIgnoreCase))
            return ControllerSymbols.PlayStation;
        if (controllerName.Contains("nintendo", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("switch", StringComparison.OrdinalIgnoreCase)
            || controllerName.Contains("joy-con", StringComparison.OrdinalIgnoreCase))
            return ControllerSymbols.Nintendo;
        return ControllerSymbols.Xbox;
    }

    public static string ButtonLabel(ControllerSymbols symbols, FaceButton button) => symbols switch
    {
        ControllerSymbols.PlayStation => new[] { "✕", "○", "□", "△" }[(int)button],
        ControllerSymbols.Nintendo => new[] { "B", "A", "Y", "X" }[(int)button],
        _ => new[] { "A", "B", "X", "Y" }[(int)button]
    };
}
