using Godot;

internal static class LauncherInput
{
    public static void Configure()
    {
        BindButton("ui_accept", JoyButton.A);
        BindButton("ui_cancel", JoyButton.B);

        InputMap.ActionAddEvent("ui_left", new InputEventJoypadMotion { Device = -1, Axis = JoyAxis.LeftX, AxisValue = -1 });
        InputMap.ActionAddEvent("ui_right", new InputEventJoypadMotion { Device = -1, Axis = JoyAxis.LeftX, AxisValue = 1 });
        InputMap.ActionAddEvent("ui_up", new InputEventJoypadMotion { Device = -1, Axis = JoyAxis.LeftY, AxisValue = -1 });
        InputMap.ActionAddEvent("ui_down", new InputEventJoypadMotion { Device = -1, Axis = JoyAxis.LeftY, AxisValue = 1 });
    }

    private static void BindButton(StringName action, JoyButton button)
    {
        var binding = new InputEventJoypadButton { Device = -1, ButtonIndex = button };
        if (!InputMap.ActionHasEvent(action, binding))
            InputMap.ActionAddEvent(action, binding);
    }
}
