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

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 96), ("right", 96), ("top", 40), ("bottom", 64) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        screen.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(16));
        margin.AddChild(column);

        // ---- Progress ----
        var stepLabel = new Label { Name = "WizardStep", ThemeTypeVariation = "UniversalCaption" };
        column.AddChild(stepLabel);
        var progress = new ProgressBar { Name = "WizardProgress", MinValue = 0, MaxValue = 4, ShowPercentage = false, CustomMinimumSize = new Vector2(0, Px(6)) };
        var track = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.12f) };
        track.SetCornerRadiusAll(Px(3));
        var fill = new StyleBoxFlat { BgColor = style.Accent };
        fill.SetCornerRadiusAll(Px(3));
        progress.AddThemeStyleboxOverride("background", track);
        progress.AddThemeStyleboxOverride("fill", fill);
        column.AddChild(progress);

        var title = new Label { Name = "WizardTitle", ThemeTypeVariation = "UniversalHeader" };
        title.AddThemeFontSizeOverride("font_size", Px(36));
        column.AddChild(title);
        var subtitle = new Label { Name = "WizardSubtitle", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        subtitle.AddThemeFontSizeOverride("font_size", Px(18));
        column.AddChild(subtitle);
        var pagesHost = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        column.AddChild(pagesHost);
        var pages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pagesHost.AddChild(pages);
        VBoxContainer Page(int index)
        {
            var page = new VBoxContainer { Name = $"WizardPage{index}", SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
            page.AddThemeConstantOverride("separation", Px(14));
            pages.AddChild(page);
            return page;
        }
        Label Caption(Container parent, string name)
        {
            var label = new Label { Name = name };
            label.AddThemeFontSizeOverride("font_size", Px(18));
            parent.AddChild(label);
            return label;
        }
        Button Wide(Container parent, string icon)
        {
            var button = new Button
            {
                Icon = UniversalIcons.Get(icon, Px(24)), Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(Px(520), Px(52)),
                SizeFlagsHorizontal = SizeFlags.ShrinkBegin
            };
            parent.AddChild(button);
            return button;
        }

        // ---- 1. Profile ----
        var profilePage = Page(0);
        var languageLabel = Caption(profilePage, "WizardLanguageLabel");
        var languagePicker = new OptionButton { CustomMinimumSize = new Vector2(Px(320), Px(46)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        languagePicker.AddItem("Español");
        languagePicker.AddItem("English");
        languagePicker.Select(System.Array.IndexOf(Languages, _language));
        profilePage.AddChild(languagePicker);
        var nameLabel = Caption(profilePage, "WizardNameLabel");
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", Px(10));
        profilePage.AddChild(nameRow);
        var name = new LineEdit { MaxLength = 64, Text = editing?.Name ?? "", Editable = editing is null, CustomMinimumSize = new Vector2(Px(420), Px(46)) };
        nameRow.AddChild(name);
        var keyboard = editing is null ? TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish) : null;
        if (keyboard is not null)
            nameRow.AddChild(keyboard);
        ProfileAvatar avatar = editing is null ? ProfileAvatar.Initial : _store.GetAvatar(editing.Id);
        ProfileAvatar originalAvatar = avatar;
        var avatarRow = new HBoxContainer();
        avatarRow.AddThemeConstantOverride("separation", Px(16));
        profilePage.AddChild(avatarRow);
        var avatarPreview = new TextureRect
        {
            Name = "WizardAvatarPreview", CustomMinimumSize = new Vector2(Px(72), Px(72)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        avatarRow.AddChild(avatarPreview);
        var avatarButton = new Button { Name = "WizardAvatar", Icon = UniversalIcons.Get("user", Px(22)), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        avatarRow.AddChild(avatarButton);
        void ShowAvatar() => avatarPreview.Texture = AvatarTexture(avatar, Px(144)) ?? UniversalIcons.Get("user", Px(72));
        ShowAvatar();
        avatarButton.Pressed += () => ShowAvatarPicker(name.Text, avatar, chosen =>
        {
            avatar = chosen;
            ShowAvatar();
        }, avatarButton);
        var restore = new Button { Icon = UniversalIcons.Get("backup", Px(22)), Visible = !newProfile && (previous is null || repeat), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        restore.Pressed += () => ShowDataTools(previous);
        profilePage.AddChild(restore);

        // ---- 2. Interfaces: large cards with a drawing, the real preview and the enabled switch ----
        var interfacesPage = Page(1);
        var cards = new HBoxContainer { Name = "WizardInterfaces" };
        cards.AddThemeConstantOverride("separation", Px(18));
        interfacesPage.AddChild(cards);
        var checks = new CheckBox[Interfaces.Length];
        var previews = new Button[Interfaces.Length];
        var descriptions = new Label[Interfaces.Length];
        var cardTitles = new Label[Interfaces.Length];
        var display = settings.Display;
        for (int index = 0; index < Interfaces.Length; index++)
        {
            var type = Interfaces[index];
            var card = new PanelContainer { Name = $"WizardCard{type}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var panel = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.05f), BorderColor = new Color(1, 1, 1, 0.1f) };
            panel.SetBorderWidthAll(1);
            panel.SetCornerRadiusAll(Px(14));
            panel.SetContentMarginAll(Px(16));
            card.AddThemeStyleboxOverride("panel", panel);
            cards.AddChild(card);
            var inside = new VBoxContainer();
            inside.AddThemeConstantOverride("separation", Px(10));
            card.AddChild(inside);
            inside.AddChild(new InterfaceSketch(type, style.Accent) { CustomMinimumSize = new Vector2(0, Px(150)) });
            cardTitles[index] = new Label();
            cardTitles[index].AddThemeFontSizeOverride("font_size", Px(22));
            inside.AddChild(cardTitles[index]);
            descriptions[index] = new Label { ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Px(200), 0) };
            inside.AddChild(descriptions[index]);
            checks[index] = new CheckBox { ButtonPressed = settings.Interfaces.HasFlag(type) };
            inside.AddChild(checks[index]);
            var preview = previews[index] = new Button { Icon = UniversalIcons.Get("inspect", Px(20)), Alignment = HorizontalAlignment.Left };
            preview.Pressed += () => ShowInterfacePreview(type, editing, display, preview);
            inside.AddChild(preview);
        }
        var startupLabel = Caption(interfacesPage, "WizardStartupLabel");
        var startup = new OptionButton { CustomMinimumSize = new Vector2(Px(320), Px(46)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        interfacesPage.AddChild(startup);
        var startupChoice = settings.StartupInterface;

        // ---- 3. Appearance and content ----
        var contentPage = Page(2);
        var appearance = Wide(contentPage, "palette");
        appearance.Pressed += () => ShowAppearancePreview(display, choice => display = choice, appearance);
        var resourceSettings = settings.Resources;
        var storage = Wide(contentPage, "image");
        storage.Pressed += () => ShowResourcePreferences(editing, EnabledInterfaces(), resourceSettings, value => resourceSettings = value, storage);
        MetadataPreferences originalMetadata = _database.Metadata.Preferences;
        MetadataPreferences metadata = previous is null ? originalMetadata with { Mode = MetadataMode.Automatic } : originalMetadata;
        var provider = Wide(contentPage, "document");
        provider.Visible = !newProfile;
        provider.Pressed += () => ShowMetadataPreferences(metadata, selected =>
        {
            metadata = selected;
            UpdateProviderLabel();
        }, provider);

        // ---- 4. Summary and save ----
        var donePage = Page(3);
        var summary = new Label { Name = "WizardSummary", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        summary.AddThemeFontSizeOverride("font_size", Px(20));
        donePage.AddChild(summary);
        var save = Wide(donePage, "check");
        save.Name = "WizardSave";

        // ---- Footer ----
        var status = new Label { Name = "WizardStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color("#ffcf6e") };
        column.AddChild(status);
        var footer = new HBoxContainer { Name = "WizardFooter" };
        footer.AddThemeConstantOverride("separation", Px(12));
        column.AddChild(footer);
        Button FooterButton(string name, string icon)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, Px(20)), CustomMinimumSize = new Vector2(Px(140), Px(46)) };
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
            progress.Value = index + 1;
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
                    SetFocusRows(next, [languagePicker], [name, keyboard], [avatarButton], [restore], footerRow);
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
                checks[index].Text = InterfaceName(Interfaces[index]);
                previews[index].Text = Interfaces[index] switch
                {
                    LauncherInterface.Grid => T("Vista previa de Cuadrícula", "Preview Grid"),
                    LauncherInterface.Shelf => T("Vista previa de Librero", "Preview Shelf"),
                    _ => T("Vista previa de XMB", "Preview XMB")
                };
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
            summary.Text = T($"Perfil: {(name.Text.Trim().Length > 0 ? name.Text.Trim() : "—")}\nIdioma: {languagePicker.GetItemText(languagePicker.Selected)}\n"
                    + $"Interfaces: {(enabled.Length > 0 ? enabled : "—")}\nInicio: {(startup.ItemCount > 0 ? InterfaceName(startupChoice) : "—")}\n"
                    + $"Texto al {display.TextPercent} %{(display.HighContrast ? " · alto contraste" : "")}{(display.ReduceMotion ? " · menos movimiento" : "")}",
                $"Profile: {(name.Text.Trim().Length > 0 ? name.Text.Trim() : "—")}\nLanguage: {languagePicker.GetItemText(languagePicker.Selected)}\n"
                    + $"Interfaces: {(enabled.Length > 0 ? enabled : "—")}\nStartup: {(startup.ItemCount > 0 ? InterfaceName(startupChoice) : "—")}\n"
                    + $"Text at {display.TextPercent} %{(display.HighContrast ? " · high contrast" : "")}{(display.ReduceMotion ? " · reduced motion" : "")}");
            RefreshInputHints();
        }

        languagePicker.ItemSelected += index =>
        {
            _language = Languages[index];
            RefreshText();
        };
        startup.ItemSelected += _ => startupChoice = (LauncherInterface)startup.GetSelectedId();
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
