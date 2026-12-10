using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The profile selector of every start after the first, even with one profile (R2, P-PLAN-06). R15: its final look,
/// inspired by the PlayStation: a dark gradient, the greeting, and the profiles as large round avatars in a row; the
/// selected one grows and shows its name. It has no administrative options (they are in the universal menu, under User
/// and settings, where the avatar is changed too).
/// </summary>
public partial class ProfilesScreen
{
    private void ShowProfileSelector()
    {
        var profiles = _store.ListProfiles();
        if (profiles.Count == 0)
        {
            ShowEditor();
            return;
        }
        EndTutorial(completed: false);
        var active = _store.GetActiveProfile() ?? profiles[0];
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        ClearScreen();
        _back = null;
        _form.Hide();
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        RenderingServer.SetDefaultClearColor(style.Background);
        var screen = new VBoxContainer { Name = "ProfileSelector", Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast) };
        // A calm vertical gradient, darker at the bottom, as on the console's user screen.
        var top = _display.HighContrast ? Colors.Black : new Color("#16233f");
        var bottom = _display.HighContrast ? Colors.Black : new Color("#05070c");
        screen.Draw += () =>
        {
            int bands = 48;
            for (int band = 0; band < bands; band++)
                screen.DrawRect(new Rect2(0, screen.Size.Y * band / bands, screen.Size.X, screen.Size.Y / bands + 1), top.Lerp(bottom, band / (float)(bands - 1)));
        };
        _interfaceBrowser = screen;
        AddChild(screen);
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 72), ("right", 72), ("top", 48), ("bottom", 64) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        screen.AddChild(margin);
        var column = new VBoxContainer();
        margin.AddChild(column);
        var header = new HBoxContainer();
        column.AddChild(header);
        var title = new Label
        {
            Name = "ProfileSelectorTitle", Text = T("¿Quién va a jugar?", "Who's playing?"), ThemeTypeVariation = "UniversalHeader",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", Px(34));
        header.AddChild(title);
        var clock = new Label { Name = "ProfileSelectorClock", ThemeTypeVariation = "UniversalCaption", Text = DateTime.Now.ToString("t", PlayCulture()) };
        clock.AddThemeFontSizeOverride("font_size", Px(22));
        header.AddChild(clock);

        var center = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(center);
        var row = new HBoxContainer { Name = "ProfileCards", Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", Px(36));
        center.AddChild(row);
        var buttons = new List<Button>();
        Button? selected = null;
        foreach (var profile in profiles)
        {
            var card = ProfileCard($"ProfileCard{profile.Id}", profile.Name, Initial(profile.Name), null, font, ProfileAvatarTexture(profile.Id, Px(176)));
            card.Pressed += () =>
            {
                if (profile.Id != (_store.GetActiveProfile()?.Id ?? 0))
                {
                    ActivateProfile(profile.Id);
                    return;
                }
                ShowStartupInterface(_store.GetActiveProfile() ?? profile);
            };
            row.AddChild(card);
            buttons.Add(card);
            if (profile.Id == active.Id)
                selected = card;
        }
        var add = ProfileCard("ProfileSelectorNew", T("Nuevo perfil", "New profile"), null, "user-add", font, null);
        // A new profile asks only for its own data; the general setup of the launcher is kept.
        add.Pressed += () => ShowEditor(back: ShowProfileSelector);
        row.AddChild(add);
        buttons.Add(add);
        var exit = new UniversalRow("ProfileSelectorExit", "exit", T("Salir", "Exit")) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        exit.Pressed += () => ShowConfirm("ProfileSelectorExitConfirm", T("¿Cerrar Project Launcher?", "Close Project Launcher?"),
            T("El launcher se cerrará y volverá el escritorio.", "The launcher closes and the desktop comes back."), T("Cerrar", "Close"),
            () => RunPower(PowerAction.CloseLauncher), exit, destructive: false);
        column.AddChild(exit);
        for (int index = 0; index < buttons.Count; index++)
        {
            buttons[index].FocusNeighborLeft = buttons[index].GetPathTo(buttons[(index + buttons.Count - 1) % buttons.Count]);
            buttons[index].FocusNeighborRight = buttons[index].GetPathTo(buttons[(index + 1) % buttons.Count]);
            buttons[index].FocusNeighborBottom = buttons[index].GetPathTo(exit);
        }
        exit.FocusNeighborTop = exit.GetPathTo(selected ?? buttons[0]);
        RefreshFormSize();
        RefreshInputHints();
        (selected ?? buttons[0]).GrabFocus();
    }

    private static string Initial(string name) => string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1].ToUpperInvariant();

    /// <summary>
    /// A profile as a large round avatar (its picture, its initial on a colour, or an icon) with its name below. The
    /// selected card grows and its name brightens; the others stay smaller and quieter.
    /// </summary>
    private Button ProfileCard(string name, string text, string? initial, string? icon, int font, Texture2D? picture)
    {
        int avatar = font * 9;
        var card = new Button { Name = name, Flat = true, CustomMinimumSize = new Vector2(avatar + font * 3, avatar + font * 5), AccessibilityName = text };
        card.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        content.AddThemeConstantOverride("separation", font);
        card.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var circle = new Panel { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(avatar, avatar), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var round = new StyleBoxFlat { BgColor = initial is null || picture is not null ? new Color(1, 1, 1, 0.08f) : AvatarColor(text), AntiAliasing = true };
        round.SetCornerRadiusAll(avatar / 2);
        circle.AddThemeStyleboxOverride("panel", round);
        var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = Colors.White, AntiAliasing = true };
        ring.SetBorderWidthAll(Math.Max(3, font / 5));
        ring.SetCornerRadiusAll(avatar / 2 + font / 3);
        ring.SetExpandMarginAll(font / 3);
        var highlight = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        highlight.AddThemeStyleboxOverride("panel", ring);
        circle.AddChild(highlight);
        highlight.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (picture is not null)
        {
            var image = new TextureRect
            {
                Name = "Avatar", Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            };
            circle.AddChild(image);
            image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        else if (initial is not null)
        {
            var letter = new Label { Text = initial, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            letter.AddThemeFontSizeOverride("font_size", avatar / 2);
            circle.AddChild(letter);
            letter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        else
        {
            var glyph = new TextureRect
            {
                Texture = UniversalIcons.Get(icon ?? "user", avatar / 2), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore
            };
            circle.AddChild(glyph);
            glyph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        content.AddChild(circle);
        var label = new Label
        {
            Name = "ProfileName", Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(avatar + font * 2, 0),
            Modulate = new Color(1, 1, 1, 0.6f)
        };
        label.AddThemeFontSizeOverride("font_size", font * 5 / 4);
        content.AddChild(label);
        circle.PivotOffset = new Vector2(avatar, avatar) / 2;
        circle.Scale = new Vector2(0.82f, 0.82f);
        void Select(bool on)
        {
            highlight.Visible = on;
            float scale = on ? 1f : 0.82f;
            var color = new Color(1, 1, 1, on ? 1 : 0.6f);
            if (_display.ReduceMotion || !card.IsInsideTree())
            {
                circle.Scale = new Vector2(scale, scale);
                label.Modulate = color;
                return;
            }
            var tween = card.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(circle, "scale", new Vector2(scale, scale), 0.18);
            tween.TweenProperty(label, "modulate", color, 0.18);
        }
        card.FocusEntered += () => Select(true);
        card.FocusExited += () => Select(false);
        card.MouseEntered += () => card.GrabFocus();
        return card;
    }

    /// <summary>A calm colour per name, so each profile is recognised at a glance.</summary>
    private static Color AvatarColor(string name)
    {
        uint hash = 2166136261;
        foreach (char letter in name)
            hash = (hash ^ letter) * 16777619;
        return Color.FromHsv(hash % 360 / 360f, 0.45f, 0.62f);
    }
}
