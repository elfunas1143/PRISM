using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <param name="focusSearch">The search shortcut (R1) opens the library on its search field.</param>
    private void ShowLibrary(LauncherProfile active, string search = "", int page = 0, Action? returnTo = null, GameSource? source = null,
        int personalFilter = 0, bool focusSearch = false)
    {
        GameStatus? statusFilter = personalFilter >= 2 ? (GameStatus)(personalFilter - 2) : null;
        GamePage ReadPage(int index) => _library.ListPage(search, index, source, active.Id, personalFilter == 1, statusFilter);
        var results = ReadPage(page);
        if (page > 0 && results.Entries.Count == 0)
        {
            page = 0;
            results = ReadPage(page);
        }
        ClearScreen();
        _interfaceShortcut = true;
        Action close = returnTo ?? (() => ShowProfiles(active));
        Action reopen = () => ShowLibrary(active, search, page, returnTo, source, personalFilter);
        _back = close;
        AddHeading(T("Biblioteca de juegos", "Game library"));
        var query = AddTextField(T("Buscar por título", "Search by title"), search, 160);
        query.Name = "LibrarySearch";
        query.TextSubmitted += text => ShowLibrary(active, text, returnTo: returnTo, source: source, personalFilter: personalFilter);
        AddButton(T("Buscar", "Search"), () => ShowLibrary(active, query.Text, returnTo: returnTo, source: source, personalFilter: personalFilter));
        var filter = new OptionButton { Name = "LibrarySource" };
        filter.AddItem(T("Todos los orígenes", "All sources"), 0);
        filter.AddItem(T("Ejecutables y accesos directos", "Executables and shortcuts"), (int)GameSource.Windows);
        filter.AddItem("ROM / ISO", (int)GameSource.Rom);
        filter.AddItem(T("Enlaces cloud", "Cloud links"), (int)GameSource.Cloud);
        filter.AddItem("Steam", (int)GameSource.Steam);
        filter.AddItem("Epic Games", (int)GameSource.Epic);
        filter.Select(source is null ? 0 : filter.GetItemIndex((int)source.Value));
        filter.ItemSelected += _ =>
        {
            int selected = filter.GetSelectedId();
            ShowLibrary(active, query.Text, returnTo: returnTo, source: selected == 0 ? null : (GameSource)selected, personalFilter: personalFilter);
        };
        _content.AddChild(filter);
        var personal = new OptionButton { Name = "LibraryPersonalFilter" };
        personal.AddItem(T("Todos los juegos", "All games"));
        personal.AddItem(T("Favoritos", "Favorites"));
        foreach (GameStatus status in Enum.GetValues<GameStatus>())
            personal.AddItem(GameStatusLabel(status));
        personal.Select(personalFilter);
        personal.ItemSelected += index => ShowLibrary(active, query.Text, returnTo: returnTo, source: source, personalFilter: (int)index);
        _content.AddChild(personal);

        var list = new ItemList { AccessibilityName = T("Juegos de la biblioteca", "Library games"), CustomMinimumSize = new Vector2(0, 240) };
        foreach (GameEntry game in results.Entries)
        {
            string edition = game.Edition.Length == 0 ? "" : " · " + game.Edition;
            string availability = game.Availability switch
            {
                GameAvailability.LocalFile => T("Archivo local", "Local file"),
                GameAvailability.MissingFile => T("Archivo ausente", "Missing file"),
                GameAvailability.Installed => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Instalado", " · Installed"),
                GameAvailability.NotInstalled => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Sin instalar", " · Not installed"),
                _ => T("Enlace guardado", "Saved link")
            };
            string favorite = game.Personal.Favorite ? " · ★" : "";
            string status = game.Personal.Status == GameStatus.Pending ? "" : " · " + GameStatusLabel(game.Personal.Status);
            list.AddItem($"{game.Title} · {game.Platform}{edition} · {availability}{status}{favorite}");
        }
        _content.AddChild(list);
        if (list.ItemCount > 0)
            list.Select(0);
        else
            _content.AddChild(new Label { Text = T("Sin juegos en esta vista.", "No games in this view.") });

        var pagination = new HBoxContainer();
        var previousPage = new Button { Text = T("Anterior", "Previous"), Disabled = page == 0 };
        var nextPage = new Button { Text = T("Siguiente", "Next"), Disabled = !results.HasMore };
        previousPage.Pressed += () => ShowLibrary(active, search, page - 1, returnTo, source, personalFilter);
        nextPage.Pressed += () => ShowLibrary(active, search, page + 1, returnTo, source, personalFilter);
        pagination.AddChild(previousPage);
        pagination.AddChild(new Label { Text = (page + 1).ToString() });
        pagination.AddChild(nextPage);
        _content.AddChild(pagination);

        var edit = AddButton(T("Editar título", "Edit title"), () =>
        {
            int[] selected = list.GetSelectedItems();
            if (selected.Length > 0)
                ShowTitleEditor(results.Entries[selected[0]], reopen);
        });
        edit.Disabled = list.ItemCount == 0;
        var metadata = AddButton(T("Ficha y metadatos", "Game details and metadata"), () =>
        {
            int[] selected = list.GetSelectedItems();
            if (selected.Length > 0)
                ShowMetadata(active, results.Entries[selected[0]], reopen);
        });
        metadata.Disabled = list.ItemCount == 0;
        AddButton(T("Revisar metadatos en lote", "Review metadata in batch"), () => ShowMetadataBatch(reopen));
        AddButton(T("Editar metadatos en lote", "Edit metadata in batch"), () => ShowBulkMetadataEdit(reopen));
        var resources = AddButton(T("Recursos del juego", "Game resources"), () =>
        {
            int[] selected = list.GetSelectedItems();
            if (selected.Length > 0)
                ShowResources(active, results.Entries[selected[0]], reopen);
        });
        resources.Disabled = list.ItemCount == 0;
        list.ItemActivated += index => ShowTitleEditor(results.Entries[(int)index], reopen);
        var import = AddButton(T("Añadir juego", "Add game"), () => ShowImportMenu(reopen));
        AddButton(returnTo is null ? T("Volver a perfiles", "Back to profiles") : T("Volver a la interfaz", "Back to interface"), close);
        if (focusSearch)
            query.GrabFocus();
        else if (list.ItemCount > 0)
            list.GrabFocus();
        else
            import.GrabFocus();
    }

    private void ShowImportMenu(Action returnToLibrary)
    {
        ClearScreen();
        _back = returnToLibrary;
        AddHeading(T("Importación manual", "Manual import"));
        var first = AddButton(T("Ejecutable o acceso directo", "Executable or shortcut"), () => ShowImport(GameSource.Windows, returnToLibrary));
        AddButton(T("ROM o imagen de disco", "ROM or disk image"), () => ShowImport(GameSource.Rom, returnToLibrary));
        AddButton(T("Carpeta de ROM", "ROM folder"), () => ShowImport(GameSource.Rom, returnToLibrary, folder: true));
        AddButton(T("Enlace cloud", "Cloud link"), () => ShowImport(GameSource.Cloud, returnToLibrary));
        AddButton(T("Steam instalado", "Installed Steam games"), () => ShowStoreImport(GameSource.Steam, returnToLibrary));
        AddButton(T("Epic Games instalado", "Installed Epic Games"), () => ShowStoreImport(GameSource.Epic, returnToLibrary));
        AddButton(T("Volver", "Back"), returnToLibrary);
        first.GrabFocus();
    }

    private void ShowImport(GameSource source, Action returnToLibrary, bool folder = false)
    {
        ClearScreen();
        _back = () => ShowImportMenu(returnToLibrary);
        AddHeading(folder ? T("Importar carpeta de ROM", "Import ROM folder") : source switch
        {
            GameSource.Windows => T("Importar juego de Windows", "Import Windows game"),
            GameSource.Rom => T("Importar ROM o disco", "Import ROM or disc"),
            _ => T("Importar enlace cloud", "Import cloud link")
        });

        var location = AddTextField(source == GameSource.Cloud ? "https://" :
            T(folder ? "Ruta de carpeta" : "Ruta del archivo", folder ? "Folder path" : "File path"));
        if (source != GameSource.Cloud)
            AddButton(T("Explorar…", "Browse…"), () => SelectPath(location, source, folder));
        var platform = source == GameSource.Windows ? null : AddTextField(T("Plataforma", "Platform"), maxLength: 160);
        var title = folder ? null : AddTextField(T("Título (opcional)", "Title (optional)"), maxLength: 160);
        var edition = folder ? null : AddTextField(T("Edición (opcional)", "Edition (optional)"), maxLength: 160);
        LineEdit? extensions = null;
        CheckBox? recursive = null;
        if (folder)
        {
            extensions = AddTextField(T("Extensiones separadas por comas", "Comma-separated extensions"), "nes,sfc,gba,iso,chd");
            recursive = new CheckBox { Text = T("Incluir subcarpetas", "Include subfolders") };
            _content.AddChild(recursive);
        }

        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var submit = new Button { Text = T("Importar", "Import") };
        _content.AddChild(submit);
        var back = AddButton(T("Volver a la biblioteca", "Back to library"), returnToLibrary);
        submit.Pressed += async () =>
        {
            string value = location.Text;
            string platformValue = platform?.Text ?? "Windows";
            string extensionValue = extensions?.Text ?? "";
            bool recurse = recursive?.ButtonPressed == true;
            var entry = new GameImport(source, value, platformValue, edition?.Text ?? "", title?.Text);
            submit.Disabled = back.Disabled = true;
            _back = null;
            status.Text = T("Importando…", "Importing…");
            try
            {
                ImportResult result = await Task.Run(() => folder
                    ? _library.ScanRomFolder(value, platformValue, extensionValue, recurse)
                    : _library.Import(entry));
                status.Text = result.Added == 0 && result.AlreadyPresent == 0
                    ? T("No se encontraron archivos con esas extensiones.", "No files matched those extensions.")
                    : T($"Añadidos: {result.Added}. Ya en biblioteca: {result.AlreadyPresent}.",
                        $"Added: {result.Added}. Already in library: {result.AlreadyPresent}.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Library import failed ({error.GetType().Name}).");
                status.Text = error switch
                {
                    FileNotFoundException or DirectoryNotFoundException => T("No se encontró el archivo o la carpeta.", "The file or folder was not found."),
                    ArgumentException => T("Revisa la ruta o enlace y los datos requeridos.", "Check the path or link and required fields."),
                    _ => T("No se pudo completar la importación.", "Could not complete the import.")
                };
            }
            finally
            {
                submit.Disabled = back.Disabled = false;
                _back = () => ShowImportMenu(returnToLibrary);
                back.GrabFocus();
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

    private void SelectPath(LineEdit location, GameSource source, bool folder, string? filter = null, string? filterName = null)
    {
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = folder ? FileDialog.FileModeEnum.OpenDir : FileDialog.FileModeEnum.OpenFile,
            UseNativeDialog = false
        };
        if (source == GameSource.Windows)
            dialog.AddFilter("*.exe,*.lnk", T("Ejecutables y accesos directos", "Executables and shortcuts"));
        if (filter is not null)
            dialog.AddFilter(filter, filterName ?? "");
        dialog.FileSelected += path => location.Text = path;
        dialog.DirSelected += path => location.Text = path;
        dialog.VisibilityChanged += () =>
        {
            if (dialog.Visible)
                return;
            dialog.QueueFree();
            location.GrabFocus();
        };
        location.AddChild(dialog);
        dialog.PopupCenteredRatio(0.75f);
    }
}
