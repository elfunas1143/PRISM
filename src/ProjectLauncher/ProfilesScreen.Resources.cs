using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private static readonly ResourceKind[] ResourceKinds = Enum.GetValues<ResourceKind>();

    private void ShowResources(LauncherProfile active, GameEntry game, Action returnToLibrary, ResourceKind? select = null)
    {
        ClearScreen();
        _back = returnToLibrary;
        Action reopen = () => ShowResources(active, game, returnToLibrary);
        AddHeading(T("Recursos del juego", "Game resources"));
        _content.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var resources = _database.Resources.List(game.Id);
        var usage = _database.Resources.Usage(gameId: game.Id);
        _content.AddChild(new Label { Text = FormatUsage(usage) });
        var list = new ItemList { AccessibilityName = T("Recursos del juego", "Game resources"), CustomMinimumSize = new Vector2(0, 190) };
        foreach (var item in resources)
            list.AddItem($"{ResourceName(item.Kind)} · {item.Name} · {(item.Present ? FormatBytes(item.Bytes) : T("Ausente", "Missing"))}"
                + (item.Edited ? T(" · Editada", " · Edited") : ""));
        _content.AddChild(list);
        if (list.ItemCount > 0)
            list.Select(Math.Max(0, resources.ToList().FindIndex(resource => resource.Kind == select)));

        var add = AddButton(T("Añadir recurso", "Add resource"), () => ShowResourceImport(game, reopen));
        AddButton(T("Añadir enlace HTTPS", "Add HTTPS link"), () => ShowLinkDownload(active, game, reopen));
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var commons = new Button { Text = T("Buscar imágenes en Commons", "Find images on Commons") };
        _content.AddChild(commons);
        commons.Pressed += () => ShowCommonsArtwork(active, game, commons, status);
        if (game.SteamAppId is { } appId)
        {
            var artworkRegion = new Button { Text = T("Región del arte de este juego", "Artwork region for this game") };
            _content.AddChild(artworkRegion);
            artworkRegion.Pressed += () => ShowArtworkRegion(game, artworkRegion);
            var steamArt = new Button { Text = T("Buscar arte local de Steam", "Find local Steam artwork") };
            _content.AddChild(steamArt);
            steamArt.Pressed += () => ShowSteamArtwork(active, game, appId, resources, steamArt, reopen, status);
        }
        var edit = new Button { Text = T("Editar imagen", "Edit image") };
        var split = new Button { Text = T("Dividir carátula", "Split cover") };
        var restore = new Button { Text = T("Restaurar original", "Restore original") };
        var sourcePage = new Button { Text = T("Abrir fuente de Commons", "Open Commons source") };
        _content.AddChild(edit);
        _content.AddChild(split);
        _content.AddChild(restore);
        _content.AddChild(sourcePage);
        _content.AddChild(status);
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
        var remove = AddButton(T("Quitar recurso", "Remove resource"), () =>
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
                        _content.AddChild(new Label { Text = T("No se pudo quitar el recurso.", "Could not remove the resource.") });
                    }
                });
        });
        remove.Disabled = list.ItemCount == 0;
        AddButton(T("Volver a la biblioteca", "Back to library"), returnToLibrary);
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

    private void ShowResourceImport(GameEntry game, Action returnToResources)
    {
        ClearScreen();
        _back = returnToResources;
        AddHeading(T("Añadir recurso local", "Add local resource"));
        var kind = AddOptions(T("Tipo", "Type"), ResourceKinds.Select(ResourceName).ToArray());
        var location = AddTextField(T("Archivo", "File"));
        var browse = AddButton(T("Explorar…", "Browse…"), () => SelectPath(location, GameSource.Rom, false));
        var status = new Label
        {
            Text = T("Un recurso nuevo del mismo tipo reemplaza al anterior, salvo capturas y discos.",
                     "A new resource replaces the previous item of that type, except screenshots and discs."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _content.AddChild(status);
        var submit = new Button { Text = T("Guardar recurso", "Save resource") };
        _content.AddChild(submit);
        var back = AddButton(T("Volver", "Back"), returnToResources);
        submit.Pressed += async () =>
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
        };
        kind.GrabFocus();
    }

    private void ShowStorage(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ReturnToLauncher(active);
        AddHeading(T("Almacenamiento de recursos", "Resource storage"));
        string[] platforms = _library.ListPlatforms().ToArray();
        var platform = AddOptions(T("Plataforma", "Platform"), [T("Todas", "All"), .. platforms]);
        var kind = AddOptions(T("Tipo de recurso", "Resource type"), [T("Todos", "All"), .. ResourceKinds.Select(ResourceName)]);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var cacheStatus = new Label { Name = "PresentationCacheUsage", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(cacheStatus);
        _content.AddChild(new Label
        {
            Text = T("Cada archivo se cuenta una vez dentro del filtro seleccionado.",
                "Each file is counted once within the selected filters."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        int request = 0;
        var clean = new Button { Text = T("Limpiar recursos sin referencias", "Clean up unreferenced resources") };
        _content.AddChild(clean);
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
                        status.Text = T("No se pudo completar la limpieza.", "Could not complete the cleanup.");
                    }
                });
        var clearCache = new Button { Text = T("Limpiar caché de presentación", "Clear presentation cache") };
        _content.AddChild(clearCache);
        clearCache.Pressed += () =>
            ConfirmDataChange(T("¿Limpiar caché de presentación?", "Clear presentation cache?"),
                T("Se borrarán las copias temporales que se generan al mostrar imágenes.", "Temporary copies generated when displaying images will be deleted."),
                T("Limpiar", "Clean up"), () => _ = RefreshCache(clear: true));
        var portable = new CheckButton
        {
            Name = "PreferPortableCompression", Text = T("Preferir compresión portátil", "Prefer portable compression"),
            ButtonPressed = _database.Resources.PreferPortableCompression
        };
        _content.AddChild(portable);
        portable.Toggled += enabled =>
        {
            try { _database.Resources.PreferPortableCompression = enabled; }
            catch (Exception error)
            {
                GD.PushWarning($"Storage preference unavailable ({error.GetType().Name}).");
                portable.SetPressedNoSignal(!enabled);
                status.Text = T("No se pudo guardar la preferencia.", "Could not save the preference.");
            }
        };
        var optimize = new Button { Text = T("Optimizar recursos guardados", "Optimize stored resources") };
        _content.AddChild(optimize);
        optimize.Pressed += async () =>
        {
            optimize.Disabled = true;
            portable.Disabled = true;
            status.Text = T("Comprobando recursos guardados…", "Checking stored resources…");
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
                if (IsInstanceValid(status) && status.IsInsideTree())
                    status.Text = T("No se pudo completar la optimización.", "Could not complete optimization.");
            }
            finally
            {
                if (IsInstanceValid(optimize) && optimize.IsInsideTree())
                    optimize.Disabled = portable.Disabled = false;
            }
        };
        AddButton(T("Volver", "Back"), () => ReturnToLauncher(active));
        platform.ItemSelected += index => { _ = RefreshStorage(); };
        kind.ItemSelected += index => { _ = RefreshStorage(); };
        _ = RefreshStorage();
        _ = RefreshCache();
        platform.GrabFocus();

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

        async Task RefreshStorage(string note = "")
        {
            int current = ++request;
            string? filterPlatform = platform.Selected > 0 ? platforms[platform.Selected - 1] : null;
            ResourceKind? filterKind = kind.Selected > 0 ? ResourceKinds[kind.Selected - 1] : null;
            status.Text = T("Calculando…", "Calculating…");
            clean.Disabled = true;
            try
            {
                ResourceUsage usage = await Task.Run(() => _database.Resources.Usage(platform: filterPlatform, kind: filterKind));
                if (IsInstanceValid(status) && status.IsInsideTree() && current == request)
                {
                    status.Text = $"{FormatUsage(usage)} {note}".TrimEnd();
                    clean.Disabled = false;
                }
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

    private void ConfirmDisabledResources(Action<bool> save, Button opener)
    {
        var dialog = new ConfirmationDialog
        {
            Title = T("Recursos desactivados", "Disabled resources"),
            DialogText = T("Puedes conservar los archivos o quitar solo las asociaciones que ningún perfil siga usando.",
                "Keep the files or remove only the associations that no profile still uses."),
            DialogAutowrap = true, OkButtonText = T("Conservar", "Keep"), CancelButtonText = T("Volver", "Back"),
            Exclusive = true, Transient = true
        };
        var remove = dialog.AddButton(T("Quitar los no compartidos", "Remove unshared"), false, "remove");
        dialog.Confirmed += () => save(false);
        dialog.CustomAction += _ =>
        {
            dialog.Hide();
            save(true);
        };
        dialog.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel"))
            {
                dialog.SetInputAsHandled();
                dialog.Hide();
            }
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                dialog.QueueFree();
                if (IsInstanceValid(opener) && opener.IsInsideTree())
                    opener.GrabFocus();
            }
        };
        // R2: over an open universal window (the menu) it nests as its child, like the universal windows.
        if (_windowLayer.Active is { Visible: true } over)
            over.AddChild(dialog);
        else
            AddChild(dialog);
        Button keep = dialog.GetOkButton();
        Button back = dialog.GetCancelButton();
        keep.FocusNeighborRight = keep.GetPathTo(remove);
        keep.FocusNeighborLeft = keep.GetPathTo(back);
        remove.FocusNeighborRight = remove.GetPathTo(back);
        remove.FocusNeighborLeft = remove.GetPathTo(keep);
        back.FocusNeighborRight = back.GetPathTo(keep);
        back.FocusNeighborLeft = back.GetPathTo(remove);
        dialog.PopupCentered(new Vector2I(600, 180));
        keep.GrabFocus();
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
