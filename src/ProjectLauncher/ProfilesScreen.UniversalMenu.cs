using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;

/// <summary>
/// The universal menu (R2): a side panel on the right, 35 % of the window and its full height, with the identity of the
/// universal windows. Its sections open in the same panel (a stack of pages: Back returns to the previous page with the
/// same option selected); windows open over it; full screens close it and, when left, bring back the interface and the
/// menu where it was. It replaces the old centred menu and the "Local profiles" screen, whose options live here now.
/// </summary>
public partial class ProfilesScreen
{
    private enum MenuStep { Page, Window, Screen, Stay, Close }

    /// <summary>One option of a page: <paramref name="Step"/> says what selecting it does to the menu.</summary>
    private sealed record MenuEntry(string Name, string Icon, string Title, MenuStep Step, Action<Control> Run, string? Description = null)
    {
        public bool Current { get; init; }
        public bool Disabled { get; init; }
        public bool Destructive { get; init; }
    }

    private sealed record MenuPage(string Key, string Title, IReadOnlyList<MenuEntry> Entries, string? Caption = null, string? Empty = null);

    private sealed class UniversalMenu
    {
        public required PopupPanel Dialog { get; init; }
        public required Control Root { get; init; }
        public required PanelContainer Side { get; init; }
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required Button Back { get; init; }
        public required VBoxContainer Rows { get; init; }
        public required ScrollContainer Scroll { get; init; }
        public required HBoxContainer Hints { get; init; }
        public required SelectionIndicator Indicator { get; init; }
        public required LauncherProfile Profile { get; set; }
        /// <summary>The open pages, the root first, each with the option selected when the next one opened.</summary>
        public List<(string Key, string? Selected)> Path { get; } = [];
        public Tween? Motion { get; set; }
        public Tween? PageMotion { get; set; }
        public bool Closing { get; set; }
    }

    private UniversalMenu? _menu;
    /// <summary>The option last selected on each page, while it stays valid (R2).</summary>
    private readonly Dictionary<string, string> _menuMemory = [];
    /// <summary>Restores the interface and selection the menu was opened over.</summary>
    private Action? _menuOrigin;
    /// <summary>Set when an option opened a full screen: leaving it restores the interface and reopens the menu there.</summary>
    private (Action Restore, List<(string Key, string? Selected)> Path)? _menuReturn;
    /// <summary>The interface and selection shown last, for screens reached without the menu.</summary>
    private Action? _lastInterfaceReturn;

    private bool UniversalMenuOpen => _menu is { Closing: false } menu && IsInstanceValid(menu.Dialog) && menu.Dialog.Visible;

