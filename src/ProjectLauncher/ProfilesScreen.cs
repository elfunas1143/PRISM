using Godot;
using ProjectLauncher.Core;
using System.Globalization;
using System.IO;

public partial class ProfilesScreen : CenterContainer
{
    private static readonly LauncherInterface[] Interfaces = [LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb, LauncherInterface.Panel, LauncherInterface.Wii, LauncherInterface.Spiral, .. LauncherInterfaces.Consoles];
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
        // Over the Grid's music panel its shortcut closes it, and the menu or the search opens over the Grid itself.
        if (_gridMusicClose is { } closeMusic && _windowLayer.Count == 0)
        {
            bool music = input.IsActionPressed("launcher_music");
            if (music || new[] { "launcher_universal", "launcher_search", "launcher_interfaces", "launcher_menu" }.Any(action => input.IsActionPressed(action)))
                closeMusic();
            if (music || input.IsActionPressed("launcher_inspect"))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (HandleUniversalShortcut(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // While a window is open nothing reaches the interface underneath.
        if (_windowLayer.Count > 0)
            return;
        if (input is InputEventKey { Pressed: true, Echo: false } key && LauncherInput.ShortcutKey(key) == (long)GridEditKey
            && GridEditKeyAvailable && FrontInterface() is { Type: LauncherInterface.Grid or LauncherInterface.Shelf } front
            && !(front.Type == LauncherInterface.Grid ? _gridEditing : _shelfEditState?.Invoke() is not null)
            && (_holdStartReady?.Invoke() ?? true) && _gridHoldStart is { } editGrid)
        {
            GetViewport().SetInputAsHandled();
            editGrid();
            return;
        }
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
            OpenMusicControls(listener);
            return;
        }
        // R2: the alternative keys open the universal menu at a section: F2 (interfaces) and F1 (settings).
        if (input.IsActionPressed("launcher_interfaces") && _back is not null && _store.GetActiveProfile() is { } profile)
        {
            GetViewport().SetInputAsHandled();
            ShowUniversalMenu(profile, GetViewport().GuiGetFocusOwner(), "interfaces");
            return;
        }
        if (_back is null)
            return;
        if (input.IsActionPressed("launcher_menu") && _store.GetActiveProfile() is { } active)
        {
            GetViewport().SetInputAsHandled();
            OpenSettingsDirectly(active);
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
        // R13: every text field opens the universal on-screen keyboard of this screen.
        TextEntry.Host = OpenKeyboard;
        TextEntry.ControllerActive = () => _lastInput == InputKind.Controller;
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
            // R2: installed builds keep their data in the local application data (the installer leaves a marker).
            var location = DataLocations.Resolve(OS.GetExecutablePath(), System.Environment.GetEnvironmentVariable(DataLocations.OverrideVariable),
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                System.Environment.GetEnvironmentVariable(DataLocations.LocalAppDataVariable));
            if (DataLocations.IsAutomatedRun(OS.GetCmdlineUserArgs()) && !location.Throwaway)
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
            // An installation from before R2 kept the data next to the program: it is copied once, checked, and kept.
            if (DataLocations.NeedsLegacyMove(location))
            {
                var moved = DataLocations.MoveLegacyData(location)!;
                GD.Print($"Installed data moved to the local application data: {moved.Files} file(s), schema {moved.SchemaVersion}.");
            }
            string directory = location.DataDirectory;
            _backupDirectory = location.BackupDirectory;
            _dataDirectory = Path.GetFullPath(directory);
            GD.Print($"Data folder: {location.Kind}.");
            _database = new LauncherDatabase(Path.Combine(directory, "launcher.sqlite"));
            _database.Sessions.CloseInterrupted();
            _store = _database.Profiles;
            _library = _database.Library;
            foreach (Action check in new Action[] { () => _library.RetireMissingLocalGames(),
                _database.Steam.CheckKnownInstallations, _database.Epic.CheckKnownInstallations })
            {
                try { check(); }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException or ArgumentException)
                {
                    GD.PushWarning($"Library startup check unavailable ({error.GetType().Name}).");
                }
            }
            _music = new LauncherMusic { Name = "LauncherMusic" };
            AddChild(_music);
            _music.Initialize(_database, () => _store.GetActiveProfile()?.Id);
            _music.Changed += AnnounceSong;
            GridAnalogFace.NowPlaying = () => _music.Playing && _music.Track is { } track
                ? (track.Title, track.Artist, _music.LengthMs > 0 ? (float)(_music.PositionMs / (double)_music.LengthMs) : 0)
                : null;
            InitializeYouTubeMusic();
            InitializeVideos();
            InitializeWindows();
            InstallOfficialPackages();
            InitializeControls();
            InitializeAudio();
            InitializeGraphics();
            var startArguments = OS.GetCmdlineUserArgs();
            // R16: the logo over black at every start (not in the captures and measurements, which need the screen).
            if (!startArguments.Any(argument => argument.Contains("gallery", StringComparison.Ordinal) || argument == "--benchmark"))
                ShowBootLogo();
            StartBackgroundWork();
            var active = _store.GetActiveProfile();
            // R2: the first run opens the setup wizard; later runs open the profile selector, even with one profile.
            if (_store.ListProfiles().Count == 0)
            {
                ApplyAppearance(DisplayPreferences.Default);
                ShowEditor();
            }
            else
                ShowProfileSelector();
            MarkBootReady();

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

            // R3: the Grid screenshots on a test library, only in a throwaway data folder (scripts/GridGallery.ps1).
            int gallery = Array.IndexOf(userArguments, "--grid-gallery");
            if (gallery >= 0 && gallery + 2 < userArguments.Length && active is null
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("grid-gallery-", StringComparison.Ordinal))
                _ = RunGridGallery(userArguments[gallery + 1], userArguments[gallery + 2]);

            // R4: the screenshots of the physical objects, only in a throwaway data folder (scripts/PhysicalGallery.ps1).
            int physical = Array.IndexOf(userArguments, "--physical-gallery");
            if (physical >= 0 && physical + 2 < userArguments.Length && active is null
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("physical-gallery-", StringComparison.Ordinal))
                _ = physical + 3 < userArguments.Length && userArguments[physical + 3].StartsWith("prisma-", StringComparison.Ordinal)
                    ? RunPrismGallery(userArguments[physical + 1], userArguments[physical + 2], userArguments[physical + 3]["prisma-".Length..])
                    : physical + 3 < userArguments.Length && userArguments[physical + 3] is ['c', 'o', 'n', 's', 'o', 'l', 'e', '-', ..] or "ps1" or "formats" or "shelf" or "xmb" or "resources" or "music" or "records" or "xmbmusic" or "xmbredesign" or "panel" or "panelmedia" or "panelmenus" or "panelsearch" or "paneltravel" or "wii" or "wiichannels" or "wiimedia" or "wiimenus" or "spiral" or "spiralmedia" or "spiralmenus" or "miniplayer" or "avatars" or "tv" or "settings" or "library" or "downloads" or "profiles" or "sounds" or "graphics" or "final" or "pages" or "editpanels" or "menus" or "wall" or "clocks" or "widgets"
                    ? RunPs1Gallery(userArguments[physical + 1], userArguments[physical + 2], userArguments[physical + 3])
                    : RunPhysicalGallery(userArguments[physical + 1], userArguments[physical + 2]);

            // Real YouTube verification, only in a throwaway data folder (scripts/YouTubeLive.ps1).
            if (OS.GetCmdlineUserArgs().Contains("--youtube-live-check")
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("youtube-live-", StringComparison.Ordinal))
                _ = RunYouTubeLiveCheck();

            if (OS.GetCmdlineUserArgs().Contains("--startup-smoke"))
            {
                // What a start shows with this data (counts only, no names): the wizard on a first run, else the selector.
                var shown = _store.GetActiveProfile();
                GD.Print($"Startup screen: {(_interfaceBrowser?.Name.ToString() ?? "ProfileEditor")}; profiles: {_store.ListProfiles().Count}; "
                    + $"games: {(shown is null ? 0 : _library.ListAll(shown.Id).Count)}.");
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

    /// <summary>
    /// The profile editor. Without a profile and a way back it is the first-run wizard, with the general setup
    /// (metadata, restoring a backup); a new profile from the selector or the menu only asks for the profile's own data.
    /// </summary>
    private void ClearScreen()
    {
        _gridMusicClose?.Invoke();
        _interfaceShortcut = false;
        _viewOptions = null;
        _inspect = null;
        _screenHints = null;
        _screenShortcut = null;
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

    private Button AddExit() => AddButton(T("Salir", "Exit"), QuitWithFade);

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
        LauncherInterface.Panel => T("Panel X", "Dashboard X"),
        LauncherInterface.Wii => T("Canales", "Channels"),
        LauncherInterface.Spiral => T("Espiral", "Spiral"),
        LauncherInterface.Spectrum => T("Espectro", "Spectrum"),
        LauncherInterface.Towers => T("Torres", "Towers"),
        LauncherInterface.Plaza => T("Plaza", "Square"),
        LauncherInterface.Cube => T("Cubo", "Cube"),
        LauncherInterface.Ship => T("Nave", "Ship"),
        LauncherInterface.Bubbles => T("Burbujas", "Bubbles"),
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
