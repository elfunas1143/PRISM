using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The launcher's own file browser (R18): a universal window that the controller, the keyboard and the mouse use alike,
/// in place of Godot's file dialogs. Confirm enters a folder or chooses a file, Back goes up one level and closes the
/// window from the top level, where the drives and the usual folders are offered.
/// </summary>
public partial class ProfilesScreen
{
    private enum FileBrowserMode { OpenFile, OpenFolder, SaveFile }

    /// <param name="extensions">The files offered, by extension with its dot; empty offers every file.</param>
    /// <param name="start">The folder shown first; the top level when it does not exist.</param>
    /// <param name="suggestedName">For saving: the name proposed.</param>
    private void ShowFileBrowser(string name, string title, Control? opener, FileBrowserMode mode, IReadOnlyList<string> extensions,
        string? start, string? suggestedName, Action<string> chosen)
    {
        var window = CreateUniversalWindow(name, title, opener);
        var dialog = window.Dialog;
        var where = new Label { Name = "FileBrowserPath", ThemeTypeVariation = "UniversalCaption", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        window.Frame.AddChild(where);
        window.Frame.MoveChild(where, 1);
        var status = new Label { Name = "FileBrowserStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        LineEdit? fileName = null;
        if (mode == FileBrowserMode.SaveFile)
        {
            var nameRow = new HBoxContainer { Name = "FileBrowserNameRow" };
            fileName = new LineEdit { Name = "FileBrowserName", Text = suggestedName ?? "", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = T("Nombre del archivo", "File name"), AccessibilityName = T("Nombre del archivo", "File name") };
            nameRow.AddChild(fileName);
            nameRow.AddChild(TextEntry.KeyboardButton(fileName, () => _language == LauncherLanguage.Spanish));
            window.Frame.AddChild(nameRow);
            window.Frame.MoveChild(nameRow, window.Frame.GetChildCount() - 2);
        }
        window.Frame.AddChild(status);
        window.Frame.MoveChild(status, window.Frame.GetChildCount() - 2);
        window.Apply.Name = "FileBrowserChoose";
        window.Apply.Text = mode switch
        {
            FileBrowserMode.SaveFile => T("Guardar aquí", "Save here"),
            FileBrowserMode.OpenFolder => T("Elegir esta carpeta", "Choose this folder"),
            _ => T("Elegir", "Choose")
        };
        window.Apply.Visible = mode != FileBrowserMode.OpenFile;
        var indicator = AddSelection(window);
        indicator.Scope = window.Body;
        string? current = start is not null && Directory.Exists(start) ? Path.GetFullPath(start) : null;
        string? overwrite = null;

        void Finish(string path)
        {
            dialog.Hide();
            chosen(path);
        }

        UniversalRow Row(string key, string icon, string text, string? description, Action pressed)
        {
            var row = new UniversalRow(key, icon, text, description) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += pressed;
            window.Body.AddChild(row);
            return row;
        }

        void Show(string? folder, string? select = null)
        {
            current = folder;
            overwrite = null;
            status.Visible = false;
            foreach (var old in window.Body.GetChildren())
            {
                window.Body.RemoveChild(old);
                old.QueueFree();
            }
            // The end of a long path is what matters: the folder shown stays visible.
            where.Text = folder is null ? T("Unidades y carpetas habituales", "Drives and usual folders") : FileBrowsing.ShortPath(folder, 72);
            where.TooltipText = folder ?? "";
            window.Apply.Disabled = mode == FileBrowserMode.OpenFolder && folder is null;
            var rows = new List<UniversalRow>();
            if (folder is null)
            {
                string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
                foreach (var (key, text, path) in new[]
                {
                    ("Desktop", T("Escritorio", "Desktop"), System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory)),
                    ("Documents", T("Documentos", "Documents"), System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments)),
                    ("Downloads", T("Descargas", "Downloads"), Path.Combine(home, "Downloads"))
                })
                {
                    if (Directory.Exists(path))
                        rows.Add(Row($"FileBrowserPlace{key}", "folder", text, path, () => Show(path)));
                }
            }
            foreach (var entry in FileBrowsing.List(folder, extensions, mode == FileBrowserMode.OpenFolder))
            {
                var target = entry;
                rows.Add(entry.Kind switch
                {
                    FileBrowserEntryKind.Up => Row("FileBrowserUp", "back", T("Subir un nivel", "Up one level"), null,
                        () => Show(target.Path.Length > 0 ? target.Path : null, folder)),
                    FileBrowserEntryKind.Drive => Row("FileBrowserDrive", "storage", entry.Name, null, () => Show(target.Path)),
                    FileBrowserEntryKind.Folder => Row("FileBrowserFolder", "folder", entry.Name, null, () => Show(target.Path)),
                    _ => Row("FileBrowserFile", "document", entry.Name, FormatBytes(entry.Size), () =>
                    {
                        if (mode == FileBrowserMode.OpenFile)
                            Finish(target.Path);
                        else if (fileName is not null)
                        {
                            fileName.Text = target.Name;
                            window.Apply.GrabFocus();
                        }
                    })
                });
            }
            if (rows.Count == 0 || (rows.Count == 1 && folder is not null))
            {
                var empty = new Label { Name = "FileBrowserEmpty", ThemeTypeVariation = "UniversalCaption",
                    Text = mode == FileBrowserMode.OpenFolder ? T("No hay subcarpetas.", "No subfolders.") : T("No hay archivos de este tipo aquí.", "No files of this type here.") };
                window.Body.AddChild(empty);
            }
            var route = new List<Control>(rows);
            if (fileName is not null)
                route.Add(fileName);
            if (window.Apply.Visible)
                route.Add(window.Apply);
            route.Add(window.Cancel);
            SetFocusCycle(route);
            // The folder just left is selected again when going up, as in a file explorer.
            var focus = (select is null ? null : rows.FirstOrDefault(row => row.Description == select || row.Title == Path.GetFileName(select)))
                ?? rows.FirstOrDefault(row => row.Name != "FileBrowserUp") ?? rows.FirstOrDefault();
            (focus ?? (Control)window.Cancel).GrabFocus();
            if (dialog.Visible)
                Callable.From(() => FitWindow(dialog)).CallDeferred();
        }

        window.Apply.Pressed += () =>
        {
            if (current is null)
                return;
            if (mode == FileBrowserMode.OpenFolder)
            {
                Finish(current);
                return;
            }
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
        // Back goes up one level; from the top level it closes the window. A popup closes itself on Back before its
        // input reaches the window, so this one is not a popup (as the full-screen windows).
        dialog.PopupWindow = false;
        _windowBack[dialog.GetInstanceId()] = () =>
        {
            if (current is null)
                return false;
            string? parent = Directory.GetParent(current)?.FullName;
            Show(parent, current);
            return true;
        };
        Show(current);
        var first = window.Body.GetChildren().OfType<UniversalRow>().FirstOrDefault(row => row.HasFocus()) ?? (Control)window.Cancel;
        OpenPreferencesDialog(dialog, new Vector2I(780, 680), first);
        // The focus set before the window was shown is set again once it is visible.
        Callable.From(() => { if (IsInstanceValid(first)) first.GrabFocus(); }).CallDeferred();
    }
}
