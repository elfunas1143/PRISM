using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>The filters and view of the library screen, kept while its own screens open and close.</summary>
    private sealed record LibraryState(string Search, int Page, Action? ReturnTo, GameSource? Source, int Personal, string? Platform,
        long Collection, LibraryInstallFilter Install)
    {
        /// <summary>The quick view: 0 all, 1 recently played, 2 favourites, 3 installed (2026-12-18).</summary>
        public int View { get; init; }
        /// <summary>The order: 0 title, 1 last played, 2 time played, 3 recently added (2026-12-18).</summary>
        public int Sort { get; init; }
    }

    /// <summary>The library shows a grid of covers (default since 2026-12-18) or a list; the choice lasts the session.</summary>
    private bool _libraryGrid = true;

    /// <param name="focusSearch">The library opens on its search field.</param>
    private void ShowLibrary(LauncherProfile active, string search = "", int page = 0, Action? returnTo = null, GameSource? source = null,
        int personalFilter = 0, bool focusSearch = false) =>
        ShowLibraryScreen(active, new LibraryState(search, page, returnTo, source, personalFilter, null, 0, LibraryInstallFilter.All),
            focusSearch ? "LibrarySearch" : null);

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
        var rows = new List<IEnumerable<Control>> { browse is null ? [location] : [location, browse] };
        if (platformChoice is not null)
            rows.Add([platformChoice]);
        if (platform is not null)
            rows.Add([platform]);
        if (title is not null && edition is not null)
            rows.Add([title, edition]);
        if (extensions is not null)
            rows.Add([extensions]);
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

    /// <summary>The game's title, in a window of the game library (2026-12-18; before, a screen of its own).</summary>
    private void ShowTitleEditor(GameEntry entry, Action returnToLibrary)
    {
        var opener = GetViewport().GuiGetFocusOwner();
        var (dialog, body, save, cancel) = CreateGameDialog("TitleEditor", T("Editar título", "Edit title"), opener);
        save.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T("Título", "Title"), ThemeTypeVariation = "UniversalCaption" });
        var title = new LineEdit
        {
            Name = "TitleEditorField", Text = entry.Title, MaxLength = 160, AccessibilityName = T("Título", "Title"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        body.AddChild(title);
        var status = new Label { Name = "TitleEditorStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        save.Pressed += () =>
        {
            try
            {
                _library.UpdateTitle(entry.Id, title.Text);
                dialog.Hide();
                returnToLibrary();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Title update failed ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Escribe un título válido.", "Could not save. Enter a valid title.");
            }
        };
        SetPreferencesFocus(save, cancel, title);
        OpenPreferencesDialog(dialog, new Vector2I(560, 340), title);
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
