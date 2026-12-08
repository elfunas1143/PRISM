using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private bool _gridEditing;
    private GridSurface? _gridSurface;

    /// <summary>Opens the Grid. A negative page shows the page that holds <paramref name="selected"/>.</summary>
    /// <remarks>With <paramref name="folder"/> the Grid shows that folder full screen; Back returns to the main Grid.</remarks>
    private void ShowGrid(LauncherProfile active, int page = -1, long selected = 0, long folder = 0, long selectedFolder = 0)
    {
        var browser = BeginInterface(active, "GridBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Grid);
        var choose = new Button { Text = T("Opciones", "Options") };
        choose.Pressed += () => _viewOptions?.Invoke(choose);
        tools.AddChild(choose);
        tools.MoveChild(choose, 1);

        var firstFocus = BuildGrid(browser, active, preview: false, page, selected, above: choose, libraryButton: library, detailsButton: details,
            folder: folder, selectedFolder: selectedFolder);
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
            if (folder != 0)
            {
                ShowGrid(active, -1, 0, selectedFolder: folder);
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
        Control? above = null, Button? libraryButton = null, Button? detailsButton = null, long folder = 0, long selectedFolder = 0)
    {
        var preferences = preview || profile is null
            ? new GridPreferences(GameFilter.All)
            : _database.Collections.GetGridPreferences(profile.Id);
        IReadOnlyList<GridFolder> folders = preview || profile is null ? [] : _database.GridLayouts.Folders(profile.Id);
        var openFolder = folders.FirstOrDefault(item => item.Id == folder);
        IReadOnlyList<GameEntry> matching = preview || profile is null
            ? _library.ListPage().Entries
            : openFolder is not null ? _database.GridLayouts.FolderGames(profile.Id, openFolder)
            : _database.Collections.List(profile.Id, preferences.Collection);
        bool filtered = !preferences.Collection.IsEmpty && openFolder is null;
        bool samples = preview && matching.Count == 0;
        IReadOnlyList<GameEntry> games = samples
            ? [new(-1, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(-2, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(-3, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : matching;
        // The free layout belongs to the whole library; a collection is shown in its own order.
        bool freeLayout = !preview && profile is not null && !filtered && openFolder is null;
        if (!freeLayout)
            _gridEditing = false;
        bool editing = freeLayout && _gridEditing;
        IReadOnlyList<GridItem?> arrangement = freeLayout ? _database.GridLayouts.Arrange(profile!.Id, games) : games.Select(GridItem.Of).ToArray();
        var manualFolders = folders.Where(item => !item.Automatic).ToArray();
        var shape = GridShape.For(preferences.TileSize);
        bool paged = preferences.Navigation == GridNavigation.Pages;
        int capacity = shape.PageCapacity;
        int lastPage = Math.Max(0, (editing ? arrangement.Count : arrangement.Count - 1) / capacity);
        if (page < 0)
        {
            int found = arrangement.ToList().FindIndex(item => selectedFolder != 0 ? item?.Folder?.Id == selectedFolder
                : item?.Game?.Id == selected && selected != 0);
            page = found < 0 ? 0 : found / capacity;
        }
        page = paged ? Math.Clamp(page, 0, lastPage) : 0;
        int firstSlot = paged ? page * capacity : 0;
        var visible = paged ? arrangement.Skip(firstSlot).Take(capacity).ToArray() : arrangement.ToArray();
        bool hasGames = arrangement.Any(item => item is not null);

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
            Text = openFolder is not null ? T("La carpeta no tiene juegos. Atrás vuelve a la cuadrícula.", "The folder has no games. Back returns to the grid.")
                : filtered ? T("Ningún juego coincide con la colección. Cámbiala desde Opciones → Colección.",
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
                previous.Pressed += () => ShowGrid(profile!, page - 1, folder: folder);
                next.Pressed += () => ShowGrid(profile!, page + 1, folder: folder);
                bar.AddChild(previous);
                if (hasGames)
                    bar.AddChild(new Label { Name = "GridPage", Text = $"{page + 1} / {lastPage + 1}" });
                bar.AddChild(next);
            }
            bar.AddChild(new Label
            {
                Name = "GridCollection", Text = openFolder is not null ? T("Carpeta: ", "Folder: ") + openFolder.Name
                    : T("Colección: ", "Collection: ") + CollectionSummary(preferences.Collection),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            });
        }

        using var tileFill = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        tileFill.Fill(new Color(0.20f, 0.32f, 0.44f));
        var fallback = ImageTexture.CreateFromImage(tileFill);
        var byId = games.ToDictionary(game => game.Id);
        var byFolder = folders.ToDictionary(item => item.Id);
        var byWidget = arrangement.Where(item => item?.Widget is not null).Select(item => item!.Widget!).ToDictionary(widget => widget.Id);
        surface.Configure(visible.Select(item => item is null ? null
                : item.Folder is { } cellFolder ? new GridSurface.Tile(cellFolder.Id, cellFolder.Name, Folder: true)
                : item.Widget is { } widget ? new GridSurface.Tile(widget.Id, WidgetText(profile!, widget), Widget: true,
                    Image: widget.Kind == GridWidgetKind.Image)
                : new GridSurface.Tile(item.Game!.Id, item.Game.Title)).ToArray(),
            firstSlot, preferences.Navigation, preferences.TileSize, editing,
            id => byId.TryGetValue(id, out var game) ? Art(game, ResourceKind.Icon) : null, fallback, CreateFolderIcon(),
            id => byWidget.TryGetValue(id, out var widget) ? LoadGridMedia(widget.Media, profile!.Settings.Display.ReduceMotion) : null);
        if (byWidget.Values.Any(widget => widget.Kind == GridWidgetKind.Clock))
        {
            var clock = new Godot.Timer { Name = "GridClock", WaitTime = 15, Autostart = true };
            clock.Timeout += () =>
            {
                foreach (var widget in byWidget.Values.Where(widget => widget.Kind == GridWidgetKind.Clock))
                    surface.SetWidgetText(widget.Id, WidgetText(profile!, widget));
            };
            browser.AddChild(clock);
        }
        int lastSlot = -1;
        surface.Focused += slot =>
        {
            lastSlot = slot;
            if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                RenderSelection(game);
            else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
            {
                title.Text = cellFolder.Name;
                caption.Text = FolderCaption(profile!, cellFolder);
                artwork.Texture = null;
                logo.Visible = false;
            }
            else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
            {
                title.Text = WidgetName(widget.Kind);
                caption.Text = WidgetCaption(widget);
                artwork.Texture = null;
                logo.Visible = false;
            }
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
                    ShowGrid(profile!, page - 1, folder: folder);
                    break;
                case GridSurface.Side.Right when paged && page < lastPage && !preview:
                    ShowGrid(profile!, page + 1, folder: folder);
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

        var initial = hasGames ? Math.Max(0, Array.FindIndex(visible, item => item is not null
            && (selectedFolder != 0 ? item.Folder?.Id == selectedFolder : item.Game?.Id == selected))) : -1;
        var initialTile = initial >= 0 ? surface.TileFor(firstSlot + initial) : null;
        if (hasGames)
        {
            var start = selected != 0 && byId.TryGetValue(selected, out var chosen) ? chosen
                : visible.FirstOrDefault(item => item?.Game is not null)?.Game;
            if (start is not null)
                RenderSelection(start);
            else
                title.Text = T("Hueco libre", "Empty cell");
        }
        else
            title.Text = openFolder is not null ? openFolder.Name : filtered ? T("Colección vacía", "Empty collection") : T("Biblioteca vacía", "Library is empty");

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
            _inspect = Inspect;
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
                    actions.Add((T("Página anterior", "Previous page"), () => ShowGrid(profile!, page - 1, folder: folder)));
                if (paged && page < lastPage)
                    actions.Add((T("Página siguiente", "Next page"), () => ShowGrid(profile!, page + 1, folder: folder)));
                int? focusedSlot = surface.FocusedSlot ?? (lastSlot >= 0 ? lastSlot : null);
                var focusedFolder = focusedSlot is int folderSlot && surface.FolderAt(folderSlot) is { } folderId ? byFolder.GetValueOrDefault(folderId) : null;
                var focusedGame = focusedSlot is int gameSlot && surface.GameAt(gameSlot) is { } gameId ? byId.GetValueOrDefault(gameId) : null;
                var focusedWidget = focusedSlot is int widgetSlot && surface.WidgetAt(widgetSlot) is { } widgetId ? byWidget.GetValueOrDefault(widgetId) : null;
                if (focusedWidget is not null)
                    actions.Add((T("Quitar widget", "Remove widget"), () =>
                    {
                        _database.GridLayouts.DeleteWidget(profile!.Id, focusedWidget.Id);
                        ShowGrid(profile!, page);
                    }));
                if (focusedFolder is not null)
                {
                    actions.Insert(0, (T("Abrir carpeta", "Open folder"), () => OpenGridFolder(profile!, focusedFolder, opener)));
                    actions.Add((T("Editar carpeta", "Edit folder"), () => ShowGridFolderEditor(profile!, focusedFolder, opener, null, null,
                        _ => ShowGrid(profile!, -1, 0, selectedFolder: focusedFolder.Id))));
                    actions.Add((T("Eliminar carpeta", "Delete folder"), () => ConfirmDataChange(T("¿Eliminar la carpeta?", "Delete the folder?"),
                        focusedFolder.Automatic ? T("Los juegos no se modifican.", "Games are not changed.")
                            : T("Sus juegos volverán a la cuadrícula.", "Its games return to the grid."),
                        T("Eliminar", "Delete"), () =>
                        {
                            _database.GridLayouts.DeleteFolder(profile!.Id, focusedFolder.Id);
                            ShowGrid(profile!, page);
                        })));
                }
                if (openFolder is { Automatic: false } && focusedGame is not null)
                    actions.Add((T("Sacar de la carpeta", "Take out of the folder"), () =>
                    {
                        _database.GridLayouts.RemoveFromFolder(openFolder.Id, focusedGame.Id);
                        ShowGrid(profile!, page, 0, folder: openFolder.Id);
                    }));
                if (openFolder is not null)
                    actions.Add((T("Volver a la cuadrícula", "Back to the grid"), () => ShowGrid(profile!, -1, 0, selectedFolder: openFolder.Id)));
                if (freeLayout)
                {
                    if (focusedGame is not null && manualFolders.Length > 0)
                        actions.Add((T("Mover a carpeta", "Move to folder"), () => ShowMoveToFolder(profile!, focusedGame, manualFolders, opener,
                            () => ShowGrid(profile!, page))));
                    actions.Add((T("Añadir widget", "Add widget"), () => ShowAddWidget(profile!, opener, arrangement, editing ? focusedSlot : null,
                        id => ShowGrid(profile!, page))));
                    actions.Add((T("Nueva carpeta", "New folder"), () => ShowGridFolderEditor(profile!, null, opener, arrangement,
                        editing ? focusedSlot : null, id => ShowGrid(profile!, -1, 0, selectedFolder: id))));
                }
                if (openFolder is null)
                    actions.Add((T("Colección", "Collection"), () => ShowGridCollection(profile!, opener, () => ShowGrid(profile!))));
                actions.Add((T("Vista de cuadrícula", "Grid view"), () => ShowGridView(profile!, opener, () => Reopen(SelectedGame()))));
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
                if (byId.ContainsKey(SelectedGame()))
                    actions.Add((T("Inspeccionar en 3D", "Inspect in 3D"), Inspect));
                if (byId.TryGetValue(SelectedGame(), out var watched))
                    actions.Add((T("Vídeos…", "Videos…"), () => ShowVideoPicker(profile!, watched, opener ?? surface, video =>
                        PlayVideo(profile!, video, _database.GetVideoPreferences(profile!.Id).GridFullScreen ? VideoSurface.FullScreen : VideoSurface.Window,
                            opener ?? surface, rememberGrid: true),
                        () => ShowGameVideos(profile!, watched, () => ShowGrid(profile!, -1, watched.Id)))));
                ShowGridOptions(opener, actions);
            };
            surface.Activated += slot =>
            {
                if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
                    PlayGame(profile!, game, GetViewport().GuiGetFocusOwner() ?? surface, launchStatus, () => { });
                else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
                    OpenGridFolder(profile!, cellFolder, GetViewport().GuiGetFocusOwner() ?? surface);
                else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
                {
                    if (widget.Kind == GridWidgetKind.PlayTime)
                        ShowStatistics(profile!);
                    else if (widget.Kind == GridWidgetKind.LastGame && _database.Sessions.History(profile!.Id, limit: 1).FirstOrDefault() is { } last
                        && _database.Library.ListAll(profile.Id).FirstOrDefault(game => game.Id == last.GameId) is { } lastGame)
                        PlayGame(profile, lastGame, GetViewport().GuiGetFocusOwner() ?? surface, launchStatus, () => { });
                }
            };
            surface.MoveRequested += (from, to) =>
            {
                long moved = surface.GameAt(from) ?? 0;
                long movedFolder = surface.FolderAt(from) ?? 0;
                try
                {
                    // A game dropped on a manual folder goes inside it.
                    if (moved != 0 && surface.FolderAt(to) is { } target && byFolder.TryGetValue(target, out var into) && !into.Automatic)
                    {
                        _database.GridLayouts.AddToFolder(profile!.Id, into.Id, moved);
                        ShowGrid(profile!, -1, 0, selectedFolder: into.Id);
                        return;
                    }
                    _database.GridLayouts.Move(profile!.Id, arrangement, from, to);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return;
                }
                ShowGrid(profile!, -1, moved, selectedFolder: movedFolder);
            };
        }
        return initialTile;

        long SelectedGame() => (surface.FocusedSlot ?? (lastSlot >= 0 ? lastSlot : null)) is int slot ? surface.GameAt(slot) ?? 0 : 0;

        void Reopen(long game) => ShowGrid(profile!, -1, game, folder: openFolder?.Id ?? 0);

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
            ShowMetadata(profile!, game, () => Reopen(game.Id));
        }

        void Inspect()
        {
            if (byId.TryGetValue(SelectedGame(), out var game))
                ShowInspection(profile!, game, _gridSurface?.TileFor(_gridSurface.FocusedSlot ?? 0) ?? (Control)surface);
        }

        void OpenLibrary()
        {
            long game = SelectedGame();
            ShowLibrary(profile!, returnTo: () => Reopen(game));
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
