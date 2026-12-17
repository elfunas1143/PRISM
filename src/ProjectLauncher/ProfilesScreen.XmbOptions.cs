using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The XMB's options (R6): the PS3-style side menu that Triangle opens and the presentation of one game. The theme, the
/// background, the presentation, the category logos and the collections are in its «Editar interfaz» panel
/// (2026-12-16, ProfilesScreen.XmbEditPanel.cs).
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>
    /// The PS3 options menu: a dark band sliding in from the right edge with one line per option. Up and down move,
    /// Confirm runs the option (closing the menu first), Back or Triangle close it.
    /// </summary>
    private Control OpenXmbSideMenu(Control surface, IReadOnlyList<(string Text, Action Run)> entries, XmbSounds? sounds, bool reduceMotion, Action close)
    {
        var size = surface.Size;
        float scale = Math.Max(1f, Theme.DefaultFontSize / 16f);
        float u = Math.Max(0.5f, Math.Min(size.Y / 720f, size.X / 1100f));
        float width = Math.Clamp(size.X * 0.3f, Math.Min(size.X, 260 * scale), Math.Min(size.X, 520 * scale));
        var menu = new Control { Name = "XmbOptionsMenu", MouseFilter = Control.MouseFilterEnum.Stop };
        menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        surface.AddChild(menu);
        menu.GuiInput += input =>
        {
            // A click beside the band closes it, like Back.
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && click.Position.X < menu.Size.X - width)
            {
                menu.AcceptEvent();
                sounds?.Play(XmbSoundCue.Back);
                close();
            }
        };
        var band = new Panel { Name = "XmbOptionsBand", MouseFilter = Control.MouseFilterEnum.Ignore };
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.72f), BorderColor = new Color(1, 1, 1, 0.16f), BorderWidthLeft = 1,
            ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = (int)(24 * u)
        });
        band.AnchorLeft = band.AnchorRight = 1;
        band.AnchorBottom = 1;
        band.OffsetLeft = -width;
        menu.AddChild(band);
        var list = new VBoxContainer { Name = "XmbOptionsList", Alignment = BoxContainer.AlignmentMode.Center };
        list.AddThemeConstantOverride("separation", (int)(4 * u));
        list.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        list.OffsetLeft = 18 * u;
        list.OffsetRight = -12 * u;
        band.AddChild(list);
        var rows = new List<Button>();
        int fontSize = Math.Max(12, (int)Math.Round(19 * u * scale));
        foreach (var (text, run) in entries)
        {
            var row = new Button
            {
                Name = $"XmbOption{rows.Count}", Text = text, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.All,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(0, fontSize * 2.1f),
                AccessibilityName = text
            };
            row.AddThemeFontOverride("font", XmbKit.Regular);
            row.AddThemeFontSizeOverride("font_size", fontSize);
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
                row.AddThemeStyleboxOverride(state, new StyleBoxEmpty { ContentMarginLeft = 14 * u });
            // The selected line: a soft white band that fades to the right, as on the console.
            var lit = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.16f), ContentMarginLeft = 14 * u, BorderColor = new Color(1, 1, 1, 0.5f), BorderWidthLeft = 3 };
            row.AddThemeStyleboxOverride("focus", lit);
            row.AddThemeStyleboxOverride("hover_pressed", lit);
            foreach (string color in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                row.AddThemeColorOverride(color, Colors.White);
            row.FocusEntered += () => sounds?.Play(XmbSoundCue.Cursor);
            row.Pressed += () =>
            {
                sounds?.Play(XmbSoundCue.Confirm);
                // The menu closes before the option runs, so a window it opens returns to the XMB itself.
                close();
                run();
            };
            list.AddChild(row);
            rows.Add(row);
        }
        if (rows.Count > 0)
        {
            SetFocusCycle(rows);
            rows[0].GrabFocus();
        }
        if (!reduceMotion)
        {
            menu.Modulate = new Color(1, 1, 1, 0);
            var slide = menu.CreateTween().SetParallel();
            slide.TweenProperty(menu, "modulate:a", 1f, 0.16);
            slide.TweenProperty(band, "offset_left", -width, 0.18).From(0f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        return menu;
    }

    private static void CloseXmbSideMenu(Control menu, bool reduceMotion)
    {
        menu.Name = "XmbOptionsMenuClosing";
        menu.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var row in menu.FindChildren("XmbOption*", "Button", true, false).OfType<Button>())
            row.FocusMode = Control.FocusModeEnum.None;
        if (reduceMotion)
        {
            menu.QueueFree();
            return;
        }
        var fade = menu.CreateTween();
        fade.TweenProperty(menu, "modulate:a", 0f, 0.12);
        fade.TweenCallback(Callable.From(menu.QueueFree));
    }

    private void ShowXmbGamePresentation(long profileId, XmbPreferences preferences, Control opener, GameEntry game, Action reload)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbGamePresentation", T("Presentación de este juego", "This game's presentation"), opener);
        body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var exception = _database.Xmb.GetException(profileId, game.Id);
        string global = XmbRepresentationNames()[(int)preferences.Representation];
        var choice = ShelfChoice(body, "XmbGameRepresentation", T("Mostrar", "Show"), exception is { } value ? (int)value + 1 : 0,
            [T($"Como la opción global ({global})", $"As the global choice ({global})"), .. XmbRepresentationNames()]);
        apply.Pressed += () =>
        {
            _database.Xmb.SetException(profileId, game.Id, choice.Selected == 0 ? null : (XmbRepresentation)(choice.Selected - 1));
            dialog.Hide();
            reload();
        };
        SetPreferencesFocus(apply, cancel, choice);
        OpenPreferencesDialog(dialog, new Vector2I(560, 300), choice);
    }

    private string[] XmbRepresentationNames() =>
    [
        T("Caja o formato físico", "Case or physical format"), T("Folleto digital", "Digital booklet"), T("Solo fondo y música", "Background and music only")
    ];
}
