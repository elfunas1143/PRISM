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
