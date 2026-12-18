using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    // The booklet, the full cover and the inside are no longer resources to choose (user's decisions, 2026-12-12): the
    // digital booklet prints the front cover, and the front and back tabs cut their side out of the full covers found.
    // Stored ones are still counted, shown and, for a full cover, split.
    private static readonly ResourceKind[] ResourceKinds = [.. Enum.GetValues<ResourceKind>().Where(kind => kind is not (ResourceKind.Booklet or ResourceKind.FullCover or ResourceKind.Interior))];

    private void ShowResources(LauncherProfile active, GameEntry game, Action returnToLibrary, ResourceKind? select = null)
    {
        // A page in the style of the game library (2026-12-18): the list on the left, the actions below.
        var page = BeginUniversalPage("GameResourcesPage", "image", T("Recursos del juego", "Game resources"), GameCaption(game), side: false);
        _back = returnToLibrary;
        Action reopen = () => ShowResources(active, game, returnToLibrary);
        Button Act(string text, string icon, Action run, bool primary = false) => PageButton(page, page.Actions, "", icon, text, run, primary);
        var resources = _database.Resources.List(game.Id);
        var usage = _database.Resources.Usage(gameId: game.Id);
        PageNote(page.Main, "GameResourcesUsage", FormatUsage(usage));
        var list = PageList(page, page.Main, "GameResourcesList", T("Recursos del juego", "Game resources"));
        foreach (var item in resources)
            list.AddItem($"{ResourceName(item.Kind)} · {item.Name} · {(item.Present ? FormatBytes(item.Bytes) : T("Ausente", "Missing"))}"
                + (item.Edited ? T(" · Editada", " · Edited") : ""));
        if (list.ItemCount > 0)
            list.Select(Math.Max(0, resources.ToList().FindIndex(resource => resource.Kind == select)));

        var add = Act(T("Añadir recurso", "Add resource"), "plus", () => ShowResourceImport(game, reopen), primary: true);
        Act(T("Añadir enlace HTTPS", "Add HTTPS link"), "download", () => ShowLinkDownload(active, game, reopen));
        var status = PageNote(page.Main, "GameResourcesStatus");
        var commons = Act(T("Buscar imágenes en Commons", "Find images on Commons"), "search", () => { });
        commons.Pressed += () => ShowCommonsArtwork(active, game, commons, status);
        if (game.SteamAppId is { } appId)
        {
            var artworkRegion = Act(T("Región del arte de este juego", "Artwork region for this game"), "globe", () => { });
            artworkRegion.Pressed += () => ShowArtworkRegion(game, artworkRegion);
            var steamArt = Act(T("Buscar arte local de Steam", "Find local Steam artwork"), "controller", () => { });
            steamArt.Pressed += () => ShowSteamArtwork(active, game, appId, resources, steamArt, reopen, status);
        }
        var edit = Act(T("Editar imagen", "Edit image"), "edit", () => { });
        var split = Act(T("Dividir carátula", "Split cover"), "layers", () => { });
        var restore = Act(T("Restaurar original", "Restore original"), "back", () => { });
        var sourcePage = Act(T("Abrir fuente de Commons", "Open Commons source"), "globe", () => { });
        edit.Pressed += () =>
        {
            if (Selected() is not { CanEdit: true } item)
                return;
            try
            {
                if (_database.Resources.ReadImageForEdit(game.Id, item.Kind, item.Slot) is { } image)
                    ShowImageEditor(game, item, image, edit, reopen, status);
                else
                    status.Text = T("La imagen ya no está disponible.", "The image is no longer available.");
            }
            catch (Exception error) { ImageError(error); }
        };
        split.Pressed += () =>
        {
            if (Selected() is not { Kind: ResourceKind.FullCover, CanEdit: true } item)
                return;
            try
            {
                if (_database.Resources.ReadImageForEdit(game.Id, item.Kind, item.Slot) is { } image)
                    ShowCoverSplit(game, image, split, () => ShowResources(active, game, returnToLibrary, item.Kind), status,
                        resources.Any(resource => resource.Kind is ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine));
                else
                    status.Text = T("La carátula ya no está disponible.", "The cover is no longer available.");
            }
            catch (Exception error) { ImageError(error); }
        };
        restore.Pressed += () =>
        {
            if (Selected() is not { Edited: true } item)
                return;
            try
            {
                if (_database.Resources.ReadImageForEdit(game.Id, item.Kind, item.Slot) is not { } image)
                {
                    status.Text = T("La imagen original no está disponible.", "The original image is unavailable.");
                    return;
                }
                ConfirmDataChange(T("¿Restaurar imagen original?", "Restore the original image?"),
                    T("La edición aplicada se quitará de este recurso.", "The applied edit will be removed from this resource."),
                    T("Restaurar", "Restore"), () =>
                    {
                        try
                        {
                            if (_database.Resources.RestoreOriginalImage(game.Id, item.Kind, item.Slot, image))
                                reopen();
                            else
                                status.Text = T("El original falta o el recurso cambió.", "The original is missing or the resource changed.");
                        }
                        catch (Exception error) { ImageError(error); }
                    });
            }
            catch (Exception error) { ImageError(error); }
        };
        sourcePage.Pressed += () =>
        {
            if (Selected()?.CommonsPage is { } source && Uri.TryCreate(source, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
                && uri.IdnHost == "commons.wikimedia.org" && uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.Ordinal))
                OS.ShellOpen(uri.AbsoluteUri);
        };
        list.ItemSelected += _ => RefreshImageActions();
        RefreshImageActions();
        var remove = Act(T("Quitar recurso", "Remove resource"), "trash", () =>
        {
            int[] selected = list.GetSelectedItems();
            if (selected.Length == 0)
                return;
            GameResource item = resources[selected[0]];
            ConfirmDataChange(T("¿Quitar recurso?", "Remove resource?"),
                T("El archivo se conservará si otro recurso usa el mismo contenido.",
                    "The file is kept while another resource uses the same content."),
                T("Quitar", "Remove"), () =>
                {
                    try
                    {
                        _database.Resources.Remove(game.Id, item.Kind, item.Slot);
                        reopen();
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Resource removal failed ({error.GetType().Name}).");
                        status.Text = T("No se pudo quitar el recurso.", "Could not remove the resource.");
                    }
                });
        });
        remove.Disabled = list.ItemCount == 0;
        Act(T("Volver", "Back"), "back", returnToLibrary);
        (list.ItemCount > 0 ? (Control)list : add).GrabFocus();

        GameResource? Selected()
        {
            int[] selected = list.GetSelectedItems();
            return selected.Length == 0 ? null : resources[selected[0]];
        }

        void RefreshImageActions()
        {
            var item = Selected();
            edit.Disabled = item is not { CanEdit: true };
            split.Visible = item?.Kind == ResourceKind.FullCover;
            split.Disabled = item is not { CanEdit: true };
            restore.Disabled = item is not { Edited: true, CanEdit: true };
            sourcePage.Visible = item?.CommonsPage is not null;
        }

        void ImageError(Exception error)
        {
            GD.PushWarning($"Resource image unavailable ({error.GetType().Name}).");
            status.Text = T("No se pudo abrir o actualizar la imagen.", "Could not open or update the image.");
        }
    }

    /// <summary>A picker of a library page with its caption above (the type of a resource).</summary>
    private OptionButton PagePicker(UniversalPage page, Container parent, string name, string caption, IEnumerable<string> values)
    {
        parent.AddChild(new Label { Text = caption, ThemeTypeVariation = "UniversalCaption" });
        var picker = new OptionButton
        {
            Name = name, AccessibilityName = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, page.Px(42))
        };
        foreach (string value in values)
            picker.AddItem(value);
        parent.AddChild(picker);
        return picker;
    }

    /// <summary>
    /// A local file as a resource of the game, in a page of the game library (2026-12-18): the type, the file with
    /// «Explorar…», a note on what it replaces, and Save. The card on the right says where the game is.
    /// </summary>
    private void ShowResourceImport(GameEntry game, Action returnToResources)
    {
        var page = BeginUniversalPage("ResourceImport", "image", T("Añadir recurso local", "Add local resource"), GameCaption(game));
        _back = returnToResources;
        var kind = PagePicker(page, page.Main, "ResourceImportKind", T("Tipo", "Type"), ResourceKinds.Select(ResourceName));
        page.Main.AddChild(new Label { Text = T("Archivo", "File"), ThemeTypeVariation = "UniversalCaption" });
        var fileRow = new HBoxContainer();
        fileRow.AddThemeConstantOverride("separation", page.Px(10));
        page.Main.AddChild(fileRow);
        var fieldBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fileRow.AddChild(fieldBox);
        var location = PageField(page, fieldBox, "ResourceImportFile", T("Ruta del archivo", "File path"), icon: null);
        var browse = PageButton(page, fileRow, "ResourceImportBrowse", "folder", T("Explorar…", "Browse…"), () => { });
        browse.Pressed += () => SelectPath(location, GameSource.Rom, false);
        var status = PageNote(page.Main, "ResourceImportStatus", T("Un recurso nuevo del mismo tipo reemplaza al anterior, salvo capturas y discos.",
            "A new resource replaces the previous item of that type, except screenshots and discs."));
        PageSection(page, page.Side, T("Recursos del juego", "Game resources"));
        PageNote(page.Side, "ResourceImportHelp", T("Portadas, logotipos, fondos, discos, manuales y más. El archivo se copia en los datos de PRISM; el original no se toca.",
            "Covers, logos, backgrounds, discs, manuals and more. The file is copied into PRISM's data; the original is not touched."));
        Button submit = null!, back = null!;
        submit = PageButton(page, page.Actions, "ResourceImportSave", "check", T("Guardar recurso", "Save resource"), async () =>
        {
            string file = location.Text.Trim();
            ResourceKind selected = ResourceKinds[kind.Selected];
            submit.Disabled = back.Disabled = browse.Disabled = true;
            _back = null;
            status.Text = T("Guardando…", "Saving…");
            try
            {
                await Task.Run(() => _database.Resources.Import(game.Id, selected, file));
                returnToResources();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Resource import failed ({error.GetType().Name}).");
                status.Text = T("No se pudo copiar el recurso. Revisa el tipo de archivo, su ruta y el espacio disponible.",
                    "Could not copy the resource. Check its file type, path and available space.");
                submit.Disabled = back.Disabled = browse.Disabled = false;
                _back = returnToResources;
            }
        }, primary: true);
        back = PageButton(page, page.Actions, "ResourceImportBack", "back", T("Volver", "Back"), returnToResources);
        kind.GrabFocus();
    }

    /// <summary>R14: what each content type occupies, in the fixed order of the chart (colour follows the type, never its size).</summary>
    private sealed record StorageSlice(string Name, long Bytes, int Files);

    private void ShowStorage(LauncherProfile active)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "StorageScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        _back = () => ReturnToLauncher(active);

        var margin = new MarginContainer { Name = "StorageMargin", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 34), ("bottom", 60) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        browser.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(12));
        margin.AddChild(column);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", Px(14));
        column.AddChild(top);
        var heading = new Label { Name = "StorageHeading", Text = T("Almacenamiento", "Storage"), ThemeTypeVariation = "UniversalHeader" };
        heading.AddThemeFontSizeOverride("font_size", Px(32));
        top.AddChild(heading);
        var total = new Label
        {
            Name = "StorageTotal", ThemeTypeVariation = "UniversalCaption", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center, Text = T("Calculando…", "Calculating…")
        };
        top.AddChild(total);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(40));
        column.AddChild(body);
        var left = new VBoxContainer { Name = "StorageOverview", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.1f };
        left.AddThemeConstantOverride("separation", Px(10));
        body.AddChild(left);
        var right = new VBoxContainer { Name = "StorageDetails", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", Px(10));
        body.AddChild(right);

        Label Section(Container parent, string text)
        {
            var label = new Label { Text = text, ThemeTypeVariation = "UniversalHeader" };
            label.AddThemeFontSizeOverride("font_size", Px(20));
            parent.AddChild(label);
            return label;
        }
        Section(left, T("Distribución por tipo de contenido", "Breakdown by content type"));
        var chartHost = new VBoxContainer { Name = "StorageChart" };
        left.AddChild(chartHost);
        var actions = new VBoxContainer { Name = "StorageActions" };
        actions.AddThemeConstantOverride("separation", Px(6));
        left.AddChild(actions);

        // ---- Right: the resources that take most space, with filters ----
        Section(right, T("Recursos que más ocupan", "Largest resources"));
        var filters = new HFlowContainer();
        filters.AddThemeConstantOverride("h_separation", Px(10));
        right.AddChild(filters);
        string[] platforms = _library.ListPlatforms().ToArray();
        OptionButton Picker(string name, string caption, string[] items)
        {
            var picker = new OptionButton { Name = name, TooltipText = caption, AccessibilityName = caption, CustomMinimumSize = new Vector2(Px(220), Px(40)) };
            foreach (string item in items)
                picker.AddItem(item);
            filters.AddChild(picker);
            return picker;
        }
        var platform = Picker("StoragePlatform", T("Plataforma", "Platform"), [T("Todas las plataformas", "All platforms"), .. platforms]);
        var kind = Picker("StorageKind", T("Tipo de recurso", "Resource type"), [T("Todos los tipos", "All types"), .. ResourceKinds.Select(ResourceName)]);
        var status = new Label { Name = "StorageFilterUsage", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(status);
        var largest = new ItemList
        {
            Name = "StorageLargest", AccessibilityName = T("Recursos que más ocupan", "Largest resources"), SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, Px(240)), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        right.AddChild(largest);
        right.AddChild(new Label
        {
            Text = T("Cada archivo se cuenta una vez. Confirmar abre los recursos del juego.",
                "Each file is counted once. Confirm opens the game's resources."),
            ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        IReadOnlyList<LargeResource> shownLargest = [];
        largest.ItemActivated += index =>
        {
            if (index < 0 || index >= shownLargest.Count)
                return;
            var item = shownLargest[(int)index];
            if (_library.ListAll(active.Id).FirstOrDefault(game => game.Id == item.GameId) is not { } game)
                return;
            ShowMetadata(active, game, () => ShowStorage(active));
            _detailsSelectTab?.Invoke("Resources");
        };

        // ---- Existing maintenance, kept ----
        var cacheStatus = new Label { Name = "PresentationCacheUsage", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        actions.AddChild(cacheStatus);
        var note = new Label { Name = "StorageNote", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        actions.AddChild(note);
        Button Action(string name, string icon, string text)
        {
            var button = new Button { Name = name, Text = text, Icon = UniversalIcons.Get(icon, Px(20)), Alignment = HorizontalAlignment.Left };
            actions.AddChild(button);
            return button;
        }
        int request = 0;
        var clean = Action("StorageClean", "trash", T("Limpiar recursos sin referencias", "Clean up unreferenced resources"));
        clean.Pressed += () =>
            ConfirmDataChange(T("¿Limpiar recursos?", "Clean up resources?"),
                T("Se borrarán los archivos administrados que ya no estén asociados a ningún juego.",
                    "Managed files that are no longer associated with any game will be deleted."),
                T("Limpiar", "Clean up"), () =>
                {
                    try
                    {
                        var freed = _database.Resources.Prune();
                        GD.Print($"Resource cleanup: {freed.Files} files, {freed.Bytes} bytes.");
                        _ = RefreshStorage(T($"Recuperado: {FormatBytes(freed.Bytes)}.", $"Recovered: {FormatBytes(freed.Bytes)}."));
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Resource cleanup failed ({error.GetType().Name}).");
                        note.Text = T("No se pudo completar la limpieza.", "Could not complete the cleanup.");
                    }
                });
        var clearCache = Action("StorageClearCache", "refresh", T("Limpiar caché de presentación", "Clear presentation cache"));
        clearCache.Pressed += () =>
            ConfirmDataChange(T("¿Limpiar caché de presentación?", "Clear presentation cache?"),
                T("Se borrarán las copias temporales que se generan al mostrar imágenes.", "Temporary copies generated when displaying images will be deleted."),
                T("Limpiar", "Clean up"), () => _ = RefreshCache(clear: true));
        var optimize = Action("StorageOptimize", "storage", T("Optimizar recursos guardados", "Optimize stored resources"));
        var portable = new CheckButton
        {
            Name = "PreferPortableCompression", Text = T("Preferir compresión portátil", "Prefer portable compression"),
            ButtonPressed = _database.Resources.PreferPortableCompression
        };
        actions.AddChild(portable);
        portable.Toggled += enabled =>
        {
            try { _database.Resources.PreferPortableCompression = enabled; }
            catch (Exception error)
            {
                GD.PushWarning($"Storage preference unavailable ({error.GetType().Name}).");
                portable.SetPressedNoSignal(!enabled);
                note.Text = T("No se pudo guardar la preferencia.", "Could not save the preference.");
            }
        };
        optimize.Pressed += async () =>
        {
            optimize.Disabled = true;
            portable.Disabled = true;
            note.Text = T("Comprobando recursos guardados…", "Checking stored resources…");
            try
            {
                var optimized = await Task.Run(() => _database.Resources.OptimizeStoredResources());
                if (IsInstanceValid(optimize) && optimize.IsInsideTree())
                    await RefreshStorage(T($"Archivos optimizados: {optimized.Files} · Ahorro: {FormatBytes(optimized.Bytes)}.",
                        $"Files optimized: {optimized.Files} · Saved: {FormatBytes(optimized.Bytes)}."));
            }
            catch (Exception error)
            {
                GD.PushWarning($"Stored resource optimization unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(note) && note.IsInsideTree())
                    note.Text = T("No se pudo completar la optimización.", "Could not complete optimization.");
            }
            finally
            {
                if (IsInstanceValid(optimize) && optimize.IsInsideTree())
                    optimize.Disabled = portable.Disabled = false;
            }
        };
        var back = Action("StorageBack", "back", T("Volver", "Back"));
        back.Pressed += () => ReturnToLauncher(active);
        platform.ItemSelected += index => { _ = RefreshStorage(); };
        kind.ItemSelected += index => { _ = RefreshStorage(); };
        _ = RefreshStorage();
        _ = RefreshCache();
        _ = RefreshOverview();
        clean.GrabFocus();

        async Task RefreshOverview()
        {
            try
            {
                string data = _dataDirectory;
                var (slices, kinds) = await Task.Run(() =>
                {
                    var byKind = _database.Resources.UsageByKind();
                    StorageSlice Group(string name, params ResourceKind[] members)
                    {
                        var parts = byKind.Where(item => members.Contains(item.Kind)).ToArray();
                        return new StorageSlice(name, parts.Sum(item => item.Bytes), parts.Sum(item => item.Files));
                    }
                    var (cacheFiles, cacheBytes) = FolderSize(Path.Combine(data, "cache"));
                    var (presentationFiles, presentationBytes) = FolderSize(Path.Combine(data, "cache", "presentation-v1"));
                    var (musicFiles, musicBytes) = FolderSize(Path.Combine(data, "music-downloads"));
                    var (videoFiles, videoBytes) = FolderSize(Path.Combine(data, "video-downloads"));
                    StorageSlice[] list =
                    [
                        Group(T("Carátulas y cajas", "Covers and boxes"), ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine,
                            ResourceKind.Interior, ResourceKind.FullCover),
                        Group(T("Discos y manuales", "Discs and manuals"), ResourceKind.Disc, ResourceKind.Manual, ResourceKind.Booklet),
                        Group(T("Imágenes de las interfaces", "Interface images"), ResourceKind.Icon, ResourceKind.Logo, ResourceKind.Card,
                            ResourceKind.Background, ResourceKind.Screenshot),
                        Group(T("Música de los juegos", "Game music"), ResourceKind.Music),
                        new(T("Música descargada", "Downloaded music"), musicBytes, musicFiles),
                        new(T("Vídeos descargados", "Downloaded videos"), videoBytes, videoFiles),
                        new(T("Caché de presentación", "Presentation cache"), presentationBytes, presentationFiles),
                        new(T("Otras cachés", "Other caches"), Math.Max(0, cacheBytes - presentationBytes), Math.Max(0, cacheFiles - presentationFiles))
                    ];
                    return (list, byKind);
                });
                if (!IsInstanceValid(chartHost) || !chartHost.IsInsideTree())
                    return;
                foreach (Node child in chartHost.GetChildren())
                    child.QueueFree();
                long sum = slices.Sum(slice => slice.Bytes);
                total.Text = T($"{FormatBytes(sum)} en total", $"{FormatBytes(sum)} in total");
                chartHost.AddChild(new UniversalChart(UniversalChart.ChartForm.Stack, slices.Select(slice => new UniversalChart.Entry(slice.Name, slice.Bytes,
                    FormatBytes(slice.Bytes), slice.Files == 1 ? T("1 archivo", "1 file") : T($"{slice.Files} archivos", $"{slice.Files} files"))).ToArray(), unit)
                {
                    Name = "StorageBreakdown"
                });
            }
            catch (Exception error)
            {
                GD.PushWarning($"Storage overview unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(total) && total.IsInsideTree())
                    total.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
            }
        }

        async Task RefreshCache(bool clear = false)
        {
            clearCache.Disabled = true;
            try
            {
                var cache = _database.Presentation;
                var usage = await Task.Run(() =>
                {
                    if (clear)
                        cache.Clear();
                    return cache.Inspect();
                });
                if (!IsInstanceValid(cacheStatus) || !cacheStatus.IsInsideTree())
                    return;
                cacheStatus.Text = T($"Caché de presentación · {usage.Files} · {FormatBytes(usage.Bytes)}",
                    $"Presentation cache · {usage.Files} · {FormatBytes(usage.Bytes)}");
                if (clear)
                    _ = RefreshOverview();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Presentation cache maintenance unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(cacheStatus) && cacheStatus.IsInsideTree())
                    cacheStatus.Text = T("No se pudo acceder a la caché de presentación.", "Could not access the presentation cache.");
            }
            finally
            {
                if (IsInstanceValid(clearCache) && clearCache.IsInsideTree())
                    clearCache.Disabled = false;
            }
        }

        async Task RefreshStorage(string message = "")
        {
            int current = ++request;
            string? filterPlatform = platform.Selected > 0 ? platforms[platform.Selected - 1] : null;
            ResourceKind? filterKind = kind.Selected > 0 ? ResourceKinds[kind.Selected - 1] : null;
            status.Text = T("Calculando…", "Calculating…");
            clean.Disabled = true;
            if (message.Length > 0)
                note.Text = message;
            try
            {
                var (usage, found) = await Task.Run(() => (_database.Resources.Usage(platform: filterPlatform, kind: filterKind),
                    _database.Resources.Largest(400)));
                if (!IsInstanceValid(status) || !status.IsInsideTree() || current != request)
                    return;
                status.Text = FormatUsage(usage);
                clean.Disabled = false;
                string? key = filterPlatform?.Trim().Normalize().ToUpperInvariant();
                shownLargest = found.Where(item => (key is null || item.Platform.Trim().Normalize().ToUpperInvariant() == key)
                    && (filterKind is null || item.Kind == filterKind)).Take(30).ToArray();
                largest.Clear();
                foreach (var item in shownLargest)
                {
                    string shared = item.Games > 1 ? T($" · compartido por {item.Games} juegos", $" · shared by {item.Games} games") : "";
                    int index = largest.AddItem($"{FormatBytes(item.Bytes)} · {item.Game} · {ResourceName(item.Kind)} · {item.Platform}{shared}");
                    largest.SetItemTooltip(index, largest.GetItemText(index));
                }
                if (shownLargest.Count == 0)
                    largest.AddItem(T("No hay recursos guardados con estos filtros.", "No stored resources with these filters."), selectable: false);
                if (message.Length > 0)
                    _ = RefreshOverview();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Storage calculation failed ({error.GetType().Name}).");
                if (IsInstanceValid(status) && status.IsInsideTree() && current == request)
                {
                    status.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
                    clean.Disabled = false;
                }
            }
        }
    }

    /// <summary>Files and bytes under a folder, without following links.</summary>
    private static (int Files, long Bytes) FolderSize(string folder)
    {
        int files = 0;
        long bytes = 0;
        if (!Directory.Exists(folder))
            return (0, 0);
        var pending = new Stack<DirectoryInfo>([new DirectoryInfo(folder)]);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            try
            {
                foreach (var entry in directory.EnumerateFileSystemInfos())
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;
                    if (entry is DirectoryInfo child)
                        pending.Push(child);
                    else if (entry is FileInfo file)
                    {
                        files++;
                        bytes += file.Length;
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return (files, bytes);
    }

    private void ShowResourcePreferences(LauncherProfile? profile, LauncherInterface interfaces,
        ResourcePreferences initial, Action<ResourcePreferences> save, Button opener)
    {
        var (dialog, content, apply, cancel) = CreatePreferencesDialog("ResourcePreferencesDialog",
            T("Recursos y descargas", "Resources and downloads"), opener);
        var mode = new OptionButton();
        mode.AddItem(T("Bajo demanda", "On demand"));
        mode.AddItem(T("Descarga anticipada", "Prefetch"));
        mode.Select((int)initial.Mode);
        content.AddChild(new Label { Text = T("Modo de descarga", "Download mode") });
        content.AddChild(mode);
        content.AddChild(new Label { Text = T("Tipos para las interfaces elegidas", "Types for selected interfaces") });
        var grid = new GridContainer { Columns = 2 };
        content.AddChild(grid);
        CheckBox[] types = ResourceKinds.Select(kind => new CheckBox
        {
            Text = ResourceName(kind),
            ButtonPressed = initial.Includes(kind),
            Disabled = !ResourceStore.Uses(interfaces, kind),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        }).ToArray();
        var summary = new Label { Name = "LocalStorageEstimate", Text = T("Calculando espacio local…", "Calculating local storage…"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var queue = new Label { Name = "QueuedDownloadsEstimate", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        int estimate = 0;
        foreach (var type in types)
        {
            grid.AddChild(type);
            type.Toggled += enabled => { _ = RefreshEstimate(); };
        }
        content.AddChild(summary);
        content.AddChild(queue);
        apply.Pressed += () =>
        {
            save(Read());
            dialog.Hide();
        };
        SetPreferencesFocus(apply, cancel, [mode, .. types]);
        OpenPreferencesDialog(dialog, new Vector2I(610, 475), mode);
        _ = RefreshEstimate();

        ResourcePreferences Read()
        {
            int mask = 0;
            for (int index = 0; index < ResourceKinds.Length; index++)
            {
                if (types[index].ButtonPressed)
                    mask |= ResourcePreferences.Bit(ResourceKinds[index]);
            }
            return new ResourcePreferences(mask, (ResourceDownloadMode)mode.Selected);
        }

        async Task RefreshEstimate()
        {
            int current = ++estimate;
            ResourcePreferences draft = Read();
            try
            {
                var (usage, remaining, unknown, count) = await Task.Run(() =>
                {
                    var usage = _database.Resources.Usage(interfaces, preferences: draft);
                    var pending = profile is null ? [] : _database.Downloads.List(profile)
                        .Where(item => draft.Allows(interfaces, item.Kind)).ToArray();
                    long remaining = pending.Sum(item => Math.Max(0, (item.TotalBytes ?? 0) - item.ReceivedBytes));
                    return (usage, remaining, pending.Count(item => item.TotalBytes is null), pending.Length);
                });
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                {
                    summary.Text = T($"Espacio local: {FormatUsage(usage)}", $"Local storage: {FormatUsage(usage)}");
                    queue.Text = count == 0 ? T("Sin descargas en cola para esta selección.", "No queued downloads for this selection.")
                        : T($"Cola: {FormatBytes(remaining)} pendientes de tamaño conocido · Sin tamaño: {unknown}",
                            $"Queue: {FormatBytes(remaining)} remaining of known size · Unknown size: {unknown}");
                }
            }
            catch (Exception error)
            {
                GD.PushWarning($"Setup storage estimate failed ({error.GetType().Name}).");
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                {
                    summary.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
                    queue.Text = "";
                }
            }
        }
    }

    /// <summary>A small centred confirmation in the universal style (R12: no longer a Godot dialog, P-R2-02).</summary>
    private void ConfirmDisabledResources(Action<bool> save, Button opener)
    {
        var window = CreateUniversalWindow("DisabledResourcesConfirm", T("Recursos desactivados", "Disabled resources"), opener);
        window.Body.AddChild(new Label
        {
            Name = "ConfirmMessage",
            Text = T("Puedes conservar los archivos o quitar solo las asociaciones que ningún perfil siga usando.",
                "Keep the files or remove only the associations that no profile still uses."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var keep = window.Apply;
        keep.Text = T("Conservar", "Keep");
        window.Cancel.Text = T("Volver", "Back");
        var remove = new Button { Name = "RemoveUnshared", Text = T("Quitar los no compartidos", "Remove unshared") };
        remove.AddThemeColorOverride("font_color", new Color("#ff8a80"));
        window.Actions.AddChild(remove);
        window.Actions.MoveChild(remove, 0);
        keep.Pressed += () =>
        {
            window.Dialog.Hide();
            save(false);
        };
        remove.Pressed += () =>
        {
            window.Dialog.Hide();
            save(true);
        };
        SetFocusCycle([keep, remove, window.Cancel]);
        foreach (var (button, left, right) in new[] { (remove, keep, window.Cancel), (window.Cancel, remove, keep), (keep, window.Cancel, remove) })
        {
            button.FocusNeighborLeft = button.GetPathTo(left);
            button.FocusNeighborRight = button.GetPathTo(right);
        }
        OpenPreferencesDialog(window.Dialog, new Vector2I(600, 220), keep);
    }

    private string FormatUsage(ResourceUsage usage)
    {
        string present = usage.UniqueFiles == 1 ? T("1 archivo único", "1 unique file")
            : T($"{usage.UniqueFiles} archivos únicos", $"{usage.UniqueFiles} unique files");
        string missing = usage.MissingFiles == 1 ? T("1 archivo ausente", "1 missing file")
            : T($"{usage.MissingFiles} archivos ausentes", $"{usage.MissingFiles} missing files");
        string occupied = FormatBytes(usage.Bytes - usage.CompressionSavings);
        if (usage.CompressionSavings > 0)
        {
            string saved = FormatBytes(usage.CompressionSavings);
            occupied = T($"{occupied} en disco ({saved} ahorrados)", $"{occupied} on disk ({saved} saved)");
        }
        return $"{occupied} · {present} · {missing}";
    }

    private static string FormatBytes(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1048576 => $"{bytes / 1024d:0.##} KiB",
        < 1073741824 => $"{bytes / 1048576d:0.##} MiB",
        _ => $"{bytes / 1073741824d:0.##} GiB"
    };

    private string ResourceName(ResourceKind kind) => kind switch
    {
        ResourceKind.Icon => T("Icono", "Icon"), ResourceKind.Logo => "Logo",
        ResourceKind.Card => T("Tarjeta", "Card"), ResourceKind.Background => T("Fondo", "Background"),
        ResourceKind.Screenshot => T("Captura", "Screenshot"), ResourceKind.Music => T("Música", "Music"),
        ResourceKind.FrontCover => T("Portada", "Front cover"), ResourceKind.BackCover => T("Contraportada", "Back cover"),
        ResourceKind.Spine => T("Lomo", "Spine"), ResourceKind.Interior => "Interior",
        ResourceKind.FullCover => T("Carátula completa", "Full cover"), ResourceKind.Disc => T("Disco o cartucho", "Disc or cartridge"),
        ResourceKind.Manual => "Manual", ResourceKind.Booklet => T("Folleto", "Booklet"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
