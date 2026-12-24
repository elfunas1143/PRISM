using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>The folder of the last copy made or restored, where the next one starts.</summary>
    private string? _backupFolder;

    /// <summary>
    /// Settings › Backups and data (look «Caminos» of the canvas approved 2026-12-24): what a copy keeps, in the panel,
    /// and three ways: make one, bring one back or start over. Without a profile yet, only a copy can be brought back.
    /// </summary>
    private void ShowDataTools(LauncherProfile? active)
    {
        var (ui, board) = BeginPrism("DataScreen", () => ReturnFromDataTools(active), active: active, hintBottom: 26);
        var page = LayPrismPage(ui, board, T("Copias y datos", "Backups and data"), active is null ? T("Recupera lo que guardaste", "Bring back what you saved") : T("Guarda, recupera o borra", "Save, bring back or delete"), "Data");
        void Group(string caption, string icon, Color ink, params string[] lines)
        {
            page.Side.AddChild(ui.Inset(ui.Caption(caption), 8, 4, 8, 0));
            foreach (string line in lines)
            {
                var row = ui.Row(12);
                row.AddChild(ui.Icon(icon, 22, ink));
                row.AddChild(ui.Label(line, 19, 400, line: 27, wrap: true));
                page.Side.AddChild(ui.Inset(row, 8, 0, 8, 0));
            }
        }
        Group(T("Se guarda", "It keeps"), "check", ui.Main, T("Perfiles", "Profiles"), T("Ajustes", "Settings"), T("Biblioteca", "Library"));
        page.Side.AddChild(ui.Gap(6));
        Group(T("Queda fuera", "It leaves out"), "prism-close", ui.Faint, T("Archivos de los juegos", "Game files"), T("Imágenes, música y vídeos", "Images, music and videos"), T("Claves de los proveedores", "Provider keys"));
        page.Side.AddChild(PrismUi.Spring(vertical: true));
        var back = WideButton(ui, "DataBack", T("Volver", "Back"), "prism-back");
        back.Pressed += () => _back?.Invoke();
        page.Side.AddChild(back);

        var ways = new List<Control>();
        Button Way(string name, string icon, string title, string about, string action, PrismButton kind)
        {
            bool danger = kind == PrismButton.Danger;
            var card = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 36, 20);
            card.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.Main.AddChild(card);
            var row = ui.Row(32);
            card.AddChild(row);
            row.AddChild(ui.Badged(icon, 104, danger ? ui.DangerFill : ui.Badge, danger ? ui.DangerInk : ui.Text));
            var texts = ui.Column(4);
            texts.Alignment = BoxContainer.AlignmentMode.Center;
            SetWide(texts);
            row.AddChild(texts);
            texts.AddChild(ui.Label(title, 28, 700, line: 38, wrap: true));
            texts.AddChild(ui.Label(about, 19, 400, ui.Dim, 28, wrap: true));
            var button = ui.Button(name, action, icon switch { "restart" => "trash", _ => icon }, kind, 62);
            row.AddChild(button);
            // The way selected lights up.
            void Light(bool on) => card.AddThemeStyleboxOverride("panel", ui.Box(on ? ui.Picked : ui.Card, 18, 2, on ? ui.Main : ui.EdgeLow, 36, 20));
            button.FocusEntered += () => Light(true);
            button.FocusExited += () => Light(false);
            ways.Add(button);
            return button;
        }
        if (active is not null)
        {
            var create = Way("DataCreate", "backup", T("Crear una copia", "Make a backup"), T("Guarda tus perfiles, ajustes y biblioteca en un archivo.", "Saves your profiles, settings and library to a file."), T("Crear copia", "Make backup"), PrismButton.Main);
            create.Pressed += () => ShowCreateBackup(create);
        }
        var restore = Way("DataRestore", "import", T("Restaurar una copia", "Restore a backup"), T("Sustituye lo que tienes ahora por lo que guardaste.", "Replaces what you have now with what you saved."), T("Elegir copia", "Choose backup"), PrismButton.Plain);
        restore.Pressed += () => ShowFileBrowser("BackupBrowser", T("Elegir una copia", "Choose a backup"), restore, FileBrowserMode.OpenFile, [LauncherBackups.Extension], BackupFolder(), null,
            path => Callable.From(() => ConfirmRestore(path)).CallDeferred());
        if (active is not null)
        {
            var reset = Way("DataReset", "restart", T("Empezar de cero", "Start over"), T("Borra perfiles, ajustes, biblioteca e imágenes. Tus juegos y tus copias se conservan.",
                "Deletes profiles, settings, the library and images. Your games and your backups are kept."), T("Restablecer", "Reset"), PrismButton.Danger);
            reset.Pressed += () => ConfirmReset(active);
        }
        var rows = ways.Select(way => (IReadOnlyList<Control>)[way]).ToList();
        SetFocusRows(null, [.. rows]);
        LinkPanel([back], () => back, rows);
        ways[0].GrabFocus();
        RefreshInputHints();

        void ConfirmRestore(string path) => ConfirmDataChange(T("¿Restaurar esta copia?", "Restore this backup?"),
            T("Se reemplazarán los perfiles, los ajustes y la biblioteca actuales. Las rutas a archivos externos se conservarán como estaban en el respaldo.",
              "This replaces the current profiles, settings and library. Paths to external files are kept as recorded in the backup."),
            T("Restaurar", "Restore"), () => _ = Restore(path));

        async Task Restore(string path)
        {
            restore.Disabled = back.Disabled = true;
            _back = null;
            restore.Text = T("Restaurando…", "Restoring…");
            try
            {
                await Task.Run(() => _database.Backups.Restore(path));
                _backupFolder = Path.GetDirectoryName(path);
                _gridArt?.Forget("");
                RefreshFromDatabase();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Backup restore failed ({error.GetType().Name}).");
                ShowDataTools(active);
                ShowNotice("BackupProblem", NoticeKind.Error, T("No se pudo restaurar la copia", "Could not restore the backup"),
                    T("El archivo no se pudo leer o es de una versión que esta no entiende. Tus datos siguen como estaban.", "The file could not be read or is from a version this one does not understand. Your data is as it was."), error.Message, null);
            }
        }
    }

    private string? BackupFolder() => _backupFolder is { } last && Directory.Exists(last) ? last : Directory.Exists(_backupDirectory) ? _backupDirectory : null;

    /// <summary>A copy with the name and in the folder chosen.</summary>
    private void ShowCreateBackup(Control opener)
    {
        var (window, ui, column) = CreatePrismBox("CreateBackup", T("Crear una copia", "Make a backup"), opener, 900, 0, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Crear una copia", "Make a backup"), window.Dialog);
        string date = DateTime.Now.ToString("d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo(_language == LauncherLanguage.English ? "en" : "es"));
        var name = ui.Input("BackupName", T($"PRISM {date.Replace(" ", " de ")}", $"PRISM {date}"), height: 54);
        name.MaxLength = 120;
        column.AddChild(ui.Field(T("Nombre", "Name"), name));
        var folder = ui.Input("BackupFolder", BackupFolder() ?? _backupDirectory, height: 54);
        var place = ui.Row(16);
        column.AddChild(place);
        var field = ui.Field(T("Carpeta", "Folder"), folder);
        SetWide(field);
        place.AddChild(field);
        var browse = ui.Button("BackupBrowse", T("Explorar", "Browse"), "folder", height: 54);
        browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        browse.Pressed += () => ShowFileBrowser("BackupBrowser", T("Elegir la carpeta", "Choose the folder"), browse, FileBrowserMode.OpenFolder, [], Directory.Exists(folder.Text) ? folder.Text : null, null, path => folder.Text = path);
        place.AddChild(browse);
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "BackupStatus");
        status.Visible = false;
        column.AddChild(status);
        var foot = ui.Row(16);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("BackupSave", T("Guardar copia", "Save backup"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        save.Pressed += async () =>
        {
            string file = string.Concat(name.Text.Trim().Split(Path.GetInvalidFileNameChars())).TrimEnd('.', ' ');
            string target = folder.Text.Trim();
            if (file.Length == 0 || !Path.IsPathFullyQualified(target))
            {
                Say(file.Length == 0 ? T("Escribe un nombre para la copia.", "Write a name for the backup.") : T("Elige una carpeta o escribe su ruta completa.", "Choose a folder or enter its full path."));
                return;
            }
            if (file.EndsWith(LauncherBackups.Extension, StringComparison.OrdinalIgnoreCase))
                file = file[..^LauncherBackups.Extension.Length];
            string path = Path.Combine(target, file + LauncherBackups.Extension);
            // A copy never replaces another one.
            for (int number = 2; File.Exists(path); number++)
                path = Path.Combine(target, $"{file} ({number}){LauncherBackups.Extension}");
            save.Disabled = close.Disabled = browse.Disabled = true;
            save.Text = T("Guardando…", "Saving…");
            try
            {
                await Task.Run(() =>
                {
                    if (target.TrimEnd(Path.DirectorySeparatorChar).Equals(_backupDirectory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                        Directory.CreateDirectory(_backupDirectory);
                    _database.Backups.Export(path);
                });
                _backupFolder = target;
                if (IsInstanceValid(window.Dialog))
                    window.Dialog.Hide();
                ShowToast("BackupToast", null, T("Copia guardada", "Backup saved"), Path.GetFileName(path), "check");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Backup export failed ({error.GetType().Name}).");
                if (!IsInstanceValid(save))
                    return;
                save.Disabled = close.Disabled = browse.Disabled = false;
                save.Text = T("Guardar copia", "Save backup");
                Say(T("No se pudo crear la copia. Elige una carpeta donde se pueda escribir.", "Could not make the backup. Choose a folder that can be written to."));
            }
        };
        SetFocusRows(null, [close], [name], [folder, browse], [save]);
        OpenFullScreenWindow(window.Dialog, save);

        void Say(string text) => (status.Text, status.Visible) = (text, true);
    }

    private void ReturnFromDataTools(LauncherProfile? active)
    {
        if (active is null)
            ShowEditor();
        else
            ReturnToLauncher(active);
    }

    private void ConfirmReset(LauncherProfile active)
    {
        ConfirmDataChange(
            T("¿Restablecer PRISM?", "Reset PRISM?"),
            T("Se borrarán perfiles, ajustes, biblioteca y recursos guardados por PRISM. Se conservan los archivos de juegos, los originales externos y los respaldos.",
              "This clears local profiles, settings, the library and media stored by PRISM. Game files, external originals and backups are kept."),
            T("Restablecer", "Reset"),
            () =>
            {
                try
                {
                    _database.Backups.Reset();
                    _gridArt?.Forget("");
                    RefreshFromDatabase();
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Reset failed ({error.GetType().Name}).");
                    ShowDataTools(active);
                    ShowNotice("ResetProblem", NoticeKind.Error, T("No se pudo restablecer", "Could not reset"),
                        T("Los datos siguen como estaban. Prueba de nuevo o restaura un respaldo.", "The data is as it was. Try again or restore a backup."),
                        error.Message, null);
                }
            });
    }

    private void ConfirmDataChange(string title, string message, string action, Action confirmed) =>
        ShowConfirm("DataConfirm", title, message, action, confirmed, GetViewport().GuiGetFocusOwner(), icon: "warning");

    private void RefreshFromDatabase()
    {
        var active = _store.GetActiveProfile();
        if (active is null)
        {
            _language = ProfileSettings.DetectLanguage(System.Globalization.CultureInfo.CurrentUICulture);
            ApplyControls(_database.Preferences.GetControls());
            ApplyAppearance(DisplayPreferences.Default);
            ShowEditor();
        }
        else
        {
            // Restored or reset data starts over at the profile selector: the previous interface may no longer exist.
            ApplyControls(_database.Preferences.GetControls());
            _menuReturn = null;
            _lastInterfaceReturn = null;
            ShowProfileSelector();
        }
    }
}
