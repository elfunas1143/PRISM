using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Settings screen (R12): a full screen in the universal identity inspired by the PlayStation 5 settings. The
/// categories with their icons are on the left; the options of the selected one on the right, each with its current
/// value and a short description. Every setting that existed before keeps its data and its window or screen; the
/// simple values (text size, contrast, motion, frame rate, language, startup interface) change in place.
/// Community content is suspended (R0) and never listed here.
/// </summary>
public partial class ProfilesScreen
{
    private enum SettingsStep { Inline, Window, Screen }

    private sealed record SettingsOption(string Name, string Icon, string Title, string? Value, string? Description, SettingsStep Step,
        Action<UniversalRow> Run, bool Destructive = false);

    private sealed record SettingsCategory(string Name, string Icon, string Title, string Description, Func<IReadOnlyList<SettingsOption>> Options);

    /// <summary>Where Settings returns: the interface it was opened over and, from the menu, the menu where it was.</summary>
    private (Action Restore, List<(string Key, string? Selected)>? Path)? _settingsExit;
    /// <summary>Set while a full screen opened from Settings is shown: leaving it reopens Settings at that option.</summary>
    private (string Category, string? Option)? _settingsReturn;
    private readonly Dictionary<string, string> _settingsMemory = [];
    private SettingsView? _settingsView;

    private sealed class SettingsView
    {
        public required LauncherProfile Profile { get; set; }
        public required VBoxContainer Categories { get; init; }
        public required VBoxContainer Options { get; init; }
        public required ScrollContainer OptionsScroll { get; init; }
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required IReadOnlyList<SettingsCategory> All { get; init; }
        public string Category { get; set; } = "";
    }

    private const string SettingsScreenName = "SettingsScreen";

    private bool SettingsShown => _settingsView is not null && _interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == SettingsScreenName;

    /// <summary>From the universal menu: leaving Settings returns to the interface and the menu where it was.</summary>
    private void OpenSettingsFromMenu(LauncherProfile profile)
    {
        _settingsExit = _menuReturn is { } saved ? (saved.Restore, saved.Path) : null;
        _menuReturn = null;
        _settingsReturn = null;
        ShowSettings(profile);
    }

    /// <summary>From the alternative shortcut (F1): leaving Settings returns to the interface.</summary>
    private void OpenSettingsDirectly(LauncherProfile profile)
    {
        var origin = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        if (UniversalMenuOpen && _menu is { } menu)
            FinishMenuClose(menu);
        _settingsExit = origin is null ? null : (origin, null);
        _menuReturn = null;
        _settingsReturn = null;
        ShowSettings(profile);
    }

    private void LeaveSettings(LauncherProfile profile, List<(string Key, string? Selected)>? menuPath = null)
    {
        var exit = _settingsExit;
        _settingsExit = null;
        _settingsReturn = null;
        _settingsView = null;
        if (exit is { } saved && (menuPath ?? saved.Path) is { } path)
            _menuReturn = (saved.Restore, path);
        else if (exit is { } plain)
        {
            plain.Restore();
            if (menuPath is not null && _store.GetActiveProfile() is { } active)
                ShowUniversalMenu(active, GetViewport().GuiGetFocusOwner(), path: menuPath);
            return;
        }
        ReturnToLauncher(profile);
        if (menuPath is not null && exit is null && _store.GetActiveProfile() is { } current)
            ShowUniversalMenu(current, GetViewport().GuiGetFocusOwner(), path: menuPath);
    }

