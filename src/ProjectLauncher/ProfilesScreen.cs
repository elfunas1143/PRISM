using Godot;
using ProjectLauncher.Core;
using System.Globalization;
using System.IO;

public partial class ProfilesScreen : CenterContainer
{
    private static readonly LauncherInterface[] Interfaces = [LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb];
    private static readonly LauncherLanguage[] Languages = [LauncherLanguage.Spanish, LauncherLanguage.English];

    private readonly VBoxContainer _content = new()
    {
        CustomMinimumSize = new Vector2(440, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill
    };
    private readonly ScrollContainer _form = new()
    {
        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        FollowFocus = true,
        FocusMode = FocusModeEnum.None
    };
    private ProfileStore _store = null!;
    private LibraryStore _library = null!;
    private LauncherDatabase _database = null!;
    private string _backupDirectory = "";
    private LauncherLanguage _language = ProfileSettings.DetectLanguage(CultureInfo.CurrentUICulture);
    private Action? _back;
    private LauncherMusic _music = null!;

    public override void _UnhandledInput(InputEvent input)
    {
        // Typing never triggers a shortcut (I, O and the function keys are letters and keys of a text field too).
        if (input is InputEventKey && GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit && !input.IsActionPressed("ui_cancel"))
            return;
        if (HandleUniversalShortcut(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // While a window is open nothing reaches the interface underneath.
        if (_windowLayer.Count > 0)
            return;
        if (input.IsActionPressed("launcher_view_options") && _viewOptions is { } showOptions)
        {
            GetViewport().SetInputAsHandled();
            showOptions(GetViewport().GuiGetFocusOwner());
            return;
        }
        if (input.IsActionPressed("launcher_inspect") && _inspect is { } inspect)
        {
            GetViewport().SetInputAsHandled();
            inspect();
            return;
        }
        if (input.IsActionPressed("launcher_universal") && _store.GetActiveProfile() is { } user && _back is not null)
        {
            GetViewport().SetInputAsHandled();
            ShowUniversalMenu(user, GetViewport().GuiGetFocusOwner());
            return;
        }
        if (input.IsActionPressed("launcher_music") && _store.GetActiveProfile() is { } listener && _back is not null)
        {
            GetViewport().SetInputAsHandled();
            ShowMusicQuickMenu(listener);
            return;
        }
        if (input.IsActionPressed("launcher_interfaces") && _interfaceShortcut && _store.GetActiveProfile() is { } profile)
        {
            GetViewport().SetInputAsHandled();
            ShowInterfaceSelector(profile, GetViewport().GuiGetFocusOwner());
            return;
        }
        if (_back is null)
            return;
        if (input.IsActionPressed("launcher_menu") && _store.GetActiveProfile() is { } active)
        {
            GetViewport().SetInputAsHandled();
            ShowProfiles(active);
        }
        else if (input.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            _back();
        }
    }

    public override void _Ready()
    {
        // Packaging builds the official community package with the exported program, then quits.
        var arguments = OS.GetCmdlineUserArgs();
        int official = Array.IndexOf(arguments, "--build-official-package");
        if (official >= 0 && official + 1 < arguments.Length)
        {
            bool built = BuildOfficialPackage(arguments[official + 1]);
            GD.Print(built ? "PROJECT_LAUNCHER_OFFICIAL_PACKAGE_OK" : "PROJECT_LAUNCHER_OFFICIAL_PACKAGE_FAILED");
            GetTree().Quit(built ? 0 : 1);
            return;
        }
        int render = Array.IndexOf(arguments, "--render-official-models");
        if (render >= 0 && render + 1 < arguments.Length)
        {
            _ = RenderOfficialModels(arguments[render + 1]);
            return;
        }
        // Packaging also writes the engine's licenses next to the program.
        int licenses = Array.IndexOf(arguments, "--write-godot-licenses");
        if (licenses >= 0 && licenses + 1 < arguments.Length)
        {
            bool written = WriteGodotLicenses(arguments[licenses + 1]);
            GD.Print(written ? "PROJECT_LAUNCHER_LICENSES_OK" : "PROJECT_LAUNCHER_LICENSES_FAILED");
            GetTree().Quit(written ? 0 : 1);
            return;
        }
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!DisplayServer.GetName().Equals("headless", StringComparison.Ordinal))
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

        AddChild(_form);
        _form.AddChild(_content);
        _content.MinimumSizeChanged += RefreshFormSize;
        Resized += RefreshFormSize;
        RefreshFormSize();
        // The interface asks for the whole window as its minimum size, so the screen itself cannot shrink with the
        // window: the window's own size change drives the layout.
        GetViewport().SizeChanged += RefreshFormSize;
        GetViewport().SizeChanged += RefreshUiScale;
        _uiScale = UiScaleFor(GetViewportRect().Size);
        try
        {
            // R1: development builds share the repository's user-data folder; distributed builds keep data next to
            // the program; PROJECT_LAUNCHER_DATA points tests and measurements to throwaway folders.
            var location = DataLocations.Resolve(OS.GetExecutablePath(), System.Environment.GetEnvironmentVariable(DataLocations.OverrideVariable));
            if (DataLocations.IsAutomatedRun(OS.GetCmdlineUserArgs()) && location.Kind != DataLocationKind.Override)
            {
                GD.PushError($"Automatic checks need a throwaway data folder in PROJECT_LAUNCHER_DATA; the user's library is never used (data folder: {location.Kind}).");
                GetTree().Quit(2);
                return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--migrate-user-data") is int migrate and >= 0)
            {
                MigrateUserData(location, OS.GetCmdlineUserArgs().ElementAtOrDefault(migrate + 1));
                return;
            }
            string directory = location.DataDirectory;
            _dataLocation = location;
            _backupDirectory = location.BackupDirectory;
            _dataDirectory = Path.GetFullPath(directory);
            GD.Print($"Data folder: {location.Kind}.");
            _database = new LauncherDatabase(Path.Combine(directory, "launcher.sqlite"));
            _database.Sessions.CloseInterrupted();
            _store = _database.Profiles;
            _library = _database.Library;
            _music = new LauncherMusic { Name = "LauncherMusic" };
            AddChild(_music);
            _music.Initialize(_database, () => _store.GetActiveProfile()?.Id);
            InitializeYouTubeMusic();
            InitializeVideos();
            InitializeWindows();
            InstallOfficialPackages();
            InitializeControls();
            StartBackgroundWork();
            var active = _store.GetActiveProfile();
            if (active is null)
            {
                ApplyAppearance(DisplayPreferences.Default);
                ShowEditor();
            }
            else
                ShowStartupInterface(active);

            if (OS.GetCmdlineUserArgs().Contains("--controller-smoke") && active is null
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("controller-test-", StringComparison.Ordinal))
                _ = RunControllerSmoke();

            // Performance measurement on a synthetic library, only in a throwaway data folder (scripts/Benchmark.ps1).
            var userArguments = OS.GetCmdlineUserArgs();
            int benchmark = Array.IndexOf(userArguments, "--benchmark");
            if (benchmark >= 0 && benchmark + 1 < userArguments.Length
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("benchmark-", StringComparison.Ordinal))
            {
                int games = Array.IndexOf(userArguments, "--games") is int at and >= 0 && at + 1 < userArguments.Length
                    && int.TryParse(userArguments[at + 1], out int parsed) ? Math.Clamp(parsed, 1, 50000) : 2000;
                _ = RunBenchmark(userArguments[benchmark + 1], games);
            }

            // Real YouTube verification, only in a throwaway data folder (scripts/YouTubeLive.ps1).
            if (OS.GetCmdlineUserArgs().Contains("--youtube-live-check")
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("youtube-live-", StringComparison.Ordinal))
                _ = RunYouTubeLiveCheck();

            if (OS.GetCmdlineUserArgs().Contains("--startup-smoke"))
            {
                GD.Print("PROJECT_LAUNCHER_STARTUP_OK");
                GetTree().Quit();
            }
        }
        catch (UnsupportedSchemaException)
        {
            _content.AddChild(new Label { Text = T("Estos datos requieren una versión más reciente.", "This data requires a newer version.") });
            AddExit();
        }
        catch (Exception error)
        {
            GD.PushError($"Profile initialization failed ({error.GetType().Name}).");
            _content.AddChild(new Label { Text = T("No se pudieron abrir los datos locales.", "Could not open local data.") });
            AddExit();
        }
    }

    private DataLocation? _dataLocation;

    /// <summary>
    /// <c>--migrate-user-data &lt;data folder&gt;</c> (scripts/MigrateUserData.ps1): copies a portable build's data into the
    /// persistent folder of development builds, checks it and quits. It never overwrites a library.
    /// </summary>
    private void MigrateUserData(DataLocation location, string? source)
    {
        try
        {
            if (location.Kind != DataLocationKind.Development || string.IsNullOrWhiteSpace(source))
                throw new DataMigrationException("Migration needs a development build and a source data folder.");
            var report = UserDataMigration.Migrate(source, location.DataDirectory);
            GD.Print($"Migrated {report.Files} file(s), {report.Bytes} bytes, schema {report.SchemaVersion}, "
                + $"{report.Rows.GetValueOrDefault("profiles")} profile(s), {report.Rows.GetValueOrDefault("games")} game(s).");
            GD.Print("PROJECT_LAUNCHER_MIGRATION_OK");
            GetTree().Quit(0);
        }
        catch (Exception error) when (error is DataMigrationException or IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PrintErr($"Migration refused: {error.Message}");
            GD.Print("PROJECT_LAUNCHER_MIGRATION_FAILED");
            GetTree().Quit(1);
        }
    }

    private void ShowProfiles(LauncherProfile active)
    {
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        _back = null;
        ClearScreen();
        _interfaceShortcut = true;
        var title = new Label { Text = T("Perfiles locales", "Local profiles") };
        title.AddThemeFontSizeOverride("font_size", HeadingSize);
        _content.AddChild(title);
        _content.AddChild(new Label { Text = T("Perfil activo", "Active profile") });
        var picker = new OptionButton();
        foreach (var profile in _store.ListProfiles())
        {
            picker.AddItem(profile.Name);
            int index = picker.ItemCount - 1;
            picker.SetItemMetadata(index, profile.Id);
            if (profile.Id == active.Id)
                picker.Select(index);
        }

        _content.AddChild(picker);
        _content.AddChild(new Label { Text = T("Interfaz de inicio guardada", "Saved startup interface") + " · " + InterfaceName(active.Settings.StartupInterface) });
        var errorLabel = new Label();
        picker.ItemSelected += index =>
        {
            try
            {
                _store.Activate(picker.GetItemMetadata((int)index).AsInt64());
                // Listening belongs to a profile: the new profile starts silent with its own player settings.
                _music.Stop();
                _music.LoadPreferences();
                ShowStartupInterface(_store.GetActiveProfile()!);
            }
            catch (Exception error)
            {
                GD.PushError($"Profile activation failed ({error.GetType().Name}).");
                errorLabel.Text = T("No se pudo cambiar de perfil.", "Could not switch profiles.");
                picker.Select(Enumerable.Range(0, picker.ItemCount).First(i => picker.GetItemMetadata(i).AsInt64() == active.Id));
            }
        };
        var switchInterface = new Button { Text = T("Cambiar de interfaz", "Switch interface") };
        switchInterface.Pressed += () => ShowInterfaceSelector(active, switchInterface);
        _content.AddChild(switchInterface);
        AddButton(T("Biblioteca de juegos", "Game library"), () => ShowLibrary(active));
        AddButton(T("Emuladores", "Emulators"), () => ShowEmulators(active));
        AddButton(T("Estadísticas de juego", "Game statistics"), () => ShowStatistics(active));
        AddButton(T("Nuevo perfil", "New profile"), () => ShowEditor(previous: active));
        AddButton(T("Ajustes del perfil", "Profile settings"), () => ShowEditor(editing: active, previous: active));
        AddButton(T("Repetir asistente", "Run setup again"), () => ShowEditor(editing: active, previous: active, repeat: true));
        AddButton(T("Controles", "Controls"), () => ShowControls(active));
        AddButton(T("Respaldo y restablecimiento", "Backup and reset"), () => ShowDataTools(active));
        AddButton(T("Almacenamiento", "Storage"), () => ShowStorage(active));
        AddButton(T("Descargas de recursos", "Resource downloads"), () => ShowDownloads(active));
        var artworkRegion = new Button { Text = T("Región del arte", "Artwork region") };
        _content.AddChild(artworkRegion);
        artworkRegion.Pressed += () => ShowArtworkRegion(null, artworkRegion);
        var provider = new Button { Text = T("Fuentes de metadatos", "Metadata sources") };
        provider.Pressed += () => ShowMetadataPreferences(_database.Metadata.Preferences,
            preferences => _database.Metadata.Preferences = preferences, provider);
        _content.AddChild(provider);
        AddButton(T("Acerca de", "About"), () => ShowAbout(active));
        _content.AddChild(errorLabel);
        AddExit();
        picker.GrabFocus();
    }

    private void ShowEditor(LauncherProfile? editing = null, LauncherProfile? previous = null, bool repeat = false)
    {
        ClearScreen();
        var settings = editing?.Settings ?? new ProfileSettings(_language, LauncherInterface.Grid, LauncherInterface.Grid);
        _language = settings.Language;
        var title = new Label();
        title.AddThemeFontSizeOverride("font_size", HeadingSize);
        var languageLabel = new Label();
        var languagePicker = new OptionButton();
        languagePicker.AddItem("Español");
        languagePicker.AddItem("English");
        languagePicker.Select(System.Array.IndexOf(Languages, _language));
        var name = new LineEdit { MaxLength = 64, Text = editing?.Name ?? "", Editable = editing is null };
        var keyboard = editing is null ? TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish) : null;
        var interfaceLabel = new Label();
        var startupLabel = new Label();
        var startup = new OptionButton();
        var startupChoice = settings.StartupInterface;
        var checks = Interfaces.Select(value => new CheckBox { ButtonPressed = settings.Interfaces.HasFlag(value) }).ToArray();
        var gridPreview = new Button();
        var shelfPreview = new Button();
        var xmbPreview = new Button();
        var status = new Label();
        var display = settings.Display;
        gridPreview.Pressed += () => ShowInterfacePreview(LauncherInterface.Grid, editing, display, gridPreview);
        shelfPreview.Pressed += () => ShowInterfacePreview(LauncherInterface.Shelf, editing, display, shelfPreview);
        xmbPreview.Pressed += () => ShowInterfacePreview(LauncherInterface.Xmb, editing, display, xmbPreview);
        var appearance = new Button();
        appearance.Pressed += () => ShowAppearancePreview(display, choice => display = choice, appearance);
        var resourceSettings = settings.Resources;
        MetadataPreferences originalMetadata = _database.Metadata.Preferences;
        MetadataPreferences metadata = previous is null ? originalMetadata with { Mode = MetadataMode.Automatic } : originalMetadata;
        var provider = new Button();
        provider.Pressed += () => ShowMetadataPreferences(metadata, selected =>
        {
            metadata = selected;
            UpdateProviderLabel();
        }, provider);
        var storage = new Button();
        storage.Pressed += () => ShowResourcePreferences(editing, EnabledInterfaces(), resourceSettings,
            value => resourceSettings = value, storage);
        var restore = new Button { Visible = previous is null || repeat };
        restore.Pressed += () => ShowDataTools(previous);
        var save = new Button();
        var back = new Button { Visible = previous is not null };

        _content.AddChild(title);
        _content.AddChild(languageLabel);
        _content.AddChild(languagePicker);
        _content.AddChild(name);
        if (keyboard is not null)
            _content.AddChild(keyboard);
        _content.AddChild(interfaceLabel);
        foreach (var check in checks)
            _content.AddChild(check);
        _content.AddChild(gridPreview);
        _content.AddChild(shelfPreview);
        _content.AddChild(xmbPreview);
        _content.AddChild(startupLabel);
        _content.AddChild(startup);
        _content.AddChild(appearance);
        _content.AddChild(storage);
        _content.AddChild(provider);
        _content.AddChild(status);
        _content.AddChild(save);
        _content.AddChild(restore);
        _content.AddChild(back);
        var exit = AddExit();

        void RefreshText()
        {
            title.Text = editing is null || repeat ? T("Configura tu perfil", "Set up your profile") : T("Ajustes del perfil", "Profile settings");
            languageLabel.Text = T("Idioma", "Language");
            name.PlaceholderText = T("Nombre del perfil", "Profile name");
            if (keyboard is not null)
                TextEntry.UpdateLabel(keyboard, _language == LauncherLanguage.Spanish);
            interfaceLabel.Text = T("Interfaces habilitadas", "Enabled interfaces");
            startupLabel.Text = T("Interfaz de inicio", "Startup interface");
            gridPreview.Text = T("Vista previa de Cuadrícula", "Preview Grid");
            shelfPreview.Text = T("Vista previa de Librero", "Preview Shelf");
            xmbPreview.Text = T("Vista previa de XMB", "Preview XMB");
            save.Text = T("Guardar perfil", "Save profile");
            appearance.Text = T("Apariencia", "Appearance");
            storage.Text = T("Recursos y descargas", "Resources and downloads");
            UpdateProviderLabel();
            restore.Text = T("Restaurar respaldo", "Restore backup");
            back.Text = T("Volver", "Back");
            exit.Text = T("Salir", "Exit");
            RefreshInputHints();
            startup.Clear();
            for (int index = 0; index < Interfaces.Length; index++)
            {
                checks[index].Text = InterfaceName(Interfaces[index]);
                if (!checks[index].ButtonPressed)
                    continue;

                int id = (int)Interfaces[index];
                startup.AddItem(InterfaceName(Interfaces[index]), id);
                if (Interfaces[index] == startupChoice)
                    startup.Select(startup.ItemCount - 1);
            }

            if (startup.ItemCount > 0)
            {
                if (startup.Selected < 0)
                    startup.Select(0);
                startupChoice = (LauncherInterface)startup.GetSelectedId();
            }
            startup.Disabled = startup.ItemCount == 0;
            save.Disabled = startup.Disabled;
            storage.Disabled = startup.Disabled;
            status.Text = startup.Disabled ? T("Activa al menos una interfaz.", "Enable at least one interface.") : "";
        }

        languagePicker.ItemSelected += index =>
        {
            _language = Languages[index];
            RefreshText();
        };
        startup.ItemSelected += _ => startupChoice = (LauncherInterface)startup.GetSelectedId();
        foreach (var check in checks)
            check.Toggled += _ => RefreshText();
        _back = previous is null ? null : () => ShowProfiles(previous);
        back.Pressed += () => _back?.Invoke();
        save.Pressed += () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                status.Text = T("Escribe un nombre para el perfil.", "Enter a profile name.");
                name.GrabFocus();
                return;
            }

            var updated = new ProfileSettings(_language, EnabledInterfaces(), startupChoice)
            {
                Display = display,
                Resources = resourceSettings
            };
            if (editing is not null && ResourceKinds.Any(kind => settings.Resources.Allows(settings.Interfaces, kind)
                && !updated.Resources.Allows(updated.Interfaces, kind)))
                ConfirmDisabledResources(Persist, save);
            else
                Persist(false);

            void Persist(bool cleanDisabled)
            {
                try
                {
                    MetadataPreferences? selected = metadata == originalMetadata ? null : metadata;
                    if (editing is null)
                    {
                        _store.CreateAndActivate(name.Text, updated, metadataPreferences: selected);
                        _music.Stop();
                        _music.LoadPreferences();
                    }
                    else
                        _store.UpdateSettings(editing.Id, updated, cleanDisabled, metadataPreferences: selected);
                    var active = _store.GetActiveProfile()!;
                    if (editing is null)
                        ShowStartupInterface(active);
                    else
                        ShowProfiles(active);
                }
                catch (Exception error)
                {
                    GD.PushError($"Profile save failed ({error.GetType().Name}).");
                    status.Text = T("No se pudo guardar el perfil.", "Could not save the profile.");
                }
            }
        };

        RefreshText();
        languagePicker.GrabFocus();

        void UpdateProviderLabel() =>
            provider.Text = $"{T("Metadatos", "Metadata")} · {ModeLabel(metadata.Mode)}";

        LauncherInterface EnabledInterfaces()
        {
            LauncherInterface enabled = 0;
            for (int index = 0; index < Interfaces.Length; index++)
            {
                if (checks[index].ButtonPressed)
                    enabled |= Interfaces[index];
            }
            return enabled;
        }
    }

