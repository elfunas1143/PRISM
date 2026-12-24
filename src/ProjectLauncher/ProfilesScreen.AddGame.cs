using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// «Añadir juego» (look «Cartel» of the canvas approved 2026-12-23): one window over the library with the six places a
/// game can come from. A ROM or a folder of them also asks for its emulator, among the ones of that console or a new one.
/// </summary>
public partial class ProfilesScreen
{
    private enum AddGameKind { Windows, Rom, RomFolder, Cloud, Steam, Epic }

    private void ShowImportMenu(Action returnToLibrary) => ShowAddGame(AddGameKind.Windows, returnToLibrary);

    private void ShowImport(GameSource source, Action returnToLibrary, bool folder = false) =>
        ShowAddGame(folder ? AddGameKind.RomFolder : source switch { GameSource.Rom => AddGameKind.Rom, GameSource.Cloud => AddGameKind.Cloud, _ => AddGameKind.Windows }, returnToLibrary);

    private void ShowStoreImport(GameSource store, Action returnToLibrary) =>
        ShowAddGame(store == GameSource.Steam ? AddGameKind.Steam : AddGameKind.Epic, returnToLibrary);

    /// <param name="onlyIfChanged">The return runs only when a game was added (the library under the window is then built again).</param>
    private void ShowAddGame(AddGameKind start, Action returnTo, bool onlyIfChanged = false)
    {
        var (window, ui, column) = CreatePrismBox("AddGame", T("Añadir juego", "Add game"), GetViewport().GuiGetFocusOwner(), 1240, 920);
        bool changed = false, busy = false;
        (AddGameKind Kind, string Icon, string Title)[] kinds =
        [
            (AddGameKind.Windows, "windows", T("Ejecutable o acceso directo", "Executable or shortcut")),
            (AddGameKind.Rom, "disc", T("ROM o imagen de disco", "ROM or disk image")),
            (AddGameKind.RomFolder, "folder", T("Carpeta de ROM", "ROM folder")),
            (AddGameKind.Cloud, "cloud", T("Enlace cloud", "Cloud link")),
            (AddGameKind.Steam, "controller", T("Steam instalado", "Installed Steam games")),
            (AddGameKind.Epic, "apps", T("Epic Games instalado", "Installed Epic Games"))
        ];

        var choices = new HBoxContainer { Name = "ImportChoices", MouseFilter = MouseFilterEnum.Ignore };
        choices.AddThemeConstantOverride("separation", ui.Pi(12));
        column.AddChild(choices);
        var tiles = new List<(PrismCard Tile, PrismHex Hex, Label Title)>();
        AddGameKind? shown = null;
        foreach (var (kind, icon, title) in kinds)
        {
            var tile = new PrismCard($"ImportKind{kind}") { AccessibilityName = title };
            SetWide(tile);
            ui.Paint(tile, Colors.Transparent, null, ui.Text, 14, 0);
            tile.Pad(ui, 6, 4, 6, 4);
            var stack = ui.Column(12);
            tile.Content.AddChild(stack);
            var hex = new PrismHex(ui, 104, 118) { Whole = true, Icon = icon, IconSize = 40 };
            stack.AddChild(hex);
            var label = ui.Label(title, 18, 700, line: 24, wrap: true, align: HorizontalAlignment.Center);
            label.VerticalAlignment = VerticalAlignment.Top;
            label.CustomMinimumSize = new Vector2(0, ui.Px(48) * ui.TextScale);
            stack.AddChild(label);
            choices.AddChild(tile);
            tiles.Add((tile, hex, label));
        }

        var scroll = ui.Scroll("ImportScroll", bar: false);
        column.AddChild(ScrollRoom(ui, scroll));
        var form = ui.Column(22, "ImportForm");
        var inset = ui.Inset(form, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);

        var footer = ui.Row(14, "ImportActions");
        column.AddChild(footer);
        var back = ui.Button("ImportBack", T("Biblioteca", "Library"), "prism-back");
        back.Pressed += window.Dialog.Hide;
        footer.AddChild(back);
        footer.AddChild(PrismUi.Spring());
        var submit = ui.Button("ImportSubmit", T("Importar", "Import"), "import", PrismButton.Main);
        footer.AddChild(submit);
        Action run = () => { };
        submit.Pressed += () => run();
        List<IEnumerable<Control?>> rows = [];
        Control? firstField = null;
        foreach (var (tile, _, _) in tiles)
            tile.Pressed += () => (firstField ?? submit).GrabFocus();

        for (int index = 0; index < tiles.Count; index++)
        {
            var kind = kinds[index].Kind;
            tiles[index].Tile.FocusEntered += () => Choose(kind);
        }
        Choose(start);
        OpenPrismPage(window, tiles[(int)start].Tile, () =>
        {
            if (!onlyIfChanged || changed)
                returnTo();
        });

        void Choose(AddGameKind kind)
        {
            if (shown == kind || busy)
                return;
            shown = kind;
            for (int index = 0; index < tiles.Count; index++)
            {
                bool on = index == (int)kind;
                tiles[index].Hex.Fill = on ? ui.Main : ui.Badge;
                tiles[index].Hex.IconColor = on ? ui.Ink : ui.Text;
                tiles[index].Hex.QueueRedraw();
                tiles[index].Title.AddThemeColorOverride("font_color", on ? ui.Main : ui.Text);
            }
            foreach (var child in form.GetChildren())
            {
                form.RemoveChild(child);
                child.QueueFree();
            }
            scroll.ScrollVertical = 0;
            form.AddThemeConstantOverride("separation", ui.Pi(kind is AddGameKind.Steam or AddGameKind.Epic ? 20 : 22));
            submit.Text = T("Importar", "Import");
            submit.Disabled = false;
            if (kind is AddGameKind.Steam or AddGameKind.Epic)
                BuildStore(kind == AddGameKind.Steam);
            else
                BuildForm(kind);
            Wire();
        }

        void Wire()
        {
            // The kinds are a row whose way in is the one on show.
            var chosen = tiles[(int)(shown ?? start)].Tile;
            SetFocusRows(chosen, [tiles.Select(item => (Control?)item.Tile), .. rows, [back, submit]]);
            foreach (var control in (rows.FirstOrDefault(row => row.Any(item => item is { Visible: true })) ?? []).Concat([back, submit]).OfType<Control>())
                if (control != back && control != submit)
                    control.FocusNeighborTop = control.GetPathTo(chosen);
        }

        void Busy(bool on)
        {
            busy = on;
            window.Dialog.SetMeta("busy", on);
            if (IsInstanceValid(submit))
                submit.Disabled = on;
        }

        // Once an import ends: the window may have been closed while it ran, and then the library is shown again.
        void Imported()
        {
            changed = true;
            if (onlyIfChanged && (!IsInstanceValid(window.Dialog) || !window.Dialog.Visible) && _interfaceBrowser?.Name == "LibraryScreen")
                returnTo();
        }

        void BuildForm(AddGameKind kind)
        {
            bool folder = kind == AddGameKind.RomFolder, cloud = kind == AddGameKind.Cloud, rom = folder || kind == AddGameKind.Rom;
            var source = cloud ? GameSource.Cloud : rom ? GameSource.Rom : GameSource.Windows;
            var location = ui.Input("ImportLocation", placeholder: cloud ? "https://" : folder ? T("Ruta de la carpeta", "Folder path") : T("Ruta del archivo", "File path"));
            var place = ui.Row(14);
            var placeField = ui.Field(cloud ? T("Enlace", "Link") : folder ? T("Carpeta", "Folder") : T("Archivo", "File"), location);
            SetWide(placeField);
            place.AddChild(placeField);
            form.AddChild(place);
            PrismStepper? console = null;
            Button? browse = null;
            if (!cloud)
            {
                browse = ui.Button("ImportBrowse", T("Explorar…", "Browse…"), "folder", height: 56);
                browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
                browse.Pressed += () =>
                {
                    string? filter = folder || Known() is not { } known ? null : string.Join(",", known.BrowserExtensions.Select(extension => "*" + extension));
                    SelectPath(location, source, folder, filter, filter is null ? null : Known()!.Name);
                };
                place.AddChild(browse);
            }
            firstField = browse ?? (Control)location;
            // The consoles with a 3D case are offered by name and each one knows its files; «Other platform» keeps the
            // free name (and, for a folder, the extensions) for any other system.
            if (rom)
            {
                console = new PrismStepper(ui, "ImportPlatform", T("Consola", "Console"));
                for (int index = 0; index < RomPlatforms.All.Count; index++)
                    console.AddItem(RomPlatforms.All[index].Name, index);
                console.AddItem(T("Otra plataforma…", "Other platform…"), RomPlatforms.All.Count);
                form.AddChild(ui.Field(T("Consola", "Console"), console));
            }
            LineEdit? platform = null, extensions = null, title = null, edition = null;
            if (cloud || rom)
            {
                platform = ui.Input("ImportPlatformName", placeholder: T("Nombre de la plataforma", "Platform name"));
                platform.MaxLength = 160;
                form.AddChild(ui.Field(T("Plataforma", "Platform"), platform));
            }
            if (folder)
            {
                extensions = ui.Input("ImportExtensions", "nes,sfc,gba,iso,chd");
                form.AddChild(ui.Field(T("Extensiones separadas por comas", "Comma-separated extensions"), extensions));
            }
            HFlowContainer? emulatorFlow = null;
            Label? emulatorNote = null;
            Button? editEmulator = null;
            long emulatorChoice = 0;
            var emulatorChips = new List<Button>();
            if (rom)
            {
                var (group, flow) = ChipGroup(ui, T("Emulador", "Emulator"), "ImportEmulators");
                emulatorFlow = flow;
                emulatorNote = ui.Label("", 18, 400, ui.Dim, 26, wrap: true, name: "ImportEmulatorNote");
                group.AddChild(emulatorNote);
                group.MoveChild(emulatorNote, 1);
                form.AddChild(group);
            }
            if (!folder)
            {
                var pair = ui.Row(18);
                form.AddChild(pair);
                title = ui.Input("ImportTitle", placeholder: cloud ? "" : T("Se toma del archivo", "Taken from the file"));
                edition = ui.Input("ImportEdition");
                title.MaxLength = edition.MaxLength = 160;
                foreach (var (caption, input) in new[] { (T("Título (opcional)", "Title (optional)"), title), (T("Edición (opcional)", "Edition (optional)"), edition) })
                {
                    var field = ui.Field(caption, input);
                    SetWide(field);
                    pair.AddChild(field);
                }
            }
            PrismToggle? recursive = null;
            if (folder)
            {
                recursive = new PrismToggle(ui, "ImportRecursive", T("Incluir subcarpetas", "Include subfolders"),
                    T("Busca también dentro de las carpetas.", "Searches inside the folders too."), false, 72, 20, edge: ui.EdgeLow);
                form.AddChild(recursive);
            }
            var hint = ui.Note("info", "", "ImportSearchedFiles");
            form.AddChild(hint);
            var hintText = (Label)hint.FindChild("ImportSearchedFiles", true, false);
            // The last fields bring the note under them into view.
            foreach (var last in new Control?[] { title, edition, recursive }.OfType<Control>())
                last.FocusEntered += () => Callable.From(() =>
                {
                    if (IsInstanceValid(hint) && hint.IsInsideTree())
                        scroll.EnsureControlVisible(hint);
                }).CallDeferred();
            var status = ui.Note("check", "", "ImportStatus");
            status.Visible = false;
            form.AddChild(status);
            var statusText = (Label)status.FindChild("ImportStatus", true, false);

            if (console is not null)
                console.ItemSelected += _ => PlatformChanged();
            if (rom)
                platform!.TextChanged += _ => ShowEmulators();
            PlatformChanged();
            run = Import;

            RomPlatform? Known() => console?.GetSelectedId() is { } id and >= 0 && id < RomPlatforms.All.Count ? RomPlatforms.All[id] : null;
            string PlatformName() => Known()?.Name ?? platform?.Text.Trim() ?? "Windows";

            void Rows()
            {
                rows = [browse is null ? [location] : [location, browse]];
                if (console is not null)
                    rows.Add([console]);
                if (platform is not null && platform.GetParent<Control>().Visible)
                    rows.Add([platform]);
                if (extensions is not null && extensions.GetParent<Control>().Visible)
                    rows.Add([extensions]);
                if (emulatorChips.Count > 0)
                    rows.Add(emulatorChips);
                if (title is not null)
                    rows.Add([title, edition]);
                if (recursive is not null)
                    rows.Add([recursive]);
                if (shown is not null)
                    Wire();
            }

            void PlatformChanged()
            {
                var known = Known();
                if (rom)
                    platform!.GetParent<Control>().Visible = known is null;
                if (extensions is not null)
                    extensions.GetParent<Control>().Visible = known is null;
                hintText.Text = kind switch
                {
                    AddGameKind.Windows => T("Un .exe, un acceso directo .lnk o un .url. El título se toma del archivo si lo dejas vacío.",
                        "An .exe, a .lnk shortcut or a .url. The title comes from the file if left empty."),
                    AddGameKind.Cloud => T("Pega el enlace del juego y escribe su plataforma.", "Paste the game's link and type its platform."),
                    AddGameKind.RomFolder => known is null ? T("Escribe el nombre de la consola y las extensiones de sus juegos.", "Type the console's name and the extensions of its games.")
                        : T($"Se buscarán los juegos de {known.Name} de la carpeta: {known.Describe()}.", $"The folder's {known.Name} games are searched for: {known.Describe()}."),
                    _ => known is null ? T("Escribe el nombre de la consola y elige su archivo.", "Type the console's name and choose its file.")
                        : T($"Elige la consola y su archivo ({known.Describe()}). El título se toma del archivo si lo dejas vacío.",
                            $"Choose the console and its file ({known.Describe()}). The title comes from the file if left empty.")
                };
                // PS3 and PS4 games are folders: their EBOOT.BIN is always below the folder chosen.
                if (known is { FileNames.Count: > 0 })
                    recursive?.Set(true);
                if (rom)
                    ShowEmulators();
                else
                    Rows();
            }

            // The emulators of the console, the default one first, and the way to set up another.
            void ShowEmulators(long choose = 0)
            {
                string name = PlatformName();
                var emulators = name.Length == 0 ? [] : _database.Emulators.ForPlatform(name);
                bool Default(Emulator emulator) => emulator.Platforms.Any(item => item.IsDefault && LibraryStoreKey(item.Platform) == LibraryStoreKey(name));
                emulators = [.. emulators.OrderByDescending(Default)];
                emulatorChoice = emulators.Any(item => item.Id == choose) ? choose : emulators.FirstOrDefault()?.Id ?? 0;
                foreach (var child in emulatorFlow!.GetChildren())
                {
                    emulatorFlow.RemoveChild(child);
                    child.QueueFree();
                }
                emulatorChips.Clear();
                emulatorNote!.Visible = emulators.Count == 0;
                emulatorNote.Text = name.Length == 0 ? T("Escribe la plataforma para ver sus emuladores.", "Type the platform to see its emulators.")
                    : T($"{name} todavía no tiene emulador. Configúralo ahora o más tarde en Ajustes.", $"{name} has no emulator yet. Set it up now or later in Settings.");
                foreach (var emulator in emulators)
                {
                    long id = emulator.Id;
                    var chip = ui.Chip($"ImportEmulator{id}", emulator.Name + (Default(emulator) ? T(" · predeterminado", " · default") : ""), id == emulatorChoice);
                    chip.Pressed += () =>
                    {
                        emulatorChoice = id;
                        foreach (var other in emulatorChips.Where(item => item != editEmulator && item.Name != "ImportEmulatorNew"))
                            ui.MarkChip(other, other == chip);
                    };
                    emulatorFlow.AddChild(chip);
                    emulatorChips.Add(chip);
                }
                editEmulator = null;
                if (name.Length > 0)
                {
                    var add = Tool("ImportEmulatorNew", "plus", T("Configurar uno nuevo", "Set up a new one"));
                    add.Pressed += () => ShowEmulatorSetup(name, null, add, id => Return(id));
                    if (emulators.Count > 0)
                    {
                        editEmulator = Tool("ImportEmulatorEdit", "edit", T("Editar el elegido", "Edit the chosen one"));
                        editEmulator.Pressed += () => ShowEmulatorSetup(name, _database.Emulators.Get(emulatorChoice), editEmulator, id => Return(id));
                    }
                }
                Rows();

                Button Tool(string key, string icon, string text)
                {
                    var tool = ui.Button(key, text, icon, height: 46, size: 17, iconSize: 20, padLeft: 14, padRight: 16, radius: 12);
                    tool.AddThemeConstantOverride("h_separation", ui.Pi(8));
                    emulatorFlow.AddChild(tool);
                    emulatorChips.Add(tool);
                    return tool;
                }

                void Return(long id)
                {
                    ShowEmulators(id);
                    (emulatorChips.FirstOrDefault(chip => chip.Name == $"ImportEmulator{id}") ?? emulatorChips.FirstOrDefault())?.GrabFocus();
                }
            }

            async void Import()
            {
                string value = location.Text;
                var known = Known();
                string platformValue = PlatformName(), extensionValue = extensions?.Text ?? "";
                bool recurse = recursive?.ButtonPressed == true;
                string? titleValue = string.IsNullOrWhiteSpace(title?.Text) && known is not null ? known.TitleFor(value.Trim().Trim('"')) : title?.Text;
                var entry = new GameImport(source, value, platformValue, edition?.Text ?? "", titleValue);
                long emulator = rom ? emulatorChoice : 0;
                // The default of the console is left as such, so the games follow it if it changes later.
                bool own = emulator != 0 && _database.Emulators.Get(emulator) is { } chosen
                    && !chosen.Platforms.Any(item => item.IsDefault && LibraryStoreKey(item.Platform) == LibraryStoreKey(platformValue));
                Busy(true);
                Say(T("Importando…", "Importing…"));
                try
                {
                    var result = await Task.Run(() =>
                    {
                        var before = own ? _library.ListByPlatform(platformValue).Select(game => game.Id).ToHashSet() : null;
                        var made = !folder ? _library.Import(entry)
                            : known is not null ? _library.ScanRomFolder(value, known, recurse)
                            : _library.ScanRomFolder(value, platformValue, extensionValue, recurse);
                        if (own)
                        {
                            string file = folder ? "" : Path.GetFullPath(value.Trim().Trim('"'));
                            foreach (var game in _library.ListByPlatform(platformValue))
                                if (game.Source == GameSource.Rom && (!before!.Contains(game.Id) || game.Location.Equals(file, StringComparison.OrdinalIgnoreCase)))
                                    _database.Emulators.SaveGameSettings(game.Id, emulator, emulator, _database.Emulators.GetGameArguments(game.Id, emulator));
                        }
                        return made;
                    });
                    Say(result.Added == 0 && result.AlreadyPresent == 0
                        ? T("No se encontraron archivos con esas extensiones.", "No files matched those extensions.")
                        : T($"Añadidos: {result.Added}. Ya en biblioteca: {result.AlreadyPresent}.", $"Added: {result.Added}. Already in library: {result.AlreadyPresent}."));
                    Busy(false);
                    Imported();
                    if (IsInstanceValid(back) && back.IsVisibleInTree())
                        back.GrabFocus();
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Library import failed ({error.GetType().Name}).");
                    Busy(false);
                    Say(error switch
                    {
                        FileNotFoundException or DirectoryNotFoundException => T("No se encontró el archivo o la carpeta.", "The file or folder was not found."),
                        ArgumentException => T("Revisa la ruta o enlace y los datos requeridos.", "Check the path or link and required fields."),
                        _ => T("No se pudo completar la importación.", "Could not complete the import.")
                    });
                }
            }

            void Say(string text)
            {
                if (!IsInstanceValid(status))
                    return;
                statusText.Text = text;
                status.Visible = true;
                Callable.From(() =>
                {
                    if (IsInstanceValid(status) && status.IsInsideTree())
                        scroll.EnsureControlVisible(status);
                }).CallDeferred();
            }
        }

        void BuildStore(bool steam)
        {
            string name = steam ? "Steam" : "Epic Games";
            var steamSettings = steam ? _database.Steam.GetSettings() : null;
            var epicSettings = steam ? null : _database.Epic.GetSettings();
            string start = steam ? steamSettings?.ClientFolder ?? SteamLibrary.FindClientFolder() ?? "" : epicSettings?.ManifestsFolder ?? EpicScanner.DefaultFolder;
            bool wasAuto = steamSettings?.AutoRefresh == true || epicSettings?.AutoRefresh == true;
            var place = ui.Row(14);
            form.AddChild(place);
            var folder = ui.Input("StoreFolder", start);
            folder.MaxLength = 1024;
            var field = ui.Field(steam ? T("Carpeta de Steam", "Steam folder") : T("Carpeta de manifiestos de Epic", "Epic manifests folder"), folder);
            SetWide(field);
            place.AddChild(field);
            var browse = ui.Button("StoreBrowse", T("Explorar…", "Browse…"), "folder", height: 56);
            var scan = ui.Button("StoreScan", T("Detectar juegos", "Detect games"), "search", height: 56);
            browse.SizeFlagsVertical = scan.SizeFlagsVertical = SizeFlags.ShrinkEnd;
            browse.Pressed += () => SelectPath(folder, GameSource.Rom, true);
            place.AddChild(browse);
            place.AddChild(scan);
            firstField = scan;

            var detected = ui.Column(10, "StoreDetected");
            form.AddChild(detected);
            detected.AddChild(ui.Label(T("Juegos detectados", "Detected games"), 20, 700, ui.Soft, 28));
            var status = ui.Note("info", T("Pulsa Detectar juegos: verás la lista antes de añadir nada a la biblioteca.",
                "Press Detect games: you will see the list before anything is added to the library."), "StoreStatus");
            detected.AddChild(status);
            var statusText = (Label)status.FindChild("StoreStatus", true, false);
            var list = ui.Column(10, steam ? "SteamDetectedGames" : "EpicDetectedGames");
            detected.AddChild(list);
            var auto = new PrismToggle(ui, "StoreAutoRefresh", T("Actualizar al abrir y en segundo plano", "Refresh at startup and in the background"),
                T("Los juegos nuevos de la tienda aparecen solos.", "The store's new games appear on their own."), wasAuto, 72, 20, edge: ui.EdgeLow);
            form.AddChild(auto);

            string? reviewed = null;
            EpicScan? epicReview = null;
            var games = new List<(string Key, bool Known, PrismCard Row, PrismTick? Tick)>();
            var marked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            folder.TextChanged += _ => UpdateSubmit();
            auto.Toggled += on =>
            {
                // Switched off, it stops at once; switched on, it starts with the import, which keeps the folder.
                if (!on && wasAuto)
                {
                    try
                    {
                        if (steam)
                            _database.Steam.DisableAutoRefresh();
                        else
                            _database.Epic.DisableAutoRefresh();
                        wasAuto = false;
                        statusText.Text = T("Actualización automática desactivada.", "Automatic refresh disabled.");
                    }
                    catch (Exception error) { Report(error); }
                }
                UpdateSubmit();
            };
            scan.Pressed += Detect;
            run = Import;
            Rows();
            UpdateSubmit();

            void Rows()
            {
                rows = [[folder, browse, scan], .. games.Where(game => !game.Known).Select(game => (IEnumerable<Control?>)[game.Row]), [auto]];
                if (shown is not null)
                    Wire();
            }

            void UpdateSubmit()
            {
                int count = marked.Count;
                submit.Text = count == 0 ? T("Importar", "Import") : count == 1 ? T("Importar 1 juego", "Import 1 game") : T($"Importar {count} juegos", $"Import {count} games");
                // With nothing new, the import still updates the folders of the known games and starts the refresh.
                submit.Disabled = busy || reviewed is null || reviewed != folder.Text.Trim() || count == 0 && (games.All(game => !game.Known) || !auto.ButtonPressed || wasAuto);
                auto.About!.Text = auto.ButtonPressed && games.Any(game => !game.Known && !marked.Contains(game.Key))
                    ? T("Los juegos nuevos de la tienda aparecen solos, también los que no marques.", "The store's new games appear on their own, also the ones you leave out.")
                    : T("Los juegos nuevos de la tienda aparecen solos.", "The store's new games appear on their own.");
            }

            async void Detect()
            {
                string selected = folder.Text.Trim();
                Lock(true);
                statusText.Text = T($"Buscando juegos en {name}…", $"Looking for {name} games…");
                reviewed = null;
                try
                {
                    (string Key, string Title, bool Known)[] found;
                    string summary;
                    if (steam)
                    {
                        var (result, known) = await Task.Run(() => (_database.Steam.Detect(selected), _database.Steam.KnownGames()));
                        found = [.. result.Games.Select(game => (game.AppId.ToString(System.Globalization.CultureInfo.InvariantCulture), game.Title, known.Contains(game.AppId)))];
                        summary = Describe(found.Length, result.OtherApps, result.Unclassified, result.Complete);
                    }
                    else
                    {
                        var (result, known) = await Task.Run(() => (_database.Epic.Detect(selected), _database.Epic.KnownGames()));
                        epicReview = result;
                        found = [.. result.Games.Select(game => (game.ProductKey, game.Title, known.Contains(game.ProductKey)))];
                        summary = Describe(found.Length, result.OtherApps, result.Unreadable, result.Complete);
                    }
                    if (!IsInstanceValid(list))
                        return;
                    reviewed = selected;
                    statusText.Text = found.Length == 0 ? T("No se detectaron juegos en esa carpeta.", "No games were detected in that folder.") + "\n" + summary : summary;
                    Fill(found);
                }
                catch (Exception error) { Report(error); }
                finally
                {
                    Lock(false);
                    if (IsInstanceValid(list) && list.IsInsideTree())
                    {
                        Rows();
                        ((Control?)games.FirstOrDefault(game => !game.Known).Row ?? (submit.Disabled ? scan : submit)).GrabFocus();
                    }
                }
            }

            void Fill((string Key, string Title, bool Known)[] found)
            {
                foreach (var child in list.GetChildren())
                {
                    list.RemoveChild(child);
                    child.QueueFree();
                }
                games.Clear();
                marked.Clear();
                foreach (var (key, title, known) in found)
                {
                    var row = new PrismCard($"StoreGame{key}", ui.Ph(62)) { AccessibilityName = $"{title}. {(known ? T("Ya en la biblioteca", "Already in the library") : T("Nuevo", "New"))}" };
                    row.Pad(ui, 18, 4, 18, 4);
                    var line = ui.Row(16);
                    row.Content.AddChild(line);
                    var tick = new PrismTick(ui, !known);
                    line.AddChild(tick);
                    line.AddChild(ui.Label(title, 20, 700, cut: true));
                    line.AddChild(ui.Label(known ? T("Ya en la biblioteca", "Already in the library") : T("Nuevo", "New"), 17, 400, ui.Dim));
                    list.AddChild(row);
                    if (known)
                    {
                        row.Modulate = new Color(1, 1, 1, 0.6f);
                        row.FocusMode = FocusModeEnum.None;
                        row.Disabled = true;
                    }
                    else
                        marked.Add(key);
                    games.Add((key, known, row, tick));
                    Paint(row, !known);
                    row.Pressed += () =>
                    {
                        if (!marked.Remove(key))
                            marked.Add(key);
                        tick.On = marked.Contains(key);
                        Paint(row, tick.On);
                        UpdateSubmit();
                    };
                }
            }

            void Paint(PrismCard row, bool on) => ui.Paint(row, on ? ui.CardOn : ui.Card, on ? ui.Stroke : ui.EdgeLow, ui.Text);

            async void Import()
            {
                string selected = folder.Text.Trim();
                if (reviewed != selected)
                    return;
                bool refresh = auto.ButtonPressed;
                var only = marked.ToHashSet(StringComparer.OrdinalIgnoreCase);
                Lock(true);
                try
                {
                    int added, known;
                    if (steam)
                    {
                        var ids = only.Select(key => uint.Parse(key, System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
                        var imported = await Task.Run(() => _database.Steam.Import(selected, refresh, ids));
                        (added, known) = (imported.Added, imported.Known);
                    }
                    else
                    {
                        var imported = await Task.Run(() => _database.Epic.Import(epicReview!, refresh, only));
                        (added, known) = (imported.Added, imported.Known);
                    }
                    wasAuto = refresh;
                    Imported();
                    if (!IsInstanceValid(list))
                        return;
                    statusText.Text = T($"Añadidos: {added} · Ya en biblioteca: {known}", $"Added: {added} · Already in library: {known}");
                    Fill([.. games.Select(game => (game.Key, ((Label)game.Row.Content.GetChild(0).GetChild(1)).Text, game.Known || only.Contains(game.Key)))]);
                    // What was left out stays unmarked.
                    foreach (var game in games.Where(game => !game.Known))
                        game.Row.EmitSignal(BaseButton.SignalName.Pressed);
                }
                catch (EpicScanChangedException)
                {
                    reviewed = null;
                    if (IsInstanceValid(status))
                        statusText.Text = T("La instalación cambió. Vuelve a detectar los juegos.", "The installation changed. Detect the games again.");
                }
                catch (Exception error) { Report(error); }
                finally
                {
                    Lock(false);
                    if (IsInstanceValid(list) && list.IsInsideTree())
                    {
                        Rows();
                        back.GrabFocus();
                        scroll.ScrollVertical = 0;
                    }
                }
            }

            void Lock(bool on)
            {
                Busy(on);
                if (!IsInstanceValid(folder))
                    return;
                folder.Editable = !on;
                browse.Disabled = scan.Disabled = auto.Disabled = on;
                UpdateSubmit();
            }

            string Describe(int count, int others, int unknown, bool complete) =>
                T($"Juegos detectados: {count} · Omitidos: {others} · Sin clasificar: {unknown}", $"Games detected: {count} · Skipped: {others} · Unclassified: {unknown}")
                + (complete ? "" : T($"\nLectura parcial de los datos de {name}.", $"\nSome {name} data could not be read."));

            void Report(Exception error)
            {
                GD.PushWarning($"{name} library unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(status))
                    statusText.Text = T($"No se pudo leer la biblioteca de {name}. Comprueba la carpeta indicada.", $"Could not read the {name} library. Check the selected folder.");
            }
        }
    }

    /// <summary>
    /// An emulator for one console, set up where its games are added: the same options as in Settings › Emulators, with
    /// the ready-made profiles of that console first. The other consoles of a profile or of an existing emulator are kept.
    /// </summary>
    private void ShowEmulatorSetup(string platform, Emulator? existing, Control opener, Action<long> saved)
    {
        var (window, ui, column) = CreatePrismBox("EmulatorSetup", existing is null ? T($"Emulador para {platform}", $"Emulator for {platform}") : T("Editar emulador", "Edit emulator"), opener, 960, 0);
        column.AddThemeConstantOverride("separation", ui.Pi(22));
        var presets = RomPlatforms.Presets.Where(preset => preset.Platforms.Any(item => LibraryStoreKey(item) == LibraryStoreKey(platform))).ToArray();
        EmulatorPreset? chosen = null;
        var name = ui.Input("EmulatorName", existing?.Name ?? "");
        name.MaxLength = 80;
        var executable = ui.Input("EmulatorExecutable", existing?.Executable ?? "", T("Ruta del programa .exe", "Path of the .exe program"));
        var arguments = ui.Input("EmulatorArguments", existing?.Arguments ?? EmulatorStore.DefaultArguments);
        arguments.MaxLength = 1000;
        var chips = new List<Button>();
        if (existing is null)
        {
            var (group, flow) = ChipGroup(ui, T("Perfil", "Profile"), "EmulatorProfiles");
            column.AddChild(group);
            for (int index = 0; index <= presets.Length; index++)
            {
                var preset = index < presets.Length ? presets[index] : null;
                var chip = ui.Chip($"EmulatorProfile{preset?.Key ?? "Custom"}", preset?.Name ?? T("Personalizado", "Custom"), false);
                flow.AddChild(chip);
                chips.Add(chip);
            }
        }
        column.AddChild(ui.Field(T("Nombre", "Name"), name));
        var place = ui.Row(14);
        column.AddChild(place);
        var executableField = ui.Field(T("Programa del emulador", "Emulator program"), executable);
        SetWide(executableField);
        place.AddChild(executableField);
        var browse = ui.Button("EmulatorBrowse", T("Explorar…", "Browse…"), "folder", height: 56);
        browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        browse.Pressed += () => SelectPath(executable, GameSource.Windows, folder: false);
        place.AddChild(browse);
        column.AddChild(ui.Field(T("Argumentos", "Arguments"), arguments));
        var note = ui.Note("info", "", "EmulatorSetupNote");
        column.AddChild(note);
        var noteText = (Label)note.FindChild("EmulatorSetupNote", true, false);
        bool Mine(EmulatorPlatform item) => LibraryStoreKey(item.Platform) == LibraryStoreKey(platform);
        bool taken = _database.Emulators.ForPlatform(platform).Any(item => item.Id != existing?.Id);
        var usual = new PrismToggle(ui, "EmulatorDefault", T($"Predeterminado de {platform}", $"Default for {platform}"),
            T("Lo usan los juegos que no tienen uno propio.", "Used by the games without one of their own."), existing?.Platforms.Any(item => Mine(item) && item.IsDefault) ?? !taken, 72, 20, edge: ui.EdgeLow)
            { Visible = taken };
        column.AddChild(usual);
        var error_ = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "EmulatorStatus");
        error_.Visible = false;
        column.AddChild(error_);
        var footer = ui.Row(14);
        column.AddChild(footer);
        var cancel = ui.Back_("EmulatorCancel", T("Cancelar", "Cancel"));
        cancel.Pressed += window.Dialog.Hide;
        footer.AddChild(cancel);
        footer.AddChild(PrismUi.Spring());
        var save = ui.Button("EmulatorSave", T("Guardar emulador", "Save emulator"), "check", PrismButton.Main);
        footer.AddChild(save);
        SetFocusRows(chips.FirstOrDefault() ?? (Control)name, chips, [name], [executable, browse], [arguments], [usual], [cancel, save]);
        for (int index = 0; index < chips.Count; index++)
        {
            var (chip, preset) = (chips[index], index < presets.Length ? presets[index] : null);
            chip.Pressed += () => Pick(chip, preset);
        }
        if (chips.Count > 0)
            Pick(chips[0], presets.FirstOrDefault());
        else
            Explain();

        save.Pressed += () =>
        {
            // An emulator that exists keeps its other consoles; a ready-made profile brings the ones it plays.
            var platforms = (existing?.Platforms ?? []).Where(item => !Mine(item))
                .Concat((chosen?.Platforms ?? []).Where(item => LibraryStoreKey(item) != LibraryStoreKey(platform)).Select(item => new EmulatorPlatform(item, false)))
                .Append(new EmulatorPlatform(platform, usual.ButtonPressed)).ToArray();
            try
            {
                long id = _database.Emulators.Save(existing?.Id, new EmulatorDraft(name.Text, executable.Text, arguments.Text, platforms));
                window.Dialog.PopupHide += () => Callable.From(() => saved(id)).CallDeferred();
                window.Dialog.Hide();
            }
            catch (Exception error)
            {
                error_.Text = EmulatorProblem(error);
                error_.Visible = true;
            }
        };
        window.Dialog.SetMeta(PrismPageMeta, true);
        OpenFullScreenWindow(window.Dialog, chips.FirstOrDefault() ?? (Control)name);

        void Pick(Button chip, EmulatorPreset? preset)
        {
            foreach (var other in chips)
                ui.MarkChip(other, other == chip);
            chosen = preset;
            if (preset is not null)
                (name.Text, arguments.Text) = (FreeName(preset.Name), preset.Arguments);
            Explain();
        }

        // Two builds of the same emulator can live side by side: the second one gets a number.
        string FreeName(string wanted)
        {
            var used = _database.Emulators.List().Select(item => LibraryStoreKey(item.Name)).ToHashSet();
            string free = wanted;
            for (int number = 2; used.Contains(LibraryStoreKey(free)); number++)
                free = $"{wanted} {number}";
            return free;
        }

        void Explain() => noteText.Text = chosen is { } preset
            ? T($"Solo falta elegir su programa ({preset.Executable}) con «Explorar…».", $"Only its program ({preset.Executable}) is left to choose, with “Browse…”.")
            : T("{rom} es la ruta completa del juego, {romdir} su carpeta y {romname} su nombre sin extensión. Usa comillas para agrupar texto con espacios.",
                "{rom} is the game's full path, {romdir} its folder and {romname} its name without extension. Use quotes to group text with spaces.");
    }

    private string EmulatorProblem(Exception error)
    {
        if (error is not (FileNotFoundException or InvalidEmulatorException))
            GD.PushWarning($"Emulator not saved ({error.GetType().Name}).");
        return error switch
        {
            FileNotFoundException => T("No se encontró el ejecutable.", "The executable was not found."),
            InvalidEmulatorException { ParamName: "name" } => T("Escribe un nombre que no use otro emulador.", "Enter a name that no other emulator uses."),
            InvalidEmulatorException { ParamName: "executable" } => T("Elige un programa .exe de Windows con su ruta completa.", "Choose a Windows .exe program with its full path."),
            InvalidEmulatorException { ParamName: "arguments" } => T("Revisa los argumentos: cierra todas las comillas.", "Check the arguments: close every quote."),
            InvalidEmulatorException { ParamName: "platforms" } => T("Elige al menos una plataforma.", "Choose at least one platform."),
            _ => T("No se pudo guardar el emulador.", "Could not save the emulator.")
        };
    }
}