    private void ShowSettings(LauncherProfile profile, string? category = null, string? option = null)
    {
        profile = _store.ListProfiles().FirstOrDefault(item => item.Id == profile.Id) ?? profile;
        var browser = BeginInterface(profile, SettingsScreenName, null, StyleScope.Universal);
        _settingsReturn = null;
        var style = _style;
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        var root = new Control { Name = "SettingsRoot", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        browser.AddChild(root);
        var layout = new HBoxContainer { Name = "SettingsLayout" };
        layout.AddThemeConstantOverride("separation", 0);
        root.AddChild(layout);
        layout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ---- Categories ----
        var side = new PanelContainer { Name = "SettingsSidebar", CustomMinimumSize = new Vector2(Px(390), 0) };
        side.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = _display.HighContrast ? Colors.Black : new Color(1, 1, 1, 0.035f), BorderColor = new Color(1, 1, 1, _display.HighContrast ? 1 : 0.08f),
            BorderWidthRight = _display.HighContrast ? 2 : 1, ContentMarginLeft = Px(22), ContentMarginRight = Px(22), ContentMarginTop = Px(34), ContentMarginBottom = Px(22)
        });
        layout.AddChild(side);
        var sideColumn = new VBoxContainer();
        sideColumn.AddThemeConstantOverride("separation", Px(6));
        side.AddChild(sideColumn);
        var heading = new Label { Name = "SettingsHeading", Text = T("Ajustes", "Settings"), ThemeTypeVariation = "UniversalHeader" };
        heading.AddThemeFontSizeOverride("font_size", Px(34));
        sideColumn.AddChild(heading);
        sideColumn.AddChild(new Label { Name = "SettingsProfile", Text = T($"Perfil: {profile.Name}", $"Profile: {profile.Name}"), ThemeTypeVariation = "UniversalCaption" });
        sideColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(12)) });
        var categoryScroll = new ScrollContainer { Name = "SettingsCategoryScroll", SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        sideColumn.AddChild(categoryScroll);
        var categories = new VBoxContainer { Name = "SettingsCategories", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        categories.AddThemeConstantOverride("separation", Px(2));
        categoryScroll.AddChild(categories);

        // ---- Options ----
        var main = new MarginContainer { Name = "SettingsMain", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 64), ("top", 40), ("bottom", 64) })
            main.AddThemeConstantOverride($"margin_{edge}", Px(value));
        layout.AddChild(main);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(6));
        main.AddChild(column);
        var title = new Label { Name = "SettingsCategoryTitle", ThemeTypeVariation = "UniversalHeader" };
        title.AddThemeFontSizeOverride("font_size", Px(30));
        column.AddChild(title);
        var caption = new Label { Name = "SettingsCategoryCaption", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(caption);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(14)) });
        var optionsScroll = new ScrollContainer { Name = "SettingsOptionsScroll", SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        column.AddChild(optionsScroll);
        var options = new VBoxContainer { Name = "SettingsOptions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        options.AddThemeConstantOverride("separation", Px(2));
        optionsScroll.AddChild(options);

        // One highlight follows the focus in both columns, as in the universal menu.
        var indicator = new SelectionIndicator { Name = "SettingsSelection", ThemeTypeVariation = "SelectionIndicator", ReduceMotion = _display.ReduceMotion, Scope = layout };
        root.AddChild(indicator);
        root.MoveChild(indicator, 0);

        var view = new SettingsView
        {
            Profile = profile, Categories = categories, Options = options, OptionsScroll = optionsScroll, Title = title, Caption = caption,
            All = SettingsCategories(profile)
        };
        _settingsView = view;
        var group = new ButtonGroup { AllowUnpress = false };
        var rows = new List<UniversalRow>();
        foreach (var entry in view.All)
        {
            var row = new UniversalRow(entry.Name, entry.Icon, entry.Title) { ToggleMode = true, ButtonGroup = group, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            categories.AddChild(row);
            rows.Add(row);
            var current = entry;
            // As in the PlayStation 5 settings, selecting a category shows its options at once.
            row.FocusEntered += () =>
            {
                if (view.Category != current.Name && _settingsView == view)
                    RenderSettingsOptions(view, current.Name, null, focus: false);
            };
            row.Pressed += () => EnterSettingsOptions(view);
            row.GuiInput += input =>
            {
                if (input.IsActionPressed("ui_right") && !LauncherInput.IsRepeat(input))
                {
                    row.AcceptEvent();
                    EnterSettingsOptions(view);
                }
            };
        }
        for (int index = 0; index < rows.Count; index++)
        {
            rows[index].FocusNeighborTop = rows[index].GetPathTo(rows[(index + rows.Count - 1) % rows.Count]);
            rows[index].FocusNeighborBottom = rows[index].GetPathTo(rows[(index + 1) % rows.Count]);
            rows[index].FocusNeighborLeft = rows[index].GetPathTo(rows[index]);
        }

        _back = () =>
        {
            var focused = GetViewport().GuiGetFocusOwner();
            if (focused is not null && options.IsAncestorOf(focused) && categories.GetNodeOrNull<UniversalRow>(view.Category) is { } selected)
                selected.GrabFocus();
            else
                LeaveSettings(view.Profile);
        };

        string first = category is not null && view.All.Any(item => item.Name == category) ? category : view.All[0].Name;
        RenderSettingsOptions(view, first, option, focus: option is not null);
        if (option is null)
            categories.GetNode<UniversalRow>(first).GrabFocus();
        RefreshInputHints();
    }

    private void EnterSettingsOptions(SettingsView view)
    {
        var rows = view.Options.GetChildren().OfType<UniversalRow>().ToList();
        if (rows.Count == 0)
            return;
        var remembered = _settingsMemory.TryGetValue(view.Category, out var name) ? rows.FirstOrDefault(row => row.Name == name) : null;
        (remembered ?? rows[0]).GrabFocus();
    }

    private void RenderSettingsOptions(SettingsView view, string category, string? select, bool focus)
    {
        var entry = view.All.First(item => item.Name == category);
        view.Category = category;
        foreach (var row in view.Categories.GetChildren().OfType<UniversalRow>())
            row.SetPressedNoSignal(row.Name == category);
        view.Title.Text = entry.Title;
        view.Caption.Text = entry.Description;
        foreach (Node child in view.Options.GetChildren())
        {
            view.Options.RemoveChild(child);
            child.QueueFree();
        }
        var rows = new List<UniversalRow>();
        foreach (var option in entry.Options())
        {
            var row = new UniversalRow(option.Name, option.Icon, option.Title, option.Description,
                option.Step == SettingsStep.Inline ? RowTrail.None : RowTrail.Submenu)
            { Value = option.Value, Destructive = option.Destructive, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            view.Options.AddChild(row);
            rows.Add(row);
            var current = option;
            row.Pressed += () => RunSettingsOption(view, current, row);
            row.FocusEntered += () => _settingsMemory[view.Category] = current.Name;
        }
        var back = view.Categories.GetNodeOrNull<UniversalRow>(category);
        for (int index = 0; index < rows.Count; index++)
        {
            rows[index].FocusNeighborTop = rows[index].GetPathTo(rows[(index + rows.Count - 1) % rows.Count]);
            rows[index].FocusNeighborBottom = rows[index].GetPathTo(rows[(index + 1) % rows.Count]);
            rows[index].FocusNeighborRight = rows[index].GetPathTo(rows[index]);
            if (back is not null)
                rows[index].FocusNeighborLeft = rows[index].GetPathTo(back);
        }
        if (back is not null && rows.Count > 0)
            back.FocusNeighborRight = back.GetPathTo(rows[0]);
        view.OptionsScroll.ScrollVertical = 0;
        if (focus && rows.Count > 0)
            (rows.FirstOrDefault(row => select is not null && row.Name == select) ?? rows[0]).GrabFocus();
    }

    private void RunSettingsOption(SettingsView view, SettingsOption option, UniversalRow row)
    {
        if (_settingsView != view)
            return;
        _settingsMemory[view.Category] = option.Name;
        switch (option.Step)
        {
            case SettingsStep.Screen:
                // The screen replaces Settings; leaving it comes back here, on this option. Leaving Settings or showing
                // an interface clears the way back.
                _settingsReturn = (view.Category, option.Name);
                _settingsView = null;
                option.Run(row);
                if (_interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == SettingsScreenName && _settingsView is null)
                {
                    _settingsReturn = null;
                    _settingsView = view;
                }
                break;
            case SettingsStep.Window:
                var before = _windowLayer.Active;
                option.Run(row);
                // When the window closes, the values on the right show what it saved.
                if (_windowLayer.Active is Popup window && window != before)
                    window.PopupHide += () => Callable.From(() => RefreshSettingsOptions(view)).CallDeferred();
                break;
            default:
                option.Run(row);
                break;
        }
    }

    /// <summary>Shows the saved values again without leaving the option that is selected.</summary>
    private void RefreshSettingsOptions(SettingsView view)
    {
        if (_settingsView != view || !SettingsShown)
            return;
        view.Profile = _store.ListProfiles().FirstOrDefault(item => item.Id == view.Profile.Id) ?? view.Profile;
        var focused = GetViewport().GuiGetFocusOwner();
        bool inOptions = focused is not null && view.Options.IsAncestorOf(focused);
        string? selected = inOptions ? focused!.Name : null;
        RenderSettingsOptions(view, view.Category, selected, focus: inOptions || _windowLayer.Count == 0 && focused is null);
    }

    /// <summary>A value changed in place: the screen is built again with it (text size and language change the whole screen).</summary>
    private void SettingsChanged(SettingsView view, string option)
    {
        if (_settingsView == view)
            ShowSettings(_store.GetActiveProfile() ?? view.Profile, view.Category, option);
    }

    private string OnOff(bool value) => value ? T("Activado", "On") : T("Desactivado", "Off");

    private string FrameRateName(int fps) => fps == 0 ? T("Ilimitado", "Unlimited") : $"{fps} FPS";

    private string PresetName(DisplayPreferences display) => System.Array.IndexOf(AppearancePresets, display) switch
    {
        0 => T("Estándar", "Standard"),
        1 => T("Lectura", "Reading"),
        2 => T("Bajo consumo", "Low power"),
        _ => T("Personalizado", "Custom")
    };

    private static readonly int[] Volumes = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100];

    private static T2 NextOf<T2>(IReadOnlyList<T2> values, T2 current)
    {
        int index = values.ToList().IndexOf(current);
        return values[(index + 1) % values.Count];
    }

    private IReadOnlyList<SettingsCategory> SettingsCategories(LauncherProfile start)
    {
        long id = start.Id;
        LauncherProfile Profile() => _store.ListProfiles().FirstOrDefault(item => item.Id == id) ?? start;
        SettingsView View() => _settingsView!;
        void Display(string option, Func<DisplayPreferences, DisplayPreferences> change)
        {
            var view = View();
            SaveProfileSettings(id, settings => settings with { Display = change(settings.Display) });
            SettingsChanged(view, option);
        }
        void Graphics(string option, Func<GraphicsPreferences, GraphicsPreferences> change)
        {
            var view = View();
            SaveGraphics(change(CurrentGraphics));
            SettingsChanged(view, option);
        }
        void GraphicsOption(string option, Func<GraphicsPreferences, GraphicsPreferences> change) => Graphics(option, current => change(current).Recomputed());
        SoundPreferences Sound() => _database.GetSoundPreferences(id);
        void SoundChange(string option, Func<SoundPreferences, SoundPreferences> change)
        {
            var view = View();
            SaveSoundPreferences(id, change);
            SettingsChanged(view, option);
        }
        string PackName(SoundPack pack) => pack switch
        {
            SoundPack.Soft => T("Suave", "Soft"),
            SoundPack.Custom => T("Personalizado", "Custom"),
            _ => T("Diseñado", "Designed")
        };

        return
        [
            new("SettingsUsers", "user", T("Usuarios y perfiles", "Users and profiles"),
                T("Cambia de perfil, edita el actual o crea uno nuevo.", "Switch profile, edit the current one or create a new one."), () =>
                {
                    var profile = Profile();
                    var list = _store.ListProfiles().Select(other => new SettingsOption($"UsersProfile{other.Id}", "user", other.Name,
                        other.Id == profile.Id ? T("Activo", "Active") : null,
                        other.Id == profile.Id ? T("El perfil que usas ahora", "The profile you are using now") : T("Cambiar a este perfil", "Switch to this profile"),
                        other.Id == profile.Id ? SettingsStep.Inline : SettingsStep.Screen, _ =>
                        {
                            if (other.Id != profile.Id)
                            {
                                _settingsExit = null;
                                _settingsView = null;
                                ActivateProfile(other.Id);
                            }
                        })).ToList();
                    list.Add(new("UsersLanguage", "globe", T("Idioma", "Language"), profile.Settings.Language == LauncherLanguage.Spanish ? "Español" : "English",
                        T("Idioma de todo el launcher para este perfil", "Language of the whole launcher for this profile"), SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            SaveProfileSettings(id, settings => settings with { Language = NextOf(Languages, settings.Language) });
                            SettingsChanged(view, "UsersLanguage");
                        }));
                    list.Add(new("UsersEdit", "settings", T("Ajustes del perfil", "Profile settings"), null,
                        T("Nombre, idioma, interfaces, apariencia y recursos", "Name, language, interfaces, appearance and resources"), SettingsStep.Screen,
                        _ => ShowEditor(editing: Profile(), previous: Profile())));
                    list.Add(new("UsersNew", "user-add", T("Nuevo perfil", "New profile"), null,
                        T("Solo los datos del perfil; la configuración general se conserva", "Profile data only; the general setup is kept"), SettingsStep.Screen,
                        _ => ShowEditor(previous: Profile())));
                    return list;
                }),
            new("SettingsInterfaces", "interfaces", T("Interfaces", "Interfaces"),
                T("La interfaz de inicio, las interfaces activas y las opciones de cada una.", "The startup interface, the enabled interfaces and the options of each."), () =>
                {
                    var profile = Profile();
                    var enabled = Interfaces.Where(type => profile.Settings.Interfaces.HasFlag(type)).ToList();
                    var list = new List<SettingsOption>
                    {
                        new("SettingsStartup", "interfaces", T("Interfaz de inicio", "Startup interface"), InterfaceName(profile.Settings.StartupInterface),
                            T("La que se abre al iniciar el launcher", "The one that opens when the launcher starts"), SettingsStep.Inline, _ =>
                            {
                                var view = View();
                                SaveProfileSettings(id, settings => settings with { StartupInterface = NextOf(enabled, settings.StartupInterface) });
                                SettingsChanged(view, "SettingsStartup");
                            }),
                        new("StartupEnabled", "check", T("Activar o desactivar interfaces", "Enable or disable interfaces"),
                            string.Join(" · ", enabled.Select(InterfaceName)), T("En los ajustes del perfil", "In the profile settings"), SettingsStep.Screen,
                            _ => ShowEditor(editing: Profile(), previous: Profile()))
                    };
                    // R15: each interface's interactive tutorial, again, over the interface itself.
                    foreach (var tutorial in enabled)
                        list.Add(new($"SettingsTutorial{tutorial}", "wizard", T($"Tutorial de {InterfaceName(tutorial)}", $"{InterfaceName(tutorial)} tutorial"),
                            _store.HasCompletedTutorial(profile.Id, tutorial) ? T("Completado", "Completed") : T("Pendiente", "Pending"),
                            T("Te guía paso a paso sobre la interfaz real", "Guides you step by step over the real interface"), SettingsStep.Screen, _ =>
                            {
                                _settingsExit = null;
                                _settingsReturn = null;
                                _settingsView = null;
                                _tutorialRequest = tutorial;
                                EndTutorial(completed: false);
                                ShowInterface(Profile(), tutorial);
                            }));
                    if (MenuInterface() is { } type)
                        list.Add(new("SettingsInterfaceOptions", "options", T($"Opciones de {InterfaceName(type)}", $"{InterfaceName(type)} options"), null,
                            T("Distribución, organización y personalización; se abren sobre la interfaz", "Layout, organisation and customisation; they open over the interface"),
                            SettingsStep.Screen, _ => LeaveSettings(Profile(), [("root", "UniversalInterfaceOptions"), ("options", null)])));
                    return list;
                }),
            new("SettingsDisplay", "monitor", T("Pantalla y accesibilidad", "Display and accessibility"),
                T("Tamaño del texto, contraste, movimiento, fotogramas y monitor.", "Text size, contrast, motion, frame rate and monitor."), () =>
                {
                    var display = Profile().Settings.Display;
                    return
                    [
                        new("DisplayPreset", "palette", T("Preajuste", "Preset"), PresetName(display),
                            T("Estándar, lectura (texto grande, contraste y sin animaciones) o bajo consumo", "Standard, reading (large text, contrast and no animations) or low power"),
                            SettingsStep.Inline, _ => Display("DisplayPreset", current =>
                            {
                                int index = System.Array.IndexOf(AppearancePresets, current);
                                return AppearancePresets[(index + 1) % AppearancePresets.Length];
                            })),
                        new("DisplayTextSize", "text", T("Tamaño del texto", "Text size"), $"{display.TextPercent} %",
                            T("Se aplica a todo el launcher", "It applies to the whole launcher"), SettingsStep.Inline,
                            _ => Display("DisplayTextSize", current => current with { TextPercent = NextOf(TextSizes, current.TextPercent) })),
                        new("DisplayContrast", "monitor", T("Alto contraste", "High contrast"), OnOff(display.HighContrast),
                            T("Fondos negros, texto blanco y selección amarilla", "Black backgrounds, white text and a yellow selection"), SettingsStep.Inline,
                            _ => Display("DisplayContrast", current => current with { HighContrast = !current.HighContrast })),
                        new("DisplayMotion", "resize", T("Reducir movimiento", "Reduce motion"), OnOff(display.ReduceMotion),
                            T("Quita las animaciones y los desplazamientos de cámara", "Removes animations and camera moves"), SettingsStep.Inline,
                            _ => Display("DisplayMotion", current => current with { ReduceMotion = !current.ReduceMotion })),
                        new("DisplayFps", "stats", T("Límite de fotogramas", "Frame rate limit"), FrameRateName(display.Fps),
                            T("Menos fotogramas gastan menos energía", "Fewer frames use less power"), SettingsStep.Inline,
                            _ => Display("DisplayFps", current => current with { Fps = NextOf(FrameRates, current.Fps) })),
                        // R17: the graphics profile of this computer and its individual options, applied at once.
                        new("GraphicsPreset", "stats", T("Calidad gráfica", "Graphics quality"), GraphicsPresetName(CurrentGraphics.Preset),
                            T("Bajo, medio, alto o ultra: equilibra calidad y rendimiento en este equipo", "Low, medium, high or ultra: balances quality and performance on this computer"),
                            SettingsStep.Inline, _ => Graphics("GraphicsPreset", NextGraphicsPreset)),
                        new("GraphicsShadows", "monitor", T("Sombras", "Shadows"), ShadowQualityName(CurrentGraphics.Shadows),
                            T("Las del Librero y de la inspección de las cajas", "Those of the Shelf and of the box inspection"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsShadows", current => current with { Shadows = NextOf(Enum.GetValues<ShadowQuality>(), current.Shadows) })),
                        new("GraphicsAntialiasing", "monitor", T("Suavizado de bordes", "Edge smoothing"), AntiAliasingName(CurrentGraphics.AntiAliasing),
                            T("MSAA es más nítido; FXAA cuesta menos", "MSAA is sharper; FXAA costs less"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsAntialiasing", current => current with { AntiAliasing = NextOf(Enum.GetValues<AntiAliasing>(), current.AntiAliasing) })),
                        new("GraphicsReflections", "monitor", T("Reflejos", "Reflections"), OnOff(CurrentGraphics.Reflections),
                            T("El brillo de las cajas al inspeccionarlas", "The shine of the boxes when inspected"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsReflections", current => current with { Reflections = !current.Reflections })),
                        new("GraphicsOcclusion", "monitor", T("Oclusión ambiental", "Ambient occlusion"), OnOff(CurrentGraphics.AmbientOcclusion),
                            T("Oscurece rincones y el interior de los estantes", "Darkens corners and the inside of the shelves"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsOcclusion", current => current with { AmbientOcclusion = !current.AmbientOcclusion })),
                        new("GraphicsAnisotropy", "monitor", T("Filtrado anisotrópico", "Anisotropic filtering"),
                            CurrentGraphics.Anisotropy == 1 ? T("Desactivado", "Off") : $"{CurrentGraphics.Anisotropy}×",
                            T("Nitidez de las carátulas vistas en ángulo", "Sharpness of the artwork seen at an angle"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsAnisotropy", current => current with { Anisotropy = NextOf(GraphicsPreferences.Anisotropies, current.Anisotropy) })),
                        new("GraphicsTextures", "monitor", T("Resolución de las texturas", "Texture resolution"), TextureSizeName(CurrentGraphics.TextureMax),
                            T("Tamaño máximo de las carátulas en las cajas 3D; menos usa menos memoria de vídeo", "Largest size of the artwork on the 3D boxes; less uses less video memory"),
                            SettingsStep.Inline, _ => GraphicsOption("GraphicsTextures", current => current with { TextureMax = NextOf(GraphicsPreferences.TextureSizes, current.TextureMax) })),
                        new("UniversalMonitor", "monitor", T("Monitor", "Monitor"), null, T("Pantalla en la que se muestra el launcher", "Screen that shows the launcher"),
                            SettingsStep.Window, row => ShowMonitorChoice(row))
                    ];
                }),
            new("SettingsAudio", "audio", T("Sonido, música y vídeo", "Sound, music and video"),
                T("Volumen y salida, preferencias de la música y de los vídeos.", "Volume and output, music and video preferences."), () =>
                [
                    new("UniversalAudio", "audio", T("Volumen y salida", "Volume and output"), null, T("Volumen general y dispositivo de sonido", "Master volume and sound device"),
                        SettingsStep.Window, row => ShowAudioPanel(Profile(), row)),
                    new("SettingsMusic", "music", T("Música", "Music"), null, T("Reproducción, visualizadores y portadas", "Playback, visualisers and covers"),
                        SettingsStep.Window, row => ShowMusicPreferences(id, row)),
                    new("SettingsVideo", "video", T("Vídeos", "Videos"), null, T("Calidad, volumen y descargas de los vídeos", "Quality, volume and downloads of the videos"),
                        SettingsStep.Window, row => ShowVideoPreferences(Profile(), row, () => { })),
                    // R16: the volume of each category, the ambient music and the interface sound pack.
                    new("SoundInterfaceVolume", "audio", T("Sonidos de la interfaz", "Interface sounds"), $"{Sound().InterfaceVolume} %",
                        T("Navegación, confirmación y errores de cada interfaz", "Moving, confirming and errors of each interface"), SettingsStep.Inline,
                        _ => SoundChange("SoundInterfaceVolume", sound => sound with { InterfaceVolume = NextOf(Volumes, sound.InterfaceVolume) })),
                    new("SoundPack", "audio", T("Juego de sonidos", "Sound set"), PackName(Sound().Pack),
                        T("Diseñado, suave o tus propios archivos", "Designed, soft or your own files"), SettingsStep.Inline,
                        _ => SoundChange("SoundPack", sound => sound with { Pack = NextOf(Enum.GetValues<SoundPack>(), sound.Pack) })),
                    new("SoundCustomFolder", "folder", T("Carpeta de sonidos personalizados", "Custom sounds folder"), null,
                        T("move, confirm, back, error, open y launch (.wav, .ogg o .mp3); subcarpetas grid, shelf o xmb para una interfaz",
                            "move, confirm, back, error, open and launch (.wav, .ogg or .mp3); grid, shelf or xmb subfolders for one interface"),
                        SettingsStep.Inline, _ =>
                        {
                            string folder = Directory.CreateDirectory(Path.Combine(_dataDirectory, "sounds")).FullName;
                            if (DisplayServer.GetName() != "headless")
                                OS.ShellOpen(folder);
                        }),
                    new("SoundAmbient", "music", T("Música ambiental", "Ambient music"), OnOff(Sound().Ambient),
                        T("Una distinta en cada interfaz; calla cuando suena otra música, un tráiler o un juego", "A different one in each interface; quiet while other music, a trailer or a game plays"),
                        SettingsStep.Inline, _ => SoundChange("SoundAmbient", sound => sound with { Ambient = !sound.Ambient })),
                    new("SoundAmbientVolume", "music", T("Volumen de la música ambiental", "Ambient music volume"), $"{Sound().AmbientVolume} %",
                        T("Su volumen propio, aparte de la música", "Its own volume, apart from the music"), SettingsStep.Inline,
                        _ => SoundChange("SoundAmbientVolume", sound => sound with { AmbientVolume = NextOf(Volumes, sound.AmbientVolume) })),
                    new("SoundMusicVolume", "music", T("Volumen de la música", "Music volume"), $"{_music.Volume} %", T("Álbumes y playlists", "Albums and playlists"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            _music.SetVolume(NextOf(Volumes, _music.Volume / 10 * 10));
                            SettingsChanged(view, "SoundMusicVolume");
                        }),
                    new("SoundGameMusicVolume", "disc", T("Volumen de la música de los juegos", "Game music volume"), $"{Sound().GameMusicVolume} %",
                        T("Las bandas sonoras, sobre el volumen de la música", "Soundtracks, on top of the music volume"), SettingsStep.Inline,
                        _ => SoundChange("SoundGameMusicVolume", sound => sound with { GameMusicVolume = NextOf(Volumes, sound.GameMusicVolume) })),
                    new("SoundTrailerVolume", "video", T("Volumen de los tráilers", "Trailer volume"), $"{_database.GetVideoPreferences(id).Volume} %",
                        T("Los tráilers y vídeos de los juegos; la música se pausa mientras suenan", "Game trailers and videos; the music pauses while they play"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            var video = _database.GetVideoPreferences(id);
                            _database.SaveVideoPreferences(id, video with { Volume = NextOf(Volumes, video.Volume / 10 * 10) });
                            SettingsChanged(view, "SoundTrailerVolume");
                        })
                ]),
            new("SettingsControls", "controller", T("Controles", "Controls"),
                T("Mandos, convención de botones, símbolos, teclado y atajos.", "Controllers, button convention, symbols, keyboard and shortcuts."), () =>
                [
                    new("ControlsOpen", "controller", T("Mandos y atajos", "Controllers and shortcuts"), null,
                        T("Mandos conectados, convención, símbolos y atajos globales", "Connected controllers, convention, symbols and global shortcuts"),
                        SettingsStep.Screen, _ => ShowControls(Profile()))
                ]),
            new("SettingsEmulators", "chip", T("Emuladores", "Emulators"),
                T("Emuladores detectados, rutas y emulador de cada plataforma.", "Detected emulators, paths and the emulator of each platform."), () =>
                [
                    new("EmulatorsOpen", "chip", T("Administrar emuladores", "Manage emulators"), null,
                        T("Buscar, añadir y asignar emuladores", "Find, add and assign emulators"), SettingsStep.Screen, _ => ShowEmulators(Profile()))
                ]),
            new("SettingsMetadata", "document", T("Biblioteca y metadatos", "Library and metadata"),
                T("De dónde salen las fichas de los juegos.", "Where the game details come from."), () =>
                [
                    new("MetadataSources", "document", T("Fuentes de metadatos", "Metadata sources"), MetadataModeSummary(),
                        T("Cuándo buscar y qué fuentes usar", "When to search and which sources to use"), SettingsStep.Window,
                        row => ShowMetadataPreferences(_database.Metadata.Preferences, preferences => _database.Metadata.Preferences = preferences, row))
                ]),
            new("SettingsResources", "image", T("Recursos gráficos", "Artwork"),
                T("Región del arte, recursos de cada interfaz y proveedores de imágenes.", "Artwork region, resources of each interface and image providers."), () =>
                [
                    new("ResourcesRegion", "globe", T("Región del arte", "Artwork region"), null, T("Portadas de la región preferida", "Covers from the preferred region"),
                        SettingsStep.Window, row => ShowArtworkRegion(null, row)),
                    new("ResourcesPerInterface", "image", T("Recursos por interfaz", "Resources per interface"), null,
                        T("Qué se descarga y se muestra en cada interfaz", "What is downloaded and shown in each interface"), SettingsStep.Window,
                        row => ShowResourcePreferences(Profile(), Profile().Settings.Interfaces, Profile().Settings.Resources,
                            resources => SaveProfileSettings(id, settings => settings with { Resources = resources }), row)),
                    // PC games without a format of their own show as a DVD case (the default), a big box or a booklet
                    // (instrucción del usuario, 2026-12-18); Confirm goes to the next of the three.
                    new("ResourcesPcFormat", "image", T("Juegos de PC", "PC games"), PcPresentationName(_database.PhysicalFormats.PcDefault),
                        T("Cómo se muestran por defecto los juegos de PC sin formato propio", "How PC games without a format of their own are shown by default"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            _database.PhysicalFormats.PcDefault = _database.PhysicalFormats.PcDefault switch
                            {
                                PcPresentation.Dvd => PcPresentation.BigBox,
                                PcPresentation.BigBox => PcPresentation.Booklet,
                                _ => PcPresentation.Dvd
                            };
                            SettingsChanged(view, "ResourcesPcFormat");
                        }),
                    new("ResourcesProviders", "download", T("Proveedores de imágenes", "Image providers"), null,
                        T("Base de LaunchBox, orden de búsqueda y claves opcionales", "LaunchBox database, search order and optional keys"), SettingsStep.Window,
                        row => ShowProviderSettings(row, () => { }))
                ]),
            new("SettingsStorage", "storage", T("Almacenamiento y descargas", "Storage and downloads"),
                T("Espacio que ocupa el launcher y cola de descargas.", "Space used by the launcher and the download queue."), () =>
                [
                    new("StorageOpen", "storage", T("Almacenamiento", "Storage"), null, T("Espacio de recursos, caché y limpieza", "Resource space, cache and cleanup"),
                        SettingsStep.Screen, _ => ShowStorage(Profile())),
                    new("StorageDownloads", "download", T("Descargas", "Downloads"), null, T("Recursos gráficos y otras descargas", "Artwork and other downloads"),
                        SettingsStep.Screen, _ => ShowDownloads(Profile())),
                    // R17: the image cache keeps under this size; the copies used least recently go first.
                    new("StorageCacheLimit", "storage", T("Tamaño máximo de la caché", "Largest cache size"), $"{CurrentGraphics.CacheMb} MB",
                        T("Copias reducidas de las imágenes; se vuelven a crear cuando hacen falta", "Reduced copies of the images; they are made again when needed"),
                        SettingsStep.Inline, _ => Graphics("StorageCacheLimit", current => current with { CacheMb = NextOf(GraphicsPreferences.CacheSizes, current.CacheMb) }))
                ]),
            new("SettingsWindows", "windows", T("Windows y energía", "Windows and power"),
                T("Modo consola, inicio con Windows y opciones de energía.", "Console mode, start with Windows and power options."), () =>
                [
                    new("UniversalSettings", "windows", T("Ajustes de Windows", "Windows settings"), null,
                        T("Modo consola, inicio y páginas de Windows", "Console mode, startup and Windows pages"), SettingsStep.Window, row => ShowWindowsSettings(Profile(), row)),
                    new("SettingsPower", "power", T("Salir y energía", "Exit and power"), null,
                        T("Cerrar el launcher, suspender, hibernar o reiniciar", "Close the launcher, sleep, hibernate or restart"), SettingsStep.Screen,
                        _ => LeaveSettings(Profile(), [("root", "UniversalExit"), ("power", null)]))
                ]),
            new("SettingsSystem", "settings", T("Sistema", "System"),
                T("Respaldo, asistente inicial y acerca de.", "Backup, initial setup and about."), () =>
                [
                    new("SystemBackup", "backup", T("Respaldo y restablecimiento", "Backup and reset"), null,
                        T("Exportar, importar o restablecer los datos", "Export, import or reset the data"), SettingsStep.Screen, _ => ShowDataTools(Profile())),
                    new("SystemWizard", "wizard", T("Repetir asistente", "Run setup again"), null, T("Vuelve a la configuración inicial", "Goes back to the initial setup"),
                        SettingsStep.Screen, _ => ShowEditor(editing: Profile(), previous: Profile(), repeat: true)),
                    new("SystemAbout", "info", T("Acerca de", "About"), $"{LauncherVersion.Current}", T("Versión, licencias y actualizaciones", "Version, licenses and updates"),
                        SettingsStep.Screen, _ => ShowAbout(Profile()))
                ])
        ];
    }

    private string MetadataModeSummary()
    {
        try
        {
            var sources = _database.Metadata.Preferences.Sources;
            return sources == MetadataSources.All ? T("Local y Wikidata", "Local and Wikidata")
                : sources.HasFlag(MetadataSources.Wikidata) ? "Wikidata" : T("Biblioteca local", "Local library");
        }
        catch (Exception error) when (error is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return "";
        }
    }

    /// <summary>Quick graphics settings of the universal menu (R12): frame rate and motion, saved at once.</summary>
    private void ShowGraphicsQuick(LauncherProfile profile, Control? opener)
    {
        var window = CreateUniversalWindow("GraphicsQuick", T("Rendimiento gráfico", "Graphics performance"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        var indicator = AddSelection(window);
        indicator.Scope = window.Body;
        long id = profile.Id;
        DisplayPreferences Current() => (_store.ListProfiles().FirstOrDefault(item => item.Id == id) ?? profile).Settings.Display;
        var quality = new UniversalRow("GraphicsQuality", "stats", T("Calidad gráfica", "Graphics quality"), T("Bajo, medio, alto o ultra", "Low, medium, high or ultra"));
        var fps = new UniversalRow("GraphicsFps", "stats", T("Límite de fotogramas", "Frame rate limit"), T("Menos fotogramas gastan menos energía", "Fewer frames use less power"));
        var motion = new UniversalRow("GraphicsMotion", "resize", T("Reducir movimiento", "Reduce motion"), T("Sin animaciones ni desplazamientos de cámara", "No animations or camera moves"));
        var saver = new UniversalRow("GraphicsLowPower", "sleep", T("Bajo consumo", "Low power"), T("30 FPS y sin animaciones", "30 FPS and no animations"));
        foreach (var row in new[] { quality, fps, motion, saver })
        {
            row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            window.Body.AddChild(row);
        }
        void Show()
        {
            var display = Current();
            quality.Value = GraphicsPresetName(CurrentGraphics.Preset);
            fps.Value = FrameRateName(display.Fps);
            motion.Value = OnOff(display.ReduceMotion);
            saver.Value = display.Fps == 30 && display.ReduceMotion ? OnOff(true) : OnOff(false);
        }
        void Change(Func<DisplayPreferences, DisplayPreferences> change)
        {
            SaveProfileSettings(id, settings => settings with { Display = change(settings.Display) });
            Show();
        }
        quality.Pressed += () =>
        {
            SaveGraphics(NextGraphicsPreset(CurrentGraphics));
            Show();
        };
        fps.Pressed += () => Change(display => display with { Fps = NextOf(FrameRates, display.Fps) });
        motion.Pressed += () => Change(display => display with { ReduceMotion = !display.ReduceMotion });
        saver.Pressed += () => Change(display => display.Fps == 30 && display.ReduceMotion
            ? display with { Fps = DisplayPreferences.Default.Fps, ReduceMotion = DisplayPreferences.Default.ReduceMotion }
            : display with { Fps = 30, ReduceMotion = true });
        Show();
        SetFocusCycle([quality, fps, motion, saver, window.Cancel]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(560, 470), quality);
    }
}