    /// <param name="page">A page to open directly (F1 opens the settings, F2 the interfaces); the root is under it.</param>
    private void ShowUniversalMenu(LauncherProfile profile, Control? opener, string? page = null, IReadOnlyList<(string Key, string? Selected)>? path = null)
    {
        if (_menu is { } existing && IsInstanceValid(existing.Dialog))
        {
            // A fast second press never duplicates the panel: a closing menu finishes at once and opens again.
            if (!existing.Closing)
            {
                if (page is not null)
                    OpenMenuPage(page, forward: true);
                return;
            }
            FinishMenuClose(existing);
        }
        opener ??= GetViewport().GuiGetFocusOwner();
        _menuOrigin = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        var dialog = new PopupPanel
        {
            Name = "UniversalMenu", Exclusive = true, Transient = true, WrapControls = false, Transparent = true, TransparentBg = true,
            PopupWindow = false, Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast)
        };
        _windowLayer.Declare(dialog, opener);
        var root = new Control { Name = "UniversalMenuRoot" };
        dialog.AddChild(root);
        // The interface stays visible on the left, dimmed and blurred; a click there closes the menu.
        var outside = new Control { Name = "UniversalMenuOutside", MouseFilter = MouseFilterEnum.Stop };
        root.AddChild(outside);
        outside.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outside.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
            {
                outside.AcceptEvent();
                CloseUniversalMenu();
            }
        };
        var side = new PanelContainer { Name = "UniversalMenuPanel", ThemeTypeVariation = "UniversalSide" };
        root.AddChild(side);
        var margin = new MarginContainer();
        side.AddChild(margin);
        var frame = new VBoxContainer();
        frame.AddThemeConstantOverride("separation", 10);
        margin.AddChild(frame);

        var header = new HBoxContainer { Name = "UniversalMenuHeader" };
        header.AddThemeConstantOverride("separation", 12);
        var back = new Button { Name = "UniversalMenuBack", FocusMode = FocusModeEnum.None, Flat = true, TooltipText = T("Volver", "Back"),
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        back.Pressed += () => MenuBack();
        header.AddChild(back);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        var title = new Label { Name = "UniversalMenuTitle", ThemeTypeVariation = "UniversalHeader", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var caption = new Label { Name = "UniversalMenuCaption", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        titles.AddChild(title);
        titles.AddChild(caption);
        header.AddChild(titles);
        frame.AddChild(header);
        frame.AddChild(new HSeparator());

        // The selection glides under the rows; the list scrolls when it does not fit.
        var listArea = new Control { Name = "UniversalMenuList", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        var indicator = new SelectionIndicator { Name = "UniversalMenuSelection", ThemeTypeVariation = "SelectionIndicator", ReduceMotion = _display.ReduceMotion };
        listArea.AddChild(indicator);
        var scroll = new ScrollContainer
        {
            Name = "UniversalMenuScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, FocusMode = FocusModeEnum.None
        };
        listArea.AddChild(scroll);
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var rows = new VBoxContainer { Name = "UniversalMenuItems", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(rows);
        indicator.Scope = scroll;
        frame.AddChild(listArea);
        frame.AddChild(new HSeparator());
        var hints = new HBoxContainer { Name = "UniversalMenuHints", Alignment = BoxContainer.AlignmentMode.End };
        frame.AddChild(hints);

        var menu = new UniversalMenu
        {
            Dialog = dialog, Root = root, Side = side, Title = title, Caption = caption, Back = back, Rows = rows, Scroll = scroll,
            Hints = hints, Indicator = indicator, Profile = profile
        };
        _menu = menu;
        AddChild(dialog);
        dialog.WindowInput += input => MenuInput(menu, input);
        dialog.PopupHide += () =>
        {
            if (_menu == menu)
                _menu = null;
            dialog.QueueFree();
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                RestoreFocus(opener);
        };

        var viewport = GetWindow().Size;
        dialog.PopupOnParent(new Rect2I(Vector2I.Zero, viewport));
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        int pad = Math.Max(18, (Theme?.DefaultFontSize ?? 16) + 6);
        foreach (string edge in new[] { "left", "right" })
            margin.AddThemeConstantOverride($"margin_{edge}", pad);
        margin.AddThemeConstantOverride("margin_top", pad + 8);
        margin.AddThemeConstantOverride("margin_bottom", pad - 4);
        back.Icon = UniversalIcons.Get("back", (int)Math.Round((Theme?.DefaultFontSize ?? 16) * 1.5));

        menu.Path.Clear();
        menu.Path.Add(("root", null));
        if (path is not null)
            foreach (var step in path.Skip(1))
                menu.Path.Add(step);
        if (page is not null && page != "root")
            menu.Path.Add((page, null));
        // Pages that are no longer valid (an interface without options, a removed section) are left out.
        while (menu.Path.Count > 1 && MenuPageFor(menu.Path[^1].Key, profile) is null)
            menu.Path.RemoveAt(menu.Path.Count - 1);
        LayoutUniversalMenu();
        RenderMenuPage(menu, animate: false, forward: true,
            path is not null && path.Count > 0 && path[^1].Key == menu.Path[^1].Key ? path[^1].Selected : null);

        // Slides in from the right (250 ms); the backdrop darkens and blurs at the same time.
        double seconds = UniversalMotion.Scaled(UniversalMotion.MenuOpen, _display.ReduceMotion);
        if (seconds > 0)
        {
            float rest = side.Position.X;
            side.Position = side.Position with { X = root.Size.X };
            menu.Motion = side.CreateTween();
            menu.Motion.TweenProperty(side, "position:x", rest, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        RefreshInputHints();
    }

    /// <summary>Places the panel: 35 % of the width (of a 16:9 area on ultrawide screens), never narrower than its text needs.</summary>
    private void LayoutUniversalMenu()
    {
        if (_menu is not { } menu || !IsInstanceValid(menu.Dialog) || !menu.Dialog.Visible)
            return;
        var viewport = GetWindow().Size;
        if (menu.Dialog.Size != viewport)
        {
            menu.Dialog.Position = Vector2I.Zero;
            menu.Dialog.Size = viewport;
        }
        float width = MenuWidth(viewport);
        bool sliding = menu.Motion is { } motion && motion.IsValid() && motion.IsRunning();
        menu.Side.Size = new Vector2(width, viewport.Y);
        if (!sliding)
            menu.Side.Position = new Vector2(viewport.X - width, 0);
    }

    private float MenuWidth(Vector2I viewport)
    {
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float reference = Math.Min(viewport.X, viewport.Y * 16f / 9f) * 0.35f;
        float readable = font * 28;
        return Math.Min(viewport.X, Math.Max(reference, readable));
    }

    private void CloseUniversalMenu(bool instant = false, Action? then = null)
    {
        if (_menu is not { } menu || !IsInstanceValid(menu.Dialog))
        {
            then?.Invoke();
            return;
        }
        if (menu.Closing)
            return;
        RememberMenuSelection(menu);
        double seconds = instant ? 0 : UniversalMotion.Scaled(UniversalMotion.MenuClose, _display.ReduceMotion);
        if (seconds <= 0)
        {
            menu.Dialog.Hide();
            then?.Invoke();
            return;
        }
        menu.Closing = true;
        _backdrop?.FadeTo(false, seconds, _display.HighContrast);
        _backdropShown = false;
        menu.Motion?.Kill();
        menu.Motion = menu.Side.CreateTween();
        menu.Motion.TweenProperty(menu.Side, "position:x", menu.Root.Size.X, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        menu.Motion.TweenCallback(Callable.From(() =>
        {
            FinishMenuClose(menu);
            then?.Invoke();
        }));
    }

    private void FinishMenuClose(UniversalMenu menu)
    {
        menu.Motion?.Kill();
        if (IsInstanceValid(menu.Dialog) && menu.Dialog.Visible)
            menu.Dialog.Hide();
        if (_menu == menu)
            _menu = null;
    }

    private void MenuInput(UniversalMenu menu, InputEvent input)
    {
        if (menu.Closing)
        {
            menu.Dialog.SetInputAsHandled();
            return;
        }
        if (input.IsActionPressed("ui_cancel"))
        {
            menu.Dialog.SetInputAsHandled();
            MenuBack();
        }
        else if (input.IsActionPressed("launcher_universal"))
        {
            menu.Dialog.SetInputAsHandled();
            CloseUniversalMenu();
        }
        else if (input.IsActionPressed("ui_left") && menu.Path.Count > 1)
        {
            menu.Dialog.SetInputAsHandled();
            MenuBack();
        }
        else if (input.IsActionPressed("ui_right") && menu.Dialog.GuiGetFocusOwner() is UniversalRow { Trail: RowTrail.Submenu, Disabled: false } row)
        {
            menu.Dialog.SetInputAsHandled();
            row.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    /// <summary>Back: the previous page with the same option selected, or closes the menu at the root.</summary>
    private void MenuBack()
    {
        if (_menu is not { Closing: false } menu)
            return;
        if (menu.Path.Count <= 1)
        {
            CloseUniversalMenu();
            return;
        }
        RememberMenuSelection(menu);
        menu.Path.RemoveAt(menu.Path.Count - 1);
        RenderMenuPage(menu, animate: true, forward: false, menu.Path[^1].Selected);
    }

    private void OpenMenuPage(string key, bool forward)
    {
        if (_menu is not { Closing: false } menu || MenuPageFor(key, menu.Profile) is null)
            return;
        RememberMenuSelection(menu);
        menu.Path[^1] = (menu.Path[^1].Key, menu.Dialog.GuiGetFocusOwner() is UniversalRow focused ? focused.Name.ToString() : menu.Path[^1].Selected);
        menu.Path.Add((key, null));
        RenderMenuPage(menu, animate: true, forward);
    }

    private void RememberMenuSelection(UniversalMenu menu)
    {
        if (IsInstanceValid(menu.Dialog) && menu.Dialog.GuiGetFocusOwner() is UniversalRow row && menu.Rows.IsAncestorOf(row) && menu.Path.Count > 0)
        {
            _menuMemory[menu.Path[^1].Key] = row.Name;
            menu.Path[^1] = (menu.Path[^1].Key, row.Name);
        }
    }

    /// <summary>Shows the page on top of the path, replacing the rows of the previous one (150 ms, no extra panel).</summary>
    private void RenderMenuPage(UniversalMenu menu, bool animate, bool forward, string? select = null)
    {
        var page = MenuPageFor(menu.Path[^1].Key, menu.Profile);
        if (page is null)
        {
            menu.Path.RemoveAt(menu.Path.Count - 1);
            if (menu.Path.Count == 0)
                menu.Path.Add(("root", null));
            page = MenuPageFor(menu.Path[^1].Key, menu.Profile)!;
        }
        menu.Title.Text = page.Title;
        menu.Caption.Text = page.Caption ?? "";
        menu.Caption.Visible = !string.IsNullOrEmpty(page.Caption);
        menu.Back.Visible = menu.Path.Count > 1;
        foreach (Node child in menu.Rows.GetChildren())
        {
            menu.Rows.RemoveChild(child);
            child.QueueFree();
        }
        var built = new List<UniversalRow>();
        foreach (var entry in page.Entries)
        {
            var row = new UniversalRow(entry.Name, entry.Icon, entry.Title, entry.Description,
                entry.Current ? RowTrail.Current : entry.Step == MenuStep.Page ? RowTrail.Submenu : RowTrail.None)
            {
                Disabled = entry.Disabled, Destructive = entry.Destructive, SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All
            };
            row.Pressed += () => RunMenuEntry(menu, page, entry, row);
            menu.Rows.AddChild(row);
            built.Add(row);
        }
        if (built.Count == 0)
            menu.Rows.AddChild(new Label
            {
                Name = "UniversalMenuEmpty", Text = page.Empty ?? T("No hay opciones aquí.", "There are no options here."),
                ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        if (built.Count > 0)
        {
            SetFocusCycle(built);
            string? wanted = select ?? _menuMemory.GetValueOrDefault(page.Key);
            var focus = built.FirstOrDefault(row => wanted is not null && row.Name.ToString() == wanted) ?? built.FirstOrDefault(row => !row.Disabled) ?? built[0];
            focus.GrabFocus();
        }
        else
            menu.Dialog.GrabFocus();
        BuildMenuHints(menu);

        double seconds = animate ? UniversalMotion.Scaled(UniversalMotion.PageChange, _display.ReduceMotion) : 0;
        menu.PageMotion?.Kill();
        if (seconds > 0)
        {
            menu.Rows.Modulate = new Color(1, 1, 1, 0);
            menu.Rows.Position = menu.Rows.Position with { X = forward ? 28 : -28 };
            menu.PageMotion = menu.Rows.CreateTween().SetParallel();
            menu.PageMotion.TweenProperty(menu.Rows, "modulate:a", 1f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            menu.PageMotion.TweenProperty(menu.Rows, "position:x", 0f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else
            menu.Rows.Modulate = Colors.White;
    }

    private void RunMenuEntry(UniversalMenu menu, MenuPage page, MenuEntry entry, UniversalRow row)
    {
        if (menu.Closing || entry.Disabled || _menu != menu)
            return;
        _menuMemory[page.Key] = entry.Name;
        menu.Path[^1] = (page.Key, entry.Name);
        switch (entry.Step)
        {
            case MenuStep.Page:
            case MenuStep.Window:
            case MenuStep.Stay:
                entry.Run(row);
                if (entry.Step == MenuStep.Stay && _menu == menu && !menu.Closing)
                    RenderMenuPage(menu, animate: false, forward: true, entry.Name);
                break;
            case MenuStep.Screen:
                // The full screen replaces the interface; leaving it restores the interface and this page of the menu.
                var path = menu.Path.ToList();
                var origin = _menuOrigin;
                _menuReturn = origin is null ? null : (origin, path);
                CloseUniversalMenu(instant: true);
                entry.Run(row);
                break;
            default:
                CloseUniversalMenu(then: () => entry.Run(row));
                break;
        }
    }

    /// <summary>The way back from a full screen opened from the menu, or from any screen to the last interface.</summary>
    private void ReturnToLauncher(LauncherProfile active)
    {
        if (_menuReturn is { } saved)
        {
            _menuReturn = null;
            saved.Restore();
            if (_store.GetActiveProfile() is { } profile)
                ShowUniversalMenu(profile, GetViewport().GuiGetFocusOwner(), path: saved.Path);
            return;
        }
        if (_lastInterfaceReturn is { } last)
            last();
        else
            ShowStartupInterface(_store.GetActiveProfile() ?? active);
    }

    /// <summary>A full screen of the menu returns here: the interface, then the menu where it was.</summary>
    private Action ReturnFromMenu(LauncherProfile profile) => () => ReturnToLauncher(profile);

    private void BuildMenuHints(UniversalMenu menu)
    {
        foreach (Node child in menu.Hints.GetChildren())
        {
            menu.Hints.RemoveChild(child);
            child.QueueFree();
        }
        bool controller = _lastInput == InputKind.Controller;
        var symbols = CurrentSymbols();
        string confirm = controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
        string back = controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
        var hints = new List<ControlHint>
        {
            new(confirm, T("Seleccionar", "Select"), null),
            new(back, menu.Path.Count > 1 ? T("Volver", "Back") : T("Cerrar", "Close"), MenuBack)
        };
        if (menu.Path.Count > 1)
            hints.Add(new(HintKey(ShortcutAction.Universal), T("Cerrar", "Close"), () => CloseUniversalMenu()));
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        menu.Hints.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            menu.Hints.AddChild(HintItem(hint, style, size));
    }

    // --- Pages ----------------------------------------------------------------------------------------------------

    private LauncherInterface? MenuInterface() => FrontInterface()?.Type ?? _interface?.Type ?? _lastInterfaceType;

    private LauncherInterface? _lastInterfaceType;

    private MenuPage? MenuPageFor(string key, LauncherProfile profile) => key switch
    {
        "root" => RootPage(profile),
        "interfaces" => InterfacesPage(profile),
        "library" => LibraryPage(profile),
        "music" => MusicPage(profile),
        "options" => InterfaceOptionsPage(profile),
        "settings" => SettingsPage(profile),
        "users" => UsersPage(profile),
        "startup" => StartupPage(profile),
        "resources" => ResourcesPage(profile),
        "system" => SystemPage(profile),
        "apps" => AppsPage(profile),
        "quick" => QuickPage(profile),
        "power" => PowerPage(),
        _ => null
    };

    private MenuEntry Sub(string name, string icon, string title, string page, string? description = null) =>
        new(name, icon, title, MenuStep.Page, _ => OpenMenuPage(page, forward: true), description);

    private MenuPage RootPage(LauncherProfile profile)
    {
        var type = MenuInterface();
        var entries = new List<MenuEntry>
        {
            Sub("UniversalInterface", "interfaces", T("Cambiar de interfaz", "Switch interface"), "interfaces",
                type is { } shown ? T($"Ahora: {InterfaceName(shown)}", $"Now: {InterfaceName(shown)}") : null),
            Sub("UniversalLibrary", "library", T("Biblioteca de juegos", "Game library"), "library",
                T("Administrar, importar, metadatos y estadísticas", "Manage, import, metadata and statistics")),
            Sub("UniversalMusic", "music", T("Música", "Music"), "music",
                _music.Track is { } track ? (_music.Playing ? T("Sonando: ", "Playing: ") : T("En pausa: ", "Paused: ")) + track.Title
                    : T("Álbumes, bandas sonoras y listas", "Albums, soundtracks and playlists")),
            new("UniversalSearch", "search", T("Buscar", "Search"), MenuStep.Screen,
                _ => ShowLibrary(profile, returnTo: ReturnFromMenu(profile), focusSearch: true), T("Busca en toda la biblioteca", "Search the whole library"))
        };
        if (type is { } current)
            entries.Add(Sub("UniversalInterfaceOptions", "options", T($"Opciones de {InterfaceName(current)}", $"{InterfaceName(current)} options"), "options",
                T("Distribución, organización y personalización", "Layout, organisation and customisation")));
        entries.Add(Sub("UniversalUser", "settings", T("Usuario y configuración", "User and settings"), "settings",
            T($"Perfil: {profile.Name}", $"Profile: {profile.Name}")));
        entries.Add(Sub("UniversalApps", "apps", T("Aplicaciones", "Applications"), "apps", T("Programas añadidos al launcher", "Programs added to the launcher")));
        entries.Add(Sub("UniversalQuick", "quick", T("Ajustes rápidos", "Quick settings"), "quick", T("Audio, monitor y Windows", "Audio, monitor and Windows")));
        // Suspended by the user in the redesign (R0): only with LauncherFeatures.CommunityContent on.
        if (LauncherFeatures.CommunityContent)
            entries.Add(new("UniversalPackages", "collection", T("Contenido comunitario", "Community content"), MenuStep.Window, row => ShowPackages(profile, row)));
        entries.Add(new("UniversalDownloads", "download", T("Descargas", "Downloads"), MenuStep.Screen,
            _ => ShowDownloads(profile, ReturnFromMenu(profile)), T("Recursos gráficos y otras descargas", "Artwork and other downloads")));
        entries.Add(new("UniversalDesktop", "desktop", T("Ir al escritorio", "Go to the desktop"), MenuStep.Close, _ => ShowDesktop()));
        entries.Add(Sub("UniversalExit", "power", T("Salir y energía", "Exit and power"), "power"));
        return new MenuPage("root", T("Menú", "Menu"), entries, T($"{profile.Name} · {(type is { } t ? InterfaceName(t) : "Project Launcher")}",
            $"{profile.Name} · {(type is { } u ? InterfaceName(u) : "Project Launcher")}"));
    }

    private MenuPage InterfacesPage(LauncherProfile profile)
    {
        var current = FrontInterface()?.Type;
        var entries = Interfaces.Where(type => profile.Settings.Interfaces.HasFlag(type)).Select(type =>
            new MenuEntry($"UniversalInterface{type}", type switch { LauncherInterface.Shelf => "shelf", LauncherInterface.Xmb => "xmb", _ => "grid" },
                InterfaceName(type), type == current ? MenuStep.Close : MenuStep.Screen, _ =>
                {
                    if (type == current)
                        return;
                    // Switching starts the new interface at its beginning; the music and the downloads go on.
                    _menuReturn = null;
                    ShowInterface(_store.GetActiveProfile() ?? profile, type);
                }, type == current ? T("Interfaz activa", "Active interface") : null) { Current = type == current }).ToList();
        return new MenuPage("interfaces", T("Cambiar de interfaz", "Switch interface"), entries,
            T("Solo las interfaces activadas en el perfil", "Only the interfaces enabled in the profile"));
    }

    private MenuPage LibraryPage(LauncherProfile profile)
    {
        var back = ReturnFromMenu(profile);
        var entries = new List<MenuEntry>
        {
            new("LibraryManage", "library", T("Administrar biblioteca", "Manage library"), MenuStep.Screen, _ => ShowLibrary(profile, returnTo: back),
                T("Lista, filtros, ficha y recursos de cada juego", "List, filters, details and resources of each game")),
            new("LibraryImport", "import", T("Añadir o importar juegos", "Add or import games"), MenuStep.Screen, _ => ShowImportMenu(back),
                T("Steam, Epic, carpetas, ROM y archivos", "Steam, Epic, folders, ROMs and files")),
            new("LibraryMetadataReview", "document", T("Revisar metadatos en lote", "Review metadata in batch"), MenuStep.Screen, _ => ShowMetadataBatch(back)),
            new("LibraryMetadataEdit", "text", T("Editar metadatos en lote", "Edit metadata in batch"), MenuStep.Screen, _ => ShowBulkMetadataEdit(back)),
            new("LibraryStatistics", "stats", T("Estadísticas", "Statistics"), MenuStep.Screen, _ => ShowStatistics(profile),
                T("Tiempo de juego e historial", "Play time and history"))
        };
        if (MenuInterface() is { } type)
            entries.Add(Sub("LibraryOrganize", "collection", T("Organización y colecciones", "Organisation and collections"), "options",
                T($"Carpetas, colecciones y orden en {InterfaceName(type)}", $"Folders, collections and order in {InterfaceName(type)}")));
        return new MenuPage("library", T("Biblioteca de juegos", "Game library"), entries);
    }

    private MenuPage MusicPage(LauncherProfile profile)
    {
        var back = ReturnFromMenu(profile);
        var entries = new List<MenuEntry>();
        if (_music.Track is { } track)
        {
            // The controls act on the one player of the launcher: the music never restarts because of the menu.
            entries.Add(new("MusicMenuToggle", _music.Playing ? "pause" : "play", _music.Playing ? T("Pausar", "Pause") : T("Reanudar", "Resume"),
                MenuStep.Stay, _ => _music.Toggle(), string.IsNullOrWhiteSpace(track.Artist) ? track.Title : $"{track.Title} · {track.Artist}"));
            entries.Add(new("MusicMenuNext", "next", T("Siguiente", "Next"), MenuStep.Stay, _ => _music.Next()));
            entries.Add(new("MusicMenuPrevious", "previous", T("Anterior", "Previous"), MenuStep.Stay, _ => _music.Previous()));
            entries.Add(new("MusicMenuQueue", "queue", T("Reproducción actual", "Now playing"), MenuStep.Window, row => ShowMusicQueue(row),
                T("Cola de reproducción", "Playback queue")));
            entries.Add(new("MusicMenuPlayer", "fullscreen", T("Reproductor completo", "Full player"), MenuStep.Window, row => ShowMusicPlayer(row),
                T("A pantalla completa, con los colores de la portada", "Full screen, with the colours of the cover")));
        }
        entries.Add(new("MusicMenuAlbums", "music", T("Álbumes", "Albums"), MenuStep.Screen, _ => ShowMusic(profile, back, MusicTab.Albums),
            T("Biblioteca musical", "Music library")));
        entries.Add(new("MusicMenuSoundtracks", "disc", T("Bandas sonoras", "Soundtracks"), MenuStep.Screen, _ => ShowMusic(profile, back, MusicTab.Soundtracks)));
        entries.Add(new("MusicMenuPlaylists", "queue", T("Listas de reproducción", "Playlists"), MenuStep.Screen, _ => ShowMusic(profile, back, MusicTab.Playlists)));
        entries.Add(new("MusicMenuFavorites", "star", T("Favoritos", "Favourites"), MenuStep.Screen, _ => ShowMusic(profile, back, MusicTab.Favorites)));
        entries.Add(new("MusicMenuSearch", "search", T("Buscar música", "Search music"), MenuStep.Screen, _ => ShowMusic(profile, back, MusicTab.Search)));
        return new MenuPage("music", T("Música", "Music"), entries,
            _music.Track is null ? T("No suena nada ahora", "Nothing is playing now") : _music.Playing ? T("Sonando", "Playing") : T("En pausa", "Paused"));
    }

    private MenuPage? InterfaceOptionsPage(LauncherProfile profile)
    {
        if (MenuInterface() is not { } type)
            return null;
        var entries = new List<MenuEntry>();
        if (FrontInterface() is { InterfaceActions: { } actions } context)
        {
            int index = 0;
            foreach (var action in actions(context.Surface).Interface)
            {
                var run = action.Run;
                entries.Add(new($"InterfaceOption{index++}", "options", action.Text, MenuStep.Close, _ => run()));
            }
        }
        return new MenuPage("options", T($"Opciones de {InterfaceName(type)}", $"{InterfaceName(type)} options"), entries,
            T("Se aplican a la interfaz activa", "They apply to the active interface"),
            T("Vuelve a la interfaz para ver sus opciones.", "Go back to the interface to see its options."));
    }

    private MenuPage SettingsPage(LauncherProfile profile) => new("settings", T("Usuario y configuración", "User and settings"),
    [
        Sub("SettingsUsers", "user", T("Usuarios y perfiles", "Users and profiles"), "users", T($"Perfil activo: {profile.Name}", $"Active profile: {profile.Name}")),
        Sub("SettingsInterfaces", "interfaces", T("Interfaces", "Interfaces"), "startup",
            T($"Inicio: {InterfaceName(profile.Settings.StartupInterface)}", $"Startup: {InterfaceName(profile.Settings.StartupInterface)}")),
        new("SettingsDisplay", "monitor", T("Pantalla y accesibilidad", "Display and accessibility"), MenuStep.Window,
            row => ShowAppearancePreview(profile.Settings.Display, display => SaveProfileSettings(profile.Id, settings => settings with { Display = display }), (Button)row),
            T("Tamaño del texto, contraste, movimiento y fotogramas", "Text size, contrast, motion and frame rate")),
        new("SettingsControls", "controller", T("Controles", "Controls"), MenuStep.Screen, _ => ShowControls(profile),
            T("Mandos, teclado y accesos directos", "Controllers, keyboard and shortcuts")),
        new("SettingsEmulators", "chip", T("Emuladores", "Emulators"), MenuStep.Screen, _ => ShowEmulators(profile)),
        new("SettingsMetadata", "document", T("Metadatos", "Metadata"), MenuStep.Window,
            row => ShowMetadataPreferences(_database.Metadata.Preferences, preferences => _database.Metadata.Preferences = preferences, (Button)row),
            T("Fuentes y modo de los metadatos", "Metadata sources and mode")),
        Sub("SettingsResources", "image", T("Recursos gráficos", "Artwork"), "resources", T("Región del arte, recursos por interfaz y proveedores", "Artwork region, resources per interface and providers")),
        new("SettingsStorage", "storage", T("Almacenamiento", "Storage"), MenuStep.Screen, _ => ShowStorage(profile)),
        Sub("SettingsSystem", "settings", T("Sistema", "System"), "system", T("Respaldo, asistente y acerca de", "Backup, setup and about"))
    ]);

    private MenuPage UsersPage(LauncherProfile profile)
    {
        var entries = _store.ListProfiles().Select(other => new MenuEntry($"UsersProfile{other.Id}", "user", other.Name,
            other.Id == profile.Id ? MenuStep.Stay : MenuStep.Screen, _ =>
            {
                if (other.Id != profile.Id)
                    ActivateProfile(other.Id);
            }, other.Id == profile.Id ? T("Perfil activo", "Active profile") : T("Cambiar a este perfil", "Switch to this profile"))
        { Current = other.Id == profile.Id }).ToList();
        entries.Add(new("UsersEdit", "settings", T("Ajustes del perfil", "Profile settings"), MenuStep.Screen,
            _ => ShowEditor(editing: profile, previous: profile), T("Idioma, interfaces, apariencia y recursos", "Language, interfaces, appearance and resources")));
        entries.Add(new("UsersNew", "user-add", T("Nuevo perfil", "New profile"), MenuStep.Screen, _ => ShowEditor(previous: profile),
            T("Solo los datos del perfil; la configuración general se conserva", "Profile data only; the general setup is kept")));
        return new MenuPage("users", T("Usuarios y perfiles", "Users and profiles"), entries);
    }

    private MenuPage StartupPage(LauncherProfile profile)
    {
        var entries = Interfaces.Where(type => profile.Settings.Interfaces.HasFlag(type)).Select(type =>
            new MenuEntry($"StartupInterface{type}", "check", InterfaceName(type), MenuStep.Stay, _ =>
            {
                SaveProfileSettings(profile.Id, settings => settings with { StartupInterface = type });
            }, type == profile.Settings.StartupInterface ? T("Interfaz de inicio", "Startup interface") : T("Usar al iniciar", "Use at startup"))
            { Current = type == profile.Settings.StartupInterface }).ToList();
        entries.Add(new("StartupEnabled", "interfaces", T("Activar o desactivar interfaces", "Enable or disable interfaces"), MenuStep.Screen,
            _ => ShowEditor(editing: profile, previous: profile), T("En los ajustes del perfil", "In the profile settings")));
        return new MenuPage("startup", T("Interfaces", "Interfaces"), entries, T("Interfaz de inicio guardada", "Saved startup interface"));
    }

    private MenuPage ResourcesPage(LauncherProfile profile) => new("resources", T("Recursos gráficos", "Artwork"),
    [
        new("ResourcesRegion", "globe", T("Región del arte", "Artwork region"), MenuStep.Window, row => ShowArtworkRegion(null, (Button)row),
            T("Portadas de la región preferida", "Covers from the preferred region")),
        new("ResourcesPerInterface", "image", T("Recursos por interfaz", "Resources per interface"), MenuStep.Window,
            row => ShowResourcePreferences(profile, profile.Settings.Interfaces, profile.Settings.Resources,
                resources => SaveProfileSettings(profile.Id, settings => settings with { Resources = resources }), (Button)row),
            T("Qué se descarga y se muestra en cada interfaz", "What is downloaded and shown in each interface")),
        new("ResourcesProviders", "download", T("Proveedores de imágenes", "Image providers"), MenuStep.Window,
            row => ShowProviderSettings((Button)row, () => { }),
            T("Base de LaunchBox, orden de búsqueda y claves opcionales", "LaunchBox database, search order and optional keys"))
    ]);

    private MenuPage SystemPage(LauncherProfile profile) => new("system", T("Sistema", "System"),
    [
        new("SystemBackup", "backup", T("Respaldo y restablecimiento", "Backup and reset"), MenuStep.Screen, _ => ShowDataTools(profile)),
        new("SystemWizard", "wizard", T("Repetir asistente", "Run setup again"), MenuStep.Screen,
            _ => ShowEditor(editing: profile, previous: profile, repeat: true), T("Vuelve a la configuración inicial", "Goes back to the initial setup")),
        new("SystemAbout", "info", T("Acerca de", "About"), MenuStep.Screen, _ => ShowAbout(profile), T("Versión, licencias y actualizaciones", "Version, licenses and updates"))
    ]);

    private MenuPage AppsPage(LauncherProfile profile)
    {
        var entries = _database.Apps.List().Select(app => new MenuEntry($"AppsLaunch{app.Id}", "apps", app.Name, MenuStep.Stay, row =>
        {
            var problem = LaunchExternalApp(app);
            if (problem is not null)
                ShowNotice("ExternalAppProblem", NoticeKind.Error, T("No se pudo abrir la aplicación", "The application could not open"), problem, null, row);
        }, T("Abrir", "Open"))).ToList();
        entries.Add(new("AppsManage", "settings", T("Administrar aplicaciones", "Manage applications"), MenuStep.Window, row => ShowExternalApps(profile, row),
            T("Añadir, abrir o quitar programas", "Add, open or remove programs")));
        return new MenuPage("apps", T("Aplicaciones", "Applications"), entries);
    }

    private MenuPage QuickPage(LauncherProfile profile) => new("quick", T("Ajustes rápidos", "Quick settings"),
    [
        new("UniversalAudio", "audio", T("Audio", "Audio"), MenuStep.Window, row => ShowAudioPanel(profile, row), T("Volumen y salida de sonido", "Volume and sound output")),
        new("UniversalMonitor", "monitor", T("Monitor", "Monitor"), MenuStep.Window, row => ShowMonitorChoice(row), T("Pantalla del launcher", "Launcher screen")),
        new("UniversalSettings", "windows", T("Ajustes de Windows", "Windows settings"), MenuStep.Window, row => ShowWindowsSettings(profile, row),
            T("Modo consola, inicio y páginas de Windows", "Console mode, startup and Windows pages")),
        // Suspended by the user in the redesign (R0): only with LauncherFeatures.PerformanceMonitor on.
        .. LauncherFeatures.PerformanceMonitor
            ? [new MenuEntry("UniversalPerformance", "stats", T("Rendimiento", "Performance"), MenuStep.Window, row => ShowPerformance(row))]
            : Array.Empty<MenuEntry>()
    ]);

    private MenuPage PowerPage()
    {
        IReadOnlySet<PowerAction> available;
        try
        {
            available = _windows.AvailablePowerActions();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            available = new HashSet<PowerAction> { PowerAction.CloseLauncher };
        }
        var entries = Enum.GetValues<PowerAction>().Where(available.Contains).Select(action => new MenuEntry($"Exit{action}", action switch
        {
            PowerAction.CloseLauncher => "exit",
            PowerAction.Sleep => "sleep",
            PowerAction.Hibernate => "hibernate",
            PowerAction.Restart => "restart",
            _ => "power"
        }, PowerName(action), MenuStep.Window, row => ConfirmPower(action, row))).ToList();
        return new MenuPage("power", T("Salir y energía", "Exit and power"), entries,
            available.Contains(PowerAction.Hibernate) ? null : T("Windows no ofrece hibernar en este equipo.", "Windows does not offer hibernation on this computer."));
    }

    /// <summary>Saves a change of the active profile's settings and refreshes the menu that shows them.</summary>
    private void SaveProfileSettings(long profileId, Func<ProfileSettings, ProfileSettings> change)
    {
        var profile = _store.ListProfiles().FirstOrDefault(item => item.Id == profileId);
        if (profile is null)
            return;
        try
        {
            _store.UpdateSettings(profileId, change(profile.Settings));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushWarning($"Profile settings not saved ({error.GetType().Name}).");
            ShowNotice("SettingsProblem", NoticeKind.Error, T("No se guardó el ajuste", "The setting was not saved"),
                T("El ajuste no es válido para este perfil.", "The setting is not valid for this profile."), error.Message, null);
            return;
        }
        var updated = _store.GetActiveProfile();
        if (updated is not null && updated.Id == profileId)
        {
            ApplyAppearance(updated.Settings.Display);
            if (_menu is { } menu)
                menu.Profile = updated;
        }
    }

    /// <summary>Switches the active profile: its music settings load and its startup interface opens.</summary>
    private void ActivateProfile(long id)
    {
        try
        {
            _store.Activate(id);
            // Listening belongs to a profile: the new profile starts silent with its own player settings.
            _music.Stop();
            _music.LoadPreferences();
            _menuReturn = null;
            _lastInterfaceReturn = null;
            ShowStartupInterface(_store.GetActiveProfile()!);
        }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushError($"Profile activation failed ({error.GetType().Name}).");
            ShowNotice("ProfileProblem", NoticeKind.Error, T("No se pudo cambiar de perfil", "Could not switch profiles"),
                T("El perfil sigue siendo el mismo.", "The profile stays the same."), error.Message, null);
        }
    }
}
