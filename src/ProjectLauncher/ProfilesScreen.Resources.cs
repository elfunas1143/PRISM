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

    private async Task ShowSetupStorage(LauncherInterface selected)
    {
        var previousFocus = GetViewport().GuiGetFocusOwner();
        var dialog = new AcceptDialog
        {
            Title = T("Recursos de las interfaces", "Interface resources"),
            DialogText = T("Calculando recursos locales…", "Calculating local resources…"),
            DialogAutowrap = true, Exclusive = true, Transient = true
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                dialog.QueueFree();
                if (IsInstanceValid(previousFocus) && previousFocus.IsInsideTree())
                    previousFocus.GrabFocus();
            }
        };
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(520, 210));
        try
        {
            ResourceUsage usage = await Task.Run(() => _database.Resources.Usage(selected));
            if (!IsInstanceValid(dialog) || !dialog.Visible)
                return;
            string types = string.Join(", ", ResourceKinds.Where(kind => ResourceStore.Uses(selected, kind)).Select(ResourceName));
            dialog.DialogText = T($"Tipos de recurso: {types}.\n{FormatUsage(usage)}\nLa cifra incluye los archivos locales de las interfaces elegidas.",
                $"Resource types: {types}.\n{FormatUsage(usage)}\nThe total includes local files for the selected interfaces.");
        }
        catch (Exception error)
        {
            GD.PushWarning($"Setup storage estimate failed ({error.GetType().Name}).");
            if (IsInstanceValid(dialog) && dialog.Visible)
                dialog.DialogText = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
        }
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
