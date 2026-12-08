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
            InputMap.ActionAddEvent(name, new InputEventKey { PhysicalKeycode = (Key)input.Key });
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

    /// <summary>A controller button's name in the symbols in use (face buttons) or its usual name.</summary>
    public static string ButtonName(JoyButton button, ControllerSymbols symbols) => button switch
    {
        <= JoyButton.Y => ButtonLabel(symbols, (FaceButton)(int)button),
        JoyButton.Back => symbols == ControllerSymbols.PlayStation ? "Share" : symbols == ControllerSymbols.Nintendo ? "−" : "View",
        JoyButton.Guide => symbols == ControllerSymbols.PlayStation ? "PS" : symbols == ControllerSymbols.Nintendo ? "Home" : "Xbox",
        JoyButton.Start => symbols == ControllerSymbols.PlayStation ? "Options" : symbols == ControllerSymbols.Nintendo ? "+" : "Menu",
        JoyButton.LeftStick => "L3",
        JoyButton.RightStick => "R3",
        JoyButton.Misc1 => symbols == ControllerSymbols.Nintendo ? "Capture" : symbols == ControllerSymbols.PlayStation ? "Mic" : "Share",
        JoyButton.Touchpad => "Touchpad",
        >= JoyButton.Paddle1 and <= JoyButton.Paddle4 => $"P{(int)button - (int)JoyButton.Paddle1 + 1}",
        _ => button.ToString()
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
