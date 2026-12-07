using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private bool _gridEditing;
    private GridSurface? _gridSurface;

    /// <summary>Opens the Grid. A negative page shows the page that holds <paramref name="selected"/>.</summary>
    private void ShowGrid(LauncherProfile active, int page = -1, long selected = 0)
    {
        var browser = BeginInterface(active, "GridBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Grid);
        var choose = new Button { Text = T("Opciones", "Options") };
        choose.Pressed += () => _viewOptions?.Invoke(choose);
        tools.AddChild(choose);
        tools.MoveChild(choose, 1);

        var firstFocus = BuildGrid(browser, active, preview: false, page, selected, above: choose, libraryButton: library, detailsButton: details);
        if (firstFocus is not null)
            foreach (var button in tools.GetChildren().OfType<Button>())
                button.FocusNeighborBottom = button.GetPathTo(firstFocus);
        var exit = _back;
        var surface = _gridSurface;
        _back = () =>
        {
            if (surface is not null && IsInstanceValid(surface) && surface.CancelHold())
                return;
            if (_gridEditing)
            {
                _gridEditing = false;
                long current = surface?.FocusedSlot is int slot ? surface.GameAt(slot) ?? 0 : 0;
                ShowGrid(active, -1, current);
                return;
            }
            exit?.Invoke();
        };
        Control focus = firstFocus ?? library;
        focus.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Grid, browser, focus, "GridTutorial",
            T("Muévete entre los juegos para ver su presentación y confirma para jugar. Opciones permite elegir la colección, cambiar la vista, editar el diseño, abrir la ficha o acceder al selector. Usa Biblioteca para importar juegos.",
                "Move between games to see their presentation and confirm to play. Options lets you choose the collection, change the view, edit the layout, open the game details or open the interface selector. Use Library to import games."));
    }

    private Control? BuildGrid(VBoxContainer browser, LauncherProfile? profile, bool preview, int page = -1, long selected = 0,
        Control? above = null, Button? libraryButton = null, Button? detailsButton = null)
    {
        var preferences = preview || profile is null
            ? new GridPreferences(GameFilter.All)
            : _database.Collections.GetGridPreferences(profile.Id);
        IReadOnlyList<GameEntry> matching = preview || profile is null
            ? _library.ListPage().Entries
            : _database.Collections.List(profile.Id, preferences.Collection);
        bool filtered = !preferences.Collection.IsEmpty;
        bool samples = preview && matching.Count == 0;
        IReadOnlyList<GameEntry> games = samples
            ? [new(-1, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(-2, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(-3, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : matching;
        // The free layout belongs to the whole library; a collection is shown in its own order.
        bool freeLayout = !preview && profile is not null && !filtered;
        if (!freeLayout)
            _gridEditing = false;
        bool editing = freeLayout && _gridEditing;
        IReadOnlyList<GameEntry?> arrangement = freeLayout ? _database.GridLayouts.Arrange(profile!.Id, games) : games;
        var shape = GridShape.For(preferences.TileSize);
        bool paged = preferences.Navigation == GridNavigation.Pages;
        int capacity = shape.PageCapacity;
        int lastPage = Math.Max(0, (editing ? arrangement.Count : arrangement.Count - 1) / capacity);
        if (page < 0)
        {
            int found = arrangement.ToList().FindIndex(game => game?.Id == selected && selected != 0);
            page = found < 0 ? 0 : found / capacity;
        }
        page = paged ? Math.Clamp(page, 0, lastPage) : 0;
        int firstSlot = paged ? page * capacity : 0;
        var visible = paged ? arrangement.Skip(firstSlot).Take(capacity).ToArray() : arrangement.ToArray();
        bool hasGames = games.Count > 0;

        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        browser.AddChild(split);
        var presentation = new PanelContainer { Name = "GridPresentation", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        split.AddChild(presentation);
        var artwork = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(0.48f, 0.48f, 0.48f)
        };
        presentation.AddChild(artwork);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddThemeConstantOverride("margin_left", 20);
        inset.AddThemeConstantOverride("margin_right", 20);
        presentation.AddChild(inset);
        var details = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        inset.AddChild(details);
        var logo = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0, 48), Visible = false, MouseFilter = MouseFilterEnum.Ignore
        };
        details.AddChild(logo);
        var title = new Label { Name = "GridSelectionTitle", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        title.AddThemeFontSizeOverride("font_size", HeadingSize);
        details.AddChild(title);
        var caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        details.AddChild(caption);

        var surface = new GridSurface { Name = "GridTiles", Visible = hasGames };
        split.AddChild(surface);
        if (!preview)
            _gridSurface = surface;
        var empty = new Label
        {
            Name = "GridEmpty", Visible = !hasGames, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = filtered ? T("Ningún juego coincide con la colección. Cámbiala desde Opciones → Colección.",
                "No game matches the collection. Change it from Options → Collection.") : T("Importa juegos desde Biblioteca.", "Import games from Library.")
        };
        browser.AddChild(empty);
        if (editing)
            browser.AddChild(new Label
            {
                Name = "GridEditHint", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("Editando el diseño: Confirmar toma un juego y lo suelta en otra celda (si está ocupada, se intercambian). Con el ratón, arrástralo. Opciones inserta o quita huecos. Atrás termina.",
                    "Editing the layout: Confirm picks up a game and drops it on another cell (an occupied cell swaps them). With the mouse, drag it. Options inserts or removes gaps. Back finishes.")
            });
        var bar = new HBoxContainer();
        browser.AddChild(bar);
        var show = new Button { Text = T("Ocultar presentación", "Hide presentation"), Visible = hasGames };
        show.Pressed += TogglePresentation;
        bar.AddChild(show);
        if (!preview)
        {
            if (paged)
            {
                var previous = new Button { Text = T("Anterior", "Previous"), Disabled = page == 0, Visible = hasGames };
                var next = new Button { Text = T("Siguiente", "Next"), Disabled = page >= lastPage, Visible = hasGames };
                previous.Pressed += () => ShowGrid(profile!, page - 1);
                next.Pressed += () => ShowGrid(profile!, page + 1);
                bar.AddChild(previous);
                if (hasGames)
                    bar.AddChild(new Label { Name = "GridPage", Text = $"{page + 1} / {lastPage + 1}" });
                bar.AddChild(next);
            }
            bar.AddChild(new Label
            {
                Name = "GridCollection", Text = T("Colección: ", "Collection: ") + CollectionSummary(preferences.Collection),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            });
        }

        using var tileFill = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        tileFill.Fill(new Color(0.20f, 0.32f, 0.44f));
        var fallback = ImageTexture.CreateFromImage(tileFill);
        var byId = games.ToDictionary(game => game.Id);
        surface.Configure(visible.Select(game => game is null ? null : new GridSurface.Tile(game.Id, game.Title)).ToArray(),
            firstSlot, preferences.Navigation, preferences.TileSize, editing,
            id => byId.TryGetValue(id, out var game) ? Art(game, ResourceKind.Icon) : null, fallback);
        int lastSlot = -1;
        surface.Focused += slot =>
        {
            lastSlot = slot;
            if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                RenderSelection(game);
            else
            {
                title.Text = T("Hueco libre", "Empty cell");
                caption.Text = surface.Holding is null ? "" : T("Confirma para mover aquí el juego", "Confirm to move the game here");
            }
        };
        surface.EdgeReached += side =>
        {
            var buttons = BarButtons();
            switch (side)
            {
                case GridSurface.Side.Up:
                    above?.GrabFocus();
                    break;
                case GridSurface.Side.Down when buttons.Length > 0:
                    buttons[0].GrabFocus();
                    break;
                case GridSurface.Side.Left when paged && page > 0 && !preview:
                    ShowGrid(profile!, page - 1);
                    break;
                case GridSurface.Side.Right when paged && page < lastPage && !preview:
                    ShowGrid(profile!, page + 1);
                    break;
            }
        };
        foreach (var button in bar.GetChildren().OfType<Button>())
            button.GuiInput += input =>
            {
                if (!input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                    return;
                button.AcceptEvent();
                surface.FocusSlot(lastSlot);
            };
        ConnectBar();

        var initial = hasGames ? Math.Max(0, Array.FindIndex(visible, game => game is not null && game.Id == selected)) : -1;
        var initialTile = initial >= 0 ? surface.TileFor(firstSlot + initial) : null;
        if (hasGames)
        {
            var start = selected != 0 && byId.TryGetValue(selected, out var chosen) ? chosen : visible.FirstOrDefault(game => game is not null);
            if (start is not null)
                RenderSelection(start);
            else
                title.Text = T("Hueco libre", "Empty cell");
        }
        else
            title.Text = filtered ? T("Colección vacía", "Empty collection") : T("Biblioteca vacía", "Library is empty");

        if (!preview)
        {
            if (libraryButton is not null)
                libraryButton.Pressed += OpenLibrary;
            var launchStatus = AddLaunchStatus(browser);
            if (detailsButton is not null)
            {
                detailsButton.Disabled = !hasGames;
                detailsButton.Pressed += OpenDetails;
            }
            _viewOptions = opener =>
            {
                var actions = new List<(string Text, Action Run)>();
                if (hasGames)
                    actions.Add((show.Text, TogglePresentation));
                if (presentation.Visible && hasGames)
                {
                    actions.Add((T("Ampliar presentación", "Enlarge presentation"), () => AdjustSplit(1)));
                    actions.Add((T("Ampliar cuadrícula", "Enlarge grid"), () => AdjustSplit(-1)));
                }
                if (paged && page > 0)
                    actions.Add((T("Página anterior", "Previous page"), () => ShowGrid(profile!, page - 1)));
                if (paged && page < lastPage)
                    actions.Add((T("Página siguiente", "Next page"), () => ShowGrid(profile!, page + 1)));
                actions.Add((T("Colección", "Collection"), () => ShowGridCollection(profile!, opener, () => ShowGrid(profile!))));
                actions.Add((T("Vista de cuadrícula", "Grid view"), () => ShowGridView(profile!, opener, () => ShowGrid(profile!, -1, SelectedGame()))));
                if (editing)
                {
                    int? slot = surface.FocusedSlot ?? (lastSlot >= 0 ? lastSlot : null);
                    if (slot is int at && at < arrangement.Count)
                        actions.Add((T("Insertar hueco aquí", "Insert gap here"), () => EditLayout(() => _database.GridLayouts.InsertGap(profile!.Id, arrangement, at), at)));
                    if (slot is int gap && gap < arrangement.Count && arrangement[gap] is null)
                        actions.Add((T("Quitar este hueco", "Remove this gap"), () => EditLayout(() => _database.GridLayouts.RemoveGap(profile!.Id, arrangement, gap), gap)));
                    actions.Add((T("Restablecer diseño", "Reset layout"), () => ConfirmDataChange(T("¿Restablecer el diseño?", "Reset the layout?"),
                        T("Los juegos volverán al orden alfabético y se quitarán los huecos.", "Games return to alphabetical order and gaps are removed."),
                        T("Restablecer", "Reset"), () => EditLayout(() => _database.GridLayouts.Reset(profile!.Id), 0))));
                    actions.Add((T("Terminar edición", "Finish editing"), () =>
                    {
                        _gridEditing = false;
                        ShowGrid(profile!, -1, SelectedGame());
                    }));
                }
                else if (freeLayout && hasGames)
                    actions.Add((T("Editar diseño", "Edit layout"), () =>
                    {
                        _gridEditing = true;
                        ShowGrid(profile!, page, SelectedGame());
                    }));
                actions.Add((T("Cambiar de interfaz", "Switch interface"), () => ShowInterfaceSelector(profile!, opener)));
                actions.Add((T("Biblioteca de juegos", "Game library"), OpenLibrary));
                if (hasGames)
                    actions.Add((T("Ficha del juego", "Game details"), OpenDetails));
                ShowGridOptions(opener, actions);
            };
            surface.Activated += slot =>
            {
                if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                    PlayGame(profile!, game, GetViewport().GuiGetFocusOwner() ?? surface, launchStatus, () => { });
            };
            surface.MoveRequested += (from, to) =>
            {
                long moved = surface.GameAt(from) ?? 0;
                try
                {
                    _database.GridLayouts.Move(profile!.Id, arrangement, from, to);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return;
                }
                ShowGrid(profile!, -1, moved);
            };
        }
        return initialTile;

        long SelectedGame() => (surface.FocusedSlot ?? (lastSlot >= 0 ? lastSlot : null)) is int slot ? surface.GameAt(slot) ?? 0 : 0;

        void EditLayout(Action change, int slot)
        {
            change();
            ShowGrid(profile!, paged ? slot / capacity : 0, 0);
            _gridSurface?.FocusSlot(slot);
        }

        void OpenDetails()
        {
            long id = SelectedGame();
            if (!byId.TryGetValue(id, out var game))
                return;
            ShowMetadata(profile!, game, () => ShowGrid(profile!, -1, game.Id));
        }

        void OpenLibrary()
        {
            long game = SelectedGame();
            ShowLibrary(profile!, returnTo: () => ShowGrid(profile!, -1, game));
        }

        Button[] BarButtons() => bar.GetChildren().OfType<Button>().Where(button => button.Visible && !button.Disabled).ToArray();

        void ConnectBar()
        {
            var buttons = BarButtons();
            for (int index = 0; index < buttons.Length; index++)
            {
                var button = buttons[index];
                button.FocusNeighborLeft = button.GetPathTo(buttons[Math.Max(0, index - 1)]);
                button.FocusNeighborRight = button.GetPathTo(buttons[Math.Min(buttons.Length - 1, index + 1)]);
            }
        }

        void TogglePresentation()
        {
            presentation.Visible = !presentation.Visible;
            show.Text = presentation.Visible ? T("Ocultar presentación", "Hide presentation") : T("Mostrar presentación", "Show presentation");
        }

        void AdjustSplit(int direction)
        {
            split.SplitOffsets = [split.SplitOffsets.FirstOrDefault() + direction * Math.Max(32, (int)split.Size.Y / 8)];
            split.ClampSplitOffset();
        }

        void RenderSelection(GameEntry game)
        {
            title.Text = game.Title;
            caption.Text = samples ? T("Juego de ejemplo", "Sample game") : game.Edition.Length == 0
                ? game.Platform : $"{game.Platform} · {game.Edition}";
            using var background = Art(game, ResourceKind.Background);
            using var logoArt = Art(game, ResourceKind.Logo);
            artwork.Texture = background;
            logo.Texture = logoArt;
            logo.Visible = logoArt is not null;
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Grid, kind)) ? null : LoadPresentationArt(game.Id, kind);
    }

    private void ShowGridView(LauncherProfile profile, Control? opener, Action applied)
    {
        var preferences = _database.Collections.GetGridPreferences(profile.Id);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridView", T("Vista de cuadrícula", "Grid view"), opener);
        body.AddChild(new Label { Text = T("Desplazamiento", "Scrolling") });
        var navigation = new OptionButton { Name = "GridNavigation", AccessibilityName = T("Desplazamiento", "Scrolling") };
        navigation.AddItem(T("Por páginas", "By pages"), (int)GridNavigation.Pages);
        navigation.AddItem(T("Horizontal continuo", "Continuous horizontal"), (int)GridNavigation.Horizontal);
        navigation.AddItem(T("Vertical continuo", "Continuous vertical"), (int)GridNavigation.Vertical);
        navigation.Select(navigation.GetItemIndex((int)preferences.Navigation));
        body.AddChild(navigation);
        body.AddChild(new Label { Text = T("Tamaño de los iconos", "Icon size") });
        var size = new OptionButton { Name = "GridTileSize", AccessibilityName = T("Tamaño de los iconos", "Icon size") };
        foreach (var (value, text) in new[]
        {
            (GridTileSize.Small, T("Pequeño (8 × 4)", "Small (8 × 4)")),
            (GridTileSize.Medium, T("Mediano (6 × 3)", "Medium (6 × 3)")),
            (GridTileSize.Large, T("Grande (4 × 2)", "Large (4 × 2)"))
        })
            size.AddItem(text, (int)value);
        size.Select(size.GetItemIndex((int)preferences.TileSize));
        body.AddChild(size);
        body.AddChild(new Label
        {
            Text = T("Las posiciones del diseño se conservan en todas las vistas. Cada tamaño fija las columnas (y las filas por página).",
                "Layout positions are kept in every view. Each size sets the columns (and rows per page)."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        apply.Pressed += () =>
        {
            _database.Collections.SaveGridPreferences(profile.Id, preferences with
            {
                Navigation = (GridNavigation)navigation.GetSelectedId(), TileSize = (GridTileSize)size.GetSelectedId()
            });
            dialog.Hide();
            applied();
        };
        SetPreferencesFocus(apply, cancel, navigation, size);
        OpenPreferencesDialog(dialog, new Vector2I(500, 360), navigation);
    }

    private void ShowGridOptions(Control? opener, IReadOnlyList<(string Text, Action Run)> actions)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridOptions", T("Opciones de Cuadrícula", "Grid options"), opener);
        var options = new OptionButton();
        foreach (var action in actions)
            options.AddItem(action.Text);
        options.Select(0);
        body.AddChild(options);
        apply.Pressed += () =>
        {
            var action = actions[options.Selected].Run;
            dialog.Hide();
            action();
        };
        SetPreferencesFocus(apply, cancel, options);
        OpenPreferencesDialog(dialog, new Vector2I(460, 240), options);
    }
}
