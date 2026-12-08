using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The profile selector of every start after the first (R2): the profiles with an avatar and a name, and a new profile.
/// It has no administrative options (they are in the universal menu, under User and settings). Provisional look in
/// the universal style; its final design, inspired by the PlayStation, comes in R15.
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
        var active = _store.GetActiveProfile() ?? profiles[0];
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        ClearScreen();
        _back = null;
        _form.Hide();
        RenderingServer.SetDefaultClearColor(LauncherStyles.For(StyleScope.Universal, _display.HighContrast).Background);
        var screen = new VBoxContainer { Name = "ProfileSelector", Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast) };
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        screen.Draw += () => screen.DrawRect(new Rect2(Vector2.Zero, screen.Size), style.Background);
        _interfaceBrowser = screen;
        AddChild(screen);
        var center = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        screen.AddChild(center);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 36);
        center.AddChild(column);
        column.AddChild(new Label
        {
            Name = "ProfileSelectorTitle", Text = T("¿Quién va a jugar?", "Who's playing?"), ThemeTypeVariation = "UniversalHeader",
            HorizontalAlignment = HorizontalAlignment.Center
        });
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var cards = new HFlowContainer { Name = "ProfileCards", Alignment = FlowContainer.AlignmentMode.Center };
        cards.AddThemeConstantOverride("h_separation", 28);
        cards.AddThemeConstantOverride("v_separation", 28);
        cards.CustomMinimumSize = new Vector2(Math.Min(GetViewportRect().Size.X - 64, font * 60), 0);
        column.AddChild(cards);
        var buttons = new List<Button>();
        Button? selected = null;
        foreach (var profile in profiles)
        {
            var card = ProfileCard($"ProfileCard{profile.Id}", profile.Name, Initial(profile.Name), null, font);
            card.Pressed += () =>
            {
                if (profile.Id != (_store.GetActiveProfile()?.Id ?? 0))
                {
                    ActivateProfile(profile.Id);
                    return;
                }
                ShowStartupInterface(_store.GetActiveProfile() ?? profile);
            };
            cards.AddChild(card);
            buttons.Add(card);
            if (profile.Id == active.Id)
                selected = card;
        }
        var add = ProfileCard("ProfileSelectorNew", T("Nuevo perfil", "New profile"), null, "user-add", font);
        // A new profile asks only for its own data; the general setup of the launcher is kept.
        add.Pressed += () => ShowEditor(back: ShowProfileSelector);
        cards.AddChild(add);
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

    /// <summary>A profile as a round avatar with its initial (or an icon) above its name.</summary>
    private static Button ProfileCard(string name, string text, string? initial, string? icon, int font)
    {
        int avatar = font * 7;
        var card = new Button { Name = name, CustomMinimumSize = new Vector2(avatar + font * 2, avatar + font * 4), AccessibilityName = text };
        var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        content.AddThemeConstantOverride("separation", 10);
        card.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var circle = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(avatar, avatar), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var round = new StyleBoxFlat { BgColor = initial is null ? new Color(1, 1, 1, 0.08f) : AvatarColor(text) };
        round.SetCornerRadiusAll(avatar / 2);
        round.AntiAliasing = true;
        circle.AddThemeStyleboxOverride("panel", round);
        if (initial is not null)
        {
            var letter = new Label { Text = initial, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            letter.AddThemeFontSizeOverride("font_size", avatar / 2);
            circle.AddChild(letter);
        }
        else
            circle.AddChild(new TextureRect
            {
                Texture = UniversalIcons.Get(icon ?? "user", avatar / 2), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore
            });
        content.AddChild(circle);
        content.AddChild(new Label
        {
            Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(avatar + font, 0)
        });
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
