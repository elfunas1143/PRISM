using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: the setup assistant and the profile settings, as minimal full screens, one step each, with a progress bar:
/// the profile (language, name, avatar, or restoring a backup), the interfaces (large cards with a drawing and the real
/// preview, which ones are enabled and which one starts), the appearance and the content, and a summary to save. It
/// keeps every choice of the previous form and is repeatable from Settings.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Shows a page of the open assistant (used by the controller regression to reach a control).</summary>
    private Action<int>? _wizardShowPage;

    private void ShowEditor(LauncherProfile? editing = null, LauncherProfile? previous = null, bool repeat = false, Action? back = null)
    {
        bool newProfile = editing is null && (previous is not null || back is not null);
        ClearScreen();
        _form.Hide();
        var settings = editing?.Settings ?? new ProfileSettings(_language, LauncherInterface.Grid, LauncherInterface.Grid);
        _language = settings.Language;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        RenderingServer.SetDefaultClearColor(style.Background);
        var screen = new VBoxContainer { Name = "SetupWizard", Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast) };
        screen.Draw += () => screen.DrawRect(new Rect2(Vector2.Zero, screen.Size), style.Background);
        _interfaceBrowser = screen;
        AddChild(screen);
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        // The look of the reference: the steps inside framed panels, each section with its line icon, the avatars as a
        // row of tiles, the interfaces as cards that light up when enabled and a summary with the chosen interfaces.
        var selection = style.Selection;
        Color White(float alpha) => new(1, 1, 1, alpha);
        // An opaque tint of the background: a glowing panel needs one, or its glow shows through.
        Color Surface(float amount) => style.Background.Lerp(Colors.White, amount);
        StyleBoxFlat Box(Color background, float radius, int border = 0, Color? edge = null, float padding = 0)
        {
            var box = new StyleBoxFlat { BgColor = background, BorderColor = edge ?? Colors.Transparent, AntiAliasing = true };
            box.SetCornerRadiusAll(Px(radius));
            box.SetBorderWidthAll(border);
            box.SetContentMarginAll(Px(padding));
            return box;
        }
        StyleBoxFlat Glow(StyleBoxFlat box, float strength = 0.45f)
        {
            box.ShadowColor = selection with { A = strength };
            box.ShadowSize = Px(14);
            return box;
        }
        StyleBoxFlat Padded(StyleBoxFlat box, float sides)
        {
            box.ContentMarginLeft = box.ContentMarginRight = Px(sides);
            return box;
        }
        Texture2D Svg(string body, int size)
        {
            var image = new Image();
            image.LoadSvgFromString($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\">{body}</svg>", size / 24f);
            return ImageTexture.CreateFromImage(image);
        }
        string blue = "#" + selection.ToHtml(false);
        const string Tick = "<path d=\"M6.8 12.4l3.4 3.4 7-7.4\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"2.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>";
        var badge = Svg($"<circle cx=\"12\" cy=\"12\" r=\"10.4\" fill=\"{blue}\" stroke=\"#ffffff\" stroke-width=\"1.4\"/>{Tick}", Px(30));
        Control Line(bool vertical, float space = 24)
        {
            Separator line = vertical ? new VSeparator() : new HSeparator();
            line.AddThemeStyleboxOverride("separator", new StyleBoxLine { Color = White(0.1f), Vertical = vertical, Thickness = 1 });
            line.AddThemeConstantOverride("separation", Px(vertical ? 2 : space));
            return line;
        }
        PanelContainer Frame(Container parent)
        {
            var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            frame.AddThemeStyleboxOverride("panel", Box(White(0.02f), 26, 1, White(0.16f), 36));
            parent.AddChild(frame);
            return frame;
        }
        TextureRect Glyph(string icon, float size) => new()
        {
            Texture = UniversalIcons.Get(icon, Px(size)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(Px(size + 8), Px(size + 8)), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore
        };
        // A section of a panel: its icon on the left, the caption and the control under it, a rule above the next one.
        Label Section(VBoxContainer parent, string icon, Control content)
        {
            if (parent.GetChildCount() > 0)
                parent.AddChild(Line(vertical: false));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", Px(22));
            parent.AddChild(row);
            row.AddChild(Glyph(icon, 28));
            var stack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            stack.AddThemeConstantOverride("separation", Px(10));
            row.AddChild(stack);
            var caption = new Label();
            caption.AddThemeFontSizeOverride("font_size", Px(20));
            stack.AddChild(caption);
            stack.AddChild(content);
            return caption;
        }
        // An outlined pill: the buttons of the steps and the footer.
        void Outlined(Button button, float radius = 26)
        {
            button.AddThemeStyleboxOverride("normal", Padded(Box(White(0.05f), radius, 1, White(0.25f)), 22));
            button.AddThemeStyleboxOverride("hover", Padded(Box(White(0.11f), radius, 1, White(0.35f)), 22));
        }

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 78), ("right", 78), ("top", 40), ("bottom", 64) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        screen.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(14));
        margin.AddChild(column);
        MarginContainer Inset(Control child)
        {
            var inset = new MarginContainer();
            foreach (string side in new[] { "left", "right" })
                inset.AddThemeConstantOverride($"margin_{side}", Px(18));
            inset.AddChild(child);
            return inset;
        }

        // ---- Progress: one segment per step, the steps done and the current one lit ----
        var head = new VBoxContainer();
        head.AddThemeConstantOverride("separation", Px(16));
        column.AddChild(Inset(head));
        var stepLabel = new Label { Name = "WizardStep" };
        stepLabel.AddThemeFontSizeOverride("font_size", Px(17));
        head.AddChild(stepLabel);
        var progress = new HBoxContainer { Name = "WizardProgress" };
        progress.AddThemeConstantOverride("separation", Px(10));
        head.AddChild(progress);
        var segments = new Panel[4];
        for (int index = 0; index < segments.Length; index++)
        {
            segments[index] = new Panel { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, Px(7)), MouseFilter = MouseFilterEnum.Ignore };
            progress.AddChild(segments[index]);
        }
        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", Px(26));
        head.AddChild(titleRow);
        var flag = new PanelContainer { Name = "WizardFlag", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        flag.AddThemeStyleboxOverride("panel", Box(White(0.1f), 18, 0, null, 12));
        flag.AddChild(Glyph("flag", 44));
        titleRow.AddChild(flag);
        var title = new Label { Name = "WizardTitle", ThemeTypeVariation = "UniversalHeader", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        title.AddThemeFontSizeOverride("font_size", Px(44));
        titleRow.AddChild(title);
        var subtitle = new Label { Name = "WizardSubtitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        subtitle.AddThemeFontSizeOverride("font_size", Px(20));
        subtitle.AddThemeColorOverride("font_color", style.Text with { A = 0.88f });
        head.AddChild(subtitle);
        var pagesHost = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        column.AddChild(pagesHost);
        // Room around the panels for their glow, which the scroll area would clip.
        var pagesMargin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            pagesMargin.AddThemeConstantOverride($"margin_{side}", Px(18));
        pagesHost.AddChild(pagesMargin);
        var pages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pagesMargin.AddChild(pages);
        VBoxContainer Page(int index)
        {
            var page = new VBoxContainer { Name = $"WizardPage{index}", SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
            page.AddThemeConstantOverride("separation", Px(22));
            pages.AddChild(page);
            return page;
        }
        Button Wide(Container parent, string icon)
        {
            var button = new Button
            {
                Icon = UniversalIcons.Get(icon, Px(26)), Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(Px(560), Px(56)),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin
            };
            button.AddThemeFontSizeOverride("font_size", Px(19));
            Outlined(button, 28);
            parent.AddChild(button);
            return button;
        }

        // ---- 1. Profile: the avatar on the left, then the language, the name and the avatars in a framed panel ----
        var profilePage = Page(0);
        var profileRow = new HBoxContainer();
        profileRow.AddThemeConstantOverride("separation", Px(34));
        Frame(profilePage).AddChild(profileRow);
        var avatarBox = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(Px(176), Px(184)) };
        avatarBox.AddThemeStyleboxOverride("panel", Box(White(0.07f), 26, 1, White(0.16f), 12));
        profileRow.AddChild(avatarBox);
        var avatarPreview = new TextureRect
        {
            Name = "WizardAvatarPreview", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        avatarBox.AddChild(avatarPreview);
        profileRow.AddChild(Line(vertical: true));
        var sections = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sections.AddThemeConstantOverride("separation", Px(14));
        profileRow.AddChild(sections);
        var languagePicker = new OptionButton { CustomMinimumSize = new Vector2(Px(480), Px(50)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        languagePicker.AddThemeFontSizeOverride("font_size", Px(19));
        languagePicker.AddThemeStyleboxOverride("normal", Padded(Box(White(0.08f), 25, 1, White(0.22f)), 20));
        var dropArrow = Svg("<path d=\"M6 9.5l6 6 6-6\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>", Px(24));
        languagePicker.AddThemeIconOverride("arrow", dropArrow);
        languagePicker.AddThemeConstantOverride("arrow_margin", Px(18));
        languagePicker.AddItem("Español");
        languagePicker.AddItem("English");
        languagePicker.Select(System.Array.IndexOf(Languages, _language));
        var languageLabel = Section(sections, "globe", languagePicker);
        languageLabel.Name = "WizardLanguageLabel";
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", Px(28));
        var name = new LineEdit { MaxLength = 64, Text = editing?.Name ?? "", Editable = editing is null, CustomMinimumSize = new Vector2(Px(500), Px(50)) };
        name.AddThemeFontSizeOverride("font_size", Px(19));
        name.AddThemeStyleboxOverride("normal", Padded(Box(White(0.08f), 25, 1, White(0.22f)), 20));
        name.AddThemeStyleboxOverride("focus", Padded(Box(Colors.Transparent, 25, 2, White(0.92f)), 20));
        name.AddThemeStyleboxOverride("read_only", Padded(Box(White(0.04f), 25, 1, White(0.1f)), 20));
        nameRow.AddChild(name);
        var keyboard = editing is null ? TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish) : null;
        if (keyboard is not null)
        {
            keyboard.AddThemeFontSizeOverride("font_size", Px(18));
            Outlined(keyboard);
            nameRow.AddChild(keyboard);
        }
        var nameLabel = Section(sections, "user", nameRow);
        nameLabel.Name = "WizardNameLabel";
        ProfileAvatar avatar = editing is null ? ProfileAvatar.Initial : _store.GetAvatar(editing.Id);
        ProfileAvatar originalAvatar = avatar;
        // The avatars: a tile that opens the whole picker (with the initial and a picture of the user's), then the
        // default ones in a row that scrolls, the chosen one outlined with a tick.
        var avatarStrip = new HBoxContainer();
        avatarStrip.AddThemeConstantOverride("separation", Px(16));
        const float TileSide = 104;
        StyleBoxFlat TileBox(bool chosen, bool focused = false)
        {
            var box = Box(focused ? Colors.Transparent : Surface(0.04f), 20, chosen || focused ? 3 : 1, focused ? White(0.95f) : chosen ? selection : White(0.16f), 5);
            return chosen && !focused ? Glow(box) : box;
        }
        var avatarButton = new Button
        {
            Name = "WizardAvatar", Icon = UniversalIcons.Get("plus", Px(34)), IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Top, CustomMinimumSize = new Vector2(Px(TileSide + 6), Px(TileSide)), SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        avatarButton.AddThemeFontSizeOverride("font_size", Px(14));
        foreach (string state in new[] { "normal", "hover", "pressed" })
            avatarButton.AddThemeStyleboxOverride(state, Box(White(state == "hover" ? 0.1f : 0.06f), 20, 1, White(0.18f), 12));
        avatarButton.AddThemeStyleboxOverride("focus", TileBox(false, focused: true));
        avatarStrip.AddChild(avatarButton);
        // The character avatars (some 300 installed pictures) open their own screen of rows by category.
        var charactersButton = new Button
        {
            Name = "WizardCharacterAvatars", Icon = UniversalIcons.Get("collection", Px(34)), IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Top, CustomMinimumSize = new Vector2(Px(TileSide + 6), Px(TileSide)),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        charactersButton.AddThemeFontSizeOverride("font_size", Px(14));
        foreach (string state in new[] { "normal", "hover", "pressed" })
            charactersButton.AddThemeStyleboxOverride(state, Box(White(state == "hover" ? 0.1f : 0.06f), 20, 1, White(0.18f), 12));
        charactersButton.AddThemeStyleboxOverride("focus", TileBox(false, focused: true));
        avatarStrip.AddChild(charactersButton);
        var tileScroll = new ScrollContainer
        {
            Name = "WizardAvatarTiles", SizeFlagsHorizontal = SizeFlags.ExpandFill, FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(Px(320), Px(TileSide + 8))
        };
        avatarStrip.AddChild(tileScroll);
        var tileRow = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        tileRow.AddThemeConstantOverride("separation", Px(16));
        tileScroll.AddChild(tileRow);
        var tiles = new List<(AvatarPreset Preset, Button Button, TextureRect Tick)>();
        var moreAvatars = new Button
        {
            Name = "WizardAvatarMore", Icon = UniversalIcons.Get("chevron", Px(22)), FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(Px(46), Px(46)), SizeFlagsVertical = SizeFlags.ShrinkCenter, IconAlignment = HorizontalAlignment.Center
        };
        foreach (string state in new[] { "normal", "hover", "pressed" })
            moreAvatars.AddThemeStyleboxOverride(state, Box(White(state == "hover" ? 0.18f : 0.1f), 23, 1, White(0.2f)));
        // The arrow shows the next avatars, and from the last ones the first again.
        moreAvatars.Pressed += () =>
        {
            var bar = tileScroll.GetHScrollBar();
            int end = (int)(bar.MaxValue - bar.Page);
            tileScroll.ScrollHorizontal = tileScroll.ScrollHorizontal >= end - 2 ? 0 : Math.Min(end, tileScroll.ScrollHorizontal + (int)(tileScroll.Size.X * 0.8f));
        };
        avatarStrip.AddChild(moreAvatars);
        var avatarLabel = Section(sections, "image", avatarStrip);
        avatarLabel.Name = "WizardAvatarLabel";
        var restore = new Button
        {
            Icon = UniversalIcons.Get("backup", Px(24)), Visible = !newProfile && (previous is null || repeat), SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(0, Px(50))
        };
        restore.AddThemeFontSizeOverride("font_size", Px(19));
        Outlined(restore);
        restore.Pressed += () => ShowDataTools(previous);
        sections.AddChild(Line(vertical: false, space: 8));
        sections.AddChild(restore);
        var summaryAvatar = new TextureRect
        {
            Name = "WizardSummaryAvatar", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        Button ChosenTile() => tiles.FirstOrDefault(tile => tile.Preset.Key == avatar.Preset).Button
            ?? (CharacterAvatarCatalog.IsCharacterKey(avatar.Preset) ? charactersButton : avatarButton);
        void ShowAvatar()
        {
            var picture = AvatarTexture(avatar, Px(304), 0.2f) ?? UniversalIcons.Get("user", Px(118));
            avatarPreview.Texture = picture;
            summaryAvatar.Texture = picture;
            foreach (var (preset, tile, tick) in tiles)
            {
                bool chosen = preset.Key == avatar.Preset;
                tick.Visible = chosen;
                foreach (string state in new[] { "normal", "hover", "pressed" })
                    tile.AddThemeStyleboxOverride(state, TileBox(chosen));
            }
            // Down from the name goes to the chosen avatar; up from below the avatars, back to it.
            name.FocusNeighborBottom = name.GetPathTo(ChosenTile());
            if (keyboard is not null)
                keyboard.FocusNeighborBottom = keyboard.GetPathTo(ChosenTile());
            restore.FocusNeighborTop = restore.GetPathTo(ChosenTile());
        }
        foreach (var preset in AvatarPresets)
        {
            var tile = new Button
            {
                Name = $"WizardAvatarTile_{preset.Key}", Icon = PresetAvatar(preset, Px(TileSide * 2), 0.2f), ExpandIcon = true, TooltipText = T(preset.Spanish, preset.English),
                IconAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(Px(TileSide), Px(TileSide)), SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            tile.AddThemeStyleboxOverride("focus", TileBox(false, focused: true));
            var tick = new TextureRect { Texture = badge, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            tick.SetAnchorsPreset(LayoutPreset.TopRight);
            tick.OffsetLeft = -Px(33);
            tick.OffsetTop = Px(3);
            tick.OffsetRight = -Px(3);
            tick.OffsetBottom = Px(33);
            tile.AddChild(tick);
            tile.Pressed += () =>
            {
                avatar = new ProfileAvatar(preset.Key, null);
                ShowAvatar();
            };
            tileRow.AddChild(tile);
            tiles.Add((preset, tile, tick));
        }
        avatarButton.Pressed += () => ShowAvatarPicker(name.Text, avatar, picked =>
        {
            avatar = picked;
            ShowAvatar();
        }, avatarButton);
        charactersButton.Pressed += () => ShowCharacterAvatars(avatar, picked =>
        {
            avatar = picked;
            ShowAvatar();
        }, charactersButton);

        // ---- 2. Interfaces: large cards with a drawing, the enabled box in the corner and the real preview ----
        var interfacesPage = Page(1);
        var cards = new HBoxContainer { Name = "WizardInterfaces" };
        cards.AddThemeConstantOverride("separation", Px(24));
        interfacesPage.AddChild(cards);
        var checks = new CheckBox[Interfaces.Length];
        var previews = new Button[Interfaces.Length];
        var descriptions = new Label[Interfaces.Length];
        var cardTitles = new Label[Interfaces.Length];
        var cardPanels = new PanelContainer[Interfaces.Length];
        var display = settings.Display;
        var boxOff = Svg("<rect x=\"2.2\" y=\"2.2\" width=\"19.6\" height=\"19.6\" rx=\"5\" fill=\"none\" stroke=\"#ffffff\" stroke-opacity=\"0.8\" stroke-width=\"1.6\"/>", Px(34));
        var boxOn = Svg($"<rect x=\"1.8\" y=\"1.8\" width=\"20.4\" height=\"20.4\" rx=\"5\" fill=\"{blue}\" stroke=\"#ffffff\" stroke-width=\"1.6\"/>{Tick}", Px(34));
        for (int index = 0; index < Interfaces.Length; index++)
        {
            var type = Interfaces[index];
            var card = cardPanels[index] = new PanelContainer { Name = $"WizardCard{type}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cards.AddChild(card);
            var inside = new VBoxContainer();
            inside.AddThemeConstantOverride("separation", Px(12));
            card.AddChild(inside);
            // The drawing, with the box that enables the interface in its corner.
            var top = new Control { CustomMinimumSize = new Vector2(0, Px(206)) };
            inside.AddChild(top);
            var sketch = new InterfaceSketch(type, style.Accent);
            sketch.SetAnchorsPreset(LayoutPreset.FullRect);
            top.AddChild(sketch);
            var check = checks[index] = new CheckBox { ButtonPressed = settings.Interfaces.HasFlag(type), TooltipText = InterfaceName(type) };
            check.AddThemeIconOverride("checked", boxOn);
            check.AddThemeIconOverride("unchecked", boxOff);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                check.AddThemeStyleboxOverride(state, Box(Colors.Transparent, 10, 0, null, 3));
            check.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, 10, 2, White(0.95f), 3));
            check.SetAnchorsPreset(LayoutPreset.TopRight);
            check.OffsetLeft = -Px(54);
            check.OffsetTop = Px(8);
            check.OffsetRight = -Px(8);
            check.OffsetBottom = Px(54);
            top.AddChild(check);
            cardTitles[index] = new Label();
            cardTitles[index].AddThemeFontSizeOverride("font_size", Px(28));
            inside.AddChild(cardTitles[index]);
            descriptions[index] = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Px(200), Px(56)) };
            descriptions[index].AddThemeFontSizeOverride("font_size", Px(17));
            descriptions[index].AddThemeColorOverride("font_color", style.Text with { A = 0.86f });
            inside.AddChild(descriptions[index]);
            var preview = previews[index] = new Button
            {
                Name = $"WizardPreview{type}", Icon = UniversalIcons.Get("play", Px(22)), Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, Px(50)), SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            preview.AddThemeFontSizeOverride("font_size", Px(19));
            Outlined(preview);
            // The preview fills with the accent while it has the focus.
            preview.AddThemeStyleboxOverride("focus", Glow(Box(selection, 26, 2, selection.Lightened(0.3f)), 0.35f));
            preview.Pressed += () => ShowInterfacePreview(type, editing, display, preview);
            inside.AddChild(preview);
        }
        var startupLabel = new Label { Name = "WizardStartupLabel" };
        startupLabel.AddThemeFontSizeOverride("font_size", Px(22));
        interfacesPage.AddChild(startupLabel);
        var startup = new OptionButton { CustomMinimumSize = new Vector2(Px(460), Px(52)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        startup.AddThemeFontSizeOverride("font_size", Px(19));
        startup.AddThemeIconOverride("arrow", dropArrow);
        startup.AddThemeConstantOverride("arrow_margin", Px(18));
        startup.AddThemeStyleboxOverride("normal", Padded(Box(White(0.08f), 26, 1, White(0.22f)), 20));
        interfacesPage.AddChild(startup);
        var startupChoice = settings.StartupInterface;

        // ---- 3. Appearance and content, in a framed panel ----
        var contentPage = Page(2);
        var contentList = new VBoxContainer();
        contentList.AddThemeConstantOverride("separation", Px(12));
        Frame(contentPage).AddChild(contentList);
        var appearance = Wide(contentList, "palette");
        appearance.Pressed += () => ShowAppearancePreview(display, choice => display = choice, appearance);
        var resourceSettings = settings.Resources;
        contentList.AddChild(Line(vertical: false, space: 12));
        var storage = Wide(contentList, "image");
        storage.Pressed += () => ShowResourcePreferences(editing, EnabledInterfaces(), resourceSettings, value => resourceSettings = value, storage);
        MetadataPreferences originalMetadata = _database.Metadata.Preferences;
        MetadataPreferences metadata = previous is null ? originalMetadata with { Mode = MetadataMode.Automatic } : originalMetadata;
        var providerRule = Line(vertical: false, space: 12);
        providerRule.Visible = !newProfile;
        contentList.AddChild(providerRule);
        var provider = Wide(contentList, "document");
        provider.Visible = !newProfile;
        provider.Pressed += () => ShowMetadataPreferences(metadata, selected =>
        {
            metadata = selected;
            UpdateProviderLabel();
        }, provider);

        // ---- 4. Summary: the avatar, the choices with their icons and the chosen interfaces, then Save ----
        var donePage = Page(3);
        var doneList = new VBoxContainer();
        doneList.AddThemeConstantOverride("separation", Px(22));
        Frame(donePage).AddChild(doneList);
        var doneRow = new HBoxContainer();
        doneRow.AddThemeConstantOverride("separation", Px(34));
        doneList.AddChild(doneRow);
        var summaryBox = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(Px(176), Px(176)) };
        summaryBox.AddThemeStyleboxOverride("panel", Glow(Box(selection.Darkened(0.55f), 26, 3, selection, 14)));
        summaryBox.AddChild(summaryAvatar);
        doneRow.AddChild(summaryBox);
        doneRow.AddChild(Line(vertical: true));
        var summary = new VBoxContainer { Name = "WizardSummary", CustomMinimumSize = new Vector2(Px(400), 0) };
        summary.AddThemeConstantOverride("separation", Px(4));
        doneRow.AddChild(summary);
        (Label Caption, Label Value) Fact(string icon)
        {
            if (summary.GetChildCount() > 0)
                summary.AddChild(Line(vertical: false, space: 14));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", Px(26));
            summary.AddChild(row);
            var glyph = Glyph(icon, 30);
            glyph.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(glyph);
            var stack = new VBoxContainer();
            stack.AddThemeConstantOverride("separation", 0);
            row.AddChild(stack);
            var caption = new Label();
            caption.AddThemeFontSizeOverride("font_size", Px(17));
            caption.AddThemeColorOverride("font_color", style.Text with { A = 0.82f });
            stack.AddChild(caption);
            var value = new Label();
            value.AddThemeFontSizeOverride("font_size", Px(20));
            stack.AddChild(value);
            return (caption, value);
        }
        var factProfile = Fact("user");
        var factLanguage = Fact("globe");
        var factInterfaces = Fact("layers");
        var factStartup = Fact("home");
        var factText = Fact("letter");
        doneRow.AddChild(Line(vertical: true));
        var chosenColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chosenColumn.AddThemeConstantOverride("separation", Px(26));
        doneRow.AddChild(chosenColumn);
        var chosenHead = new HBoxContainer();
        chosenHead.AddThemeConstantOverride("separation", Px(16));
        chosenColumn.AddChild(chosenHead);
        var eye = Glyph("eye", 30);
        eye.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        chosenHead.AddChild(eye);
        var chosenTitle = new Label();
        chosenTitle.AddThemeFontSizeOverride("font_size", Px(22));
        chosenHead.AddChild(chosenTitle);
        var chosenCards = new HBoxContainer();
        chosenCards.AddThemeConstantOverride("separation", Px(22));
        chosenColumn.AddChild(chosenCards);
        var chosen = new (PanelContainer Card, Label Name)[Interfaces.Length];
        for (int index = 0; index < Interfaces.Length; index++)
        {
            var card = new PanelContainer { Name = $"WizardChosen{Interfaces[index]}", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(Px(150), 0) };
            chosenCards.AddChild(card);
            var inside = new VBoxContainer();
            inside.AddThemeConstantOverride("separation", Px(10));
            card.AddChild(inside);
            var top = new Control { CustomMinimumSize = new Vector2(0, Px(110)) };
            inside.AddChild(top);
            var sketch = new InterfaceSketch(Interfaces[index], style.Accent);
            sketch.SetAnchorsPreset(LayoutPreset.FullRect);
            top.AddChild(sketch);
            var tick = new TextureRect { Texture = badge, MouseFilter = MouseFilterEnum.Ignore };
            tick.SetAnchorsPreset(LayoutPreset.TopRight);
            tick.OffsetLeft = -Px(26);
            tick.OffsetTop = -Px(12);
            tick.OffsetRight = Px(4);
            tick.OffsetBottom = Px(18);
            top.AddChild(tick);
            var label = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", Px(19));
            inside.AddChild(label);
            chosen[index] = (card, label);
        }
        doneList.AddChild(Line(vertical: false, space: 4));
        var save = Wide(doneList, "check");
        save.Name = "WizardSave";
        save.CustomMinimumSize = new Vector2(Px(320), Px(58));
        // The main action of the assistant: filled with the accent.
        save.AddThemeStyleboxOverride("normal", Padded(Glow(Box(selection, 29, 2, White(0.85f)), 0.35f), 26));
        save.AddThemeStyleboxOverride("hover", Padded(Glow(Box(selection.Lightened(0.08f), 29, 2, White(0.95f)), 0.45f), 26));
        save.AddThemeStyleboxOverride("disabled", Padded(Box(White(0.04f), 29, 1, White(0.12f)), 26));
        save.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, 29, 3, White(0.95f)));

        // ---- Footer ----
        var status = new Label { Name = "WizardStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color("#ffcf6e") };
        column.AddChild(Inset(status));
        var footer = new HBoxContainer { Name = "WizardFooter" };
        footer.AddThemeConstantOverride("separation", Px(12));
        column.AddChild(Inset(footer));
        Button FooterButton(string name, string icon)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, Px(24)), CustomMinimumSize = new Vector2(Px(166), Px(54)) };
            button.AddThemeFontSizeOverride("font_size", Px(20));
            Outlined(button, 27);
            footer.AddChild(button);
            return button;
        }
        var backButton = FooterButton("WizardLeave", "back");
        backButton.Visible = previous is not null || back is not null;
        var exit = FooterButton("WizardExit", "exit");
        exit.Visible = previous is null && back is null;
        exit.Pressed += QuitWithFade;
        var previousPage = FooterButton("WizardPrevious", "back");
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var next = FooterButton("WizardNext", "chevron");
        next.IconAlignment = HorizontalAlignment.Right;
        next.CustomMinimumSize = new Vector2(Px(224), Px(58));
        next.AddThemeStyleboxOverride("normal", Padded(Glow(Box(Surface(0.06f), 29, 2, White(0.8f)), 0.3f), 26));

        int page = 0;
        Action? leave = back ?? (previous is null ? null : () => ReturnToLauncher(previous));
        backButton.Pressed += () => leave?.Invoke();
        previousPage.Pressed += () => ShowPage(page - 1);
        next.Pressed += () => ShowPage(page + 1);
        _wizardShowPage = index => ShowPage(index, focus: false);

        void ShowPage(int index, bool focus = true)
        {
            index = Math.Clamp(index, 0, 3);
            page = index;
            for (int each = 0; each < 4; each++)
                pages.GetChild<Control>(each).Visible = each == index;
            for (int each = 0; each < segments.Length; each++)
                segments[each].AddThemeStyleboxOverride("panel", Box(each <= index ? style.Text : White(0.18f), 4));
            progress.SetMeta("step", index + 1);
            flag.Visible = index == 3;
            previousPage.Visible = index > 0;
            next.Visible = index < 3;
            backButton.Visible = index == 0 && (previous is not null || back is not null);
            exit.Visible = index == 0 && previous is null && back is null;
            // Back goes to the previous step; on the first one it leaves (when there is somewhere to go back to).
            _back = index > 0 ? () => ShowPage(page - 1) : leave;
            RefreshText();
            // Each step is gone through by rows: the cards of the interfaces side by side, each a column.
            Control?[] footerRow = [backButton, exit, previousPage, next];
            switch (index)
            {
                case 0:
                    SetFocusRows(next, [languagePicker], [name, keyboard], [avatarButton, charactersButton, .. tiles.Select(tile => tile.Button)], [restore], footerRow);
                    ShowAvatar();
                    break;
                case 1:
                    SetFocusRows(next, checks, previews, [startup], footerRow);
                    break;
                case 2:
                    SetFocusRows(next, [appearance], [storage], [provider], footerRow);
                    break;
                default:
                    SetFocusRows(next, [save], footerRow);
                    break;
            }
            if (!focus)
                return;
            Control first = index switch
            {
                0 => languagePicker,
                1 => checks.FirstOrDefault(check => check.Visible) ?? next,
                2 => appearance,
                _ => save
            };
            first.GrabFocus();
        }

        void RefreshText()
        {
            string[] steps = [T("Perfil", "Profile"), T("Interfaces", "Interfaces"), T("Apariencia y contenido", "Appearance and content"), T("Listo", "Done")];
            stepLabel.Text = T($"Paso {page + 1} de 4 · {steps[page]}", $"Step {page + 1} of 4 · {steps[page]}");
            title.Text = page switch
            {
                0 => newProfile ? T("Nuevo perfil", "New profile")
                    : editing is null || repeat ? T("Configura tu perfil", "Set up your profile") : T("Ajustes del perfil", "Profile settings"),
                1 => T("Elige tus interfaces", "Choose your interfaces"),
                2 => T("Apariencia y contenido", "Appearance and content"),
                _ => T("Todo listo", "All set")
            };
            subtitle.Text = page switch
            {
                0 => T("Tu idioma, tu nombre y tu avatar. Cada perfil guarda sus propios ajustes; la biblioteca se comparte.",
                    "Your language, your name and your avatar. Each profile keeps its own settings; the library is shared."),
                1 => T("Activa las que quieras usar y prueba cada una con su vista previa real. Siempre podrás cambiar de interfaz desde el menú universal.",
                    "Enable the ones you want and try each with its real preview. You can always switch interface from the universal menu."),
                2 => T("El tamaño del texto, el contraste y el movimiento, y qué imágenes se descargan.",
                    "Text size, contrast and motion, and which pictures are downloaded."),
                _ => T("Revisa tu elección y guarda el perfil.", "Check your choices and save the profile.")
            };
            languageLabel.Text = T("Idioma", "Language");
            nameLabel.Text = T("Nombre", "Name");
            name.PlaceholderText = T("Nombre del perfil", "Profile name");
            if (keyboard is not null)
                TextEntry.UpdateLabel(keyboard, _language == LauncherLanguage.Spanish);
            avatarButton.Text = T("Elegir avatar", "Choose avatar");
            charactersButton.Text = T("Avatares de personajes", "Character avatars");
            avatarLabel.Text = T("Avatar", "Avatar");
            moreAvatars.TooltipText = T("Más avatares", "More avatars");
            restore.Text = T("Restaurar respaldo", "Restore backup");
            string[] about =
            [
                T("Tus juegos en mosaicos, con la presentación del seleccionado. Estilo consola actual.", "Your games as tiles, with the selected one presented. A modern console style."),
                T("Tus cajas en estantes 3D: tómalas, ábrelas e inspecciónalas.", "Your boxes on 3D shelves: take them, open them and inspect them."),
                T("Categorías en horizontal y elementos en vertical, con música y vídeo.", "Categories across and items down, with music and video.")
            ];
            for (int index = 0; index < Interfaces.Length; index++)
            {
                cardTitles[index].Text = InterfaceName(Interfaces[index]);
                descriptions[index].Text = about[index];
                checks[index].TooltipText = InterfaceName(Interfaces[index]);
                previews[index].Text = T("Vista previa", "Preview");
                // An enabled interface lights its card up.
                cardPanels[index].AddThemeStyleboxOverride("panel", checks[index].ButtonPressed
                    ? Glow(Box(Surface(0.03f), 24, 3, selection, 18), 0.4f) : Box(Surface(0.03f), 24, 1, White(0.18f), 18));
            }
            startupLabel.Text = T("Interfaz de inicio", "Startup interface");
            appearance.Text = T("Apariencia", "Appearance");
            storage.Text = T("Recursos y descargas", "Resources and downloads");
            UpdateProviderLabel();
            save.Text = T("Guardar perfil", "Save profile");
            backButton.Text = T("Volver", "Back");
            exit.Text = T("Salir", "Exit");
            previousPage.Text = T("Atrás", "Previous");
            next.Text = T("Siguiente", "Next");
            startup.Clear();
            for (int index = 0; index < Interfaces.Length; index++)
            {
                if (!checks[index].ButtonPressed)
                    continue;
                startup.AddItem(InterfaceName(Interfaces[index]), (int)Interfaces[index]);
                if (Interfaces[index] == startupChoice)
                    startup.Select(startup.ItemCount - 1);
            }
            if (startup.ItemCount > 0)
            {
                if (startup.Selected < 0)
                    startup.Select(0);
                startupChoice = (LauncherInterface)startup.GetSelectedId();
            }
            startup.Disabled = startup.ItemCount == 0;
            save.Disabled = startup.Disabled;
            storage.Disabled = startup.Disabled;
            status.Text = startup.Disabled ? T("Activa al menos una interfaz.", "Enable at least one interface.") : "";
            string enabled = string.Join(", ", Interfaces.Where((_, index) => checks[index].ButtonPressed).Select(InterfaceName));
            factProfile.Caption.Text = T("Perfil", "Profile");
            factProfile.Value.Text = name.Text.Trim().Length > 0 ? name.Text.Trim() : "—";
            factLanguage.Caption.Text = T("Idioma", "Language");
            factLanguage.Value.Text = languagePicker.GetItemText(languagePicker.Selected);
            factInterfaces.Caption.Text = T("Interfaces", "Interfaces");
            factInterfaces.Value.Text = enabled.Length > 0 ? enabled : "—";
            factStartup.Caption.Text = T("Interfaz de inicio", "Startup interface");
            factStartup.Value.Text = startup.ItemCount > 0 ? InterfaceName(startupChoice) : "—";
            factText.Caption.Text = T("Texto", "Text");
            factText.Value.Text = $"{display.TextPercent} %" + (display.HighContrast ? T(" · alto contraste", " · high contrast") : "")
                + (display.ReduceMotion ? T(" · menos movimiento", " · reduced motion") : "");
            chosenTitle.Text = T("Interfaces seleccionadas", "Selected interfaces");
            // The chosen interfaces, the one that starts outlined with the accent.
            for (int index = 0; index < Interfaces.Length; index++)
            {
                bool starts = startup.ItemCount > 0 && Interfaces[index] == startupChoice;
                chosen[index].Card.Visible = checks[index].ButtonPressed;
                chosen[index].Card.AddThemeStyleboxOverride("panel", starts
                    ? Glow(Box(Surface(0.03f), 20, 3, selection, 12), 0.4f) : Box(Surface(0.03f), 20, 2, White(0.3f), 12));
                chosen[index].Name.Text = InterfaceName(Interfaces[index]);
                chosen[index].Name.AddThemeColorOverride("font_color", starts ? selection.Lightened(0.45f) : style.Text);
            }
            RefreshInputHints();
        }

        languagePicker.ItemSelected += index =>
        {
            _language = Languages[index];
            RefreshText();
        };
        startup.ItemSelected += _ =>
        {
            startupChoice = (LauncherInterface)startup.GetSelectedId();
            RefreshText();
        };
        foreach (var check in checks)
            check.Toggled += _ => RefreshText();
        save.Pressed += () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                ShowPage(0, focus: false);
                status.Text = T("Escribe un nombre para el perfil.", "Enter a profile name.");
                name.GrabFocus();
                return;
            }
            var updated = new ProfileSettings(_language, EnabledInterfaces(), startupChoice) { Display = display, Resources = resourceSettings };
            if (editing is not null && ResourceKinds.Any(kind => settings.Resources.Allows(settings.Interfaces, kind)
                && !updated.Resources.Allows(updated.Interfaces, kind)))
                ConfirmDisabledResources(Persist, save);
            else
                Persist(false);

            void Persist(bool cleanDisabled)
            {
                try
                {
                    MetadataPreferences? selected = metadata == originalMetadata ? null : metadata;
                    if (editing is null)
                    {
                        long id = _store.CreateAndActivate(name.Text, updated, metadataPreferences: selected);
                        if (avatar != ProfileAvatar.Initial)
                            _store.SetAvatar(id, avatar);
                        _music.Stop();
                        _music.LoadPreferences();
                    }
                    else
                    {
                        _store.UpdateSettings(editing.Id, updated, cleanDisabled, metadataPreferences: selected);
                        if (!ReferenceEquals(avatar, originalAvatar))
                            _store.SetAvatar(editing.Id, avatar);
                    }
                    var active = _store.GetActiveProfile()!;
                    _wizardShowPage = null;
                    if (editing is null)
                        ShowStartupInterface(active);
                    else
                        ReturnToLauncher(active);
                }
                catch (Exception error)
                {
                    GD.PushError($"Profile save failed ({error.GetType().Name}).");
                    status.Text = T("No se pudo guardar el perfil.", "Could not save the profile.");
                }
            }
        };

        ShowAvatar();
        ShowPage(0);
        RefreshFormSize();

        void UpdateProviderLabel() => provider.Text = $"{T("Metadatos", "Metadata")} · {ModeLabel(metadata.Mode)}";

        LauncherInterface EnabledInterfaces()
        {
            LauncherInterface enabled = 0;
            for (int index = 0; index < Interfaces.Length; index++)
                if (checks[index].ButtonPressed)
                    enabled |= Interfaces[index];
            return enabled;
        }
    }
}
