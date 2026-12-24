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
