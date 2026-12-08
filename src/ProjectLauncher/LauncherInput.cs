using Godot;
using ProjectLauncher.Core;

internal static class LauncherInput
{
    private static readonly (StringName Action, JoyButton Button, JoyAxis Axis, float Value)[] Directions =
    [
        ("ui_left", JoyButton.DpadLeft, JoyAxis.LeftX, -1), ("ui_right", JoyButton.DpadRight, JoyAxis.LeftX, 1),
        ("ui_up", JoyButton.DpadUp, JoyAxis.LeftY, -1), ("ui_down", JoyButton.DpadDown, JoyAxis.LeftY, 1)
    ];

    public static void Configure(ControlPreferences settings)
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

        AddShortcut("launcher_menu", JoyButton.Start, Key.F1);
        AddShortcut("launcher_interfaces", JoyButton.Back, Key.F2);
        AddShortcut("launcher_view_options", JoyButton.Y, Key.F3);
        ReplaceButton("launcher_view_options", OptionsButton(settings));
        AddShortcut("launcher_inspect", JoyButton.X, Key.F4);
        ReplaceButton("launcher_inspect", InspectButton(settings));
        AddShortcut("launcher_music", JoyButton.RightStick, Key.F5);
        // The guide button (Xbox, PS or Home) opens the universal menu; Windows may keep it for the Game Bar, so F6 and the toolbar do too.
        AddShortcut("launcher_universal", JoyButton.Guide, Key.F6);
        ReplaceButton("launcher_music", MusicButton(settings));
    }

    /// <summary>
    /// The right stick press opens the music quick menu. When it inspects instead, the left stick press does, and
    /// when that one opens the toolbar too, the extra button (Share, Capture or Create) does.
    /// </summary>
    public static JoyButton MusicButton(ControlPreferences settings) =>
        InspectButton(settings) != JoyButton.RightStick ? JoyButton.RightStick
        : OptionsButton(settings) != JoyButton.LeftStick ? JoyButton.LeftStick : JoyButton.Misc1;

    /// <summary>The left face button inspects, unless it confirms or goes back; then the right stick press does.</summary>
    public static JoyButton InspectButton(ControlPreferences settings) =>
        settings.Confirm == FaceButton.Left || settings.Back == FaceButton.Left ? JoyButton.RightStick : JoyButton.X;

    public static JoyButton OptionsButton(ControlPreferences settings) =>
        settings.Confirm == FaceButton.Top || settings.Back == FaceButton.Top ? JoyButton.LeftStick : JoyButton.Y;

    private static void AddShortcut(string action, JoyButton button, Key key)
    {
        if (!InputMap.HasAction(action))
        {
            InputMap.AddAction(action);
            BindButton(action, button);
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        }
    }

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
