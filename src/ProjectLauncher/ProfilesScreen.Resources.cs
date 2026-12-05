using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private static readonly ResourceKind[] ResourceKinds = Enum.GetValues<ResourceKind>();

    private void ShowResources(LauncherProfile active, GameEntry game, string search)
    {
        ClearScreen();
        _back = () => ShowLibrary(active, search);
        AddHeading(T("Recursos del juego", "Game resources"));
        _content.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var resources = _database.Resources.List(game.Id);
        var usage = _database.Resources.Usage(gameId: game.Id);
        _content.AddChild(new Label { Text = FormatUsage(usage) });
        var list = new ItemList { CustomMinimumSize = new Vector2(0, 190) };
        foreach (var item in resources)
            list.AddItem($"{ResourceName(item.Kind)} · {item.Name} · {(item.Present ? FormatBytes(item.Bytes) : T("Ausente", "Missing"))}");
        _content.AddChild(list);
        if (list.ItemCount > 0)
            list.Select(0);

        var add = AddButton(T("Añadir recurso", "Add resource"), () => ShowResourceImport(active, game, search));
        AddButton(T("Añadir enlace HTTPS", "Add HTTPS link"), () => ShowLinkDownload(active, game, search));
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
                        ShowResources(active, game, search);
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Resource removal failed ({error.GetType().Name}).");
                        _content.AddChild(new Label { Text = T("No se pudo quitar el recurso.", "Could not remove the resource.") });
                    }
                });
        });
        remove.Disabled = list.ItemCount == 0;
        AddButton(T("Volver a la biblioteca", "Back to library"), () => ShowLibrary(active, search));
        (list.ItemCount > 0 ? (Control)list : add).GrabFocus();
    }

    private void ShowResourceImport(LauncherProfile active, GameEntry game, string search)
    {
        ClearScreen();
        _back = () => ShowResources(active, game, search);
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
        var back = AddButton(T("Volver", "Back"), () => ShowResources(active, game, search));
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
                ShowResources(active, game, search);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Resource import failed ({error.GetType().Name}).");
                status.Text = T("No se pudo copiar el recurso. Revisa el tipo de archivo, su ruta y el espacio disponible.",
                    "Could not copy the resource. Check its file type, path and available space.");
                submit.Disabled = back.Disabled = browse.Disabled = false;
                _back = () => ShowResources(active, game, search);
            }
        };
        kind.GrabFocus();
    }

    private void ShowStorage(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ShowProfiles(active);
        AddHeading(T("Almacenamiento de recursos", "Resource storage"));
        string[] platforms = _library.ListPlatforms().ToArray();
        var platform = AddOptions(T("Plataforma", "Platform"), [T("Todas", "All"), .. platforms]);
        var kind = AddOptions(T("Tipo de recurso", "Resource type"), [T("Todos", "All"), .. ResourceKinds.Select(ResourceName)]);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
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
        AddButton(T("Volver", "Back"), () => ShowProfiles(active));
        platform.ItemSelected += index => { _ = RefreshStorage(); };
        kind.ItemSelected += index => { _ = RefreshStorage(); };
        _ = RefreshStorage();
        platform.GrabFocus();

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

    private void ShowResourcePreferences(LauncherInterface interfaces, ResourcePreferences initial,
        Action<ResourcePreferences> apply, Button opener)
    {
        var dialog = new ConfirmationDialog
        {
            Title = T("Recursos y descargas", "Resources and downloads"),
            OkButtonText = T("Aplicar", "Apply"), CancelButtonText = T("Cancelar", "Cancel"),
            Exclusive = true, Transient = true
        };
        var content = new VBoxContainer();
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
        var summary = new Label { Text = T("Calculando espacio local…", "Calculating local storage…"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        int estimate = 0;
        foreach (var type in types)
        {
            grid.AddChild(type);
            type.Toggled += enabled => { _ = RefreshEstimate(); };
        }
        content.AddChild(summary);
        dialog.AddChild(content);
        dialog.Confirmed += () => apply(Read());
        dialog.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel") && !mode.GetPopup().Visible)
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
        AddChild(dialog);
        Control[] navigation = [mode, .. types.Where(type => !type.Disabled), dialog.GetOkButton(), dialog.GetCancelButton()];
        for (int index = 0; index < navigation.Length; index++)
        {
            Control current = navigation[index];
            current.FocusNeighborBottom = current.FocusNext = current.GetPathTo(navigation[(index + 1) % navigation.Length]);
            current.FocusNeighborTop = current.FocusPrevious = current.GetPathTo(navigation[(index + navigation.Length - 1) % navigation.Length]);
        }
        dialog.GetOkButton().FocusNeighborLeft = dialog.GetOkButton().FocusNeighborRight = dialog.GetOkButton().GetPathTo(dialog.GetCancelButton());
        dialog.GetCancelButton().FocusNeighborLeft = dialog.GetCancelButton().FocusNeighborRight = dialog.GetCancelButton().GetPathTo(dialog.GetOkButton());
        dialog.PopupCentered(new Vector2I(610, 475));
        mode.GrabFocus();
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
                ResourceUsage usage = await Task.Run(() => _database.Resources.Usage(interfaces, preferences: draft));
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                    summary.Text = T($"Espacio local: {FormatUsage(usage)}. Los enlaces remotos muestran su tamaño al responder el servidor.",
                        $"Local storage: {FormatUsage(usage)}. Remote links report their size when the server responds.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Setup storage estimate failed ({error.GetType().Name}).");
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                    summary.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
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
        return $"{FormatBytes(usage.Bytes)} · {present} · {missing}";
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
