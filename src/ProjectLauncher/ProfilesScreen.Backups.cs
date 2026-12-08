using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private void ShowDataTools(LauncherProfile? active)
    {
        ClearScreen();
        _back = () => ReturnFromDataTools(active);
        AddHeading(active is null ? T("Restaurar respaldo", "Restore backup") : T("Respaldo y restablecimiento", "Backup and reset"));
        _content.AddChild(new Label
        {
            Text = T("El respaldo incluye perfiles, ajustes y biblioteca. Los archivos de juegos y multimedia quedan fuera.",
                "The backup includes profiles, settings and the library. Game and media files are excluded."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        Button? export = active is null ? null : AddButton(T("Crear respaldo", "Create backup"), () => ShowBackupFile(active, export: true));
        var restore = AddButton(T("Restaurar un respaldo", "Restore a backup"), () => ShowBackupFile(active, export: false));
        if (active is not null)
            AddButton(T("Restablecer todo", "Reset all"), () => ConfirmReset(active));
        AddButton(T("Volver", "Back"), () => ReturnFromDataTools(active));
        (export ?? restore).GrabFocus();
    }

    private void ReturnFromDataTools(LauncherProfile? active)
    {
        if (active is null)
            ShowEditor();
        else
            ShowProfiles(active);
    }

    private void ShowBackupFile(LauncherProfile? active, bool export)
    {
        ClearScreen();
        _back = () => ShowDataTools(active);
        AddHeading(export ? T("Crear respaldo", "Create backup") : T("Restaurar respaldo", "Restore backup"));
        string defaultPath = export ? Path.Combine(_backupDirectory, $"ProjectLauncher-{DateTime.Now:yyyyMMdd-HHmmssfff}{LauncherBackups.Extension}") : "";
        var path = AddTextField(T("Archivo de respaldo", "Backup file"), defaultPath);
        var browse = AddButton(T("Explorar…", "Browse…"), () => BrowseBackup(path, export));
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var submit = new Button { Text = export ? T("Exportar", "Export") : T("Restaurar", "Restore") };
        _content.AddChild(submit);
        var back = AddButton(T("Volver", "Back"), () => ShowDataTools(active));
        submit.Pressed += () =>
        {
            string target = path.Text.Trim();
            if (!Path.IsPathFullyQualified(target))
            {
                status.Text = T("Elige un archivo o escribe una ruta completa.", "Choose a file or enter a full path.");
                path.GrabFocus();
                return;
            }

            if (export)
                _ = ApplyBackup(target);
            else
                ConfirmDataChange(
                    T("¿Restaurar este respaldo?", "Restore this backup?"),
                    T("Se reemplazarán los perfiles, los ajustes y la biblioteca actuales. Las rutas a archivos externos se conservarán como estaban en el respaldo.",
                      "This replaces the current profiles, settings and library. Paths to external files are kept as recorded in the backup."),
                    T("Restaurar", "Restore"),
                    () => _ = ApplyBackup(target));
        };
        browse.GrabFocus();

        async Task ApplyBackup(string target)
        {
            submit.Disabled = back.Disabled = browse.Disabled = true;
            _back = null;
            status.Text = T("Procesando…", "Working…");
            bool restored = false;
            try
            {
                if (export)
                {
                    await Task.Run(() =>
                    {
                        if (Path.GetDirectoryName(target)?.Equals(_backupDirectory, StringComparison.OrdinalIgnoreCase) == true)
                            Directory.CreateDirectory(_backupDirectory);
                        _database.Backups.Export(target);
                    });
                    status.Text = T("Respaldo guardado.", "Backup saved.");
                }
                else
                {
                    await Task.Run(() => _database.Backups.Restore(target));
                    restored = true;
                }
            }
            catch (Exception error)
            {
                GD.PushWarning($"Backup operation failed ({error.GetType().Name}: {(error is Microsoft.Data.Sqlite.SqliteException sqlite ? sqlite.SqliteErrorCode + " " + sqlite.Message : "")}).");
                status.Text = export
                    ? T("No se pudo crear el respaldo. Elige una ruta disponible y un nombre nuevo.", "Could not create the backup. Choose a writable location and a new file name.")
                    : T("El respaldo no se pudo leer o es incompatible con esta versión.", "The backup could not be read or is incompatible with this version.");
            }
            finally
            {
                submit.Disabled = back.Disabled = browse.Disabled = false;
                _back = () => ShowDataTools(active);
                back.GrabFocus();
            }

            if (restored)
                RefreshFromDatabase();
        }
    }

    private void BrowseBackup(LineEdit field, bool export)
    {
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = export ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            UseNativeDialog = false
        };
        dialog.AddFilter($"*{LauncherBackups.Extension}", T("Respaldo Project Launcher", "Project Launcher backup"));
        if (Directory.Exists(_backupDirectory))
            dialog.CurrentDir = _backupDirectory;
        if (export)
            dialog.CurrentFile = Path.GetFileName(field.Text);
        dialog.FileSelected += path => field.Text = path;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                dialog.QueueFree();
                field.GrabFocus();
            }
        };
        field.AddChild(dialog);
        dialog.PopupCenteredRatio(0.75f);
    }

    private void ConfirmReset(LauncherProfile active)
    {
        ConfirmDataChange(
            T("¿Restablecer Project Launcher?", "Reset Project Launcher?"),
            T("Se borrarán perfiles, ajustes, biblioteca y recursos guardados por Project Launcher. Se conservan los archivos de juegos, los originales externos y los respaldos.",
              "This clears local profiles, settings, the library and media stored by Project Launcher. Game files, external originals and backups are kept."),
            T("Restablecer", "Reset"),
            () =>
            {
                try
                {
                    _database.Backups.Reset();
                    RefreshFromDatabase();
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Reset failed ({error.GetType().Name}).");
                    ShowDataTools(active);
                    _content.AddChild(new Label { Text = T("No se pudo restablecer.", "Could not reset.") });
                }
            });
    }

    private void ConfirmDataChange(string title, string message, string action, Action confirmed)
    {
        var dialog = new ConfirmationDialog
        {
            Title = title, DialogText = message, OkButtonText = action, CancelButtonText = T("Cancelar", "Cancel"),
            Exclusive = true, Transient = true
        };
        var previousFocus = GetViewport().GuiGetFocusOwner();
        dialog.Confirmed += confirmed;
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
        dialog.PopupCentered(new Vector2I(500, 170));
        dialog.GetCancelButton().GrabFocus();
    }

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
            ApplyControls(_database.Preferences.GetControls());
            ShowProfiles(active);
        }
    }
}
