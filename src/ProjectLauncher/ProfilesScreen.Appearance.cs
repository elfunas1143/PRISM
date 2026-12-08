using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private static readonly int[] TextSizes = [100, 115, 130, 145];
    private static readonly int[] FrameRates = [30, 60, 120, 144, 0];
    private static readonly DisplayPreferences[] AppearancePresets =
    [
        DisplayPreferences.Default, new(130, true, true, 60), new(100, false, true, 30)
    ];

    private int HeadingSize => (int)(28 * _display.TextPercent / 100 * _uiScale);

    /// <summary>
    /// Automatic scale of the text for the window size (R1): 1 up to 1080p, growing with larger windows (1440p,
    /// 4K, ultrawide) in quarter steps, so the launcher stays readable at native resolution. Everything still renders
    /// at the native resolution; only the text and what depends on it grow. Per-element scaling comes with each
    /// interface's redesign and R17.
    /// </summary>
    private float _uiScale = 1;

    public static float UiScaleFor(Vector2 size) =>
        Mathf.Clamp(Mathf.Floor(Mathf.Min(size.Y / 1080f, size.X / 1600f) * 4) / 4, 1, 2);

    private void RefreshUiScale()
    {
        float scale = UiScaleFor(GetViewportRect().Size);
        if (Mathf.IsEqualApprox(scale, _uiScale))
            return;
        _uiScale = scale;
        ApplyAppearance(_display);
    }

    private void ApplyAppearance(DisplayPreferences preferences)
    {
        _display = preferences;
        Theme = AppearanceTheme(preferences, _uiScale);
        RenderingServer.SetDefaultClearColor(preferences.HighContrast ? Colors.Black : _style.Background);
        Engine.MaxFps = preferences.Fps;
        _controllerNotice.AddThemeFontSizeOverride("font_size", Theme.DefaultFontSize);
        RefreshInputHints();
    }

    private static Theme AppearanceTheme(DisplayPreferences preferences, float scale = 1)
    {
        var theme = new Theme { DefaultFontSize = (int)(16 * preferences.TextPercent / 100 * scale) };
        if (!preferences.HighContrast)
            return theme;

        foreach (string type in new[] { "Button", "OptionButton", "LineEdit", "Label", "CheckBox" })
        {
            theme.SetColor("font_color", type, Colors.White);
            theme.SetColor("font_hover_color", type, Colors.White);
            theme.SetColor("font_pressed_color", type, Colors.White);
            theme.SetColor("font_focus_color", type, Colors.White);
            theme.SetColor("font_placeholder_color", type, Colors.White);
        }

        var face = new StyleBoxFlat
        {
            BgColor = Colors.Black, BorderColor = Colors.White,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4
        };
        var focus = new StyleBoxFlat
        {
            DrawCenter = false, BorderColor = Colors.Yellow,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2
        };
        foreach (string type in new[] { "Button", "OptionButton", "LineEdit" })
        {
            theme.SetStylebox("normal", type, face);
            theme.SetStylebox("focus", type, focus);
        }
        return theme;
    }

    private void ShowAppearancePreview(DisplayPreferences initial, Action<DisplayPreferences> save, Button opener)
    {
        var dialog = new ConfirmationDialog
        {
            Title = T("Apariencia", "Appearance"),
            OkButtonText = T("Aplicar", "Apply"),
            CancelButtonText = T("Cancelar", "Cancel"),
            Exclusive = true,
            Transient = true
        };
        var fields = new VBoxContainer();
        dialog.AddChild(fields);
        var presets = Picker(T("Preajuste", "Preset"),
            [T("Estándar", "Standard"), T("Lectura", "Reading"), T("Bajo consumo", "Low power"), T("Personalizado", "Custom")]);
        var text = Picker(T("Tamaño del texto", "Text size"), TextSizes.Select(value => $"{value}%").ToArray());
        var fps = Picker(T("Límite de FPS", "FPS limit"), FrameRates.Select(value => value == 0 ? T("Ilimitado", "Unlimited") : value.ToString()).ToArray());
        var contrast = new CheckBox { Text = T("Alto contraste", "High contrast") };
        var reducedMotion = new CheckBox { Text = T("Reducir movimiento", "Reduce motion") };
        fields.AddChild(contrast);
        fields.AddChild(reducedMotion);

        DisplayPreferences Read() => new(TextSizes[text.Selected], contrast.ButtonPressed, reducedMotion.ButtonPressed, FrameRates[fps.Selected]);
        void Preview()
        {
            var choice = Read();
            int index = System.Array.IndexOf(AppearancePresets, choice);
            presets.Select(index < 0 ? AppearancePresets.Length : index);
            dialog.Theme = AppearanceTheme(choice, _uiScale);
        }

        void Load(DisplayPreferences choice)
        {
            text.Select(System.Array.IndexOf(TextSizes, choice.TextPercent));
            fps.Select(System.Array.IndexOf(FrameRates, choice.Fps));
            contrast.SetPressedNoSignal(choice.HighContrast);
            reducedMotion.SetPressedNoSignal(choice.ReduceMotion);
            Preview();
        }

        presets.ItemSelected += index =>
        {
            if (index < AppearancePresets.Length)
                Load(AppearancePresets[index]);
            else
                text.GrabFocus();
        };
        text.ItemSelected += _ => Preview();
        fps.ItemSelected += _ => Preview();
        contrast.Toggled += _ => Preview();
        reducedMotion.Toggled += _ => Preview();
        dialog.Confirmed += () => save(Read());
        dialog.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel")
                || presets.GetPopup().Visible || text.GetPopup().Visible || fps.GetPopup().Visible)
                return;
            dialog.SetInputAsHandled();
            dialog.Hide();
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                dialog.QueueFree();
                opener.GrabFocus();
            }
        };
        // R2: over an open universal window (the menu) it nests as its child, like the universal windows.
        if (_windowLayer.Active is { Visible: true } over)
            over.AddChild(dialog);
        else
            AddChild(dialog);
        Button apply = dialog.GetOkButton();
        Button cancel = dialog.GetCancelButton();
        Control[] focusOrder = [presets, text, fps, contrast, reducedMotion, apply, cancel];
        for (int index = 0; index < focusOrder.Length; index++)
        {
            Control field = focusOrder[index];
            Control previous = focusOrder[(index + focusOrder.Length - 1) % focusOrder.Length];
            Control next = focusOrder[(index + 1) % focusOrder.Length];
            field.FocusNeighborTop = field.GetPathTo(previous);
            field.FocusNeighborBottom = field.GetPathTo(next);
            field.FocusPrevious = field.GetPathTo(previous);
            field.FocusNext = field.GetPathTo(next);
        }
        cancel.FocusNeighborTop = cancel.GetPathTo(reducedMotion);
        apply.FocusNeighborLeft = apply.FocusNeighborRight = apply.GetPathTo(cancel);
        cancel.FocusNeighborLeft = cancel.FocusNeighborRight = cancel.GetPathTo(apply);
        Load(initial);
        dialog.PopupCentered(new Vector2I(460, 310));
        presets.GrabFocus();

        OptionButton Picker(string caption, IReadOnlyList<string> values)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var picker = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (string value in values)
                picker.AddItem(value);
            row.AddChild(picker);
            fields.AddChild(row);
            return picker;
        }
    }

    private void TransitionScreen()
    {
        _transition?.Kill();
        _content.Modulate = Colors.White;
        if (_display.ReduceMotion)
            return;
        _content.Modulate = new Color(1, 1, 1, 0.8f);
        _transition = CreateTween();
        _transition.TweenProperty(_content, "modulate:a", 1.0f, 0.12);
    }
}
