using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>The filters and view of the library screen, kept while its own screens open and close.</summary>
    private sealed record LibraryState(string Search, int Page, Action? ReturnTo, GameSource? Source, int Personal, string? Platform,
        long Collection, LibraryInstallFilter Install);

    /// <summary>R13: the library shows a list (default) or a grid of covers; the choice lasts the session.</summary>
    private bool _libraryGrid;
    private const int LibraryPageSize = 48;

    /// <param name="focusSearch">The library opens on its search field.</param>
    private void ShowLibrary(LauncherProfile active, string search = "", int page = 0, Action? returnTo = null, GameSource? source = null,
        int personalFilter = 0, bool focusSearch = false) =>
        ShowLibraryScreen(active, new LibraryState(search, page, returnTo, source, personalFilter, null, 0, LibraryInstallFilter.All),
            focusSearch ? "LibrarySearch" : null);

    /// <summary>
    /// The library (R13-03): a full screen in the universal style with the search and the filters on top (origin,
    /// platform, collection, favourites and status, installation), the games as a list or as a grid of covers, and the
    /// library's own actions below. Confirming a game opens its details (R13-05); every import, detection, edition and
    /// launch of before stays where it was.
    /// </summary>
    private void ShowLibraryScreen(LauncherProfile active, LibraryState state, string? focus = null, long focusGame = 0)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "LibraryScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        Action close = state.ReturnTo ?? (() => ReturnToLauncher(active));
        void Reopen(LibraryState next, string? focusName = null, long game = 0) => ShowLibraryScreen(active, next, focusName, game);
        _back = close;

        var all = _library.ListAll(active.Id);
        var collections = _database.UserCollections.List(active.Id);
        IReadOnlySet<long>? members = null;
        if (state.Collection != 0 && collections.FirstOrDefault(item => item.Id == state.Collection) is { } chosen)
            members = _database.UserCollections.Games(active.Id, chosen, all).Select(game => game.Id).ToHashSet();
        var query = new LibraryQuery
        {
            Text = state.Search, Source = state.Source, Platform = state.Platform, Collection = members, Install = state.Install,
            FavoritesOnly = state.Personal == 1, Status = state.Personal >= 2 ? (GameStatus)(state.Personal - 2) : null
        };
        var games = LibraryBrowsing.Apply(all, query);
        int pages = Math.Max(1, (games.Count + LibraryPageSize - 1) / LibraryPageSize);
        int page = Math.Clamp(state.Page, 0, pages - 1);
        state = state with { Page = page };
        var shown = games.Skip(page * LibraryPageSize).Take(LibraryPageSize).ToList();

        var margin = new MarginContainer { Name = "LibraryMargin", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 34), ("bottom", 60) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        browser.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(12));
        margin.AddChild(column);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", Px(14));
        column.AddChild(top);
        var heading = new Label { Name = "LibraryHeading", Text = T("Biblioteca de juegos", "Game library"), ThemeTypeVariation = "UniversalHeader" };
        heading.AddThemeFontSizeOverride("font_size", Px(32));
        top.AddChild(heading);
        top.AddChild(new Label
        {
            Name = "LibraryCount", ThemeTypeVariation = "UniversalCaption", SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center,
            Text = query.IsEmpty ? T($"{all.Count} juegos", $"{all.Count} games") : T($"{games.Count} de {all.Count} juegos", $"{games.Count} of {all.Count} games")
        });
        var view = new Button
        {
            Name = "LibraryView", Text = _libraryGrid ? T("Ver como lista", "Show as list") : T("Ver como cuadrícula", "Show as grid"),
            Icon = UniversalIcons.Get(_libraryGrid ? "queue" : "grid", Px(22))
        };
        view.Pressed += () =>
        {
            _libraryGrid = !_libraryGrid;
            Reopen(state, "LibraryView");
        };
        top.AddChild(view);

        // ---- Search and filters ----
        var filters = new HFlowContainer { Name = "LibraryFilters" };
        filters.AddThemeConstantOverride("h_separation", Px(10));
        filters.AddThemeConstantOverride("v_separation", Px(8));
        column.AddChild(filters);
        var field = new LineEdit
        {
            Name = "LibrarySearch", Text = state.Search, MaxLength = 160, PlaceholderText = T("Buscar por título", "Search by title"),
            CustomMinimumSize = new Vector2(Px(320), Px(42)), ClearButtonEnabled = true
        };
        filters.AddChild(field);
        TextEntry.SetSuggestions(field, () => all.Select(game => game.Title));
        TextEntry.OpenOnFocus(field);
        var keyboard = TextEntry.KeyboardButton(field, () => Spanish);
        keyboard.Name = "LibraryKeyboard";
        filters.AddChild(keyboard);
        var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.35 };
        field.AddChild(debounce);
        field.TextChanged += _ => debounce.Start();
        debounce.Timeout += () => Reopen(state with { Search = field.Text, Page = 0 }, "LibrarySearch");
        field.TextSubmitted += text => Reopen(state with { Search = text, Page = 0 }, "LibrarySearch");

        OptionButton Picker(string name, string caption)
        {
            var picker = new OptionButton { Name = name, TooltipText = caption, AccessibilityName = caption, CustomMinimumSize = new Vector2(Px(190), Px(42)) };
            filters.AddChild(picker);
            return picker;
        }
        var sourcePicker = Picker("LibrarySource", T("Origen", "Source"));
        sourcePicker.AddItem(T("Todos los orígenes", "All sources"), 0);
        sourcePicker.AddItem(T("Ejecutables y accesos directos", "Executables and shortcuts"), (int)GameSource.Windows);
        sourcePicker.AddItem("ROM / ISO", (int)GameSource.Rom);
        sourcePicker.AddItem(T("Enlaces cloud", "Cloud links"), (int)GameSource.Cloud);
        sourcePicker.AddItem("Steam", (int)GameSource.Steam);
        sourcePicker.AddItem("Epic Games", (int)GameSource.Epic);
        sourcePicker.Select(state.Source is null ? 0 : sourcePicker.GetItemIndex((int)state.Source.Value));
        sourcePicker.ItemSelected += _ =>
        {
            int id = sourcePicker.GetSelectedId();
            Reopen(state with { Source = id == 0 ? null : (GameSource)id, Page = 0 }, "LibrarySource");
        };

        var platforms = LibraryBrowsing.Platforms(all);
        var platformPicker = Picker("LibraryPlatform", T("Plataforma", "Platform"));
        platformPicker.AddItem(T("Todas las plataformas", "All platforms"));
        foreach (string platform in platforms)
            platformPicker.AddItem(platform);
        platformPicker.Select(state.Platform is null ? 0 : Math.Max(0, platforms.ToList().FindIndex(item => string.Equals(item, state.Platform, StringComparison.OrdinalIgnoreCase)) + 1));
        platformPicker.ItemSelected += index => Reopen(state with { Platform = index == 0 ? null : platforms[(int)index - 1], Page = 0 }, "LibraryPlatform");

        var collectionPicker = Picker("LibraryCollection", T("Colección", "Collection"));
        collectionPicker.AddItem(T("Todas las colecciones", "All collections"), 0);
        foreach (var collection in collections)
            collectionPicker.AddItem(collection.Name, (int)collection.Id);
        collectionPicker.Select(state.Collection == 0 ? 0 : Math.Max(0, collectionPicker.GetItemIndex((int)state.Collection)));
        collectionPicker.Disabled = collections.Count == 0;
        collectionPicker.ItemSelected += _ => Reopen(state with { Collection = collectionPicker.GetSelectedId(), Page = 0 }, "LibraryCollection");

        var personal = Picker("LibraryPersonalFilter", T("Favoritos y estado", "Favourites and status"));
        personal.AddItem(T("Todos los juegos", "All games"));
        personal.AddItem(T("Favoritos", "Favorites"));
        foreach (GameStatus status in Enum.GetValues<GameStatus>())
            personal.AddItem(GameStatusLabel(status));
        personal.Select(state.Personal);
        personal.ItemSelected += index => Reopen(state with { Personal = (int)index, Page = 0 }, "LibraryPersonalFilter");

        var install = Picker("LibraryInstall", T("Instalación", "Installation"));
        install.AddItem(T("Instalados y sin instalar", "Installed and not installed"));
        install.AddItem(T("Instalados", "Installed"));
        install.AddItem(T("Sin instalar", "Not installed"));
        install.Select((int)state.Install);
        install.ItemSelected += index => Reopen(state with { Install = (LibraryInstallFilter)(int)index, Page = 0 }, "LibraryInstall");

        // ---- Games ----
        var scroll = new ScrollContainer
        {
            Name = "LibraryScroll", SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        column.AddChild(scroll);
        Container items = _libraryGrid ? new HFlowContainer { Name = "LibraryGames", SizeFlagsHorizontal = SizeFlags.ExpandFill }
            : new VBoxContainer { Name = "LibraryGames", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        items.AddThemeConstantOverride(_libraryGrid ? "h_separation" : "separation", Px(_libraryGrid ? 12 : 4));
        if (_libraryGrid)
            items.AddThemeConstantOverride("v_separation", Px(12));
        scroll.AddChild(items);
        GridServices();
        Button? first = null, wanted = null;
        foreach (var game in shown)
        {
            string availability = LibraryAvailability(game);
            string favorite = game.Personal.Favorite ? " · ★" : "";
            string status = game.Personal.Status == GameStatus.Pending ? "" : " · " + GameStatusLabel(game.Personal.Status);
            string edition = game.Edition.Length == 0 ? "" : " · " + game.Edition;
            Button item;
            TextureRect picture;
            if (_libraryGrid)
            {
                var flow = (HFlowContainer)items;
                item = SearchTile(flow, $"LibraryGame{game.Id}", game.Title + favorite, game.Platform + status, value => Px(value), wide: false);
                picture = TilePicture(item);
            }
            else
            {
                item = new Button
                {
                    Name = $"LibraryGame{game.Id}", CustomMinimumSize = new Vector2(0, Px(64)), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AccessibilityName = $"{game.Title}. {game.Platform}{edition}. {availability}{status}{favorite}", TooltipText = game.Title
                };
                var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                line.OffsetLeft = Px(8);
                line.OffsetRight = -Px(14);
                line.AddThemeConstantOverride("separation", Px(14));
                item.AddChild(line);
                picture = new TextureRect
                {
                    Name = "Picture", CustomMinimumSize = new Vector2(Px(44), Px(56)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter
                };
                line.AddChild(picture);
                var title = new Label
                {
                    Name = "Title", Text = game.Title + favorite, SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center,
                    ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore
                };
                title.AddThemeFontSizeOverride("font_size", Px(18));
                line.AddChild(title);
                line.AddChild(new Label
                {
                    Name = "Caption", Text = $"{game.Platform}{edition} · {availability}{status}", ThemeTypeVariation = "UniversalCaption",
                    VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
                });
                items.AddChild(item);
            }
            var target = game;
            var shownPicture = picture;
            RequestGameArt(active, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], _libraryGrid ? 320 : 128, (texture, _) =>
            {
                if (IsInstanceValid(shownPicture))
                    shownPicture.Texture = texture ?? UniversalIcons.Get("controller", Px(48));
            });
            item.Pressed += () => ShowMetadata(active, target, () => ShowLibraryScreen(active, state, null, target.Id));
            first ??= item;
            if (game.Id == focusGame)
                wanted = item;
        }
        if (shown.Count == 0)
            items.AddChild(new Label
            {
                Name = "LibraryEmpty", ThemeTypeVariation = "UniversalCaption",
                Text = all.Count == 0 ? T("Todavía no hay juegos. Usa «Añadir juego».", "There are no games yet. Use Add game.") : T("Sin juegos en esta vista.", "No games in this view.")
            });

        // ---- Pages and actions ----
        var actions = new HFlowContainer { Name = "LibraryActions" };
        actions.AddThemeConstantOverride("h_separation", Px(10));
        column.AddChild(actions);
        Button Action(string name, string icon, string text, Action run)
        {
            var button = new Button { Name = name, Text = text, Icon = UniversalIcons.Get(icon, Px(22)) };
            button.Pressed += run;
            actions.AddChild(button);
            return button;
        }
        if (pages > 1)
        {
            var previous = Action("LibraryPrevious", "previous", T("Anterior", "Previous"), () => Reopen(state with { Page = page - 1 }, "LibraryPrevious"));
            previous.Disabled = page == 0;
            actions.AddChild(new Label { Name = "LibraryPage", Text = $"{page + 1} / {pages}", VerticalAlignment = VerticalAlignment.Center });
            var next = Action("LibraryNext", "next", T("Siguiente", "Next"), () => Reopen(state with { Page = page + 1 }, "LibraryNext"));
            next.Disabled = page >= pages - 1;
        }
        Action reopenHere = () => ShowLibraryScreen(active, state);
        var import = Action("LibraryAdd", "import", T("Añadir juego", "Add game"), () => ShowImportMenu(reopenHere));
        Action("LibraryBatchReview", "document", T("Revisar metadatos en lote", "Review metadata in batch"), () => ShowMetadataBatch(reopenHere));
        Action("LibraryBatchEdit", "text", T("Editar metadatos en lote", "Edit metadata in batch"), () => ShowBulkMetadataEdit(reopenHere));
        Action("LibraryBack", "back", T("Volver", "Back"), close);

        Control? named = focus is null ? null : browser.FindChild(focus, true, false) as Control;
        if (named is LineEdit typing)
        {
            // Rebuilding after a search keeps typing where it was; it does not open the keyboard again.
            typing.CaretColumn = typing.Text.Length;
            if (focus != null && state.Search.Length > 0)
                TextEntry.SkipNextFocus(typing);
        }
        (wanted ?? named ?? (Control?)first ?? import).GrabFocus();
        if (wanted is not null)
            Callable.From(() => { if (IsInstanceValid(wanted)) scroll.EnsureControlVisible(wanted); }).CallDeferred();
    }

    private string LibraryAvailability(GameEntry game) => game.Availability switch
    {
        GameAvailability.LocalFile => T("Archivo local", "Local file"),
        GameAvailability.MissingFile => T("Archivo ausente", "Missing file"),
        GameAvailability.Installed => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Instalado", " · Installed"),
        GameAvailability.NotInstalled => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Sin instalar", " · Not installed"),
        _ => T("Enlace guardado", "Saved link")
    };

    private void ShowImportMenu(Action returnToLibrary)
    {
        var page = BeginUniversalPage("ImportMenu", "import", T("Importación manual", "Manual import"),
            T("Elige de dónde viene el juego", "Choose where the game comes from"));
        _back = returnToLibrary;
        // Tiles with a big icon, three to a row; the card on the right says what the focused one does.
        var grid = new GridContainer { Name = "ImportChoices", Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", page.Px(14));
        grid.AddThemeConstantOverride("v_separation", page.Px(14));
        page.Main.AddChild(grid);
        var picture = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, CustomMinimumSize = new Vector2(0, page.Px(72)) };
        page.Side.AddChild(picture);
        var name = PageSection(page, page.Side, "");
        var about = PageNote(page.Side, "ImportChoiceAbout");
        var tiles = new List<Control>();
        Button Tile(string icon, string title, string description, Action open)
        {
            var tile = new Button
            {
                Text = title, Icon = UniversalIcons.Get(icon, page.Px(40)), IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top, CustomMinimumSize = new Vector2(page.Px(230), page.Px(132)),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, TooltipText = description
            };
            tile.AddThemeFontSizeOverride("font_size", page.Px(18));
            tile.Pressed += open;
            tile.FocusEntered += () =>
            {
                picture.Texture = UniversalIcons.Get(icon, page.Px(64));
                name.Text = title;
                about.Text = description;
            };
            grid.AddChild(tile);
            tiles.Add(tile);
            return tile;
        }
        var first = Tile("windows", T("Ejecutable o acceso directo", "Executable or shortcut"),
            T("Un juego de Windows: su .exe, un acceso directo .lnk o un .url.", "A Windows game: its .exe, a .lnk shortcut or a .url."),
            () => ShowImport(GameSource.Windows, returnToLibrary));
        Tile("disc", T("ROM o imagen de disco", "ROM or disk image"),
            T("Un juego de consola: elige la consola y su archivo; se abrirá con su emulador.", "A console game: choose the console and its file; it opens with its emulator."),
            () => ShowImport(GameSource.Rom, returnToLibrary));
        Tile("folder", T("Carpeta de ROM", "ROM folder"),
            T("Todas las ROM de una carpeta a la vez, para una consola.", "Every ROM in a folder at once, for one console."),
            () => ShowImport(GameSource.Rom, returnToLibrary, folder: true));
        Tile("cloud", T("Enlace cloud", "Cloud link"),
            T("Un juego en la nube o en el navegador, guardado como enlace.", "A cloud or browser game, saved as a link."),
            () => ShowImport(GameSource.Cloud, returnToLibrary));
        Tile("controller", T("Steam instalado", "Installed Steam games"),
            T("Los juegos instalados de Steam: elige cuáles añadir.", "The installed Steam games: choose which to add."),
            () => ShowStoreImport(GameSource.Steam, returnToLibrary));
        Tile("apps", T("Epic Games instalado", "Installed Epic Games"),
            T("Los juegos instalados de Epic Games: elige cuáles añadir.", "The installed Epic Games: choose which to add."),
            () => ShowStoreImport(GameSource.Epic, returnToLibrary));
        var back = PageButton(page, page.Actions, "ImportBack", "back", T("Volver", "Back"), returnToLibrary);
        SetFocusRows(first, tiles.Take(3), tiles.Skip(3), [back]);
        first.GrabFocus();
    }

    private void ShowImport(GameSource source, Action returnToLibrary, bool folder = false)
    {
        // A page in the style of the import menu: the form on the left, what will be imported on the right.
        var (icon, heading, caption) = folder ? ("folder", T("Importar carpeta de ROM", "Import ROM folder"),
                T("Busca todos los juegos de una consola dentro de una carpeta.", "Finds every game of a console inside a folder."))
            : source switch
            {
                GameSource.Windows => ("windows", T("Importar juego de Windows", "Import Windows game"),
                    T("Un .exe, un acceso directo .lnk o un .url.", "An .exe, a .lnk shortcut or a .url.")),
                GameSource.Rom => ("disc", T("Importar ROM o disco", "Import ROM or disc"),
                    T("Un archivo de ROM o una imagen de disco de una consola.", "A console's ROM file or disc image.")),
                _ => ("cloud", T("Importar enlace cloud", "Import cloud link"),
                    T("Un juego en la nube que se abre con su enlace.", "A cloud game opened by its link."))
            };
        var page = BeginUniversalPage("ImportForm", icon, heading, caption);
        Action toMenu = () => ShowImportMenu(returnToLibrary);
        _back = toMenu;
        var form = page.Main;

        PageSection(page, form, source == GameSource.Cloud ? T("Enlace", "Link") : folder ? T("Carpeta", "Folder") : T("Archivo", "File"));
        var locationRow = new HBoxContainer();
        locationRow.AddThemeConstantOverride("separation", page.Px(10));
        form.AddChild(locationRow);
        var locationBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        locationRow.AddChild(locationBox);
        var location = PageField(page, locationBox, "ImportLocation", source == GameSource.Cloud ? "https://" :
            T(folder ? "Ruta de carpeta" : "Ruta del archivo", folder ? "Folder path" : "File path"), icon: null);
        // ROMs: the consoles with a 3D case are offered by name and each one knows its files; «Other platform» keeps
        // the free name (and, for a folder, the extensions) for any other system.
        OptionButton? platformChoice = null;
        Button? browse = null;
        if (source != GameSource.Cloud)
            browse = PageButton(page, locationRow, "ImportBrowse", "folder", T("Explorar…", "Browse…"), () =>
            {
                string? filter = folder || SelectedRomPlatform() is not { } known ? null
                    : string.Join(",", known.BrowserExtensions.Select(extension => "*" + extension));
                SelectPath(location, source, folder, filter, filter is null ? null : SelectedRomPlatform()!.Name);
            });
        if (source != GameSource.Windows)
            PageSection(page, form, T("Plataforma", "Platform"));
        if (source == GameSource.Rom)
        {
            platformChoice = new OptionButton { Name = "ImportPlatform", AccessibilityName = T("Plataforma", "Platform"), CustomMinimumSize = new Vector2(0, page.Px(42)) };
            for (int index = 0; index < RomPlatforms.All.Count; index++)
                platformChoice.AddItem(RomPlatforms.All[index].Name, index);
            platformChoice.AddItem(T("Otra plataforma…", "Other platform…"), RomPlatforms.All.Count);
            form.AddChild(platformChoice);
        }
        var platform = source == GameSource.Windows ? null
            : PageFormField(page, form, "ImportPlatformName", source == GameSource.Rom ? T("Nombre de la plataforma", "Platform name") : T("Plataforma", "Platform"), maxLength: 160);
        var searched = PageNote(form, "ImportSearchedFiles");
        searched.Visible = source == GameSource.Rom;
        LineEdit? title = null, edition = null;
        if (!folder)
        {
            PageSection(page, form, T("Datos (opcionales)", "Details (optional)"));
            var pair = new HBoxContainer();
            pair.AddThemeConstantOverride("separation", page.Px(16));
            form.AddChild(pair);
            var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            pair.AddChild(left);
            pair.AddChild(right);
            title = PageFormField(page, left, "ImportTitle", T("Título", "Title"), T("Título (opcional)", "Title (optional)"), maxLength: 160);
            edition = PageFormField(page, right, "ImportEdition", T("Edición", "Edition"), T("Edición (opcional)", "Edition (optional)"), maxLength: 160);
        }
        LineEdit? extensions = null;
        CheckBox? recursive = null;
        if (folder)
        {
            extensions = PageFormField(page, form, "ImportExtensions", T("Extensiones separadas por comas", "Comma-separated extensions"), text: "nes,sfc,gba,iso,chd");
            recursive = new CheckBox { Name = "ImportRecursive", Text = T("Incluir subcarpetas", "Include subfolders") };
            form.AddChild(recursive);
        }

        // The card: the kind of import, then what happened.
        page.Side.AddChild(new TextureRect { Texture = UniversalIcons.Get(icon, page.Px(72)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(0, page.Px(120)) });
        var cardTitle = PageSection(page, page.Side, heading);
        cardTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        PageNote(page.Side, "ImportHint", source switch
        {
            GameSource.Windows => T("Elige el ejecutable o el acceso directo con Explorar o escribe su ruta. El título se toma del archivo si lo dejas vacío.",
                "Choose the executable or the shortcut with Browse or type its path. The title comes from the file if left empty."),
            GameSource.Rom when folder => T("Elige la consola: se buscarán sus archivos en la carpeta. Para otra consola, escribe su nombre y sus extensiones.",
                "Choose the console: its files are looked for in the folder. For another console, type its name and extensions."),
            GameSource.Rom => T("Elige la consola y su archivo. El título se toma del archivo si lo dejas vacío.",
                "Choose the console and its file. The title comes from the file if left empty."),
            _ => T("Pega el enlace del juego y escribe su plataforma.", "Paste the game's link and type its platform.")
        });
        var status = PageNote(page.Side, "ImportStatus");

        var submit = PageButton(page, page.Actions, "ImportSubmit", "import", T("Importar", "Import"), () => { }, primary: true);
        var back = PageButton(page, page.Actions, "ImportFormBack", "back", T("Volver", "Back"), () => _back?.Invoke());

        if (platformChoice is not null)
        {
            platformChoice.ItemSelected += _ => ShowPlatformFields();
            ShowPlatformFields();
        }
        // Up and down go row by row; the location row and the title/edition pair are one row each.
        var rows = new List<IEnumerable<Control>> { browse is null ? [location, location.GetParent().GetChild<Control>(1)]
            : [location, location.GetParent().GetChild<Control>(1), browse] };
        if (platformChoice is not null)
            rows.Add([platformChoice]);
        if (platform is not null)
            rows.Add([platform, platform.GetParent().GetChild<Control>(1)]);
        if (title is not null && edition is not null)
            rows.Add([title, title.GetParent().GetChild<Control>(1), edition, edition.GetParent().GetChild<Control>(1)]);
        if (extensions is not null)
            rows.Add([extensions, extensions.GetParent().GetChild<Control>(1)]);
        if (recursive is not null)
            rows.Add([recursive]);
        rows.Add([submit, back]);
        SetFocusRows(location, [.. rows]);

        RomPlatform? SelectedRomPlatform()
        {
            int selected = platformChoice?.GetSelectedId() ?? -1;
            return selected >= 0 && selected < RomPlatforms.All.Count ? RomPlatforms.All[selected] : null;
        }

        void ShowPlatformFields()
        {
            var known = SelectedRomPlatform();
            SetFieldVisible(platform!, known is null);
            if (extensions is not null)
                SetFieldVisible(extensions, known is null);
            searched.Visible = known is not null;
            if (known is not null)
                searched.Text = folder
                    ? T($"Se buscarán: {known.Describe()}", $"Files searched: {known.Describe()}")
                    : T($"Archivos de juego: {known.Describe()}", $"Game files: {known.Describe()}");
            // PS3 and PS4 games are folders: their EBOOT.BIN is always below the folder chosen.
            if (known is { FileNames.Count: > 0 } && recursive is not null)
                recursive.ButtonPressed = true;
        }

        submit.Pressed += async () =>
        {
            string value = location.Text;
            var known = SelectedRomPlatform();
            string platformValue = known?.Name ?? platform?.Text ?? "Windows";
            string extensionValue = extensions?.Text ?? "";
            bool recurse = recursive?.ButtonPressed == true;
            string? titleValue = string.IsNullOrWhiteSpace(title?.Text) && known is not null ? known.TitleFor(value.Trim().Trim('"')) : title?.Text;
            var entry = new GameImport(source, value, platformValue, edition?.Text ?? "", titleValue);
            submit.Disabled = back.Disabled = true;
            _back = null;
            status.Text = T("Importando…", "Importing…");
            try
            {
                ImportResult result = await Task.Run(() => !folder ? _library.Import(entry)
                    : known is not null ? _library.ScanRomFolder(value, known, recurse)
                    : _library.ScanRomFolder(value, platformValue, extensionValue, recurse));
                if (!IsInstanceValid(status))
                    return;
                status.Text = result.Added == 0 && result.AlreadyPresent == 0
                    ? T("No se encontraron archivos con esas extensiones.", "No files matched those extensions.")
                    : T($"Añadidos: {result.Added}. Ya en biblioteca: {result.AlreadyPresent}.",
                        $"Added: {result.Added}. Already in library: {result.AlreadyPresent}.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Library import failed ({error.GetType().Name}).");
                if (!IsInstanceValid(status))
                    return;
                status.Text = error switch
                {
                    FileNotFoundException or DirectoryNotFoundException => T("No se encontró el archivo o la carpeta.", "The file or folder was not found."),
                    ArgumentException => T("Revisa la ruta o enlace y los datos requeridos.", "Check the path or link and required fields."),
                    _ => T("No se pudo completar la importación.", "Could not complete the import.")
                };
            }
            finally
            {
                if (IsInstanceValid(back))
                {
                    submit.Disabled = back.Disabled = false;
                    _back = toMenu;
                    back.GrabFocus();
                }
            }
        };

        location.GrabFocus();
    }

    private void ShowTitleEditor(GameEntry entry, Action returnToLibrary)
    {
        ClearScreen();
        _back = returnToLibrary;
        AddHeading(T("Editar título", "Edit title"));
        var title = AddTextField(T("Título", "Title"), entry.Title, 160);
        var status = new Label();
        _content.AddChild(status);
        AddButton(T("Guardar", "Save"), () =>
        {
            try
            {
                _library.UpdateTitle(entry.Id, title.Text);
                returnToLibrary();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Title update failed ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Escribe un título válido.", "Could not save. Enter a valid title.");
            }
        });
        AddButton(T("Volver", "Back"), returnToLibrary);
        title.GrabFocus();
    }

    private void AddHeading(string text)
    {
        var heading = new Label { Text = text };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        _content.AddChild(heading);
    }

    private LineEdit AddTextField(string caption, string value = "", int maxLength = 0, VBoxContainer? parent = null)
    {
        parent ??= _content;
        parent.AddChild(new Label { Text = caption });
        var row = new HBoxContainer();
        var field = new LineEdit
        {
            Text = value, MaxLength = maxLength, PlaceholderText = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddChild(field);
        row.AddChild(TextEntry.KeyboardButton(field, () => _language == LauncherLanguage.Spanish));
        parent.AddChild(row);
        return field;
    }

    /// <summary>Shows or hides a field made by <see cref="AddTextField"/> together with its caption.</summary>
    private static void SetFieldVisible(LineEdit field, bool visible)
    {
        if (field.GetParent() is not Control row)
            return;
        row.Visible = visible;
        if (row.GetIndex() > 0 && row.GetParent()?.GetChild(row.GetIndex() - 1) is Label caption)
            caption.Visible = visible;
    }

    /// <summary>R18: the launcher's own file browser, in place of Godot's file dialog (P-R12-01).</summary>
    private void SelectPath(LineEdit location, GameSource source, bool folder, string? filter = null, string? filterName = null)
    {
        var extensions = new List<string>(FileBrowsing.FromFilter(filter));
        if (source == GameSource.Windows && filter is null)
            extensions.AddRange([".exe", ".lnk"]);
        string typed = location.Text.Trim().Trim('"');
        string? start = Directory.Exists(typed) ? typed : typed.Length > 0 && Path.GetDirectoryName(typed) is { } parent && Directory.Exists(parent) ? parent : null;
        string title = folder ? T("Elegir una carpeta", "Choose a folder")
            : filterName is { Length: > 0 } ? T($"Elegir: {filterName}", $"Choose: {filterName}")
            : source == GameSource.Windows ? T("Elegir un ejecutable o acceso directo", "Choose an executable or shortcut") : T("Elegir un archivo", "Choose a file");
        ShowFileBrowser("PathBrowser", title, location, folder ? FileBrowserMode.OpenFolder : FileBrowserMode.OpenFile, extensions, start, null,
            path => location.Text = path);
    }
}
