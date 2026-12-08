using Godot;

public partial class ProfilesScreen
{
    /// <param name="over">
    /// A window that stays open under this one (a secondary window, R1). The new window is its child, so the engine
    /// does not close the first one when the second takes the focus, and Back returns to it.
    /// </param>
    private (PopupPanel Dialog, VBoxContainer Body, Button Apply, Button Cancel) CreatePreferencesDialog(
        string name, string title, Control? opener, Window? over = null)
    {
        // Universal windows have one style whatever interface is under them (R1; final design in R2).
        var dialog = new PopupPanel { Name = name, Exclusive = true, Transient = true, WrapControls = false,
            Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast) };
        _windowLayer.Declare(dialog, opener);
        var bounds = new Control();
        var margin = new MarginContainer();
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{edge}", 16);
        var frame = new VBoxContainer();
        frame.AddThemeConstantOverride("separation", 10);
        frame.AddChild(new Label { Text = title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            FollowFocus = true,
            FocusMode = FocusModeEnum.None
        };
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(body);
        frame.AddChild(scroll);

        var actions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var cancel = new Button { Name = "Cancel", Text = T("Cancelar", "Cancel") };
        var apply = new Button { Name = "Apply", Text = T("Aplicar", "Apply") };
        actions.AddChild(cancel);
        actions.AddChild(apply);
        frame.AddChild(actions);
        margin.AddChild(frame);
        bounds.AddChild(margin);
        dialog.AddChild(bounds);
        if (over is not null && IsInstanceValid(over) && over.Visible)
            over.AddChild(dialog);
        else
            AddChild(dialog);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        cancel.Pressed += dialog.Hide;
        dialog.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel") && !body.FindChildren("*", "OptionButton", owned: false)
                .OfType<OptionButton>().Any(option => option.GetPopup().Visible))
            {
                dialog.SetInputAsHandled();
                dialog.Hide();
            }
        };
        dialog.PopupHide += () =>
        {
            dialog.QueueFree();
            // The common layer validates the opener: a row, a hidden or a freed control hands the focus elsewhere.
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                RestoreFocus(opener);
        };
        return (dialog, body, apply, cancel);
    }

    private void OpenPreferencesDialog(PopupPanel dialog, Vector2I maximum, Control initialFocus)
    {
        var viewport = GetWindow().Size;
        var size = new Vector2I(Mathf.Clamp(viewport.X - 24, 1, maximum.X), Mathf.Clamp(viewport.Y - 24, 1, maximum.Y));
        dialog.PopupOnParent(new Rect2I((viewport - size) / 2, size));
        initialFocus.GrabFocus();
    }

    private static void SetPreferencesFocus(Button apply, Button cancel, params BaseButton[] fields)
    {
        BaseButton[] route = [.. fields.Where(field => !field.Disabled), .. new[] { apply, cancel }.Where(button => !button.Disabled)];
        SetFocusCycle(route);
        apply.FocusNeighborLeft = apply.FocusNeighborRight = apply.GetPathTo(cancel);
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(apply.Disabled ? cancel : apply);
    }

    private static void SetFocusCycle(IReadOnlyList<Control> route)
    {
        for (int index = 0; index < route.Count; index++)
        {
            var element = route[index];
            element.FocusNeighborTop = element.FocusPrevious = element.GetPathTo(route[(index + route.Count - 1) % route.Count]);
            element.FocusNeighborBottom = element.FocusNext = element.GetPathTo(route[(index + 1) % route.Count]);
        }
    }
}