    private void ClearScreen()
    {
        _interfaceShortcut = false;
        _viewOptions = null;
        _inspect = null;
        ClearShell();
        CloseInspection();
        if (_interfaceBrowser is not null)
        {
            RemoveChild(_interfaceBrowser);
            _interfaceBrowser.QueueFree();
            _interfaceBrowser = null;
        }
        _form.Show();
        _connectedControllersLabel = null;
        RefreshInputHints();
        TransitionScreen();
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
        _form.ScrollVertical = 0;
    }

    private void RefreshFormSize()
    {
        Vector2 viewport = GetViewportRect().Size;
        // R1: an interface fills the whole window; it has no frame or margins around it.
        if (_interfaceBrowser is not null)
            _interfaceBrowser.CustomMinimumSize = viewport;
        // The screen centres its children at their minimum size, so the inspection asks for the whole window.
        if (_inspection is not null)
            _inspection.CustomMinimumSize = viewport;
        Vector2 minimum = _content.GetCombinedMinimumSize();
        float maxHeight = Mathf.Max(1, viewport.Y - 64);
        float scrollbar = minimum.Y > maxHeight ? _form.GetVScrollBar().GetCombinedMinimumSize().X : 0;
        _form.CustomMinimumSize = new Vector2(
            Mathf.Min(minimum.X + scrollbar, Mathf.Max(1, viewport.X - 32)),
            Mathf.Min(minimum.Y, maxHeight));
    }

    private Button AddExit() => AddButton(T("Salir", "Exit"), () => GetTree().Quit());

    private Button AddButton(string title, Action click)
    {
        var button = new Button { Text = title };
        button.Pressed += click;
        _content.AddChild(button);
        return button;
    }

    private string T(string spanish, string english) => _language == LauncherLanguage.Spanish ? spanish : english;

    private string InterfaceName(LauncherInterface value) => value switch
    {
        LauncherInterface.Grid => T("Cuadrícula", "Grid"),
        LauncherInterface.Shelf => T("Librero", "Shelf"),
        LauncherInterface.Xmb => "XMB",
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
