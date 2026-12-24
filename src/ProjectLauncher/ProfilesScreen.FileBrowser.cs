using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The launcher's own file browser (R18; look «Lugares» of the canvas approved 2026-12-24): the usual folders and the
/// drives in the violet panel, the folders in two columns and the files under them. The controller, the keyboard and the
/// mouse use it alike. Confirm enters a folder or chooses a file; Back goes up one level and closes from the top one.
/// </summary>
public partial class ProfilesScreen
{
    private enum FileBrowserMode { OpenFile, OpenFolder, SaveFile }

    /// <summary>Files shown at once in a folder; the rest come with «Mostrar más».</summary>
    private const int FileBrowserPage = 200;

    /// <param name="extensions">The files offered, by extension with its dot; empty offers every file.</param>
    /// <param name="start">The folder shown first; the top level when it does not exist.</param>
    /// <param name="suggestedName">For saving: the name proposed.</param>
    private void ShowFileBrowser(string name, string title, Control? opener, FileBrowserMode mode, IReadOnlyList<string> extensions,
        string? start, string? suggestedName, Action<string> chosen)
    {
        string about = mode switch
        {
            FileBrowserMode.SaveFile => T("Elige dónde guardarlo", "Choose where to save it"),
            FileBrowserMode.OpenFolder => T("Entra en la carpeta que quieras", "Go into the folder you want"),
            _ => extensions.Count == 0 ? T("Todos los archivos", "Every file") : T("Archivos ", "Files: ") + string.Join(", ", extensions.Take(8)) + (extensions.Count > 8 ? "…" : "")
        };
        var (window, page) = CreatePrismPage(name, title, about, opener);
        var (ui, dialog, main) = (page.Ui, window.Dialog, page.Main);

        Action<string> go = _ => { };

        // ---- Places ----
        var places = new List<(PrismCard Tab, string Path)>();
        var placeScroll = ui.Scroll("FileBrowserPlacesScroll", bar: false);
        page.Side.AddChild(ScrollRoom(ui, placeScroll));
        var placeList = ui.Column(4);
        var placeInset = ui.Inset(placeList, 6, 6, 6, 6);
        SetWide(placeInset);
        placeScroll.AddChild(placeInset);
        void Place(string key, string icon, string text, string note, string path)
        {
            var tab = PanelTab(ui, key, icon, text, note);
            tab.Pressed += () => go(path);
            placeList.AddChild(tab);
            places.Add((tab, path));
        }
        placeList.AddChild(ui.Caption(T("Lugares", "Places")));
        string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        foreach (var (key, icon, text, path) in new[]
        {
            ("Desktop", "desktop", T("Escritorio", "Desktop"), System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory)),
            ("Documents", "document", T("Documentos", "Documents"), System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments)),
            ("Downloads", "download", T("Descargas", "Downloads"), Path.Combine(home, "Downloads"))
        })
            if (Directory.Exists(path))
                Place($"FileBrowserPlace{key}", icon, text, "", path);
        placeList.AddChild(ui.Gap(8));
        placeList.AddChild(ui.Caption(T("Unidades", "Drives")));
        foreach (var drive in FileBrowsing.Drives())
            Place("FileBrowserDrive", "storage", drive.Name, FileBrowsing.FreeSpace(drive.Path) is { } free ? T($"{FormatBytes(free)} libres", $"{FormatBytes(free)} free") : "", drive.Path);
        var cancel = WideButton(ui, "Cancel", T("Cancelar", "Cancel"), "prism-close");
        cancel.Pressed += dialog.Hide;
        page.Side.AddChild(cancel);

        // ---- Where it is ----
        var top = ui.Row(16);
        main.AddChild(top);
        var up = ui.Button("FileBrowserUp", T("Subir", "Up"), "prism-back", height: 54);
        top.AddChild(up);
        var crumbs = ui.Row(8, "FileBrowserCrumbs");
        top.AddChild(crumbs);
        // The whole path of the folder on show is in its tooltip.
        var where = ui.Label("", 18, 400, ui.Dim, cut: true, align: HorizontalAlignment.Right, name: "FileBrowserPath");
        where.MouseFilter = MouseFilterEnum.Pass;
        top.AddChild(where);
        var scroll = ui.Scroll("FileBrowserScroll");
        main.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(14, "FileBrowserList");
        var inset = ui.Inset(list, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);

        // ---- Foot ----
        var status = ui.Label("", 18, 500, ui.AmberInk, 26, wrap: true, name: "FileBrowserStatus");
        status.Visible = false;
        main.AddChild(status);
        LineEdit? fileName = null;
        if (mode == FileBrowserMode.SaveFile)
            main.AddChild(ui.Caption(T("Nombre del archivo", "File name")));
        var foot = ui.Row(16);
        main.AddChild(foot);
        var picked = ui.Two("", "", 22, "FileBrowserPicked", "FileBrowserPickedPath");
        if (mode == FileBrowserMode.SaveFile)
        {
            fileName = ui.Input("FileBrowserName", suggestedName ?? "", T("Nombre del archivo", "File name"), 58);
            fileName.AccessibilityName = T("Nombre del archivo", "File name");
            SetWide(fileName);
            foot.AddChild(fileName);
        }
        else
            foot.AddChild(picked);
        var choose = ui.Button("FileBrowserChoose", mode switch
        {
            FileBrowserMode.SaveFile => T("Guardar aquí", "Save here"),
            FileBrowserMode.OpenFolder => T("Elegir esta carpeta", "Choose this folder"),
            _ => T("Elegir", "Choose")
        }, "check", PrismButton.Main, mode == FileBrowserMode.SaveFile ? 58 : 62);
        foot.AddChild(choose);

        string? current = start is not null && Directory.Exists(start) ? Path.GetFullPath(start) : null;
        string? overwrite = null, candidate = null;
        int generation = 0;
        Control? focused = null;

        void Finish(string path)
        {
            dialog.Hide();
            chosen(path);
        }

        void Pick(string? path, string? text = null)
        {
            candidate = path;
            (picked.GetChild<Label>(0).Text, picked.GetChild<Label>(1).Text) = (path is null ? "" : text ?? Path.GetFileName(path), path ?? "");
            picked.GetChild<Label>(1).Visible = path is not null;
            choose.Disabled = path is null;
        }

        bool GoUp()
        {
            if (current is null)
                return false;
            string left = current;
            Show(Directory.GetParent(current)?.FullName, left);
            return true;
        }

        void Show(string? folder, string? select = null)
        {
            current = folder;
            overwrite = null;
            status.Visible = false;
            int mine = ++generation;
            Empty(list);
            Empty(crumbs);
            scroll.ScrollVertical = 0;
            where.TooltipText = folder ?? "";
            up.Disabled = folder is null;
            // The place the folder belongs to: the nearest one above it.
            PrismCard? placeTab = folder is null ? null : places.Where(place => Inside(folder, place.Path)).OrderByDescending(place => place.Path.Length).Select(place => place.Tab).FirstOrDefault();
            foreach (var (tab, _) in places)
                MarkPanelTab(ui, tab, tab == placeTab);
            var trail = new List<Button>();
            if (folder is not null)
            {
                var steps = new List<(string Name, string Path)>();
                string? placePath = placeTab is null ? null : places.First(place => place.Tab == placeTab).Path;
                for (string? step = folder; step is not null; step = Directory.GetParent(step)?.FullName)
                {
                    bool root = placePath is not null && string.Equals(step.TrimEnd('\\'), placePath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                    steps.Insert(0, (root ? ((PrismCard)placeTab!).AccessibilityName : Path.GetFileName(step.TrimEnd('\\')) is { Length: > 0 } leaf ? leaf : step, step));
                    if (root)
                        break;
                }
                // The end of a long path is what matters: its first folders are left out.
                bool shortened = steps.Count > 4;
                if (shortened)
                    steps.RemoveRange(1, steps.Count - 4);
                foreach (var (index, step) in steps.Index())
                {
                    if (index > 0)
                        crumbs.AddChild(shortened && index == 1 ? ui.Label("…", 18, 500, ui.Faint) : ui.Icon("chevron", 18, ui.Faint));
                    string text = step.Name.Length > 26 ? step.Name[..25] + "…" : step.Name;
                    var chip = ui.Chip($"FileBrowserCrumb{index}", text, index == steps.Count - 1, 44);
                    chip.TooltipText = step.Path;
                    chip.Pressed += () => Show(step.Path);
                    crumbs.AddChild(chip);
                    trail.Add(chip);
                }
            }

            var entries = folder is null ? [] : FileBrowsing.List(folder, extensions, mode == FileBrowserMode.OpenFolder);
            var folders = entries.Where(entry => entry.Kind == FileBrowserEntryKind.Folder).ToList();
            var files = entries.Where(entry => entry.Kind == FileBrowserEntryKind.File).ToList();
            where.Text = folder is null ? T("Elige un lugar o una unidad", "Choose a place or a drive")
                : mode == FileBrowserMode.OpenFolder ? T($"{folders.Count} {(folders.Count == 1 ? "carpeta" : "carpetas")}", $"{folders.Count} {(folders.Count == 1 ? "folder" : "folders")}")
                : T($"{folders.Count} {(folders.Count == 1 ? "carpeta" : "carpetas")} y {files.Count} {(files.Count == 1 ? "archivo" : "archivos")}",
                    $"{folders.Count} {(folders.Count == 1 ? "folder" : "folders")} and {files.Count} {(files.Count == 1 ? "file" : "files")}");
            var rows = new List<(PrismLine Row, string Path)>();
            var routes = new List<IReadOnlyList<Control>>();
            var waiting = new List<(PrismLine Row, string Path)>();
            if (folders.Count > 0)
            {
                list.AddChild(ui.Caption(T("Carpetas", "Folders")));
                var grid = PrismGrid(ui, "FileBrowserFolders", 2);
                list.AddChild(grid);
                foreach (var entry in folders)
                {
                    var row = new PrismLine(ui, "FileBrowserFolder", "folder", entry.Name, " ");
                    row.Line.AddChild(ui.Icon("chevron", 24, ui.Main));
                    row.Pressed += () => Show(entry.Path);
                    grid.AddChild(row);
                    rows.Add((row, entry.Path));
                    waiting.Add((row, entry.Path));
                }
                // One folder alone keeps the width of a column.
                if (folders.Count == 1)
                    grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                routes.AddRange(rows.Select(row => (Control)row.Row).Chunk(2));
            }
            if (files.Count > 0)
            {
                list.AddChild(ui.Caption(mode == FileBrowserMode.SaveFile ? T("Ya guardados aquí", "Already saved here") : T("Archivos", "Files")));
                var column = ui.Column(10, "FileBrowserFiles");
                list.AddChild(column);
                AddFiles(column, 0);

                void AddFiles(VBoxContainer into, int from)
                {
                    foreach (var entry in files.Skip(from).Take(FileBrowserPage))
                    {
                        string date = FileBrowsing.Changed(entry.Path) is { } changed ? " · " + changed.ToString("d", PlayCulture()) : "";
                        var row = new PrismLine(ui, "FileBrowserFile", "document", entry.Name, FormatBytes(entry.Size) + date, fill: ui.Picked);
                        bool save = mode == FileBrowserMode.SaveFile;
                        // The files already there are only a reference: one can be replaced by taking its name.
                        row.Content.Modulate = new Color(1, 1, 1, save ? 0.5f : 1);
                        row.FocusEntered += () =>
                        {
                            row.Mark(true);
                            row.Content.Modulate = Colors.White;
                            if (!save)
                                Pick(entry.Path);
                        };
                        row.FocusExited += () =>
                        {
                            row.Mark(!save && candidate == entry.Path && (choose.HasFocus() || cancel.HasFocus()));
                            row.Content.Modulate = new Color(1, 1, 1, save ? 0.5f : 1);
                        };
                        row.Pressed += () =>
                        {
                            if (!save)
                            {
                                Finish(entry.Path);
                                return;
                            }
                            fileName!.Text = entry.Name;
                            overwrite = null;
                            choose.GrabFocus();
                        };
                        into.AddChild(row);
                        rows.Add((row, entry.Path));
                        routes.Add([row]);
                    }
                    int left = files.Count - from - FileBrowserPage;
                    if (left <= 0)
                        return;
                    var more = WideButton(ui, "FileBrowserMore", T($"Mostrar más ({left})", $"Show more ({left})"), "down", height: 54);
                    more.Pressed += () =>
                    {
                        into.RemoveChild(more);
                        more.QueueFree();
                        routes.RemoveAll(route => route[0] == more);
                        int before = rows.Count;
                        AddFiles(into, from + FileBrowserPage);
                        Wire();
                        rows[before].Row.GrabFocus();
                    };
                    into.AddChild(more);
                    routes.Add([more]);
                }
            }
            if (folder is null)
                list.AddChild(ui.Note("folder", T("Elige a la izquierda un lugar o una unidad para ver lo que contiene.", "Choose a place or a drive at the left to see what it holds.")));
            else if (rows.Count == 0)
                list.AddChild(ui.Note("info", mode == FileBrowserMode.OpenFolder ? T("No hay subcarpetas.", "No subfolders.") : T("No hay archivos de este tipo aquí.", "No files of this type here."), "FileBrowserEmpty"));
            if (mode == FileBrowserMode.OpenFolder)
                Pick(folder, folder is not null && Path.GetFileName(folder.TrimEnd('\\')) is { Length: 0 } ? folder : null);
            else if (mode == FileBrowserMode.OpenFile)
                Pick(null);
            else
                choose.Disabled = folder is null;
            Wire();
            // The folder just left is selected again when going up, as in a file explorer.
            var target = (select is null ? null : rows.FirstOrDefault(row => string.Equals(row.Path, select, StringComparison.OrdinalIgnoreCase)).Row)
                ?? rows.FirstOrDefault().Row ?? (folder is null ? (Control?)(places.FirstOrDefault(place => place.Path == select).Tab ?? places.FirstOrDefault().Tab) : up);
            focused = target ?? cancel;
            focused.GrabFocus();
            CountItems(waiting, mine);

            void Wire()
            {
                Control[] last = fileName is not null ? [fileName, choose] : [choose];
                List<IReadOnlyList<Control>> all = [[.. up.Disabled ? [] : new Control[] { up }, .. trail], .. routes, [.. last.Where(control => control is not Button { Disabled: true } || mode == FileBrowserMode.OpenFile)]];
                all.RemoveAll(row => row.Count == 0);
                SetFocusRows(null, [.. all]);
                LinkPanel([.. places.Select(place => (Control)place.Tab), cancel], () => placeTab ?? places.FirstOrDefault().Tab, [.. routes, .. all.Take(1), .. all.Skip(all.Count - 1)]);
            }
        }

        // How many things each folder holds, counted aside so a slow disk never stops the window.
        async void CountItems(List<(PrismLine Row, string Path)> waiting, int mine)
        {
            foreach (var (row, path) in waiting)
            {
                int? count = await Task.Run(() => FileBrowsing.Count(path, 999));
                if (mine != generation || !IsInstanceValid(row))
                    return;
                row.About = count switch
                {
                    null => T("Sin acceso", "No access"),
                    0 => T("Vacía", "Empty"),
                    1 => T("1 elemento", "1 item"),
                    > 999 => T("Más de 999 elementos", "More than 999 items"),
                    _ => T($"{count} elementos", $"{count} items")
                };
            }
        }

        static bool Inside(string folder, string place) =>
            string.Equals(folder.TrimEnd('\\'), place.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || folder.StartsWith(place.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        choose.Pressed += () =>
        {
            if (mode != FileBrowserMode.SaveFile)
            {
                if (candidate is not null)
                    Finish(candidate);
                return;
            }
            if (current is null)
                return;
            if (FileBrowsing.SaveTarget(current, fileName!.Text, extensions.FirstOrDefault() ?? "") is not { } target)
            {
                status.Text = T("Escribe un nombre de archivo válido.", "Type a valid file name.");
                status.Visible = true;
                fileName.GrabFocus();
                return;
            }
            // An existing file is replaced only on a second confirmation.
            if (File.Exists(target) && overwrite != target)
            {
                overwrite = target;
                status.Text = T($"«{Path.GetFileName(target)}» ya existe. Pulsa otra vez para reemplazarlo.", $"\"{Path.GetFileName(target)}\" already exists. Press again to replace it.");
                status.Visible = true;
                return;
            }
            Finish(target);
        };
        if (fileName is not null)
            fileName.TextChanged += _ => overwrite = null;
        go = path => Show(path);
        up.Pressed += () => GoUp();
        _windowBack[dialog.GetInstanceId()] = GoUp;
        dialog.PopupHide += () => generation++;
        Show(current);
        OpenFullScreenWindow(dialog, focused!);
        // The focus set before the window was shown is set again once it is visible.
        var first = focused!;
        Callable.From(() => { if (IsInstanceValid(first) && first.IsInsideTree()) first.GrabFocus(); }).CallDeferred();
    }
}
