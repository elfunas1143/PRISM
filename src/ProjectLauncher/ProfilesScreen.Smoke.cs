using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;
using System.IO;

public partial class ProfilesScreen
{
    private string? _smokeCharacter;

    /// <summary>Every popup of the launcher, nested windows included (R2: a window opened over another is its child).</summary>
    private IEnumerable<PopupPanel> AllPopups() => FindChildren("*", "PopupPanel", true, false).OfType<PopupPanel>();

    private async Task RunControllerSmoke()
    {
        int device = Enumerable.Range(0, 16).First(id => !Input.GetConnectedJoypads().Contains(id));
        var shellLaunches = new List<string>();
        // Links and store URIs are recorded, never handed to Windows; direct programs still start for real.
        _startGame = plan =>
        {
            if (!plan.Ready || !plan.UseShell)
                return GameLauncher.Start(plan);
            shellLaunches.Add(plan.Target);
            return new LaunchResult(plan, null, LaunchProblem.None);
        };
        // F12-05: every dialog the regression opens is checked for focusable controls without an accessible name.
        var unnamed = new SortedSet<string>(StringComparer.Ordinal);
        var audited = new HashSet<string>(StringComparer.Ordinal);
        void WatchDialog(Node node)
        {
            if (node is not Window window || node == GetWindow())
                return;
            window.VisibilityChanged += () =>
            {
                if (!IsInstanceValid(window) || !window.Visible || !IsInsideTree())
                    return;
                GetTree().CreateTimer(0.1).Timeout += () =>
                {
                    if (IsInstanceValid(window) && window.Visible && audited.Add(window.Name))
                        foreach (string missing in Unnamed(window))
                            unnamed.Add($"{window.Name}/{missing}");
                };
            };
        }
        GetTree().NodeAdded += WatchDialog;
        GetTree().ProcessFrame += AuditFocusNavigation;
        try
        {
            await Frame();
            // R16: the start shows the logo over black while the start screen is built under it, without waiting.
            Require(_bootLayer is not null && BootReadyMs < 1500, $"the logo covers the start while the first screen is built ({BootReadyMs} ms)");
            // R15: the setup assistant is a full screen of steps with a progress bar, the first one the profile.
            Require(_interfaceBrowser?.Name == "SetupWizard" && WizardStep() == 1 && FindChildrenIn<HBoxContainer>(SmokeScreen).Single(steps => steps.Name == "WizardProgress").AccessibilityName
                is "Paso 1 de 4 · Perfil" or "Step 1 of 4 · Profile", "the first start opens the setup assistant at its first step");
            LineEdit WizardName() => FindChildrenIn<LineEdit>(SmokeScreen).Single();
            Require(WizardName().HasFocus(), "initial focus");
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "WizardLanguage0", "right goes from the name to the languages");
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.A);
            Require(_language == LauncherLanguage.English && GetViewport().GuiGetFocusOwner()?.Name == "WizardLanguage1"
                && FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "WizardNext").Text == "Next", "A changes the language at once and keeps the selection");
            await Tap(JoyButton.DpadLeft);
            await Tap(JoyButton.A);
            Require(_language == LauncherLanguage.Spanish, "the language goes back to Spanish");

            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.LeftX, AxisValue = -1 });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.LeftX, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
            var name = WizardName();
            Require(name.HasFocus(), "left stick moves focus to the name");
            await Tap(JoyButton.A);
            // R13: the PlayStation 5 style keyboard, a universal window with a QWERTY layout.
            PopupPanel? Keyboard() => AllPopups().SingleOrDefault(popup => popup.Name == "OnScreenKeyboard" && popup.Visible);
            Require(Keyboard() is not null, "A opens the keyboard from text field");
            await Tap(JoyButton.A);
            await Tap(JoyButton.B);
            Require(name.Text.Length == 0 && Keyboard() is null && name.HasFocus(), "B cancels the on-screen keyboard without saving and returns to the field");
            await Tap(JoyButton.A);
            var keyboard = Keyboard()!;
            Button KeyboardKey(string key) => FindChildrenIn<Button>(keyboard).Single(button => button.Name == key);
            Require(KeyboardKey("Key0_0").HasFocus() && KeyboardKey("Key0_0").Text == "1" && KeyboardKey("Key1_0").Text == "q"
                && KeyboardKey("Key2_9").Text == "ñ", "the keyboard receives focus on a QWERTY layout with ñ");
            KeyboardKey("Key2_0").GrabFocus();
            await Tap(JoyButton.A);
            await Tap(JoyButton.Y);
            await Tap(JoyButton.A);
            await Tap(JoyButton.X);
            await Tap(JoyButton.X);
            var typed = FindChildrenIn<LineEdit>(keyboard).Single(field => field.Name == "KeyboardText");
            Require(typed.Text == "a", $"the controller types, adds a space and deletes on the keyboard ({typed.Text})");
            KeyboardKey("KeyShift").GrabFocus();
            await Tap(JoyButton.A);
            KeyboardKey("Key1_0").GrabFocus();
            await Tap(JoyButton.A);
            Require(typed.Text == "aQ" && KeyboardKey("Key1_0").Text == "q", "shift writes one capital letter");
            KeyboardKey("KeySymbols").GrabFocus();
            await Tap(JoyButton.A);
            Require(KeyboardKey("Key2_0").Text == "á", "the symbols layer offers the accents");
            KeyboardKey("Key2_0").GrabFocus();
            await Tap(JoyButton.A);
            Require(typed.Text == "aQá", "the controller writes an accented letter");
            await Tap(JoyButton.X);
            await Tap(JoyButton.X);
            KeyboardKey("KeyDone").GrabFocus();
            await Tap(JoyButton.A);
            Require(name.Text == "a" && Keyboard() is null, "keyboard commits typed characters");

            // Every interface is chosen in the strip and previewed from its options.
            async Task PreviewInterface(LauncherInterface type)
            {
                await WizardTo(2);
                FindChildrenIn<Button>(SmokeScreen).Single(card => card.Name == $"WizardCard{type}").GrabFocus();
                await FocusAndConfirmNamed("WizardPreview");
            }
            await PreviewInterface(LauncherInterface.Grid);
            var gridPreview = AllPopups().Single(panel => panel.Name == "GridPreview");
            var previewTiles = FindChildrenIn<GridSurface>(gridPreview).Single();
            var previewTitle = FindChildrenIn<Label>(gridPreview).Single(label => label.Name == "GridSelectionTitle");
            var originalPreviewTitle = previewTitle.Text;
            Require(previewTiles.TileCount == 3 && previewTiles.ContainsFocus, "the assistant opens the real grid with sample games when empty");
            // Headless windows can be one pixel wide, so try the next row if the tiles use one column.
            await Tap(JoyButton.DpadRight);
            if (previewTitle.Text == originalPreviewTitle)
                await Tap(JoyButton.DpadDown);
            Require(previewTitle.Text != originalPreviewTitle && _library.ListPage().Entries.Count == 0, "preview navigation changes the display without importing samples");
            await Tap(JoyButton.B);
            Require(WizardStep() == 2 && (!IsInstanceValid(gridPreview) || !gridPreview.Visible), "closing the preview preserves the setup draft");

            await PreviewInterface(LauncherInterface.Xmb);
            var xmbPreview = AllPopups().Single(panel => panel.Name == "XmbPreview");
            var previewXmbTitle = FindChildrenIn<Label>(xmbPreview).Single(label => label.Name == "XmbSelectedTitle");
            var originalXmbTitle = previewXmbTitle.Text;
            await Tap(JoyButton.DpadUp);
            Require(previewXmbTitle.Text != originalXmbTitle && _library.ListPage().Entries.Count == 0, "XMB preview navigates without importing examples");
            await Tap(JoyButton.B);
            Require(WizardStep() == 2 && (!IsInstanceValid(xmbPreview) || !xmbPreview.Visible), "closing XMB preserves the setup draft");

            GD.Print("Controller smoke: opening Shelf preview.");
            await PreviewInterface(LauncherInterface.Shelf);
            var shelfPreview = AllPopups().Single(panel => panel.Name == "ShelfPreview");
            var previewShelfTitle = FindChildrenIn<Label>(shelfPreview).Single(label => label.Name == "ShelfSelectedTitle");
            var originalShelfTitle = previewShelfTitle.Text;
            await Tap(JoyButton.DpadLeft);
            Require(previewShelfTitle.Text != originalShelfTitle && _library.ListPage().Entries.Count == 0, "Shelf preview browses sample cards in the real scene");
            await Tap(JoyButton.B);
            Require(WizardStep() == 2 && (!IsInstanceValid(shelfPreview) || !shelfPreview.Visible), "closing Shelf preserves the setup draft");
            GD.Print("Controller smoke: Shelf preview and return OK.");

            // Confirm on an interface goes to its switch.
            FindChildrenIn<Button>(SmokeScreen).Single(card => card.Name == "WizardCardShelf").GrabFocus();
            await Tap(JoyButton.A);
            var useShelf = FindChildrenIn<Button>(SmokeScreen).Single(row => row.Name == "WizardUse");
            Require(useShelf.HasFocus() && !useShelf.ButtonPressed, "Confirm on an interface goes to its options");
            await Tap(JoyButton.A);
            Require(useShelf.ButtonPressed, "A switches the interface on");
            await CheckWizardR15();
            // Before the first profile exists Tab does not open the menu, so the assistant does not offer it.
            Require(!HintText.Contains(" Menú", StringComparison.Ordinal) && !HintText.Contains(" Menu", StringComparison.Ordinal),
                $"the first setup does not show the menu key ({HintText})");
            await WizardTo(4);
            await FocusAndConfirm("Guardar perfil", "Save profile");
            LauncherProfile profile = _store.GetActiveProfile() ?? throw new InvalidOperationException("no saved profile");
            Require(profile.Name == "a" && profile.Settings.Interfaces.HasFlag(LauncherInterface.Shelf), "A saves profile choices");
            Require(_store.GetAvatar(profile.Id).Preset == _smokeCharacter && Characters.Find(_smokeCharacter) is not null
                && ProfileAvatarTexture(profile.Id, 96) is not null, $"the character avatar chosen in the assistant is saved with the profile ({_smokeCharacter})");
            await FinishTutorial(profile, LauncherInterface.Grid, keyboardFirst: true);
            await CheckUniversalMenuR2(profile);
            await CheckAudioR16(profile);
            await CheckGraphicsR17(profile);
            await CheckFileBrowserR18();

            await MenuTo("UniversalLibrary", "LibraryManage");
            await FocusAndConfirm("Añadir juego", "Add game");
            await FocusAndConfirm("Ejecutable o acceso directo", "Executable or shortcut");
            Require(FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "ImportBrowse").HasFocus(), "choosing where a game comes from leads to its form");
            await Tap(JoyButton.B);
            await Until(() => _interfaceBrowser?.Name == "LibraryScreen" && GetViewport().GuiGetFocusOwner()?.Name == "LibraryAdd" && _windowLayer.Count == 0,
                "B closes the window and returns to the library");
            await FocusAndConfirm("Añadir juego", "Add game");

            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string fixture = Path.Combine(directory, "ControllerFixture.exe");
            File.WriteAllText(fixture, "Synthetic file; never execute.");
            FindChildrenIn<LineEdit>(SmokeScreen).First().Text = fixture;
            await FocusAndConfirm("Importar", "Import");

            for (int frame = 0; frame < 180 && _library.ListPage().Entries.Count == 0; frame++)
                await Frame();
            Require(_library.ListPage().Entries.Single().Title == "ControllerFixture", "controller confirms real library import");
            await CloseAddGame();
            var imported = _library.ListPage().Entries.Single();
            Require(_database.Metadata.Review(imported.Id)?.State == MetadataState.Waiting, "the assistant default queues an automatic lookup");
            await MenuTo("UniversalLibrary", "LibraryManage");
            Require(_interfaceBrowser?.Name == "LibraryScreen" && LibraryRows().Count == 1 && LibraryRows()[0].HasFocus(),
                "the library is a full screen with the game selected");
            await Tap((JoyButton)_controls.Confirm);
            Require(_interfaceBrowser?.Name == "GameDetailsScreen" && FindChildrenIn<SubViewportContainer>(SmokeScreen).Any(view => view.Name == "DetailsModel"),
                "confirming a game opens its details with the 3D box");
            var playButton = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "PlayGame");
            Require(playButton.HasFocus() && playButton.Text is "Jugar" or "Play", "the game details open with Play focused");
            var detailsTabs = FindChildrenIn<Button>(SmokeScreen).Where(button => button.Name.ToString().StartsWith("DetailsTab")).ToArray();
            detailsTabs[0].GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(detailsTabs[1].HasFocus() && detailsTabs.Where(tab => tab.ButtonPressed).SequenceEqual([detailsTabs[1]]),
                "moving to the metadata tab releases the previous game details tab");
            await Tap(JoyButton.DpadLeft);
            Require(detailsTabs[0].HasFocus() && detailsTabs.Where(tab => tab.ButtonPressed).SequenceEqual([detailsTabs[0]]),
                "returning to General leaves only General selected");
            playButton.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var launchStatus = FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "LaunchStatus");
            Require(launchStatus.Text.Contains("programa de Windows") || launchStatus.Text.Contains("Windows program"),
                "a file that is not a program shows a basic error without asking Windows to run it");
            Require(File.ReadAllText(Path.Combine(directory, "logs", "launch.log")).Contains("InvalidExecutable"),
                "the failed launch is written to the technical log");
            Require(_database.Sessions.Get(profile.Id, imported.Id).Launches == 0 && !_gameRunning && RenderingServer.RenderLoopEnabled,
                "a failed launch records no session and keeps drawing");
            await _database.Metadata.RunNextAsync(new FixtureMetadataProvider());
            await Until(() => FindChildrenIn<PrismLine>(SmokeScreen).Count(line => line.Name.ToString().StartsWith("MetadataMatch")) == 1,
                "metadata suggestions appear in the game details");
            Require(_database.Metadata.GetDetails(imported.Id).ReleaseYear == "", "a suggestion does not edit the game");
            Require(_database.Metadata.GetDetails(imported.Id).ExternalRatings == "", "external ratings wait for approval");
            // 2026-12-24: the decision stays at the foot of the metadata tab, and choosing the suggestion leads to it.
            detailsTabs[1].GrabFocus();
            await Frame();
            Reveal(FindChildrenIn<PrismLine>(SmokeScreen).Single(line => line.Name.ToString().StartsWith("MetadataMatch"))).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(FindChildrenIn<Button>(SmokeScreen).Single(button => button.HasFocus()) is { Text: "Usar esta ficha" or "Use these details" } use
                && use.IsVisibleInTree(), $"choosing the suggestion goes to «Usar esta ficha», in view (focus on {GetViewport().GuiGetFocusOwner()?.Name} {GetViewport().GuiGetFocusOwner()?.GetGlobalRect()} of {GetViewportRect().Size})");
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Metadata.GetDetails(imported.Id) is { ReleaseYear: "2007", ExternalRatings: "90/100" },
                "controller approves the selected metadata and its external rating");
            await FocusAndConfirm("Editar campos", "Edit fields");
            var detailsPopup = AllPopups().Single(popup => popup.Name == "MetadataEditor");
            var saveDetails = InWindow<Button>(detailsPopup, "Apply");
            var extendedFields = FindChildrenIn<LineEdit>(detailsPopup).ToDictionary(field => field.Name.ToString());
            extendedFields[nameof(MetadataField.Franchise)].Text = "Fixture series";
            extendedFields[nameof(MetadataField.DiscCount)].Text = "2";
            extendedFields[nameof(MetadataField.ExternalRatings)].Text = "87/100";
            InWindow<Button>(detailsPopup, "MetadataGroup2").GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(extendedFields[nameof(MetadataField.Players)].HasFocus(), "right from a group of fields reaches its first field");
            extendedFields[nameof(MetadataField.ExternalRatings)].GrabFocus();
            await Tap(JoyButton.DpadDown);
            Require(saveDetails.HasFocus(), "controller reaches the pinned Save button from the final metadata field");
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Metadata.GetDetails(imported.Id) is { Franchise: "Fixture series", DiscCount: "2", ReleaseYear: "2007", ExternalRatings: "87/100" },
                "new manual metadata saves alongside previously approved values");
            await FocusAndConfirm("Mis datos", "My details");
            var personalPopup = AllPopups().Single(popup => popup.Name == "PersonalGameDetails");
            Require(InWindow<Button>(personalPopup, "PersonalRating1").HasFocus(), "my details open at the rating");
            for (int index = 0; index < 3; index++)
                await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            Require(personalPopup.GuiGetFocusOwner()?.Name.ToString().StartsWith("PersonalStatus") == true, "the controller moves from the rating to the status");
            InWindow<Button>(personalPopup, "PersonalStatusPlaying").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            Require(InWindow<Button>(personalPopup, "PersonalFavorite").HasFocus(), "the controller moves from the status to the favourite");
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            var savePersonal = InWindow<Button>(personalPopup, "Apply");
            Require(savePersonal.HasFocus(), "the controller reaches Save after the favourite");
            await Tap((JoyButton)_controls.Confirm);
            Require(_library.GetPersonalDetails(profile.Id, imported.Id) is { Favorite: true, Rating: 4, Status: GameStatus.Playing },
                "the controller saves profile-specific details");
            Require(_database.Metadata.GetDetails(imported.Id).ExternalRatings == "87/100",
                "saving a personal rating keeps the external score separate");
            await FocusAndConfirm("Mis datos", "My details");
            personalPopup = AllPopups().Single(popup => popup.Name == "PersonalGameDetails");
            InWindow<Button>(personalPopup, "PersonalFavorite").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Tap((JoyButton)_controls.Back);
            Require(_library.GetPersonalDetails(profile.Id, imported.Id).Favorite, "cancelling preserves the saved favorite");
            await Tap((JoyButton)_controls.Back);
            await PickLibraryFilter("LibraryPersonalFilter", 1);
            Require(LibraryRows().Single().AccessibilityName.Contains('★'),
                "the controller filters to the favorite and the list marks it");
            string image = Path.Combine(directory, "fixture.png");
            using (var imageFixture = Image.CreateEmpty(12, 12, false, Image.Format.Rgba8))
            {
                imageFixture.Fill(Colors.Coral);
                Require(imageFixture.SavePng(image) == Error.Ok, "create the synthetic artwork");
            }
            _database.Resources.Import(imported.Id, ResourceKind.Icon, image);
            _database.Resources.Import(imported.Id, ResourceKind.Background, image);
            // R2: F2 (or the paddle) opens the universal menu at the switch of interface.
            await Tap(LauncherInput.Button(ShortcutAction.Interfaces));
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "interfaces", "the interface shortcut opens the menu at the interfaces");
            var choices = MenuRows();
            Require(choices.Select(row => row.Name.ToString()).SequenceEqual(["UniversalInterfaceGrid", "UniversalInterfaceShelf"]),
                "the menu offers only the two enabled interfaces");
            choices[0].GrabFocus();
            await Tap(JoyButton.A);
            await Until(() => _menu is null, "choosing an interface closes the menu");
            Require(_interfaceBrowser is not null && !AllPopups().Any(panel => panel.Name == "GridTutorial" && panel.Visible),
                "the quick selector opens Grid without repeating its tutorial");
            var gridTiles = FindChildrenIn<GridSurface>(_interfaceBrowser!).Single();
            await Frame();
            Require(gridTiles.TileCount == 1 && gridTiles.TileTitles[0] == imported.Title, "Grid uses the same game imported in Library");
            // R3: artwork loads off the main thread, so the icon and the presentation arrive a few frames later.
            await Until(() => gridTiles.TileIcon(0)?.GetWidth() == 12 && FindChildrenIn<GridHero>(_interfaceBrowser!).Single().Picture is not null,
                $"Grid loads the actual icon and background from managed storage (icon {gridTiles.TileIcon(0)?.GetWidth()}, presentation {FindChildrenIn<GridHero>(_interfaceBrowser!).Single().Picture?.GetWidth()}, loaded {_gridArt?.Loaded}, tile {gridTiles.TileNode(0)?.Size}, surface {gridTiles.Size} {gridTiles.IsVisibleInTree()} {IsInstanceValid(gridTiles)}, root {GridNode("GridRoot").Size}, tiles {gridTiles.VisibleTiles.Count()}, viewport {GetViewportRect().Size})");
            await Tap(JoyButton.Y);
            Require(Dialog("GameOptions") is { } gameOptions && FindChildrenIn<Button>(gameOptions).Any(button => button.Name == "GameOptionsDetails"),
                "Y opens the options of the game on the focused tile");
            await Tap(JoyButton.B);
            Require(!AllPopups().Any(panel => panel.Visible) && gridTiles.ContainsFocus, "Back closes the game options and returns to the tile");
            await SetGridView(panel => PickOption(panel, "GridDistribution", (int)GridDistribution.Full));
            gridTiles = FindChildrenIn<GridSurface>(_interfaceBrowser!).Single();
            Require(!FindChildrenIn<GridHero>(_interfaceBrowser!).Single().Visible && gridTiles.ContainsFocus
                && _database.Collections.GetGridPreferences(profile.Id).Appearance.Distribution == GridDistribution.Full,
                $"the controller can switch to the full grid and return focus to it (hero {FindChildrenIn<GridHero>(_interfaceBrowser!).Single().Visible}, focus {GetViewport().GuiGetFocusOwner()?.Name}, distribution {_database.Collections.GetGridPreferences(profile.Id).Appearance.Distribution}, windows {string.Join(",", AllPopups().Where(panel => panel.Visible).Select(panel => panel.Name))})");
            await Tap(JoyButton.A);
            Require(LaunchStatusText().Contains("programa de Windows") || LaunchStatusText().Contains("Windows program"),
                $"confirming a grid tile launches the game and reports a file that cannot run (status \"{LaunchStatusText()}\", focus {GetViewport().GuiGetFocusOwner()?.Name}, windows {_windowLayer.Count} {string.Join(",", AllPopups().Where(panel => panel.Visible).Select(panel => panel.Name))}, selected {FrontInterface()?.SelectedGame()?.Title})");
            Require(gridTiles.ContainsFocus && _interfaceBrowser is not null, "Grid keeps the selection after a failed launch");
            await OpenInterfaceDetails();
            Require(FindChildrenIn<Label>(SmokeScreen).Any(label => label.Text == imported.Title), "the Grid Details button opens the actual game details");
            await Tap(JoyButton.B);
            Require(_interfaceBrowser is not null, "returning from game details restores Grid");
            var window = GetWindow();
            Vector2I originalSize = window.Size;
            var originalMode = window.Mode;
            window.Mode = Window.ModeEnum.Windowed;
            await Frame();
            window.Size = new Vector2I(640, 360);
            await Until(() => window.Size == new Vector2I(640, 360), "the compact test viewport is active");
            ApplyAppearance(new DisplayPreferences(145, true, true, 60));
            await OpenCompactSources();
            await Tap(JoyButton.DpadLeft);
            await Tap(JoyButton.A);
            Require(_database.Metadata.Preferences.Sources == MetadataSources.All, "Cancel leaves both sources enabled");
            await OpenCompactSources();
            await Tap(JoyButton.A);
            Require(_database.Metadata.Preferences.Sources == MetadataSources.LocalLibrary, "Apply persists the selected source");
            ApplyAppearance(profile.Settings.Display);
            window.Size = originalSize;
            window.Mode = originalMode;
            await Frame();

            await MenuTo("UniversalUser", "SettingsSystem", "SystemWizard");
            // The appearance is a section of the third step, and its values change at once.
            await WizardTo(3);
            await FocusAndConfirmNamed("WizardAppearance");
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name.ToString().StartsWith("AppearancePreset", StringComparison.Ordinal) == true, "right goes from the section to its first option");
            foreach (string expected in new[] { "AppearanceText", "AppearanceFps", "AppearanceContrast", "AppearanceMotion" })
            {
                await Tap(JoyButton.DpadDown);
                Require(GetViewport().GuiGetFocusOwner()?.Name.ToString().StartsWith(expected, StringComparison.Ordinal) == true, $"down reaches {expected}");
            }
            await FocusAndConfirmNamed("AppearancePreset1");
            Require(FindChildrenIn<Button>(SmokeScreen).Single(row => row.Name == "AppearanceContrast").ButtonPressed, "a preset changes every option of the section");
            await WizardTo(4);
            await FocusAndConfirm("Guardar perfil", "Save profile");
            Require(_store.GetActiveProfile()?.Settings.Display == new DisplayPreferences(130, true, true, 60),
                "repeated setup saves appearance to the same profile");
            Require(Theme.DefaultFontSize == 20 && _display.ReduceMotion, "appearance is applied to the current UI");
            Require(_store.ListProfiles().Count == 1, "repeating setup does not duplicate the profile");

            Require(_database.Downloads.Enqueue(profile.Id, imported.Id, ResourceKind.Manual, "https://example.invalid/manual.png",
                "manual.png", false), "seed a pending resource without a known size");
            window.Mode = Window.ModeEnum.Windowed;
            await Frame();
            window.Size = new Vector2I(640, 360);
            await Until(() => window.Size == new Vector2I(640, 360), "the compact resources viewport is active");
            await MenuTo("UniversalUser", "SettingsSystem", "SystemWizard");
            await WizardTo(3);
            await FocusAndConfirmNamed("WizardResources");
            Label Estimate() => FindChildrenIn<Label>(SmokeScreen).Single(note => note.Name == "LocalStorageEstimate");
            await Until(() => Estimate().Text.EndsWith(T("Sin tamaño: 1", "Unknown size: 1"), StringComparison.Ordinal),
                "resources shows a queued download with unknown size");
            await FocusAndConfirmNamed("ResourceModePrefetch");
            await FocusAndConfirmNamed($"Resource{ResourceKind.Manual}");
            await Until(() => Estimate().Text.EndsWith(T("Sin descargas en cola para esta selección.", "No queued downloads for this selection."), StringComparison.Ordinal),
                "resources removes the disabled type from its estimate");
            _database.Downloads.Remove(profile.Id, _database.Downloads.List(profile).Single().Id);
            window.Size = originalSize;
            window.Mode = originalMode;
            await Frame();
            await WizardTo(4);
            await FocusAndConfirm("Guardar perfil", "Save profile");
            var keep = Dialog("DisabledResourcesConfirm");
            Require(InWindow<Button>(keep, "Apply").HasFocus() && FindChildrenIn<Button>(keep).Any(button => button.Name == "RemoveUnshared"),
                "disabling a resource offers to keep it by default, in a small universal window");
            await Tap(JoyButton.A);
            Require(_store.GetActiveProfile()?.Settings.Resources is { Mode: ResourceDownloadMode.Prefetch } updated
                && !updated.Includes(ResourceKind.Manual), "resource choices and prefetch are saved with the profile");

            // The same choices in their window, from Settings: the cursor, the lists and the way to its actions.
            await MenuTo("UniversalUser", "SettingsResources", "ResourcesPerInterface");
            var preferences = Dialog("ResourcePreferencesDialog");
            CheckPreferenceFooter(preferences);
            Require(!FindChildrenIn<ConfirmationDialog>(this).Any(dialog => dialog.Visible), "the resources are a universal window, not a Godot dialog");
            Require(_lastInput == InputKind.Controller && CursorIs(Input.MouseModeEnum.Hidden), "controller hides the cursor before entering the dialog");
            await MoveMouse(preferences, Vector2.Zero);
            Require(_lastInput == InputKind.Controller, "stationary mouse events do not switch device");
            await MoveMouse(preferences, new Vector2(1, 0));
            Require(_lastInput == InputKind.Mouse && CursorIs(Input.MouseModeEnum.Visible), "a one-pixel mouse move inside a window restores the cursor");
            await Tap(JoyButton.DpadDown);
            Require(_lastInput == InputKind.Controller && CursorIs(Input.MouseModeEnum.Hidden), "controller input inside a window hides the cursor again");
            var modes = FindChildrenIn<OptionButton>(preferences).Single();
            modes.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(modes.GetPopup().Visible, "Confirm opens a list");
            await Tap((JoyButton)_controls.Back);
            Require(preferences.Visible && !modes.GetPopup().Visible, "Back closes the list before the window");
            InWindow<Button>(preferences, "Apply").GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(InWindow<Button>(preferences, "Cancel").HasFocus(), "right reaches Cancel from Apply");
            await Tap((JoyButton)_controls.Confirm);
            Require(!IsInstanceValid(preferences) || !preferences.Visible, "Cancel closes the window");

            await MenuTo("UniversalUser", "SettingsControls");
            await CheckControllerConnections();
            var controlPickers = FindChildrenIn<OptionButton>(SmokeScreen).ToArray();
            controlPickers[0].Select(1);
            controlPickers[0].EmitSignal(OptionButton.SignalName.ItemSelected, 1);
            controlPickers[1].Select((int)ControllerSymbols.Nintendo);
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "ControlsKeyTab").EmitSignal(BaseButton.SignalName.Pressed);
            Require(FindChildrenIn<Control>(SmokeScreen).Single(node => node.Name == "ControlsKeys").IsVisibleInTree(), "the keyboard has its own page");
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "ControlsPadTab").EmitSignal(BaseButton.SignalName.Pressed);
            await FocusAndConfirm("Guardar controles", "Save controls");
            // R2: saving returns to the interface with the menu where it was; its hints already use the new convention.
            await Until(() => SettingsShown && GetViewport().GuiGetFocusOwner()?.Name == "ControlsOpen", "saving the controls returns to Settings, on Controls");
            Require(_controls.Confirm == FaceButton.Right, "eastern convention and Nintendo symbols update on save");
            await Tap((JoyButton)_controls.Back);
            await Until(() => GetViewport().GuiGetFocusOwner()?.Name == "SettingsControls", "Back goes from the options to the categories");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "root", "Back leaves Settings for the menu where it was");
            Require(_menu!.Dialog.GuiGetFocusOwner()?.Name == "UniversalUser" && _menu.Hints.GetChildren().OfType<Control>().Any(hint => hint.TooltipText.StartsWith("A ", StringComparison.Ordinal)
                    || FindChildrenIn<Label>(hint).Any(label => label.Text == "A")), "the menu selects User and settings again, with the new convention");
            FinishMenuClose(_menu);
            await Frame();
            Require(HintText.StartsWith("A ", StringComparison.Ordinal), $"the interface hints follow the new convention ({HintText})");
            await CheckShortcutRemapping();
            await CheckAbout();
            await MenuTo("UniversalLibrary", "LibraryManage");
            LibraryRows()[0].GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DetailsTabResources").GrabFocus();
            await AddResource("ResourceFromFile");
            // An icon, not a cover: a cover would change the size of the game's booklet.
            InWindow<Button>(Dialog("ResourceImport"), "ResourceImportKindIcon").EmitSignal(BaseButton.SignalName.Pressed);
            InWindow<LineEdit>(Dialog("ResourceImport"), "ResourceImportFile").Text = image;
            InWindow<LineEdit>(Dialog("ResourceImport"), "ResourceImportFile").EmitSignal(LineEdit.SignalName.TextChanged, image);
            InWindow<Button>(Dialog("ResourceImport"), "ResourceImportSave").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _database.Resources.Usage().Bytes > 0 && _windowLayer.Count == 0
                && FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == "DetailsPageResources" || button.Name == "GameResourceAdd" && button.IsVisibleInTree()),
                "the game resource is copied and referenced");
            await AddResource("ResourceFromLink");
            await Until(() => AllPopups().Any(popup => popup.Name == "LinkDownload" && popup.Visible), "the link of a resource has its own window");
            var linkFields = FindChildrenIn<LineEdit>(SmokeScreen).ToArray();
            linkFields[0].Text = "https://example.test/controller-fixture.png";
            linkFields[1].Text = "controller-fixture.png";
            await FocusAndConfirm("Añadir a la cola", "Add to queue");
            Require(_database.Downloads.List(_store.GetActiveProfile()!).Count == 1, "controller queues a real download task");
            await MenuTo("UniversalUser", "SettingsSystem", "SystemBackup");
            await FocusAndConfirm("Crear copia", "Make backup");
            string backup = Path.Combine(directory, "fixture.plbackup");
            var makeBackup = Dialog("CreateBackup");
            InWindow<LineEdit>(makeBackup, "BackupName").Text = "fixture";
            InWindow<LineEdit>(makeBackup, "BackupFolder").Text = directory;
            InWindow<Button>(makeBackup, "BackupSave").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => File.Exists(backup) && _windowLayer.Count == 0, "backup exported through the UI");
            await FocusAndConfirm("Restablecer", "Reset");
            var reset = Dialog("DataConfirm");
            Require(InWindow<Button>(reset, "Cancel").HasFocus(), "reset defaults to cancellation");
            await Tap(JoyButton.B);
            Require(_store.GetActiveProfile() != null, "cancel leaves profiles untouched");
            await FocusAndConfirm("Restablecer", "Reset");
            reset = Dialog("DataConfirm");
            InWindow<Button>(reset, "Apply").GrabFocus();
            await Tap(JoyButton.B);
            Require(_store.GetActiveProfile() is null && _library.ListPage().Entries.Count == 0, "confirmed reset clears app data");

            await FocusAndConfirm("Restaurar respaldo", "Restore backup");
            await FocusAndConfirm("Elegir copia", "Choose backup");
            FindChildrenIn<PrismLine>(Dialog("BackupBrowser")).Single(row => row.Title == Path.GetFileName(backup)).EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => AllPopups().Any(panel => panel.Name == "DataConfirm" && panel.Visible), "choosing a backup asks before replacing the data");
            var restore = Dialog("DataConfirm");
            InWindow<Button>(restore, "Apply").GrabFocus();
            await Tap(JoyButton.A);
            await Until(() => _store.GetActiveProfile()?.Id == profile.Id && _controls.Confirm == FaceButton.Right,
                "first-run restore reloads the profile and control preferences");
            Require(_library.ListPage().Entries.Count == 1, "restoring restores the library");
            Require(_database.Metadata.GetDetails(imported.Id).ReleaseYear == "2007", "restoring restores approved metadata");
            Require(_database.Metadata.Preferences.Sources == MetadataSources.LocalLibrary, "restoring preserves the provider choices");
            Require(_store.HasCompletedTutorial(profile.Id, LauncherInterface.Grid), "restoring preserves tutorial completion");
            Require(_database.Resources.Usage() is { UniqueFiles: 0, MissingFiles: 1 }, "backup preserves the resource link and excludes bytes");
            Require(_database.Downloads.List(_store.GetActiveProfile()!).Count == 0, "restoring does not restore transient download URLs");
            // R3: the Grid adapts to the window, so its checks run in a realistic 1280 × 720 window.
            var gridWindow = GetWindow();
            var gridWindowSize = gridWindow.Size;
            var gridWindowMode = gridWindow.Mode;
            gridWindow.Mode = Window.ModeEnum.Windowed;
            await Frame();
            gridWindow.Size = new Vector2I(1280, 720);
            await Until(() => GetViewportRect().Size == new Vector2(1280, 720), "the Grid checks run in a 1280 × 720 window");
            // A run by parts that skips an interface's own part finds its tutorial done, as the complete run would.
            foreach (var type in (LauncherInterface[])[LauncherInterface.Shelf, LauncherInterface.Xmb, LauncherInterface.Panel, LauncherInterface.Wii, LauncherInterface.Spiral, .. LauncherInterfaces.Consoles])
                if (!Part(type.ToString()))
                    _store.CompleteTutorial(profile.Id, type);
            if (Part("GridPagination")) await CheckGridPagination();
            if (Part("GridCollection")) await CheckGridCollection();
            if (Part("GridLayout")) await CheckGridLayout();
            if (Part("PagedWidgetFootprint")) await CheckPagedWidgetFootprint();
            if (Part("GridPanel")) await CheckGridPanel();
            if (Part("GridColours")) await CheckGridColours();
            if (Part("GridFolders")) await CheckGridFolders();
            if (Part("GridWidgets")) await CheckGridWidgets();
            if (Part("GridIcons")) await CheckGridIcons();
            // Each part on its own keeps a real window; the headless one is tiny.
            if (SmokeParts.Length == 0)
            {
                gridWindow.Size = gridWindowSize;
                gridWindow.Mode = gridWindowMode;
            }
            await Frame();
            if (SmokeParts.Length > 0)
            {
                ShowXmb(_store.GetActiveProfile()!);
                await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
                EndTutorial(completed: false);
            }
            if (Part("Xmb")) await CheckXmb();
            if (Part("XmbPresentation")) await CheckXmbPresentation();
            if (Part("XmbR6")) await CheckXmbR6();
            if (Part("Panel")) await CheckPanel();
            if (Part("Wii")) await CheckWii();
            if (Part("Spiral")) await CheckSpiral();
            foreach (var type in LauncherInterfaces.Consoles)
                if (Part(type.ToString())) await CheckConsole(type);
            if (Part("Music")) await CheckMusic();
            if (Part("XmbMusic")) await CheckXmbMusic();
            if (Part("PanelPlayer")) await CheckPanelPlayer();
            if (Part("SpiralPlayer")) await CheckSpiralPlayer();
            if (Part("Intros")) await CheckIntros();
            foreach (var type in LauncherInterfaces.Consoles)
                if (Part(type + "Player")) await CheckConsolePlayer(type);
            if (Part("StrayBackdrop")) await CheckStrayBackdrop();
            if (Part("YouTubeMusic")) await CheckYouTubeMusic();
            // The Shelf checks measure the digital booklet of the PC game, no longer the PC default (2026-12-18).
            _database.PhysicalFormats.PcDefault = PcPresentation.Booklet;
            try { if (Part("Shelf")) await CheckShelf(); }
            finally { _database.PhysicalFormats.PcDefault = PcPresentation.Dvd; }
            if (Part("GameSoundtracks")) await CheckGameSoundtracks();
            if (Part("YouTubeImportChoices")) await CheckYouTubeImportChoices();
            if (Part("ResourceManagerR7")) await CheckResourceManagerR7();
            if (Part("Videos")) await CheckVideos();
            if (Part("WindowsIntegration")) await CheckWindowsIntegration();
            if (Part("CommunityPackages")) await CheckCommunityPackages();
            if (Part("MetadataBatch")) await CheckMetadataBatch();
            if (Part("SteamImport")) await CheckSteamImport();
            if (Part("EpicImport")) await CheckEpicImport();
            if (Part("ImageEditor")) await CheckImageEditor();
            if (Part("CoverSplit")) await CheckCoverSplit();
            if (Part("PresentationCache")) await CheckPresentationCache();
            if (Part("Launch")) await CheckLaunch();
            if (Part("Emulators")) await CheckEmulators();
            if (Part("Statistics")) await CheckStatistics();
            if (Part("DownloadsStorageR14")) await CheckDownloadsStorageR14();
            if (Part("Accessibility")) await CheckAccessibility();
            if (Part("Resolutions")) await CheckResolutions();
            // Every control the run focused leads up, down, left and right where its layout says.
            Require(_navigationIssues.Count == 0, "the controller navigation follows the layout everywhere the run went:"
                + string.Concat(_navigationIssues.Select(issue => "\n  " + issue)));
            GD.Print("PROJECT_LAUNCHER_CONTROLLER_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }

        string LaunchStatusText() => _interfaceBrowser is null ? ""
            : FindChildrenIn<Label>(_interfaceBrowser).Single(label => label.Name == "InterfaceLaunchStatus").Text;

        // R1: the details of the selected game are in its options (Y), and the interface's own options are there too
        // (or straight away when the selection is not a game).
        async Task OpenInterfaceDetails()
        {
            await Until(() => _windowLayer.Count == 0 && _viewOptions is not null, "the interface is ready for its options");
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            // In the XMB, Triangle opens its own options, with the game's one level deeper.
            if (XmbSideMenu() is { } side)
            {
                foreach (string name in new[] { "XmbOptionGame", "XmbOptionDetails" })
                {
                    await Until(() => FindChildrenIn<Button>(side).Any(button => button.Name == name),
                        $"the XMB options offer {name} ({string.Join(", ", FindChildrenIn<Button>(side).Select(button => button.Name))})");
                    FindChildrenIn<Button>(side).Single(button => button.Name == name).GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                }
                await Frame();
                return;
            }
            var gameOptions = Dialog("GameOptions");
            FindChildrenIn<Button>(gameOptions).Single(button => button.Name == "GameOptionsDetails").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
        }


        // R2: the shortcut opens the menu; a section in a submenu is reached through it.
        async Task OpenUniversal(string item)
        {
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is { Closing: false }, "the universal shortcut opens the menu");
            await PressMenuRow(item);
        }

        // 2026-12-20: over the Grid some groups are in two columns, so the rows are looked for at any depth.
        UniversalRow[] MenuRows() => _menu is { } menu ? [.. FindChildrenIn<UniversalRow>(menu.Rows).Where(row => !row.IsQueuedForDeletion())] : [];
        // 2026-12-18: every option of the page, the rows and, on the root page, the profile, the tiles, the music and the footer.
        Button[] MenuOptions() => _menu is { } menu ? [.. menu.Options.OfType<Button>().Where(IsInstanceValid)] : [];

        async Task PressMenuRow(string name)
        {
            await Until(() => _menu is { Closing: false } && MenuOptions().Any(row => row.Name == name), $"the universal menu shows {name}");
            MenuOptions().Single(row => row.Name == name).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
        }

        // Opens the universal menu at its root, from whatever is on screen, and selects the rows in turn.
        async Task MenuTo(params string[] rows)
        {
            if (_menu is { } open)
                FinishMenuClose(open);
            await Frame();
            ShowUniversalMenu(_store.GetActiveProfile()!, GetViewport().GuiGetFocusOwner());
            // R12: User and settings opens the Settings screen; the next names are a category and one of its options.
            int count = rows.Length > 1 && rows[0] == "UniversalUser" ? 1 : rows.Length;
            foreach (string row in rows.Take(count))
                await PressMenuRow(row);
            await Until(() => _menu is not { Closing: true }, "the universal menu has finished closing");
            await Frame();
            if (count < rows.Length)
            {
                string category = rows[1];
                string? option = rows.Length > 2 ? rows[2] : category switch
                {
                    "SettingsControls" => "ControlsOpen",
                    "SettingsEmulators" => "EmulatorsOpen",
                    "SettingsMetadata" => "MetadataSources",
                    "SettingsStorage" => "StorageOpen",
                    _ => null
                };
                await PressSettingsRow(category);
                if (option is not null)
                    await PressSettingsRow(option);
            }
        }

        Button[] SettingsRows(string column) => _settingsView is { } view && SettingsShown
            ? column == "categories" ? [.. view.Tabs] : [.. view.Rows] : [];
        SettingsRow SettingsOptionRow(string name) => _settingsView!.Rows.Single(row => row.Name == name);

        // Selects a category or an option of the Settings screen and confirms it, as the controller does.
        async Task PressSettingsRow(string name)
        {
            await Until(() => SettingsRows("categories").Concat(SettingsRows("options")).Any(row => row.Name == name && !row.IsQueuedForDeletion()),
                $"Settings shows {name}");
            var row = SettingsRows("categories").Concat(SettingsRows("options")).First(row => row.Name == name && !row.IsQueuedForDeletion());
            row.GrabFocus();
            await Frame();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
        }

        // Chooses a kind of music by its name: a window may offer only some of them.
        void Classify(PrismChoice choice, MusicKind kind) =>
            choice.Select(Enumerable.Range(0, choice.ItemCount).First(index => choice.GetItemText(index) == MusicKindShort(kind)));

        T2 InWindow<T2>(Window window, string name) where T2 : Node => FindChildrenIn<T2>(window).Single(node => node.Name == name);

        // The step of the assistant on screen, and the way to another one with its own buttons.
        int WizardStep() => (int)_interfaceBrowser!.GetMeta("step", 0);
        async Task WizardTo(int step)
        {
            for (int tries = 0; WizardStep() != step; tries++)
            {
                Require(tries < 4, $"the assistant goes to step {step} with its buttons (step {WizardStep()}, focus on {GetViewport().GuiGetFocusOwner()?.Name}, windows {_windowLayer.Count})");
                await FocusAndConfirmNamed(WizardStep() < step ? "WizardNext" : "WizardPrevious");
            }
        }

        async Task FocusAndConfirmNamed(string name)
        {
            Reveal(FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == name)).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
        }

        async Task FocusAndConfirm(string spanish, string english)
        {
            // R13: the library and the game details are full screens; a button on a hidden details tab shows its tab first.
            var matching = FindChildrenIn<Button>(SmokeScreen).Where(button => button.Text == spanish || button.Text == english
                || button is PrismCard card && (card.AccessibilityName == spanish || card.AccessibilityName == english)).ToList();
            var button = matching.Count == 1 ? matching[0] : matching.Single(button => button.IsVisibleInTree());
            Reveal(button).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
        }

        /// <summary>Opens «Añadir recurso» from the resources of the game details and chooses where it comes from.</summary>
        async Task AddResource(string? from)
        {
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "GameResourceAdd").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => AllPopups().Any(popup => popup.Name == "ResourceImport" && popup.Visible), "a resource is added in its own window");
            if (from is null)
                return;
            InWindow<Button>(Dialog("ResourceImport"), from).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
        }

        async Task ChooseResource(string spanish, string english)
        {
            FindChildrenIn<PrismCard>(SmokeScreen).Single(card => card.Name.ToString().StartsWith("GameResource") && (card.AccessibilityName == spanish || card.AccessibilityName == english)).GrabFocus();
            await Frame();
        }

        /// <summary>
        /// The library's filters live in a window since 2026-12-18: the controller opens it, moves <paramref name="steps"/>
        /// options down in a picker and applies them.
        /// </summary>
        /// <summary>Waits for an import to end and closes its window, which shows the library again.</summary>
        async Task CloseAddGame()
        {
            var popup = AllPopups().Single(panel => panel.Name == "AddGame" && panel.Visible);
            await Until(() => !popup.GetMeta("busy", false).AsBool(), "the import has finished");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes «Add game»");
            await Frame();
            await Frame();
        }

        async Task PickLibraryFilter(string picker, int steps)
        {
            var open = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "LibraryFilters");
            open.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var popup = AllPopups().Single(panel => panel.Name == "LibraryFiltersDialog" && panel.Visible);
            var options = FindChildrenIn<Button>(popup).Where(button => button.GetParent().Name == picker).ToList();
            options[0].GrabFocus();
            for (int index = 0; index < steps; index++)
                await Tap(JoyButton.DpadRight);
            Require(options[steps].HasFocus(), $"the controller goes along the options of {picker}");
            await Tap((JoyButton)_controls.Confirm);
            FindChildrenIn<Button>(popup).Single(button => button.Name == "LibraryFiltersShow").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Count == 0, "the filters window closes");
            await Frame();
            await Frame();
        }

        async Task OpenCompactSources()
        {
            await MenuTo("UniversalUser", "SettingsMetadata");
            var popup = Dialog("MetadataSourcesDialog");
            var (apply, _) = CheckPreferenceFooter(popup);
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.A);
            await Tap(JoyButton.DpadDown);
            Require(apply.HasFocus(), "the d-pad reaches Apply even when the metadata body scrolls");
        }

        (Button Apply, Button Cancel) CheckPreferenceFooter(PopupPanel popup)
        {
            var apply = FindChildrenIn<Button>(popup).Single(button => button.Name == "Apply");
            var cancel = FindChildrenIn<Button>(popup).Single(button => button.Name == "Cancel");
            // The headless display driver collapses popup windows to one pixel.
            if (DisplayServer.GetName() != "headless")
            {
                var area = new Rect2(Vector2.Zero, popup.Size);
                Vector2 viewport = GetWindow().Size;
                var popupRect = new Rect2(popup.Position, popup.Size);
                Require(new Rect2(Vector2.Zero, viewport).Encloses(popupRect),
                    $"{popup.Name} {popupRect} is inside the compact viewport {viewport}");
                Require(area.Encloses(apply.GetGlobalRect()) && area.Encloses(cancel.GetGlobalRect())
                    && apply.Size.Y >= apply.GetCombinedMinimumSize().Y && cancel.Size.Y >= cancel.GetCombinedMinimumSize().Y,
                    $"both actions remain visible (area {area}, Apply {apply.GetGlobalRect()}, Cancel {cancel.GetGlobalRect()})");
            }
            return (apply, cancel);
        }

        async Task CheckControllerConnections()
        {
            int previousCount = _connectedControllers.Count;
            var input = Engine.GetSingleton("Input");
            input.EmitSignal(Input.SignalName.JoyConnectionChanged, device, true);
            await Frame();
            Require(Toasts().Any(card => card.Name == "ControllerToast") && !_noticeTimer.IsStopped() && _controllerNotice.Text == T("Mando conectado", "Controller connected"),
                "a connection signal displays a notification card (R16)");
            Require(_connectedControllersLabel?.Text.EndsWith($": {previousCount + 1}") == true, "Controls updates the detected count");
            if (DisplayServer.GetName() != "headless")
            {
                var screen = new Rect2(Vector2.Zero, GetWindow().Size);
                var card = Toasts().Single(toast => toast.Name == "ControllerToast");
                Require(screen.Encloses(card.GetGlobalRect()) && screen.Encloses(_hintBar.GetGlobalRect()),
                    $"the notification and the hints fit in the window (notice {card.GetGlobalRect()}, hints {_hintBar.GetGlobalRect()}, screen {screen})");
            }
            input.EmitSignal(Input.SignalName.JoyConnectionChanged, device, false);
            Require(_controllerNotice.Text == T("Mando desconectado", "Controller disconnected") && _lastInput == InputKind.Keyboard
                && CursorIs(Input.MouseModeEnum.Visible), "disconnecting the active controller shows a notice and restores keyboard and pointer");
            Require(_connectedControllersLabel?.Text.EndsWith($": {previousCount}") == true, "Controls removes the disconnected controller from the count");
            input.EmitSignal(Input.SignalName.JoyConnectionChanged, device, true);
            Require(_controllerNotice.Text == T("Mando conectado", "Controller connected") && _lastInput == InputKind.Keyboard,
                "reconnection replaces the notice without taking input focus");
            input.EmitSignal(Input.SignalName.JoyConnectionChanged, device, false);
            _noticeTimer.Stop();
            _noticeTimer.EmitSignal(Godot.Timer.SignalName.Timeout);
            Require(!_noticePanel.Visible && _hintBar.Visible, "clearing the connection notice keeps the input hints visible");
        }

        GridSurface GridTiles() => FindChildrenIn<GridSurface>(_interfaceBrowser!).Single();

        async Task GridOption(string spanish, string english)
        {
            if (!GridTiles().ContainsFocus)
                GridTiles().GrabFocus();
            await InterfaceAction(spanish, english);
        }

        Task XmbOption(string spanish, string english) => InterfaceAction(spanish, english);

        Task ShelfOption(string spanish, string english) => InterfaceAction(spanish, english);

        // R2: an interface's own option is in the universal menu (Interface options); the organisation of the selected
        // game is in its options (Y), under Organise game.
        Control? XmbSideMenu() => _interfaceBrowser is { } shown && IsInstanceValid(shown)
            ? FindChildrenIn<Control>(shown).FirstOrDefault(node => node.Name == "XmbOptionsMenu" && !node.IsQueuedForDeletion()) : null;

        // An action of «Organizar» inside the game settings: a card in the Grid's balloon, a row in the universal window.
        Button SettingsAction(string text)
        {
            var settings = AllPopups().LastOrDefault(popup => popup.Visible && popup.Name == "GameSettings") ?? Dialog("GameOptions");
            return FindChildrenIn<Button>(settings).Single(button => button.Name.ToString().StartsWith("GameSettingsOrganize", StringComparison.Ordinal)
                && button.IsVisibleInTree() && (button.AccessibilityName == text || button is UniversalRow { } row && row.Title == text));
        }

        async Task InterfaceAction(string spanish, string english)
        {
            string text = T(spanish, english);
            await Until(() => _windowLayer.Count == 0 && FrontInterface() is not null, "the interface is ready for its options");
            var context = FrontInterface()!;
            var actions = context.InterfaceActions!(context.Surface);
            if (context.Type == LauncherInterface.Xmb)
            {
                // The XMB keeps its options in the band that Triangle opens, some in deeper levels.
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Until(() => XmbSideMenu() is not null, "Triangle opens the XMB options menu");
                Button? Line(Func<Button, bool> wanted) => FindChildrenIn<Button>(XmbSideMenu()!).FirstOrDefault(wanted);
                var row = Line(button => button.AccessibilityName == text);
                foreach (string level in new[] { "XmbOptionGame", "XmbOptionSettings" })
                    if (row is null && Line(button => button.Name == level) is { } deeper)
                    {
                        deeper.GrabFocus();
                        await Tap((JoyButton)_controls.Confirm);
                        row = Line(button => button.AccessibilityName == text);
                    }
                Require(row is not null, $"the XMB options offer \"{text}\" (they have: {string.Join(", ", FindChildrenIn<Button>(XmbSideMenu()!).Select(button => button.AccessibilityName))})");
                row!.GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                return;
            }
            if (actions.Game.Any(action => action.Text == text))
            {
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                // 2026-12-20: «Organizar videojuego» is gone; its actions are in Ajustes del videojuego.
                InWindow<Button>(Dialog("GameOptions"), "GameOptionsSettings").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                SettingsAction(text).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                return;
            }
            Require(actions.Interface.Any(action => action.Text == text),
                $"the interface offers \"{text}\" (it has: {string.Join(", ", actions.Interface.Select(action => action.Text))})");
            if (context.Type == LauncherInterface.Grid)
            {
                // 2026-12-15: the Grid's own actions are in its menu (Y on a folder, a widget or an empty cell, and in edit mode).
                _interfaceOptions!(context.Surface);
                var menu = Dialog("GridContextMenu");
                var entry = FindChildrenIn<Button>(menu).Single(button => button.AccessibilityName == text);
                entry.GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                await Frame();
                return;
            }
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await PressMenuRow("UniversalInterfaceOptions");
            await Until(() => MenuRows().Any(row => row.Title == text), $"the interface options show {text}");
            MenuRows().Single(row => row.Title == text).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _menu is null, "the menu closes to apply the interface option");
            await Frame();
        }

        // 2026-12-16: «Editar interfaz» of the Shelf and the XMB, panels by categories (LB/RB) as the Grid's.
        // 2026-12-17: after one of its modes or windows the panel is already back; it is used as it is.
        PopupPanel? ShownPanel() => AllPopups().FirstOrDefault(panel => (panel.Name == "XmbEditInterface" || panel.Name == "ShelfEditInterface") && panel.Visible);

        async Task<PopupPanel> OpenEditPanel(string category)
        {
            await Until(() => ShownPanel() is not null || (_windowLayer.Count == 0 && FrontInterface() is not null), "the interface is ready for its panel");
            string name = _interface!.Type == LauncherInterface.Xmb ? "XmbEditInterface" : "ShelfEditInterface";
            string prefix = name.Replace("Interface", "", StringComparison.Ordinal);
            if (ShownPanel() is null)
                await MenuTo("UniversalInterfaceOptions");
            await Until(() => AllPopups().Any(panel => panel.Name == name && panel.Visible), $"Edit interface opens {name}");
            var opened = Dialog(name);
            var tab = InWindow<Button>(opened, $"{prefix}Tab{category}");
            if (!tab.ButtonPressed)
                tab.EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
            Require(InWindow<Button>(opened, $"{prefix}Tab{category}").ButtonPressed, $"the panel shows {category}");
            return opened;
        }

        // 2026-12-17: Down visits every option of the category from top to bottom, then Cancelar and Guardar, and Up
        // walks the same route backwards.
        async Task WalksInOrder(PopupPanel panel, string category)
        {
            var body = FindChildrenIn<ScrollContainer>(panel).First().GetChild<Control>(0);
            var options = FindChildrenIn<Control>(body).Where(control => control.FocusMode != Control.FocusModeEnum.None && control.IsVisibleInTree()).ToList();
            var first = options[0];
            first.GrabFocus();
            await Frame();
            // After the options comes Guardar (Cancelar is beside it), then the first option again.
            var down = new List<Control>();
            do
            {
                down.Add(panel.GuiGetFocusOwner()!);
                await Tap(JoyButton.DpadDown);
            }
            while (panel.GuiGetFocusOwner() != first && down.Count <= options.Count + 3);
            // A control beside another one (the texture buttons beside the colour) is reached with right along its row.
            bool InRoute(Control option) => down.Any(start =>
            {
                Control at = start;
                for (int step = 0; step < 4; step++)
                {
                    if (at == option)
                        return true;
                    if (at.FocusNeighborRight.IsEmpty || at.GetNodeOrNull<Control>(at.FocusNeighborRight) is not { } next)
                        return false;
                    at = next;
                }
                return false;
            });
            Require(panel.GuiGetFocusOwner() == first && down.Distinct().Count() == down.Count && down.Count <= options.Count + 1
                && options.All(InRoute),
                $"Down visits every option of {category} once ({string.Join(", ", down.Select(control => control.Name))})");
            for (int index = 1; index < down.Count - 1; index++)
                Require(down[index].GetGlobalRect().Position.Y - body.GlobalPosition.Y >= down[index - 1].GetGlobalRect().Position.Y - body.GlobalPosition.Y - 2,
                    $"Down in {category} goes from {down[index - 1].Name} to {down[index].Name}, below it");
            var up = new List<Control>();
            for (int step = 0; step < down.Count; step++)
            {
                await Tap(JoyButton.DpadUp);
                up.Add(panel.GuiGetFocusOwner()!);
            }
            up.Reverse();
            Require(up.SequenceEqual(down), $"Up walks {category} back the same way ({string.Join(", ", up.Select(control => control.Name))})");
        }

        // The panel comes back at the category a mode or a window was started from, and Back closes it.
        async Task<PopupPanel> Returned(string category, string checkpoint)
        {
            await Until(() => ShownPanel() is not null, checkpoint);
            var panel = ShownPanel()!;
            string prefix = panel.Name.ToString().Replace("Interface", "", StringComparison.Ordinal);
            Require(InWindow<Button>(panel, $"{prefix}Tab{category}").ButtonPressed, $"{checkpoint} (at {category})");
            await Frame();
            return panel;
        }

        async Task CloseReturned(string category, string checkpoint)
        {
            var panel = await Returned(category, checkpoint);
            await Tap((JoyButton)_controls.Back);
            await Until(() => !IsInstanceValid(panel) || !panel.Visible, "Back closes the returned panel");
            await Frame();
        }

        // A button of the panel that leaves it for a mode or a window of the interface.
        async Task EditAction(string category, string button)
        {
            var opened = await OpenEditPanel(category);
            PanelPress(opened, button);
            await Until(() => !IsInstanceValid(opened) || !opened.Visible, $"{button} leaves the panel");
            await Frame();
            await Frame();
        }

        async Task SaveEdit(PopupPanel opened)
        {
            var save = InWindow<Button>(opened, "Apply");
            save.GrabFocus();
            Require(save.HasFocus() && opened.HasFocus(), $"Guardar takes the focus in the panel (button {save.HasFocus()}, window {opened.HasFocus()}, "
                + $"active {_windowLayer.Active?.Name}, main focus {GetViewport().GuiGetFocusOwner()?.Name})");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await Frame();
            Require(!IsInstanceValid(opened) || !opened.Visible, "Guardar closes the panel");
        }

        async Task EditColour(PopupPanel opened, string swatch, string value)
        {
            PanelPress(opened, swatch);
            await Until(() => AllPopups().Any(window => window.Name == "GridColor" && window.Visible), "a colour of the panel opens the colour window");
            var colourWindow = Dialog("GridColor");
            var field = InWindow<LineEdit>(colourWindow, "GridColorHex");
            field.Text = "#" + value;
            field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);
            await Frame();
            InWindow<Button>(colourWindow, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(_windowLayer.Active == opened, "the colour window returns to the panel");
        }

        async Task PickFile(string browser, string path)
        {
            await Until(() => AllPopups().Any(window => window.Name == browser && window.Visible), $"{browser} opens");
            var browserWindow = Dialog(browser);
            await Frame();
            string root = Path.GetPathRoot(path)!;
            string rootTitle = FileBrowsing.Drives().Single(entry => entry.Path == root).Name;
            void Open(string title) => FindChildrenIn<PrismCard>(browserWindow).Single(row => row.IsVisibleInTree() && (row is PrismLine line ? line.Title : row.Name.ToString().StartsWith("FileBrowserDrive", StringComparison.Ordinal) ? row.AccessibilityName : "").Equals(title, StringComparison.OrdinalIgnoreCase)).EmitSignal(BaseButton.SignalName.Pressed);
            Open(rootTitle);
            foreach (string part in Path.GetRelativePath(root, Path.GetDirectoryName(path)!).Split(Path.DirectorySeparatorChar))
                Open(part);
            Open(Path.GetFileName(path));
            await Frame();
        }

        async Task CheckGridPagination()
        {
            for (int index = 0; index < LibraryStore.PageSize; index++)
                _library.Import(new GameImport(GameSource.Cloud, $"https://example.test/game-{index}", "Cloud", Title: $"Test game {index:D2}"));
            // R2: after a restore the launcher starts over at the profile selector: no administrative options there.
            await Until(() => _interfaceBrowser?.Name == "ProfileSelector", "a restored library starts at the profile selector");
            var selectorButtons = FindChildrenIn<Button>(_interfaceBrowser!).Where(button => button.Visible).Select(button => button.Name.ToString()).ToArray();
            Require(selectorButtons.Count(name => name.StartsWith("ProfileCard", StringComparison.Ordinal)) == 1 && selectorButtons.Contains("ProfileSelectorNew")
                && selectorButtons.Contains("ProfileSelectorExit") && selectorButtons.Length == 3 && _back is null,
                "the profile selector offers the profiles, a new profile and exit, and nothing administrative");
            var exitButton = FindChildrenIn<Button>(_interfaceBrowser!).Single(row => row.Name == "ProfileSelectorExit");
            Require(exitButton.Text == T("Salir", "Exit") && exitButton.Size.X >= exitButton.GetMinimumSize().X,
                $"the exit option of the profile selector shows its name in full ({exitButton.Size})");
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            Require(_menu is null, "the universal menu is not available at the profile selector");
            Require(GetViewport().GuiGetFocusOwner()?.Name.ToString().StartsWith("ProfileCard", StringComparison.Ordinal) == true, "the active profile is selected");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _interface is not null, "choosing the profile opens its startup interface");
            await MenuTo("UniversalLibrary", "LibraryManage");
            await Tap(LauncherInput.Button(ShortcutAction.Interfaces));
            await PressMenuRow("UniversalInterfaceGrid");
            await Frame();
            await Frame();
            int total = _database.Collections.List(_store.GetActiveProfile()!.Id, GameFilter.All).Count;
            var tiles = GridTiles();
            // R3: the pages sit side by side in one surface; only the cells near the screen exist as nodes.
            Require(tiles.Mode == GridNavigation.Pages && tiles.TileCount == total && tiles.Pages > 1 && tiles.PageTileCount < total
                && tiles.VisibleTiles.Count() < total,
                $"the Grid lays out every game on side-by-side pages ({tiles.PageTileCount} of {total} on the first, {tiles.Pages} pages)");
            Require(tiles.ContainsFocus && tiles.Page == 0, "the Grid opens on its first page with the selection on the tiles");
            // 2026-12-20: the only buttons are the redesign's shortcuts; no top bar or page buttons.
            string[] chrome = ["GridMusicButton", "GridVideosButton", "GridSearchButton", "GridCollectionButton", "GridEditButton", "GridMenuButton",
                "GridProfileButton", "GridHomeButton"];
            Require(FindChildrenIn<Button>(_interfaceBrowser!).Where(button => button.IsVisibleInTree()).All(button => chrome.Contains(button.Name.ToString())),
                "the Grid has no desktop buttons beyond its shortcuts: no top bar and no page buttons");
            tiles.FocusSlot(0);
            for (int step = 0; step < tiles.Columns - 1; step++)
                await Tap(JoyButton.DpadRight);
            Require(tiles.Page == 0, "right moves along the first row of the first page");
            await Tap(JoyButton.DpadRight);
            Require(tiles.Page == 1 && tiles.ContainsFocus, "right from the last column turns to the next page");
            await Tap(JoyButton.DpadLeft);
            Require(tiles.Page == 0, "left from the first column returns to the previous page");
            for (int step = 0; step < tiles.Rows + 2; step++)
                await Tap(JoyButton.DpadDown);
            // 2026-12-20: in the full grid (B) down at the last row reaches the floating bar; Back returns to the same game.
            Require(GetViewport().GuiGetFocusOwner()?.GetParent()?.GetParent()?.Name == "GridDock" && tiles.Page == 0,
                $"down at the last row goes to the floating bar and stays on the page ({GetViewport().GuiGetFocusOwner()?.Name})");
            int keptSlot = tiles.SelectedSlot ?? -1;
            await Tap((JoyButton)_controls.Back);
            Require(tiles.ContainsFocus && tiles.Page == 0 && tiles.SelectedSlot == keptSlot, "Back from the floating bar returns to the same game");
            ShowGrid(_store.GetActiveProfile()!, 1);
            await Frame();
            await Frame();
            Require(GridTiles().Page == 1, "the Grid can reopen on a given page");
            // Keyboard arrows move like the D-pad, and holding a direction repeats it.
            tiles = GridTiles();
            tiles.FocusSlot(0);
            await PressKey(Godot.Key.Right);
            Require(tiles.FocusedSlot is > 0, "the keyboard arrows move the selection");
            tiles.FocusSlot(0);
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = JoyButton.DpadRight, Pressed = true });
            Input.FlushBufferedEvents();
            for (int frame = 0; frame < 150 && !(tiles.FocusedSlot >= 3); frame++)
                await Frame();
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = JoyButton.DpadRight, Pressed = false });
            Input.FlushBufferedEvents();
            await Frame();
            int afterHold = tiles.FocusedSlot ?? 0;
            Require(afterHold >= 3, $"holding a direction repeats it ({afterHold})");
            for (int frame = 0; frame < 10; frame++)
                await Frame();
            Require(tiles.FocusedSlot == afterHold, "releasing the direction stops the repetition at once");
            // The mouse selects a cell with a click; a click on the selected cell would launch it.
            var other = tiles.VisibleTiles.First(tile => tile.GameId is not null && tile.Slot != tiles.FocusedSlot && tile.IsVisibleInTree()
                && tiles.GetGlobalRect().Encloses(tile.GetGlobalRect()));
            var at = other.GetGlobalRect().GetCenter();
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at });
            Input.FlushBufferedEvents();
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at });
            Input.FlushBufferedEvents();
            await Frame();
            Require(tiles.FocusedSlot == other.Slot, "a mouse click selects a cell");
        }

        // 2026-12-15: the Grid shows all games or a named collection, which takes any game (never twice).
        async Task CheckGridCollection()
        {
            var profile = _store.GetActiveProfile()!;
            int total = _database.Collections.List(profile.Id, GameFilter.All).Count;
            long windows = _database.UserCollections.Create(profile.Id, "Smoke Windows", new GameFilter { Platforms = ["Windows"] });
            async Task<PopupPanel> OpenCollection()
            {
                var panel = await OpenGridPanel();
                PanelCategory(panel, "Folders");
                FindChildrenIn<Button>(panel).Single(button => button.Name == "GridEditCollection").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => AllPopups().Any(window => window.Name == "GridCollection" && window.Visible), "Collection opens from the panel");
                return AllPopups().Single(window => window.Name == "GridCollection" && window.Visible);
            }
            async Task Close()
            {
                await Frame();
                foreach (var panel in AllPopups().Where(window => window.Name == "GridEditInterface" && window.Visible).ToList())
                    FindChildrenIn<Button>(panel).Single(button => button.Name == "Apply").EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                Require(_windowLayer.Count == 0, $"the panel closes after the collection ({string.Join(",", AllPopups().Where(window => window.Visible).Select(window => window.Name))})");
            }

            var dialog = await OpenCollection();
            FindChildrenIn<GridChoiceRow>(dialog).Single(row => row.Name == $"GridCollection{windows}").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Close();
            var expected = _database.Collections.List(profile.Id, new GameFilter { Platforms = ["Windows"] });
            var tiles = GridTiles();
            Require(expected.Count > 0 && tiles.TileTitles.SequenceEqual(expected.Select(game => game.Title))
                && FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "GridCollection").Text.Contains("Smoke Windows"),
                "the Grid shows only the chosen collection and names it");
            Require(_database.Collections.GetGridPreferences(profile.Id).CollectionId == windows, "the collection is saved for the profile");

            // Any game can be added, even outside the filter; the ones already inside are not offered.
            dialog = await OpenCollection();
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "GridCollectionAdd").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var adding = Dialog("GridCollectionGames");
            var offered = FindChildrenIn<CheckButton>(adding).ToList();
            Require(offered.Count == total - expected.Count, "only games outside the collection are offered");
            if (offered.Count > 0)
            {
                offered[0].GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                InWindow<Button>(adding, "Apply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                for (int wait = 0; wait < 10 && !AllPopups().Any(window => window.Name == "GridCollection" && window.Visible); wait++)
                    await Frame();
                Require(AllPopups().Any(window => window.Name == "GridCollection" && window.Visible),
                    $"the collection window comes back (open: {string.Join(",", AllPopups().Where(window => window.Visible).Select(window => window.Name))}, added {_database.UserCollections.AddedGames(windows).Count})");
                AllPopups().Single(window => window.Name == "GridCollection" && window.Visible).Hide();
                await Close();
                Require(GridTiles().TileCount == expected.Count + 1 && _database.UserCollections.AddedGames(windows).Count == 1,
                    "a game outside the filter is added to the collection");
            }
            else
                await Close();

            // Edit mode inside a collection shows the rest of the library faded, to bring games in.
            GridTiles().GrabFocus();
            await PressKey(GridEditKey);
            Require(GridTiles().TileCount == total && GridTiles().Editing, "edit mode in a collection shows the whole library");
            await PressKey(Key.Escape);
            Require(!GridTiles().Editing && _database.Collections.GetGridPreferences(profile.Id).CollectionId == windows,
                "Escape ends edit mode before leaving the collection");
            await PressKey(Key.Escape);
            Require(_database.Collections.GetGridPreferences(profile.Id).CollectionId is null && GridTiles().TileCount == total,
                "Escape returns directly to all games");

            dialog = await OpenCollection();
            FindChildrenIn<GridChoiceRow>(dialog).Single(row => row.Name == $"GridCollection{windows}").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Close();
            dialog = await OpenCollection();
            FindChildrenIn<GridChoiceRow>(dialog).Single(row => row.Name == "GridCollectionAll").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Close();
            Require(_database.Collections.GetGridPreferences(profile.Id).CollectionId is null && GridTiles().TileCount == total,
                "All games restores the full library from the controller");
            // 2026-12-24: recents, favourites, pending and the collections are chosen with the shoulders, and Q and E do the same.
            string All() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "GridCollection").Text;
            GridTiles().GrabFocus();
            string all = All();
            await Tap(JoyButton.RightShoulder);
            string recents = All();
            Require(recents != all, $"RB goes from all the games to the next list ({all})");
            await PressKey(Key.Q);
            Require(All() == all, "Q comes back to all the games");
            await PressKey(Key.E);
            Require(All() == recents, "and E goes on again");
            await Tap(JoyButton.LeftShoulder);
            Require(All() == all && _database.Collections.GetGridPreferences(profile.Id).CollectionId is null, "LB returns to all the games");
            // The inspection over the Grid keeps the same buttons for its games: the collection stays as it was.
            GridTiles().GrabFocus();
            await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            await CheckInspectionSteps("Grid");
            Require(All() == all, "changing the game in the inspection does not change the Grid's collection");
            await Tap((JoyButton)_controls.Back);
            Require(_inspection is null && GridTiles().HasFocus() && All() == all, "Back returns from the inspection to the same Grid");
            await Tap(JoyButton.RightShoulder);
            Require(All() == recents, "with the inspection closed the shoulders go through the lists again");
            await Tap(JoyButton.LeftShoulder);
            _database.UserCollections.Delete(profile.Id, windows);
        }

        // The shoulders and Q / E go to the next and previous item of the open inspection, which stays open.
        async Task CheckInspectionSteps(string place)
        {
            string Shown() => _inspection is null ? "" : FindChildrenIn<Label>(_inspection).First(label => label.GetParent().Name == "InspectionTitle").Text;
            string first = Shown();
            Require(first.Length > 0 && FindChildrenIn<Button>(_inspection!).Single(button => button.Name == "InspectionNext").Visible,
                $"{place}: the inspection opens with its neighbours");
            await Tap(JoyButton.RightShoulder);
            string next = Shown();
            Require(next.Length > 0 && next != first, $"{place}: RB shows the next game without closing the inspection ({first}, {next})");
            await Tap(JoyButton.LeftShoulder);
            Require(Shown() == first, $"{place}: LB comes back to the first game");
            await PressKey(Key.E);
            Require(Shown() == next, $"{place}: E shows the next game too");
            await PressKey(Key.Q);
            Require(Shown() == first, $"{place}: and Q comes back");
        }

        // 2026-12-15: «Editar interfaz» of the Grid, a panel by categories (LB/RB) over the Grid, saved with Guardar.
        async Task<PopupPanel> OpenGridPanel()
        {
            if (!GridTiles().ContainsFocus)
                GridTiles().GrabFocus();
            await MenuTo("UniversalInterfaceOptions");
            await Until(() => AllPopups().Any(panel => panel.Name == "GridEditInterface" && panel.Visible), "Edit interface opens the Grid's panel");
            return AllPopups().Single(panel => panel.Name == "GridEditInterface" && panel.Visible);
        }

        async Task ClosePanel()
        {
            await Frame();
            foreach (var panel in AllPopups().Where(window => window.Name == "GridEditInterface" && window.Visible).ToList())
                FindChildrenIn<Button>(panel).Single(button => button.Name == "Apply").EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
        }

        async Task SetGridView(Action<PopupPanel> change)
        {
            var dialog = await OpenGridPanel();
            change(dialog);
            await Frame();
            var save = FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply");
            save.GrabFocus();
            Require(save.HasFocus() && dialog.HasFocus(), $"Guardar takes the focus in the panel (button {save.HasFocus()}, window {dialog.HasFocus()}, active {_windowLayer.Active?.Name})");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await Frame();
            Require(!IsInstanceValid(dialog) || !dialog.Visible, "Guardar closes the panel");
        }

        void PanelCategory(PopupPanel dialog, string category)
        {
            var tab = FindChildrenIn<Button>(dialog).Single(button => button.Name == $"GridEditTab{category}");
            if (!tab.ButtonPressed)
                tab.EmitSignal(BaseButton.SignalName.Pressed);
        }

        void PanelStep(PopupPanel dialog, string name, int index)
        {
            var stepper = FindChildrenIn<GridStepper>(dialog).Single(item => item.Name == name && item.IsVisibleInTree());
            stepper.Choose(index);
            Require(FindChildrenIn<GridStepper>(dialog).Single(item => item.Name == name && item.IsVisibleInTree()).Index == index, $"the panel's {name} reaches {index}");
        }

        void PanelPress(PopupPanel dialog, string name) =>
            FindChildrenIn<BaseButton>(dialog).Single(button => button.Name == name && button.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);

        void PanelToggle(PopupPanel dialog, string category, string name, bool on)
        {
            PanelCategory(dialog, category);
            var toggle = FindChildrenIn<CheckButton>(dialog).Single(check => check.Name == name);
            toggle.ButtonPressed = on;
        }

        void Pick(PopupPanel dialog, string name, int id) => PickOption(dialog, name, id);
        void PickOption(PopupPanel dialog, string name, int id)
        {
            if (dialog.Name != "GridEditInterface")
            {
                var choice = FindChildrenIn<OptionButton>(dialog).Single(option => option.Name == name);
                choice.Select(choice.GetItemIndex(id));
                choice.EmitSignal(OptionButton.SignalName.ItemSelected, choice.Selected);
                return;
            }
            switch (name)
            {
                case "GridDistribution":
                    PanelCategory(dialog, "Layout");
                    var card = FindChildrenIn<GridPreviewCard>(dialog).Single(item => item.Name == $"GridEditDistribution{id}");
                    card.EmitSignal(BaseButton.SignalName.Pressed);
                    break;
                case "GridPresentationHeight":
                    PanelCategory(dialog, "Layout");
                    PanelStep(dialog, "GridEditHeight", (id - GridAppearance.MinimumPresentation) / 5);
                    break;
                case "GridTileSize":
                    PanelCategory(dialog, "Layout");
                    PanelStep(dialog, "GridEditTileSize", Array.IndexOf(GridTileSizes.Ordered, (GridTileSize)id));
                    break;
                case "GridNavigation":
                    PanelCategory(dialog, "Layout");
                    PanelStep(dialog, "GridEditNavigation", Array.IndexOf([GridNavigation.Pages, GridNavigation.Horizontal, GridNavigation.Vertical], (GridNavigation)id));
                    break;
                case "GridBackground":
                    PanelCategory(dialog, "Background");
                    PanelStep(dialog, "GridEditBackground", Array.IndexOf([GridBackgroundKind.Theme, GridBackgroundKind.Gradient, GridBackgroundKind.Solid], (GridBackgroundKind)id));
                    break;
                case "GridPalette":
                    PanelCategory(dialog, "Background");
                    PanelPress(dialog, $"GridEditTheme{id}");
                    break;
                case "GridBackgroundImage":
                    PanelCategory(dialog, "Background");
                    PanelStep(dialog, "GridEditImage", id);
                    break;
                case "GridIconStyle":
                    PanelCategory(dialog, "Icons");
                    PanelStep(dialog, "GridEditIconStyle", Array.IndexOf([GridIconStyle.Auto, GridIconStyle.Image, GridIconStyle.Logo], (GridIconStyle)id));
                    break;
                case "GridFolderOpen":
                    PanelCategory(dialog, "Folders");
                    var opening = FindChildrenIn<GridPreviewCard>(dialog).Single(item => item.Name == $"GridEditFolderOpen{Array.IndexOf([GridFolderOpen.Inline, GridFolderOpen.Window, GridFolderOpen.FullScreen], (GridFolderOpen)id)}");
                    if (!opening.Chosen)
                        opening.EmitSignal(BaseButton.SignalName.Pressed);
                    break;
                default:
                    Require(false, $"the panel has {name}");
                    break;
            }
        }

        // The panel by controller: LB/RB change the category, left/right change a value, Back asks to save or discard.
        async Task CheckGridPanel()
        {
            var profile = _store.GetActiveProfile()!;
            var before = _database.Collections.GetGridPreferences(profile.Id);
            var dialog = await OpenGridPanel();
            Require(_menu is null || _menu.Closing, "Edit interface closes the side menu");
            await Until(() => dialog.Position == Vector2I.Zero && dialog.Size.Y == GetWindow().Size.Y,
                "Personalizar Cuadrícula stands along the left edge from top to bottom");
            Button Tab(string category) => FindChildrenIn<Button>(dialog).Single(button => button.Name == $"GridEditTab{category}");
            Require(Tab("Layout").ButtonPressed && FindChildrenIn<GridPreviewCard>(dialog).Count(card => card.Name.ToString().StartsWith("GridEditDistribution")) == 4,
                "the panel starts at Layout with the four layouts' preview cards");
            await Tap(JoyButton.RightShoulder);
            Require(Tab("Background").ButtonPressed && FindChildrenIn<GridStepper>(dialog).Any(item => item.Name == "GridEditBackground"),
                "RB moves to the next category");
            await Tap(JoyButton.LeftShoulder);
            Require(Tab("Layout").ButtonPressed, "LB moves back");
            await Tap(JoyButton.LeftShoulder);
            Require(Tab("Themes").ButtonPressed, "the categories wrap around");
            await Tap(JoyButton.RightShoulder);
            await PressKey(Key.E);
            Require(Tab("Background").ButtonPressed && InWindow<Label>(dialog, "GridEditTabsPrevious").Text == "Q"
                && InWindow<Label>(dialog, "GridEditTabsNext").Text == "E", "E changes category and the tabs show Q and E");
            await PressKey(Key.Q);
            Require(Tab("Layout").ButtonPressed, "Q returns to the previous category");
            var size = FindChildrenIn<GridStepper>(dialog).Single(item => item.Name == "GridEditTileSize");
            size.GrabFocus();
            int sizeBefore = size.Index;
            await Tap(sizeBefore < 4 ? JoyButton.DpadRight : JoyButton.DpadLeft);
            var changed = _database.Collections.GetGridPreferences(profile.Id);
            Require(changed.TileSize != before.TileSize && GridTiles().TileSide > 0, "right on the size changes it at once on the Grid");
            // Back with changes: Guardar, Descartar or keep editing; Descartar puts everything back.
            await Frame();
            Require(IsInstanceValid(dialog) && dialog.Visible, $"the panel stays open after a change (open: {string.Join(",", AllPopups().Where(window => window.Visible).Select(window => window.Name))})");
            string focusBefore = dialog.GuiGetFocusOwner()?.Name ?? "none";
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(AllPopups().Any(window => window.Name == "GridEditLeave" && window.Visible),
                $"Back with changes asks what to do (open: {string.Join(",", AllPopups().Where(window => window.Visible).Select(window => window.Name))}, focus before {focusBefore}, size {_database.Collections.GetGridPreferences(profile.Id).TileSize})");
            var leave = Dialog("GridEditLeave");
            FindChildrenIn<Button>(leave).Single(button => button.AccessibilityName == T("Descartar", "Discard")).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await Frame();
            Require(_database.Collections.GetGridPreferences(profile.Id).TileSize == before.TileSize && (!IsInstanceValid(dialog) || !dialog.Visible), "Descartar leaves the Grid as it was");
            // The presentation height is only offered with the presentation.
            dialog = await OpenGridPanel();
            PickOption(dialog, "GridDistribution", (int)GridDistribution.Full);
            Require(!FindChildrenIn<GridStepper>(dialog).Any(item => item.Name == "GridEditHeight" && item.IsVisibleInTree()), "the height is hidden with the full grid");
            Require(!FindChildrenIn<CheckButton>(dialog).Any(item => item.Name == "GridEditShowCases" && item.IsVisibleInTree()), "the case option is hidden with the full grid");
            PickOption(dialog, "GridDistribution", (int)GridDistribution.Presentation);
            Require(FindChildrenIn<GridStepper>(dialog).Any(item => item.Name == "GridEditHeight" && item.IsVisibleInTree()), "and shown with the presentation");
            var cases = InWindow<CheckButton>(dialog, "GridEditShowCases");
            Require(cases.ButtonPressed, "the 3D case option is on by default");
            await Until(() => _interfaceBrowser?.FindChild("GridCasePresentation", true, false) is not null, "the presentation creates the 3D stage");
            await Frame(); // Let the rebuilt layout card finish restoring focus before moving to the toggle.
            cases.GrabFocus();
            Require(cases.HasFocus(), "the 3D case option can receive controller focus");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !_database.Collections.GetGridPreferences(profile.Id).Appearance.ShowCases
                && _interfaceBrowser?.FindChild("GridCasePresentation", true, false) is null, "turning off 3D cases removes the stage from the live preview");
            await Frame();
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Cancel").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(_database.Collections.GetGridPreferences(profile.Id).Appearance == before.Appearance, "the Descartar button restores the appearance");
            // A custom colour for a gradient, from the HEX window.
            dialog = await OpenGridPanel();
            PickOption(dialog, "GridBackground", (int)GridBackgroundKind.Gradient);
            PanelPress(dialog, "GridEditColour1");
            var colour = Dialog("GridColor");
            var hex = FindChildrenIn<LineEdit>(colour).Single(field => field.Name == "GridColorHex");
            hex.Text = "#123456";
            hex.EmitSignal(LineEdit.SignalName.TextChanged, hex.Text);
            await Frame();
            InWindow<Button>(colour, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(_database.Collections.GetGridPreferences(profile.Id).Appearance is { Background: GridBackgroundKind.Gradient, Color: "123456" },
                "a gradient takes any colour written in HEX");
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(_database.Collections.GetGridPreferences(profile.Id).Appearance.Color == "123456", "Guardar keeps the change");
            _database.Collections.SaveGridPreferences(profile.Id, before);
            ShowGrid(profile);
            await Frame();
        }

        // 2026-12-23: Estilos, and the panels in the colours of the look; high contrast keeps its own.
        async Task CheckGridColours()
        {
            var profile = _store.GetActiveProfile()!;
            var before = _database.Collections.GetGridPreferences(profile.Id);
            var display = profile.Settings.Display;
            foreach (bool contrast in new[] { true, false })
            {
                _store.UpdateSettings(profile.Id, profile.Settings with { Display = display with { HighContrast = contrast } });
                profile = _store.GetActiveProfile()!;
                ApplyAppearance(profile.Settings.Display);
                ShowGrid(profile);
                await Frame();
                var dialog = await OpenGridPanel();
                PanelCategory(dialog, "Themes");
                Require(FindChildrenIn<Label>(dialog).Any(label => label.Text == T("Estilos listos", "Ready styles")) && dialog.FindChild("GridEditByHour", true, false) is null,
                    "the category is Estilos, without the change by the hour");
                async Task Preset(int index)
                {
                    FindChildrenIn<GridSwatch>(dialog).Single(swatch => swatch.Name == $"GridEditPreset{index}").EmitSignal(BaseButton.SignalName.Pressed);
                    await Frame();
                    await Frame();
                    Require(dialog.GuiGetFocusOwner()?.Name == $"GridEditPreset{index}", $"the chosen style keeps the selection ({dialog.GuiGetFocusOwner()?.Name})");
                }
                await Preset(2);
                Require(GridKit.Palette.Own != contrast && (contrast || dialog.Theme.GetColor("font_color", "Label") == GridKit.Ink && GridKit.Ink == Colors.White),
                    $"Neón dresses the panel, except with high contrast (contrast {contrast}, own {GridKit.Palette.Own}, ink {GridKit.Ink})");
                await Preset(0);
                Require(!GridKit.Palette.Own && (contrast || dialog.Theme.GetColor("font_color", "Label") == GridPalette.Usual.Ink), "Nube gives the usual colours back");
                FindChildrenIn<Button>(dialog).Single(button => button.Name == "Cancel").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => _windowLayer.Count == 0, "Descartar closes the panel");
            }
            _database.Collections.SaveGridPreferences(profile.Id, before);
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = display });
            profile = _store.GetActiveProfile()!;
            ApplyAppearance(profile.Settings.Display);
            ShowGrid(profile);
            await Frame();
        }

        Control GridNode(string name) => FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == name);

        string GridTitle() => ((Label)GridNode("GridSelectionTitle")).Text;

        async Task CheckGridLayout()
        {
            var probe = new GridSurface { Size = new Vector2(780, 515), ReduceMotion = true };
            GetTree().Root.AddChild(probe);
            try
            {
                var cells = Enumerable.Range(1, 48).Select(id => (GridSurface.Tile?)new GridSurface.Tile(id, $"Game {id}")).ToArray();
                foreach (var mode in new[] { GridNavigation.Horizontal, GridNavigation.Vertical })
                {
                    probe.Configure(cells, mode, GridTileSize.Medium, editing: false);
                    probe._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
                    await Frame();
                    var view = probe.GetGlobalRect();
                    var edge = probe.VisibleTiles.Where(tile => view.Intersects(tile.GetGlobalRect()) && !view.Encloses(tile.GetGlobalRect())).ToList();
                    Require(edge.Count > 0 && edge.All(tile => !tile.Visible) && probe.VisibleTiles.Any(tile => tile.Visible),
                        $"{mode} scrolling hides partial icons while keeping complete icons visible");
                }
            }
            finally
            {
                probe.QueueFree();
                await Frame();
            }
            var profile = _store.GetActiveProfile()!;
            int total = _database.Collections.List(profile.Id, GameFilter.All).Count;

            // Distribution A: the presentation of the selected game above the grid, at the chosen height.
            await SetGridView(dialog =>
            {
                Pick(dialog, "GridDistribution", (int)GridDistribution.Presentation);
                Pick(dialog, "GridPresentationHeight", 50);
            });
            var tiles = GridTiles();
            float height = GridNode("GridRoot").Size.Y;
            Require(GridNode("GridPresentation").Visible && Mathf.Abs(tiles.Position.Y - height * 0.5f) < height * 0.06f && !GridNode("GridNamePill").Visible,
                $"the presentation takes the chosen height above the grid ({tiles.Position.Y} of {height})");
            tiles.FocusSlot(0);
            await Frame();
            string before = GridTitle();
            Require(before == tiles.TileTitles[0], "the presentation names the selected game");
            await Tap(JoyButton.DpadRight);
            Require(GridTitle() != before, "moving the selection updates the presentation");

            // Distribution B: the grid alone, with the selected name in a small pill.
            var layoutBefore = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All)).Select(cell => cell?.Title).ToArray();
            await SetGridView(dialog => Pick(dialog, "GridDistribution", (int)GridDistribution.Full));
            tiles = GridTiles();
            Require(!GridNode("GridPresentation").Visible && GridNode("GridNamePill").Visible && tiles.Position.Y < GridNode("GridRoot").Size.Y * 0.2f
                && GridTitle().Length > 0, "the full grid hides the presentation and names the selection in a pill");
            Require(_database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All)).Select(cell => cell?.Title).SequenceEqual(layoutBefore),
                "changing the distribution keeps the organisation");

            // The five icon sizes: equal square icons, fewer per row as they grow.
            int previousColumns = int.MaxValue;
            float previousSide = 0;
            foreach (var size in GridTileSizes.Ordered)
            {
                await SetGridView(dialog => Pick(dialog, "GridTileSize", (int)size));
                tiles = GridTiles();
                var sides = tiles.VisibleTiles.Where(tile => tile.GameId is not null && tile.Visible).Select(tile => tile.Size.Round()).Distinct().ToArray();
                Require(_database.Collections.GetGridPreferences(profile.Id).TileSize == size && sides.Length == 1 && Mathf.IsEqualApprox(sides[0].X, sides[0].Y)
                    && tiles.Columns <= previousColumns && tiles.TileSide > previousSide,
                    $"the {size} size shows equal square icons ({tiles.Columns} columns, {tiles.TileSide:0} px, sizes {string.Join(" ", sides)}, before {previousColumns}/{previousSide})");
                previousColumns = tiles.Columns;
                previousSide = tiles.TileSide;
            }
            await SetGridView(dialog => Pick(dialog, "GridTileSize", (int)GridTileSize.Medium));

            // The three scrolling modes.
            await SetGridView(dialog => Pick(dialog, "GridNavigation", (int)GridNavigation.Vertical));
            tiles = GridTiles();
            Require(tiles.Mode == GridNavigation.Vertical && tiles.TileCount == total && tiles.Pages == 1, "vertical scrolling shows the whole library without pages");
            tiles.FocusSlot(0);
            await Tap(JoyButton.DpadRight);
            Require(tiles.FocusedSlot == 1, "right moves to the next cell in vertical mode");
            await Tap(JoyButton.DpadDown);
            Require(tiles.FocusedSlot == 1 + tiles.Columns, "down moves one row in vertical mode");
            for (int step = 0; step < 12; step++)
                await Tap(JoyButton.DpadDown);
            // 2026-12-20: down from the last row reaches the floating bar; Back returns to the game it left.
            if (!tiles.HasFocus())
                await Tap((JoyButton)_controls.Back);
            var content = FindChildrenIn<Control>(tiles).Single(control => control.Name == "GridContent");
            await Until(() => content.Position.Y < 0, "vertical scrolling follows the selection");
            for (int frame = 0; frame < 40; frame++)
                await Frame();
            var focusedTile = tiles.TileNode(tiles.FocusedSlot ?? 0);
            Require(focusedTile is not null && tiles.GetGlobalRect().Grow(2).Encloses(focusedTile.GetGlobalRect()), "the selected icon stays fully visible");

            await SetGridView(dialog =>
            {
                Pick(dialog, "GridNavigation", (int)GridNavigation.Horizontal);
                Pick(dialog, "GridTileSize", (int)GridTileSize.ExtraLarge);
            });
            tiles = GridTiles();
            tiles.FocusSlot(0);
            await Tap(JoyButton.DpadDown);
            Require(tiles.FocusedSlot == 1, "down moves within a column in horizontal mode");
            await Tap(JoyButton.DpadRight);
            Require(tiles.FocusedSlot == 1 + tiles.Rows, "right moves one column in horizontal mode");
            for (int step = 0; step < 20; step++)
                await Tap(JoyButton.DpadRight);
            content = FindChildrenIn<Control>(tiles).Single(control => control.Name == "GridContent");
            await Until(() => content.Position.X < 0, "continuous horizontal scrolling follows the selection");
            await SetGridView(dialog =>
            {
                Pick(dialog, "GridNavigation", (int)GridNavigation.Pages);
                Pick(dialog, "GridTileSize", (int)GridTileSize.Medium);
            });

            // The four backgrounds. High contrast replaces them with black, so it is off while they are checked.
            GridBackdrop Backdrop() => FindChildrenIn<GridBackdrop>(_interfaceBrowser!).Single();
            var contrast = profile.Settings.Display;
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = contrast with { HighContrast = true } });
            profile = _store.GetActiveProfile()!;
            ShowGrid(profile);
            await Frame();
            Require(Backdrop().Appearance is { Background: GridBackgroundKind.Solid, Color: "000000" } && Backdrop().Dark,
                "high contrast gives the Grid a black background with light text");
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = contrast with { HighContrast = false } });
            profile = _store.GetActiveProfile()!;
            ShowGrid(profile);
            await Frame();
            await SetGridView(dialog => Pick(dialog, "GridBackground", (int)GridBackgroundKind.Solid));
            Require(Backdrop().Appearance.Background == GridBackgroundKind.Solid && Backdrop().Size == GridNode("GridRoot").Size, "a solid background covers the whole Grid");
            await SetGridView(dialog =>
            {
                Pick(dialog, "GridBackground", (int)GridBackgroundKind.Theme);
                Pick(dialog, "GridPalette", 6);
            });
            Require(Backdrop().Appearance is { Background: GridBackgroundKind.Theme, Color: "1e2a45" } && Backdrop().Dark,
                "a dark theme is applied and the Grid switches to light text");
            string picture = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "grid background.png");
            using (var image = Image.CreateEmpty(64, 36, false, Image.Format.Rgba8))
            {
                image.Fill(new Color("4f7ad0"));
                image.SavePng(picture);
            }
            // Passing through Custom never interrupts the selector. Browse imports the actual file and previews it.
            var imagePanel = await OpenGridPanel();
            PanelCategory(imagePanel, "Background");
            GridStepper ImageStepper() => InWindow<GridStepper>(imagePanel, "GridEditImage");
            ImageStepper().Step(1);
            Require(_windowLayer.Active == imagePanel && InWindow<Button>(imagePanel, "GridEditImageBrowse").Visible,
                "custom background reveals Browse without opening another window");
            ImageStepper().Step(1);
            Require(Backdrop().Appearance.ImageMode == GridBackgroundImage.Game, "game background can be reached without browsing");
            ImageStepper().Step(-1);
            InWindow<Button>(imagePanel, "GridEditImageBrowse").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => AllPopups().Any(panel => panel.Name == "GridEditImageBrowser" && panel.Visible), "a custom background image opens the file browser");
            var imageBrowser = Dialog("GridEditImageBrowser");
            await Frame();
            string drive = Path.GetPathRoot(picture)!;
            string driveTitle = FileBrowsing.Drives().Single(entry => entry.Path == drive).Name;
            void OpenBrowserRow(string title) => FindChildrenIn<PrismCard>(imageBrowser).Single(row => row.IsVisibleInTree() && (row is PrismLine line ? line.Title : row.Name.ToString().StartsWith("FileBrowserDrive", StringComparison.Ordinal) ? row.AccessibilityName : "").Equals(title, StringComparison.OrdinalIgnoreCase)).EmitSignal(BaseButton.SignalName.Pressed);
            OpenBrowserRow(driveTitle);
            foreach (string part in Path.GetRelativePath(drive, Path.GetDirectoryName(picture)!).Split(Path.DirectorySeparatorChar))
                OpenBrowserRow(part);
            OpenBrowserRow(Path.GetFileName(picture));
            Require(_database.Collections.GetGridPreferences(profile.Id).Appearance.ImageMode == GridBackgroundImage.Custom,
                "choosing a valid file switches the background to the custom image");
            await Until(() => _windowLayer.Active == imagePanel && Backdrop().Picture is not null && Backdrop().Appearance.ImageMode == GridBackgroundImage.Custom,
                "the imported custom image appears before saving");
            FindChildrenIn<Button>(imagePanel).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            ShowGrid(profile);
            await Frame();
            var custom = _database.Collections.GetGridPreferences(profile.Id).Appearance;
            Require(custom.ImageMode == GridBackgroundImage.Custom && custom.BackgroundImage is { } stored && _database.GridMedia.PathOf(stored) is not null,
                "a custom background image is kept in managed storage");
            await Until(() => Backdrop().Picture is not null, "the custom background image is shown");
            var coverOnly = _database.Collections.List(profile.Id, GameFilter.All).First(game =>
                !_database.Resources.List(game.Id).Any(resource => resource.Kind is ResourceKind.Background or ResourceKind.Screenshot or ResourceKind.Card or ResourceKind.FrontCover));
            _database.Resources.Import(coverOnly.Id, ResourceKind.FrontCover, picture);
            ShowGrid(profile, selected: coverOnly.Id);
            await Frame();
            await SetGridView(dialog => Pick(dialog, "GridBackgroundImage", (int)GridBackgroundImage.Game));
            await Until(() => Backdrop().Appearance.ImageMode == GridBackgroundImage.Game && Backdrop().Picture is not null,
                "a game with only a cover can provide the background");
            _database.Resources.Remove(coverOnly.Id, ResourceKind.FrontCover, 0);
            await SetGridView(dialog =>
            {
                Pick(dialog, "GridBackgroundImage", (int)GridBackgroundImage.None);
                Pick(dialog, "GridBackground", (int)GridBackgroundKind.Gradient);
            });
            Require(_database.GridMedia.PathOf(custom.BackgroundImage!) is null, "an unused background image is deleted from managed storage");
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = contrast });
            profile = _store.GetActiveProfile()!;

            // Persistence: the options are saved per profile and survive a new screen.
            ShowGrid(profile);
            await Frame();
            Require(_database.Collections.GetGridPreferences(profile.Id) is { Navigation: GridNavigation.Pages, TileSize: GridTileSize.Medium,
                Appearance: { Distribution: GridDistribution.Full, Background: GridBackgroundKind.Gradient } }, "the Grid options persist for the profile");

            // Edit mode: pick up and drop by cell; gaps are chosen on purpose and kept.
            await GridOption("Editar diseño", "Edit layout");
            tiles = GridTiles();
            var first = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            Require(GridNode("GridEditPill").Visible && tiles.Editing && tiles.VisibleTiles.Any(tile => tile.Kind == GridTileKind.Gap && tile.Visible),
                "editing marks the mode and shows the free cells");
            tiles.FocusSlot(0);
            await Tap((JoyButton)_controls.Confirm);
            Require(tiles.Holding == 0, "Confirm picks up a game");
            Require(tiles.Pages >= 2, "the edit fixture spans multiple pages");
            tiles.SelectPage(1);
            await Until(() => tiles.TileNode(0) is { Held: true } heldTile && tiles.GetGlobalRect().Intersects(heldTile.GetGlobalRect()),
                "a carried game stays visible on another page after the original slot leaves the viewport");
            tiles.FocusSlot(0);
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            var swapped = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            Require(swapped[2]?.Game?.Id == first[0]!.Game!.Id && swapped[0]?.Game?.Id == first[1]!.Game!.Id && swapped[1]?.Game?.Id == first[2]!.Game!.Id
                && GridTiles().FocusedSlot == 2,
                "dropping on another game puts it in that place and the games between move along, as on a phone");

            await GridOption("Insertar hueco aquí", "Insert gap here");
            var gapped = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            Require(gapped[2] is null && gapped[3]?.Game?.Id == first[0]!.Game!.Id && GridTiles().FocusedSlot == 2,
                "Options inserts a gap at the selected cell");
            tiles = GridTiles();
            tiles.FocusSlot(4);
            long carried = tiles.GameAt(4)!.Value;
            await Tap((JoyButton)_controls.Confirm);
            tiles.Select(2);
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            var dropped = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            Require(dropped[2]?.Game?.Id == carried && dropped[4] is null, "dropping a game on an empty cell moves it there and leaves a gap");
            GridTiles().FocusSlot(4);
            await GridOption("Quitar este hueco", "Remove this gap");
            var closed = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            Require(closed.Take(dropped.Count - 1).Select(item => item?.Game?.Id).SequenceEqual(dropped.Where((_, index) => index != 4).Select(item => item?.Game?.Id)),
                "Options removes the selected gap");

            // A gap left on purpose stays when editing finishes and after the Grid is reopened.
            GridTiles().FocusSlot(1);
            await GridOption("Insertar hueco aquí", "Insert gap here");
            GridTiles().FocusSlot(3);
            await Tap((JoyButton)_controls.Confirm);
            await Tap((JoyButton)_controls.Back);
            Require(GridTiles().Holding is null && _gridEditing, "Back first drops the picked-up game");
            await Tap((JoyButton)_controls.Back);
            Require(!_gridEditing && _interfaceBrowser is not null && GridTiles().ContainsFocus && !GridNode("GridEditPill").Visible,
                "Back finishes editing and stays in the Grid");
            ShowGrid(profile);
            await Frame();
            var kept = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            tiles = GridTiles();
            Require(kept[1] is null && tiles.GameAt(1) is null && tiles.Plan.Slots.All(slot => slot != 1), "a deliberate gap persists and is not compacted");
            tiles.FocusSlot(2);
            await Tap(JoyButton.DpadLeft);
            Require(tiles.FocusedSlot == 0, "outside the editor the selection skips the gap");
            string editHint = T("Modo edición", "Edit mode");
            string holdHint = T("Mantén", "Hold");
            Require(HintText.Contains($"{holdHint} {HintKey(ShortcutAction.Universal)} {editHint}", StringComparison.Ordinal),
                "the Grid footer shows the assigned hold button for edit mode when using the controller");
            await PressKey(Key.Shift);
            Require(HintText.Contains($"F4 {editHint}", StringComparison.Ordinal) && !HintText.Contains(holdHint, StringComparison.Ordinal),
                "using the keyboard shows F4 in the Grid footer");

            // Holding the universal button on the Grid enters edit mode; a short press still opens the menu.
            var universal = LauncherInput.Button(ShortcutAction.Universal);
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = universal, Pressed = true });
            Input.FlushBufferedEvents();
            await ToSignal(GetTree().CreateTimer(GridHoldTime + 0.2), SceneTreeTimer.SignalName.Timeout);
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = universal, Pressed = false });
            Input.FlushBufferedEvents();
            await Frame();
            await Frame();
            Require(_gridEditing && GridTiles().Editing && _menu is null, "holding the universal button enters edit mode without opening the menu");
            tiles = GridTiles();
            tiles.FocusSlot(0);
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadRight);
            await Frame();
            var lifted = tiles.TileNode(0);
            Require(tiles.Holding == 0 && lifted is not null && lifted.Held, "Confirm lifts the icon to move it");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            Require(!_gridEditing, "Back drops it and leaves edit mode");
            await Tap(universal);
            await Until(() => UniversalMenuOpen, "a short press of the universal button still opens the menu");
            FinishMenuClose(_menu!);
            await Frame();
            _database.GridLayouts.Reset(profile.Id);
            ShowGrid(profile);
            await Frame();
        }

        async Task CheckGridFolders()
        {
            var profile = _store.GetActiveProfile()!;
            var layouts = _database.GridLayouts;
            async Task<PopupPanel> NewFolder(string name)
            {
                var panel = await OpenGridPanel();
                PanelCategory(panel, "Folders");
                FindChildrenIn<Button>(panel).Single(button => button.Name == "GridEditNewFolder").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => AllPopups().Any(window => window.Name == "GridFolderEditor" && window.Visible), "New folder opens from the panel");
                var editor = AllPopups().Single(window => window.Name == "GridFolderEditor" && window.Visible);
                var field = FindChildrenIn<LineEdit>(editor).Single(edit => edit.Name == "GridFolderName");
                Require(field.HasFocus() && !FindChildrenIn<Control>(editor).Any(control => control.Name == "GridFolderKind" || control.Name == "GridFolderOpen"),
                    "a new folder asks only for its name and look");
                field.Text = name;
                return editor;
            }
            async Task Save(PopupPanel editor)
            {
                FindChildrenIn<Button>(editor).Single(button => button.Name == "Apply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                // Back to the Grid: the panel underneath is closed with nothing to save.
                if (!IsInstanceValid(editor) || !editor.Visible)
                    await ClosePanel();
            }
            int SlotOfFolder(long id) => GridTiles().SlotOf(tile => tile.Folder && tile.Id == id);

            ShowGrid(profile, 0);
            await Frame();
            var editor = await NewFolder("");
            await Save(editor);
            Require(editor.Visible && FindChildrenIn<Label>(editor).Single(label => label.Name == "GridFolderStatus").Text.Length > 0 && layouts.Folders(profile.Id).Count == 0,
                "a folder needs a name");
            editor.Hide();
            await ClosePanel();
            await SetGridView(panel => PickOption(panel, "GridFolderOpen", (int)GridFolderOpen.Window));
            editor = await NewFolder("Smoke folder");
            await Save(editor);
            var manual = layouts.Folders(profile.Id).Single();
            Require(!manual.Automatic && GridTiles().FolderAt(GridTiles().FocusedSlot ?? -1) == manual.Id,
                "the controller creates a manual folder and selects it");

            GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game));
            long gameId = GridTiles().GameAt(GridTiles().FocusedSlot!.Value)!.Value;
            await GridOption("Mover a carpeta", "Move to folder");
            await Tap(JoyButton.DpadDown);
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(layouts.FolderGames(profile.Id, manual).Select(item => item.Id).SequenceEqual([gameId])
                && GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == gameId) < 0,
                "Move to folder takes the game out of the grid");

            // In a window, the folder keeps the Grid's own look.
            GridTiles().FocusSlot(SlotOfFolder(manual.Id));
            await Tap((JoyButton)_controls.Confirm);
            var view = AllPopups().Single(panel => panel.Name == "GridFolderView" && panel.Visible);
            var inside = FindChildrenIn<GridSurface>(view).Single();
            Require(inside.TileCount == 1 && inside.ContainsFocus && FindChildrenIn<PanelContainer>(view).Any(panel => panel.Name == "GridFolderFrame"),
                "Confirm opens a window folder in the Grid's style with its game selected");
            await Tap(JoyButton.DpadDown);
            var takeOut = FindChildrenIn<Button>(view).Single(button => button.Name == "GridFolderTakeOut");
            Require(takeOut.HasFocus(), "down from the folder games reaches Take out");
            await Tap((JoyButton)_controls.Confirm);
            Require(inside.Removing && inside.ContainsFocus && inside.TileNode(0) is { RemoveBadge: true }
                && layouts.FolderGames(profile.Id, manual).Count == 1, "Take out marks the games and waits for a choice");
            await Tap((JoyButton)_controls.Back);
            Require(view.Visible && !inside.Removing && layouts.FolderGames(profile.Id, manual).Count == 1, "Back cancels removal without moving a game");
            await Tap(JoyButton.DpadDown);
            await Tap((JoyButton)_controls.Confirm);
            await Tap((JoyButton)_controls.Confirm);
            Require(layouts.FolderGames(profile.Id, manual).Count == 0 && GridTiles().GameAt(0) == gameId,
                "choosing a marked game returns it to the first slot of the main grid");
            await Tap((JoyButton)_controls.Back);
            Require(!IsInstanceValid(view) || !view.Visible, "Back closes the folder window");

            // Edit mode: a game dropped on a manual folder goes inside.
            ShowGrid(profile, -1, 0, selectedFolder: manual.Id);
            await Frame();
            await GridOption("Editar diseño", "Edit layout");
            int source = GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game);
            long dropped = GridTiles().GameAt(source)!.Value;
            GridTiles().FocusSlot(source);
            await Tap((JoyButton)_controls.Confirm);
            GridTiles().Select(SlotOfFolder(manual.Id));
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(layouts.FolderGames(profile.Id, manual).Select(item => item.Id).SequenceEqual([dropped]),
                "dropping a game on a manual folder puts it inside");
            await Tap((JoyButton)_controls.Back);

            // Expanded inside the grid: its games appear in a band below it; Back closes it with the folder selected.
            await SetGridView(panel => PickOption(panel, "GridFolderOpen", (int)GridFolderOpen.Inline));
            ShowGrid(profile, -1, 0, selectedFolder: manual.Id);
            await Frame();
            await Frame();
            await Tap((JoyButton)_controls.Confirm);
            var tiles = GridTiles();
            string droppedTitle = _database.Library.ListAll(profile.Id).Single(game => game.Id == dropped).Title;
            Require(tiles.FolderExpanded && tiles.FocusedBand == 0 && FindChildrenIn<Control>(tiles).Any(control => control.Name == "GridFolderBand" && control.Visible)
                && GridTitle() == droppedTitle, "an inline folder expands inside the grid with its first game selected");
            Require(tiles.AccessibilityName.Contains(droppedTitle), "an expanded folder announces the selected game to screen readers");
            Require(FrontInterface()!.SelectedGame()?.Id == dropped, "the shortcuts act on the game selected inside the expanded folder");
            await Tap((JoyButton)_controls.Back);
            Require(!tiles.FolderExpanded && tiles.FolderAt(tiles.FocusedSlot ?? -1) == manual.Id, "Back collapses the folder and selects it again");

            // Folders of earlier versions: an automatic one becomes manual with the games it showed; the console look
            // shows thumbnails; every folder opens as the Grid says (here full screen).
            layouts.SetFolderLook(profile.Id, manual.Id, GridFolderLook.Platform, platform: "Cloud");
            // A game already in another folder stays there.
            var alreadyFiled = layouts.FolderGames(profile.Id, layouts.Folders(profile.Id).Single(item => item.Id == manual.Id)).Select(item => item.Id).ToHashSet();
            var expected = _database.Collections.List(profile.Id, new GameFilter { Platforms = ["Cloud"] }).Where(item => !alreadyFiled.Contains(item.Id)).ToList();
            long cloudId = layouts.CreateFolder(profile.Id, "Smoke cloud", new GameFilter { Platforms = ["Cloud"] }, GridFolderOpen.Window);
            await SetGridView(panel => PickOption(panel, "GridFolderOpen", (int)GridFolderOpen.FullScreen));
            ShowGrid(profile, -1, 0, selectedFolder: cloudId);
            await Frame();
            await Frame();
            var cloud = layouts.Folders(profile.Id).Single(item => item.Id == cloudId);
            var cell = GridTiles().TileNode(SlotOfFolder(manual.Id));
            Require(!cloud.Automatic && layouts.FolderGames(profile.Id, cloud).Select(item => item.Id).Order().SequenceEqual(expected.Select(item => item.Id).Order())
                && cell is not null && !cell.Lines.SequenceEqual(["Cloud"]),
                $"an automatic folder becomes manual with its games and a console look shows its games (automatic {cloud.Automatic}, games {layouts.FolderGames(profile.Id, cloud).Count}/{expected.Count}, lines {string.Join("|", cell?.Lines ?? [])})");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(GridTiles().TileTitles.Order().SequenceEqual(expected.Select(item => item.Title).Order())
                && FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "GridCollection").Text.Contains("Smoke cloud"),
                "a folder opens full screen when the Grid says so");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(GridTiles().FolderAt(GridTiles().FocusedSlot ?? -1) == cloud.Id, "Back returns to the grid with the folder selected");
            await SetGridView(panel => PickOption(panel, "GridFolderOpen", (int)GridFolderOpen.Inline));
            ShowGrid(profile, -1, 0, selectedFolder: cloudId);
            await Frame();

            await GridOption("Eliminar carpeta", "Delete folder");
            InWindow<Button>(Dialog("DataConfirm"), "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(layouts.Folders(profile.Id).All(item => item.Id != cloud.Id), "Options deletes the selected folder");
            layouts.DeleteFolder(profile.Id, manual.Id);
            layouts.Reset(profile.Id);
            ShowGrid(profile);
            await Frame();
        }

        async Task CheckPagedWidgetFootprint()
        {
            var surface = new GridSurface { Size = new Vector2(880, 535), ReduceMotion = true };
            GetTree().Root.AddChild(surface);
            try
            {
                var slots = new GridSurface.Tile?[16];
                slots[0] = new GridSurface.Tile(1, "Widget", Widget: true, Width: 3, Height: 2);
                slots[12] = new GridSurface.Tile(2, "Blocks the first destination");
                surface.Configure(slots, GridNavigation.Pages, GridTileSize.Medium, editing: true);
                surface.GrabFocus();
                surface.Lift(0);
                await Frame();
                Require(surface.Rows == 2 && surface.Columns == 4, "the placement fixture has two rows and four columns per page");
                await Tap(JoyButton.DpadRight);
                Require(surface.Page == 1 && surface.SelectedCell == 9 && surface.Holding == 0,
                    "the next page skips an empty anchor with a game under the widget footprint");
                await Tap(JoyButton.DpadDown);
                await Tap(JoyButton.DpadUp);
                Require(surface.SelectedCell == 9 && surface.TileNode(0) is { Held: true } held && surface.GetGlobalRect().Encloses(held.GetGlobalRect()),
                    "a two-row widget stays fully visible and cannot move to the lower row of a two-row page");
                await Tap(JoyButton.DpadRight);
                Require(surface.Page == 2 && surface.SelectedCell == 16, "the widget skips the right edge and reaches the blank page");
                await Tap(JoyButton.DpadLeft);
                Require(surface.Page == 1 && surface.SelectedCell == 9, "returning from the right skips anchors that cross the page edge");
                int? dropped = null;
                surface.MoveRequested += (_, cell) => dropped = cell;
                await Tap((JoyButton)_controls.Confirm);
                Require(dropped == 9 && surface.PlacementAfterMove(0, 9)?.Any(cell => cell.Slot == 0 && cell.Cell == 9) == true,
                    "the destination shown while carrying is also valid when dropping the widget");
            }
            finally
            {
                surface.QueueFree();
                await Frame();
                GridTiles().GrabFocus();
            }
        }

        async Task CheckGridWidgets()
        {
            var profile = _store.GetActiveProfile()!;
            var layouts = _database.GridLayouts;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string gif = Path.Combine(directory, "widget fixture.gif");
            var gifBytes = Convert.FromBase64String(
                "R0lGODlhAgACAIEAAP8AAAD/AAAA/wAAACH5BAQKAAAALAAAAAACAAIAAAIDRBgUACH5BAQKAAAALAAAAAACAAIAAAIDlCgVADs=");
            // Mark palette index 0 transparent in the first frame and index 2 in the second.
            gifBytes[28] |= 1;
            gifBytes[52] |= 1;
            gifBytes[55] = 2;
            File.WriteAllBytes(gif, gifBytes);
            string jpeg = Path.Combine(directory, "widget fixture.JPEG");
            using (var picture = Image.CreateEmpty(1600, 900, false, Image.Format.Rgb8))
            {
                picture.Fill(new Color("3068a0"));
                Require(picture.SaveJpg(jpeg) == Error.Ok, "the JPEG widget fixture is written");
            }
            string svg = Path.Combine(directory, "widget fixture.svg");
            File.WriteAllText(svg, """
                <svg xmlns="http://www.w3.org/2000/svg" width="64" height="32">
                    <circle cx="32" cy="16" r="16" fill="#3068a0"/>
                </svg>
                """);
            string tga = Path.Combine(directory, "widget fixture.tga");
            File.WriteAllBytes(tga, [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 1, 0, 24, 0x20, 0, 0, 255, 0, 255, 0]);
            string corrupt = Path.Combine(directory, "widget invalid.jpeg");
            File.WriteAllText(corrupt, "invalid JPEG");
            // 2026-12-15: the widget editor, from the edit-mode menu: choose, preview, confirm and place it.
            async Task<PopupPanel> AddWidget(GridWidgetKind kind, string? image = null, string? album = null, int musicGroup = 0)
            {
                if (!_gridEditing)
                {
                    _gridEditing = true;
                    ShowGrid(profile);
                    await Frame();
                }
                await GridOption("Añadir widget", "Add widget");
                var dialog = AllPopups().Single(panel => panel.Name == "GridWidgetEditor" && panel.Visible);
                await Frame();
                Require(InWindow<Button>(dialog, "GridWidgetKindClock").HasFocus(), "the add-widget editor opens on its first widget");
                if (kind == GridWidgetKind.Clock)
                {
                    // Two columns: Digital | Analog, Last game | Random game, Time played | Image…
                    InWindow<Button>(dialog, "GridWidgetKindRandomGame").GrabFocus();
                    await Tap(JoyButton.DpadUp);
                    await Frame();
                    Require(InWindow<Button>(dialog, "GridWidgetKindAnalogClock").HasFocus(),
                        "up from Random game reaches the analog clock above it");
                    InWindow<Button>(dialog, "GridWidgetKindPlayTime").GrabFocus();
                    await Tap(JoyButton.DpadUp);
                    await Frame();
                    Require(InWindow<Button>(dialog, "GridWidgetKindLastGame").HasFocus(),
                        "up from Time played reaches Last game above it");
                }
                var choice = FindChildrenIn<Button>(dialog).Single(button => button.Name == $"GridWidgetKind{kind}");
                Require(FindChildrenIn<GridTile>(dialog).Single().Kind == GridTileKind.Widget, "the widget editor shows a live preview");
                choice.GrabFocus();
                await Frame();
                var settingsScroll = InWindow<ScrollContainer>(dialog, "GridWidgetSettingsScroll");
                float choiceOffset = choice.GetGlobalRect().Position.Y - settingsScroll.GetGlobalRect().Position.Y;
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                if (kind == GridWidgetKind.AnalogClock)
                {
                    var selected = InWindow<Button>(dialog, "GridWidgetKindAnalogClock");
                    float offset = selected.GetGlobalRect().Position.Y - settingsScroll.GetGlobalRect().Position.Y;
                    Require(selected.HasFocus() && Mathf.Abs(offset - choiceOffset) <= 1.5f,
                        "the widget type stays at the same visible position when the analog options appear");
                }
                if (album is not null)
                {
                    if (musicGroup > 0)
                    {
                        InWindow<GridStepper>(dialog, "GridWidgetMusicKind").Choose(musicGroup);
                        await Frame();
                    }
                    InWindow<Button>(dialog, "GridWidgetMusicChoose").GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    var picker = Dialog("GridWidgetMusicPicker");
                    Require(picker.Visible && dialog.Visible, "the music widget opens a separate picker over its editor");
                    if (musicGroup == 2)
                        Require(FindChildrenIn<GridChoiceRow>(picker).Count(row => row.TooltipText is "Canciones favoritas" or "Descargadas") == 2,
                            "the music widget offers the automatic favourite and downloaded playlists");
                    FindChildrenIn<GridChoiceRow>(picker).Single(row => row.TooltipText == album).GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    await Until(() => _windowLayer.Active == dialog, "choosing the album returns to the widget editor");
                }
                if (kind == GridWidgetKind.PlayTime)
                {
                    InWindow<GridStepper>(dialog, "GridPlayTimeStyle").GrabFocus();
                    await Tap(JoyButton.DpadLeft);
                    await Frame();
                    Require(_windowLayer.Active == dialog && InWindow<GridStepper>(dialog, "GridPlayTimeStyle").HasFocus()
                        && InWindow<GridStepper>(dialog, "GridPlayTimeStyle").Index == Enum.GetValues<PlayTimeStyle>().Length - 1,
                        "the D-pad moves from the first to the last play time style in the widget editor");
                    await Tap(JoyButton.DpadRight);
                    await Frame();
                    await Tap(JoyButton.DpadRight);
                    await Frame();
                    Require(_windowLayer.Active == dialog && InWindow<GridStepper>(dialog, "GridPlayTimeStyle").HasFocus()
                        && InWindow<GridStepper>(dialog, "GridPlayTimeStyle").Index == (int)PlayTimeStyle.Led
                        && InWindow<GridStepper>(dialog, "GridPlayTime_unlit").IsVisibleInTree(),
                        "the D-pad selects LED and updates its options while keeping focus on the style");
                    Require(dialog.FindChild("GridPlayTimeName", true, false) is null && dialog.FindChild("GridPlayTimeLogo", true, false) is null,
                        "the library-wide play time hides the options of a specific game");
                    InWindow<GridStepper>(dialog, "GridPlayTimeScope").GrabFocus();
                    await PressKey(Key.Right);
                    Require(InWindow<GridStepper>(dialog, "GridPlayTimeScope").HasFocus()
                        && InWindow<Button>(dialog, "GridPlayTimeChoose").IsVisibleInTree()
                        && InWindow<GridStepper>(dialog, "GridPlayTimeName").IsVisibleInTree(),
                        "the keyboard keeps focus on the play time scope when the game picker appears");
                    InWindow<Button>(dialog, "GridPlayTimeChoose").GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    var picker = Dialog("GridPlayTimeGamePicker");
                    InWindow<LineEdit>(picker, "GridPlayTimeSearch").GrabFocus();
                    await Tap(JoyButton.DpadDown);
                    var chosen = FindChildrenIn<GridChoiceRow>(picker).Single(row => row.HasFocus());
                    await Tap((JoyButton)_controls.Confirm);
                    Require(chosen.Chosen && picker.Visible, "the D-pad selects a game and keeps the picker open until confirmation");
                    InWindow<Button>(picker, "Apply").GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    await Until(() => _windowLayer.Active == dialog, "confirming the game returns to the widget editor");
                }
                if (image is not null)
                {
                    FindChildrenIn<Button>(dialog).Single(button => button.Name == "GridWidgetBrowse").GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    var browser = AllPopups().Single(panel => panel.Name == "GridWidgetImageBrowser" && panel.Visible);
                    browser.Hide();
                    _gridWidgetEditorFile?.Invoke(image);
                    await Frame();
                    var size = InWindow<GridStepper>(dialog, "GridWidgetSize");
                    size.Choose(GridWidget.Sizes(kind).Count - 1);
                    var holder = InWindow<Control>(dialog, "GridWidgetPreview");
                    var tile = FindChildrenIn<GridTile>(dialog).Single();
                    Require(holder.GetGlobalRect().Encloses(tile.GetGlobalRect()), "the largest widget preview fits inside its fixed panel");
                    if (image == jpeg)
                        Require(tile.Picture?.GetWidth() == 1600 && !tile.PictureOverFill, "the widget previews a .JPEG at full resolution with its opaque cover");
                    if (image == svg)
                        Require(tile.Picture?.GetWidth() == 2048 && tile.PictureOverFill, "the SVG preview rasterizes at widget resolution and uses the Grid fill");
                    if (image == tga)
                        Require(tile.Picture?.GetWidth() == 2 && !tile.PictureOverFill, "the widget previews an opaque TGA");
                    if (image == gif)
                        Require(tile.Picture is not null && tile.PictureOverFill, "an animated GIF with transparency previews over the Grid fill");
                    size.Choose(0);
                }
                FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                await Frame();
                if (!IsInstanceValid(dialog) || !dialog.Visible)
                {
                    // Placed where the user likes: the new widget is lifted; Confirm drops it.
                    Require(GridTiles().Holding is int held && GridTiles().WidgetAt(held) is not null, "a confirmed widget returns to the Grid lifted to be placed");
                    await Tap((JoyButton)_controls.Confirm);
                    await Frame();
                    await Tap((JoyButton)_controls.Back);
                    await Frame();
                }
                return dialog;
            }
            async Task ShowWidget(long id)
            {
                _gridEditing = false;
                ShowGrid(profile);
                await Frame();
                await Frame();
                GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Widget && tile.Id == id));
                await Frame();
            }

            ShowGrid(profile, 0);
            await Frame();
            await AddWidget(GridWidgetKind.Clock);
            var clock = layouts.Widgets(profile.Id).Single();
            await ShowWidget(clock.Id);
            var clockTile = GridTiles().TileNode(GridTiles().FocusedSlot ?? -1);
            Require(clock.Kind == GridWidgetKind.Clock && GridTiles().WidgetAt(GridTiles().FocusedSlot ?? -1) == clock.Id
                && clockTile is not null && clockTile.Lines.Any(line => line.Contains(':')),
                "the controller adds a clock widget that shows the time");
            var preferences = _database.Collections.GetGridPreferences(profile.Id);
            foreach (var distribution in new[] { GridDistribution.Presentation, GridDistribution.Full })
            {
                _database.Collections.SaveGridPreferences(profile.Id, preferences with
                {
                    Appearance = preferences.Appearance with { Distribution = distribution }
                });
                await ShowWidget(clock.Id);
                Require(!GridNode("GridSelectionTitle").IsVisibleInTree() && !GridNode("GridNamePill").Visible
                    && !GridNode("GridPresentationChips").GetChildren().OfType<Label>().Any() && GridTiles().AccessibilityName.Contains(WidgetName(clock.Kind)),
                    $"the widget title stays hidden in {distribution} and remains accessible");
                int gameSlot = GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game);
                GridTiles().FocusSlot(gameSlot);
                await Frame();
                Require(GridNode("GridSelectionTitle").IsVisibleInTree() || GridNode("GridPresentationLogo").IsVisibleInTree(),
                    $"selecting a game restores its title or logo in {distribution}");
            }
            _database.Collections.SaveGridPreferences(profile.Id, preferences);
            await ShowWidget(clock.Id);
            // A wide widget takes two cells of the modular grid: the editor changes its size.
            await GridOption("Editar widget", "Edit widget");
            var resize = AllPopups().Single(panel => panel.Name == "GridWidgetEditor" && panel.Visible);
            var clockStyle = InWindow<GridStepper>(resize, "GridClockStyle");
            clockStyle.GrabFocus();
            await Tap(JoyButton.DpadRight);
            await Frame();
            Require(InWindow<GridStepper>(resize, "GridClockStyle").HasFocus()
                && InWindow<GridStepper>(resize, "GridClockMinimalDate").IsVisibleInTree(),
                "the digital clock style changes with the controller and focuses the same control");
            InWindow<GridStepper>(resize, "GridClockStyle").Choose((int)GridClockStyle.DarkHour);
            await Frame();
            Require(InWindow<GridStepper>(resize, "GridTheme_variant").Index == 0,
                "the new theme starts on its default design");
            InWindow<GridStepper>(resize, "GridTheme_variant").Choose(2);
            await Frame();
            Require(InWindow<GridStepper>(resize, "GridTheme_daypart").IsVisibleInTree()
                && resize.FindChild("GridTheme_water", true, false) is null && resize.FindChild("GridTheme_auto", true, false) is null,
                "the SEES calendar shows the time-of-day label option and only offers manual design selection");
            InWindow<Button>(resize, "GridClockReset").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(InWindow<Button>(resize, "GridClockReset").HasFocus()
                && InWindow<GridStepper>(resize, "GridTheme_variant").Index == 0 && resize.FindChild("GridTheme_daypart", true, false) is null,
                "the digital clock resets its current style and keeps focus when its options change");
            InWindow<GridStepper>(resize, "GridClockStyle").Choose((int)GridClockStyle.Vertical);
            await Frame();
            Require(resize.FindChild("GridClockSeconds", true, false) is null && resize.FindChild("GridClockTypeface", true, false) is GridStepper,
                "the vertical clock has a typeface selector and omits seconds");
            InWindow<GridStepper>(resize, "GridClockStyle").Choose((int)GridClockStyle.Circular);
            await Frame();
            InWindow<GridStepper>(resize, "GridClockSeconds").Choose(1);
            InWindow<GridStepper>(resize, "GridClockFormat").Choose(0);
            InWindow<GridStepper>(resize, "GridClockCircularBackground").Choose(0);
            InWindow<Button>(resize, "GridClockRingColor").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var picker = Dialog("GridColor");
            var hex = InWindow<LineEdit>(picker, "GridColorHex");
            hex.Text = "#AE60FA";
            hex.EmitSignal(LineEdit.SignalName.TextChanged, hex.Text);
            InWindow<Button>(picker, "Apply").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => _windowLayer.Active == resize, "the clock colour picker returns to the editor");
            var sizeStepper = FindChildrenIn<GridStepper>(resize).Single(item => item.Name == "GridWidgetSize");
            sizeStepper.GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(FindChildrenIn<GridTile>(resize).Single().Size.X > FindChildrenIn<GridTile>(resize).Single().Size.Y * 1.5f, "the preview grows with the size");
            InWindow<Button>(resize, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            ShowGrid(profile);
            await Frame();
            clock = layouts.Widgets(profile.Id).Single();
            long clockId = clock.Id;
            // Shown again from the top, the widget may lie below the visible rows: the Grid scrolls to it.
            GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Widget && tile.Id == clockId));
            for (int wait = 0; wait < 20 && GridTiles().TileNode(GridTiles().SlotOf(tile => tile.Widget && tile.Id == clockId)) is null; wait++)
                await Frame();
            var surface = GridTiles();
            int wideSlot = surface.SlotOf(tile => tile.Widget && tile.Id == clock.Id);
            var wide = surface.TileNode(wideSlot);
            Require(clock is { Width: 2, Height: 1, Clock: { Style: GridClockStyle.Circular, Use24Hour: false, ShowSeconds: true, CircularLight: true, RingColor: "ae60fa" } }
                && wide is not null && wide.Size.X > surface.TileSide * 1.9f && Mathf.IsEqualApprox(wide.Size.Y, surface.TileSide),
                $"a widget can take two cells and is drawn across them (widget {clock.Width}x{clock.Height}, slot {wideSlot}, tile {wide?.Size}, side {surface.TileSide})");
            surface.FocusSlot(wideSlot);
            await PressKey(GridEditKey);
            Require(GridTiles().Editing && GridTiles().FocusedSlot is int widgetSlot && GridTiles().WidgetAt(widgetSlot) == clock.Id,
                "entering edit mode keeps the focused widget selected");
            await PressKey(Key.Escape);
            surface = GridTiles();
            var wideRect = surface.Plan.Rects[surface.Plan.Slots.ToList().IndexOf(wideSlot)];
            if (wideRect.X > 0 && surface.Plan.ItemAt(wideRect.X - 1, wideRect.Y) >= 0)
            {
                await Tap(JoyButton.DpadLeft);
                Require(surface.FocusedSlot is int previous && surface.Plan.Rects[surface.Plan.Slots.ToList().IndexOf(previous)].Right == wideRect.X,
                    "left from a wide widget reaches the cell before it");
                await Tap(JoyButton.DpadRight);
                Require(surface.FocusedSlot == wideSlot, "right from the cell before a wide widget selects the widget");
            }

            await AddWidget(GridWidgetKind.AnalogClock);
            var analog = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.AnalogClock);
            await ShowWidget(analog.Id);
            Require(GridTiles().WidgetAt(GridTiles().FocusedSlot ?? -1) == analog.Id && GridTiles().AccessibilityName.Contains(WidgetName(analog.Kind)),
                "the analog clock is a separate widget that can be added with the controller");
            await GridOption("Editar widget", "Edit widget");
            var analogEditor = Dialog("GridWidgetEditor");
            InWindow<GridStepper>(analogEditor, "GridAnalogSecondHand").Choose(0);
            InWindow<GridStepper>(analogEditor, "GridAnalogSweep").Choose(1);
            InWindow<GridStepper>(analogEditor, "GridAnalogStyle").Choose((int)GridAnalogStyle.Elegant);
            await Frame();
            Require(InWindow<GridStepper>(analogEditor, "GridAnalogStyle").HasFocus()
                && InWindow<GridStepper>(analogEditor, "GridAnalogDate").IsVisibleInTree(), "analog styles keep controller focus and expose a date only where supported");
            InWindow<GridStepper>(analogEditor, "GridAnalogDate").Choose(0);
            InWindow<GridStepper>(analogEditor, "GridAnalog_metal").Choose(2);
            InWindow<GridStepper>(analogEditor, "GridAnalog_reflections").Choose(0);
            InWindow<Button>(analogEditor, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var savedAnalog = layouts.Widgets(profile.Id).Single(widget => widget.Id == analog.Id).AnalogClock;
            Require(savedAnalog is { Style: GridAnalogStyle.Elegant, ShowSecondHand: false, Sweep: true, ShowDate: false }
                && savedAnalog.Choice("metal", 0, 3) == 2 && !savedAnalog.Toggle("reflections"),
                "analog controller edits save the general and style-specific controls independently");
            await ShowWidget(analog.Id);
            await GridOption("Editar widget", "Edit widget");
            var themeEditor = Dialog("GridWidgetEditor");
            InWindow<GridStepper>(themeEditor, "GridAnalogStyle").Choose((int)GridAnalogStyle.Fog);
            await Frame();
            InWindow<GridStepper>(themeEditor, "GridTheme_variant").Choose(3);
            await Frame();
            Require(InWindow<GridStepper>(themeEditor, "GridTheme_variant").HasFocus()
                && themeEditor.FindChild("GridTheme_numbers", true, false) is null
                && themeEditor.FindChild("GridTheme_auto", true, false) is null
                && InWindow<GridStepper>(themeEditor, "GridTheme_glow").IsVisibleInTree(),
                "the analog save point keeps focus and exposes only its compatible choices");
            InWindow<GridStepper>(themeEditor, "GridTheme_glow").Choose(2);
            InWindow<Button>(themeEditor, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var themedAnalog = layouts.Widgets(profile.Id).Single(widget => widget.Id == analog.Id).AnalogClock!;
            Require(themedAnalog.Style == GridAnalogStyle.Fog && themedAnalog.Themes.For(GridClockTheme.Fog).Selected == 3
                && themedAnalog.Themes.For(GridClockTheme.Fog).Choice("glow", 1, 2) == 2
                && (themedAnalog with { Style = GridAnalogStyle.Elegant }).Choice("metal", 0, 3) == 2,
                "changing the analog theme saves its variant without losing earlier style settings");
            await ShowWidget(analog.Id);
            await GridOption("Editar widget", "Edit widget");
            var resetAnalog = Dialog("GridWidgetEditor");
            InWindow<Button>(resetAnalog, "GridClockReset").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(InWindow<Button>(resetAnalog, "GridClockReset").HasFocus()
                && InWindow<GridStepper>(resetAnalog, "GridTheme_variant").Index == 0 && resetAnalog.FindChild("GridTheme_glow", true, false) is null,
                "the analog clock resets its current style and keeps focus when its options change");
            InWindow<Button>(resetAnalog, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var restoredAnalog = layouts.Widgets(profile.Id).Single(widget => widget.Id == analog.Id).AnalogClock!;
            Require(restoredAnalog is { Style: GridAnalogStyle.Fog, ShowSecondHand: false, Sweep: true, ShowDate: false }
                && restoredAnalog.Themes.For(GridClockTheme.Fog).Selected == 0
                && (restoredAnalog with { Style = GridAnalogStyle.Elegant }).Choice("metal", 0, 3) == 2,
                "the saved analog reset preserves its general settings and the options of other styles");
            layouts.DeleteWidget(profile.Id, analog.Id);
            var rejected = await AddWidget(GridWidgetKind.Image, corrupt);
            Require(IsInstanceValid(rejected) && rejected.Visible && FindChildrenIn<Label>(rejected).Single(label => label.Name == "GridWidgetStatus").Text.Length > 0
                && layouts.Widgets(profile.Id).Count == 1, "the widget editor rejects a file that is not an image");
            rejected.Hide();
            foreach (var (path, extension, width, transparent) in new[] { (jpeg, ".jpg", 1600, false), (svg, ".svg", 2048, true), (tga, ".tga", 2, false) })
            {
                await AddWidget(GridWidgetKind.Image, path);
                var placed = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.Image);
                await ShowWidget(placed.Id);
                var tile = GridTiles().TileNode(GridTiles().FocusedSlot ?? -1);
                Require(placed.Media!.EndsWith(extension) && tile?.Picture?.GetWidth() == width && tile.PictureOverFill == transparent,
                    $"the placed {extension} widget reloads with the same resolution and fit");
                if (transparent)
                    Require(tile!.Fill == new Color(_database.Collections.GetGridPreferences(profile.Id).Appearance.Color), "transparent art uses the current Grid color");
                layouts.DeleteWidget(profile.Id, placed.Id);
            }
            await AddWidget(GridWidgetKind.Image, gif);
            var image = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.Image);
            await ShowWidget(image.Id);
            bool reduced = profile.Settings.Display.ReduceMotion;
            Require(image.Media!.EndsWith(".gif") && _database.GridMedia.PathOf(image.Media) is not null
                && GridTiles().TileNode(GridTiles().FocusedSlot ?? -1) is { PictureOverFill: true }
                && GridTiles().AnimatedAt(GridTiles().FocusedSlot ?? -1) == !reduced, "a transparent GIF uses the Grid fill and follows Reduce motion");
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = profile.Settings.Display with { ReduceMotion = !reduced } });
            profile = _store.GetActiveProfile()!;
            await ShowWidget(image.Id);
            Require(GridTiles().AnimatedAt(GridTiles().FocusedSlot ?? -1) == reduced && GridTiles().ReduceMotion == !reduced,
                "the GIF animates only when motion is not reduced, and the Grid follows the same setting");
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = profile.Settings.Display with { ReduceMotion = reduced } });
            profile = _store.GetActiveProfile()!;

            // A shortcut needs something to open: without applications it explains where to add one.
            if (_database.Apps.List().Count == 0)
            {
                var noApp = await AddWidget(GridWidgetKind.App);
                Require(IsInstanceValid(noApp) && noApp.Visible && FindChildrenIn<Label>(noApp).Single(label => label.Name == "GridWidgetStatus").Text.Length > 0
                    && layouts.Widgets(profile.Id).All(widget => widget.Kind != GridWidgetKind.App), "an application shortcut needs an application");
                noApp.Hide();
            }
            long appId = _database.Apps.Add("Smoke app", Path.Combine(directory, "missing-app.exe"));
            await AddWidget(GridWidgetKind.App);
            var shortcut = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.App);
            await ShowWidget(shortcut.Id);
            Require(shortcut.TargetId("app") == appId && GridTiles().AccessibilityName.Contains("Smoke app")
                && !GridNode("GridSelectionTitle").IsVisibleInTree(), "an application shortcut keeps its accessible name without a title above the Grid");
            Require(FindChildrenIn<GridTile>(GridTiles()).Any(tile => tile.WidgetId == shortcut.Id && tile.AppBadge && tile.Picture is null),
                "an application shortcut shows its badge and falls back to its name when the program has no icon");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "InterfaceLaunchStatus").Text.Length > 0,
                "confirming an application shortcut tries to open it and reports the result");
            layouts.DeleteWidget(profile.Id, shortcut.Id);
            _database.Apps.Remove(appId);

            string audio = Path.Combine(directory, "grid-widget-album.wav");
            SyntheticVideo.WriteWav(audio, seconds: 1);
            const string albumTitle = "Grid widget album";
            long albumId = _database.Music.Import(new MusicAlbumProposal(directory, albumTitle, "Grid fixture", "", "", MusicKind.Album,
                [new MusicTrackProposal(audio, "Fixture", "Grid fixture", 1, 1, 1000)], null, null, null, null), MusicKind.Album);
            await AddWidget(GridWidgetKind.Music, album: albumTitle);
            var music = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.Music);
            Require(music.TargetId("album") == albumId, "the music widget saves the album chosen in its own window");
            layouts.DeleteWidget(profile.Id, music.Id);
            await AddWidget(GridWidgetKind.Music, album: "Fixture", musicGroup: 1);
            music = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.Music);
            long fixtureTrack = _database.Music.Tracks(albumId).Single().Id;
            Require(music.TargetId("track") == fixtureTrack && MusicWidgetTracks(music, profile.Id).SequenceEqual([fixtureTrack]),
                "the music widget can play one song chosen in its own window");
            layouts.DeleteWidget(profile.Id, music.Id);
            await AddWidget(GridWidgetKind.Music, album: "Descargadas", musicGroup: 2);
            music = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.Music);
            Require(music.Target == "music:downloaded", "the music widget can open the automatic downloaded playlist");
            layouts.DeleteWidget(profile.Id, music.Id);
            _database.Music.DeleteAlbum(albumId);

            // 2026-12-16: the random game widget flicks through the games, lands on one with confetti and forgets it
            // when the selection moves away.
            await AddWidget(GridWidgetKind.RandomGame);
            var random = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.RandomGame);
            await ShowWidget(random.Id);
            int randomSlot = GridTiles().FocusedSlot ?? -1;
            var randomTile = GridTiles().TileNode(randomSlot)!;
            bool still = FreshProfile(profile).Settings.Display.ReduceMotion;
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(still || randomTile.Shuffling, "confirming the random game widget starts flicking through the games");
            await Until(() => !randomTile.Shuffling, "the random game widget stops on a game");
            Require(_randomPicks.TryGetValue(random.Id, out long randomPick) && randomTile.Lines[^1] == _database.Library.ListAll(profile.Id).Single(game => game.Id == randomPick).Title
                && (still || randomTile.ConfettiCount > 0), "the random game widget shows the game it landed on and throws confetti");
            await Until(() => randomTile.ConfettiCount == 0, "the confetti falls and disappears");
            GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game));
            await Frame();
            Require(!_randomPicks.ContainsKey(random.Id), "moving away from the random game widget forgets its pick");
            layouts.DeleteWidget(profile.Id, random.Id);

            await AddWidget(GridWidgetKind.PlayTime);
            var playTime = layouts.Widgets(profile.Id).Single(widget => widget.Kind == GridWidgetKind.PlayTime);
            Require(playTime.PlayTime is { Style: PlayTimeStyle.Led, Specific: true, GameId: not null },
                "the play time widget saves the style and game chosen with the controller");
            await ShowWidget(playTime.Id);
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(FindChildrenIn<Label>(SmokeScreen).Any(label => label.Name == "StatisticsHeading"), "confirming the play time widget opens the statistics");

            await ShowWidget(clock.Id);
            await GridOption("Quitar widget", "Remove widget");
            _gridEditing = false;
            Require(layouts.Widgets(profile.Id).All(widget => widget.Id != clock.Id), "Options removes the selected widget");
            layouts.DeleteWidget(profile.Id, image.Id);
            layouts.DeleteWidget(profile.Id, playTime.Id);
            Require(_database.GridMedia.PathOf(image.Media) is null, "removing the last widget that uses an image deletes its copy");
            layouts.Reset(profile.Id);
            ShowGrid(profile);
            await Frame();
        }

        // R3: icons (full image, logo over a background, placeholder), status indicators and the icon of one game.
        async Task CheckGridIcons()
        {
            var profile = _store.GetActiveProfile()!;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            var games = _database.Collections.List(profile.Id, GameFilter.All);
            var pictured = games[0];
            var logoOnly = games[1];
            var bare = games[2];
            string Png(string name, Color colour, int width, int height, bool transparent = false)
            {
                string path = Path.Combine(directory, name);
                using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
                image.Fill(transparent ? Colors.Transparent : colour);
                image.FillRect(new Rect2I(width / 4, height / 4, width / 2, height / 2), colour);
                image.SavePng(path);
                return path;
            }
            _database.Resources.Import(pictured.Id, ResourceKind.Icon, Png("icon.png", new Color("e0503c"), 256, 256));
            _database.Resources.Import(logoOnly.Id, ResourceKind.Logo, Png("logo.png", new Color("ffffff"), 400, 160, transparent: true));
            _library.SavePersonalDetails(profile.Id, bare.Id, new PersonalGameDetails(Favorite: true, Status: GameStatus.Completed));
            var preferences = _database.Collections.GetGridPreferences(profile.Id);
            _database.Collections.SaveGridPreferences(profile.Id, preferences with
            {
                Appearance = preferences.Appearance with { Distribution = GridDistribution.Presentation }
            });
            ShowGrid(profile, -1, logoOnly.Id);
            var presentationLogo = (TextureRect)GridNode("GridPresentationLogo");
            var presentationTitle = (Label)GridNode("GridSelectionTitle");
            await Until(() => presentationLogo.Visible && presentationLogo.Texture is not null, "the current game's logo loads in the presentation");
            Require(!presentationTitle.Visible && GridTiles().AccessibilityName.Contains(logoOnly.Title),
                "the logo replaces the visible title and the game remains named for screen readers");
            GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == bare.Id));
            Require(!presentationLogo.Visible && presentationTitle.Visible && presentationTitle.Text == bare.Title,
                "moving to a game without a logo restores its title immediately");
            _database.Collections.SaveGridPreferences(profile.Id, preferences);
            ShowGrid(profile, -1, pictured.Id);
            await Frame();
            GridTile? Tile(long game) => GridTiles().TileNode(GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == game));
            await Until(() => Tile(pictured.Id)?.Picture is not null, "a game with an icon shows it as a full image");
            await Until(() => Tile(logoOnly.Id)?.Logo is not null, "a game with only a logo shows it over a background");
            var plain = Tile(bare.Id)!;
            Require(plain.Picture is null && plain.Logo is null && plain.Lines.SequenceEqual([bare.Title]) && plain.Favorite && plain.Status == GameStatus.Completed,
                "a game without artwork stays identifiable by its name, with its favourite and progress indicators");
            Require(Tile(pictured.Id)!.Size == plain.Size && Tile(logoOnly.Id)!.Size == plain.Size, "every game icon has the same size");
            // A store game whose folder is missing is drawn dimmed with the download badge; a local file is not.
            var probe = new GridTile();
            var missing = new GameEntry(-90, GameSource.Steam, "steam://rungameid/1", "Not installed", "Windows", "")
                { SteamAppId = 1, InstallPath = Path.Combine(directory, "missing-install") };
            BindGameTile(probe, missing, profile, GridAppearance.Default, new Dictionary<long, GridGameIcon>(), sample: true);
            bool dimmed = probe.NotInstalled;
            BindGameTile(probe, pictured, profile, GridAppearance.Default, new Dictionary<long, GridGameIcon>(), sample: true);
            Require(dimmed && !probe.NotInstalled && pictured.Availability != GameAvailability.NotInstalled,
                "a game that is not installed is marked as such, and an available one is not");
            probe.Free();

            // The icon of one game: its logo over a red background instead of the automatic picture.
            GridTiles().FocusSlot(GridTiles().SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == pictured.Id));
            await GridOption("Icono en la Cuadrícula…", "Icon in the Grid…");
            var dialog = Dialog("GridGameIcon");
            var iconStyle = FindChildrenIn<GridStepper>(dialog).Single(item => item.Name == "GridGameIconStyle");
            iconStyle.GrabFocus();
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadRight);
            InWindow<Button>(dialog, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await Frame();
            var gridColour = new Color(_database.Collections.GetGridPreferences(profile.Id).Appearance.Color);
            Require(_database.GridLayouts.GameIcons(profile.Id).TryGetValue(pictured.Id, out var own) && own is { Style: GridIconStyle.Logo }
                && Tile(pictured.Id) is { Picture: null } logoTile && logoTile.Fill == gridColour,
                "a game's own icon format is saved and, without a logo or screenshot, sits on the Grid's background");
            _database.GridLayouts.SetGameIcon(profile.Id, pictured.Id, GridIconStyle.Auto, null);

            // The Grid-wide format and the indicators.
            await SetGridView(choice => Pick(choice, "GridIconStyle", (int)GridIconStyle.Image));
            await Until(() => Tile(pictured.Id)?.Picture is not null && Tile(logoOnly.Id) is { Logo: null }, "the full-image format draws pictures only");
            await SetGridView(choice =>
            {
                Pick(choice, "GridIconStyle", (int)GridIconStyle.Auto);
                PanelToggle(choice, "Icons", "GridEditIndicators", false);
            });
            Require(Tile(bare.Id) is { ShowIndicators: false }, "the indicators can be hidden");
            await SetGridView(choice => PanelToggle(choice, "Icons", "GridEditIndicators", true));
            _library.SavePersonalDetails(profile.Id, bare.Id, new PersonalGameDetails());
            _database.Resources.Remove(pictured.Id, ResourceKind.Icon, 0);
            _database.Resources.Remove(logoOnly.Id, ResourceKind.Logo, 0);
            ShowGrid(profile);
            await Frame();
        }

        async Task CheckXmb()
        {
            var profile = _store.GetActiveProfile()!;
            _store.UpdateSettings(profile.Id, profile.Settings with
            {
                Interfaces = LauncherInterface.All, StartupInterface = LauncherInterface.Xmb,
                Display = new DisplayPreferences(145, true, true, 60)
            });
            profile = _store.GetActiveProfile()!;
            var windows = _library.ListByPlatform("Windows").Single();
            string fixture = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "fixture.png");
            _database.Resources.Import(windows.Id, ResourceKind.Background, fixture);

            await Tap(LauncherInput.Button(ShortcutAction.Interfaces));
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "interfaces", "the interface shortcut opens the menu at the interfaces");
            var choices = MenuRows();
            Require(choices.Length == Interfaces.Length, "the menu offers every working view");
            choices[0].GrabFocus();
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            Require(choices[2].HasFocus() && choices[2].Name == "UniversalInterfaceXmb", "the controller can select XMB after Shelf");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _tutorial is { Type: LauncherInterface.Xmb } run && run.Overlay.Visible, "XMB displays its first-use tutorial");
            Require(!_store.HasCompletedTutorial(profile.Id, LauncherInterface.Xmb), "the XMB tutorial is pending on entry");
            await Tap((JoyButton)_controls.Back);
            Require(_tutorial is null && _store.HasCompletedTutorial(profile.Id, LauncherInterface.Xmb) && _interfaceBrowser?.Name == "XmbBrowser",
                "Back skips the XMB tutorial, stores it as completed and stays in the XMB");
            var window = GetWindow();
            window.Mode = Window.ModeEnum.Windowed;
            await Frame();
            window.Size = new Vector2I(640, 360);
            await Until(() => window.Size == new Vector2I(640, 360), "the compact XMB viewport is active");
            await Frame();
            var browser = _interfaceBrowser!;
            Require(browser.Name == "XmbBrowser", "the quick selector opens XMB");
            if (DisplayServer.GetName() != "headless")
                Require(new Rect2(Vector2.Zero, window.Size).Encloses(browser.GetGlobalRect()),
                    $"XMB fits in a compact window at 145 percent text size ({browser.GetGlobalRect()}, minimum {browser.GetCombinedMinimumSize()}, window {window.Size})");
            var title = FindChildrenIn<Label>(browser).Single(label => label.Name == "XmbSelectedTitle");
            var background = FindChildrenIn<TextureRect>(browser).Single(rect => rect.Name == "XmbBackground");
            var timer = FindChildrenIn<Godot.Timer>(browser).Single(node => node.Name == "XmbPresentationDelay");
            Require(title.Text == "Test game 00", $"XMB opens on the first platform with sorted games ({title.Text})");
            var surface = FindChildrenIn<PanelContainer>(browser).Single(node => node.Name == "XmbNavigation");
            // R1: nothing sits above the XMB: up from the first game wraps to the last one, and the universal menu
            // (Menu, Tab) is the way to switch interface, with the focus back on the same game when it closes.
            Require(surface.GetGlobalRect().Size.Y >= browser.GetGlobalRect().Size.Y - 1, "the XMB waves fill the whole interface");
            await Tap(JoyButton.DpadUp);
            Require(surface.HasFocus() && title.Text == "Test game 24", "up from the first XMB game wraps to the last game in its platform");
            await Tap(JoyButton.DpadDown);
            Require(title.Text == "Test game 00", "down wraps to the first game in its platform");
            await OpenUniversal("UniversalInterface");
            Require(_menu is { } chooser && chooser.Path[^1].Key == "interfaces"
                && MenuRows().Single(row => row.Name == "UniversalInterfaceXmb").Trail == RowTrail.Current, "the universal menu opens the interfaces with XMB marked as active");
            await Tap((JoyButton)_controls.Back);
            Require(_menu is { } rootMenu && rootMenu.Path.Count == 1 && rootMenu.Dialog.GuiGetFocusOwner()?.Name == "UniversalInterface",
                "Back returns to the root of the menu with the interface switch selected");
            await Tap((JoyButton)_controls.Back);
            await Until(() => surface.HasFocus(), "closing the chooser returns the focus to the XMB");
            Require(title.Text == "Test game 00", "closing the chooser keeps the same XMB game");
            await MoveStick(JoyAxis.LeftY, 1);
            Require(surface.HasFocus() && title.Text == "Test game 01", "the left stick moves along the XMB games");
            await MoveStick(JoyAxis.LeftY, -1);
            // When the top button confirms, the game options move to L3.
            var regularControls = _controls;
            ApplyControls(regularControls with { Confirm = FaceButton.Top });
            await Tap(JoyButton.LeftStick);
            Require(XmbSideMenu() is not null, "L3 opens the XMB options menu when the top button is assigned to confirm");
            await Tap((JoyButton)_controls.Back);
            ApplyControls(regularControls);
            await Until(() => surface.HasFocus() && _windowLayer.Count == 0 && XmbSideMenu() is null, "closing the options menu returns the focus to the XMB");
            // 2026-12-23: the options start on Play, and the game's own ones are a level deeper; Back walks the levels.
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            await Until(() => XmbSideMenu() is not null, "Triangle opens the PS3 options menu");
            var firstOption = FindChildrenIn<Button>(XmbSideMenu()!).First();
            Require(firstOption.HasFocus() && firstOption.Name == "XmbOptionPlay", $"the options start on Play ({firstOption.Name})");
            FindChildrenIn<Button>(XmbSideMenu()!).Single(button => button.Name == "XmbOptionGame").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Button Option(string name) => FindChildrenIn<Button>(XmbSideMenu()!).Single(button => button.Name == name);
            Require(XmbSideMenu() is not null && Option("XmbOptionDetails").HasFocus() && _windowLayer.Count == 0, "the game options open in the same band, without a window");
            var optionGame = _library.ListAll(profile.Id).First(entry => entry.Title == title.Text);
            Option("XmbOptionFavorite").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(_library.GetPersonalDetails(profile.Id, optionGame.Id).Favorite && XmbSideMenu() is not null, "the favourite switches in place");
            await Tap((JoyButton)_controls.Confirm);
            Require(!_library.GetPersonalDetails(profile.Id, optionGame.Id).Favorite, "and back");
            await Tap((JoyButton)_controls.Back);
            Require(XmbSideMenu() is not null && Option("XmbOptionGame").HasFocus(), "Back returns to the first level on the line it left");
            await Tap((JoyButton)_controls.Back);
            await Until(() => surface.HasFocus() && _windowLayer.Count == 0, "closing the options returns the focus to the XMB");
            // The Music category follows the games, so left from the first platform reaches it; its items are the PS3's folders.
            var subtitleLabel = FindChildrenIn<Label>(browser).Single(label => label.Name == "XmbSelectedPlatform");
            await Tap(JoyButton.DpadLeft);
            Require(FindChildrenIn<Label>(browser).Single(label => label.Name == "XmbCategoryName").Text == T("Música", "Music")
                && title.Text == T("Bandas sonoras", "Soundtracks") && subtitleLabel.Text == T("0 álbumes · 0 canciones", "0 albums · 0 songs"),
                "left wraps to one Music category that starts on its soundtracks folder, empty before an import");
            ulong started = Time.GetTicksMsec();
            await Tap(JoyButton.DpadLeft);
            Require(title.Text == windows.Title && timer.WaitTime == 3 && timer.TimeLeft > 2.5 && background.Texture is null,
                "left wraps platforms and restarts the three-second presentation delay");
            await ToSignal(timer, Godot.Timer.SignalName.Timeout);
            Require(Time.GetTicksMsec() - started >= 2900 && background.Texture is not null, "the background comes from the selected game after three seconds");
            await Tap(JoyButton.DpadLeft);
            Require(title.Text != windows.Title && background.Texture is null && timer.TimeLeft > 2.5, "changing platform clears the previous artwork and starts a new delay");
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            Require(LaunchStatusText().Length > 0 && surface.HasFocus(), "XMB confirmation launches the selected game");
            await OpenInterfaceDetails();
            Require(FindChildrenIn<Label>(SmokeScreen).Any(label => label.Text == windows.Title), "the XMB Details button opens the game details");
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser?.Name == "XmbBrowser" && FindChildrenIn<Label>(_interfaceBrowser!).Any(label => label.Name == "XmbSelectedTitle" && label.Text == windows.Title),
                "returning from details restores the XMB selection");
            await CheckGlobalSearchR13(windows);
            await OpenUniversal("UniversalUser");
            await Until(() => SettingsShown && SettingsRows("categories").Any(row => row.Name == "SettingsUsers"),
                "the universal menu opens the Settings screen from the XMB");
            ShowStartupInterface(profile);
            Require(_interfaceBrowser?.Name == "XmbBrowser", "the startup preference opens XMB");
        }


        // Categories with icons, the three-second presentation with its 3D model and music, the global representation
        // and its per-game exceptions, the appearance and collections, all from the controller.
        async Task CheckXmbPresentation()
        {
            var profile = _store.GetActiveProfile()!;
            var previous = profile.Settings;
            _store.UpdateSettings(profile.Id, previous with { Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var windows = _library.ListByPlatform("Windows").Single();
            string data = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            // Half a second of 8-bit mono silence as a WAV file: the music the presentation plays for this game.
            string wav = Path.Combine(data, "theme.wav");
            byte[] samples = Enumerable.Repeat((byte)128, 4000).ToArray();
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write("RIFF"u8.ToArray());
                writer.Write(36 + samples.Length);
                writer.Write("WAVEfmt "u8.ToArray());
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(8000);
                writer.Write(8000);
                writer.Write((short)1);
                writer.Write((short)8);
                writer.Write("data"u8.ToArray());
                writer.Write(samples.Length);
                writer.Write(samples);
                writer.Flush();
                File.WriteAllBytes(wav, stream.ToArray());
            }
            _database.Resources.Import(windows.Id, ResourceKind.Music, wav);
            long favorites = _database.UserCollections.Create(profile.Id, "Favoritas XMB", null);
            _database.UserCollections.Add(profile.Id, favorites, windows.Id);
            // 2026-12-24: one that filters only by platform repeats a category the XMB already has, so it does not appear.
            _database.UserCollections.Create(profile.Id, "Repetida Windows", new GameFilter { Platforms = ["Windows"] });
            _database.UserCollections.Create(profile.Id, "Solo Windows", new GameFilter { Platforms = ["Windows"], Sources = [windows.Source] });

            Label Title() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "XmbSelectedTitle");
            Label Category() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "XmbCategoryName");
            Godot.Timer Delay() => FindChildrenIn<Godot.Timer>(_interfaceBrowser!).Single(node => node.Name == "XmbPresentationDelay");
            Control View() => FindChildrenIn<SubViewportContainer>(_interfaceBrowser!).Single(node => node.Name == "XmbPresentation");
            Node3D Turntable() => FindChildrenIn<Node3D>(_interfaceBrowser!).Single(node => node.Name == "XmbTurntable");
            AudioStreamPlayer Music() => FindChildrenIn<AudioStreamPlayer>(_interfaceBrowser!).Single(node => node.Name == "XmbMusic");
            bool HasPart(string name) => FindChildrenIn<Node3D>(Turntable()).Any(node => node.Name == name);
            // The first presentation waits the real three seconds; the rest fire the running delay at once to keep the
            // regression within its frame budget.
            async Task Presented(bool wait = false)
            {
                var delay = Delay();
                Require(!delay.IsStopped() && delay.TimeLeft > 2.5, "each selection starts its own three-second delay");
                if (wait)
                {
                    ulong started = Time.GetTicksMsec();
                    await ToSignal(delay, Godot.Timer.SignalName.Timeout);
                    Require(Time.GetTicksMsec() - started >= 2500, "the presentation waits for the three seconds");
                    return;
                }
                delay.Stop();
                delay.EmitSignal(Godot.Timer.SignalName.Timeout);
                await Frame();
            }

            ShowXmb(profile, "Windows", windows.Id);
            await Frame();
            var slots = FindChildrenIn<Button>(_interfaceBrowser!).Where(button => button.Name.ToString().StartsWith("XmbCategory", StringComparison.Ordinal) && button.Visible).ToArray();
            Require(slots.Length > 1 && slots.All(slot => slot.Icon is not null && slot.Text.Length == 0 && slot.TooltipText.Length > 0)
                && slots.Single(slot => slot.TooltipText == "Windows").Icon == XmbIncludedLogo("Windows") && XmbIncludedLogo("Windows") is not null
                && FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "XmbCategoryName").Text == "Windows",
                "XMB categories are icons, platforms with their included original logo; only the selected one is named");
            Require(Title().Text == windows.Title && !View().Visible && Delay().TimeLeft > 2.5, "opening a game starts its delay without a presentation");
            await Presented(wait: true);
            Require(View().Visible && HasPart("XmbModel") && Turntable().Position.X > 0.01f,
                "after three seconds the game's case enters the presentation from the side");
            Require(Music().Stream is AudioStreamWav && Music().Playing, "the game's music plays during the presentation");
            await Until(() => Turntable().Position.IsZeroApprox() && !Mathf.IsEqualApprox(Turntable().RotationDegrees.Y, -20f, 0.5f),
                "after entering, the case keeps turning slowly");
            await Capture("xmb-presentation");
            float angle = Turntable().RotationDegrees.Y;
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            Require(!Mathf.IsEqualApprox(Turntable().RotationDegrees.Y, angle), "the automatic rotation continues until the user inspects");

            // Collections are categories after the platforms; moving cancels the presentation and restarts the delay.
            for (int step = 0; step < 12 && !Category().Text.Contains("Favoritas XMB"); step++)
                await Tap(JoyButton.DpadRight);
            Require(Category().Text == "Favoritas XMB" && Title().Text == windows.Title
                && !View().Visible && !HasPart("XmbModel") && !Music().Playing && Delay().TimeLeft > 2.5,
                "a manual collection is an XMB category and changing category cancels the presentation");
            Require(FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name.ToString().StartsWith("XmbCategory", StringComparison.Ordinal)
                && button.ButtonPressed).Icon == XmbIcon(XmbIconKind.Collection), "a manual collection has its own icon");
            await Tap(JoyButton.DpadRight);
            Require(Category().Text == "Solo Windows" && Title().Text == windows.Title,
                "an automatic collection shows the games of its filter");

            // A per-game exception overrides the global representation.
            // The choice shows at once on a game already presented, and with the running delay otherwise.
            async Task PresentedAfterChoice()
            {
                if (Delay() is { } running && !running.IsStopped())
                {
                    running.Stop();
                    running.EmitSignal(Godot.Timer.SignalName.Timeout);
                }
                await Frame();
            }
            async Task ChoosePresentation(int value)
            {
                await XmbOption("Presentación de este juego…", "This game's presentation…");
                FindChildrenIn<Button>(XmbSideMenu()!).Single(button => button.Name == $"XmbOptionsValue{value}").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                Require(XmbSideMenu() is not null && FindChildrenIn<Button>(XmbSideMenu()!).Single(button => button.Name == "XmbOptionPresentation").HasFocus(),
                    "choosing a value folds the values and returns to their line");
                await Tap((JoyButton)_controls.Back);
                await Frame();
            }
            await ChoosePresentation(3);
            Require(_database.Xmb.GetException(profile.Id, windows.Id) == XmbRepresentation.None && Title().Text == windows.Title,
                "the controller saves a game's own presentation and keeps the selection");
            await PresentedAfterChoice();
            Require(!View().Visible && !HasPart("XmbModel") && Music().Playing
                && FindChildrenIn<TextureRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbBackground").Texture is not null,
                "a game set to background and music only shows no model");
            await ChoosePresentation(2);
            await PresentedAfterChoice();
            Require(View().Visible && HasPart("CardBody"), "a game set to the booklet shows the digital booklet");
            await ChoosePresentation(0);
            Require(_database.Xmb.GetException(profile.Id, windows.Id) is null, "a game can follow the global choice again");

            // The global choice: nothing but the background, without music.
            var presentationPanel = await OpenEditPanel("Presentation");
            PanelStep(presentationPanel, "XmbEditRepresentation", 2);
            InWindow<CheckButton>(presentationPanel, "XmbEditMusic").ButtonPressed = false;
            await SaveEdit(presentationPanel);
            await Presented();
            Require(!View().Visible && !Music().Playing && _database.Xmb.GetPreferences(profile.Id) is { Representation: XmbRepresentation.None, Music: false },
                "the global presentation choice and the music switch apply to every game");
            _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default);

            // Appearance: only colours and a background.
            ShowXmb(profile, "Windows", windows.Id);
            await Frame();
            var appearancePanel = await OpenEditPanel("Theme");
            await Until(() => appearancePanel.Position.X + appearancePanel.Size.X == GetWindow().Size.X && appearancePanel.Size.Y == GetWindow().Size.Y,
                "the XMB's panel is a band along the right edge");
            await EditColour(appearancePanel, "XmbEditWaveColor", "ff8800");
            Require(_database.Xmb.GetPreferences(profile.Id) is { WaveColor: "ff8800", Theme: XmbTheme.Custom }
                && InWindow<GridStepper>(appearancePanel, "XmbEditTheme").Index == (int)XmbTheme.Custom, "a wave colour applies at once with the custom theme");
            await Tap(JoyButton.RightShoulder);
            Require(InWindow<Button>(appearancePanel, "XmbEditTabBackground").ButtonPressed, "RB moves to the next category of the XMB's panel");
            PanelStep(appearancePanel, "XmbEditImage", 1);
            Require(InWindow<Button>(appearancePanel, "XmbEditImageBrowse").Visible && _database.Xmb.GetPreferences(profile.Id).BackgroundImage is null,
                "an own background image waits for a file");
            PanelPress(appearancePanel, "XmbEditImageBrowse");
            await PickFile("XmbEditImageBrowser", Path.Combine(data, "fixture.png"));
            await Until(() => _windowLayer.Active == appearancePanel, "the file browser returns to the XMB's panel");
            await SaveEdit(appearancePanel);
            var look = _database.Xmb.GetPreferences(profile.Id);
            var waves = (ShaderMaterial)FindChildrenIn<ColorRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbWaves").Material;
            Require(look.WaveColor == "ff8800" && look.BackgroundImage is not null && _database.GridMedia.PathOf(look.BackgroundImage) is not null
                && ((Color)waves.GetShaderParameter("wave")).IsEqualApprox(new Color("ff8800"))
                && FindChildrenIn<TextureRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbCustomBackground").Visible
                && Title().Text == windows.Title, "the wave colour and the background image apply to the XMB");
            await Capture("xmb-appearance");
            var defaultsPanel = await OpenEditPanel("Theme");
            InWindow<Button>(defaultsPanel, "XmbEditAppearanceDefaults").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await SaveEdit(defaultsPanel);
            Require(_database.Xmb.GetPreferences(profile.Id) == XmbPreferences.Default && _database.GridMedia.PathOf(look.BackgroundImage!) is null,
                "restoring the appearance removes the unused background image");

            // The presented model opens the inspection with the mouse.
            await Presented();
            var view = View();
            var centre = view.GetGlobalRect().GetCenter();
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = centre, GlobalPosition = centre });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = centre, GlobalPosition = centre });
            Input.FlushBufferedEvents();
            await Frame();
            if (DisplayServer.GetName() != "headless")
                Require(GetChildren().OfType<Control>().Any(child => child.Name == "GameInspection"), "clicking the presented case opens its inspection");
            else if (!GetChildren().OfType<Control>().Any(child => child.Name == "GameInspection" && !child.IsQueuedForDeletion()))
                await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            Require(GetChildren().OfType<Control>().Any(child => child.Name == "GameInspection" && !child.IsQueuedForDeletion()),
                "the XMB opens the inspection of the presented game");
            await Tap((JoyButton)_controls.Back);

            // Collections from the XMB itself.
            await EditAction("Collections", "XmbEditNewCollection");
            var editor = Dialog("ShelfCollectionEditor");
            FindChildrenIn<LineEdit>(editor).Single(field => field.Name == "ShelfCollectionName").Text = "Desde XMB";
            await Apply(editor);
            Require(Category().Text == "Desde XMB"
                && Title().Text == T("Sin juegos en esta categoría", "No games in this category"), "a collection created from the XMB opens as its category, with only its name");
            await Returned("Collections", "a new collection returns to the XMB's panel");
            await EditAction("Collections", "XmbEditDeleteCollection");
            await Apply(Dialog("ShelfDeleteCollection"));
            Require(!_database.UserCollections.List(profile.Id).Any(item => item.Name == "Desde XMB"), "the XMB deletes a collection after confirming");
            await CloseReturned("Collections", "deleting a collection returns to the XMB's panel");

            // Reduced motion places the model at once and keeps it still; navigation is unchanged.
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = new DisplayPreferences(100, false, true, 60) });
            profile = _store.GetActiveProfile()!;
            ShowXmb(profile, "Windows", windows.Id);
            await Frame();
            await Presented();
            Require(View().Visible && Turntable().Position.IsZeroApprox() && Mathf.IsEqualApprox(Turntable().RotationDegrees.Y, -20f, 0.01f),
                "reduced motion shows the case without its entrance");
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            Require(Mathf.IsEqualApprox(Turntable().RotationDegrees.Y, -20f, 0.01f), "reduced motion keeps the case still");
            await Tap(JoyButton.DpadRight);
            Require(Title().Text != windows.Title || Category().Text != "Windows", "reduced motion does not prevent navigation");

            foreach (var collection in _database.UserCollections.List(profile.Id))
                _database.UserCollections.Delete(profile.Id, collection.Id);
            _database.Resources.Remove(windows.Id, ResourceKind.Music, 0);
            _store.UpdateSettings(profile.Id, previous);
            ShowXmb(_store.GetActiveProfile()!);
            await Frame();
        }

        // R6: the PS3 layout (clock, fixed selection in the bar and the column), sounds, themes, logos, the download
        // mark and the launch animation that gives the XMB back with the same selection.
        // R7: the resource manager from the game options of the three interfaces: tabs from the physical format, LB/RB
        // and Page Down between tabs, a grid of results, the enlarged preview comparing current and new, the confirmation
        // before replacing, local files, a label per disc (visible on the 3D model), the format and the shelf of the game
        // apart from where it runs, and the provider settings. The network is replaced: no real provider is contacted.
        async Task CheckResourceManagerR7()
        {
            var profile = _store.GetActiveProfile()!;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string rom = Path.Combine(directory, "r7-discs.cue");
            File.WriteAllText(rom, "Synthetic file; never execute.");
            _library.Import(new GameImport(GameSource.Rom, rom, "PlayStation", Title: "R7 discs"));
            var game = _library.ListAll(profile.Id).Single(entry => entry.Title == "R7 discs");
            _database.Metadata.SaveDetails(game.Id, new GameDetails(DiscCount: "2"));
            string Art(string name, Color color)
            {
                string file = Path.Combine(directory, name);
                using var picture = Image.CreateEmpty(48, 48, false, Image.Format.Rgba8);
                picture.Fill(color);
                Require(picture.SavePng(file) == Error.Ok, "create the R7 artwork");
                return file;
            }
            string red = Art("r7-red.png", Colors.Red), blue = Art("r7-blue.png", Colors.Blue), green = Art("r7-green.png", Colors.Green);
            _database.Resources.ImportAt(game.Id, ResourceKind.Disc, 0, red);
            _artworkSearchOverride = (query, request) => request.Kind == ResourceKind.FullCover ? new ArtworkSearchResult(
            [
                new("launchbox", "Whole", new Uri("https://images.launchbox-app.com/whole.png"), new Uri("https://images.launchbox-app.com/whole.png"), 48, 48, "", null)
                    { Region = "North America", Variant = ArtworkVariant.Scan }
            ], [new ProviderOutcome("launchbox", ProviderOutcomeKind.Found, 1)]) : new ArtworkSearchResult(
            [
                new("commons", "Fixture A", new Uri("https://upload.wikimedia.org/wikipedia/commons/a/aa/A.png"),
                    new Uri("https://upload.wikimedia.org/wikipedia/commons/a/aa/A.png"), 48, 48, CommonsArtwork.License,
                    new Uri("https://commons.wikimedia.org/wiki/File:A.png")),
                new("commons", "Fixture B", new Uri("https://upload.wikimedia.org/wikipedia/commons/b/bb/B.png"),
                    new Uri("https://upload.wikimedia.org/wikipedia/commons/b/bb/B.png"), 48, 48, CommonsArtwork.License, null)
            ], [new ProviderOutcome("commons", ProviderOutcomeKind.Found, 2), new ProviderOutcome("steamgriddb", ProviderOutcomeKind.NeedsCredential, 0)]);
            _artworkFetchOverride = (candidate, thumbnail) => (File.ReadAllBytes(blue), ".png");
            ArtworkCandidate Piece(string name) => new("launchbox", name, new Uri($"https://images.launchbox-app.com/{name}.png"),
                new Uri($"https://images.launchbox-app.com/{name}.png"), 48, 48, "", null) { Region = "North America", Variant = ArtworkVariant.Scan };
            _artworkSetsOverride = query => [new ArtworkSet("launchbox", "North America", "Sony Playstation",
                [(ResourceKind.FrontCover, 0, Piece("front")), (ResourceKind.BackCover, 0, Piece("back")), (ResourceKind.Spine, 0, Piece("spine"))])];
            try
            {
                // Opened from the game options of each interface.
                async Task<PopupPanel> Open(LauncherInterface type, GameEntry? other = null)
                {
                    var target = other ?? game;
                    if (type == LauncherInterface.Grid)
                        ShowGrid(profile, -1, target.Id);
                    else if (type == LauncherInterface.Shelf)
                        ShowShelf(profile, ShelfStore.PlatformKey("PlayStation"), game.Id);
                    else
                        ShowXmb(profile, "PlayStation", game.Id);
                    await Until(() => _interface is { } shown && shown.Type == type, $"the {type} is ready for its options ({_interface?.Type}, {_windowLayer.Count})");
                    // The game options of this interface, for the test game whatever the interface selected.
                    ShowGameOptions(_interface!, target, null);
                    var options = Dialog("GameOptions");
                    var resources = InWindow<Button>(options, "GameOptionsResources");
                    resources.GrabFocus();
                    // The Grid goes through the controller; the Shelf and the XMB click the row (P-R7-04).
                    if (type == LauncherInterface.Grid)
                        await Tap((JoyButton)_controls.Confirm);
                    else
                        resources.EmitSignal(BaseButton.SignalName.Pressed);
                    await Until(() => AllPopups().Any(panel => panel.Name == "ResourceManager" && panel.Visible), $"the resource manager opens from the {type}");
                    return Dialog("ResourceManager");
                }
                // Every tab, of every group (only the open group's are shown).
                Button[] Tabs(PopupPanel window) => [.. FindChildrenIn<Button>(window).Where(button => button.Name.ToString().StartsWith("ResourceTab", StringComparison.Ordinal)
                    && !button.IsQueuedForDeletion())];
                string[] Shown(PopupPanel window) => [.. Tabs(window).Where(button => button.Visible).Select(button => button.Text)];
                Button Pressed(PopupPanel window) => Tabs(window).Single(button => button.ButtonPressed);
                async Task Close(PopupPanel window)
                {
                    await Tap((JoyButton)_controls.Back);
                    await Until(() => !IsInstanceValid(window) || !window.Visible, "Back closes the resource manager");
                }

                foreach (var type in new[] { LauncherInterface.Shelf, LauncherInterface.Xmb })
                    await Close(await Open(type));

                var manager = await Open(LauncherInterface.Grid);
                await Until(() => manager.Size == GetWindow().Size && manager.Position == Vector2I.Zero,
                    $"the resource manager covers the whole window ({manager.Size}, {GetWindow().Size})");
                Require(InWindow<Label>(manager, "ResourceTitle").Text == $"{game.Title} · PlayStation", "the manager shows the game's title and its platform");
                string[] names = [.. Tabs(manager).Select(button => button.Text)];
                Require(names.Contains(T("Disco 1", "Disc 1")) && names.Contains(T("Disco 2", "Disc 2")) && !names.Contains(T("Interior", "Inside")) && !names.Contains(T("Carátula completa", "Full cover"))
                    && names.Contains(T("Formato y estante", "Format and shelf")) && names[0] == T("Conjuntos", "Sets") && !names.Contains(T("Etiqueta del cartucho", "Cartridge label")),
                    $"the tabs follow the multi-disc jewel case ({string.Join(", ", names)})");
                Require(Pressed(manager).Text == T("Portada", "Front cover"), "the manager opens on the front cover");
                // The screen covers the hint bar, so it shows the hints at its own foot: tab, group, filters, select, close.
                await Until(() => InWindow<HBoxContainer>(manager, "ResourceHints").GetChildren().OfType<HBoxContainer>().Count() >= 4,
                    "the manager shows its hints at its foot");
                // Every part in sight, in its group (look «Taller», 2026-12-24).
                Require(Shown(manager).Take(4).SequenceEqual([T("Conjuntos", "Sets"), T("Portada", "Front cover"), T("Contraportada", "Back cover"), T("Lomo", "Spine")])
                    && FindChildrenIn<Label>(manager).Count(label => label.Name.ToString().StartsWith("ResourceGroup", StringComparison.Ordinal)) == 4,
                    $"the box's parts come first, under the four groups ({string.Join(", ", Shown(manager))})");
                // Each tab says whether it has its image: the disc 1 label does, the back cover does not.
                int State(string text) => Tabs(manager).Single(button => button.Text == text).GetNode<Control>("ResourceTabState").GetMeta("state").AsInt32();
                Require(State(T("Disco 1", "Disc 1")) != State(T("Contraportada", "Back cover")), "each tab says whether it has its image");
                await Tap(JoyButton.RightShoulder);
                Require(Pressed(manager).Text == T("Contraportada", "Back cover"), "RB moves to the next tab");
                await PressKey(Key.Pagedown);
                Require(Pressed(manager).Text == T("Lomo", "Spine"), "Page Down moves to the next tab");
                await Tap(JoyButton.LeftShoulder);
                await Tap(JoyButton.LeftShoulder);
                Require(Pressed(manager).Text == T("Portada", "Front cover"), "LB goes back");
                // User's instruction (2026-12-18): Q / E change tab too, but not while typing in the search box.
                await PressKey(Key.E);
                Require(Pressed(manager).Text == T("Contraportada", "Back cover"), "E moves to the next tab");
                await PressKey(Key.Q);
                Require(Pressed(manager).Text == T("Portada", "Front cover"), "Q goes back");
                // LT / RT (A / D) change group, to its first tab.
                await Pull(JoyAxis.TriggerRight);
                Require(Pressed(manager).Text == T("Disco 1", "Disc 1"),
                    $"RT moves to the media group ({Pressed(manager).Text}: {string.Join(", ", Shown(manager))})");
                await Pull(JoyAxis.TriggerLeft);
                Require(Pressed(manager).Text == T("Conjuntos", "Sets"), "LT goes back to the box group");
                await PressKey(Key.D);
                Require(Pressed(manager).Text == T("Disco 1", "Disc 1"), "D moves to the next group");
                await PressKey(Key.A);
                Require(Pressed(manager).Text == T("Conjuntos", "Sets"), "A goes back to the previous group");
                // The interface filter: the one in use says so. All four keep the box's parts and
                // its disc, whether or not they draw the 3D case, and drop what they never show.
                var shownIn = InWindow<OptionButton>(manager, "ResourceInterfaceFilter");
                Require(shownIn.ItemCount == Interfaces.Length + 1 && shownIn.GetItemText(1) == T("Cuadrícula (en uso)", "Grid (in use)") && shownIn.GetItemText(2) == T("Librero", "Shelf"),
                    $"the interface filter marks the one in use ({shownIn.GetItemText(1)})");
                async Task<string[]> TabsFor(int choice)
                {
                    shownIn.Select(choice);
                    shownIn.EmitSignal(OptionButton.SignalName.ItemSelected, (long)choice);
                    await Frame();
                    return [.. Tabs(manager).Select(button => button.Text)];
                }
                foreach (var (type, own) in ((LauncherInterface, string[])[])
                [
                    (LauncherInterface.Grid, [T("Icono", "Icon"), T("Logotipo", "Logo"), T("Fondo", "Background")]),
                    (LauncherInterface.Shelf, ["Manual"]),
                    (LauncherInterface.Xmb, [T("Logotipo", "Logo"), T("Tarjeta", "Card"), T("Fondo", "Background"), T("Música", "Music")]),
                    (LauncherInterface.Panel, [T("Icono", "Icon")]),
                    (LauncherInterface.Spiral, [T("Icono", "Icon")]),
                    .. LauncherInterfaces.Consoles.Select(type => (type, new[] { T("Icono", "Icon"), T("Fondo", "Background") })),
                    (LauncherInterface.Wii, [T("Icono", "Icon"), T("Logotipo", "Logo"), T("Fondo", "Background"), T("Música", "Music")])
                ])
                {
                    string[] offered = await TabsFor(1 + Array.IndexOf(Interfaces, type));
                    string[] box = [T("Conjuntos", "Sets"), T("Portada", "Front cover"), T("Contraportada", "Back cover"), T("Lomo", "Spine"), T("Disco 1", "Disc 1")];
                    string[] screens = [T("Icono", "Icon"), T("Logotipo", "Logo"), T("Tarjeta", "Card"), T("Fondo", "Background"), T("Música", "Music"), "Manual"];
                    Require(box.All(offered.Contains) && screens.All(name => offered.Contains(name) == own.Contains(name)),
                        $"{type} offers the box, its disc and only what it shows ({string.Join(", ", offered)})");
                }
                shownIn.Select(0);
                shownIn.EmitSignal(OptionButton.SignalName.ItemSelected, 0L);
                await Frame();
                Tabs(manager).Single(button => button.Text == T("Portada", "Front cover")).EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                Tabs(manager).Single(button => button.Text == T("Portada", "Front cover")).GrabFocus();
                var typed = InWindow<LineEdit>(manager, "ResourceQuery");
                string typedBefore = typed.Text;
                typed.GrabFocus();
                await PressKey(Key.E);
                Require(Pressed(manager).Text == T("Portada", "Front cover"), "E does not change tab while typing in the search box");
                typed.Text = typedBefore;
                Pressed(manager).GrabFocus();
                var cover = InWindow<AspectRatioContainer>(manager, "ResourceCurrent");
                var front = ResourceCatalog.Tabs(_database.PhysicalFormats.Assign(game)).Single(tab => tab.Kind == ResourceKind.FrontCover);
                Require(Math.Abs(cover.Ratio - front.Aspect) < 0.01f && cover.Ratio > 1, $"the current cover keeps the shape of the jewel case ({cover.Ratio})");

                // Disc 2: no label of its own yet, then one from the results grid.
                await Pull(JoyAxis.TriggerRight);
                var discTwo = Tabs(manager).Single(button => button.Text == T("Disco 2", "Disc 2"));
                discTwo.GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                Require(InWindow<Label>(manager, "ResourceCurrentInfo").Text.Contains(T("disco 1", "disc 1")), "disc 2 says it uses disc 1's label");
                InWindow<Button>(manager, "ResourceSearch").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => FindChildrenIn<Button>(manager).Count(button => button.Name.ToString().StartsWith("ResourceResult", StringComparison.Ordinal)) == 2,
                    "the search fills the grid of results");
                // Each provider is a chip with its count or its problem (instrucción del usuario, 2026-12-18).
                await Until(() => FindChildrenIn<Button>(manager).Any(button => button.Name == "ResourceProviderChipsteamgriddb"), "the providers' chips are painted");
                var keyChip = InWindow<Button>(manager, "ResourceProviderChipsteamgriddb");
                var commonsChip = InWindow<Button>(manager, "ResourceProviderChipcommons");
                Require(keyChip.Text.Contains(T("necesita clave", "needs a key")) && commonsChip.Text.EndsWith("· 2"),
                    $"the chips say which provider found what and which needs a key ({keyChip.Text}; {commonsChip.Text})");
                await Until(() => FindChildrenIn<TextureRect>(manager).Any(picture => picture.GetParent()?.Name == "ResourceResultArt0" && picture.Texture is not null),
                    "the result thumbnails load");
                Require(InWindow<Button>(manager, "ResourceResult0").HasFocus(), "the first result takes the focus");
                await Until(() => InWindow<Control>(manager, "ResourceFocusCompare").Visible
                    && FindChildrenIn<TextureRect>(manager).Any(picture => picture.GetParent()?.Name == "ResourceFocusPreview" && picture.Texture is not null),
                    "the selected version is shown beside the one in use");
                Require(InWindow<Label>(manager, "ResourceFocusInfo").Text.Contains("48 × 48"), $"with its size ({InWindow<Label>(manager, "ResourceFocusInfo").Text})");
                Require(FindChildrenIn<Label>(manager).Any(label => label.Name == "ResourceSize" && label.Text == "48 × 48")
                    && !FindChildrenIn<Label>(manager).Any(label => label.Text == T("Baja resolución", "Low-res")), "the cards show the real size instead of «Low-res»");
                // The filters live in their panel; F opens it and the chip of a provider narrows the versions to its own.
                Require(!InWindow<Control>(manager, "ResourceFilterPanel").Visible, "the filters start folded");
                await PressKey(Key.F);
                Require(InWindow<Control>(manager, "ResourceFilterPanel").Visible, "F opens the filters");
                await PressKey(Key.F);
                commonsChip = InWindow<Button>(manager, "ResourceProviderChipcommons");
                commonsChip.EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                Require(InWindow<Button>(manager, "ResourceFiltersToggle").Text == T("Filtros (1)", "Filters (1)"), "the provider chip counts as a filter");
                InWindow<Button>(manager, "ResourceProviderChipcommons").EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                Require(InWindow<Button>(manager, "ResourceFiltersToggle").Text == T("Filtros", "Filters"), "pressing the chip again shows them all");
                InWindow<Button>(manager, "ResourceResult0").GrabFocus();
                Require(FindChildrenIn<Control>(manager).Any(control => control.Name == "ResourceBadgeBest"), "the first result is marked as the best match");
                // Back leaves the preview first; the manager stays open.
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => InWindow<Control>(manager, "ResourcePreview").Visible, "choosing a result opens its preview");
                await Tap((JoyButton)_controls.Back);
                await Frame();
                Require(manager.Visible && !InWindow<Control>(manager, "ResourcePreview").Visible && InWindow<Button>(manager, "ResourceResult0").HasFocus(),
                    "Back closes the preview and returns to the result");
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => InWindow<Control>(manager, "ResourcePreview").Visible && !InWindow<Button>(manager, "ResourceUse").Disabled,
                    "choosing a result opens its enlarged preview");
                // The actions of the preview stay on screen in a short window too.
                var previewWindow = GetWindow();
                var (previewMode, previewSize) = (previewWindow.Mode, previewWindow.Size);
                previewWindow.Mode = Window.ModeEnum.Windowed;
                await Frame();
                previewWindow.Size = new Vector2I(1280, 720);
                await Until(() => previewWindow.Size == new Vector2I(1280, 720) && manager.Size == previewWindow.Size, "the manager follows the short window");
                await Frame();
                await Frame();
                var shortView = manager.GetVisibleRect();
                Require(FindChildrenIn<Button>(manager).Where(button => button.Name.ToString() is "ResourceUse" or "ResourcePreviewBack" or "ResourceSourcePage")
                    .All(button => shortView.Encloses(button.GetGlobalRect())),
                    $"the preview actions stay visible in a short window ({InWindow<Button>(manager, "ResourceUse").GetGlobalRect()} in {shortView}; "
                    + string.Join(", ", FindChildrenIn<Control>(manager).Where(control => control.IsVisibleInTree() && (control.GetCombinedMinimumSize().Y > 200 || control.GetCombinedMinimumSize().X > 600))
                        .Select(control => $"{control.Name}:{control.GetCombinedMinimumSize()}")) + ")");
                previewWindow.Size = previewSize;
                previewWindow.Mode = previewMode;
                await Frame();
                await Frame();
                Require(FindChildrenIn<TextureRect>(manager).Single(picture => picture.GetParent()?.Name == "ResourceCompareNew").Texture is not null
                    && FindChildrenIn<TextureRect>(manager).Single(picture => picture.GetParent()?.Name == "ResourceCompareCurrent").Texture is not null,
                    "the preview compares the current image with the new one");
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => _database.Resources.List(game.Id).Any(item => item.Kind == ResourceKind.Disc && item.Slot == 1), "disc 2 gets its own label");
                Require(_database.Resources.Origin(game.Id, ResourceKind.Disc, 1) is { Provider: "commons" }, "the chosen image remembers its provider");
                await Until(() => FindChildrenIn<Control>(manager).Any(control => control.Name == "ResourceBadgeInUse" && control.IsVisibleInTree()),
                    "the result in use is marked as your pick");
                Require(!AllPopups().Any(panel => panel.Name == "ResourceReplaceConfirm" && panel.Visible), "filling an empty place asks nothing");

                // The front cover from a local file, then replaced after a confirmation.
                Tabs(manager).Single(button => button.Text == T("Portada", "Front cover")).EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                // One button, «From a file…»: the file browser, then the comparison (here the browser is replaced).
                async Task UseLocal(string file)
                {
                    _resourceFileOverride = () => file;
                    InWindow<Button>(manager, "ResourceFromFile").GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    Require(InWindow<Control>(manager, "ResourcePreview").Visible && InWindow<Button>(manager, "ResourceUse").HasFocus(), "a local file is previewed before use");
                    await Tap((JoyButton)_controls.Confirm);
                }
                await UseLocal(green);
                var firstCover = _database.Resources.FindPresentationSource(game.Id, ResourceKind.FrontCover);
                Require(firstCover is not null, "a local file becomes the front cover");
                await UseLocal(blue);
                var confirm = Dialog("ResourceReplaceConfirm");
                Require(InWindow<Button>(confirm, "Cancel").HasFocus(), "replacing asks first, with Cancel selected");
                InWindow<Button>(confirm, "Apply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => _database.Resources.FindPresentationSource(game.Id, ResourceKind.FrontCover)?.Hash != firstCover!.Hash, "the confirmed image replaces the cover");
                Require(_database.Resources.FindPresentationSource(game.Id, ResourceKind.Manual) is null, "cover and manual stay separate");

                // No lock any more, and the box or booklet switch is only for PC games.
                Require(!FindChildrenIn<Control>(manager).Any(control => control.Name == "ResourceLock" || control.Name == "ResourcePcBox"),
                    "a console game has neither the former lock nor the PC box switch");

                // Sets: a whole edition of LaunchBox at once, after a confirmation.
                var sets = Tabs(manager).Single(button => button.Name == "ResourceTabSets");
                sets.GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => FindChildrenIn<Button>(manager).Any(button => button.Name == "ResourceSet0"), "the sets tab lists the editions");
                InWindow<Button>(manager, "ResourceSet0").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                Require(InWindow<Button>(manager, "ResourceSetUse").HasFocus(), "choosing an edition goes to its button");
                await Tap((JoyButton)_controls.Confirm);
                var setConfirm = Dialog("ResourceSetConfirm");
                InWindow<Button>(setConfirm, "Apply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => _database.Resources.Origin(game.Id, ResourceKind.Spine) is { Provider: "launchbox" }
                    && _database.Resources.Origin(game.Id, ResourceKind.BackCover) is { Provider: "launchbox" }, "the set fills back cover and spine");
                Require(_database.Resources.Origin(game.Id, ResourceKind.FrontCover)?.Label.Contains(T("Norteamérica", "North America")) == true,
                    "each piece remembers its region");

                // No full cover tab: a full cover kept from before goes away when a front, spine or back is applied, after a warning.
                Require(!Tabs(manager).Any(button => button.Text == T("Carátula completa", "Full cover")), "there is no full cover tab");
                _database.Resources.ImportAt(game.Id, ResourceKind.FullCover, 0, green);
                // The front cover tab offers the full covers too; using one cuts its front out and removes the full cover.
                Tabs(manager).Single(button => button.Text == T("Portada", "Front cover")).EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                InWindow<Button>(manager, "ResourceSearch").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => FindChildrenIn<Button>(manager).Count(button => button.Name.ToString().StartsWith("ResourceResult", StringComparison.Ordinal)) == 3,
                    "the front cover tab also lists the full covers");
                InWindow<Button>(manager, "ResourceResult2").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => InWindow<Control>(manager, "ResourcePreview").Visible && !InWindow<Button>(manager, "ResourceUse").Disabled, "the full cover is previewed as a front");
                InWindow<Button>(manager, "ResourceUse").EmitSignal(BaseButton.SignalName.Pressed);
                var frontConfirm = Dialog("ResourceReplaceConfirm");
                string frontText = string.Join(" ", FindChildrenIn<Label>(frontConfirm).Select(label => label.Text));
                Require(frontText.Contains(T("la carátula completa", "the full cover"), StringComparison.Ordinal), $"applying a front says it removes the full cover ({frontText})");
                InWindow<Button>(frontConfirm, "Apply").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => _database.Resources.List(game.Id).Any(item => item.Kind == ResourceKind.FrontCover), "the front cut out of the full cover is saved");
                using (var cut = LoadPresentationImage(game.Id, ResourceKind.FrontCover, 512))
                    Require(!_database.Resources.List(game.Id).Any(item => item.Kind == ResourceKind.FullCover) && cut is not null && cut.GetWidth() < cut.GetHeight(),
                        $"the front is cut out of the full cover and the full cover is removed ({cut?.GetWidth()}x{cut?.GetHeight()})");

                // The providers live in the universal menu (Settings › Artwork): LaunchBox, order, switches, optional keys
                // and the ones not integrated with their reason.
                Require(SettingsCategories(profile).Single(category => category.Name == "SettingsResources").Options().Any(option => option.Name == "ResourcesProviders"),
                    "the providers are in Settings › Artwork");
                Require(!FindChildrenIn<Button>(manager).Any(button => button.Name == "ResourceProvidersButton"), "the manager no longer opens the providers");
                // 2026-12-18: they are a full screen, checked from Settings (CheckProviderSettings).

                // Format and shelf: shown with PlayStation 2 games while it runs as the PlayStation game it is.
                Tabs(manager).Single(button => button.Name == "ResourceTabFormat").EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                var shelf = InWindow<PrismChoice>(manager, "ResourceShelf");
                shelf.Select(Enumerable.Range(0, shelf.ItemCount).Single(index => shelf.GetItemText(index) == "PlayStation 2"));
                InWindow<Button>(manager, "ResourceFormatApply").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                Require(_database.Shelves.Rows(profile.Id).Single(row => row.Name == "PlayStation 2").Games.Any(entry => entry.Id == game.Id)
                    && _library.ListAll(profile.Id).Single(entry => entry.Id == game.Id).Platform == "PlayStation"
                    && _database.PhysicalFormats.Assign(game).Format.Key == "dvd-case",
                    "the game moves to the PlayStation 2 shelf with its case and still runs as a PlayStation game");
                Require(Tabs(manager).Any(button => button.Text == T("Disco 2", "Disc 2")) && InWindow<PrismChoice>(manager, "ResourceShelf").Selected > 0,
                    "the tabs follow the new format and the shelf stays chosen");
                Require(!InWindow<LineEdit>(manager, "ResourceModelPath").IsVisibleInTree() && !InWindow<Button>(manager, "ResourceModelRemove").IsVisibleInTree(),
                    "the own GLB model is hidden in the format tab");
                await Close(manager);
                await Until(() => _windowLayer.Count == 0, "the interface takes the changes back");

                // A PC game switches between the PC big box and the digital booklet, whatever the default.
                string exe = Path.Combine(directory, "r7-pc.exe");
                File.WriteAllText(exe, "Synthetic file; never execute.");
                _library.Import(new GameImport(GameSource.Windows, exe, "Windows", Title: "R7 PC"));
                var pc = _library.ListAll(profile.Id).Single(entry => entry.Title == "R7 PC");
                Require(_database.PhysicalFormats.PcDefault == PcPresentation.Dvd && _database.PhysicalFormats.Assign(pc).Format.Key == "dvd-case",
                    "a PC game is a DVD case by default (2026-12-18)");
                var pcManager = await Open(LauncherInterface.Grid, pc);
                var pcBox = InWindow<OptionButton>(pcManager, "ResourcePcBox");
                Require(pcBox.ItemCount == 3 && pcBox.Selected == 0 && pcBox.GetItemText(0) == T("Caja de DVD", "DVD case"),
                    "the presentation chooser offers the three and starts on the DVD case");
                // Chosen with the controller: Confirm opens the list, down and Confirm take the next item.
                async Task Choose(int index)
                {
                    pcBox.GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    await Until(() => pcBox.GetPopup().Visible, "the presentation list opens");
                    pcBox.GetPopup().SetFocusedItem(index);
                    await Tap((JoyButton)_controls.Confirm);
                }
                await Choose(1);
                await Until(() => _database.PhysicalFormats.Assign(pc).Format.Key == "pc-bigbox" && Tabs(pcManager).Any(button => button.Name == "ResourceTabSets")
                    && Pressed(pcManager).Text == T("Portada", "Front cover"), "choosing the big box makes the game a PC big box and its tabs follow");
                await Choose(2);
                await Until(() => _database.PhysicalFormats.Assign(pc).Format.Key == PhysicalFormats.CodeCardKey && !Tabs(pcManager).Any(button => button.Name == "ResourceTabSets"),
                    "choosing the booklet makes it a digital booklet");
                _database.PhysicalFormats.PcDefault = PcPresentation.BigBox;
                Require(_database.PhysicalFormats.Assign(pc).Format.Key == PhysicalFormats.CodeCardKey, "the game's own choice wins over the big box default");
                await Choose(0);
                await Until(() => _database.PhysicalFormats.Assign(pc).Format.Key == "dvd-case", "choosing the DVD case makes it a DVD case again");
                _database.PhysicalFormats.PcDefault = PcPresentation.Dvd;
                await Close(pcManager);
                await Until(() => _windowLayer.Count == 0, "the PC game's manager closes");

                // Each disc shows its own label on the 3D model (inspection, Shelf and XMB share it).
                _database.Shelves.SetDisplayPlatform(game.Id, null);
                var holder = new Node3D();
                AddChild(holder);
                try
                {
                    BuildPhysicalModel(holder, "R7Model", profile, game, _database.PhysicalFormats.Assign(game), _database.Metadata.GetDetails(game.Id));
                    Color LabelColor(int disc)
                    {
                        var label = holder.FindChild($"Medium{disc}", true, false)?.FindChild("DiscLabel", true, false) as MeshInstance3D;
                        var texture = (label?.MaterialOverride as StandardMaterial3D)?.AlbedoTexture;
                        using var image = texture?.GetImage();
                        return image is null ? Colors.Transparent : image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 5);
                    }
                    Color one = LabelColor(1), two = LabelColor(2);
                    Require(one.R > 0.6f && one.B < 0.3f && two.B > 0.6f && two.R < 0.3f, $"each disc wears its own label ({one}, {two})");
                }
                finally { holder.QueueFree(); }
                GD.Print("Controller smoke: resource manager R7 OK.");
            }
            finally
            {
                _artworkSearchOverride = null;
                _artworkFetchOverride = null;
                _artworkSetsOverride = null;
                _resourceFileOverride = null;
                _database.Shelves.SetDisplayPlatform(game.Id, null);
                _library.Remove(game.Id);
                _database.PhysicalFormats.PcDefault = PcPresentation.Dvd;
                if (_library.ListAll(profile.Id).FirstOrDefault(entry => entry.Title == "R7 PC") is { } pcGame)
                    _library.Remove(pcGame.Id);
            }
        }

        // 2026-12-24: the panel in the manner of the first Xbox, walked with the controller.
        async Task CheckPanel()
        {
            var profile = _store.GetActiveProfile()!;
            // The panel's own look and its ways between spheres need normal contrast and movement.
            var settings = profile.Settings;
            _store.UpdateSettings(profile.Id, settings with { Interfaces = LauncherInterface.All, Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var game = _library.ListByPlatform("Windows").Single();
            async Task Press(JoyButton button, string page, string message)
            {
                await Tap(button);
                await Until(() => _panel?.PageName == page, $"{message} ({_panel?.PageName})");
                await Frame();
            }
            var (confirm, back) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back);
            ShowPanel(profile);
            await FinishTutorial(profile, LauncherInterface.Panel, keyboardFirst: false);
            ShowPanel(profile);
            await Frame();
            Require(_interfaceBrowser?.Name == "PanelBrowser" && _panel?.PageName == nameof(PanelMain) && PanelKit.PieceNames("main").Any(), "the panel starts at its main menu, with its drawings");
            if (Directory.Exists(PanelSounds.PersonalFolder))
                Require(PanelSounds.Known.All(name => PanelSounds.Load(name) is not null), "every original sound of the personal installation is there and Godot reads it"
                    + $" ({string.Join(", ", PanelSounds.Known.Where(name => PanelSounds.Load(name) is null))})");
            string[] ways = [nameof(PanelGames), nameof(PanelMusic), nameof(PanelVideos), nameof(PanelSettings)];
            for (int way = 0; way < ways.Length; way++)
            {
                await Press(confirm, ways[way], "each bar of the main menu opens its part");
                // The user's report: Y opened the side menu where it had no use.
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Frame();
                Require(!AllPopups().Any(popup => popup.Visible && popup.Name.ToString() is "UniversalMenu" or "GlobalSearch") && _panel!.PageName == ways[way]
                    || _panel!.Page.Game is not null, $"the options button opens neither the side menu nor a search in {ways[way]}");
                CloseAllWindows();
                await Until(() => _windowLayer.Count == 0, "no window stays open");
                await Until(() => !_panel!.Trip.On, "the way between the spheres ends");
                await Press(back, nameof(PanelMain), "Back returns to the main menu");
                await Tap(JoyButton.DpadDown);
                Require(_panel!.Sounds!.LastCue == PanelCue.BarDown || way == ways.Length - 1, "moving through the bars has its sound");
            }

            // The user's report (2026-12-24): its options in Settings open Personalizar, not an empty page of the menu.
            OpenSettingsDirectly(profile);
            await PressSettingsRow("SettingsInterfaces");
            await PressSettingsRow("SettingsInterfaceOptions");
            await Until(() => _panel?.PageName == nameof(PanelLook) && _menu is null && !_panel.Trip.On, "the options of the panel in Settings open Personalizar");
            await Press(back, nameof(PanelMain), "Back from Personalizar returns to the main menu");
            await Until(() => !_panel!.Trip.On, "the way back ends");

            await Tap(LauncherInput.Button(ShortcutAction.Search));
            await Until(() => AllPopups().Any(popup => popup.Name == "GlobalSearch" && popup.Visible), "the search button opens the common search over the panel");
            Require(Dialog("GlobalSearch").GetNodeOrNull("Bounds/PanelPlate") is not null, "the search over the panel is on its plate");
            await Tap(back);
            await Until(() => _windowLayer.Count == 0 && _panel?.PageName == nameof(PanelMain), "Back closes the search over the panel");

            ShowPanel(profile, PanelLibraryAt(game.Id));
            await Frame();
            Require(_panel?.PageName == nameof(PanelLibrary) && _panel.Page.Game?.Id == game.Id, "the library opens at the game asked for");
            await Press(confirm, nameof(PanelOptions), "a game opens its options");
            await Tap(confirm);
            Require(_panel!.Sounds!.LastCue == PanelCue.Launch, "PLAY is the first option and launches the game");
            await Until(() => FrontInterface()?.Type == LauncherInterface.Panel && !_gameRunning && !_awaitingReturn, "the panel comes back after the launch");

            var before = _database.Panel.GetPreferences(profile.Id);
            ShowPanel(profile, new([deck => new PanelMain(deck), deck => new PanelSettings(deck, 5)]));
            await Frame();
            await Press(confirm, nameof(PanelLook), "Customise opens from the settings");
            await Tap(JoyButton.DpadRight);
            Require(_panel!.Look.Tone == PanelTone.Amber, "the colour changes at once");
            await Press(back, nameof(PanelSettings), "Back leaves Customise");
            Require(_panel!.Look == before && _database.Panel.GetPreferences(profile.Id) == before, "Back discards the look");
            await Press(confirm, nameof(PanelLook), "Customise opens again");
            await Tap(JoyButton.DpadRight);
            for (int row = 0; row < 4; row++)
                await Tap(JoyButton.DpadDown);
            await Press(confirm, nameof(PanelSettings), "Save closes Customise");
            Require(_database.Panel.GetPreferences(profile.Id).Tone == PanelTone.Amber && _panel!.Look.Tone == PanelTone.Amber, "Save keeps the look");
            _database.Panel.SavePreferences(profile.Id, before);
            _store.UpdateSettings(profile.Id, settings);
            profile = _store.GetActiveProfile()!;
            // The checks that follow start at the XMB.
            ShowXmb(profile);
            await Frame();
        }

        // 2026-12-24: the menu of the Wii, walked with the controller.
        async Task CheckWii()
        {
            var profile = _store.GetActiveProfile()!;
            var settings = profile.Settings;
            _store.UpdateSettings(profile.Id, settings with { Interfaces = LauncherInterface.All, Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var game = _library.ListByPlatform("Windows").Single();
            string own = "g" + game.Id;
            var (confirm, back) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back);
            async Task On(string page, string message)
            {
                await Until(() => _wii?.PageName == page && _wii.Settled, $"{message} ({_wii?.PageName})");
                await Frame();
                await Frame();
            }
            async Task At(string page, Func<WiiDeck, WiiPage>? open, string? choose = null)
            {
                ShowWii(profile, open is null ? null : new([deck => new WiiMenu(deck), open]));
                await On(page, $"{page} opens");
                if (choose is not null)
                {
                    _wii!.Canvas.Choose(choose);
                    await Frame();
                }
            }
            ShowWii(profile);
            await FinishTutorial(profile, LauncherInterface.Wii, keyboardFirst: false);
            await At(nameof(WiiMenu), null);
            Require(_interfaceBrowser?.Name == "WiiBrowser" && _wii!.Page.Game is not null, "the menu of the Wii opens on a game");
            if (Directory.Exists(WiiSounds.PersonalFolder))
            {
                foreach (string tune in new[] { WiiSounds.Disc, WiiSounds.Photo, WiiSounds.News, WiiSounds.Mii })
                    Require(WiiSounds.Load(tune) is AudioStreamOggVorbis { Loop: false }, $"the tune of a channel is heard once ({tune})");
                Require(WiiSounds.Load(WiiSounds.Menu) is AudioStreamOggVorbis { Loop: true }, "the music of the menu goes on");
                Require(WiiSounds.Known.All(name => WiiSounds.Load(name) is not null), "every original sound of the console is there and Godot reads it"
                    + $" ({string.Join(", ", WiiSounds.Known.Where(name => WiiSounds.Load(name) is null))})");
            }

            ShowWii(profile, WiiMenuAt(game.Id));
            await On(nameof(WiiMenu), "the menu opens at the game asked for");
            Require(_wii!.Canvas.Selected == own, "the channel asked for is the one chosen");
            await Tap(confirm);
            await On(nameof(WiiInside), "a channel opens");
            Require(_wii!.Sounds!.LastCue == WiiCue.Open && _wii.Canvas.Selected == "start", "the channel opens with its sound, on Start");
            await Tap(back);
            await On(nameof(WiiMenu), "Back closes the channel");
            Require(_wii!.Sounds!.LastCue == WiiCue.Close && _wii.Canvas.Selected == own, "it closes with its sound, on the same channel");

            // Moving a channel, and keeping the order.
            _database.Wii.SaveOrder(profile.Id, ["music", own]);
            ShowWii(profile, WiiMenuAt(game.Id));
            await On(nameof(WiiMenu), "the menu keeps the order of the channels");
            _wii.Page.Hold();
            int before = _wii.Tiles.FindIndex(tile => tile.Name == own);
            await Tap(JoyButton.DpadRight);
            await Tap(confirm);
            int after = _wii.Tiles.FindIndex(tile => tile.Name == own);
            Require(after != before && _database.Wii.GetOrder(profile.Id).ToList().IndexOf(own) == after, $"a channel is carried and its place is kept ({before}, {after})");
            _database.Wii.SaveOrder(profile.Id, []);

            // The side menu is the HOME menu, with its two sounds.
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => UniversalMenuOpen, "the side menu opens over the Wii menu");
            Require(_menu!.Skin == EditSkin.Wii && _wii.Sounds.LastCue == WiiCue.MenuIn, "the side menu has the look and the sound of the HOME menu");
            await Tap(back);
            await Until(() => _windowLayer.Count == 0, "Back closes the side menu");
            Require(_wii.Sounds.LastCue == WiiCue.MenuOut, "it closes with its own sound");

            // The options of the game and how its channel looks: the icon and the presentation, each with its own.
            await At(nameof(WiiGame), deck => new WiiGame(deck, game), "channel");
            await Tap(confirm);
            await On(nameof(WiiAdjust), "the game opens the editor of its channel");
            Require(_wii!.Canvas.Selected == "show", "it starts at what the icon shows");
            await Tap(JoyButton.DpadLeft);
            await Tap(back);
            await On(nameof(WiiGame), "Back returns to the game");
            Require(_database.Wii.Channels().Count == 0, "Back discards the channel");
            await At(nameof(WiiAdjust), deck => new WiiAdjust(deck, game));
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadRight);
            // Down goes over everything, one thing at a time, and left and right change the bars without leaving them.
            foreach (string next in new[] { "size", "foot", "size", "show", "tab0" })
            {
                bool down = next is "size" && _wii!.Canvas.Selected == "show" || next == "foot";
                await Tap(down ? JoyButton.DpadDown : JoyButton.DpadUp);
                if (_wii!.Canvas.Selected is "zoom" or "frame")
                    await Tap(down ? JoyButton.DpadDown : JoyButton.DpadUp);
                Require(next == "foot" ? _wii!.Canvas.Selected is "back" or "centre" : _wii!.Canvas.Selected == next, $"the editor of the channel goes to {next} ({_wii!.Canvas.Selected})");
            }
            await Tap(JoyButton.RightShoulder);
            await Tap(JoyButton.RightShoulder);
            var walked = new HashSet<string>();
            _wii!.Canvas.Choose("size");
            await Frame();
            foreach (var button in new[] { JoyButton.DpadRight, JoyButton.DpadDown, JoyButton.DpadRight, JoyButton.DpadDown, JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.DpadUp, JoyButton.DpadLeft })
            {
                await Tap(button);
                walked.Add(_wii.Canvas.Selected);
            }
            Require(walked.SetEquals(["size", "delay", "rest1", "rest2", "rest3", "logoOn", "entrance8", "logo"]) || walked.SetEquals(["size", "delay", "rest1", "rest2", "rest3", "logoOn", "entrance8"]), $"the tab of the logo is walked by its rows ({string.Join(", ", walked)})");
            foreach (string choose in new[] { "tab2", "logoOff", "logoOn", "entrance4", "use" })
            {
                _wii!.Canvas.Choose(choose);
                await Frame();
                await Tap(confirm);
            }
            await Until(() => _database.Wii.Channels().Count == 2, "«Guardar» keeps the two faces of the channel");
            var (kept, inside) = (_wii!.Channel(game.Id, WiiPart.Icon), _wii.Channel(game.Id, WiiPart.Banner));
            Require(kept?.Show == WiiShow.CoverOver, $"the icon shows what was chosen ({kept})");
            Require(inside is { Entrance: WiiEntrance.Slide, Show: { } shown } && WiiArt.HasLogo(shown), $"the presentation has its logo and the entrance chosen ({inside})");
            foreach (var show in Enum.GetValues<WiiShow>())
            {
                _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default with { IconShows = show, BannerShows = show });
                _database.Wii.SaveChannel(game.Id, WiiPart.Icon, null);
                _database.Wii.SaveChannel(game.Id, WiiPart.Banner, null);
                ShowWii(profile, WiiMenuAt(game.Id));
                await On(nameof(WiiMenu), $"the menu opens showing {show}");
                await Tap(confirm);
                await On(nameof(WiiInside), $"the channel opens showing {show}");
                for (int frame = 0; frame < 5; frame++)
                    await Frame();
            }
            _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default);

            // Its settings change only the interface, and Back discards them.
            await At(nameof(WiiSettings), deck => new WiiSettings(deck));
            await Tap(JoyButton.DpadRight);
            await Tap(back);
            await On(nameof(WiiMenu), "Back leaves the settings");
            Require(_wii!.Look == WiiPreferences.Default, "Back discards the look");
            await At(nameof(WiiSettings), deck => new WiiSettings(deck));
            await Tap(JoyButton.DpadRight);
            _wii!.Canvas.Choose("save");
            await Frame();
            await Tap(confirm);
            await On(nameof(WiiMenu), "Save closes the settings");
            Require(_wii!.Look.Colour == WiiColour.Green && _database.Wii.GetPreferences(profile.Id).Colour == WiiColour.Green, "Save keeps the look");
            _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default);

            // A collection that only filters by platform repeats the square of the platform, so it is not shown.
            long repeated = _database.UserCollections.Create(profile.Id, "Repetida Wii", new GameFilter { Platforms = ["Windows"] });
            long wanted = _database.UserCollections.Create(profile.Id, "Propia Wii", new GameFilter { Platforms = ["Windows"], Sources = [game.Source] });
            await At(nameof(WiiCollections), deck => new WiiCollections(deck));
            var squares = ((WiiCollections)_wii!.Page).Names;
            Require(squares.Contains("Propia Wii") && !squares.Contains("Repetida Wii") && squares.Contains("Windows"), $"the collections of one platform are not repeated ({string.Join(", ", squares)})");
            _database.UserCollections.Delete(profile.Id, repeated);
            _database.UserCollections.Delete(profile.Id, wanted);

            foreach (var (page, open) in new (string, Func<WiiDeck, WiiPage>)[]
            {
                (nameof(WiiCollections), deck => new WiiCollections(deck)), (nameof(WiiBoard), deck => new WiiBoard(deck)), (nameof(WiiOptions), deck => new WiiOptions(deck)),
                (nameof(WiiMusic), deck => new WiiMusic(deck)), (nameof(WiiFilms), deck => new WiiFilms(deck))
            })
            {
                await At(page, open);
                await Tap(back);
                await On(nameof(WiiMenu), $"Back leaves {page}");
            }

            ShowWii(profile, WiiMenuAt(game.Id));
            await On(nameof(WiiMenu), "the menu is back");
            await Tap(confirm);
            await On(nameof(WiiInside), "the channel opens again");
            await Tap(confirm);
            Require(_wii!.Sounds!.LastCue == WiiCue.Start, "Start launches the game with its sound");
            await Until(() => FrontInterface()?.Type == LauncherInterface.Wii && !_gameRunning && !_awaitingReturn, "the menu comes back after the launch");
            _store.UpdateSettings(profile.Id, settings);
            profile = _store.GetActiveProfile()!;
            // The checks that follow start at the XMB.
            ShowXmb(profile);
            await Frame();
        }

        // 2026-12-25: «Espiral», walked with the controller.
        async Task CheckSpiral()
        {
            var profile = _store.GetActiveProfile()!;
            var settings = profile.Settings;
            _store.UpdateSettings(profile.Id, settings with { Interfaces = LauncherInterface.All, Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var before = _database.Spiral.GetPreferences(profile.Id);
            var game = _library.ListByPlatform("Windows").Single();
            var (confirm, back, card) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back, _gridJumpButton == GridJumpButton.R3 ? JoyButton.RightStick : JoyButton.LeftStick);
            async Task On(string page, string message)
            {
                await Until(() => _spiral?.PageName == page && _spiral.Settled && _spiral.Canvas.Keys.Any(), $"{message} ({_spiral?.PageName})");
                await Frame();
                await Frame();
            }
            async Task At(string page, Func<SpiralDeck, SpiralPage>? open, string? choose = null)
            {
                ShowSpiral(profile, new([deck => new SpiralMain(deck), .. open is null ? Array.Empty<Func<SpiralDeck, SpiralPage>>() : [open]]));
                await On(page, $"{page} opens");
                if (choose is not null)
                {
                    _spiral!.Canvas.Choose(choose);
                    await Frame();
                }
            }
            ShowSpiral(profile);
            await FinishTutorial(profile, LauncherInterface.Spiral, keyboardFirst: false);
            if (Directory.Exists(SpiralSounds.PersonalFolder))
                Require(SpiralSounds.Known.All(name => SpiralSounds.Load(name) is not null), "every original sound of the console is there and Godot reads it"
                    + $" ({string.Join(", ", SpiralSounds.Known.Where(name => SpiralSounds.Load(name) is null))})");

            // The menu: its five options, and the clock in the middle.
            await At(nameof(SpiralMain), null, "play");
            Require(_interfaceBrowser?.Name == "SpiralBrowser" && SpiralIcon("play") is not null && SpiralIcon("films") is not null, "Espiral opens at its menu, with its drawings");
            foreach (var (way, to) in new[] { (JoyButton.DpadRight, "settings"), (JoyButton.DpadRight, "music"), (JoyButton.DpadDown, "films"), (JoyButton.DpadLeft, "settings"), (JoyButton.DpadLeft, "file"), (JoyButton.DpadUp, "play"), (JoyButton.DpadUp, "card") })
            {
                await Tap(way);
                Require(_spiral!.Canvas.Selected == to, $"{way} goes to {to} ({_spiral.Canvas.Selected})");
            }
            // From one place, first what is straight ahead; to a side, never something of another height.
            Rect2 middle = new(100, 100, 80, 40);
            Require(WiiCanvas.Cost(middle, new(300, 100, 80, 40), 1, 0) < WiiCanvas.Cost(middle, new(300, 130, 80, 40), 1, 0)
                && WiiCanvas.Cost(middle, new(200, 300, 80, 40), 1, 0) is null && WiiCanvas.Cost(middle, new(300, 300, 80, 40), 0, 1) is not null
                && WiiCanvas.Cost(middle, new(300, 100, 80, 40), 0, 1) is null, "the arrows go to what is that way");
            foreach (var (key, page) in new[] { ("play", nameof(SpiralGames)), ("music", nameof(SpiralMusic)), ("file", nameof(SpiralFile)), ("films", nameof(SpiralFilms)), ("settings", nameof(SpiralSettings)) })
            {
                await At(nameof(SpiralMain), null, key);
                await Tap(confirm);
                await On(page, $"{key} opens its window");
                await Tap(back);
                await On(nameof(SpiralMain), "Back returns to the menu");
                Require(_spiral!.Canvas.Selected == key && _spiral.Sounds!.LastCue == WiiCue.Back, "Back sounds and returns to the same option");
            }

            // What is chosen in Archivo is the same in every window, and the card opens large from them.
            await At(nameof(SpiralFile), deck => new SpiralFile(deck), "mode3");
            await Tap(confirm);
            Require(_spiral!.Card.Mode == SpiralCardMode.Minigame && _database.Spiral.GetPreferences(profile.Id).Mode == SpiralCardMode.Minigame, "Archivo chooses what the card does and keeps it");
            foreach (var (page, open) in new (string, Func<SpiralDeck, SpiralPage>?)[] { (nameof(SpiralMain), null), (nameof(SpiralGames), deck => new SpiralGames(deck)), (nameof(SpiralMusic), deck => new SpiralMusic(deck)), (nameof(SpiralSettings), deck => new SpiralSettings(deck)) })
            {
                await At(page, open);
                Require(_spiral!.Card.Mode == SpiralCardMode.Minigame && _spiral.CardOpens && _spiral.Canvas.Keys.Contains("card"), $"the card of the corner keeps its mode in {page}");
                await Tap(card);
                await On(nameof(SpiralBig), $"the stick button sees the card large over {page}");
                await Tap(back);
                await On(page, "Back closes the large card");
            }
            await At(nameof(SpiralFilms), deck => new SpiralFilms(deck));
            Require(_spiral!.CardHere && !_spiral.CardOpens, "the trailers show the card but do not open it");
            await Tap(card);
            Require(_spiral.PageName == nameof(SpiralFilms), "the card does not open over the trailers");
            await At(nameof(SpiralMain), null, "card");
            await Tap(confirm);
            await On(nameof(SpiralBig), "the card of the corner is pressed");
            await Tap(confirm);
            Require(!_spiral!.Card.Over, "A starts the minigame");
            await Until(() => _spiral.Card.Over, "the pet trips when nobody jumps");

            // The library: the stick chooses, the filter changes and a game is launched.
            ShowSpiral(profile, SpiralGamesAt(game.Id));
            await On(nameof(SpiralGames), "the library opens");
            Require(_spiral!.Page.Game?.Id == game.Id && _spiral.Canvas.Selected.StartsWith('t'), "it opens at the game asked for");
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            await On(nameof(SpiralSheet), "the options button opens those of the game");
            bool liked = _library.GetPersonalDetails(profile.Id, game.Id).Favorite;
            _spiral.Canvas.Choose("favourite");
            await Tap(confirm);
            Require(_library.GetPersonalDetails(profile.Id, game.Id).Favorite != liked, "a game is marked as favourite");
            await Tap(confirm);
            await Tap(back);
            await On(nameof(SpiralGames), "Back returns to the library");
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => UniversalMenuOpen, "the side menu opens over Espiral");
            Require(_menu!.Skin == EditSkin.Spiral, "the side menu has the look of Espiral");
            await Tap(back);
            await Until(() => _windowLayer.Count == 0, "Back closes the side menu");
            _spiral!.Canvas.Choose("file");
            await Frame();
            await Tap(confirm);
            await On(nameof(SpiralFile), "Archivo opens from the library");
            Require(_spiral!.CardGame?.Id == game.Id && _spiral.Card.Mode == SpiralCardMode.Game, "with the game that was chosen");

            // Settings: seen at once, thrown away with Back and kept with Save.
            var kept = _database.Spiral.GetPreferences(profile.Id);
            await At(nameof(SpiralSettings), deck => new SpiralSettings(deck), "row0");
            await Tap(JoyButton.DpadRight);
            Require(_spiral!.Look.Colour == SpiralColour.Pink && _database.Spiral.GetPreferences(profile.Id) == kept, "a colour is seen before keeping it");
            await Tap(back);
            await On(nameof(SpiralMain), "Back leaves the settings");
            Require(_spiral.Look == kept, "Back throws the changes away");
            await At(nameof(SpiralSettings), deck => new SpiralSettings(deck), "row0");
            await Tap(JoyButton.DpadRight);
            _spiral!.Canvas.Choose("save");
            await Tap(confirm);
            await On(nameof(SpiralMain), "Save closes the settings");
            Require(_database.Spiral.GetPreferences(profile.Id).Colour == SpiralColour.Pink, "Save keeps the colour");
            OpenSettingsDirectly(profile);
            await PressSettingsRow("SettingsInterfaces");
            await PressSettingsRow("SettingsInterfaceOptions");
            await Until(() => _spiral?.PageName == nameof(SpiralSettings) && _menu is null, "the options of Espiral in Settings open its settings");

            ShowSpiral(profile, SpiralGamesAt(game.Id));
            await On(nameof(SpiralGames), "the library opens again");
            await Tap(confirm);
            Require(_spiral!.Sounds!.LastCue == WiiCue.Start, "confirming on a game launches it");
            await Until(() => FrontInterface()?.Type == LauncherInterface.Spiral && !_gameRunning && !_awaitingReturn, "Espiral comes back after the launch");
            _database.Spiral.SavePreferences(profile.Id, before);
            _store.UpdateSettings(profile.Id, settings);
            profile = _store.GetActiveProfile()!;
            // The checks that follow start at the XMB.
            ShowXmb(profile);
            await Frame();
        }

        // 2026-12-25: the interfaces after a console, each walked with the controller.
        async Task OnConsole(string page, string message)
        {
            await Until(() => _consoleDeck?.PageName == page && _consoleDeck.Settled && _consoleDeck.Canvas.Keys.Any(), $"{message} ({_consoleDeck?.PageName})");
            await Frame();
            await Frame();
        }
        async Task PickConsole(string key)
        {
            await Until(() => _consoleDeck!.Canvas.Keys.Contains(key), $"{key} is on {_consoleDeck?.PageName}");
            _consoleDeck!.Canvas.Choose(key);
            await Frame();
        }

        async Task CheckConsole(LauncherInterface type)
        {
            var profile = _store.GetActiveProfile()!;
            var settings = profile.Settings;
            _store.UpdateSettings(profile.Id, settings with { Interfaces = LauncherInterface.All, Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var before = _database.Consoles.GetPreferences(profile.Id, type);
            var game = _library.ListByPlatform("Windows").Single();
            var (confirm, back, stick) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back, _gridJumpButton == GridJumpButton.R3 ? JoyButton.RightStick : JoyButton.LeftStick);
            ShowConsole(profile, type);
            await FinishTutorial(profile, type, keyboardFirst: false);
            string folder = ConsoleSounds.PersonalFolder(type);
            if (Directory.Exists(folder))
                Require(Directory.GetFiles(folder).All(file => ConsoleSounds.Load(type, Path.GetFileNameWithoutExtension(file)) is not null), $"Godot reads every original sound of {type}");

            ShowConsole(profile, type);
            string main = _consoleDeck!.PageName;
            await OnConsole(main, $"{type} opens at its menu");
            Require(FrontInterface()?.Type == type && _style.Scope == LauncherStyles.ScopeOf(type), $"{type} is the interface in front, with its style");
            (string Key, string Page)[] doors = type switch
            {
                LauncherInterface.Spectrum => [("games", nameof(SpectrumGames)), ("music", nameof(ConsoleMusic)), ("films", nameof(SpectrumFilms)), ("viewer", nameof(SpectrumViewer)), ("settings", nameof(ConsoleSettings))],
                LauncherInterface.Towers => [("games", nameof(TowersGames)), ("music", nameof(ConsoleMusic)), ("films", nameof(TowersFilms)), ("city", nameof(TowersCity)), ("settings", nameof(ConsoleSettings))],
                LauncherInterface.Cube => [("games", nameof(CubeGames)), ("calendar", nameof(CubeCalendar)), ("music", nameof(ConsoleMusic)), ("films", nameof(CubeFilms)), ("settings", nameof(ConsoleSettings))],
                LauncherInterface.Plaza => [("quick", nameof(PlazaQuick)), ("music", nameof(ConsoleMusic)), ("films", nameof(PlazaFilms)), ("square", nameof(PlazaSquare)), ("settings", nameof(ConsoleSettings))],
                LauncherInterface.Ship => [("journey", nameof(ShipJourney)), ("music", nameof(ConsoleMusic)), ("films", nameof(ShipFilms)), ("memory", nameof(ShipMemory)), ("settings", nameof(ConsoleSettings))],
                _ => [("g0", nameof(ConsoleMusic)), ("g1", nameof(BubblesFilms)), ("g2", nameof(ConsoleSettings)), ("lock", nameof(BubblesLock))]
            };
            string games = _consoleDeck.Page is ConsoleGames ? main : _consoleDeck.Skin.Games().GetType().Name;
            // Everything on a page is within reach of the controller, starting where the page starts.
            async Task Reach(string page)
            {
                var canvas = _consoleDeck!.Canvas;
                string start = canvas.Selected;
                string[] all = [.. canvas.Stops];
                Require(all.Contains(start), $"{page} starts at something that is there ({start})");
                var known = new HashSet<string> { start };
                var next = new Queue<string>(known);
                while (next.Count > 0 && known.Count < 120)
                {
                    string from = next.Dequeue();
                    foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        // The walk has moved the list on: back to where this one is seen.
                        if (!canvas.Stops.Contains(from) && _consoleDeck.Page.Lists.FirstOrDefault(list => list.Of(from) is not null) is { } moved)
                        {
                            moved.Take(moved.Of(from)!.Value);
                            canvas.Choose(from);
                            await Frame();
                            await Frame();
                        }
                        if (!canvas.Stops.Contains(from))
                            break;
                        canvas.Choose(from);
                        await Frame();
                        _consoleDeck.Page.Move(x, y);
                        await Frame();
                        if (known.Add(canvas.Selected))
                            next.Enqueue(canvas.Selected);
                    }
                }
                string[] lost = [.. all.Where(key => !known.Contains(key))];
                Require(lost.Length == 0, $"the controller reaches everything in {page} ({string.Join(", ", lost)})");
            }
            await Reach(main);
            foreach (var (key, page) in doors)
            {
                ShowConsole(profile, type);
                await OnConsole(main, "the menu is back");
                await PickConsole(key);
                await Tap(confirm);
                await OnConsole(page, $"{key} opens its window");
                await Tap(back);
                await OnConsole(main, "Back returns to the menu");
                Require(_consoleDeck!.Canvas.Selected == key && _consoleDeck.Sounds!.LastCue == WiiCue.Back, $"Back sounds and returns to the same option ({_consoleDeck.Canvas.Selected}, {_consoleDeck.Sounds!.LastCue})");
                await Tap(confirm);
                await OnConsole(page, $"{key} opens again");
                await Reach(page);
            }
            ShowConsole(profile, type);
            await OnConsole(main, "the menu is back");
            await Tap(stick);
            await Until(() => _consoleDeck!.PageName != main && _consoleDeck.Settled, "the stick button opens the special window");
            await Frame();
            await Tap(back);
            await OnConsole(main, "Back leaves the special window");

            // The library, with a game chosen.
            ShowConsole(profile, type, ConsoleGamesAt(type, game.Id));
            await OnConsole(games, "the library opens");
            Require(_consoleDeck!.Page.Game?.Id == game.Id, "it opens at the game asked for");
            await Reach(games);
            ShowConsole(profile, type, ConsoleGamesAt(type, game.Id));
            await OnConsole(games, "the library opens again");
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            await OnConsole(nameof(ConsoleSheet), "the options button opens those of the game");
            bool liked = _library.GetPersonalDetails(profile.Id, game.Id).Favorite;
            await PickConsole("favourite");
            await Tap(confirm);
            Require(_library.GetPersonalDetails(profile.Id, game.Id).Favorite != liked, "a game is marked as favourite");
            await PickConsole("favourite");
            await Tap(confirm);
            await Tap(back);
            await OnConsole(games, "Back returns to the library");
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => UniversalMenuOpen, "the side menu opens");
            Require(_menu!.Skin == EditSkin.Console, $"the side menu has the look of {type}");
            await Tap(back);
            await Until(() => _windowLayer.Count == 0, "Back closes the side menu");

            // Settings: seen at once, thrown away with Back and kept with Save.
            var kept = _database.Consoles.GetPreferences(profile.Id, type);
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => new ConsoleSettings(deck)]));
            await OnConsole(nameof(ConsoleSettings), "the settings open");
            await PickConsole("row0");
            await Tap(JoyButton.DpadRight);
            Require(_consoleDeck!.Look.Tone == kept.Tone + 1 && _database.Consoles.GetPreferences(profile.Id, type) == kept, "a colour is seen before keeping it");
            await Tap(back);
            await OnConsole(main, "Back leaves the settings");
            Require(_consoleDeck.Look == kept, "Back throws the changes away");
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => new ConsoleSettings(deck)]));
            await OnConsole(nameof(ConsoleSettings), "the settings open again");
            await PickConsole("row0");
            await Tap(JoyButton.DpadRight);
            await PickConsole("save");
            await Tap(confirm);
            await OnConsole(main, "Save closes the settings");
            Require(_database.Consoles.GetPreferences(profile.Id, type).Tone == kept.Tone + 1, "Save keeps the colour");

            ShowConsole(profile, type, ConsoleGamesAt(type, game.Id));
            await OnConsole(games, "the library opens to play");
            await Tap(confirm);
            if (type == LauncherInterface.Bubbles)
            {
                await OnConsole(nameof(BubblesGame), "a bubble opens the window of its game");
                await Reach(nameof(BubblesGame));
                await PickConsole("start");
                await Tap(confirm);
            }
            Require(_consoleDeck!.Sounds!.LastCue == WiiCue.Start, $"confirming on a game launches it ({_consoleDeck.Sounds.LastCue})");
            await Until(() => FrontInterface()?.Type == type && !_gameRunning && !_awaitingReturn, $"{type} comes back after the launch");
            _database.Consoles.SavePreferences(profile.Id, type, before);
            _store.UpdateSettings(profile.Id, settings);
            ShowXmb(_store.GetActiveProfile()!);
            await Frame();
        }

        // The player of the interfaces after a console, gone over only with the controller, as someone on the sofa does.
        async Task CheckRoom(string name, Func<MusicRoom?> room, Func<WiiCanvas> canvas, Func<bool> settled, Action<MusicSpot> show)
        {
            var profile = _store.GetActiveProfile()!;
            var (confirm, back, options, pause) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back, LauncherInput.Button(ShortcutAction.ViewOptions), LauncherInput.Button(ShortcutAction.Inspect));
            async Task Press(JoyButton button)
            {
                await Tap(button);
                await Frame();
            }
            async Task Go(JoyButton way, string key)
            {
                for (int step = 0; step < 24 && canvas().Selected != key; step++)
                    await Press(way);
                Require(canvas().Selected == key && canvas().Keys.Contains(key), $"{name}: {way} reaches {key} ({canvas().Selected})");
            }
            async Task Section(string wanted)
            {
                for (int step = 0; step < 6 && room()!.Section != wanted; step++)
                    await Press(JoyButton.RightShoulder);
                Require(room()!.Section == wanted, $"{name}: the shoulders reach {wanted} ({room()!.Section})");
            }
            _music.Stop();
            _music.Queue.Clear();
            var full = _database.Music.Albums().MaxBy(item => item.TrackCount)!;
            var songs = _database.Music.Tracks(full.Id);
            show(MusicSpot.Of(full));
            await Until(() => room() is not null && settled() && canvas().Keys.Contains("song0"), $"{name}: the songs of a record open");
            // The songs of the test last two seconds, and Back returns to the one that plays: the same one all along.
            _music.SetRepeat(MusicRepeat.One);
            Require(canvas().Selected == "song0", $"{name}: the list starts at its first song ({canvas().Selected})");
            await Press(confirm);
            await Until(() => _music.Track?.Id == songs[0].Id && _music.Playing, $"{name}: the song plays");
            Require(room()!.Section == "now" && canvas().Selected == "play", $"{name}: playing a song shows it, at play or pause");
            _music.Seek(0);
            await Press(pause);
            Require(!_music.Playing, $"{name}: X pauses");
            await Press(pause);
            Require(_music.Playing, $"{name}: X resumes");
            await Go(JoyButton.DpadUp, "seek");
            await Go(JoyButton.DpadDown, "play");
            foreach (string key in new[] { "next", "repeat" })
                await Go(JoyButton.DpadRight, key);
            foreach (string key in new[] { "previous", "shuffle" })
                await Go(JoyButton.DpadLeft, key);
            await Go(JoyButton.DpadDown, "like");
            bool liked = _database.Music.FavoriteTracks(profile.Id).Contains(songs[0].Id);
            await Press(confirm);
            Require(_database.Music.FavoriteTracks(profile.Id).Contains(songs[0].Id) != liked, $"{name}: the song is marked");
            await Press(confirm);
            await Go(JoyButton.DpadDown, "volume");
            int volume = _music.Volume;
            await Press(volume > 50 ? JoyButton.DpadLeft : JoyButton.DpadRight);
            Require(Math.Abs(_music.Volume - volume) == 5, $"{name}: left and right change the volume");
            await PressKey(volume > 50 ? Key.Equal : Key.Minus);
            await Frame();
            Require(_music.Volume == volume, $"{name}: and so do − and + ({_music.Volume}, {volume})");

            await Press(back);
            Require(room()?.Section is "soundtracks" or "albums" && canvas().Selected == "song0", $"{name}: Back returns to the list the song was chosen from");
            await Press(options);
            Require(room()!.InMenu, $"{name}: a song has its options");
            int waiting = _music.Queue.Tracks.Count;
            await Go(JoyButton.DpadDown, "m:add");
            await Press(confirm);
            Require(!room()!.InMenu && _music.Queue.Tracks.Count == waiting + 1 && canvas().Selected == "song0", $"{name}: the song waits in the queue and the list is back");
            foreach (var (way, key) in new[] { (JoyButton.DpadUp, "start"), (JoyButton.DpadRight, "mix"), (JoyButton.DpadRight, "options") })
                await Go(way, key);

            await Section("queue");
            Require(canvas().Selected == "song0", $"{name}: the queue starts at what plays ({canvas().Selected})");
            waiting = _music.Queue.Upcoming.Count;
            await Go(JoyButton.DpadDown, "song1");
            await Press(options);
            await Go(JoyButton.DpadDown, "m:remove");
            await Press(confirm);
            Require(_music.Queue.Upcoming.Count == waiting - 1, $"{name}: a song leaves the queue");
            await Go(JoyButton.DpadUp, "save");
            await Go(JoyButton.DpadRight, "clear");
            await Press(confirm);
            Require(!_music.Active && _music.Queue.Tracks.Count == 0 && canvas().Selected == "empty", $"{name}: the queue is emptied and there is something to press");

            await Section("playlists");
            await Frame();
            string first = canvas().Selected;
            Require(first.StartsWith("rec"), $"{name}: the playlists are chosen as they open ({first})");
            await Press(JoyButton.DpadRight);
            Require(canvas().Selected != first && canvas().Selected.StartsWith("rec") || canvas().Stops.Count(key => key.StartsWith("rec")) < 2 && canvas().Selected == first, $"{name}: right goes to the next one ({first}, {canvas().Selected})");
            await Section(full.Section == MusicSection.Albums ? "albums" : "soundtracks");
            await Press(confirm);
            Require(canvas().Selected.StartsWith("song"), $"{name}: a record opens at its songs ({canvas().Selected})");
            await Press(back);
            Require(room() is not null && canvas().Selected.StartsWith("rec"), $"{name}: Back returns to the records");
            await Press(options);
            await Press(back);
            Require(room() is { InMenu: false }, $"{name}: Back closes the options");
            await Press(back);
            await Until(() => room() is null, $"{name}: Back leaves the player");
            _music.SetRepeat(MusicRepeat.Off);
            _music.SetShuffle(false);
        }

        // Their players; the records come from the music checks and the video is made here.
        // The start of each console (2026-12-25): on arriving, not on coming back, and never when it is switched off.
        async Task CheckIntros()
        {
            var profile = _store.GetActiveProfile()!;
            var settings = profile.Settings;
            var back = (JoyButton)_controls.Back;
            LauncherInterface[] consoles = [LauncherInterface.Xmb, LauncherInterface.Panel, LauncherInterface.Wii, LauncherInterface.Spiral, .. LauncherInterfaces.Consoles];
            void Save(bool intros, bool still)
            {
                _store.UpdateSettings(profile.Id, settings with { Interfaces = LauncherInterface.All, Intros = intros, Display = new DisplayPreferences(100, false, still, 60) });
                profile = _store.GetActiveProfile()!;
                _display = profile.Settings.Display;
            }
            void Open(LauncherInterface type)
            {
                switch (type)
                {
                    case LauncherInterface.Xmb: ShowXmb(profile); break;
                    case LauncherInterface.Panel: ShowPanel(profile); break;
                    case LauncherInterface.Wii: ShowWii(profile); break;
                    case LauncherInterface.Spiral: ShowSpiral(profile); break;
                    default: ShowConsole(profile, type); break;
                }
            }
            // With the tail of its sound, longer than the usual wait.
            async Task Over(string message)
            {
                for (int wait = 0; wait < 280 && Seen() is not null; wait++)
                    await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
                Require(Seen() is null, message);
            }
            IntroLayer? Seen() => _intro is { } intro && IsInstanceValid(intro) && !intro.IsQueuedForDeletion() ? intro : null;

            foreach (var type in consoles)
                _store.CompleteTutorial(profile.Id, type);
            _music.Stop();
            Save(true, false);
            _introsAllowed = true;
            try
            {
                foreach (var type in consoles)
                {
                    ShowGrid(profile);
                    await Frame();
                    Require(Seen() is null, "the Grid has no start animation");
                    Open(type);
                    Require(Seen() is { Covering: true }, $"{type} starts with its animation");
                    await Until(() => Seen() is { Time: > 0.3f }, $"the start of {type} moves");
                    if (type != LauncherInterface.Bubbles && File.Exists(Path.Combine(IntroFolder(type), "boot.wav")))
                        Require(Seen()!.Sounding, $"the start of {type} sounds");
                    var front = FrontInterface();
                    await Tap(back);
                    // That of Canales goes on to its own end first.
                    await Until(() => Seen() is not { Covering: true }, $"a button leaves the start of {type}");
                    Require(FrontInterface() == front && front?.Type == type, $"the button that leaves the start of {type} does nothing in it");
                    await Over($"the start of {type} goes away");
                    Open(type);
                    Require(Seen() is null, $"{type} does not start again on coming back to it");
                }
                ShowGrid(profile);
                await Frame();
                ShowConsole(profile, LauncherInterface.Cube);
                await Over("a start left alone ends by itself");
                foreach (var (intros, still, why) in new[] { (false, false, "switched off"), (true, true, "with Reduce motion") })
                {
                    Save(intros, still);
                    foreach (var type in consoles)
                    {
                        ShowGrid(profile);
                        await Frame();
                        Open(type);
                        Require(Seen() is null, $"{type} has no start {why}");
                    }
                }
            }
            finally
            {
                _introsAllowed = false;
                EndIntro();
                _store.UpdateSettings(profile.Id, settings);
                _display = settings.Display;
                ShowXmb(_store.GetActiveProfile()!);
                await Frame();
            }
        }

        async Task CheckConsolePlayer(LauncherInterface type)
        {
            var profile = _store.GetActiveProfile()!;
            _store.CompleteTutorial(profile.Id, type);
            var (confirm, back) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back);
            _music.Stop();
            _music.Queue.Clear();
            await CheckRoom(type.ToString(), () => (_consoleDeck?.Page as IMusicPage)?.Room, () => _consoleDeck!.Canvas, () => _consoleDeck!.Settled,
                spot => ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => deck.Skin.Music(spot)])));

            string trailer = Path.Combine(_dataDirectory, "console-trailer.avi");
            SyntheticVideo.WriteAvi(trailer, 160, 90, 12, 20, audio: true);
            var game = _library.ListAll(profile.Id)[0];
            _database.Videos.AddLocal(game.Id, trailer, VideoKind.Trailer);
            var video = _database.Videos.List(game.Id)[^1];
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => deck.Skin.Films(video.Id, play: true)]));
            string films = _consoleDeck!.PageName, main = _consoleDeck.Skin.Main().GetType().Name;
            await OnConsole(films, $"the trailers of {type} open");
            await Until(() => _video.Playing && _video.PositionMs > 0, "the trailer plays");
            await PickConsole("full");
            await Tap(confirm);
            Require(((ConsoleFilms)_consoleDeck.Page).Whole && _video.Playing, "the trailer fills the screen and goes on");
            await Tap(back);
            Require(!((ConsoleFilms)_consoleDeck.Page).Whole && _consoleDeck.PageName == films && _video.Active, "Back leaves the full screen and the trailer goes on");
            await Tap(back);
            await OnConsole(main, "Back leaves the trailers");
            Require(!_video.Active, "leaving stops the trailer");
            _database.Videos.Remove(video.Id);
            ShowXmb(profile);
            await Frame();
        }

        // The players of Espiral; the records come from the music checks and the video is made here.
        async Task CheckSpiralPlayer()
        {
            var profile = _store.GetActiveProfile()!;
            _store.CompleteTutorial(profile.Id, LauncherInterface.Spiral);
            var (confirm, back) = ((JoyButton)_controls.Confirm, (JoyButton)_controls.Back);
            async Task On(string page, string message) => await Until(() => _spiral?.PageName == page && _spiral.Settled && _spiral.Canvas.Keys.Any(), $"{message} ({_spiral?.PageName})");
            async Task Pick(string key)
            {
                await Until(() => _spiral!.Canvas.Keys.Contains(key), $"{key} is on the page");
                _spiral!.Canvas.Choose(key);
                await Frame();
            }
            _music.Stop();
            _music.Queue.Clear();
            await CheckRoom("Spiral", () => (_spiral?.Page as IMusicPage)?.Room, () => _spiral!.Canvas, () => _spiral!.Settled,
                spot => ShowSpiral(profile, new([deck => new SpiralMain(deck), deck => new SpiralMusic(deck, spot)])));

            string trailer = Path.Combine(_dataDirectory, "spiral-trailer.avi");
            SyntheticVideo.WriteAvi(trailer, 160, 90, 12, 20, audio: true);
            var game = _library.ListAll(profile.Id)[0];
            _database.Videos.AddLocal(game.Id, trailer, VideoKind.Trailer);
            var video = _database.Videos.List(game.Id)[^1];
            ShowSpiral(profile, new([deck => new SpiralMain(deck), deck => new SpiralFilms(deck, video.Id, play: true)]));
            await On(nameof(SpiralFilms), "the trailers open");
            await Until(() => _video.Playing && _video.PositionMs > 0, "the trailer plays");
            await Pick("full");
            await Tap(confirm);
            var films = (SpiralFilms)_spiral!.Page;
            Require(films.Whole && _video.Playing && !_spiral.CardHere, "the trailer fills the screen and goes on, without the card");
            await Tap(back);
            Require(!films.Whole && _spiral.PageName == nameof(SpiralFilms) && _video.Active, "Back leaves the full screen and the trailer goes on");
            await Tap(back);
            await On(nameof(SpiralMain), "Back leaves the trailers");
            Require(!_video.Active, "leaving stops the trailer");
            _database.Videos.Remove(video.Id);
            ShowXmb(profile);
            await Frame();
        }

        // The visualizers of the panel's player; it needs the albums the music checks import.
        async Task CheckPanelPlayer()
        {
            var profile = _store.GetActiveProfile()!;
            Require(_database.Music.Albums().Count > 0, "there is music for the panel's player");
            _music.Play([.. _database.Music.Albums().Take(1).SelectMany(album => _database.Music.Tracks(album.Id)).Select(track => track.Id)], 0);
            ShowPanel(profile, new([deck => new PanelMain(deck), deck => new PanelPlayer(deck)]));
            await Frame();
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            await Until(() => _panel?.PageName == nameof(PanelVisualizer), "the panel's player opens the visualizers");
            var shape = _database.Music.GetPreferences(profile.Id).Visualizer;
            await Tap(JoyButton.DpadRight);
            Require(_database.Music.GetPreferences(profile.Id).Visualizer != shape, "right changes the visualizer");
            await Tap(JoyButton.DpadLeft);
            await Tap((JoyButton)_controls.Back);
            await Until(() => _panel?.PageName == nameof(PanelPlayer), "Back returns to the player");
            _music.Stop();

            await CheckRoom("Wii", () => (_wii?.Page as IMusicPage)?.Room, () => _wii!.Canvas, () => _wii!.Settled,
                spot => ShowWii(profile, new([deck => new WiiMenu(deck), deck => new WiiMusic(deck, spot)])));
            _music.Stop();
            ShowXmb(profile);
            await Frame();
        }

        async Task CheckXmbR6()
        {
            var profile = _store.GetActiveProfile()!;
            var previous = profile.Settings;
            _store.UpdateSettings(profile.Id, previous with { Display = new DisplayPreferences(100, false, false, 60) });
            profile = _store.GetActiveProfile()!;
            var regularControls = _controls;
            ApplyControls(_controls with { Sounds = false });
            var windows = _library.ListByPlatform("Windows").Single();
            ShowXmb(profile);
            await Settle();
            Label Named(string name) => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == name);
            Button SelectedCategory() => FindChildrenIn<Button>(_interfaceBrowser!).Single(button =>
                button.Name.ToString().StartsWith("XmbCategory", StringComparison.Ordinal) && button.ButtonPressed && button.Visible);
            var area = _interfaceBrowser!.GetGlobalRect();
            var clock = Named("XmbClock");
            Require(clock.Text.Contains(':') && Named("XmbClockDate").Text.Contains('/') && clock.GetGlobalRect().Position.X >= area.Position.X + area.Size.X * 0.5f
                && clock.GetGlobalRect().Position.Y <= area.Position.Y + area.Size.Y * 0.2f, $"the date and time sit at the top right ({clock.Text})");
            Require(FindChildrenIn<Control>(_interfaceBrowser!).All(node => node is not PanelContainer panel || panel.Name == "XmbNavigation"),
                "the XMB has no panels besides its own surface");
            Require(_xmbSounds is { Enabled: false }, "confirmation sounds are switched off for the navigation test");

            // The selection stays in place: the items and the categories slide under it.
            var title = Named("XmbSelectedTitle");
            var place = title.GetGlobalRect().Position;
            var categoryPlace = SelectedCategory().GetGlobalRect().GetCenter();
            await Tap(JoyButton.DpadDown);
            Require(_xmbSounds!.LastCue == XmbSoundCue.Cursor && title.Text == "Test game 01", "moving down the column plays the cursor sound");
            await Settle();
            Require(title.GetGlobalRect().Position.DistanceTo(place) < 2, $"the selected item stays in place ({place} → {title.GetGlobalRect().Position})");
            await Tap(JoyButton.DpadRight);
            Require(_xmbSounds.LastCue == XmbSoundCue.Category, "changing category plays its sound");
            ApplyControls(_controls with { Sounds = true });
            _xmbSounds.Enabled = true;
            await Settle();
            Require(SelectedCategory().GetGlobalRect().GetCenter().DistanceTo(categoryPlace) < 2
                && Named("XmbCategoryName").Text == SelectedCategory().TooltipText, "the selected category stays in place and is the only one named");
            await Tap(JoyButton.DpadLeft);
            await Settle();
            Require(title.Text == "Test game 00", "coming back to a category starts at its first item");

            // The download mark follows the game's availability.
            var notInstalled = new GameEntry(-90, GameSource.Steam, "steam://rungameid/1", "Not installed", "Windows", "");
            Require(XmbNeedsDownload(notInstalled) && !XmbNeedsDownload(windows)
                && FindChildrenIn<TextureRect>(_interfaceBrowser!).Where(mark => mark.Name == "XmbDownload").All(mark => !mark.Visible),
                "only games that are not installed carry the download mark");

            // Launching: the screen darkens around the growing icon, then the XMB returns with the same selection.
            ShowXmb(profile, "Windows", windows.Id);
            await Settle();
            var fade = FindChildrenIn<ColorRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbLaunchFade");
            await Tap((JoyButton)_controls.Confirm);
            Require(_xmbSounds!.LastCue == XmbSoundCue.Launch, "launching plays its sound");
            await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
            Require(fade.Color.A > 0.3f, "the launch animation darkens the XMB");
            await Until(() => fade.Color.A < 0.01f, "the XMB comes back after the launch animation");
            Require(Named("XmbSelectedTitle").Text == windows.Title && Named("XmbCategoryName").Text == "Windows", "the selection is kept after launching");

            // Themes: the monthly colour by default, then a preset, applied to the waves.
            var waves = (ShaderMaterial)FindChildrenIn<ColorRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbWaves").Material;
            var (monthWave, _) = XmbThemes.Colors(XmbPreferences.Default, DateTime.Now);
            Require(((Color)waves.GetShaderParameter("wave")).IsEqualApprox(new Color("#" + monthWave)), "the waves take the colour of the month by default");
            var dialog = await OpenEditPanel("Theme");
            PanelStep(dialog, "XmbEditTheme", (int)XmbTheme.Dark);
            PanelPress(dialog, "XmbEditTabBackground");
            await Frame();
            PanelStep(dialog, "XmbEditBrightness", (80 - 50) / 5);
            await SaveEdit(dialog);
            waves = (ShaderMaterial)FindChildrenIn<ColorRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbWaves").Material;
            Require(_database.Xmb.GetPreferences(profile.Id) is { Theme: XmbTheme.Dark, Brightness: 80 }
                && ((Color)waves.GetShaderParameter("wave")).IsEqualApprox(new Color("#8d939c")) && Mathf.IsEqualApprox((float)waves.GetShaderParameter("brightness"), 0.8f),
                "a preset theme and the brightness apply to the waves");
            Require(Named("XmbSelectedTitle").Text == windows.Title, "changing the theme keeps the selection");

            Require(_xmbSounds!.LoadedCount == XmbSoundFiles.Installed(XmbSounds.PersonalFolder).Count,
                "Godot decodes every installed personal XMB effect before fallback");

            // Logos: a category with a logo shows it, in white, instead of its glyph.
            string fixture = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "fixture.png");
            _database.Shelves.SetLogo(ShelfStore.PlatformKey("Windows"), fixture);
            _xmbLogos.Clear();
            ShowXmb(profile, "Windows", windows.Id);
            await Settle();
            Require(SelectedCategory().TooltipText == "Windows" && SelectedCategory().Icon is ImageTexture logo && logo != XmbIcon(XmbIconKind.Computer)
                && logo != XmbIncludedLogo("Windows"), "a category with an own logo shows it instead of the included one");
            dialog = await OpenEditPanel("Logos");
            Require(!FindChildrenIn<Button>(dialog).Any(button => button.Name.ToString().Contains("Download", StringComparison.Ordinal)),
                "the XMB no longer offers to download logos");
            PanelPress(dialog, "XmbEditLogoClear");
            await Frame();
            await SaveEdit(dialog);
            Require(_database.Shelves.Logo(ShelfStore.PlatformKey("Windows")) is null && SelectedCategory().Icon == XmbIncludedLogo("Windows"),
                "removing the own logo brings back the included one");

            // White logos: a filled logo (four coloured squares) is drawn whole; a dark badge keeps its light mark.
            using (var squares = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8))
            using (var badge = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8))
            {
                squares.Fill(new Color(0, 0, 0, 0));
                foreach (var corner in new[] { new Vector2I(0, 0), new Vector2I(33, 0), new Vector2I(0, 33), new Vector2I(33, 33) })
                    squares.FillRect(new Rect2I(corner, new Vector2I(31, 31)), new Color("0078d4"));
                badge.Fill(new Color("1b2838"));
                badge.FillRect(new Rect2I(24, 24, 16, 16), Colors.White);
                var whole = XmbKit.WhiteLogo(squares);
                var mark = XmbKit.WhiteLogo(badge);
                Require(whole is not null && whole.GetWidth() == 64 && mark is not null && mark.GetWidth() == 16,
                    "logos become white icons: filled ones whole, badges by their light mark");
            }

            _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default);
            ApplyControls(regularControls);
            _store.UpdateSettings(profile.Id, previous);
            ShowXmb(_store.GetActiveProfile()!);
            await Frame();

            async Task Settle()
            {
                for (int frame = 0; frame < 40; frame++)
                    await Frame();
            }
        }

        async Task CheckMusic()
        {
            var profile = _store.GetActiveProfile()!;
            string root = Path.Combine(_dataDirectory, "MusicFixture");
            string soundtrack = Path.Combine(root, "Skyward Quest OST");
            string album = Path.Combine(root, "Northern Lights");
            Directory.CreateDirectory(soundtrack);
            Directory.CreateDirectory(album);
            WriteTone(Path.Combine(soundtrack, "01 Opening.wav"), 2);
            WriteTone(Path.Combine(soundtrack, "02 Field.wav"), 2);
            WriteTone(Path.Combine(album, "01 Aurora.wav"), 2);
            WriteTone(Path.Combine(album, "02 Polar.wav"), 2);
            WriteTone(Path.Combine(album, "03 Midnight.wav"), 2);
            File.WriteAllBytes(Path.Combine(soundtrack, "cover.png"), MusicCover(Colors.DarkSlateBlue).SavePngToBuffer());

            // The universal menu opens the music section from the XMB (R1: it replaced the toolbar).
            // Music opens the music library directly (2026-12-12: no Music page in the menu).
            await OpenUniversal("UniversalMusic");
            Require(_interfaceBrowser?.Name == "MusicBrowser" && _menu is null, "Music in the universal menu opens the music library directly");
            Require(_interfaceBrowser?.Name == "MusicBrowser", "the universal menu opens the music section");
            T2 Find<T2>(string name) where T2 : Node => FindChildrenIn<T2>(_interfaceBrowser!).Single(node => node.Name == name);
            async Task Press(string name)
            {
                Reveal(Find<Button>(name)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            // 2026-12-18: the album's secondary actions live in «Más…», which opens over the songs.
            async Task More(string name)
            {
                await Press("MusicMore");
                Require(Find<Control>("MusicMorePanel").Visible && Find<Button>(name).Visible, $"«Más…» offers {name}");
                await Press(name);
            }
            // 2026-12-24: Options over a song opens the options of that song, which are no longer in «Más».
            async Task OfSong(string name)
            {
                Find<Tree>("MusicTracks").GrabFocus();
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                Require(Find<Control>("MusicMorePanel").Visible && Find<Button>(name).Visible && !Find<Button>("MusicVinylColor").Visible, $"the options of a song offer {name} (panel {Find<Control>("MusicMorePanel").Visible}, focus {GetViewport().GuiGetFocusOwner()?.Name}, "
                    + $"windows {_windowLayer.Count}, shown {string.Join(",", FindChildrenIn<Button>(Find<Control>("MusicMorePanel")).Where(button => button.Visible).Select(button => button.Name))})");
                await Press(name);
            }
            int Songs() => Find<Tree>("MusicTracks").GetRoot()?.GetChildCount() ?? 0;
            // The library's tabs are hidden while an album is open: Back leaves «Más…» and the album first.
            async Task Tab(string name)
            {
                for (int step = 0; step < 3 && Find<Control>("MusicDetail").Visible; step++)
                    await Tap((JoyButton)_controls.Back);
                await Press(name);
            }
            Require(Find<Label>("MusicEmpty").IsVisibleInTree(), "an empty library explains itself");
            Require(Find<Button>("MusicEmptyFolder").HasFocus() && !Find<Button>("MusicSoundtracks").IsVisibleInTree(),
                "an empty library only offers the ways to bring music in, on the first one");

            // Import asks for the classification of every album, starting on the suggestion.
            await Press("MusicImport");
            var import = Dialog("MusicImportDialog");
            FindChildrenIn<LineEdit>(import).Single(field => field.Name == "MusicImportFolder").Text = root;
            await Apply(import);
            for (int wait = 0; wait < 200 && !AllPopups().Any(panel => panel.Name == "MusicClassify" && panel.Visible); wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            var classify = Dialog("MusicClassify");
            var kinds = FindChildrenIn<PrismChoice>(classify).ToArray();
            var includes = FindChildrenIn<Button>(classify).Where(button => button.Name.ToString().StartsWith("MusicClassifyInclude", StringComparison.Ordinal)).ToArray();
            Require(kinds.Length == 2 && includes.Length == 2 && includes.All(include => include.ButtonPressed), "every found album is proposed for import");
            int quest = Array.FindIndex(includes, include => include.AccessibilityName.Contains("Skyward Quest OST"));
            int lights = 1 - quest;
            string Suggested(int index) => kinds[index].GetItemText(kinds[index].Selected);
            Require(quest >= 0 && Suggested(quest) == MusicKindShort(MusicKind.OtherMedia) && Suggested(lights) == MusicKindShort(MusicKind.Ep),
                "the classification starts on the suggestion for each album");
            Classify(kinds[quest], MusicKind.Game);
            Classify(kinds[lights], MusicKind.Album);
            includes[1].GrabFocus();
            await CheckFinish("Apply", "MusicClassifyInclude1");
            await Apply(classify);
            Require(_database.Music.Albums(MusicSection.Soundtracks).Single() is { Title: "Skyward Quest OST", Kind: MusicKind.Game, Cover: not null }
                && _database.Music.Albums(MusicSection.Albums).Single() is { Title: "Northern Lights", Kind: MusicKind.Album, TrackCount: 3 },
                "the confirmed classification and the folder cover are stored");
            await Tab("MusicSoundtracks");
            // R8: square covers with the album and its artist underneath; Confirm opens the album with its large cover and songs.
            var grid = Find<GridContainer>("MusicGrid");
            Require(grid.GetChildCount() == 1 && FindChildrenIn<Label>(grid).Any(label => label.Name == "MusicCardTitle" && label.Text == "Skyward Quest OST")
                && FindChildrenIn<TextureRect>(grid).Single(picture => picture.Name == "MusicCardCover").Texture is not null
                && FindChildrenIn<TextureRect>(grid).Any(mark => mark.Name == "MusicCardOffline"),
                "the soundtracks section shows the soundtrack's square cover, its name and that it plays offline");
            await Press("MusicCard0");
            Require(Find<Label>("MusicTitle").Text == "Skyward Quest OST" && Songs() == 2
                && Find<TextureRect>("MusicCover").Texture is not null && Find<Label>("MusicOffline").Text.Contains(T("sin conexión", "offline"))
                && Find<Button>("MusicPlay").HasFocus(), "the album opens with its cover, its songs and its offline state, on Play");
            // Back leaves the album first and returns to its cover.
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser!.Name == "MusicBrowser" && !Find<Control>("MusicDetail").Visible && Find<Button>("MusicCard0").HasFocus(),
                "Back returns from the album to its cover");
            await Tab("MusicAlbums");
            await Press("MusicCard0");
            Require(_interfaceBrowser!.Name == "MusicBrowser" && Find<Label>("MusicTitle").Text == "Northern Lights", "albums are kept in their own section");

            // Playback, the transport controls and the queue.
            await Press("MusicPlay");
            Require(_music.Playing && _music.Track?.Title == "Aurora" && _music.Queue.Tracks.Count == 3, "Play starts the album from its first song");
            await Press("MusicNext");
            Require(_music.Track?.Title == "Polar", "Next moves to the following song");
            // R8: a temporary card announces the new song, without taking the focus.
            var toast = FindChildrenIn<PanelContainer>(this).LastOrDefault(card => card.Name == "MusicToast" && !card.IsQueuedForDeletion());
            Require(toast is not null && FindChildrenIn<Label>(toast).Single(label => label.Name == "ToastTitle").Text == "Polar"
                && Find<Button>("MusicNext").HasFocus(), "changing song shows a temporary notice and keeps the focus");
            await Press("MusicToggle");
            Require(!_music.Playing && _music.Active, "the play button pauses");
            await Press("MusicToggle");
            Require(_music.Playing, "the play button resumes");
            // 2026-12-18: the library's player stays simple (previous, play/pause, next and the timeline); repeat, the
            // volume, the queue and the full player belong to the players of the interfaces.
            Require(!FindChildrenIn<Control>(_interfaceBrowser!).Any(node => node.Name.ToString() is "MusicRepeat" or "MusicVolume" or "MusicQueueButton" or "MusicFullPlayerButton"),
                "the library's player keeps only the transport and the timeline");
            Find<Button>("MusicNext").GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "MusicNext", $"right from the last transport button stays on it ({GetViewport().GuiGetFocusOwner()?.Name})");
            Find<Button>("MusicPrevious").GrabFocus();
            await Tap(JoyButton.DpadLeft);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "MusicBack", $"left from the transport reaches Back ({GetViewport().GuiGetFocusOwner()?.Name})");
            // The album ends on its own for the checks below.
            _music.SetRepeat(MusicRepeat.Off);
            // A real listen is recorded once enough of the song was heard.
            for (int wait = 0; wait < 120 && _database.Music.Statistics(profile.Id, MusicSection.Albums).Plays == 0; wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            Require(_database.Music.Statistics(profile.Id, MusicSection.Albums).Plays >= 1
                && _database.Music.Statistics(profile.Id, MusicSection.Soundtracks).Plays == 0, "listening counts only in the album's own section");

            // Favourites and playlists.
            await Press("MusicFavorite");
            var lightsId = _database.Music.Albums(MusicSection.Albums).Single().Id;
            Require(_database.Music.FavoriteAlbums(profile.Id).Contains(lightsId), "an album is marked as a favourite");
            await More("MusicAddToPlaylist");
            var naming = Dialog("MusicPlaylistName");
            FindChildrenIn<LineEdit>(naming).Single(field => field.Name == "MusicPlaylistNameField").Text = "Viaje";
            await Apply(naming);
            var playlist = _database.Music.Playlists(profile.Id).Single();
            Require(playlist is { Name: "Viaje", TrackCount: 3 }, "adding to a playlist creates the first one with the songs");
            await Tab("MusicSoundtracks");
            await Press("MusicCard0");
            await More("MusicAddToPlaylist");
            await Apply(Dialog("MusicAddToPlaylistDialog"));
            await Tab("MusicPlaylists");
            // R8: the automatic playlists (favourite songs and downloaded songs) come first, then the user's own.
            string[] playlistCards = [.. FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Where(label => label.Name == "MusicCardTitle").Select(label => label.Text)];
            Require(playlistCards.SequenceEqual([T("Canciones favoritas", "Favourite songs"), T("Descargadas", "Downloaded"), "Viaje"]),
                $"the playlists start with the automatic ones ({string.Join(", ", playlistCards)})");
            Require(FindChildrenIn<TextureRect>(Find<Button>("MusicCard2")).Single(picture => picture.Name == "MusicCardCover").Texture is not null,
                "a playlist without an image of its own gets a generated one");
            await Press("MusicCard2");
            Require(Songs() == 5 && Find<Label>("MusicTitle").Text == "Viaje", "a playlist mixes soundtracks and albums");
            // Its own image, chosen from a file.
            await Press("MusicTabArt");
            await Press("MusicArtPlaylistChange");
            var picker = Dialog("MusicPlaylistImageDialog");
            FindChildrenIn<LineEdit>(picker).Single(field => field.Name == "MusicPlaylistImagePath").Text = Path.Combine(soundtrack, "cover.png");
            await Apply(picker);
            Require(_database.Music.Playlists(profile.Id).Single().Image is not null && Find<Label>("MusicTitle").Text == "Viaje",
                "a playlist keeps an image of its own");
            await Press("MusicTabSongs");
            var songTree = Find<Tree>("MusicTracks");
            songTree.SetSelected(songTree.GetRoot().GetChild(3), 1);
            await Frame();
            await OfSong("MusicMoveUp");
            Require(_database.Music.PlaylistTracks(playlist.Id)[2].Title == "Opening", "a song moves up in the playlist");
            // 2026-12-18: favourites is a filter of the library, and the playlists are kept apart from it.
            await Tap((JoyButton)_controls.Back);
            await Tab("MusicAll");
            await Press("MusicFilterFavorites");
            Require(Find<GridContainer>("MusicGrid").GetChildCount() == 1 && FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Any(label => label.Text == "Northern Lights"),
                "the favourites filter lists the favourite album");
            await Press("MusicFilterFavorites");
            Require(Find<GridContainer>("MusicGrid").GetChildCount() > 1 && !_musicOnlyFavorites, $"turning the filter off shows everything again ({Find<GridContainer>("MusicGrid").GetChildCount()})");

            // The record is inspected: it slides out of its sleeve and is put away with Back.
            // Only CD art: the picture of the CD dresses neither the sleeve nor the record, which keeps a label designed by itself.
            string cdArt = Path.Combine(root, "cd.png");
            MusicCover(Colors.DarkRed).SavePng(cdArt);
            _database.Music.SetArt(lightsId, MusicArt.Cd, cdArt);
            await Tab("MusicAlbums");
            await Press("MusicCard0");
            await Press("MusicInspect");
            var inspection = GetChildren().OfType<Control>().Single(child => child.Name == "VinylInspection");
            var record = FindChildrenIn<Node3D>(inspection).Single(node => node.Name == "VinylRecord");
            Require(FindChildrenIn<MeshInstance3D>(inspection).Any(node => node.Name == "RecordLabelFront")
                && !FindChildrenIn<MeshInstance3D>(inspection).Any(node => node.Name == "SleeveFront" || node.Name == "SleeveBack")
                && FindChildrenIn<Label3D>(inspection).Any(label => label.Name == "SleeveBackText")
                && FindChildrenIn<Label3D>(inspection).Single(label => label.Name == "RecordLabelTitle").Visible
                && FindChildrenIn<SubViewportContainer>(inspection).Single().HasFocus(),
                "CD disc art never dresses the sleeve, and the record keeps a generated label");
            // 2026-12-18: the record is inspected as a game is, full screen, and comes to the centre while the sleeve leaves.
            Require(inspection.Size.IsEqualApprox(GetViewportRect().Size) && FindChildrenIn<Button>(inspection).Any(button => button.Name == "InspectionInfoToggle"),
                "the record inspection fills the window with the shared viewer");
            await Tap((JoyButton)_controls.Confirm);
            await ToSignal(GetTree().CreateTimer(1.3), SceneTreeTimer.SignalName.Timeout);
            Require(record.GetParent().Name == "InspectionHeld" && record.Position.IsZeroApprox(), "Confirm takes the record out of the sleeve to the centre");
            await Tap((JoyButton)_controls.Back);
            await ToSignal(GetTree().CreateTimer(1.3), SceneTreeTimer.SignalName.Timeout);
            Require(record.GetParent().Name == "VinylModel" && record.Position.IsZeroApprox() && IsInstanceValid(inspection) && !inspection.IsQueuedForDeletion(),
                "Back puts the record away first");
            await Tap((JoyButton)_controls.Back);
            Require(!IsInstanceValid(inspection) || inspection.IsQueuedForDeletion(), "a second Back closes the record inspection");
            // R1 (P-R0-04): the inspection was opened from a row of the player; the focus goes to a control in it.
            Require(WindowLayer.CanTakeFocus(GetViewport().GuiGetFocusOwner()) && _interfaceBrowser!.IsAncestorOf(GetViewport().GuiGetFocusOwner()!),
                $"closing the record inspection leaves a valid focus in the music section ({GetViewport().GuiGetFocusOwner()?.Name})");
            _database.Music.SetArt(lightsId, MusicArt.Cd, null);

            // 2026-12-24: an album is renamed and reclassified in its «Información» tab.
            await Press("MusicTabInfo");
            Find<LineEdit>("MusicInfoTitle").Text = "Northern Lights II";
            await Press("MusicInfoSave");
            Require(_database.Music.Album(lightsId)!.Title == "Northern Lights II" && Find<Label>("MusicTitle").Text == "Northern Lights II",
                "an album is renamed and its page shows the new name");
            _database.Music.UpdateAlbum(lightsId, "Northern Lights", "", "", "", MusicKind.Album);
            // Reclassifying moves the album and its statistics to the other section.
            if (!Find<Button>("MusicInfoSave").IsVisibleInTree())
                await Press("MusicTabInfo");
            Find<PrismChoice>("MusicInfoKind").Select((int)MusicKind.Movie);
            await Press("MusicInfoSave");
            Require(_database.Music.Album(lightsId)!.Kind == MusicKind.Movie && _database.Music.Statistics(profile.Id, MusicSection.Soundtracks).Plays >= 1
                && _database.Music.Statistics(profile.Id, MusicSection.Albums).Plays == 0, "reclassifying moves the album and its statistics");
            _database.Music.UpdateAlbum(lightsId, "Northern Lights", "", "", "", MusicKind.Album);

            // The quick menu controls the player from anywhere.
            // Repeat ended up off, so the album finished on its own; play it again for the quick menu.
            Require(!_music.Active, "without repeat the player stops after the last song");
            // R8: the full-screen player, with the colours of the cover; Back closes it.
            _music.Play(_database.Music.Tracks(_database.Music.Albums(MusicSection.Soundtracks).Single().Id).Select(track => track.Id).ToArray());
            ShowMusicPlayer(Find<Button>("MusicPlay"));
            var full = Dialog("MusicFullPlayer");
            await Until(() => full.Size == GetWindow().Size, "the full-screen player covers the window");
            Require(FindChildrenIn<Label>(full).Single(label => label.Name == "MusicFullTitle").Text == "Opening"
                && FindChildrenIn<TextureRect>(full).Single(picture => picture.Name == "MusicFullCover").Texture is not null
                && FindChildrenIn<Button>(full).Single(button => button.Name == "MusicFullToggle").HasFocus(),
                "the full-screen player shows the song and its cover, on play/pause");
            var shade = (GradientTexture2D)FindChildrenIn<TextureRect>(full).Single(picture => picture.Name == "MusicFullGradient").Texture;
            Require(shade.Gradient.Colors[0].B > shade.Gradient.Colors[0].R, $"the background takes the colours of the blue cover ({shade.Gradient.Colors[0]})");
            await Tap((JoyButton)_controls.Confirm);
            Require(!_music.Playing, "the full-screen player pauses");
            // 2026-12-12: the controller moves along the row (wrapping), up to the timeline, down to the volume and back.
            string FullFocus() => full.GuiGetFocusOwner()?.Name ?? "";
            await Tap(JoyButton.DpadRight);
            Require(FullFocus() == "MusicFullNext", $"right moves along the full player's buttons ({FullFocus()})");
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadRight);
            Require(FullFocus() == "MusicFullQueue", $"the queue is reachable ({FullFocus()})");
            await Tap(JoyButton.DpadRight);
            Require(FullFocus() == "MusicFullShuffle", $"the row wraps around ({FullFocus()})");
            await Tap(JoyButton.DpadUp);
            Require(FullFocus() == "MusicFullProgress", $"up reaches the timeline ({FullFocus()})");
            await Tap(JoyButton.DpadDown);
            Require(FullFocus() == "MusicFullToggle", $"down from the timeline returns to play/pause ({FullFocus()})");
            await Tap(JoyButton.DpadDown);
            Require(FullFocus() == "MusicFullVolume", $"down reaches the volume ({FullFocus()})");
            await Tap(JoyButton.DpadUp);
            Require(FullFocus() == "MusicFullToggle", $"up from the volume returns to play/pause ({FullFocus()})");
            await Tap((JoyButton)_controls.Back);
            await Until(() => !IsInstanceValid(full) || !full.Visible, "Back closes the full-screen player");
            _music.Stop();

            // R8: downloaded songs gather in their automatic playlist; a streamed song is marked as online.
            string fetched = Path.Combine(root, "Fetched", "01 Fetched.wav");
            Directory.CreateDirectory(Path.GetDirectoryName(fetched)!);
            WriteTone(fetched, 1);
            long streamedAlbum = _database.Music.Import(new MusicAlbumProposal(Path.GetDirectoryName(fetched)!, "Streamed", "", "", "", MusicKind.Album,
                [new MusicTrackProposal(YouTubeLinks.TrackPath("BBBBBBBBBBB"), "Fetched", "", 1, 1, 1000), new MusicTrackProposal(YouTubeLinks.TrackPath("CCCCCCCCCCC"), "Online", "", 1, 2, 1000)],
                null, null, null, null), MusicKind.Album);
            _database.Music.SetTrackPath(_database.Music.Tracks(streamedAlbum)[0].Id, fetched);
            await Tab("MusicPlaylists");
            await Press("MusicCard1");
            Require(Find<Label>("MusicTitle").Text == T("Descargadas", "Downloaded") && Songs() == 1
                && Find<Tree>("MusicTracks").GetRoot().GetChild(0).GetText(1).Contains("Fetched"), "the downloaded playlist lists the downloaded song by itself");
            Find<Tree>("MusicTracks").GrabFocus();
            Find<Tree>("MusicTracks").SetSelected(Find<Tree>("MusicTracks").GetRoot().GetChild(0), 1);
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            Require(Find<Button>("MusicRemoveDownload").Visible, "a downloaded song offers to remove its download");
            await Tap((JoyButton)_controls.Back);
            await Tab("MusicAlbums");
            int streamedCard = FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Where(label => label.Name == "MusicCardTitle").ToList().FindIndex(label => label.Text == "Streamed");
            Require(FindChildrenIn<TextureRect>(Find<Button>($"MusicCard{streamedCard}")).Any(mark => mark.Name == "MusicCardOnline"),
                "an album with streamed songs is marked as online");
            await Press($"MusicCard{streamedCard}");
            Require(Find<Label>("MusicOffline").Text.Contains("1"), "a partly downloaded album says how much plays offline");
            _database.Music.DeleteAlbum(streamedAlbum);

            _music.Play(_database.Music.Tracks(lightsId).Select(track => track.Id).ToArray());
            await Tap(LauncherInput.Button(ShortcutAction.Music));
            var quick = Dialog("MusicQuickMenu");
            Require(FindChildrenIn<Button>(quick).Single(button => button.Name == "MusicToggle").HasFocus(), "the music button opens the quick menu on play/pause");
            await Tap((JoyButton)_controls.Confirm);
            Require(!_music.Playing, "the quick menu pauses the music");
            await Tap((JoyButton)_controls.Back);
            if (Find<Control>("MusicDetail").Visible)
                await Press("MusicBack");
            await Press("MusicBack");
            Require(_interfaceBrowser?.Name == "XmbBrowser", "Back returns from the music section to the XMB");
            // R2: the music section was opened from the menu, so the menu comes back on Music.
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "root" && menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalMusic",
                "leaving the music section reopens the menu on Music");
            FinishMenuClose(_menu!);
            await Frame();
            // R1: switching interface keeps the same player and album playing; nothing is reloaded or duplicated.
            _music.Toggle();
            var player = _music;
            var playingAlbum = _music.Album?.Id;
            Require(_music.Playing && playingAlbum is not null, "the music resumes before switching interface");
            // 2026-12-23: no interface has a mini player; the music shortcut opens the quick menu over it, on the same player.
            var heardTrack = _music.Track;
            var selection = GetViewport().GuiGetFocusOwner();
            await Tap(LauncherInput.Button(ShortcutAction.Music));
            Require(FindChild("GridMusicToggle", true, false) is Button { } over && over.HasFocus() && _windowLayer.Count == 0, "the music shortcut opens the music panel over an interface");
            await Tap((JoyButton)_controls.Confirm);
            Require(!_music.Playing && _music == player, "the panel pauses the same player");
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Playing && _music.Track == heardTrack, "and resumes it at the same song");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(GetViewport().GuiGetFocusOwner() == selection && _menu is null, "Back returns to the interface's selection");
            // The short song of the test does not end in the middle of these checks.
            _music.SetRepeat(MusicRepeat.All);
            foreach (var type in Enum.GetValues<LauncherInterface>().Where(each => each != LauncherInterface.All))
            {
                ShowInterface(profile, type);
                await Frame();
                await Frame();
                Require(_music == player && _music.Playing && _music.Album?.Id == playingAlbum && _interface?.Type == type,
                    $"switching to {type} keeps the music playing");
                Require(FindChild("MiniPlayer", true, false) is null && (type == LauncherInterface.Xmb || HintText.Contains(T("Música", "Music"))), $"{type} has no mini player and its hints offer the music");
                // A first-use tutorial left for later stays pending for its own check.
                foreach (var tutorial in AllPopups().Where(panel => panel.Visible))
                    tutorial.Hide();
                EndTutorial(completed: false);
                await Frame();
                // 2026-12-23: over the Grid (and since 2026-12-25 over every interface) the music shortcut opens its own panel, with the music library one button away.
                Control? Part(string name) => FindChild(name, true, false) as Control;
                var chosen = GetViewport().GuiGetFocusOwner();
                async Task OpenPanel()
                {
                    await Tap(LauncherInput.Button(ShortcutAction.Music));
                    await Frame();
                    Require(Part("GridMusicPlayer") is not null && Part("GridMusicToggle")!.HasFocus() && _windowLayer.Count == 0, "the music shortcut opens the Grid's music panel at play or pause");
                }
                await OpenPanel();
                // Not in the instant between two songs, that here comes every two seconds.
                _music.Seek(0);
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                Require(!_music.Playing && Part("GridMusicToggle")!.HasFocus(), $"the panel pauses and keeps its button selected (playing {_music.Playing}, loading {_music.Loading}, focus {GetViewport().GuiGetFocusOwner()?.Name}, track {_music.Track?.Title})");
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
                Require(_music.Playing, "and resumes");
                for (int step = 0; step < 60 && !Part("GridMusicLibrary")!.HasFocus(); step++)
                    await Tap(JoyButton.DpadDown);
                Require(Part("GridMusicLibrary")!.HasFocus(), "going down reaches the library button");
                await Tap(LauncherInput.Button(ShortcutAction.Music));
                await Frame();
                Require(Part("GridMusicPlayer") is null && GetViewport().GuiGetFocusOwner() == chosen, "the shortcut closes the panel and returns to the game");
                await OpenPanel();
                for (int at = 1; at < 3; at++)
                {
                    // LB and RB, or Q and E, go along the tabs.
                    if (at == 1)
                        await Tap(JoyButton.RightShoulder);
                    else
                        await PressKey(Key.E);
                    await Frame();
                    Require(Part("GridMusicLibrary") is not null && Part("GridMusicBody")!.GetChildCount() > 0, $"tab {at} of the panel has content and the library button");
                }
                await Tap((JoyButton)_controls.Back);
                await Frame();
                Require(Part("GridMusicPlayer") is null && GetViewport().GuiGetFocusOwner() == chosen && _music.Playing, "Back closes the panel and the music goes on");
                await OpenPanel();
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Frame();
                Require(_interfaceBrowser?.Name == "MusicBrowser" && Part("GridMusicPlayer") is null, "the options shortcut opens the music library from the panel");
                _back!();
                await Frame();
                await Frame();
                Require(_interface?.Type == type && _music.Playing, $"Back from the library returns to {type} (at {_interface?.Type}, playing {_music.Playing}, active {_music.Active}, {_music.PositionMs}/{_music.LengthMs} ms)");
            }
            _music.SetRepeat(MusicRepeat.Off);
            _music.Stop();
        }

        // 2026-12-12: the dimming and blur never stay without a window over the interface.
        async Task CheckStrayBackdrop()
        {
            var profile = _store.GetActiveProfile()!;
            ShowGrid(profile);
            await Frame();
            // A window that leaves with its screen (freed while visible, never hidden) takes the backdrop with it.
            var stray = new AcceptDialog { Name = "StrayWindow", DialogText = "stray" };
            _interfaceBrowser!.AddChild(stray);
            stray.PopupCentered();
            await Frame();
            Require(_backdropShown && _windowLayer.Count == 1, "a window over the interface dims and blurs it");
            stray.GetParent().RemoveChild(stray);
            stray.QueueFree();
            await Frame();
            await Frame();
            Require(!_backdropShown && _windowLayer.Count == 0 && _hintLayer!.Layer == 5,
                "a window freed with its screen does not leave the interface dimmed and blurred");
            // The side menu fades the backdrop as it closes; nothing brings it back while it slides away.
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is { Closing: false } && _backdropShown, "the menu dims the interface");
            CloseUniversalMenu();
            UpdateBackdrop();
            await Frame();
            Require(!_backdropShown, "the closing menu does not bring the backdrop back");
            await Until(() => _menu is null, "the menu closes");
            await Frame();
            Require(!_backdropShown && _windowLayer.Count == 0, "no backdrop after the menu closed");
        }

        async Task CheckXmbMusic()
        {
            var profile = _store.GetActiveProfile()!;
            _music.SetRepeat(MusicRepeat.All);
            ShowXmb(profile, XmbSoundtracksKey);
            await Frame();
            var browser = _interfaceBrowser!;
            Label Text(string name) => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == name);
            Control Named(string name) => FindChildrenIn<Control>(_interfaceBrowser!).Single(node => node.Name == name);
            var surface = Named("XmbNavigation");
            var quest = _database.Music.Albums(MusicSection.Soundtracks).Single();
            Require(surface.HasFocus() && Text("XmbSelectedTitle").Text == quest.Title && Text("XmbCategoryName").Text == T("Bandas sonoras", "Soundtracks")
                && ((TextureRect)Named("XmbArt")).Visible, "the XMB lists the soundtracks with the album cover");
            var timer = FindChildrenIn<Godot.Timer>(browser).Single(node => node.Name == "XmbPresentationDelay");
            timer.Stop();
            timer.EmitSignal(Godot.Timer.SignalName.Timeout);
            await Frame();
            Require(Named("XmbPresentation").Visible && FindChildrenIn<Node3D>(browser).Any(node => node.Name == "XmbVinyl"),
                "after three seconds the album presents its sleeve and record");

            // Confirm opens the album; Confirm on a song plays it with the visualizer behind the menu.
            await Tap((JoyButton)_controls.Confirm);
            Require(Text("XmbSelectedTitle").Text == "Opening" && Text("XmbCategoryName").Text == quest.Title, "Confirm opens the album's songs under its name");
            await Tap(JoyButton.DpadDown);
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Playing && _music.Track?.Title == "Field" && _music.Album?.Id == quest.Id, "Confirm on a song plays the album from it");
            await Frame();
            var visualizer = (ColorRect)Named("XmbVisualizer");
            var inset = Named("XmbLayer").GetParent<Control>();
            var player = Named("XmbMusicPlayer");
            Require(visualizer.Visible, "the visualizer shows behind the player");
            // R10: the PS3 player: the menu steps aside and the song's details float over the visualizer, without a panel.
            Require(player.Visible && !inset.Visible && Text("XmbPlayerTitle").Text == "Field" && Text("XmbPlayerAlbum").Text.StartsWith(quest.Title)
                && !FindChildrenIn<PanelContainer>(player).Any() && Text("XmbPlayerVisualizer").Text.Contains(VisualizerName(_database.Music.GetPreferences(profile.Id).Visualizer)),
                "choosing a song opens the PS3 player over the visualizer, with the song, its album and the visualizer's name");
            // The visualizers follow the music bus: the 440 Hz fixture tone rises above the other bands.
            float[] heard = [];
            for (int wait = 0; wait < 40 && (heard.Length == 0 || heard.Max() < 0.2f); wait++)
            {
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
                heard = _music.Spectrum();
            }
            int tone = Enumerable.Range(0, heard.Length).MaxBy(band => heard[band]);
            GD.Print($"Music spectrum peak band {tone}: {heard[tone]:0.00}, quietest {heard.Min():0.00}");
            Require(heard.Max() >= 0.2f && heard.Max() - heard.Min() > 0.15f, "the spectrum of the playing music reaches the visualizers");
            var start = _database.Music.GetPreferences(profile.Id).Visualizer;
            int modes = Enum.GetValues<MusicVisualizer>().Length;
            Require(modes >= 8, "the XMB has its PS3 visualizers and the 2000s-style ones");
            await Tap(JoyButton.RightShoulder);
            var next = (MusicVisualizer)(((int)start + 1) % modes);
            Require(_database.Music.GetPreferences(profile.Id).Visualizer == next && Text("XmbPlayerVisualizer").Text.Contains(VisualizerName(next)),
                "RB changes the visualizer from the player, saves it and names it");
            foreach (var mode in Enum.GetValues<MusicVisualizer>())
            {
                // Every visualizer draws; the capture lets a desktop run review them.
                ((ShaderMaterial)visualizer.Material).SetShaderParameter("mode", (int)mode);
                await Frame();
                await Capture($"xmb-visualizer-{mode.ToString().ToLowerInvariant()}");
            }
            await Tap(JoyButton.LeftShoulder);
            Require(_database.Music.GetPreferences(profile.Id).Visualizer == start, "LB changes the visualizer back");

            // The player's controls: Confirm pauses and resumes, left and right change the song; the visualizer stays.
            await Tap((JoyButton)_controls.Confirm);
            Require(!_music.Playing && player.Visible && visualizer.Visible && HintText.Contains(T("Reproducir", "Play")),
                "Confirm pauses the song and the player stays over the visualizer");
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Playing, "Confirm resumes the song");
            await Tap(JoyButton.DpadRight);
            await Until(() => _music.Track?.Title == "Opening" && Text("XmbPlayerTitle").Text == "Opening", "right plays the next song (repeat all) in the player");
            await Tap(JoyButton.DpadLeft);
            await Until(() => _music.Track?.Title == "Field", "left goes back to the previous song");
            // The mouse uses the same controls.
            FindChildrenIn<Button>(player).Single(button => button.Name == "XmbPlayerToggle").EmitSignal(BaseButton.SignalName.Pressed);
            Require(!_music.Playing, "the player's pause button pauses with the mouse");
            FindChildrenIn<Button>(player).Single(button => button.Name == "XmbPlayerToggle").EmitSignal(BaseButton.SignalName.Pressed);
            Require(_music.Playing && surface.HasFocus(), "and resumes, leaving the focus on the XMB");
            // Back closes the player and brings the menu back; the music goes on.
            await Tap((JoyButton)_controls.Back);
            Require(!player.Visible && !visualizer.Visible && inset.Visible && _music.Playing && Text("XmbSelectedTitle").Text == "Field",
                $"Back closes the player, the menu returns and the music goes on ({player.Visible} {inset.Visible} {_music.Playing} {Text("XmbSelectedTitle").Text})");
            // The player can also be asked for; Up or Down closes it as well.
            await XmbOption("Reproductor de música", "Music player");
            Require(player.Visible && !inset.Visible, "the music player opens on request");
            // 2026-12-23: X opens the queue over the visualizer and Y the eight visualizers with their preview.
            await Tap(JoyButton.X);
            Require(FindChildrenIn<Control>(player).Any(node => node.Name == "XmbPlayerQueue") && HintText.Contains(T("Saltar a esta", "Jump to this")), "X opens the queue");
            await Tap(JoyButton.X);
            Require(!FindChildrenIn<Control>(player).Any(node => node.Name == "XmbPlayerQueue"), "X closes the queue");
            await Tap(JoyButton.Y);
            Require(FindChildrenIn<Control>(player).Count(node => node.Name.ToString().StartsWith("XmbVisualizerPreview", StringComparison.Ordinal)) == modes, "Y shows every visualizer with its preview");
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Music.GetPreferences(profile.Id).Visualizer == next && player.Visible, "choosing a preview changes the visualizer and returns to the player");
            await Tap(JoyButton.LeftShoulder);
            Require(_database.Music.GetPreferences(profile.Id).Visualizer == start, "LB goes back to the first visualizer");
            await Tap(JoyButton.DpadDown);
            Require(!player.Visible && inset.Visible, "Down closes the player");

            // Back leaves the album first; the record can be inspected from the album list.
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser?.Name == "XmbBrowser" && Text("XmbSelectedTitle").Text == quest.Title, "Back returns from the songs to the album");
            await Tap(JoyButton.X);
            Require(GetChildren().OfType<Control>().Any(child => child.Name == "VinylInspection" && !child.IsQueuedForDeletion()), "the XMB inspects the album's record");
            await Tap((JoyButton)_controls.Back);
            await XmbOption("Preferencias de música…", "Music preferences…");
            var preferences = Dialog("MusicPreferences");
            FindChildrenIn<Button>(preferences).Single(box => box.Name == "MusicAutoVisualizer").ButtonPressed = true;
            await Apply(preferences);
            Require(_database.Music.GetPreferences(profile.Id).AutoVisualizer, "the automatic visualizer change is saved");
            _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { AutoVisualizer = false });
            // A window opened from the options returns to their line; Back closes them.
            Require(XmbSideMenu() is not null, "the preferences return to the options");
            await Tap((JoyButton)_controls.Back);
            await Until(() => XmbSideMenu() is null && surface.HasFocus(), "Back closes the options");
            // Back again leaves the soundtracks for the folders; Playlists has the automatic ones first.
            await Tap((JoyButton)_controls.Back);
            Require(Text("XmbSelectedTitle").Text == T("Bandas sonoras", "Soundtracks") && Text("XmbSelectedPlatform").Text == T("1 álbum · 2 canciones", "1 album · 2 songs"),
                "Back returns to the Music folders");
            await Tap(JoyButton.DpadDown);
            Require(Text("XmbSelectedTitle").Text == T("Álbumes", "Albums"), "albums are a folder of the Music category");
            await Tap(JoyButton.DpadDown);
            Require(Text("XmbSelectedTitle").Text == "Playlists", "playlists are a folder of the Music category");
            var field = _database.Music.Tracks(quest.Id).Single(track => track.Title == "Field");
            _database.Music.SetFavoriteTrack(profile.Id, field.Id, true);
            await Tap((JoyButton)_controls.Confirm);
            Require(Text("XmbSelectedTitle").Text == T("Canciones favoritas", "Favourite songs") && Text("XmbSelectedPlatform").Text == T("1 canción", "1 song"),
                "the playlists start on the favourite songs");
            await Tap(JoyButton.DpadDown);
            Require(Text("XmbSelectedTitle").Text == T("Descargadas", "Downloaded"), "the downloaded songs follow");
            await Tap(JoyButton.DpadUp);
            await Tap((JoyButton)_controls.Confirm);
            Require(Text("XmbSelectedTitle").Text == "Field" && Text("XmbCategoryName").Text == T("Canciones favoritas", "Favourite songs")
                && ((TextureRect)Named("XmbArt")).Visible == (quest.Cover is not null || quest.Cd is not null),
                "a playlist opens on its songs, each with its album's cover");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            Require(Text("XmbSelectedTitle").Text == "Playlists", "Back walks up the folders");
            _database.Music.SetFavoriteTrack(profile.Id, field.Id, false);
            _music.Stop();
            await Frame();
            Require(!visualizer.Visible && !player.Visible, "the player and the visualizer leave when the music stops");
        }

        // YouTube without the network: a fake tool answers like yt-dlp, streams a local tone and "downloads" by copying it.
        async Task CheckYouTubeMusic()
        {
            var profile = _store.GetActiveProfile()!;
            string tone = Path.Combine(_dataDirectory, "MusicFixture", "youtube-tone.wav");
            WriteTone(tone, 2);
            var fake = new SmokeYouTube(tone, MusicCover(Colors.Teal).SavePngToBuffer());
            YouTubeBackendOverride = fake;
            ShowXmb(profile);
            await Frame();
            // Music opens the music library directly (2026-12-12: no Music page in the menu).
            await OpenUniversal("UniversalMusic");
            Require(_interfaceBrowser?.Name == "MusicBrowser" && _menu is null, "Music in the universal menu opens the music library directly");
            T2 Find<T2>(string name) where T2 : Node => FindChildrenIn<T2>(_interfaceBrowser!).Single(node => node.Name == name);
            async Task Press(string name)
            {
                Reveal(Find<Button>(name)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            async Task Until(Func<bool> condition)
            {
                for (int wait = 0; wait < 200 && !condition(); wait++)
                    await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            }

            await Press("MusicImport");
            var import = Dialog("MusicImportDialog");
            Require(FindChildrenIn<Button>(import).Count(button => button.Name.ToString().StartsWith("MusicImportTab", StringComparison.Ordinal)) == 4
                && !FindChildrenIn<Button>(import).Single(button => button.Name == "MusicYouTubeInstall").Visible, "one window has the four ways to import");
            FindChildrenIn<Button>(import).Single(button => button.Name == "MusicImportTabLink").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var dialog = import;
            var link = FindChildrenIn<LineEdit>(dialog).Single(field => field.Name == "MusicYouTubeLink");
            Require(link.HasFocus(), "a link can still be pasted");
            link.Text = "https://example.com/not-youtube";
            await Apply(dialog);
            Require(FindChildrenIn<Label>(dialog).Single(label => label.Name == "MusicImportStatus").Text.Length > 0 && dialog.Visible,
                "a link that is not from YouTube is explained and the dialog stays");
            link.Text = "https://music.youtube.com/playlist?list=OLAK5uy_smokeplaylist01";
            await Apply(dialog);
            await Until(() => AllPopups().Any(panel => panel.Name == "MusicClassify" && panel.Visible));
            var classify = Dialog("MusicClassify");
            var kind = FindChildrenIn<PrismChoice>(classify).Single();
            Require(kind.GetItemText(kind.Selected) == MusicKindShort(MusicKind.OtherMedia)
                && FindChildrenIn<Label>(classify).Single(label => label.Name == "MusicClassifyTitle0").Text.StartsWith("Starfall Original Soundtrack"),
                "a YouTube album also needs its classification, starting on the suggestion");
            Classify(kind, MusicKind.Game);
            await Apply(classify);
            var album = _database.Music.Albums(MusicSection.Soundtracks).Single(item => item.Title == "Starfall Original Soundtrack");
            Require(album is { Artist: "Nova Composer", TrackCount: 2, Cover: not null }
                && _database.Music.Tracks(album.Id).All(track => YouTubeLinks.IsStream(track.Path)), "the playlist is stored as streamed songs with its cover");

            int index = FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Where(label => label.Name == "MusicCardTitle").ToList()
                .FindIndex(label => label.Text.StartsWith("Starfall"));
            Require(FindChildrenIn<TextureRect>(Find<Button>($"MusicCard{index}")).Any(mark => mark.Name == "MusicCardOnline"), "a streamed album is marked as online");
            await Press($"MusicCard{index}");
            var tracks = Find<Tree>("MusicTracks");
            async Task More(string name)
            {
                await Press("MusicMore");
                await Press(name);
            }
            async Task OfSong(string name)
            {
                tracks.GrabFocus();
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Press(name);
            }
            void SelectSong(int index)
            {
                tracks.GrabFocus();
                tracks.SetSelected(tracks.GetRoot().GetChild(index), 1);
            }
            SelectSong(0);
            Require(tracks.GetRoot().GetChild(0).GetTooltipText(4).Contains("YouTube") && Find<Button>("MusicDownload").Visible,
                "streamed songs are marked and can be downloaded by album or by song");

            // Hidden playback: no player is shown; the song plays through the launcher and feeds the visualizers.
            await Press("MusicPlay");
            await Until(() => _music.Playing);
            Require(_music.Playing && !_music.Loading && _music.Track?.Title == "Starfall Overture" && fake.Resolved == 1,
                "a streamed song is located and plays without a visible player");

            SelectSong(1);
            await OfSong("MusicDownloadTrack");
            var second = _database.Music.Tracks(album.Id)[1];
            await Until(() => !YouTubeLinks.IsStream(_database.Music.Track(second.Id)!.Path));
            string saved = _database.Music.Track(second.Id)!.Path;
            Require(File.Exists(saved) && saved.StartsWith(Path.Combine(_dataDirectory, "music-downloads")), "a song is downloaded and then plays from its file");
            await Until(() => !Find<Button>("MusicDownloadTrack").Visible);
            Require(!Find<Button>("MusicDownloadTrack").Visible && _database.Music.TrackSource(second.Id) is not null, "a downloaded song no longer offers its download");
            await More("MusicDownload");
            await Until(() => _database.Music.Tracks(album.Id).All(track => !YouTubeLinks.IsStream(track.Path)));
            await Until(() => !Find<Button>("MusicDownload").Visible);
            Require(_database.Music.Tracks(album.Id).All(track => File.Exists(track.Path)) && fake.Downloads == 2 && !Find<Button>("MusicDownload").Visible,
                "the album download saves the remaining songs for offline listening");
            Require(Find<Label>("MusicStatus").Text.Length > 0, "the download reports its result");
            // R8: the downloaded songs gather in the automatic playlist; removing a download takes the song out of it.
            Require(_database.Music.DownloadedTracks().Count(track => track.AlbumId == album.Id) == 2, "both downloaded songs are in the automatic playlist");
            string first = _database.Music.Tracks(album.Id)[0].Path;
            SelectSong(0);
            await OfSong("MusicRemoveDownload");
            await Apply(Dialog("MusicRemoveDownloadConfirm"));
            Require(YouTubeLinks.IsStream(_database.Music.Tracks(album.Id)[0].Path) && !File.Exists(first)
                && _database.Music.DownloadedTracks().Count(track => track.AlbumId == album.Id) == 1,
                "removing a download deletes its file, streams the song again and takes it out of the downloaded playlist");

            _music.Stop();
            _database.Music.DeleteAlbum(album.Id);
            YouTubeBackendOverride = null;
            if (Find<Control>("MusicDetail").Visible)
                await Press("MusicBack");
            await Press("MusicBack");
            // R2: the music section was opened from the menu, which comes back on Music over the XMB.
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "root" && _interface?.Type == LauncherInterface.Xmb);
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is null && _windowLayer.Count == 0);
            Require(_interface?.Type == LauncherInterface.Xmb && _menu is null && _windowLayer.Count == 0, "leaving the music section returns to the XMB, and Back closes the menu over it");
        }

        // Soundtracks of a game: the details of every interface lead to the search; results are previewed, chosen,
        // confirmed, classified and associated. The fake answers like yt-dlp, so no network is needed.
        async Task CheckGameSoundtracks()
        {
            var profile = _store.GetActiveProfile()!;
            string tone = Path.Combine(_dataDirectory, "MusicFixture", "youtube-tone.wav");
            Directory.CreateDirectory(Path.GetDirectoryName(tone)!);
            if (!File.Exists(tone))
                WriteTone(tone, 3);
            var fake = new SmokeYouTube(tone, MusicCover(Colors.Purple).SavePngToBuffer());
            YouTubeBackendOverride = fake;
            SoundtrackSearchOverride = new SoundtrackSearch([new YouTubeSoundtrackProvider(fake)]);
            int albumsBefore = _database.Music.Albums().Count;
            async Task Until(Func<bool> condition)
            {
                for (int wait = 0; wait < 200 && !condition(); wait++)
                    await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            }
            T2 Find<T2>(string name) where T2 : Node => FindChildrenIn<T2>(SmokeScreen).Single(node => node.Name == name);
            async Task Press(string name)
            {
                Reveal(Find<Button>(name)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }

            int Results() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("SoundtrackResult", StringComparison.Ordinal) && !button.IsQueuedForDeletion());
            Button Result(int index) => Find<Button>($"SoundtrackResult{index}");
            int Songs() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("SoundtrackTrack", StringComparison.Ordinal) && !button.IsQueuedForDeletion());
            int Linked() => _interfaceBrowser?.Name != "SoundtracksScreen" || _windowLayer.Count > 0 ? -1
                : FindChildrenIn<PrismCard>(SmokeScreen).Count(card => card.Name.ToString().StartsWith("SoundtrackAlbum", StringComparison.Ordinal));

            // Every interface's details offer the soundtracks.
            ShowGrid(profile);
            await Frame();
            await OpenInterfaceDetails();
            Require(FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == "GameSoundtracks"), "the Grid game details offer its soundtracks");
            string title = FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "DetailsTitle").Text;
            var game = _library.ListAll(profile.Id).First(entry => entry.Title == title);
            foreach (var (name, show) in new (string, Action)[] { ("XMB", () => ShowXmb(profile, null, game.Id)), ("Shelf", () => ShowShelf(profile, game.Platform, game.Id)) })
            {
                show();
                await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
                await OpenInterfaceDetails();
                Require(FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == "GameSoundtracks"), $"the {name} game details offer its soundtracks");
            }
            await Press("GameSoundtracks");
            Require(Find<Control>("SoundtracksEmpty").Visible && Find<Button>("SoundtrackSearchOpen").HasFocus(),
                "a game without soundtracks explains how to add one");

            await Press("SoundtrackSearchOpen");
            Require(Find<LineEdit>("SoundtrackQuery").Text.StartsWith(game.Title), "the search starts from the game's title");
            await Until(() => Results() >= 2);
            string official = T("Oficial · ", "Official · ");
            Require(Results() == 2 && Result(0).AccessibilityName.Contains(official) && !Result(1).AccessibilityName.Contains(official),
                "several candidates are listed, the verified official album first");
            Require(_database.Music.Albums().Count == albumsBefore, "searching imports nothing");
            await Until(() => Songs() == 2);
            Require(Songs() == 2 && Find<Control>("SoundtrackSide").TooltipText.Contains("https://www.youtube.com/playlist?list=OLAK5uy_"),
                "the album shows its songs, source and original link");

            // Preview a song, then mark both results.
            Find<Button>("SoundtrackTrack0").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _soundtrackPreview is { Active: true });
            Require(_soundtrackPreview is { Active: true } && !_music.Playing, $"a song can be previewed before importing, without the library player (preview {_soundtrackPreview?.Active}, library {_music.Playing}, {FindChildrenIn<Label>(SmokeScreen).FirstOrDefault(label => label.Name == "SoundtrackStatus")?.Text})");
            await Until(() => Find<Button>("SoundtrackPreview").Text == T("Detener vista previa", "Stop preview"));
            await Press("SoundtrackPreview");
            Require(_soundtrackPreview is { Active: false }, "the preview stops");
            Result(0).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            Require(Result(1).HasFocus(), "Down goes to the next result");
            await Until(() => Songs() == 2);
            await Tap((JoyButton)_controls.Confirm);
            Require(Enumerable.Range(0, 2).All(index => FindChildrenIn<PrismTick>(Result(index)).Single().On) && Find<Button>("SoundtrackImport").Text.Contains("2"),
                "one or more soundtracks are marked with Confirm");

            await Press("SoundtrackImport");
            var confirm = Dialog("SoundtrackImportConfirm");
            await Apply(confirm);
            await Until(() => AllPopups().Any(panel => panel.Name == "MusicClassify" && panel.Visible));
            var classify = Dialog("MusicClassify");
            Require(FindChildrenIn<PrismChoice>(classify).All(kind => kind.GetItemText(kind.Selected) == MusicKindShort(MusicKind.Game)), "a game's soundtracks are proposed as game soundtracks");
            await Apply(classify);
            await Until(() => Linked() == 2);
            var linked = _database.Music.GameAlbums(game.Id);
            Require(linked.Count == 2 && linked.All(album => album.Kind == MusicKind.Game) && Linked() == 2
                && _database.Music.Albums().Count == albumsBefore + 2, "the confirmed soundtracks are imported and associated with the game");

            Require(FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("SoundtrackSong", StringComparison.Ordinal)) == 2, "the album shows its songs");

            // Searching again marks them: they are not imported twice.
            await Press("SoundtrackSearchOpen");
            await Until(() => Results() >= 2);
            Require(Result(0).AccessibilityName.Contains(T("Ya asociada", "Already associated")), "results already in the library are marked");
            Result(0).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(Find<Button>("SoundtrackImport").Disabled && _database.Music.Albums().Count == albumsBefore + 2, "importing a known soundtrack again does not duplicate it");

            // Cancelling a slow search, and a failing search.
            fake.Delay = 1500;
            await Press("SoundtrackSearchButton");
            await Press("SoundtrackSearchButton");
            await Until(() => Find<Label>("SoundtrackStatus").Text.Contains(T("cancelada", "cancelled")));
            Require(Find<Label>("SoundtrackStatus").Text.Contains(T("cancelada", "cancelled")) && Results() == 0, "a search can be cancelled");
            fake.Delay = 0;
            fake.Offline = true;
            await Press("SoundtrackSearchButton");
            await Until(() => Find<Label>("SoundtrackStatus").Text.Contains(T("falló", "failed")));
            Require(Find<Label>("SoundtrackStatus").Text.Contains("getaddrinfo"), $"a connection problem is explained ({Find<Label>("SoundtrackStatus").Text})");
            fake.Offline = false;
            await Tap((JoyButton)_controls.Back);
            await Until(() => Linked() == 2);
            Require(Linked() == 2 && Find<Button>("SoundtrackSearchOpen").HasFocus(), "Back closes the search over the album");

            // Removing an association keeps the album; associating it again from the library restores it.
            Find<Button>("SoundtrackAlbum0").GrabFocus();
            long removed = _database.Music.GameAlbums(game.Id)[0].Id;
            await Press("SoundtrackUnlink");
            await Apply(Dialog("SoundtrackUnlinkConfirm"));
            Require(_database.Music.GameAlbums(game.Id).Count == 1 && _database.Music.Album(removed) is not null, "removing an association keeps the album in the library");
            await Press("SoundtrackLinkExisting");
            var link = Dialog("SoundtrackLinkDialog");
            FindChildrenIn<Button>(link).Single(button => button.Name == $"SoundtrackLibraryAlbum{removed}").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await CheckFinish("SoundtrackLinkApply", $"SoundtrackLibraryAlbum{removed}");
            InWindow<Button>(link, "SoundtrackLinkApply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Linked() == 2);
            Require(_database.Music.GameAlbums(game.Id).Any(album => album.Id == removed), "an album already in the library is associated again");

            // Moving it to another game, chosen by its cover, and back.
            if (_library.ListAll(profile.Id).All(entry => entry.Id == game.Id))
                _library.Import(new GameImport(GameSource.Cloud, "https://example.test/other-soundtrack", "Cloud", Title: "Other soundtrack game"));
            var other = _library.ListAll(profile.Id).First(entry => entry.Id != game.Id);
            Find<Button>("SoundtrackAlbum0").GrabFocus();
            long moved = _database.Music.GameAlbums(game.Id)[0].Id;
            await Press("SoundtrackMove");
            var move = Dialog("SoundtrackMoveDialog");
            Reveal(FindChildrenIn<Button>(move).Single(button => button.Name == $"SoundtrackMoveGame{other.Id}")).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(InWindow<Button>(move, "SoundtrackMoveApply").HasFocus() && InWindow<Button>(move, "SoundtrackMoveApply").Text.Contains(other.Title[..Math.Min(40, other.Title.Length)]), "the button says which game it goes to");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Linked() == 1);
            Require(_database.Music.GameAlbums(other.Id).Any(album => album.Id == moved) && _database.Music.GameAlbums(game.Id).All(album => album.Id != moved), "the album moves to the other game");
            _database.Music.MoveGameLink(other.Id, moved, game.Id);
            await Press("SoundtrackBack");
            Require(FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == "GameSoundtracks"), "Back returns to the game details");

            foreach (var album in _database.Music.GameAlbums(game.Id))
                _database.Music.DeleteAlbum(album.Id);
            YouTubeBackendOverride = null;
            SoundtrackSearchOverride = null;
            ShowXmb(profile);
            await Frame();
        }

        // Import from YouTube: a library game's soundtrack, another game's soundtrack once per console (both versions
        // share a card and the album moves between them), and music for Albums. No network: fakes answer like yt-dlp and Wikidata.
        async Task CheckYouTubeImportChoices()
        {
            var profile = _store.GetActiveProfile()!;
            string tone = Path.Combine(_dataDirectory, "MusicFixture", "youtube-tone.wav");
            var fake = new SmokeYouTube(tone, MusicCover(Colors.Orange).SavePngToBuffer());
            YouTubeBackendOverride = fake;
            SoundtrackSearchOverride = new SoundtrackSearch([new YouTubeSoundtrackProvider(fake)]);
            GameReleaseFinderOverride = new SmokeGameReleases();
            var before = _database.Music.Albums().Select(album => album.Id).ToHashSet();
            MusicAlbum[] Added() => [.. _database.Music.Albums().Where(album => !before.Contains(album.Id)).OrderBy(album => album.Id)];
            async Task Until(Func<bool> condition, int tries = 200)
            {
                for (int wait = 0; wait < tries && !condition(); wait++)
                    await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            }
            T2 Find<T2>(string name) where T2 : Node => FindChildrenIn<T2>(SmokeScreen).Single(node => node.Name == name && !node.IsQueuedForDeletion());
            bool Has<T2>(string name) where T2 : Node => FindChildrenIn<T2>(SmokeScreen).Any(node => node.Name == name && !node.IsQueuedForDeletion());
            async Task Press(string name)
            {
                Reveal(Find<Button>(name)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            async Task Choose(string dialog, string button)
            {
                FindChildrenIn<Button>(Dialog(dialog)).Single(item => item.Name == button).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            async Task OpenYouTube(string option)
            {
                ShowMusic(profile, () => ShowXmb(profile), MusicTab.Albums);
                await Frame();
                await Press("MusicImport");
                await Choose("MusicImportDialog", option);
            }
            async Task Type(LineEdit field, string text)
            {
                field.Text = text;
                field.EmitSignal(LineEdit.SignalName.TextChanged, text);
                await Frame();
            }
            int Results() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("SoundtrackResult", StringComparison.Ordinal) && !button.IsQueuedForDeletion());
            List<PrismLine> Suggestions() => [.. FindChildrenIn<PrismLine>(SmokeScreen).Where(line => line.Name.ToString().StartsWith("SoundtrackGame", StringComparison.Ordinal) && !line.IsQueuedForDeletion())];
            // Imports the selected result once its songs are shown, confirming and classifying it.
            async Task ImportResult(int index, int kinds, int kind)
            {
                await Until(() => Results() >= 2);
                Reveal(Find<Button>($"SoundtrackResult{index}")).GrabFocus();
                int Songs() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("SoundtrackTrack", StringComparison.Ordinal) && !button.IsQueuedForDeletion());
                await Until(() => Songs() == 2);
                Require(Songs() == 2 && Find<Button>("SoundtrackImport").Text == T("Importar", "Import") && !Find<Button>("SoundtrackImport").Disabled,
                    "the selected result shows its songs and is imported without choosing it first");
                await Press("SoundtrackImport");
                await Apply(Dialog("SoundtrackImportConfirm"));
                await Until(() => AllPopups().Any(panel => panel.Name == "MusicClassify" && panel.Visible));
                var classify = Dialog("MusicClassify");
                var option = FindChildrenIn<PrismChoice>(classify).Single();
                Require(option.ItemCount == kinds && option.GetItemText(option.Selected) == MusicKindShort((MusicKind)kind), $"only the destination section's kinds are offered ({option.ItemCount}, {option.Selected})");
                await Apply(classify);
                await Until(() => _interfaceBrowser?.Name == "MusicBrowser" && Has<Control>("MusicDetail") && Find<Control>("MusicDetail").Visible);
            }

            // Back goes to the previous menu instead of leaving the import (instrucción del usuario, 2026-12-14).
            bool Open(string name) => AllPopups().Any(panel => panel.Name == name && panel.Visible && !panel.IsQueuedForDeletion());
            await OpenYouTube("MusicImportTabSoundtrack");
            await Choose("MusicImportDialog", "MusicYouTubeOtherGame");
            await Until(() => Has<LineEdit>("SoundtrackGameQuery"));
            Require(Has<LineEdit>("SoundtrackGameQuery"), "the soundtrack game list opens");
            _back!();
            await Until(() => Open("MusicImportDialog"));
            Require(Open("MusicImportDialog") && FindChildrenIn<Button>(Dialog("MusicImportDialog")).Single(button => button.Name == "MusicYouTubeOtherGame").IsVisibleInTree()
                && _interfaceBrowser?.Name == "MusicBrowser", "Back from the game list reopens the import on the soundtracks, over the music");
            // The mouse over a button shows its tooltip without dimming the screen nor taking the window's place.
            var youtubeMenu = Dialog("MusicImportDialog");
            var hovered = FindChildrenIn<Button>(youtubeMenu).Single(button => button.Name == "MusicImportTabSoundtrack");
            var spot = hovered.GetGlobalRect().GetCenter() + new Vector2(youtubeMenu.Position.X, youtubeMenu.Position.Y);
            for (int step = 0; step < 3; step++)
            {
                Input.ParseInputEvent(new InputEventMouseMotion { Position = spot + new Vector2(step, 0), GlobalPosition = spot + new Vector2(step, 0) });
                await Frame();
            }
            await Until(() => AllPopups().Any(panel => IsTooltip(panel) && panel.Visible), 60);
            Require(AllPopups().Any(panel => IsTooltip(panel) && panel.Visible), "the mouse over a button shows its tooltip");
            Require(_windowLayer.Active == youtubeMenu, "a tooltip is not a window: the menu stays the active one and nothing new dims the screen");
            Input.ParseInputEvent(new InputEventMouseMotion { Position = Vector2.One, GlobalPosition = Vector2.One });
            await Frame();
            await Choose("MusicImportDialog", "Cancel");
            await Until(() => !Open("MusicImportDialog"));

            // A game of the library: the search starts at once with its name and console.
            await OpenYouTube("MusicImportTabSoundtrack");
            await Choose("MusicImportDialog", "MusicYouTubeFromLibrary");
            await Until(() => Has<Button>("SoundtrackGame0"));
            var all = _library.ListAll(profile.Id);
            var game = all.FirstOrDefault(entry => SoundtrackPlatforms.QueryName(entry.Platform).Length > 0) ?? all.First();
            await Type(Find<LineEdit>("SoundtrackGameQuery"), game.Title);
            var covers = FindChildrenIn<PrismCard>(SmokeScreen).Where(tile => int.TryParse(tile.Name.ToString().Replace("SoundtrackGame", ""), out _) && !tile.IsQueuedForDeletion()).ToList();
            // Two games can share a title: the search goes on with the first one shown.
            game = all.OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(entry => entry.Platform, StringComparer.CurrentCultureIgnoreCase)
                .First(entry => SoundtrackQueries.Normalize(entry.Title + " " + entry.Platform).Contains(SoundtrackQueries.Normalize(game.Title), StringComparison.Ordinal));
            Require(covers.Count > 0 && covers[0].AccessibilityName == game.Title && (covers.Count < all.Count || all.Count == 1), "the library games are shown by their covers and filtered while typing");
            covers[0].GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Results() >= 2);
            Require(Find<Button>("SoundtrackUsePlatform").Visible == SoundtrackPlatforms.QueryName(game.Platform).Length > 0,
                "the game's console is part of the search when soundtracks are named after it");
            await ImportResult(0, 5, (int)MusicKind.Game);
            var fromLibrary = Added().Single();
            Require(fromLibrary.GameTitle == game.Title && fromLibrary.GamePlatform == (game.Platform.Trim().Length > 0 ? game.Platform.Trim() : null)
                && _database.Music.GameAlbums(game.Id).Any(album => album.Id == fromLibrary.Id) && Find<Label>("MusicTitle").Text == fromLibrary.Title
                && Find<Button>("MusicSoundtracks").ButtonPressed,
                "a library game's soundtrack is associated with it, remembers its console and opens in Soundtracks");
            _database.Music.DeleteAlbum(fromLibrary.Id);

            // A game not in the library: suggestions once per console; each version's soundtrack joins one card.
            foreach (var (release, result) in new[] { (0, 0), (1, 1) })
            {
                await OpenYouTube("MusicImportTabSoundtrack");
                await Choose("MusicImportDialog", "MusicYouTubeOtherGame");
                await Until(() => Has<LineEdit>("SoundtrackGameQuery"));
                await Type(Find<LineEdit>("SoundtrackGameQuery"), "smoke");
                await Until(() => Suggestions().Count == 2);
                Require(Suggestions().Select(line => line.AccessibilityName).SequenceEqual(["Smoke Quest, PlayStation 2 · 2004", "Smoke Quest, Game Boy · 2005"]),
                    "a game is suggested while typing, once per console");
                Suggestions()[release].GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => Results() >= 2);
                await ImportResult(result, 5, (int)MusicKind.Game);
            }
            var versions = Added();
            Require(versions.Length == 2 && versions.All(album => album.GameTitle == "Smoke Quest")
                && versions.Select(album => album.GamePlatform).SequenceEqual(["PlayStation 2", "Game Boy"]), "each version remembers the game and its console");
            // 2026-12-18: the other versions are a tab of the album's page.
            Require(Find<Button>("MusicTabVersions").Visible, "an album with other versions shows the Versions tab");
            await Press("MusicTabVersions");
            Require(Find<Control>("MusicVersions").Visible && Find<Label>("MusicTitle").Text == versions[1].Title
                && FindChildrenIn<Button>(Find<Control>("MusicVersions")).Count() == 2, "the album shows the game's other version");
            await Press("MusicVersion0");
            Require(Find<Label>("MusicTitle").Text == versions[0].Title && Find<Label>("MusicKind").Text.Contains("PlayStation 2") && Find<Button>("MusicVersion0").HasFocus(),
                "the album moves to the other console's version");
            await Tap((JoyButton)_controls.Back);
            await Until(() => !Find<Control>("MusicDetail").Visible);
            var titles = FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Where(label => label.Name == "MusicCardTitle").Select(label => label.Text).ToList();
            var subtitles = FindChildrenIn<Label>(Find<GridContainer>("MusicGrid")).Where(label => label.Name == "MusicCardArtist").Select(label => label.Text).ToList();
            int card = titles.IndexOf("Smoke Quest");
            Require(titles.Count(title => title == "Smoke Quest") == 1 && card >= 0 && subtitles[card].Contains("PlayStation 2, Game Boy"),
                "both versions share one card in Soundtracks");
            foreach (var album in versions)
                _database.Music.DeleteAlbum(album.Id);

            // A film's soundtrack (instrucción del usuario, 2026-12-14): the kind of work is chosen first; it is proposed as a film's.
            await OpenYouTube("MusicImportTabSoundtrack");
            await Choose("MusicImportDialog", "MusicYouTubeOtherGame");
            await Until(() => Has<LineEdit>("SoundtrackGameQuery"));
            Require(Find<Control>("SoundtrackGameEmpty").Visible && !Find<Control>("SoundtrackGames").IsVisibleInTree()
                && FindChildrenIn<Button>(Find<Control>("SoundtrackWorkKinds")).Count() == 5 && Find<Button>("SoundtrackWorkGame").ButtonPressed,
                "the external soundtrack offers five kinds of work and waits for a title with a message");
            await Press("SoundtrackWorkMovie");
            Require(Find<Button>("SoundtrackWorkMovie").ButtonPressed && !Find<Button>("SoundtrackWorkGame").ButtonPressed
                && Find<LineEdit>("SoundtrackGameQuery").PlaceholderText == T("Título de la película", "Film title"), "choosing Film changes the hint");
            await Type(Find<LineEdit>("SoundtrackGameQuery"), "smoke");
            await Until(() => Suggestions().Count == 1);
            Require(Suggestions().Single() is { AccessibilityName: "Smoke Movie, 1999" } film0 && film0.IsVisibleInTree(), "a film is suggested once, with its year and no console");
            Suggestions()[0].GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Results() >= 2);
            Require(!Has<Button>("SoundtrackUsePlatform"), "a film has no console to take into account");
            await ImportResult(0, 5, (int)MusicKind.Movie);
            var film = Added().Single();
            Require(film.GameTitle == "Smoke Movie" && film.GamePlatform is null && film.Section == MusicSection.Soundtracks, "the film's soundtrack remembers the film");
            _database.Music.DeleteAlbum(film.Id);

            // Music: a search box for songs, albums or artists; what is imported goes to Albums.
            await OpenYouTube("MusicImportTabMusic");
            await Until(() => Has<LineEdit>("SoundtrackQuery"));
            var query = Find<LineEdit>("SoundtrackQuery");
            Require(query.Text.Length == 0 && query.HasFocus() && Results() == 0 && !Has<Button>("SoundtrackUsePlatform"),
                "the music search waits for what to look for");
            query.Text = "Smoke Composer";
            await Press("SoundtrackSearchButton");
            await ImportResult(0, 5, (int)MusicKind.Album);
            var music = Added().Single();
            Require(music.Section == MusicSection.Albums && music.GameTitle is null && Find<Button>("MusicAlbums").ButtonPressed,
                "music found by name is imported into Albums");
            _database.Music.DeleteAlbum(music.Id);

            YouTubeBackendOverride = null;
            SoundtrackSearchOverride = null;
            GameReleaseFinderOverride = null;
            ShowXmb(profile);
            await Frame();
        }

        async Task CheckCommunityPackages()
        {
            var profile = _store.GetActiveProfile()!;
            T2 In<T2>(string dialog, string name) where T2 : Node => FindChildrenIn<T2>(Dialog(dialog)).Single(node => node.Name == name);
            async Task Press(string dialog, string button)
            {
                In<Button>(dialog, button).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            Node3D? Part(string name) => FindChildrenIn<Node3D>(_interfaceBrowser!).FirstOrDefault(node => node.Name == name);

            // Suspended by the user in the redesign (R0): nothing installs on start, nothing is offered and no screen opens.
            Require(!LauncherFeatures.CommunityContent && _database.Packages.Get(OfficialPackageId) is null,
                "suspended community content does not install the official package on start");
            Require(PlaceablePackageResources().Count == 0 && LoadPackageModel("tv") is null && PackageTemplate("virtual-case") is null,
                "suspended community content offers and uses no package resources");
            ShowPackages(profile, null);
            ShowWidgetEditor(profile, null);
            await Frame();
            Require(!AllPopups().Any(panel => (panel.Name == "Packages" || panel.Name == "WidgetEditor") && panel.Visible),
                "the suspended community screens do not open");
            // Its preserved code is still checked with the switch on, and the switch goes back off at the end.
            LauncherFeatures.CommunityContent = true;

            // The portable build installed its official package on start before R0; the check installs it through the dialog.
            if (_database.Packages.Get(OfficialPackageId) is not null)
                _database.Packages.Uninstall(OfficialPackageId);
            string official = Path.Combine(_dataDirectory, "official" + PackageStore.Extension);
            Require(BuildOfficialPackage(official) && _database.Packages.Inspect(official).Resources.Count == 15,
                "the official package is generated with its models, templates, materials, decorations and widgets");
            string unsafePackage = Path.Combine(_dataDirectory, "unsafe" + PackageStore.Extension);
            using (var stream = File.Create(unsafePackage))
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create))
            {
                using (var entry = new StreamWriter(zip.CreateEntry("manifest.json").Open()))
                    entry.Write("""{"id":"evil.pack","name":"Evil","author":"X","version":"1.0","license":"none","resources":[{"type":"decoration","file":"../evil.png"}]}""");
                using (var entry = zip.CreateEntry("../evil.png").Open())
                    entry.Write([0x89, 0x50, 0x4E, 0x47]);
            }

            // Install from the universal menu: an unsafe package is refused, the official one is checked and installed.
            ShowGrid(profile);
            await Frame();
            ShowUniversalMenu(profile, null);
            await Frame();
            await Press("UniversalMenu", "UniversalPackages");
            Require(Dialog("Packages").Visible, "community content opens from the universal menu");
            await Press("Packages", "PackageInstall");
            In<LineEdit>("PackageInstall", "PackagePath").Text = unsafePackage;
            await Press("PackageInstall", "PackageInspect");
            Require(In<Label>("PackageInstall", "PackageInstallStatus").Text.Contains(T("rechazó", "refused"), StringComparison.Ordinal)
                && In<Button>("PackageInstall", "Apply").Disabled && _database.Packages.Get("evil.pack") is null
                && !File.Exists(Path.Combine(_dataDirectory, "evil.png")), "a package that reaches outside its folder is refused before anything is written");
            In<LineEdit>("PackageInstall", "PackagePath").Text = official;
            await Press("PackageInstall", "PackageInspect");
            Require(!In<Button>("PackageInstall", "Apply").Disabled && In<Button>("PackageInstall", "Apply").HasFocus()
                && In<Label>("PackageInstall", "PackageInstallStatus").Text.Contains("CC0-1.0", StringComparison.Ordinal), "a valid package shows its license before installing");
            await Tap((JoyButton)_controls.Confirm);
            Require(Dialog("Packages").Visible && _database.Packages.Get(OfficialPackageId) is { Enabled: true }
                && In<Label>("Packages", "PackageDetails").Text.Contains(T("Atribución", "Attribution"), StringComparison.Ordinal),
                "the package is installed and its attribution and license are shown");

            // Models and templates: the package television, turntable and virtual case template are chosen.
            await Press("Packages", "PackageChoices");
            foreach (string slot in new[] { "Choice_tv", "Choice_turntable", "Choice_template_virtual-case", "Choice_template_booklet" })
            {
                var option = In<OptionButton>("PackageChoices", slot);
                Require(!option.Disabled && option.ItemCount >= 2, $"{slot} offers the package resources");
                option.Select(1);
            }
            await Apply(Dialog("PackageChoices"));
            Require(_database.Packages.Choices().Count == 4, "the choices are saved");
            ShowShelf(profile);
            await Frame();
            await Frame();
            Require(Part("ShelfTelevisionScreen") is MeshInstance3D { Mesh: not QuadMesh } screen && screen.MaterialOverride is ShaderMaterial
                && Part("ShelfTelevision") is { } tv && tv is not MeshInstance3D, "the shelf television uses the package model with the picture on its Screen mesh");
            Require(Part("ShelfTurntableModel") is not null && Part("ShelfPlatter") is { } platter && platter.GetChildCount() > 0
                && Part("ShelfTonearm") is { } arm && Mathf.IsEqualApprox(arm.Scale.X, 1f), "the turntable uses the package model with its own platter and arm");
            var game = _library.ListAll(profile.Id).First();
            var holder = new Node3D();
            AddChild(holder);
            var virtualCase = _database.PhysicalFormats.Assign(game) with { Format = PhysicalFormats.Find(PhysicalFormats.VirtualCaseKey)!, MediaCount = 0 };
            BuildPhysicalModel(holder, "TemplateCheck", profile, game, virtualCase, _database.Metadata.GetDetails(game.Id));
            Require(FindChildrenIn<MeshInstance3D>(holder).Single(node => node.Name == "CaseBack").MaterialOverride is StandardMaterial3D shell
                && shell.AlbedoColor.IsEqualApprox(Color.FromHtml("#1b2a4a")) == !profile.Settings.Display.HighContrast | profile.Settings.Display.HighContrast,
                "the virtual case takes the package template colours");
            holder.QueueFree();

            // Materials: the walnut of the package goes on the furniture with its texture.
            ShowPackages(profile, null);
            await Frame();
            await Press("Packages", "PackageMaterials");
            In<OptionButton>("PackageMaterials", "MaterialResource").Select(0);
            In<OptionButton>("PackageMaterials", "MaterialTarget").Select(0);
            await Apply(Dialog("PackageMaterials"));
            Require(_database.Shelves.GetPreferences(profile.Id).Furniture is { Material: ShelfMaterial.Wood, Color: "5b3a22", Texture: not null } walnut
                && _database.GridMedia.PathOf(walnut.Texture!) is not null && _interfaceBrowser?.Name == "ShelfBrowser", "a package material is applied to the shelf with its texture");

            // A package widget on the base of the shelf and on the grid, rendered live.
            await EditAction("Decoration", "ShelfEditAddDecoration");
            var add = Dialog("ShelfDecorationEditor");
            var packaged = FindChildrenIn<Button>(add).Where(button => button.Name.ToString().StartsWith("ShelfDecorationPackage", StringComparison.Ordinal)).ToArray();
            Require(packaged.Length == 5, "the shelf offers the package widgets and decorations");
            packaged[0].GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Apply(add);
            var decoration = _database.Shelves.Decorations(profile.Id).Last();
            Require(decoration.Media!.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal)
                && Part($"ShelfDecoration{decoration.Id}") is { } placed && FindChildrenIn<MeshInstance3D>(placed).Single(node => node.Name == "ShelfDecorationImage")
                    .MaterialOverride is ShaderMaterial sticker && sticker.GetShaderParameter("picture").As<Texture2D>() is ViewportTexture,
                "a package widget is placed on the shelf base as a live picture, as a sticker");
            var widgetView = _packageWidgets[decoration.Media].GetChild<Control>(0);
            Require(FindChildrenIn<Label>(widgetView).Any(label => label.Text == DateTime.Now.ToString("t", PlayCulture()) || label.Text.Contains(':')),
                "the widget shows the current time");
            await Tap((JoyButton)_controls.Back);
            await CloseReturned("Decoration", "placing a new decoration returns to the panel");
            _database.Shelves.DeleteDecoration(profile.Id, decoration.Id);

            ShowGrid(profile, 0);
            await Frame();
            await Frame();
            _gridEditing = true;
            ShowGrid(profile, 0);
            await Frame();
            await GridOption("Añadir widget", "Add widget");
            var gridAdd = Dialog("GridWidgetEditor");
            var gridPackage = FindChildrenIn<Button>(gridAdd).SingleOrDefault(button => button.Name == "GridWidgetPackage1");
            Require(gridPackage is not null, "the grid offers the package widgets");
            gridPackage!.EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
            await Apply(gridAdd);
            _gridEditing = false;
            var gridWidget = _database.GridLayouts.Widgets(profile.Id).Single(widget => widget.Media?.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal) == true);
            Require(gridWidget.Media!.EndsWith("player-card.json", StringComparison.Ordinal), "the player card widget is added to the grid");

            // Disabling the package hides its widget and models; enabling brings them back.
            ShowPackages(profile, null, OfficialPackageId);
            await Frame();
            await Press("Packages", "PackageToggle");
            Require(_database.Packages.Get(OfficialPackageId) is { Enabled: false } && LoadGridMedia(gridWidget.Media, true) is null
                && _database.Packages.Chosen("tv") is null, "a disabled package stops providing widgets and models");
            await Press("Packages", "PackageToggle");
            Require(_database.Packages.Get(OfficialPackageId) is { Enabled: true } && LoadGridMedia(gridWidget.Media, true) is not null, "enabling it brings them back");
            _database.GridLayouts.DeleteWidget(profile.Id, gridWidget.Id);

            // The widget editor: a text with a live value is added with the controller, previewed, installed and exported.
            await Press("Packages", "PackageWidgetEditor");
            var editor = Dialog("WidgetEditor");
            Require(In<Control>("WidgetEditor", "WidgetPreview").GetChildCount() == 1 && In<LineEdit>("WidgetEditor", "WidgetName").HasFocus(),
                "the editor opens with a preview and the name focused");
            In<LineEdit>("WidgetEditor", "WidgetName").Text = "Smoke widget";
            In<LineEdit>("WidgetEditor", "WidgetName").EmitSignal(LineEdit.SignalName.TextChanged, "Smoke widget");
            await Press("WidgetEditor", "WidgetAddText");
            var x = In<HSlider>("WidgetEditor", "ElementX");
            Require(x.HasFocus() && In<ItemList>("WidgetEditor", "WidgetElements").ItemCount == 3, "adding a text selects it and focuses its position");
            double before = x.Value;
            await Tap(JoyButton.DpadRight);
            Require(x.Value > before, "the controller moves the element");
            var text = In<LineEdit>("WidgetEditor", "ElementText");
            text.Text = "Hola ";
            text.EmitSignal(LineEdit.SignalName.TextChanged, text.Text);
            var binding = In<OptionButton>("WidgetEditor", "ElementBinding");
            binding.Select(4);
            binding.EmitSignal(OptionButton.SignalName.ItemSelected, 4);
            Require(text.Text == "Hola {profile}", "a live value is inserted into the text");
            var preview = In<Control>("WidgetEditor", "WidgetPreview").GetChild<Control>(0);
            Require(FindChildrenIn<Label>(preview).Any(label => label.Text == "Hola " + profile.Name), "the preview fills in the live value");
            string exported = Path.Combine(_dataDirectory, "exported widget" + PackageStore.Extension);
            In<LineEdit>("WidgetEditor", "WidgetExportPath").Text = exported;
            await Press("WidgetEditor", "WidgetExport");
            Require(File.Exists(exported) && _database.Packages.Inspect(exported).Id == "user.smoke-widget", "the widget is exported as a package to share");
            await Apply(editor);
            Require(_database.Packages.Get("user.smoke-widget") is { } own && Dialog("Packages").Visible
                && File.ReadAllText(Path.Combine(own.Folder, "widget.json")).Contains("Hola {profile}", StringComparison.Ordinal),
                "saving installs the widget as the user's own package");
            // Editing it again keeps the package and raises its version.
            await Press("Packages", "PackageWidgetEditor");
            Require(In<LineEdit>("WidgetEditor", "WidgetName").Text == "Smoke widget", "the user's widget opens again for editing");
            await Apply(Dialog("WidgetEditor"));
            Require(_database.Packages.Get("user.smoke-widget")!.Manifest.Version == "1.0.1", "saving again updates the package version");

            // Uninstalling asks first; saving left the list open on the user's widget.
            Require(In<ItemList>("Packages", "PackageList").GetSelectedItems() is [var own2]
                && In<ItemList>("Packages", "PackageList").GetItemText(own2).StartsWith("Smoke widget", StringComparison.Ordinal), "the saved widget is selected in the list");
            await Press("Packages", "PackageRemove");
            Require(Dialog("PackageRemoveConfirm").Visible && In<Button>("PackageRemoveConfirm", "Cancel").HasFocus(), "uninstalling asks first with Cancel focused");
            await Apply(Dialog("PackageRemoveConfirm"));
            Require(_database.Packages.Get("user.smoke-widget") is null && Dialog("Packages").Visible, "the widget package is uninstalled");
            await Tap((JoyButton)_controls.Back);

            foreach (string slot in _database.Packages.Choices().Keys.ToList())
                _database.Packages.Choose(slot, null);
            _database.Shelves.SavePreferences(profile.Id, _database.Shelves.GetPreferences(profile.Id) with { Furniture = ShelfPreferences.Default.Furniture });
            ClearPackageWidgets();
            LauncherFeatures.CommunityContent = LauncherFeatures.CommunityContentDefault;
            ShowXmb(profile);
            await Frame();
        }

        async Task CheckWindowsIntegration()
        {
            var profile = _store.GetActiveProfile()!;
            var system = new SmokeWindows();
            var audio = new SmokeAudio();
            var opened = new List<string>();
            var started = new List<string>();
            _windows = system;
            _systemAudio = audio;
            _openPage = opened.Add;
            _startApp = app =>
            {
                started.Add(app.Name);
                return true;
            };
            T2 InDialog<T2>(string dialog, string name) where T2 : Node => FindChildrenIn<T2>(Dialog(dialog)).Single(node => node.Name == name);
            async Task Open(string dialog, string item)
            {
                var button = InDialog<Button>(dialog, item);
                button.GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            async Task Close(string dialog)
            {
                await Tap((JoyButton)_controls.Back);
                await Until(() => !AllPopups().Any(panel => panel.Name == dialog && panel.Visible), $"Back closes {dialog}");
            }

            // R1: the three interfaces fill the window with their own style and no shared toolbar; the universal menu,
            // the search and the hints work the same in each, and a press in a window never reaches the interface below.
            string[] toolbarNames = ["InterfaceDetails", "InterfaceMusic", "InterfaceUniversal", "ShelfOptionsButton", "XmbOptionsButton"];
            // The sections in their groups (redesign of 2026-12-18): the profile, the quick settings, Desktop and Exit and power
            // are above and below the list.
            string[] universalItems = ["UniversalLibrary", "UniversalMusic", "UniversalApps", "UniversalInterface", "UniversalInterfaceOptions",
                "UniversalSearch", "UniversalDownloads"];
            string[] universalExtras = ["UniversalUser", "UniversalSwitchUser", "UniversalAudio", "UniversalGraphics", "UniversalMonitor", "UniversalSettings",
                "UniversalDesktop", "UniversalExit"];
            Require(Enum.GetValues<StyleScope>().Select(scope => LauncherStyles.For(scope).Background).Distinct().Count() == Enum.GetValues<StyleScope>().Length,
                "the Grid, Shelf, XMB, universal and music (R8) styles are independent");
            foreach (var (type, show) in ((LauncherInterface, Action)[])
            [
                (LauncherInterface.Grid, () => ShowGrid(profile)), (LauncherInterface.Shelf, () => ShowShelf(profile)), (LauncherInterface.Xmb, () => ShowXmb(profile)),
                (LauncherInterface.Panel, () => ShowPanel(profile)), (LauncherInterface.Wii, () => ShowWii(profile)), (LauncherInterface.Spiral, () => ShowSpiral(profile)),
                .. LauncherInterfaces.Consoles.Select(type => (type, (Action)(() => ShowConsole(profile, type))))
            ])
            {
                show();
                await Frame();
                await Frame();
                var browser = _interfaceBrowser!;
                string browserName = browser.Name;
                Rect2 area = browser.GetGlobalRect(), screen = GetViewportRect();
                Require(area.Position.IsEqualApprox(Vector2.Zero) && area.Size.IsEqualApprox(screen.Size) && !_form.Visible,
                    $"{type} fills the whole window with no frame around it ({area} in {screen})");
                Require(!FindChildrenIn<Button>(browser).Any(button => toolbarNames.Contains(button.Name.ToString())), $"{type} has no shared toolbar");
                Require(_style.Scope == LauncherStyles.ScopeOf(type) && RenderingServer.GetDefaultClearColor() == _style.Background,
                    $"{type} uses its own style and background");
                var focus = GetViewport().GuiGetFocusOwner();
                Require(focus is not null && (type == LauncherInterface.Xmb ? HintText.Contains(T("Opciones", "Options")) : HintText.Contains(T("Buscar", "Search"))) && HintText.Contains(T("Menú", "Menu"))
                    && _hintBar.GetChildCount() > 0, $"{type} shows its control hints ({HintText})");
                await Tap(LauncherInput.Button(ShortcutAction.Universal));
                var menu = Dialog("UniversalMenu");
                var items = MenuRows().Select(row => row.Name.ToString()).ToArray();
                Require(items.SequenceEqual(universalItems) && universalExtras.All(extra => MenuOptions().Any(option => option.Name == extra)),
                    $"the universal menu offers its sections in order, the profile, the quick settings and the footer in {type} ({string.Join(", ", items)})");
                await Until(() => _menu!.Motion is not { } motion || !motion.IsRunning(), "the menu has slid in");
                var side = _menu!.Side;
                if (DisplayServer.GetName() != "headless")
                    Require(Mathf.IsEqualApprox(side.GetGlobalRect().End.X, screen.Size.X - (_menu.Floating ? MenuPx(16) : 0), 1)
                        && Mathf.IsEqualApprox(side.Size.Y, screen.Size.Y - (_menu.Floating ? MenuPx(32) : 0), 1)
                        && Mathf.IsEqualApprox(side.Size.X, MenuWidth((Vector2I)screen.Size), 1),
                        $"the universal menu is a full-height panel on the right, 35 % wide, in {type} ({side.GetGlobalRect()} in {screen})");
                Require(_backdrop is { Visible: true } && _backdropShown && !_hintBar.Visible && _menu.Hints.GetChildCount() >= 2,
                    $"the interface is dimmed and blurred behind the menu, whose own hints replace the interface's in {type}");
                // Suspended by the user in the redesign (R0): no community content and no performance monitor.
                Require(!FindChildrenIn<Button>(menu).Any(button => button.Name == "UniversalPackages" || button.Name == "UniversalPerformance")
                    && !FindChildrenIn<Button>(menu).Any(button => button.Text.Contains(T("comunitario", "Community"), StringComparison.Ordinal)
                        || button.Text == T("Rendimiento", "Performance")),
                    $"the universal menu hides the suspended community content and performance monitor in {type}");
                Require(_windowLayer.Active == menu, $"the menu is the active window in {type}");
                // 2026-12-23: the menu has the look of each interface; high contrast keeps the universal one.
                EditSkin own = type switch { LauncherInterface.Shelf => EditSkin.Shelf, LauncherInterface.Xmb => EditSkin.Xmb, LauncherInterface.Panel => EditSkin.Panel, LauncherInterface.Wii => EditSkin.Wii, LauncherInterface.Spiral => EditSkin.Spiral, LauncherInterface.Grid => EditSkin.Grid, _ => EditSkin.Console };
                Require(_menu.Skin == (_display.HighContrast ? null : own), $"the side menu has the look of {type} ({_menu.Skin})");
                await Tap(LauncherInput.Button(ShortcutAction.Search));
                Require(_interfaceBrowser == browser && Dialog("UniversalMenu").Visible, $"the search shortcut does not act under the universal menu in {type}");
                await Close("UniversalMenu");
                Require(GetViewport().GuiGetFocusOwner() == focus && _windowLayer.Count == 0 && _hintBar.Visible,
                    $"closing the universal menu returns the focus and the hints to {type}");
                await Tap(LauncherInput.Button(ShortcutAction.Search));
                await Until(() => AllPopups().Any(popup => popup.Name == "GlobalSearch" && popup.Visible)
                    && FindChildrenIn<LineEdit>(Dialog("GlobalSearch")).Single(item => item.Name == "GlobalSearchField").HasFocus(),
                    $"the search shortcut opens the global search with its field focused over {type}");
                await Frame();
                Require(!AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible),
                    $"the keyboard does not open by itself with the controller over {type}");
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible),
                    $"Confirm on the search field opens the keyboard over {type}");
                await Tap((JoyButton)_controls.Back);
                await Until(() => !AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible), $"Back closes the keyboard in {type}");
                var searchField = FindChildrenIn<LineEdit>(Dialog("GlobalSearch")).Single(item => item.Name == "GlobalSearchField");
                Require(searchField.HasFocus(), $"closing the keyboard leaves the search field focused in {type}");
                await PressKey(Key.O);
                await PressKey(Key.F, ctrl: true);
                Require(_windowLayer.Count == 1 && searchField.HasFocus() && !AllPopups().Any(popup => popup.Name == "UniversalMenu" && popup.Visible),
                    "typing in the search field triggers no shortcut");
                // Inside a window Tab keeps moving the focus and never opens the universal menu.
                await PressKey(Key.Tab);
                Require(_windowLayer.Count == 1 && !AllPopups().Any(popup => popup.Name == "UniversalMenu" && popup.Visible),
                    "Tab in the search opens no universal menu");
                searchField.GrabFocus();
                await Tap((JoyButton)_controls.Back);
                Require(_interfaceBrowser == browser && _interface?.Type == type && _windowLayer.Count == 0, $"leaving the search returns to {type}");
            }
            await CheckWindowLayer(profile);
            await CheckGameOptionsR2(profile);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Keycode = Key.Tab, Pressed = true });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Keycode = Key.Tab, Pressed = false });
            await Frame();
            Require(Dialog("UniversalMenu").Visible, "Tab opens the universal menu (the interface does not take it to move the focus)");
            await Close("UniversalMenu");
            await Tap(JoyButton.Guide);
            Require(Dialog("UniversalMenu").Visible, "the guide button opens the universal menu");

            // Applications added by hand, apart from the library.
            await Open("UniversalMenu", "UniversalApps");
            Require(MenuRows().Select(row => row.Name.ToString()).SequenceEqual(["AppsManage"]), "without applications the section offers to manage them");
            await Open("UniversalMenu", "AppsManage");
            Require(Dialog("ExternalApps").Visible && InDialog<Label>("ExternalApps", "ExternalAppStatus").Text.Length > 0, "an empty applications section explains how to add one");
            await Open("ExternalApps", "ExternalAppAdd");
            InDialog<LineEdit>("ExternalAppAdd", "ExternalAppPath").Text = "tools\\relative.exe";
            await Apply(Dialog("ExternalAppAdd"));
            Require(InDialog<Label>("ExternalAppAdd", "ExternalAppAddStatus").Text.Length > 0 && _database.Apps.List().Count == 0, "a relative path is refused with an explanation");
            InDialog<LineEdit>("ExternalAppAdd", "ExternalAppPath").Text = Path.Combine(_dataDirectory, "Smoke Chat.exe");
            InDialog<LineEdit>("ExternalAppAdd", "ExternalAppArguments").Text = "--quiet";
            await Apply(Dialog("ExternalAppAdd"));
            Require(_database.Apps.List() is [{ Name: "Smoke Chat", Arguments: "--quiet" }] && Dialog("ExternalApps").Visible, "an application is added with its arguments");
            await Apply(Dialog("ExternalApps"));
            Require(started.SequenceEqual(["Smoke Chat"]) && _awaitingReturn, "an application opens from the section like a game");
            _awaitingReturn = false;
            _music.ResumeAfterGame();
            await Open("ExternalApps", "ExternalAppRemove");
            await Apply(Dialog("ExternalAppRemoveConfirm"));
            Require(_database.Apps.List().Count == 0 && Dialog("ExternalApps").Visible, "an application is removed after confirming");
            await Close("ExternalApps");
            Require(_menu is { } appsMenu && appsMenu.Path[^1].Key == "apps" && appsMenu.Dialog.GuiGetFocusOwner()?.Name == "AppsManage",
                "closing a window opened from the menu returns to the same section and option");

            // Audio: Windows volume, applications and the launcher's own output.
            await MenuTo();
            await Open("UniversalMenu", "UniversalAudio");
            var master = InDialog<HSlider>("AudioPanel", "AudioMaster");
            Require(Math.Abs(master.Value - 50) < 0.5 && master.HasFocus(), "the audio panel shows the Windows volume");
            await Tap(JoyButton.DpadRight);
            Require(audio.Master > 0.5f, $"the controller raises the Windows volume ({audio.Master})");
            InDialog<HSlider>("AudioPanel", "AudioApp4242").Value = 30;
            Require(Math.Abs(audio.Sessions().Single(session => session.ProcessId == 4242).Volume!.Value - 0.3f) < 0.01f, "an application's volume changes");
            Require(FindChildrenIn<Label>(Dialog("AudioPanel")).Any(label => label.Text.Contains(T("mezclador", "mixer"), StringComparison.Ordinal)),
                "an application whose volume Windows keeps is sent to the Windows mixer");
            Require(InDialog<OptionButton>("AudioPanel", "AudioDevice").ItemCount >= 1, "the launcher's output device can be chosen");
            InDialog<Button>("AudioPanel", "AudioMixer").EmitSignal(BaseButton.SignalName.Pressed);
            Require(opened.Contains("mixer"), "the Windows mixer opens");
            // R2: only the active window looks active: the menu under the audio window is dimmed, shows no selection
            // and hides its control hints; the hints of the window take their place.
            await Frame();
            var under = _menu!;
            Require(under.Root.Modulate.R < 0.8f && under.Dialog.GuiGetFocusOwner() is null && !under.Indicator.Visible && !under.Hints.Visible
                , $"the menu under a window is dimmed, without selection or hints ({under.Root.Modulate}, {under.Dialog.GuiGetFocusOwner()?.Name})");
            Require(_windowHintRows.TryGetValue(Dialog("AudioPanel").GetInstanceId(), out var ownHints) && ownHints.GetChildCount() > 0, "the window over the menu shows its own hints");
            await Close("AudioPanel");
            await Frame();
            Require(under.Root.Modulate.R > 0.99f && under.Dialog.GuiGetFocusOwner()?.Name == "UniversalAudio" && under.Indicator.Visible && under.Hints.Visible
                && !_hintBar.Visible, "closing the window brings the menu back to full brightness with Audio selected and its hints");

            // Performance: suspended for the user (R0). Its preserved code is still checked with the switch on.
            ShowPerformance(null);
            await Frame();
            Require(!AllPopups().Any(panel => panel.Name == "PerformancePanel" && panel.Visible),
                "the suspended performance panel does not open");
            LauncherFeatures.PerformanceMonitor = true;
            await MenuTo();
            await Open("UniversalMenu", "UniversalPerformance");
            Require(InDialog<Label>("PerformancePanel", "PerformanceCpu").Text.Contains("37", StringComparison.Ordinal)
                && InDialog<Label>("PerformancePanel", "PerformanceMemory").Text.Contains("8.0", StringComparison.Ordinal) | InDialog<Label>("PerformancePanel", "PerformanceMemory").Text.Contains("8,0", StringComparison.Ordinal)
                && InDialog<Label>("PerformancePanel", "PerformanceBattery").Text.Contains("64", StringComparison.Ordinal), "performance shows processor, memory and battery");
            await Close("PerformancePanel");
            LauncherFeatures.PerformanceMonitor = LauncherFeatures.PerformanceMonitorDefault;

            // Monitor.
            await MenuTo();
            await Open("UniversalMenu", "UniversalMonitor");
            InDialog<PrismCard>("MonitorChoice", "Monitor0").EmitSignal(BaseButton.SignalName.Pressed);
            await Apply(Dialog("MonitorChoice"));
            Require(_database.GetWindowsPreferences().Monitor == 0, "the chosen monitor is remembered");

            // Windows settings: console mode, start with Windows, power plan, Windows pages and updates.
            await MenuTo();
            await Open("UniversalMenu", "UniversalSettings");
            InDialog<PrismLine>("WindowsSettings", "WindowsModeConsole").EmitSignal(BaseButton.SignalName.Pressed);
            InDialog<PrismToggle>("WindowsSettings", "WindowsAutoStart").ButtonPressed = true;
            InDialog<OptionButton>("WindowsSettings", "WindowsPowerPlan").Select(1);
            InDialog<Button>("WindowsSettings", "WindowsPagenotifications").EmitSignal(BaseButton.SignalName.Pressed);
            Require(opened.Contains("notifications"), "the Windows notification settings open");
            using var release = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
            string key = release.ExportSubjectPublicKeyInfoPem();
            string updates = Directory.CreateDirectory(Path.Combine(_dataDirectory, "UpdateFixture")).FullName;
            byte[] package;
            using (var memory = new MemoryStream())
            {
                using (var zip = new System.IO.Compression.ZipArchive(memory, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
                using (var entry = zip.CreateEntry(LauncherUpdates.Executable).Open())
                    entry.Write([1, 2, 3]);
                package = memory.ToArray();
            }
            File.WriteAllBytes(Path.Combine(updates, "ProjectLauncher-99.0.0.zip"), package);
            var manifest = new UpdateManifest(LauncherUpdates.Product, "99.0.0", "ProjectLauncher-99.0.0.zip",
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(package)), package.Length, "Smoke");
            File.WriteAllText(Path.Combine(updates, "feed.json"), LauncherUpdates.Sign(manifest, release));
            using var stranger = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
            File.WriteAllText(Path.Combine(updates, "forged.json"), LauncherUpdates.Sign(manifest, stranger));
            _updateKey = () => key;
            _updateFolder = Path.Combine(updates, "staged");
            var feed = InDialog<LineEdit>("WindowsSettings", "UpdateFeed");
            feed.Text = Path.Combine(updates, "forged.json");
            InDialog<Button>("WindowsSettings", "UpdateCheck").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => InDialog<Label>("WindowsSettings", "UpdateStatus").Text.Contains(T("rechazada", "rejected"), StringComparison.Ordinal), "a feed signed by another key is rejected");
            Require(InDialog<Button>("WindowsSettings", "UpdateInstall").Disabled, "nothing can be installed from a rejected update");
            feed.Text = Path.Combine(updates, "feed.json");
            InDialog<Button>("WindowsSettings", "UpdateCheck").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => !InDialog<Button>("WindowsSettings", "UpdateInstall").Disabled, "a signed update is downloaded, verified and offered");
            Require(File.Exists(Path.Combine(updates, "staged", "99.0.0", LauncherUpdates.Executable)), "the verified update is staged apart from the program");
            await Apply(Dialog("WindowsSettings"));
            Require(_database.GetWindowsPreferences() is { Mode: LauncherMode.Console, AutoStart: true } && system.StartsWithWindows() && system.ActivePlan == system.Plans[1].Id,
                "the console mode, start with Windows and the power plan are applied");
            Require(_console is { Active: true } && _taskbar.Hidden && File.Exists(_console.Marker), "the console mode hides the taskbar and records it");

            // Desktop: the taskbar comes back for a moment and hides again when the launcher returns.
            await MenuTo();
            var windowMode = DisplayServer.GetName() == "headless" ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowGetMode();
            await Open("UniversalMenu", "UniversalDesktop");
            await Until(() => _menu is null, "the menu closes before going to the desktop");
            Require(!_taskbar.Hidden && _console!.DesktopShown, "going to the desktop shows the taskbar without leaving the console mode");
            if (DisplayServer.GetName() != "headless")
            {
                Require(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Minimized, "going to the desktop minimizes the launcher");
                DisplayServer.WindowSetMode(windowMode);
                await Frame();
            }
            WindowsFocusChanged(true, fromWindows: false);
            Require(_taskbar.Hidden && !_console!.DesktopShown, "returning to the launcher hides the taskbar again");

            // Exit and power: only what Windows offers, always confirmed, Cancel first.
            await MenuTo();
            await Open("UniversalMenu", "UniversalExit");
            Require(MenuRows().Count(row => row.Name.ToString().StartsWith("Exit", StringComparison.Ordinal)) == 4
                && !MenuRows().Any(row => row.Name == "ExitHibernate"), "Exit and power offers only the power actions Windows has");
            await Open("UniversalMenu", "ExitRestart");
            Require(Dialog("ExitConfirm").Visible && InDialog<Button>("ExitConfirm", "Cancel").HasFocus(), "restarting asks for confirmation with Cancel focused");
            await Tap((JoyButton)_controls.Confirm);
            Require(system.Executed.Count == 0, "confirming Cancel does nothing");
            await MenuTo("UniversalExit");
            await Open("UniversalMenu", "ExitShutDown");
            await Apply(Dialog("ExitConfirm"));
            Require(system.Executed.SequenceEqual([PowerAction.ShutDown]) && _console is { Active: false } && !_taskbar.Hidden && !File.Exists(_console.Marker),
                "shutting down gives the desktop back first");
            await MenuTo("UniversalExit");
            await Open("UniversalMenu", "ExitSleep");
            await Apply(Dialog("ExitConfirm"));
            Require(system.Executed.Last() == PowerAction.Sleep, "sleep is offered and confirmed");

            _database.SaveWindowsPreferences(WindowsPreferences.Default);
            _updateKey = null;
            _updateFolder = null;
            ShowXmb(profile);
            await Frame();
        }

        async Task CheckVideos()
        {
            var profile = _store.GetActiveProfile()!;
            string fixtures = Directory.CreateDirectory(Path.Combine(_dataDirectory, "VideoFixture")).FullName;
            string picture = Path.Combine(fixtures, "trailer.avi"), sound = Path.Combine(fixtures, "trailer.wav");
            SyntheticVideo.WriteAvi(picture, width: 64, height: 48, fps: 10, seconds: 3, audio: false);
            SyntheticVideo.WriteWav(sound, seconds: 3);
            var fake = new SmokeYouTube(sound, MusicCover(Colors.Teal).SavePngToBuffer()) { VideoFile = picture, AudioFile = sound };
            YouTubeBackendOverride = fake;
            async Task Until(Func<bool> condition, int tries = 200)
            {
                for (int wait = 0; wait < tries && !condition(); wait++)
                    await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            }
            T2 Find<T2>(string name) where T2 : Node => FindChildrenIn<T2>(SmokeScreen).Single(node => node.Name == name);
            async Task Press(string name)
            {
                Reveal(Find<Button>(name)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            int Items() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("VideoItem", StringComparison.Ordinal));
            Button Item(int index) => Find<Button>($"VideoItem{index}");
            int Results() => FindChildrenIn<Button>(SmokeScreen).Count(button => button.Name.ToString().StartsWith("VideoResult", StringComparison.Ordinal));
            Button Result(int index) => Find<Button>($"VideoResult{index}");
            CanvasLayer? Player() => GetChildren().OfType<CanvasLayer>().SingleOrDefault(layer => layer.Name == "VideoPlayerLayer" && !layer.IsQueuedForDeletion());
            T2 InPlayer<T2>(string name) where T2 : Node => FindChildrenIn<T2>(Player()!).Single(node => node.Name == name);
            async Task PlayerPress(string name)
            {
                InPlayer<Button>(name).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            // R11: the picker lists each video with its thumbnail, title and duration; the first is chosen.
            async Task PickVideo()
            {
                var first = Find<Button>("VideoItem0");
                Require(FindChildrenIn<PrismPicture>(first).Any() && first.AccessibilityName.Contains(VideoKindName(VideoKind.Trailer), StringComparison.Ordinal),
                    "the video window shows the picture, title and kind of each video");
                Require(!FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == "VideoRemove"), "the video window only chooses what to watch");
                Reveal(first).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            async Task Pick(PopupPanel dialog, string text)
            {
                // R2: lists of actions are rows; choosing one runs it.
                if (FindChildrenIn<UniversalRow>(dialog).FirstOrDefault(row => row.Title.Contains(text, StringComparison.Ordinal)) is { } row)
                {
                    row.GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                    return;
                }
                var choice = FindChildrenIn<OptionButton>(dialog).Single();
                choice.Select(Enumerable.Range(0, choice.ItemCount).First(index => choice.GetItemText(index).Contains(text, StringComparison.Ordinal)));
                await Apply(dialog);
            }
            // Music that plays before a video must pause for it and continue afterwards.
            var album = _database.Music.Albums().FirstOrDefault(item => _database.Music.Tracks(item.Id).Count > 0);
            void StartMusic()
            {
                if (album is not null && !_music.Playing)
                    _music.Play([.. _database.Music.Tracks(album.Id).Select(track => track.Id)]);
            }

            ShowGrid(profile);
            await Frame();
            await OpenInterfaceDetails();
            string title = FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "DetailsTitle").Text;
            var game = _library.ListAll(profile.Id).First(entry => entry.Title == title);
            await Press("GameVideos");
            Require(Items() == 0 && Find<Label>("VideoListStatus").Text.Length > 0 && Find<Button>("VideoAdd").HasFocus(),
                "a game without videos explains how to add them");

            // The search starts in the program's language, leaves gameplay out and adds nothing by itself.
            await Press("VideoAdd");
            Require(Find<LineEdit>("VideoQuery").Text.StartsWith(game.Title, StringComparison.Ordinal)
                && Find<LineEdit>("VideoQuery").Text.Contains(T("tráiler", "trailer"), StringComparison.Ordinal), "the search starts from the game's title in the program's language");
            await Until(() => Results() >= 3);
            Require(Results() == 3 && Enumerable.Range(0, 3).All(index => !Result(index).AccessibilityName.Contains("Walkthrough", StringComparison.Ordinal))
                && Find<Label>("VideoSearchStatus").Text.Contains("gameplay", StringComparison.Ordinal), $"gameplay is left out of the results ({Find<Label>("VideoSearchStatus").Text})");
            Require(_language != LauncherLanguage.Spanish || Result(0).AccessibilityName.Contains("español", StringComparison.Ordinal), "videos in the program's language come first");
            Require(_database.Videos.List(game.Id).Count == 0, "searching adds nothing");

            // The controller walks each side on its own and going across comes back to the same result (2026-12-24).
            string At() => GetViewport().GuiGetFocusOwner()?.Name.ToString() ?? "";
            string Owner() => (_windowLayer.Active ?? (Viewport)GetTree().Root).GuiGetFocusOwner()?.Name.ToString() ?? At();
            var kinds = Enumerable.Range(0, 6).Select(index => Find<Button>($"VideoFind{index}")).ToArray();
            var kindLines = kinds.GroupBy(chip => chip.Position.Y).OrderBy(line => line.Key).Select(line => line.ToArray()).ToArray();
            Require(kindLines.Length > 1, $"the kinds take several lines ({kindLines.Length})");
            kinds[0].GrabFocus();
            await Tap(JoyButton.DpadDown);
            Require(kindLines[1].Any(chip => chip.Name == Owner()), $"down goes to the next line of kinds ({Owner()})");
            Result(1).GrabFocus();
            await Tap(JoyButton.DpadLeft);
            Require(kindLines[1].Any(chip => chip.Name == Owner()), $"left goes back to where the other side was left ({Owner()})");
            kindLines[1][^1].GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(Owner() == "VideoResult1", $"right returns to the same result ({Owner()})");
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            Require(Owner() == "VideoPreview", $"with nothing marked, the last result leads to Preview, not to the button that is off ({Owner()})");
            await Tap(JoyButton.DpadUp);
            Require(Owner() == "VideoResult2", $"up from the buttons returns to the result ({Owner()})");

            // A preview pauses the music, shows the picture and gives it back when it stops.
            StartMusic();
            await Until(() => album is null || _music.Playing);
            Result(0).GrabFocus();
            await Press("VideoPreview");
            await Until(() => _video.FramesShown >= 3);
            Require(Player() is not null && _video.FramesShown >= 3 && InPlayer<TextureRect>("VideoPicture").Texture is not null && fake.VideoResolved == 1
                && fake.LastHeight == VideoQuality.Default, "a search result can be previewed, streamed at the automatic quality");
            Require(album is null || (!_music.Playing && _music.Suspended), "the music pauses while a video plays");
            await PlayerPress("VideoStop");
            await Frame();
            Require(Player() is null && !_video.Active, "the preview stops");
            Require(Results() == 3 && Result(0).HasFocus(), "and the window comes back with its results");
            await Until(() => album is null || _music.Playing);
            Require(album is null || _music.Playing, "the music continues after the video");
            _music.Pause();

            // Mark two results; the button says how many are added.
            for (int index = 0; index < 2; index++)
            {
                Result(index).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            Require(Enumerable.Range(0, 2).All(index => FindChildrenIn<PrismTick>(Result(index)).Single().On) && Find<Button>("VideoAddChosen").Text.Contains('2'), "one or more videos are chosen");
            // The menu button goes to Add from anywhere, without pressing it, and Back returns to the result (2026-12-24).
            await CheckFinish("VideoAddChosen", "VideoResult1");
            Find<LineEdit>("VideoQuery").GrabFocus();
            await PressKey(Key.Enter, ctrl: true);
            Require(Find<Button>("VideoAddChosen").HasFocus() && Results() == 3, "Ctrl+Enter goes to the button from the search field, without searching");
            await Press("VideoAddChosen");
            await Until(() => Items() == 2);
            var videos = _database.Videos.List(game.Id);
            Require(videos.Count == 2 && Items() == 2 && videos.All(video => video.IsYouTube && video.Thumbnail is not null),
                "the confirmed videos are added with their thumbnails");

            // One already added is marked and cannot be added again.
            await Press("VideoAdd");
            await Until(() => Results() >= 3);
            Require(Result(0).AccessibilityName.Contains(T("Ya añadido", "Already added"), StringComparison.Ordinal), "videos already added are marked");
            Result(0).GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(Find<Button>("VideoAddChosen").Disabled && _database.Videos.List(game.Id).Count == 2, "adding a known video again does not duplicate it");

            // A failing search, and a cancelled one.
            fake.Offline = true;
            await Press("VideoSearchButton");
            await Until(() => Find<Label>("VideoSearchStatus").Text.Contains(T("falló", "failed"), StringComparison.Ordinal));
            Require(Find<Label>("VideoSearchStatus").Text.Contains("getaddrinfo", StringComparison.Ordinal), "a connection problem is explained");
            fake.Offline = false;
            fake.Delay = 1500;
            await Press("VideoSearchButton");
            await Press("VideoSearchButton");
            await Until(() => Find<Label>("VideoSearchStatus").Text.Contains(T("cancelada", "cancelled"), StringComparison.Ordinal));
            Require(Results() == 0, "a search can be cancelled");
            fake.Delay = 0;
            await Tap((JoyButton)_controls.Back);

            // Playing from the list: window, full screen, pause, seek; at the end the player closes by itself.
            Require(Items() == 2, "Back goes up from adding to managing");
            Item(0).GrabFocus();
            StartMusic();
            await Press("VideoPlay");
            await Until(() => _video.FramesShown >= 2);
            var viewport = GetViewport().GetVisibleRect().Size;
            var frame = InPlayer<PanelContainer>("VideoFrame");
            Require(frame.Size.X < viewport.X * 0.9f && InPlayer<ColorRect>("VideoBackdrop").Visible, $"the Grid opens videos in a window over the interface ({frame.GetRect()} of {viewport})");
            await PlayerPress("VideoFullScreen");
            Require(frame.Size.X >= viewport.X - 1 && frame.Size.Y >= viewport.Y - 1, "the window switches to full screen");
            await PlayerPress("VideoFullScreen");
            Require(frame.Size.X < viewport.X * 0.9f, "and back to the window");
            await PlayerPress("VideoToggle");
            long paused = _video.PositionMs;
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            Require(!_video.Playing && Math.Abs(_video.PositionMs - paused) < 200, "the video pauses");
            await PlayerPress("VideoToggle");
            Require(_video.Playing, "and resumes");
            await PlayerPress("VideoBack10");
            Require(_video.PositionMs < 1500, $"10 s back returns to the start ({_video.PositionMs} ms)");
            // The mouse: dragging the position, a click pauses, a double click toggles full screen.
            var bar = InPlayer<HSlider>("VideoProgress");
            bar.EmitSignal(Slider.SignalName.DragStarted);
            bar.Value = 0.6;
            bar.EmitSignal(Slider.SignalName.DragEnded, true);
            await Until(() => _video.PositionMs >= 1500, 40);
            Require(_video.PositionMs >= 1500, $"dragging the position bar seeks ({_video.PositionMs} ms of {_video.LengthMs})");
            var surface = InPlayer<TextureRect>("VideoPicture");
            surface.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true });
            await Frame();
            Require(frame.Size.X >= viewport.X - 1, "a double click on the picture goes full screen");
            surface.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true });
            await Frame();
            Require(frame.Size.X < viewport.X * 0.9f, "and another returns to the window");
            await PlayerPress("VideoForward10");
            // R11: at the end the player stays on its last picture and the music that paused for it continues.
            await Until(() => InPlayer<Button>("VideoToggle").Text == "↻", 160);
            Require(Player() is not null && InPlayer<Button>("VideoToggle").Text == "↻" && InPlayer<Button>("VideoToggle").HasFocus()
                && InPlayer<Label>("VideoStatus").Text.StartsWith(T("Terminado", "Finished"), StringComparison.Ordinal),
                "at the end the player stays, ready to watch the video again");
            await Until(() => album is null || _music.Playing);
            Require(album is null || _music.Playing, "the music continues when the video ends");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _video.Playing);
            Require(_video.Playing && InPlayer<Button>("VideoToggle").Text == "⏸" && (album is null || !_music.Playing), "Confirm watches it again and the music pauses again");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && !_video.Active && Item(0).HasFocus(), "Back closes the player and returns where it was opened");
            await Until(() => album is null || _music.Playing);
            _music.Pause();

            // Offline copy: picture and sound kept apart, then played without a connection.
            await Press("VideoDownload");
            await Until(() => _database.Videos.List(game.Id)[0].Downloaded);
            var downloaded = _database.Videos.List(game.Id)[0];
            Require(downloaded.Downloaded && downloaded.VideoFile!.StartsWith(Path.Combine(_dataDirectory, "video-downloads"), StringComparison.OrdinalIgnoreCase)
                && downloaded.AudioFile is not null && fake.VideoDownloads == 1, "a YouTube video is downloaded as YouTube serves it");
            Require(Find<Label>("VideoListStatus").Text.Contains(T("sin conexión", "offline"), StringComparison.Ordinal), "the download reports that it plays offline");
            fake.Offline = true;
            int resolved = fake.VideoResolved;
            await Press("VideoPlay");
            await Until(() => _video.FramesShown >= 2);
            Require(_video.FramesShown >= 2 && _video.Local && fake.VideoResolved == resolved, "a downloaded video plays without a connection");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && Item(0).HasFocus(), "Back stops the video");

            // A streamed video without a connection explains the problem.
            Item(1).GrabFocus();
            await Press("VideoPlay");
            await Until(() => _video.Error is not null);
            Require(InPlayer<Label>("VideoStatus").Text.Contains("getaddrinfo", StringComparison.Ordinal), "a streaming failure is explained in the player");
            await Tap((JoyButton)_controls.Back);
            fake.Offline = false;

            // A local file, then the same file gone.
            string local = Path.Combine(fixtures, "Smoke Quest making of.avi");
            File.Copy(picture, local, overwrite: true);
            long localId = _database.Videos.AddLocal(game.Id, local);
            Require(_database.Videos.Get(localId)!.Kind == VideoKind.DevDiary, "a local file is added by reference and classified from its name");
            File.Delete(local);
            CloseAllWindows();
            await Frame();
            ShowGameVideos(profile, game, () => ShowMetadata(profile, game, () => ShowGrid(profile)), localId);
            await Frame();
            await Press("VideoPlay");
            await Frame();
            Require(InPlayer<Label>("VideoStatus").Text == T("El archivo del vídeo ya no existe.", "The video file no longer exists."), "a missing file is explained");
            await Tap((JoyButton)_controls.Back);
            await Press("VideoRemove");
            await Apply(Dialog("VideoRemoveConfirm"));
            Require(_database.Videos.Get(localId) is null, "a video is removed individually");

            // A manual link that looks like gameplay is added only after a second confirmation.
            int before = _database.Videos.List(game.Id).Count;
            await Press("VideoAdd");
            await Press("VideoSource1");
            Find<LineEdit>("VideoLinkField").Text = "https://www.youtube.com/watch?v=SmokeGplay1";
            await Press("VideoSearchButton");
            await Until(() => Find<Label>("VideoSearchStatus").Text.Contains("gameplay", StringComparison.Ordinal));
            Require(_database.Videos.List(game.Id).Count == before, "a manual link that looks like gameplay asks for confirmation");
            await Until(() => !Find<Button>("VideoSearchButton").Disabled);
            await Press("VideoSearchButton");
            await Until(() => _database.Videos.List(game.Id).Count == before + 1);
            var linked = _database.Videos.List(game.Id).SingleOrDefault(video => video.YouTubeId == "SmokeGplay1");
            Require(linked is not null && Items() == before + 1, "a second Add keeps it because the user chose it");
            await Press("VideoRemove");
            await Apply(Dialog("VideoRemoveConfirm"));
            Require(_database.Videos.Get(linked!.Id) is null, "the linked video is removed again");

            // Changing the kind.
            Item(1).GrabFocus();
            await Press("VideoKind");
            await Pick(Dialog("VideoKindChoice"), T("Documental", "Documentary"));
            Require(_database.Videos.List(game.Id).Any(video => video.Kind == VideoKind.Documentary), "the kind of a video can be corrected");

            // The preferences are kept as they change.
            await Press("VideoSettings");
            await Press("VideoQuality720");
            Reveal(Find<Button>("VideoVolume")).GrabFocus();
            await Tap(JoyButton.DpadLeft);
            Require(_database.GetVideoPreferences(profile.Id) is { Quality: 720, Volume: 80 }, "the quality and the volume of the videos are kept at once");
            await Press("VideoQuality0");
            await Tap((JoyButton)_controls.Back);
            Require(Items() > 0, "Back goes up from the preferences to managing");
            CloseAllWindows();
            await Frame();

            // Grid: Options › Videos plays in the window over the grid.
            ShowGrid(profile, -1, game.Id);
            await Frame();
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            InWindow<Button>(Dialog("GameOptions"), "GameOptionsVideos").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            // 2026-12-24: the options open the Grid's own videos, not the window of the other interfaces.
            async Task Cinema(string how)
            {
                await Frame();
                await Frame();
                Require(FindChild("GridCinema", true, false) is not null, how);
                ((Button)FindChild("GridCinemaWatch", true, false)).GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Until(() => _video.FramesShown >= 2);
            }
            await Cinema("the options of a game open the Grid's videos");
            // Look «Proyección» (2026-12-24): the video fills the launcher, with its controls over it.
            Require(InPlayer<Button>("VideoToggle").HasFocus() && InPlayer<Button>("VideoToggle").Text == T("Pausa", "Pause")
                && InPlayer<TextureRect>("VideoPicture").Size.IsEqualApprox(GetViewportRect().Size), "the video fills the launcher and pausing is at hand");
            await Tap(JoyButton.DpadLeft);
            Require(InPlayer<Button>("VideoBack10").HasFocus(), "left goes along the controls");
            Require(Player() is not null && _interfaceBrowser is not null && _interfaceBrowser.IsInsideTree(), "the Grid plays a game's video over the interface");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && FindChild("GridCinema", true, false) is not null, "closing the video returns to the videos");
            string InCinema() => GetViewport().GuiGetFocusOwner()?.Name.ToString() ?? "";
            Require(InCinema() == "GridCinemaWatch", $"on the button that played it ({InCinema()})");
            await Tap(JoyButton.DpadDown);
            Require(InCinema().StartsWith("GridCinemaVideo", StringComparison.Ordinal), $"down goes to the videos of the game ({InCinema()})");
            await Tap(JoyButton.DpadUp);
            Require(InCinema() == "GridCinemaWatch", $"and up comes back ({InCinema()})");
            await Tap(JoyButton.DpadUp);
            Require(InCinema() == "GridCinemaManage", $"managing is above ({InCinema()})");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Active?.Name.ToString() == "VideoWindow");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0 && InCinema() == "GridCinemaWatch");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            await Frame();
            Require(Player() is null && _interfaceBrowser is not null && FindChildrenIn<GridSurface>(_interfaceBrowser).Single().ContainsFocus,
                "closing the video returns to the selected game in the Grid");

            // The presentation has no buttons (2026-12-23); the trailer opens from the options and plays inside it.
            await SetGridView(choice => PickOption(choice, "GridDistribution", (int)GridDistribution.Presentation));
            ShowGrid(profile, -1, game.Id);
            await Frame();
            await Frame();
            Require(Player() is null && !_video.Active, "selecting a game never starts its trailer");
            var metadataRow = GridNode("GridPresentationRow");
            var chips = GridNode("GridPresentationChips");
            var caseView = (PresentationTurntable)GridNode("GridCasePresentation");
            await Until(() => caseView.IsVisibleInTree() && chips.IsVisibleInTree());
            var rowRect = metadataRow.GetGlobalRect();
            Require(!FindChildrenIn<Button>(metadataRow).Any() && _gridJump is null && rowRect.End.Y <= GridTiles().GetGlobalRect().Position.Y,
                "the presentation shows the game's data without buttons, just above the Grid, and has no jump to them");
            Require(caseView.Pivot.GetNodeOrNull<Node3D>("GridCaseModel") is not null
                && caseView.GetGlobalRect().Position.Y >= GridNode("GridClockPill").GetGlobalRect().End.Y
                && caseView.GetGlobalRect().End.Y <= rowRect.Position.Y,
                "the selected game's physical model fits between the clock and the metadata row");
            _interface!.Videos!(GridTiles());
            await Cinema("the presentation opens the same videos");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && FindChild("GridCinema", true, false) is null, "and Back closes them");

            // 2026-12-23: a single confirmation on a game plays it, also with the presentation.
            var direct = _library.ListAll(profile.Id).Single(entry => entry.Title == "Test game 00");
            ShowGrid(profile, -1, direct.Id);
            await Frame();
            await Frame();
            GridTiles().GrabFocus();
            int launched = shellLaunches.Count;
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(shellLaunches.Count == launched + 1 && shellLaunches[^1] == "https://example.test/game-0", "one confirmation in the Grid plays the selected game");
            ShowGrid(profile, -1, game.Id);
            await Frame();
            await Frame();

            // The launch curtain shows the game's logo or name over the whole Grid, never blocks input and goes away.
            var curtainRoot = FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == "GridRoot");
            var hide = LaunchCurtain(curtainRoot, game, profile, GridAppearance.Default, reduce: true, dark: false)!;
            var curtain = FindChildrenIn<Control>(curtainRoot).Single(control => control.Name == "GridLaunchCurtain");
            await Frame();
            Require(curtain.Size.X >= curtainRoot.Size.X - 1 && curtain.Size.Y >= curtainRoot.Size.Y - 1 && curtain.MouseFilter == MouseFilterEnum.Ignore
                && FindChildrenIn<Label>(curtain).Any(label => label.Text == game.Title || !label.Visible),
                $"launching from the Grid covers it with the game's logo or name (curtain {curtain.Size}, Grid {curtainRoot.Size}, "
                + $"labels {string.Join("|", FindChildrenIn<Label>(curtain).Select(label => label.Text))})");
            hide(false);
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            Require(!IsInstanceValid(curtain), "the launch curtain goes away by itself");

            // The Grid's own sounds follow navigation and can be switched off. The test profile keeps the general
            // sounds off, so they are switched on here only for this check.
            var gridSounds = _gridSounds!;
            var soundSurface = FindChildrenIn<GridSurface>(_interfaceBrowser!).Single();
            bool soundsBefore = gridSounds.Enabled;
            gridSounds.Enabled = true;
            soundSurface.GrabFocus();
            await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
            await Tap(JoyButton.DpadRight);
            Require(gridSounds.LastCue is GridSounds.Cue.Move or GridSounds.Cue.Edge, $"moving in the Grid plays its sound ({gridSounds.LastCue})");
            gridSounds.Enabled = soundsBefore;
            await SetGridView(choice => PanelToggle(choice, "Sound", "GridEditSounds", false));
            Require(!_database.Collections.GetGridPreferences(profile.Id).Appearance.Sounds && !_gridSounds!.Enabled, "the Grid sounds can be switched off");
            await SetGridView(choice => PanelToggle(choice, "Sound", "GridEditSounds", true));
            Require(_database.Collections.GetGridPreferences(profile.Id).Appearance.Sounds, "and on again");

            // XMB (2026-12-23): the chosen trailer plays behind the menu without sound, and Confirm opens it full screen.
            // With reduced motion the preview never starts by itself.
            var xmbVideo = _database.Videos.List(game.Id)[0];
            var motionSettings = _store.GetActiveProfile()!.Settings;
            Godot.Timer PreviewDelay() => FindChildrenIn<Godot.Timer>(_interfaceBrowser!).Single(node => node.Name == "XmbPresentationDelay");
            _store.UpdateSettings(profile.Id, motionSettings with { Display = motionSettings.Display with { ReduceMotion = true } });
            ShowXmb(_store.GetActiveProfile()!, XmbVideosKey, xmbVideo.Id);
            await Frame();
            PreviewDelay().Stop();
            PreviewDelay().EmitSignal(Godot.Timer.SignalName.Timeout);
            await Frame();
            Require(!_video.Active, "with reduced motion the trailer does not start by itself");
            _store.UpdateSettings(profile.Id, motionSettings with { Display = motionSettings.Display with { ReduceMotion = false } });
            ShowXmb(_store.GetActiveProfile()!, XmbVideosKey, xmbVideo.Id);
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            Require(FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "XmbSelectedTitle").Text == VideoHeading(xmbVideo, game),
                "the XMB lists videos in their own category with their game's name");
            FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == "XmbNavigation").GrabFocus();
            var xmbBackground = FindChildrenIn<TextureRect>(_interfaceBrowser!).Single(rect => rect.Name == "XmbBackground");
            PreviewDelay().Stop();
            PreviewDelay().EmitSignal(Godot.Timer.SignalName.Timeout);
            await Until(() => _video.FramesShown >= 2 && xmbBackground.Texture == _video.Texture);
            Require(_video.Silent && Player() is null && FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == "XmbLayer").IsVisibleInTree(),
                "the preview has no sound and leaves the menu in place");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Player() is not null && _video.FramesShown >= 2);
            await Frame();
            Require(!_video.Silent && InPlayer<TextureRect>("VideoPicture").Texture == _video.Texture && InPlayer<TextureRect>("VideoPicture").Size.X >= viewport.X - 1
                && InPlayer<ColorRect>("VideoBackdrop").Visible, "the XMB's trailer fills the screen, with its sound");
            // The controls fade after a few seconds without input and come back with any input.
            _lastInputMs = 0;
            await Until(() => InPlayer<Control>("VideoFace").Modulate.A < 0.1f);
            _lastInputMs = Time.GetTicksMsec();
            await Until(() => InPlayer<Control>("VideoFace").Modulate.A > 0.9f);
            await Tap((JoyButton)_controls.Confirm);
            Require(!_video.Playing, "Confirm pauses the trailer");
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.Y);
            Require(!_video.Playing && FindChildrenIn<Label>(Player()!).Any(label => label.Text == T("Ir al juego", "Go to the game")), "Y pauses on the panel of ten controls");
            await Tap(JoyButton.Y);
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && _interfaceBrowser?.Name == "XmbBrowser" && (xmbBackground.Texture != _video.Texture || !_video.Active),
                "Back closes the trailer and gives the XMB its background back");
            _store.UpdateSettings(profile.Id, motionSettings);

            // Shelf: a video of the game plays on the television, with the camera facing it, and returns to the game.
            ShowShelf(profile, game.Platform, game.Id);
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            var camera = FindChildrenIn<Camera3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfCamera");
            float gameX = CameraGoal(camera).X;
            _interface!.Videos!(_interface.Surface);
            await PickVideo();
            await Until(() => _video.FramesShown >= 2);
            await Frame();
            var screen = FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevisionScreen");
            var screenLook = (ShaderMaterial)screen.MaterialOverride;
            Require(screenLook.GetShaderParameter("has_picture").AsBool() && !InPlayer<TextureRect>("VideoPicture").Visible,
                "the video plays on the Shelf television");
            // R11: the default is the widescreen CRT on its low wooden unit, with a curved screen; it switched on from a line.
            var tvSet = FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevision");
            Require(tvSet.GetMeta("style").AsInt32() == (int)TelevisionStyle.CrtWide && screenLook.GetShaderParameter("tube").AsBool()
                && !screenLook.GetShaderParameter("closing").AsBool() && screenLook.GetShaderParameter("bulge").AsSingle() > 0.1f
                && FindChildrenIn<Node3D>(_interfaceBrowser!).Any(node => node.Name == "ShelfTelevisionStandTop")
                && FindChildrenIn<Node3D>(_interfaceBrowser!).Any(node => node.Name == "ShelfTelevisionTube"),
                "the Shelf's television is a widescreen CRT with a curved screen on a low wooden unit, switched on from a line");
            await Until(() => screenLook.GetShaderParameter("power").AsSingle() >= 0.999f, 40);
            Require(screenLook.GetShaderParameter("power").AsSingle() >= 0.999f, "the CRT finishes switching on");
            // The controls float beside the television, never over it, and hide after a while without input.
            var tvFrame = InPlayer<PanelContainer>("VideoFrame").GetGlobalRect();
            var shelfStage = FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == "ShelfStage").GetGlobalRect();
            Require(tvFrame.Position.X > shelfStage.Position.X + shelfStage.Size.X * 0.5f && tvFrame.Size.X < shelfStage.Size.X * 0.3f,
                $"the player's panel floats beside the television ({tvFrame} in {shelfStage})");
            _lastInputMs = 0;
            await Frame();
            Require(InPlayer<HFlowContainer>("VideoControls").Modulate.A < 0.1f && InPlayer<PanelContainer>("VideoFrame").SelfModulate.A < 0.1f,
                "the television's controls hide after a few seconds without input");
            _lastInputMs = Time.GetTicksMsec();
            await Frame();
            Require(CameraGoal(camera).X < gameX && CameraGoal(camera).X < 0 && !FindChildrenIn<PanelContainer>(_interfaceBrowser!).Single(panel => panel.Name == "ShelfInfoPanel").Visible,
                $"the camera faces the television while the video plays (camera {CameraGoal(camera)}, game {gameX}, panel {FindChildrenIn<PanelContainer>(_interfaceBrowser!).Single(panel => panel.Name == "ShelfInfoPanel").Visible})");
            await PlayerPress("VideoFullScreen");
            Require(InPlayer<TextureRect>("VideoPicture").Visible && InPlayer<PanelContainer>("VideoFrame").Size.X >= viewport.X - 1, "the television video goes full screen");
            await PlayerPress("VideoFullScreen");
            // At the end the television stays on, in the player; Back switches it off into a dot and the camera returns.
            await PlayerPress("VideoForward10");
            await Until(() => InPlayer<Button>("VideoToggle").Text == "↻", 160);
            Require(Player() is not null && screenLook.GetShaderParameter("has_picture").AsBool() && CameraGoal(camera).X < 0,
                "at the end of the video the television stays on, in the player");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(screenLook.GetShaderParameter("closing").AsBool(), "Back switches the CRT off, collapsing the picture into a dot");
            Require(Player() is null && Math.Abs(CameraGoal(camera).X - gameX) < 0.01f && FindChildrenIn<SubViewportContainer>(_interfaceBrowser!).Single().HasFocus(),
                "and the camera returns to the selected game");

            // 2026-12-14: at the television Confirm opens the trailers of every game in a panel on the right; Confirm plays
            // one on the television, and the button after the last one chooses a game to search; Back returns to the list.
            ShowShelf(profile, game.Platform, game.Id);
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            ItemList TrailerList() => FindChildrenIn<ItemList>(_interfaceBrowser!).Single(list => list.Name == "ShelfTelevisionTrailerList");
            PanelContainer TrailerPanel() => FindChildrenIn<PanelContainer>(_interfaceBrowser!).Single(panel => panel.Name == "ShelfTelevisionTrailers");
            Rect2 StageRect() => FindChildrenIn<Control>(_interfaceBrowser!).Single(control => control.Name == "ShelfStage").GetGlobalRect();
            var libraryGames = _library.ListAll(profile.Id).Select(entry => entry.Id).ToHashSet();
            int trailerCount = _database.Videos.All().Count(video => libraryGames.Contains(video.GameId));
            await Tap(JoyButton.LeftShoulder);
            Require(!TrailerPanel().Visible, "the television's trailers wait for Confirm");
            await Tap((JoyButton)_controls.Confirm);
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            Require(TrailerPanel().Visible && trailerCount >= 2 && TrailerList().ItemCount == trailerCount && TrailerList().IsSelected(0)
                && TrailerPanel().GetGlobalRect().End.X > StageRect().End.X - 40 && TrailerPanel().GetGlobalRect().Position.X > StageRect().Position.X + StageRect().Size.X * 0.4f
                && !FindChildrenIn<PanelContainer>(_interfaceBrowser!).Single(panel => panel.Name == "ShelfInfoPanel").Visible,
                $"Confirm at the television opens every trailer in a panel on the right ({TrailerList().ItemCount} of {trailerCount}, {TrailerPanel().GetGlobalRect()} in {StageRect()})");
            await Tap(JoyButton.DpadDown);
            Require(TrailerList().IsSelected(1), "down goes to the next trailer");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _video.FramesShown >= 2);
            await Frame();
            Require(((ShaderMaterial)FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevisionScreen").MaterialOverride)
                .GetShaderParameter("has_picture").AsBool() && !TrailerPanel().Visible, "Confirm plays the trailer on the television, and the panel steps aside");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(Player() is null && TrailerPanel().Visible && TrailerList().IsSelected(1), "when the player closes the list is back on the same trailer");
            for (int step = 0; step < trailerCount; step++)
                await Tap(JoyButton.DpadDown);
            Require(TrailerList().GetSelectedItems().Length == 0 && FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name == "ShelfTelevisionAddTrailer")
                .HasThemeStyleboxOverride("normal"), "after the last trailer the cursor is on Add a trailer");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(FindChildrenIn<PrismCard>(SmokeScreen).SingleOrDefault(tile => tile.Name == "TrailerGame0") is { } trailerGame
                && trailerGame.AccessibilityName == game.Title && trailerGame.HasFocus(),
                "Add a trailer chooses the game first, the one selected in the bookcase on top");
            await Tap((JoyButton)_controls.Back);
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            Require(_interfaceBrowser?.Name == "ShelfBrowser" && TrailerPanel().Visible && TrailerList().ItemCount == trailerCount,
                "going back returns to the television with its trailers");
            await Tap((JoyButton)_controls.Back);
            Require(!TrailerPanel().Visible && FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfSelectedTitle").Text == T("Televisor", "Television"),
                "Back closes the trailers and stays at the television");
            await Tap((JoyButton)_controls.Back);

            // The television's style and effects.
            var look = await OpenEditPanel("Television");
            await Until(() => look.Position.X + look.Size.X == GetWindow().Size.X - 24);
            Require(look.Position.X + look.Size.X == GetWindow().Size.X - 24, "the television's options stand at the right, with the television in view");
            var styleChoice = InWindow<GridStepper>(look, "ShelfEditTelevisionStyle");
            Require(TelevisionStyles.Ordered.Count == 5 && styleChoice.Index == 0 && styleChoice.Text == TelevisionName(TelevisionStyles.Ordered[0], T),
                "the television category offers five models, the widescreen CRT first");
            PanelStep(look, "ShelfEditTelevisionStyle", TelevisionStyles.Ordered.ToList().IndexOf(TelevisionStyle.Crt));
            InWindow<CheckButton>(look, "ShelfEditScanlines").ButtonPressed = true;
            await EditColour(look, "ShelfEditTelevisionStandColor", "8a5a33");
            await SaveEdit(look);
            await Frame();
            var set = FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevision");
            screen = FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevisionScreen");
            Require(set.GetMeta("style").AsInt32() == (int)TelevisionStyle.Crt && ((ShaderMaterial)screen.MaterialOverride).GetShaderParameter("scanlines").AsSingle() > 0
                && _database.GetVideoPreferences(profile.Id).Television == TelevisionStyle.Crt && _database.GetVideoPreferences(profile.Id).Stand.Color == "8a5a33",
                "the television's model, effects and unit can be changed");
            // A modern panel fades instead of drawing a line, and takes the panel effects.
            _database.SaveVideoPreferences(profile.Id, _database.GetVideoPreferences(profile.Id) with { Television = TelevisionStyle.Modern, Sharpness = true });
            ShowShelf(profile, game.Platform, game.Id);
            await Frame();
            screen = FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfTelevisionScreen");
            Require(!((ShaderMaterial)screen.MaterialOverride).GetShaderParameter("tube").AsBool()
                && ((ShaderMaterial)screen.MaterialOverride).GetShaderParameter("sharpness").AsSingle() > 0
                && ((ShaderMaterial)screen.MaterialOverride).GetShaderParameter("scanlines").AsSingle() == 0, "an OLED fades on and off and takes the panel effects only");
            _database.SaveVideoPreferences(profile.Id, VideoPreferences.Default);

            foreach (var video in _database.Videos.List(game.Id))
                DeleteVideoFiles(_database.Videos.Remove(video.Id));
            Require(!Directory.EnumerateFiles(Path.Combine(_dataDirectory, "video-downloads")).Any(), "removing a downloaded video deletes its copy");
            YouTubeBackendOverride = null;
            _music.Stop();
            ShowXmb(profile);
            await Frame();
        }

        Image MusicCover(Color color)
        {
            var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
            image.Fill(color);
            image.FillRect(new Rect2I(16, 16, 32, 32), Colors.Gold);
            return image;
        }

        static void WriteTone(string path, int seconds)
        {
            const int rate = 16000;
            int size = rate * seconds * sizeof(short);
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write("RIFF"u8);
            writer.Write(36 + size);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * sizeof(short));
            writer.Write((short)sizeof(short));
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(size);
            for (int index = 0; index < rate * seconds; index++)
                writer.Write((short)(Math.Sin(2 * Math.PI * 440 * index / rate) * 5000));
        }

        async Task MoveStick(JoyAxis axis, float direction)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = direction });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
        }

        async Task CheckShelf()
        {
            var profile = _store.GetActiveProfile()!;
            await Frame();
            Require(_windowLayer.Count == 0 && _menu is null && _back is not null && _interface is not null,
                $"the XMB is ready for the interface shortcut (windows {_windowLayer.Count} {_windowLayer.Active?.Name}, menu {_menu?.Path[^1].Key}, back {_back is not null}, interface {_interface?.Type})");
            await Tap(LauncherInput.Button(ShortcutAction.Interfaces));
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "interfaces", "the interface shortcut opens the menu at the interfaces");
            MenuRows()[0].GrabFocus();
            await Tap(JoyButton.DpadDown);
            Require(MenuRows().Single(row => row.Name == "UniversalInterfaceShelf").HasFocus(), "the menu lets the controller choose Shelf");
            await Tap((JoyButton)_controls.Confirm);
            await FinishTutorial(profile, LauncherInterface.Shelf, keyboardFirst: false);

            var browser = _interfaceBrowser!;
            var surface = FindChildrenIn<SubViewportContainer>(browser).Single();
            var viewport = FindChildrenIn<SubViewport>(surface).Single();
            var camera = FindChildrenIn<Camera3D>(viewport).Single();
            var rack = FindChildrenIn<Node3D>(viewport).Single(node => node.Name == "ShelfGeometry");
            var title = FindChildrenIn<Label>(browser).Single(label => label.Name == "ShelfSelectedTitle");
            MeshInstance3D Room(string name) => FindChildrenIn<MeshInstance3D>(viewport).Single(node => node.Name == name);
            MeshInstance3D BoxOf(string game) => FindChildrenIn<MeshInstance3D>(_interfaceBrowser!)
                .Single(node => node.Name == $"ShelfBox{_library.ListAll(profile.Id).Single(entry => entry.Title == game).Id}");
            // R5: each shelf carries a brass plaque with its name (repeated along long shelves).
            Require(viewport.GetCamera3D() == camera && camera.Projection == Camera3D.ProjectionType.Perspective
                && FindChildrenIn<Node3D>(viewport).Single(node => node.Name == "ShelfPlaques") is { } plaques
                && plaques.GetChildren().Select(node => node.Name.ToString()).Where(name => name.StartsWith("ShelfName")).Select(name => name.Split('-')[0]).Distinct().Count() == 2
                && FindChildrenIn<Label3D>(plaques).Count(label => label.Name == "ShelfPlaqueText") >= 2
                && ((BoxMesh)Room("ShelfBase").Mesh).Size.X > 6 && Room("ShelfTelevision") is not null && Room("ShelfMusicCabinet") is not null,
                "Shelf creates the room, the furniture as wide as its longest row, the TV and the music cabinet");
            // 2026-12-17: a platform's plaque shows the original logo included with the program, with no download.
            Require(PlatformLogoAssets.Includes("Windows") && FindChildrenIn<MeshInstance3D>(viewport).Single(node => node.Name.ToString().StartsWith("ShelfName", StringComparison.Ordinal)
                    && !node.Name.ToString().Contains('-') && FindChildrenIn<Label3D>(node).Any(label => label.Text == "Windows")) is { } windowsPlaque
                && FindChildrenIn<MeshInstance3D>(windowsPlaque).Any(node => node.Name == "ShelfPlaqueLogo"), "the Windows plaque shows its included logo");
            Require(surface.HasFocus() && title.Text == _library.ListByPlatform("Windows").Single().Title, "Shelf starts centered on a real game's shelf");
            // Digital games get the booklet at its real size, standing face out.
            var booklet = (BoxMesh)BoxOf(title.Text).Mesh;
            Require(booklet.Size.IsEqualApprox(new Vector3(1f, 1.5f, 0.012f)), $"a booklet keeps its real 100 × 150 × 1.2 mm size on the shelf ({title.Text}, {booklet.Size})");
            var info = FindChildrenIn<PanelContainer>(browser).Single(panel => panel.Name == "ShelfInfoPanel");
            Require(info.Visible && !FindChildrenIn<Button>(info).Any(button => button.Name == "ShelfPlay" && button.Visible)
                && FindChildrenIn<Button>(info).Any(button => button.Name == "ShelfInspect" && !button.Disabled)
                && FindChildrenIn<Label>(info).Single(label => label.Name == "ShelfSelectedFacts").Text.Contains("100 × 150 × 1.2 mm"),
                "the floating panel shows the format and offers only Inspect box");
            if (DisplayServer.GetName() != "headless")
            {
                await Frame();
                using var frame = viewport.GetTexture().GetImage();
                Require(frame is not null && frame.GetWidth() > 200 && frame.GetHeight() > 70, "Shelf renders into its desktop viewport");
                var levels = from y in Enumerable.Range(1, 4) from x in Enumerable.Range(1, 4)
                    select frame!.GetPixel(frame.GetWidth() * x / 5, frame.GetHeight() * y / 5).Luminance;
                Require(levels.Max() - levels.Min() > 0.025f, "the desktop viewport renders a lit rack and room");
            }

            await Capture("shelf-start");
            var originalCamera = CameraGoal(camera);
            await Tap(JoyButton.DpadUp);
            Require(title.Text == "Test game 00" && CameraGoal(camera).Y > originalCamera.Y,
                "up selects the nearest game on the previous shelf and moves the camera");
            var before = title.Text;
            await Tap(JoyButton.DpadRight);
            Require(title.Text == "Test game 01" && CameraGoal(camera).X > originalCamera.X, "right changes game on the selected shelf");
            Require(BoxOf("Test game 01").Position.Z > BoxOf("Test game 00").Position.Z, "the selected box sticks out of the shelf");
            // R5: once the selection rests, its R4 case floats in front of the shelf and its spine leaves the row.
            await Until(() => FindChildrenIn<Node3D>(viewport).Any(node => node.Name == "ShelfFloatingModel"), "the selected case floats in front of the shelf");
            var floatingCase = FindChildrenIn<Node3D>(viewport).Single(node => node.Name == "ShelfFloating");
            Require(!BoxOf("Test game 01").Visible && floatingCase.Position.Z > BoxOf("Test game 00").Position.Z + 1f
                && floatingCase.GetChildren().Count == 1, "the floating case replaces the spine and stands clear of the shelf");
            if (DisplayServer.GetName() != "headless")
            {
                // R1: the room fills the window, so the floating actions of the selection may cover a box; the
                // mouse is tried on the first nearby box that nothing covers.
                Vector2 Card(int index)
                {
                    var box = BoxOf($"Test game {index:D2}");
                    var size = ((BoxMesh)box.Mesh).Size;
                    return camera.UnprojectPosition(box.GlobalPosition + new Vector3(0, size.Y * 0.35f, size.Z / 2)) + surface.GetGlobalRect().Position;
                }
                int pick = Enumerable.Range(3, 4).First(index => !FindChildrenIn<Control>(_interfaceBrowser!)
                    .Any(control => control is BaseButton && control.IsVisibleInTree() && control.GetGlobalRect().HasPoint(Card(index))));
                Vector2 card = Card(pick);
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = card, GlobalPosition = card, Pressed = true });
                Input.FlushBufferedEvents();
                await Frame();
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = card, GlobalPosition = card });
                Input.FlushBufferedEvents();
                await Frame();
                Require(title.Text == $"Test game {pick:D2}", $"mouse selects a game at its projected position in the Shelf ({title.Text} at {card}; hovered {GetViewport().GuiGetHoveredControl()?.Name})");
                for (int step = 1; step < pick; step++)
                    await Tap(JoyButton.DpadLeft);
            }
            await Tap(JoyButton.DpadRight);
            Require(title.Text == "Test game 02", "the controller keeps browsing after the mouse");

            // 2026-12-12: zoom presets follow the triggers (RT closer, LT further) and are remembered.
            async Task Pull(JoyAxis axis)
            {
                Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = 1 });
                Input.FlushBufferedEvents();
                await Frame();
                Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = 0 });
                Input.FlushBufferedEvents();
                await Frame();
            }
            float size = CameraGoalSize(camera);
            await Pull(JoyAxis.TriggerLeft);
            Require(CameraGoalSize(camera) > size && _database.Shelves.GetPreferences(profile.Id).Zoom == ShelfZoom.Far, "the left trigger zooms out and saves the preset");
            await Pull(JoyAxis.TriggerRight);
            await Pull(JoyAxis.TriggerRight);
            Require(CameraGoalSize(camera) < size && _database.Shelves.GetPreferences(profile.Id).Zoom == ShelfZoom.Near, "the right trigger zooms in");
            await Pull(JoyAxis.TriggerLeft);
            // The shoulders go between the television, the bookcase and the record cabinet.
            string gameTitle = title.Text;
            float bookcaseX = CameraGoal(camera).X;
            await Tap(JoyButton.LeftShoulder);
            Require(title.Text == T("Televisor", "Television") && CameraGoal(camera).X < bookcaseX
                && FindChildrenIn<HFlowContainer>(browser).Single(flow => flow.Name == "ShelfRecordHints").Visible,
                "the left shoulder goes to the television, with its own hints");
            await Tap(JoyButton.LeftShoulder);
            Require(title.Text == T("Televisor", "Television"), "the television is the first zone");
            await Tap(JoyButton.RightShoulder);
            Require(title.Text == gameTitle && Mathf.IsEqualApprox(CameraGoal(camera).X, bookcaseX, 0.05f), "the right shoulder returns to the same game");
            await Tap(JoyButton.RightShoulder);
            Require(title.Text != gameTitle && CameraGoal(camera).X > bookcaseX, "the right shoulder goes on to the record cabinet");
            await Tap(JoyButton.RightShoulder);
            Require(CameraGoal(camera).X > bookcaseX, "the cabinet is the last zone");
            await Tap(JoyButton.LeftShoulder);
            Require(title.Text == gameTitle, "the left shoulder returns from the cabinet to the bookcase");
            await Tap(JoyButton.LeftShoulder);
            await Tap((JoyButton)_controls.Back);
            Require(title.Text == gameTitle, "Back at the television returns to the bookcase");
            // At the left end the camera stops at the room: it shows the left wall but never goes past it.
            for (int step = 0; step < 4; step++)
                await Tap(JoyButton.DpadLeft);
            float halfWidth = CameraGoalSize(camera) / 2 * Math.Clamp(surface.Size.X / Math.Max(1, surface.Size.Y), 0.5f, 4f);
            Require(title.Text == "Test game 00" && CameraGoal(camera).X - halfWidth >= Room("ShelfLeftWall").Position.X - 0.2f,
                "the camera is limited to the room at the left end");

            var selected = title.Text;
            int shellBefore = shellLaunches.Count;
            await Tap((JoyButton)_controls.Confirm);
            Require(shellLaunches.Count == shellBefore + 1 && shellLaunches[^1] == "https://example.test/game-0"
                && (LaunchStatusText().Contains("navegador") || LaunchStatusText().Contains("browser")), "Shelf confirmation plays the selected game directly");
            FindChildrenIn<Button>(info).Single(button => button.Name == "ShelfInspect").EmitSignal(BaseButton.SignalName.Pressed);
            Require(GetChildren().OfType<PanelContainer>().Any(panel => panel.Name == "GameInspection"), "the Inspect box button opens the inspection");
            await CheckInspectionSteps("Shelf");
            await Tap((JoyButton)_controls.Back);
            Require(!GetChildren().OfType<PanelContainer>().Any(panel => panel.Name == "GameInspection" && panel.IsInsideTree()) && title.Text == selected,
                "Back returns from the inspection to the same box");
            await OpenInterfaceDetails();
            Require(FindChildrenIn<Label>(SmokeScreen).Any(label => label.Text == selected), "the Shelf Details button opens the real game details");
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser?.Name == "ShelfBrowser" && FindChildrenIn<Label>(_interfaceBrowser!).Any(label => label.Name == "ShelfSelectedTitle" && label.Text == selected),
                "Shelf restores the selected game after visiting details");

            await CheckShelfOptions(profile);
            await CheckShelfRecords(profile);
            // R15: a completed tutorial is offered again from Settings › Interfaces, over the interface itself.
            await MenuTo("UniversalUser", "SettingsInterfaces", "SettingsTutorialShelf");
            await Until(() => _tutorial is { Type: LauncherInterface.Shelf } replay && replay.Overlay.Visible && replay.Index == 0 && _interfaceBrowser?.Name == "ShelfBrowser",
                "Settings replays the Shelf tutorial over the Shelf");
            await Tap((JoyButton)_controls.Back);
            Require(_tutorial is null && _store.HasCompletedTutorial(profile.Id, LauncherInterface.Shelf), "skipping a replayed tutorial keeps it completed");
            _store.UpdateSettings(profile.Id, profile.Settings with { StartupInterface = LauncherInterface.Shelf });
            ShowStartupInterface(_store.GetActiveProfile()!);
            Require(_interfaceBrowser?.Name == "ShelfBrowser" && _tutorial is null,
                "Librero can be the startup view without repeating its completed tutorial");
        }

        async Task CheckShelfRecords(LauncherProfile profile)
        {
            var settings = profile.Settings;
            _store.UpdateSettings(profile.Id, settings with { Display = settings.Display with { ReduceMotion = false } });
            profile = _store.GetActiveProfile()!;
            ShowShelf(profile);
            await Frame();
            var browser = _interfaceBrowser!;
            var info = FindChildrenIn<PanelContainer>(browser).Single(panel => panel.Name == "ShelfInfoPanel");
            Label Title() => FindChildrenIn<Label>(info).Single(label => label.Name == "ShelfSelectedTitle");
            Button InfoButton(string name) => FindChildrenIn<Button>(info).Single(button => button.Name == name);
            Node3D Node(string name) => FindChildrenIn<Node3D>(_interfaceBrowser!).Single(node => node.Name == name);
            // Without reduced motion the camera glides to the next framing instead of jumping.
            var shelfCamera = FindChildrenIn<Camera3D>(browser).Single(node => node.Name == "ShelfCamera");
            await Frame();
            await Tap(JoyButton.RightShoulder);
            Require(shelfCamera.Position.DistanceTo(CameraGoal(shelfCamera)) > 0.001f || Title().Text == T("Estante vacío", "Empty shelf"),
                "without reduced motion the camera is still on its way right after a move");
            await Until(() => shelfCamera.Position.DistanceTo(CameraGoal(shelfCamera)) < 0.001f, "the camera arrives at its new framing");
            await Tap(JoyButton.LeftShoulder);
            // 2026-12-24: right stays on the shelf; only the shoulders (or Q and E) go between the television, the shelf and the records.
            for (int step = 0; step < 80; step++)
                await Tap(JoyButton.DpadRight);
            Require(InfoButton("ShelfInspect").Text != T("Inspeccionar vinilo", "Inspect record"), "right never leaves the bookcase");
            await Tap(JoyButton.RightShoulder);
            var quest = _database.Music.Albums(MusicSection.Soundtracks).Single();
            var lights = _database.Music.Albums(MusicSection.Albums).Single();
            Require(Title().Text == quest.Title && FindChildrenIn<MeshInstance3D>(browser).Any(node => node.Name == $"ShelfSleeve{quest.Id}")
                && FindChildrenIn<MeshInstance3D>(browser).Any(node => node.Name == $"ShelfSleeve{lights.Id}"),
                "the right shoulder reaches the soundtracks compartment of the record cabinet");
            // 2026-12-12: the panel's buttons are for keyboard and mouse only.
            var panelButtons = FindChildrenIn<MarginContainer>(info).Single(holder => holder.Name == "ShelfActions");
            Require(!panelButtons.Visible, "with a controller the panel shows no buttons");
            SetInputKind(InputKind.Keyboard);
            Require(panelButtons.Visible, "with keyboard and mouse the buttons return");
            SetInputKind(InputKind.Controller, device);
            var sleeve = FindChildrenIn<MeshInstance3D>(browser).Single(node => node.Name == $"ShelfSleeve{quest.Id}");
            Require(((BoxMesh)sleeve.Mesh).Size.Y is > 3.13f and < 3.15f, "sleeves keep the real 314 mm size of a 12-inch record");
            await Tap(JoyButton.DpadDown);
            Require(Title().Text == lights.Title, "down moves to the albums compartment");
            // R9: the selected sleeve comes all the way out and floats in front of the cabinet, its cover forward.
            var floating = FindChildrenIn<MeshInstance3D>(browser).Single(node => node.Name == $"ShelfSleeve{lights.Id}");
            var stored = FindChildrenIn<MeshInstance3D>(browser).Single(node => node.Name == $"ShelfSleeve{quest.Id}");
            Require(Mathf.IsEqualApprox(floating.RotationDegrees.Y, -90f) && floating.Position.Z - stored.Position.Z > SleeveSize / 2 + 1
                && FindChildrenIn<Node3D>(floating).Any(node => node.Name == "ShelfSleeveCover" || node.Name == "ShelfSleeveTitle"),
                "the selected sleeve floats all the way out of the cabinet with its cover forward");

            // Playing takes the record out of its sleeve and onto the turntable. Repeat keeps the short fixture songs going.
            _music.SetRepeat(MusicRepeat.All);
            await Tap((JoyButton)_controls.Confirm);
            // R9-05.1 (latency): the music has started while the record is still on its way to the platter.
            Require(_music.Album?.Id == lights.Id && (_music.Playing || _music.Loading) && Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is null
                && Mathf.IsZeroApprox(Node("ShelfTonearm").RotationDegrees.Y), "Confirm starts the music at once, before the record reaches the platter");
            // User's instruction (2026-12-13): it is heard only once the needle is on the record.
            Require(_music.Held && _music.PositionMs == 0, "the song is not heard while the record is being placed");
            // R9-04.4: the selection rises to the turntable, seen from above.
            Require(Title().Text == lights.Title && InfoButton("ShelfPlay").Text == T("Pausa", "Pause"), "playing moves the view up to the turntable");
            // At every zoom the camera over the turntable stays under the room's ceiling, which used to hide the view.
            Require(CameraGoal(shelfCamera).Y < ((Node3D)Node("ShelfCeiling")).Position.Y - 0.1f, "the camera over the turntable stays below the ceiling");
            for (int wait = 0; wait < 120 && !(Node("ShelfPlatter").GetNodeOrNull<Node3D>("VinylRecord") is { } placed
                && placed.RotationDegrees.X < -89 && Node("ShelfTonearm").RotationDegrees.Y < -29.5f && Node("ShelfTonearmLift").RotationDegrees.X > 1.1f); wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            Require(Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is not null && Mathf.IsEqualApprox(Node("ShelfTonearm").RotationDegrees.Y, -30f, 0.5f)
                && Node("ShelfTonearmLift").RotationDegrees.X > 1.1f && FindChildrenIn<Node3D>(browser).Any(node => node.Name == "ShelfNowPlaying"),
                "the record rests on the platter, the arm swings over and dips its needle, and the sleeve stands by the turntable");
            await Until(() => !_music.Held, "the song is heard once the needle is down");
            // 2026-12-12: the songs stand in their own card on the left, the current one marked and under the cursor.
            var songs = FindChildrenIn<ItemList>(browser).Single(list => list.Name == "ShelfRecordTracks");
            var songsCard = (Control)songs.GetParent().GetParent();
            Require(songsCard.Visible && songsCard.GetGlobalRect().Position.X < info.GetGlobalRect().Position.X,
                $"the songs card stands on the left ({songsCard.Visible}, {songsCard.GetGlobalRect()}, card {info.GetGlobalRect()})");
            Require(Enumerable.Range(0, songs.ItemCount).Any(item => songs.GetItemText(item).Contains(_music.Track!.Title)
                && songs.GetItemIcon(item) is { } mark && mark.GetWidth() > 0 && (songs.ItemCount == 1 || mark != songs.GetItemIcon((item + 1) % songs.ItemCount))),
                $"the songs are listed, the current one marked ({string.Join(" | ", Enumerable.Range(0, songs.ItemCount).Select(songs.GetItemText))})");
            // 2026-12-13: on the turntable the controls, the timeline and the volume stand under the album's card.
            var deckCard = FindChildrenIn<PanelContainer>(browser).Single(card => card.Name == "ShelfRecordPlayer");
            Require(deckCard.Visible && deckCard.GetGlobalRect().Position.Y >= info.GetGlobalRect().End.Y
                && FindChildrenIn<HSlider>(deckCard).Select(slider => slider.Name.ToString()).Order().SequenceEqual(["ShelfRecordProgress", "ShelfRecordVolume"])
                && FindChildrenIn<Button>(deckCard).Any(button => button.Name == "ShelfRecordToggle" && button.Icon is not null),
                $"the turntable's controls stand under the album's card ({deckCard.Visible}, {deckCard.GetGlobalRect()}, card {info.GetGlobalRect()})");
            // 2026-12-13: shuffle, repeat the album and repeat the song; Right from the songs reaches the controls, Confirm
            // presses the one under the cursor, Up and Down set the volume and Back returns to the songs.
            Button Deck(string name) => FindChildrenIn<Button>(deckCard).Single(button => button.Name == name);
            bool Lit(Button button) => button.GetThemeStylebox("normal") is StyleBoxFlat;
            Require(new[] { "ShelfRecordShuffle", "ShelfRecordPrevious", "ShelfRecordToggle", "ShelfRecordNext", "ShelfRecordRepeatAlbum", "ShelfRecordRepeatSong" }
                .SequenceEqual(FindChildrenIn<Button>(deckCard).Select(button => button.Name.ToString())), "the controls are shuffle, previous, play, next and both repeats");
            bool shuffleBefore = _music.Queue.Shuffle;
            int volumeBefore = _music.Volume;
            await Tap(JoyButton.DpadRight);
            Require(Lit(Deck("ShelfRecordShuffle")) && !Deck("ShelfRecordShuffle").Flat && deckCard.Visible && songs.GetSelectedItems().Length == 0,
                "right from the songs goes to the controls, which draw their cursor, and no song stays marked");
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Queue.Shuffle != shuffleBefore, "Confirm on shuffle switches it");
            await Tap((JoyButton)_controls.Confirm);
            for (int step = 0; step < 5; step++)
                await Tap(JoyButton.DpadRight);
            Require(Lit(Deck("ShelfRecordRepeatSong")), "right goes through the controls up to the last one");
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Queue.Repeat == MusicRepeat.One, "Confirm on repeat the song loops the song");
            await Tap(JoyButton.DpadLeft);
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Queue.Repeat == MusicRepeat.All, "Confirm on repeat the album loops the album");
            await Tap(JoyButton.DpadUp);
            Require(_music.Volume == Math.Min(100, volumeBefore + 5), "up on the controls raises the volume");
            _music.SetVolume(volumeBefore);
            await Tap((JoyButton)_controls.Back);
            Require(!FindChildrenIn<Button>(deckCard).Any(Lit) && deckCard.Visible && Title().Text == lights.Title && _music.Queue.Shuffle == shuffleBefore,
                "Back from the controls returns to the songs, still on the turntable");
            Require(songs.GetSelectedItems().Length == 1, "back on the songs, the song under the cursor is marked again");
            // User's instruction (2026-12-14): the card on the turntable takes the room on its right, lower down, with
            // Change record colour beside Inspect record.
            SetInputKind(InputKind.Keyboard);
            await Frame();
            Require(InfoButton("ShelfVinylColor").IsVisibleInTree() && !InfoButton("ShelfVinylColor").Disabled && InfoButton("ShelfInspect").IsVisibleInTree()
                && Title().Size.X > 260 && deckCard.GetGlobalRect().End.Y > browser.GetGlobalRect().End.Y - 200,
                $"the turntable's card is wider and lower, with the colour button ({Title().Size}, {deckCard.GetGlobalRect()})");
            SetInputKind(InputKind.Controller, device);
            // After a few seconds without input every card and hint fades out; any input brings them back.
            _lastInputMs = 0;
            await Until(() => info.Modulate.A < 0.05f && deckCard.Modulate.A < 0.05f && songsCard.Modulate.A < 0.05f && _hintBar.Modulate.A < 0.05f,
                "at the turntable the cards and hints hide after a while without input");
            _lastInputMs = Time.GetTicksMsec();
            await Until(() => info.Modulate.A > 0.95f && deckCard.Modulate.A > 0.95f && _hintBar.Modulate.A > 0.95f, "and come back with any input");
            // The record's colour changes live, while it turns, from HEX or from the cover's colours; closing without
            // Apply puts it back, Apply keeps it.
            var disc = (StandardMaterial3D)Node("ShelfPlatter").GetNode<Node3D>("VinylRecord").GetNode<MeshInstance3D>("RecordDisc").MaterialOverride;
            var ownColor = disc.AlbedoColor;
            PopupPanel OpenColor()
            {
                ShowVinylColor(lights, info);
                return (PopupPanel)_windowLayer.Active!;
            }
            var colorWindow = OpenColor();
            await Frame();
            var hexField = FindChildrenIn<LineEdit>(colorWindow).Single(field => field.Name == "VinylColorHex");
            hexField.Text = "#00FF00";
            hexField.EmitSignal(LineEdit.SignalName.TextChanged, hexField.Text);
            float spun = Node("ShelfPlatter").Rotation.Y;
            for (int wait = 0; wait < 6; wait++)
                await Frame();
            Require(colorWindow.Name == "VinylColor" && disc.AlbedoColor.IsEqualApprox(new Color("#00ff00")) && !Mathf.IsEqualApprox(spun, Node("ShelfPlatter").Rotation.Y) && !_backdropShown
                && colorWindow.Position.X <= 24, "a HEX colour paints the spinning record at once, the window at the side without dimming the room");
            Require(!songsCard.Visible, "the songs step aside while the colour is chosen");
            var anyColor = FindChildrenIn<ColorPicker>(colorWindow).Single(picker => picker.Name == "VinylColorPicker");
            Require(anyColor.Color.IsEqualApprox(new Color("#00ff00")), "the picker follows the HEX colour");
            anyColor.Color = new Color("#ff8000");
            anyColor.EmitSignal(ColorPicker.SignalName.ColorChanged, anyColor.Color);
            Require(disc.AlbedoColor.IsEqualApprox(new Color("#ff8000")) && hexField.Text == "#FF8000", "the picker paints any colour and writes its HEX");
            var swatch = FindChildrenIn<Button>(colorWindow).First(button => button.Name.ToString().StartsWith("VinylColorSwatch", StringComparison.Ordinal));
            swatch.EmitSignal(BaseButton.SignalName.Pressed);
            Require(disc.AlbedoColor.IsEqualApprox(new Color(swatch.TooltipText)) && hexField.Text == swatch.TooltipText, "a colour of the cover paints the record too");
            colorWindow.Hide();
            await Frame();
            Require(disc.AlbedoColor.IsEqualApprox(ownColor) && songsCard.Visible, "closing without Apply gives the record back its colour and the songs return");
            colorWindow = OpenColor();
            await Frame();
            hexField = FindChildrenIn<LineEdit>(colorWindow).Single(field => field.Name == "VinylColorHex");
            hexField.Text = "#3366CC";
            hexField.EmitSignal(LineEdit.SignalName.TextChanged, hexField.Text);
            FindChildrenIn<Button>(colorWindow).Single(button => button.Name == "Apply").EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
            Require(disc.AlbedoColor.IsEqualApprox(new Color("#3366cc")) && _database.Music.GetPreferences(profile.Id).VinylColors[lights.Id] == "3366cc",
                "Apply keeps the record's colour");
            _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { VinylColors = [] });
            PaintAlbumRecords(lights.Id, null);
            // 2026-12-13: new art for the album playing reaches the player at once (the turntable and the mini player read it
            // from there), instead of the copy read when the song started.
            string vinylArt = Path.Combine(_dataDirectory, "cache", "smoke-vinyl-art.png");
            Directory.CreateDirectory(Path.GetDirectoryName(vinylArt)!);
            using (var red = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8))
            {
                red.Fill(Colors.Red);
                red.SavePng(vinylArt);
            }
            string? oldVinyl = _music.Album?.Vinyl;
            _database.Music.SetArt(lights.Id, MusicArt.Vinyl, vinylArt);
            PlayingAlbumChanged(lights.Id);
            Require(_music.Album?.Vinyl is { } newVinyl && newVinyl != oldVinyl && newVinyl == _database.Music.Album(lights.Id)?.Vinyl,
                "the player reads the playing album again when its art changes");
            File.Delete(vinylArt);
            // The sleeve on its stand keeps clear of the turntable, and the turntable of the wall behind it.
            var nowPlaying = FindChildrenIn<Node3D>(browser).Single(node => node.Name == "ShelfNowPlaying");
            var deckNode = Node("ShelfTurntable");
            Require(nowPlaying.GlobalPosition.X - SleeveSize / 2 > deckNode.GlobalPosition.X + 2.25f + 0.05f
                && deckNode.GlobalPosition.Z - 1.9f > ((Node3D)Node("ShelfBackWall")).GlobalPosition.Z + 0.3f,
                "the sleeve stands clear of the turntable, and the turntable clear of the wall");
            var platter = Node("ShelfPlatter");
            float turn = platter.Rotation.Y;
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            Require(!Mathf.IsEqualApprox(turn, platter.Rotation.Y), "the platter turns while the music plays");
            Require(!FindChildrenIn<PanelContainer>(browser).Any(panel => panel.Name == "ShelfTurntableControls"), "no floating controls stand over the turntable");
            Require(FindChildrenIn<HFlowContainer>(browser).Single(flow => flow.Name == "ShelfRecordHints") is { Visible: true } chips
                && chips.GetChildCount() >= 3 && !FindChildrenIn<Label>(browser).Single(label => label.Name == "ShelfModeHint").Visible,
                "the cabinet's hints are keys and words like those of the shell");
            if (DisplayServer.GetName() != "headless")
            {
                // The visual check uses a regular window, where the cabinet and the turntable are in full view.
                var window = GetWindow();
                var compact = window.Size;
                window.Size = new Vector2I(1280, 720);
                await Frame();
                await Capture("shelf-turntable");
                await Tap((JoyButton)_controls.Back);
                await Capture("shelf-records");
                await Tap(JoyButton.DpadUp);
                window.Size = compact;
                await Frame();
            }

            // The songs go round (instrucción del usuario, 2026-12-14): up from the first is the last, down from the last the first.
            var songList = FindChildrenIn<ItemList>(browser).Single(list => list.Name == "ShelfRecordTracks");
            Require(songList.Visible && songList.ItemCount >= 2, $"the turntable shows the album's songs ({songList.ItemCount})");
            int songAt = songList.GetSelectedItems() is { Length: 1 } chosenSong ? chosenSong[0] : 0;
            for (int up = 0; up <= songAt; up++)
                await Tap(JoyButton.DpadUp);
            Require(songList.IsSelected(songList.ItemCount - 1), "up from the first song goes to the last one");
            await Tap(JoyButton.DpadDown);
            Require(songList.IsSelected(0) && songList.Visible, "down from the last song goes to the first one, not to the vinyls");
            for (int down = 0; down < songAt; down++)
                await Tap(JoyButton.DpadDown);

            // A new song is immediate: the record stays where it is (R9-05.2).
            var onPlatter = Node("ShelfPlatter").GetNode("VinylRecord");
            _music.Next();
            await Frame();
            Require(Node("ShelfPlatter").GetNodeOrNull("VinylRecord") == onPlatter && Mathf.IsEqualApprox(Node("ShelfTonearm").RotationDegrees.Y, -30f, 0.5f),
                "changing song keeps the record on the platter without animating");
            _music.Previous();

            // Back from the turntable returns to the compartment it was reached from.
            await Tap((JoyButton)_controls.Back);
            Require(Title().Text == lights.Title && InfoButton("ShelfInspect").Text == T("Inspeccionar vinilo", "Inspect record")
                && _interfaceBrowser == browser, "Back from the turntable returns to the albums compartment");
            // User's instruction (2026-12-13): Confirm on the sleeve of the album playing goes up to the turntable without
            // starting it again.
            long songBefore = _music.Track!.Id, positionBefore = _music.PositionMs;
            await Tap((JoyButton)_controls.Confirm);
            Require(deckCard.Visible && _music.Track?.Id == songBefore && _music.PositionMs >= positionBefore && !_music.Held,
                "the album already playing is not started again: Confirm only goes up to the turntable");
            await Tap((JoyButton)_controls.Back);
            // 2026-12-12: the options key on a sleeve opens the record's options; its images use the album's providers.
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            var vinylOptions = AllPopups().Single(popup => popup.Name == "VinylOptions" && popup.Visible);
            FindChildrenIn<UniversalRow>(vinylOptions).Single(row => row.Name == "VinylOptionsImages").EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
            var albumImages = AllPopups().Single(popup => popup.Name == "ResourceManager" && popup.Visible);
            Require(FindChildrenIn<Button>(albumImages).Count(tab => tab.Name.ToString().StartsWith("ResourceTabAlbum")) == 3
                && FindChildrenIn<Button>(albumImages).Any(tab => tab.Name == "ResourceTabAlbumVinyl" && tab.Text == T("Arte del vinilo", "Vinyl art"))
                && !FindChildrenIn<Button>(albumImages).Any(tab => tab.Name == "ResourceTabAlbumCd")
                && FindChildrenIn<Label>(albumImages).Any(label => label.Name == "ResourceTitle" && label.Text == lights.Title),
                "the record's options open the front cover, back cover and vinyl artwork");
            // 2026-12-18: the vinyl art tab searches photos of the record and cuts the record out of them; here the search
            // answers with a drawn photo (it never reaches a provider).
            var recordCandidates = SmokeRecordCandidates();
            var recordSearches = new List<(VinylAlbum Album, VinylSearchLevel Level)>();
            _vinylSearchOverride = (wanted, level, _) =>
            {
                recordSearches.Add((wanted, level));
                return Task.FromResult(recordCandidates);
            };
            try
            {
                InWindow<Button>(albumImages, "ResourceTabAlbumVinyl").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => FindChildrenIn<Button>(albumImages).Any(button => button.Name == "VinylResult0"), "the vinyl art tab searches by itself and shows the records found");
                Require(recordSearches.Count == 1 && recordSearches[0].Album.Title == lights.Title && recordSearches[0].Album.Artist == lights.Artist
                    && recordSearches[0].Level == VinylSearchLevel.Quick && !InWindow<Control>(albumImages, "ResourceResultsScroll").Visible,
                    "the vinyl art tab looks for the record itself with the album title and artist, at the quick level");
                var recordCard = InWindow<Button>(albumImages, "VinylResult0");
                Require(recordCard.AccessibilityName.StartsWith(T("Alta confianza", "High confidence")) && recordCard.AccessibilityName.Contains("MusicBrainz")
                    && FindChildrenIn<Button>(albumImages).Count(button => button.Name.ToString().StartsWith("VinylResult", StringComparison.Ordinal)
                        && button.Name.ToString()[11..].All(char.IsDigit)) == 1,
                    $"each record shows its confidence and provider; the CD in the photo is left out ({recordCard.AccessibilityName})");
                recordCard.EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                Require(InWindow<Control>(albumImages, "VinylPreview").Visible && !InWindow<Button>(albumImages, "VinylUse").Disabled
                    && InWindow<Control>(albumImages, "VinylCompareCurrent").IsVisibleInTree() && InWindow<Control>(albumImages, "VinylCompareProcessed").IsVisibleInTree(),
                    "a record opens beside the one in use, ready to use");
                InWindow<Button>(albumImages, "VinylViewCompare").EmitSignal(BaseButton.SignalName.Pressed);
                Require(InWindow<Control>(albumImages, "VinylCompareOriginal").IsVisibleInTree() && InWindow<Control>(albumImages, "VinylCompareProcessed").IsVisibleInTree()
                    && !InWindow<Control>(albumImages, "VinylCompareCurrent").IsVisibleInTree(), "the original photo and the processed record can be compared");
                await Tap((JoyButton)_controls.Back);
                Require(!InWindow<Control>(albumImages, "VinylPreview").Visible && albumImages.Visible, "Back returns from the preview to the records");
                InWindow<Button>(albumImages, "VinylDeep").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => recordSearches.Count == 2, "the deep search can be started by hand");
                Require(recordSearches[1].Level == VinylSearchLevel.Deep, "the deep search runs at the deep level");
                // User's instruction (2026-12-13): the back cover tab also offers the fronts, after the backs.
                _artworkSearchOverride = (query, request) => new ArtworkSearchResult(
                [
                    new("musicbrainz", request.Music == MusicArt.Back ? "Back" : "Front", new Uri($"https://coverartarchive.org/release/x/{request.Music}-500.jpg"),
                        new Uri($"https://coverartarchive.org/release/x/{request.Music}.jpg"), 1200, 1200, "", null) { Format = MusicFormat.Vinyl, Album = lights.Title, Match = 100 }
                ], [new ProviderOutcome("musicbrainz", ProviderOutcomeKind.Found, 1)]);
                // User's instruction (2026-12-18): the album's tabs also change with LB / RB and Q / E.
                Button AlbumTab() => FindChildrenIn<Button>(albumImages).Single(tab => tab.Name.ToString().StartsWith("ResourceTabAlbum") && tab.ButtonPressed && !tab.IsQueuedForDeletion());
                await Tap(JoyButton.LeftShoulder);
                Require(AlbumTab().Name == "ResourceTabAlbumBack", "LB moves to the album's previous tab");
                await PressKey(Key.Q);
                Require(AlbumTab().Name == "ResourceTabAlbumCover", "Q moves to the album's previous tab");
                await PressKey(Key.E);
                Require(AlbumTab().Name == "ResourceTabAlbumBack", "E moves to the album's next tab");
                await Tap(JoyButton.RightShoulder);
                Require(AlbumTab().Name == "ResourceTabAlbumVinyl", "RB moves to the album's next tab");
                InWindow<Button>(albumImages, "ResourceTabAlbumBack").EmitSignal(BaseButton.SignalName.Pressed);
                Require(InWindow<Label>(albumImages, "ResourceSection").Text == T("Contraportada", "Back cover"), "the album's section is titled by its part");
                Require(!InWindow<Control>(albumImages, "ResourceInterfaceFilter").Visible, "an album has no interface filter");
                InWindow<Button>(albumImages, "ResourceSearch").EmitSignal(BaseButton.SignalName.Pressed);
                await Frame();
                var backResults = FindChildrenIn<Button>(albumImages).Where(button => button.Name.ToString() is { Length: > 14 } name && name.StartsWith("ResourceResult") && name[14..].All(char.IsDigit)).ToList();
                Require(backResults.Count == 2 && backResults[0].AccessibilityName.EndsWith("Back") && backResults[1].AccessibilityName.EndsWith("Front")
                    && backResults[1].AccessibilityName.Contains(T("portada", "front cover")),
                    $"the back cover tab offers the backs, then the fronts marked as such ({string.Join(" | ", backResults.Select(button => button.AccessibilityName))})");
                InWindow<Button>(albumImages, "ResourceTabAlbumVinyl").EmitSignal(BaseButton.SignalName.Pressed);
            }
            finally { _artworkSearchOverride = null; }
            // The automatic choice of the record: a vinyl edition's picture is applied and remembered as automatic; then the
            // user's own choice is kept by «Complete the album».
            string recordPicture = Path.Combine(_dataDirectory, "record-auto.png");
            // Large enough for the automatic search, which leaves low quality images out (2026-12-13).
            using (var record = MusicCover(Colors.DarkGreen))
            {
                record.Resize(512, 512, Image.Interpolation.Nearest);
                record.SavePng(recordPicture);
            }
            var lightsBefore = _database.Music.Album(lights.Id)!;
            var autoRecord = new ArtworkCandidate("musicbrainz", lights.Title, new Uri("https://coverartarchive.org/release/x/r-500.jpg"),
                new Uri("https://coverartarchive.org/release/x/r.jpg"), 0, 0, "", null) { Format = MusicFormat.Vinyl, Album = lights.Title, Match = 100 };
            _musicAutoOverride = (query, art) => new MusicArtChoice(art, art == MusicArt.Vinyl ? autoRecord : null,
                [new ProviderOutcome("musicbrainz", art == MusicArt.Vinyl ? ProviderOutcomeKind.Found : ProviderOutcomeKind.NoImages, art == MusicArt.Vinyl ? 1 : 0)], 0);
            _artworkFetchOverride = (candidate, thumbnail) => (File.ReadAllBytes(recordPicture), ".png");
            try
            {
                var autoPart = InWindow<Button>(albumImages, "ResourceAutoPart");
                Require(autoPart.FocusMode != Control.FocusModeEnum.None && InWindow<Button>(albumImages, "ResourceAutoAlbum").Visible,
                    "the album's images offer the automatic choice of the part and of the whole album");
                autoPart.EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => _database.Music.ArtOrigin(lights.Id, MusicArt.Vinyl) is { Manual: false, Provider: "musicbrainz" },
                    "the automatic choice applies the vinyl edition's record and remembers it as automatic");
                Require(InWindow<Label>(albumImages, "ResourceStatus").Text.Contains(PartName(MusicArt.Vinyl)), "the automatic search says what it applied");
                Require(VinylArchive.Load(_dataDirectory, lights.Id) is { Manual: false, Provider: "musicbrainz" },
                    "the applied record keeps where it came from and how it was processed");
                _database.Music.SetArt(lights.Id, MusicArt.Cover, recordPicture);
                InWindow<Button>(albumImages, "ResourceAutoAlbum").EmitSignal(BaseButton.SignalName.Pressed);
                await Until(() => InWindow<Label>(albumImages, "ResourceStatus").Text.Contains(T("se conserva tu elección", "your choice is kept")),
                    "completing the album keeps the front the user chose");
                Require(_database.Music.ArtOrigin(lights.Id, MusicArt.Cover) is { Manual: true }, "the user's front stays theirs");
            }
            finally
            {
                _musicAutoOverride = null;
                _artworkFetchOverride = null;
                _vinylSearchOverride = null;
                foreach (var (art, media) in new[] { (MusicArt.Cover, lightsBefore.Cover), (MusicArt.Back, lightsBefore.Back), (MusicArt.Vinyl, lightsBefore.Vinyl) })
                {
                    string? path = media is null ? null : _database.GridMedia.PathOf(media);
                    _database.Music.SetArt(lights.Id, art, path is not null && File.Exists(path) ? path : null);
                }
            }
            await Tap((JoyButton)_controls.Back);
            await Until(() => !IsInstanceValid(albumImages) || !albumImages.Visible, "Back closes the record's images");
            await Frame();
            // Other albums can be inspected during playback; the turntable inspects the current sleeve.
            await Tap(JoyButton.DpadUp);
            Require(Title().Text == quest.Title, "up returns to the soundtracks compartment");
            await Tap(JoyButton.X);
            var inspection = GetChildren().OfType<Control>().Single(child => child.Name == "VinylInspection");
            Require(_music.Playing && _music.Album?.Id == lights.Id && FindChildrenIn<Label>(inspection).Any(label => label.Text.StartsWith(quest.Title)),
                "another album is inspected while the music keeps playing");
            // R9-03.4: preset views with the shoulders; the record view takes the record out.
            var held = FindChildrenIn<Node3D>(inspection).Single(node => node.Name == "InspectionTurntable");
            await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
            Require(Mathf.IsEqualApprox(held.RotationDegrees.Y, 180f, 1f), "the next view shows the sleeve's back");
            // The bumpers go through the compartment without closing (2026-12-18).
            Control Inspection() => GetChildren().OfType<Control>().Single(child => child.Name == "VinylInspection" && !child.IsQueuedForDeletion());
            if (FindChildrenIn<Button>(inspection).Single(button => button.Name == "InspectionNext").Visible)
            {
                await Tap(JoyButton.RightShoulder);
                Require(Inspection() != inspection && !FindChildrenIn<Label>(Inspection()).Any(label => label.Text == quest.Title), "a bumper shows the next record");
                await Tap(JoyButton.LeftShoulder);
                inspection = Inspection();
                Require(FindChildrenIn<Label>(inspection).Any(label => label.Text == quest.Title), "the other bumper comes back to the record");
                GD.Print("Controller smoke: inspection neighbours OK (Shelf records).");
            }
            // The record view takes the record out, as a disc out of its case.
            for (int step = 0; step < 4 && !FindChildrenIn<Button>(inspection).Single(button => button.Name == "InspectionViewPreset3").GetMeta("prism_on").AsBool(); step++)
                await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            await ToSignal(GetTree().CreateTimer(1.3), SceneTreeTimer.SignalName.Timeout);
            var vinyl = FindChildrenIn<Node3D>(inspection).Single(node => node.Name == "VinylRecord");
            Require(vinyl.GetParent().Name == "InspectionHeld"
                && FindChildrenIn<Button>(inspection).Single(button => button.Name == "InspectionPlay").Text == T("Poner en la tornamesa", "Put on the turntable"),
                "the record view takes the record out, ready for the turntable");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            await Until(() => !IsInstanceValid(inspection) || inspection.IsQueuedForDeletion(), "Back puts the record away, then closes the inspection");
            Require(FindChildrenIn<SubViewportContainer>(browser).Any(view => view.HasFocus()), "the Shelf keeps the focus after the inspection (P-R0-04)");
            // The songs last two seconds: one that ended by itself just before Confirm left the cursor on another, which played instead of pausing.
            var repeated = _music.Queue.Repeat;
            _music.SetRepeat(MusicRepeat.One);
            await Tap(JoyButton.DpadUp);
            Require(Title().Text == lights.Title && InfoButton("ShelfPlay").Text == T("Pausa", "Pause"), "up again reaches the turntable with the current album");
            // The record on the turntable, inspected and put back on it, keeps playing where it was.
            await Tap(JoyButton.X);
            var onDeck = GetChildren().OfType<Control>().Single(child => child.Name == "VinylInspection" && !child.IsQueuedForDeletion());
            var heardBefore = _music.Track;
            FindChildrenIn<Button>(onDeck).Single(button => button.Name == "InspectionPlay").EmitSignal(BaseButton.SignalName.Pressed);
            Require((!IsInstanceValid(onDeck) || onDeck.IsQueuedForDeletion()) && _music.Playing && _music.Album?.Id == lights.Id && _music.Track == heardBefore,
                "putting the current record on the turntable closes the inspection and keeps the song");
            await Frame();
            await Tap((JoyButton)_controls.Confirm);
            Require(!_music.Playing, "Confirm on the turntable pauses");
            _music.SetRepeat(repeated);
            // Left and right no longer change the song (right goes to the controls, 2026-12-13); up and down move along the
            // list and Confirm plays the one chosen.
            var heard = _music.Track;
            await Tap(JoyButton.DpadRight);
            Require(_music.Track == heard && !_music.Playing, "right on the turntable goes to the controls without changing the song");
            await Tap((JoyButton)_controls.Back);
            int before = _music.Queue.Current;
            await Tap(before < 2 ? JoyButton.DpadDown : JoyButton.DpadUp);
            Require(_music.Track == heard && !_music.Playing && songs.IsSelected(before < 2 ? before + 1 : before - 1), "moving along the list does not play yet");
            await Tap((JoyButton)_controls.Confirm);
            Require(_music.Playing && _music.Queue.Current == (before < 2 ? before + 1 : before - 1), "Confirm plays the song chosen in the list");
            _music.Toggle();

            // R9-05.3: another album swaps the records with the animation: the old one goes back, the new one comes out.
            var previous = Node("ShelfPlatter").GetNode("VinylRecord");
            _music.Play(_database.Music.Tracks(quest.Id).Select(track => track.Id).ToArray());
            await Frame();
            Require(_music.Album?.Id == quest.Id && FindChildrenIn<Node3D>(browser).Any(node => node.Name == "ShelfRetiringRecord")
                && Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is null, "a new album first takes the previous record back");
            // The whole swap takes about four and a half seconds; the music plays meanwhile.
            bool Swapped() => Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is { } swapped && swapped != previous && Node("ShelfTonearmLift").RotationDegrees.X > 1.1f;
            for (int wait = 0; wait < 160 && !Swapped(); wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            Require(Swapped() && _music.Album?.Id == quest.Id, "the new album's record is placed and the needle lowered");
            Require(!FindChildrenIn<Node3D>(browser).Any(node => node.Name == "ShelfRetiringRecord" && !node.IsQueuedForDeletion()), "the previous record is gone");
            _music.Toggle();
            await Tap((JoyButton)_controls.Back);
            await Tap(JoyButton.LeftShoulder);
            Require(InfoButton("ShelfInspect").Text == T("Inspeccionar caja", "Inspect box"), "the left shoulder from the sleeves returns to the games");

            // The cabinet look is customisable.
            var look = await OpenEditPanel("Records");
            PanelStep(look, "ShelfEditCabinetMaterial", (int)ShelfMaterial.Metal);
            // R9-04.1: three turntable models.
            var model = InWindow<GridStepper>(look, "ShelfEditTurntable");
            model.GrabFocus();
            await Frame();
            var deckCamera = FindChildrenIn<Camera3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfCamera");
            var deckAt = FindChildrenIn<Node3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfPlatter").GlobalPosition;
            Require(CameraGoal(deckCamera).Y > deckAt.Y + 0.5f && Mathf.Abs(CameraGoal(deckCamera).X - deckAt.X) < 1.5f,
                "choosing the turntable's model aims the camera at the turntable");
            model.Choose(5);
            Require(Enum.GetValues<TurntableStyle>().Length == 3 && model.Index == 2, "three turntable models are offered");
            PanelStep(look, "ShelfEditTurntable", (int)TurntableStyle.Dj);
            await SaveEdit(look);
            Require(_database.Music.GetPreferences(profile.Id).Cabinet.Material == ShelfMaterial.Metal, "the record cabinet material is saved");
            await Frame();
            Require(_database.Music.GetPreferences(profile.Id).Turntable == TurntableStyle.Dj && (int)Node("ShelfTurntable").GetMeta("style") == (int)TurntableStyle.Dj
                && FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).Any(node => node.Name == "TurntablePitchFader")
                && Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is not null, "the DJ turntable replaces the classic one and keeps the record");
            _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { Cabinet = MusicPreferences.Default.Cabinet, Turntable = TurntableStyle.Classic });

            // Stopping clears the turntable.
            _music.Stop();
            await Frame();
            Require(Node("ShelfPlatter").GetNodeOrNull("VinylRecord") is null || Node("ShelfPlatter").GetNode("VinylRecord").IsQueuedForDeletion(),
                "stopping the music takes the record off the turntable");

            // Reduced motion places the record at once and keeps the platter still.
            _store.UpdateSettings(profile.Id, settings with { Display = settings.Display with { ReduceMotion = true } });
            ShowShelf(_store.GetActiveProfile()!);
            await Frame();
            _music.Play(_database.Music.Tracks(lights.Id).Select(track => track.Id).ToArray());
            await Frame();
            var still = Node("ShelfPlatter");
            float angle = still.Rotation.Y;
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            Require(still.GetNodeOrNull("VinylRecord") is not null && Mathf.IsEqualApprox(angle, still.Rotation.Y)
                && Mathf.IsEqualApprox(Node("ShelfTonearm").RotationDegrees.Y, -30f, 0.5f), "reduced motion shows the record in place without turning");
            _music.Stop();
            _store.UpdateSettings(profile.Id, settings);
            ShowShelf(_store.GetActiveProfile()!);
            await Frame();
        }


        // Saves what a viewport shows when PROJECT_LAUNCHER_CAPTURE_DIR is set, for visual review on a desktop run.
        async Task Capture(string name)
        {
            string? folder = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder) || DisplayServer.GetName() == "headless")
                return;
            await Frame();
            await Frame();
            using var image = GetViewport().GetTexture().GetImage();
            Directory.CreateDirectory(folder);
            image.SavePng(Path.Combine(folder, name + ".png"));
        }

        // R1: every interface fills the window at each size and mode the desktop allows, with the hints and the focus
        // inside it; the text grows with large windows. With PROJECT_LAUNCHER_CAPTURE_DIR the redesign screenshots are
        // taken at 1920 × 1080 (a borderless window of exactly that size).
        async Task CheckResolutions()
        {
            var profile = _store.GetActiveProfile()!;
            var window = GetWindow();
            var game = _library.ListAll(profile.Id).First();
            (string Name, Action Show)[] interfaces =
            [
                ("Grid", () => ShowGrid(profile, -1, game.Id)), ("Shelf", () => ShowShelf(profile, game.Platform, game.Id)),
                ("XMB", () => ShowXmb(profile, null, game.Id))
            ];
            async Task CheckAll(string size)
            {
                foreach (var (name, show) in interfaces)
                {
                    show();
                    await Frame();
                    await Frame();
                    Rect2 screen = GetViewportRect(), area = _interfaceBrowser!.GetGlobalRect();
                    var focused = GetViewport().GuiGetFocusOwner();
                    var hints = _hintBar.GetChildren().OfType<Control>().Where(hint => hint.Visible).ToList();
                    Require(area.Position.IsEqualApprox(Vector2.Zero) && area.Size.IsEqualApprox(screen.Size), $"{name} fills the window at {size} ({area} in {screen})");
                    Require(hints.Count > 0 && hints.All(hint => screen.Grow(2).Encloses(hint.GetGlobalRect())), $"{name}'s hints fit the window at {size}");
                    Require(focused is not null && focused.IsVisibleInTree() && screen.Grow(2).Encloses(focused.GetGlobalRect().Intersection(screen)),
                        $"{name} keeps a visible focus at {size}");
                }
            }
            if (DisplayServer.GetName() == "headless")
            {
                await CheckAll("the headless size");
                return;
            }
            var originalMode = window.Mode;
            var originalSize = window.Size;
            window.Mode = Window.ModeEnum.Windowed;
            await Frame();
            foreach (var wanted in new Vector2I[] { new(1280, 720), new(1920, 1080), new(2560, 1080), new(2560, 1440), new(3840, 2160) })
            {
                window.Size = wanted;
                for (int frame = 0; frame < 30 && window.Size != wanted; frame++)
                    await Frame();
                await Frame();
                // The desktop may refuse a window larger than the screen; what was really tested is reported.
                GD.Print($"Resolution check: asked {wanted.X}x{wanted.Y}, window {window.Size.X}x{window.Size.Y}, text scale {_uiScale}.");
                await CheckAll($"{window.Size.X}x{window.Size.Y}");
                Require(Mathf.IsEqualApprox(_uiScale, UiScaleFor(GetViewportRect().Size)), $"the text scale follows the window at {window.Size}");
            }
            foreach (var mode in new[] { Window.ModeEnum.Fullscreen, Window.ModeEnum.ExclusiveFullscreen })
            {
                window.Mode = mode;
                for (int frame = 0; frame < 30; frame++)
                    await Frame();
                GD.Print($"Resolution check: {mode}, window {window.Size.X}x{window.Size.Y}, text scale {_uiScale}.");
                await CheckAll($"{mode} {window.Size.X}x{window.Size.Y}");
            }
            if (System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_CAPTURE_DIR") is { Length: > 0 })
            {
                window.Mode = Window.ModeEnum.Windowed;
                window.Borderless = true;
                window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
                window.Size = new Vector2I(1920, 1080);
                for (int frame = 0; frame < 30; frame++)
                    await Frame();
                GD.Print($"Redesign captures at {window.Size.X}x{window.Size.Y}.");
                // The captures show the usual appearance and the Xbox symbols of the approved example.
                var settings = profile.Settings;
                var controls = _controls;
                _store.UpdateSettings(profile.Id, settings with { Display = DisplayPreferences.Default });
                profile = _store.GetActiveProfile()!;
                ApplyControls(new ControlPreferences(ControllerSymbols.Xbox));
                SetInputKind(InputKind.Controller, device);
                _store.CompleteTutorial(profile.Id, LauncherInterface.Grid);
                _store.CompleteTutorial(profile.Id, LauncherInterface.Shelf);
                _store.CompleteTutorial(profile.Id, LauncherInterface.Xmb);
                async Task Shot(string name)
                {
                    for (int frame = 0; frame < 20; frame++)
                        await Frame();
                    await Capture(name);
                }
                ShowGrid(profile, -1, game.Id);
                await Shot("r1-grid");
                await Tap(LauncherInput.Button(ShortcutAction.Universal));
                await Shot("r1-universal-menu");
                await Tap((JoyButton)_controls.Back);
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Shot("r1-game-options");
                await Tap((JoyButton)_controls.Back);
                await Tap(LauncherInput.Button(ShortcutAction.Search));
                await Shot("r1-search");
                ShowShelf(profile, game.Platform, game.Id);
                await Shot("r1-shelf");
                ShowXmb(profile, null, game.Id);
                await Shot("r1-xmb");
                // R2: the universal menu, its submenus and windows, the selector and the wizard.
                async Task Menu(string shot, params string[] rows)
                {
                    await MenuTo(rows);
                    await Shot(shot);
                }
                async Task Clear()
                {
                    CloseAllWindows();
                    if (_menu is { } open)
                        FinishMenuClose(open);
                    for (int frame = 0; frame < 15; frame++)
                        await Frame();
                }
                ShowGrid(profile, -1, game.Id);
                await Menu("r2-01-menu-grid");
                await Clear();
                ShowShelf(profile, game.Platform, game.Id);
                await Menu("r2-02-menu-shelf");
                await Clear();
                ShowXmb(profile, null, game.Id);
                await Menu("r2-03-menu-xmb");
                await Menu("r2-04-switch-interface", "UniversalInterface");
                await Menu("r2-05-switch-user", "UniversalSwitchUser");
                await Menu("r2-06-settings", "UniversalUser");
                await Menu("r2-12-nested-audio", "UniversalAudio");
                await Clear();
                ShowGrid(profile, -1, game.Id);
                for (int frame = 0; frame < 10; frame++)
                    await Frame();
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Shot("r2-07-game-options");
                InWindow<Button>(Dialog("GameOptions"), "GameOptionsRemove").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Shot("r2-08-confirmation");
                await Clear();
                ShowNotice("CaptureNotice", NoticeKind.Error, T("No se pudo abrir el juego", "The game could not start"),
                    T("Windows no encontró el ejecutable. Comprueba que el juego sigue instalado.", "Windows could not find the executable. Check that the game is still installed."),
                    "System.ComponentModel.Win32Exception (2)", null);
                InWindow<Button>(Dialog("CaptureNotice"), "NoticeShowDetails").EmitSignal(BaseButton.SignalName.Pressed);
                await Shot("r2-09-notice");
                await Clear();
                ShowProfileSelector();
                await Shot("r2-10-profile-selector");
                ShowGrid(profile, -1, game.Id);
                await Frame();
                await MenuTo("UniversalUser", "SettingsSystem", "SystemWizard");
                await Shot("r2-11-wizard");
                await Clear();
                ShowGrid(profile, -1, game.Id);
                await Frame();
                window.Borderless = false;
                _store.UpdateSettings(profile.Id, settings);
                profile = _store.GetActiveProfile()!;
                ApplyControls(controls);
            }
            window.Mode = Window.ModeEnum.Windowed;
            window.Size = originalSize;
            window.Mode = originalMode;
            await Frame();
        }

        // R1: the common window layer: nested windows give the focus back in order, and an opener that was hidden or
        // freed meanwhile hands the focus to the interface instead of leaving the controller lost.
        async Task CheckWindowLayer(LauncherProfile profile)
        {
            ShowGrid(profile);
            await Frame();
            var surfaceFocus = GetViewport().GuiGetFocusOwner();
            Require(surfaceFocus is not null && _windowLayer.Count == 0, "the Grid starts with the focus and no window");
            var (outer, outerBody, _, outerClose) = CreatePreferencesDialog("LayerOuter", "Outer", surfaceFocus);
            var inner = new Button { Name = "LayerOpener", Text = "Inner" };
            outerBody.AddChild(inner);
            OpenPreferencesDialog(outer, new Vector2I(400, 300), inner);
            await Frame();
            var (nested, _, _, nestedClose) = CreatePreferencesDialog("LayerInner", "Inner", inner, over: outer);
            OpenPreferencesDialog(nested, new Vector2I(300, 200), nestedClose);
            await Frame();
            Require(_windowLayer.Count == 2 && _windowLayer.Active == nested, "nested windows are layered with the innermost active");
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(_windowLayer.Count == 1 && _windowLayer.Active == outer && inner.HasFocus(),
                $"closing the inner window returns the focus to its opener in the outer one ({_windowLayer.Count}, {_windowLayer.Active?.Name}, {outer.GuiGetFocusOwner()?.Name}, {GetViewport().GuiGetFocusOwner()?.Name})");
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(_windowLayer.Count == 0 && GetViewport().GuiGetFocusOwner() == surfaceFocus, "closing the outer window returns the focus to the Grid");

            // An opener freed while its window was open.
            var temporary = new Button { Name = "LayerTemporary", Text = "Temporary" };
            _interfaceBrowser!.AddChild(temporary);
            temporary.GrabFocus();
            var (orphan, _, _, orphanClose) = CreatePreferencesDialog("LayerOrphan", "Orphan", temporary);
            OpenPreferencesDialog(orphan, new Vector2I(300, 200), orphanClose);
            await Frame();
            temporary.QueueFree();
            await Frame();
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(_windowLayer.Count == 0 && WindowLayer.CanTakeFocus(GetViewport().GuiGetFocusOwner())
                && (_interface!.Surface == GetViewport().GuiGetFocusOwner() || _interface.Surface.IsAncestorOf(GetViewport().GuiGetFocusOwner()!)),
                $"a freed opener hands the focus to the interface ({GetViewport().GuiGetFocusOwner()?.Name})");

            // A hidden opener, and a row that cannot take the focus itself.
            var row = new HBoxContainer { Name = "LayerRow" };
            var rowButton = new Button { Name = "LayerRowButton", Text = "Row" };
            row.AddChild(rowButton);
            _interfaceBrowser!.AddChild(row);
            var (fromRow, _, _, fromRowClose) = CreatePreferencesDialog("LayerFromRow", "Row", row);
            OpenPreferencesDialog(fromRow, new Vector2I(300, 200), fromRowClose);
            await Frame();
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(rowButton.HasFocus(), "a row opener hands the focus to the control inside it");
            var (fromHidden, _, _, fromHiddenClose) = CreatePreferencesDialog("LayerFromHidden", "Hidden", rowButton);
            OpenPreferencesDialog(fromHidden, new Vector2I(300, 200), fromHiddenClose);
            await Frame();
            row.Hide();
            await Tap((JoyButton)_controls.Back);
            await Frame();
            Require(WindowLayer.CanTakeFocus(GetViewport().GuiGetFocusOwner()) && !rowButton.HasFocus(), "a hidden opener is never focused again");
            row.QueueFree();
            await Frame();
        }

        PopupPanel Dialog(string name) => AllPopups().Single(panel => panel.Name == name && panel.Visible);

        async Task Apply(PopupPanel dialog)
        {
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
        }

        // 2026-12-17: the Shelf's base below the lowest shelf, and its edit mode (hold the universal button or F4).
        async Task CheckShelfEditMode(LauncherProfile profile, ShelfDecoration sticker)
        {
            Label Title() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfSelectedTitle");
            Label Platform() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfSelectedPlatform");
            Label Hint() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfModeHint");
            Control Surface() => FindChildrenIn<SubViewportContainer>(_interfaceBrowser!).Single();
            Node3D Node(string name) => FindChildrenIn<Node3D>(_interfaceBrowser!).Single(node => node.Name == name);
            string baseTitle = T("Base del librero", "Bookcase base");
            async Task ToBase()
            {
                for (int step = 0; step < 12 && Title().Text != baseTitle; step++)
                    await Tap(JoyButton.DpadDown);
                Require(Title().Text == baseTitle, "down from the lowest shelf reaches the base");
            }
            async Task HoldUniversal()
            {
                var universal = LauncherInput.Button(ShortcutAction.Universal);
                Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = universal, Pressed = true });
                Input.FlushBufferedEvents();
                await ToSignal(GetTree().CreateTimer(GridHoldTime + 0.2), SceneTreeTimer.SignalName.Timeout);
                Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = universal, Pressed = false });
                Input.FlushBufferedEvents();
                await Frame();
                await Frame();
            }
            async Task EditMenuItem(int index)
            {
                await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
                await Until(() => AllPopups().Any(panel => panel.Name == "ShelfEditModeMenu" && panel.Visible), "Options in the edit mode opens its menu");
                var menu = Dialog("ShelfEditModeMenu");
                // At the base it also changes the decoration in view (2026-12-17).
                Require(FindChildrenIn<UniversalRow>(menu).Count() == (_shelfEditState?.Invoke() is { AtBase: true } ? 4 : 3),
                    "the edit mode's menu edits and adds decorations and finishes");
                FindChildrenIn<UniversalRow>(menu).Single(row => row.Name == $"ShelfEditModeMenuItem{index}").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
            }

            ShowShelf(profile, "Cloud");
            await Frame();
            Surface().GrabFocus();
            var camera = FindChildrenIn<Camera3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfCamera");
            float shelfHeight = 0;
            for (int step = 0; step < 12 && Title().Text != baseTitle; step++)
            {
                shelfHeight = CameraGoal(camera).Y;
                await Tap(JoyButton.DpadDown);
            }
            Require(Title().Text == baseTitle && Platform().Text.EndsWith("1/1", StringComparison.Ordinal)
                && Node($"ShelfDecoration{sticker.Id}").GetNodeOrNull("ShelfDecorationFocus") is not null && CameraGoal(camera).Y <= shelfHeight,
                $"down from the lowest shelf shows the base with its decoration selected ({Platform().Text}, {CameraGoal(camera).Y} ≤ {shelfHeight})");
            await Tap(JoyButton.DpadUp);
            Require(Title().Text != baseTitle && Node($"ShelfDecoration{sticker.Id}").GetNodeOrNull("ShelfDecorationFocus") is null, "up returns from the base to the lowest shelf");

            // Holding the universal button enters the edit mode; Confirm lifts, left and right move within the shelf.
            ShowShelf(profile, "Cloud");
            await Frame();
            Surface().GrabFocus();
            string first = Title().Text;
            int at = _database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud").Games.ToList().FindIndex(game => game.Title == first);
            await HoldUniversal();
            Require(_shelfEditState?.Invoke() is { Lifted: false } && _menu is null && Hint().Text.Length > 0,
                "holding the universal button enters the Shelf's edit mode without opening the menu");
            Require(HintText.Contains(T("Levantar", "Lift"), StringComparison.Ordinal), "the footer says Confirm lifts the game");
            await Tap((JoyButton)_controls.Confirm);
            Require(_shelfEditState?.Invoke() is { Lifted: true }, "Confirm lifts the game");
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadDown);
            var cloud = _database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud");
            Require(cloud.Games[at + 1].Title == first && Title().Text == first, $"right moves the lifted game along its shelf, and down keeps it there ({first}; {Title().Text}; {string.Join(", ", cloud.Games.Select(game => game.Title))}; {_shelfEditState?.Invoke()})");
            await Tap((JoyButton)_controls.Back);
            cloud = _database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud");
            Require(cloud.Games[at].Title == first && _shelfEditState?.Invoke() is { Lifted: false }, "Back returns the lifted game to its place and stays in the edit mode");
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            cloud = _database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud");
            Require(cloud.Games[at + 1].Title == first && _shelfEditState?.Invoke() is { Lifted: false }, "Confirm drops the game in its new place");

            // At the base, Confirm places the decoration in view, and Back returns to the edit mode.
            await ToBase();
            // The footer follows the edit mode on the next frames (it was checked too early at times).
            for (int frame = 0; frame < 10 && !HintText.Contains(T("Colocar", "Place"), StringComparison.Ordinal); frame++)
                await Frame();
            Require(_shelfEditState?.Invoke() is { AtBase: true } && HintText.Contains(T("Colocar", "Place"), StringComparison.Ordinal), $"the edit mode reaches the base ({_shelfEditState?.Invoke()}; {HintText})");
            await Tap((JoyButton)_controls.Confirm);
            Require(_shelfEditState?.Invoke() is null && Hint().Text.Contains(T("Decorar", "Decorate"), StringComparison.Ordinal), "Confirm on a decoration places it");
            await Tap(JoyButton.DpadRight);
            Require(_database.Shelves.Decorations(profile.Id).Single().X == Math.Min(sticker.X + 20, ShelfStore.MaxDecorationX), "the decoration moves from the edit mode");
            await Tap((JoyButton)_controls.Back);
            Require(_shelfEditState?.Invoke() is { AtBase: true, Lifted: false } && ShownPanel() is null, "Back from placing returns to the edit mode at the base");

            // The edit mode's menu at the base: change the decoration in view, which shows on the base as it changes.
            await EditMenuItem(1);
            await Until(() => AllPopups().Any(panel => panel.Name == "ShelfDecorationEditor" && panel.Visible), "the menu changes the decoration at the base");
            var editor = Dialog("ShelfDecorationEditor");
            Require(!FindChildrenIn<Button>(editor).Any(button => button.Name.ToString().StartsWith("ShelfDecorationKind", StringComparison.Ordinal)),
                "an existing decoration keeps what it is");
            // Sticker → framed print (the finishes go sticker, framed, plain).
            FindChildrenIn<GridStepper>(editor).Single(stepper => stepper.Name == "ShelfDecorationFinish").Step(1);
            await Frame();
            Require(Node($"ShelfDecoration{sticker.Id}").GetNodeOrNull("ShelfDecorationFrameTop") is not null
                && Node($"ShelfDecoration{sticker.Id}").GetNodeOrNull("ShelfDecorationMat") is not null, "the framed print shows on the base while it is chosen");
            await Capture("shelf-decoration-framed");
            await Apply(editor);
            await Until(() => _windowLayer.Count == 0, "saving closes the decoration editor");
            var framed = _database.Shelves.Decorations(profile.Id).Single();
            Require(framed.Finish == ShelfDecorationFinish.Framed && framed.X == Math.Min(sticker.X + 20, ShelfStore.MaxDecorationX)
                && _shelfEditState?.Invoke() is { AtBase: true }, "the finish is kept, the decoration stays in its place and the edit mode goes on");
            // Add a decoration (Back closes its window) and finish.
            await EditMenuItem(2);
            await Until(() => AllPopups().Any(panel => panel.Name == "ShelfDecorationEditor" && panel.Visible), "the menu adds a decoration");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes the new decoration's window");
            Require(_shelfEditState?.Invoke() is not null && _database.Shelves.Decorations(profile.Id).Count == 1
                && FindChildrenIn<Node3D>(_interfaceBrowser!).All(node => node.Name != "ShelfDecoration0"), "closing the window keeps the edit mode and adds nothing");
            await EditMenuItem(0);
            Require(Hint().Text.Contains(T("Decorar", "Decorate"), StringComparison.Ordinal), "the menu edits the decorations");
            await Tap((JoyButton)_controls.Back);
            await EditMenuItem(3);
            Require(_shelfEditState?.Invoke() is null && Hint().Text == "", "the menu finishes the edit mode");

            // F4 enters it from the keyboard, and Back ends it.
            await Tap(JoyButton.DpadUp);
            await PressKey(GridEditKey);
            Require(_shelfEditState?.Invoke() is not null, "F4 enters the Shelf's edit mode");
            await Tap((JoyButton)_controls.Back);
            Require(_shelfEditState?.Invoke() is null && _interfaceBrowser?.Name == "ShelfBrowser", "Back ends the edit mode");
            await Capture("shelf-base");
        }

        async Task CheckShelfOptions(LauncherProfile profile)
        {
            Label Title() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfSelectedTitle");
            Label Platform() => FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfSelectedPlatform");
            Control Surface() => FindChildrenIn<SubViewportContainer>(_interfaceBrowser!).Single();
            Node3D Node(string name) => FindChildrenIn<Node3D>(_interfaceBrowser!).Single(node => node.Name == name);
            string[] Shelves() => _database.Shelves.Rows(profile.Id).Select(row => row.Name).ToArray();

            // A manual collection becomes a shelf; a game is added to it from another shelf.
            await EditAction("Shelves", "ShelfEditNewCollection");
            // 2026-12-17: Back in a window opened from the panel returns to the panel, not to the room.
            await Tap((JoyButton)_controls.Back);
            var returned = await Returned("Shelves", "Back in the new collection's window returns to the panel");
            PanelPress(returned, "ShelfEditNewCollection");
            await Until(() => AllPopups().Any(window => window.Name == "ShelfCollectionEditor" && window.Visible), "the panel opens the new collection's window again");
            var editor = Dialog("ShelfCollectionEditor");
            await Apply(editor);
            Require(editor.Visible && FindChildrenIn<Label>(editor).Single(label => label.Name == "ShelfCollectionStatus").Text.Length > 0,
                "a collection without a name is rejected with an explanation");
            FindChildrenIn<LineEdit>(editor).Single(field => field.Name == "ShelfCollectionName").Text = "Favoritas";
            await Apply(editor);
            Require(Shelves().Contains("Favoritas") && Title().Text == "Favoritas" && Platform().Text == T("Estante vacío", "Empty shelf"),
                "the new collection is an empty shelf, selected");
            await CloseReturned("Shelves", "creating a collection returns to the panel");
            Require(Surface().HasFocus(), "closing the panel returns to the room");
            await Tap(JoyButton.DpadUp);
            string game = Title().Text;
            await ShelfOption("Añadir a una colección…", "Add to a collection…");
            FindChildrenIn<PrismLine>(Dialog("ShelfAddToCollection")).First().GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await CheckFinish("Apply", null);
            await Apply(Dialog("ShelfAddToCollection"));
            Require(_database.Shelves.Rows(profile.Id).Single(row => row.Name == "Favoritas").Games.Single().Title == game,
                "a game is added to the manual collection from its platform shelf");

            // Moving a game switches to the manual order.
            await Tap(JoyButton.DpadUp);
            Require(Title().Text == "Test game 00", "the first game of the platform shelf is selected");
            // 2026-12-17: «Mover juego» enters the edit mode with the game lifted; Confirm drops it and Back ends the mode.
            await ShelfOption("Mover juego", "Move game");
            Require(_shelfEditState?.Invoke() is { Lifted: true }, "Move game lifts the game in the edit mode");
            await Tap(JoyButton.DpadRight);
            var cloud = _database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud");
            Require(cloud.Games[1].Title == "Test game 00" && Title().Text == "Test game 00"
                && _database.Shelves.GetPreferences(profile.Id).Order == ShelfGameOrder.Manual, "right moves the game and keeps it selected");
            await Tap((JoyButton)_controls.Confirm);
            Require(_shelfEditState?.Invoke() is { Lifted: false }, "Confirm drops the game and the edit mode goes on");
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser?.Name == "ShelfBrowser" && _shelfEditState?.Invoke() is null
                && FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "ShelfModeHint").Text == "",
                "Back ends the edit mode without leaving the Shelf");
            await EditAction("Shelves", "ShelfEditMoveShelf");
            string[] order = Shelves();
            await Tap(JoyButton.DpadDown);
            await Tap((JoyButton)_controls.Confirm);
            Require(Shelves()[Array.IndexOf(order, "Cloud") + 1] == "Cloud" && _database.Shelves.GetPreferences(profile.Id).RowOrder == ShelfRowOrder.Manual,
                "down moves the shelf and Confirm ends the move mode");
            await CloseReturned("Shelves", "ending the move mode returns to the panel");

            // View and order: the automatic order returns.
            var view = await OpenEditPanel("Shelves");
            await Until(() => view.Position.X == 24, "the Shelf's panel stands at the left, with the room in view");
            PanelStep(view, "ShelfEditGameOrder", 0);
            PanelStep(view, "ShelfEditRowOrder", 0);
            await SaveEdit(view);
            Require(_database.Shelves.Rows(profile.Id).Single(row => row.Name == "Cloud").Games[0].Title == "Test game 00"
                && Shelves()[0] == "Cloud", "the automatic orders sort games by title and shelves by platform");

            // Room appearance and lighting.
            foreach (string category in Enum.GetNames<ShelfEditCategory>())
                await WalksInOrder(await OpenEditPanel(category), category);
            var roomDialog = await OpenEditPanel("Room");
            var roomCamera = FindChildrenIn<Camera3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfCamera");
            float roomHeight = CameraGoal(roomCamera).Y;
            InWindow<GridStepper>(roomDialog, "ShelfEditRugMaterial").GrabFocus();
            await Frame();
            Require(CameraGoal(roomCamera).Y < roomHeight && roomCamera.GetMeta("goal", Vector3.Zero).AsVector3().Y == 6.5f,
                "editing the rug lowers the camera to the floor");
            InWindow<GridStepper>(roomDialog, "ShelfEditWallsMaterial").GrabFocus();
            await Frame();
            Require(CameraGoal(roomCamera).Y == roomHeight, "the walls bring the camera back up");
            PanelStep(roomDialog, "ShelfEditFurnitureMaterial", (int)ShelfMaterial.Metal);
            await EditColour(roomDialog, "ShelfEditWallsColor", "335577");
            PanelPress(roomDialog, "ShelfEditFloorTexture");
            await PickFile("ShelfEditFloorTextureBrowser", Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "fixture.png"));
            await Until(() => _windowLayer.Active == roomDialog && _database.Shelves.GetPreferences(profile.Id).Floor.Texture is { } floor
                && _database.GridMedia.PathOf(floor) is not null, "an own floor texture is imported and shown at once");
            await Frame();
            PanelPress(roomDialog, "ShelfEditFloorNoTexture");
            await SaveEdit(roomDialog);
            var stored = _database.Shelves.GetPreferences(profile.Id);
            Require(stored.Floor.Texture is null && stored.Furniture.Material == ShelfMaterial.Metal && stored.Walls.Color == "335577"
                && ((StandardMaterial3D)((MeshInstance3D)Node("ShelfLeftSide")).MaterialOverride).Metallic > 0.5f,
                "the furniture material and wall colour are saved and rebuilt");
            // 2026-12-12: options show their changes at once and the camera goes to what they edit; Cancel puts them back.
            var camera = FindChildrenIn<Camera3D>(_interfaceBrowser!).Single(node => node.Name == "ShelfCamera");
            float roomSize = CameraGoalSize(camera);
            var preview = await OpenEditPanel("Light");
            Require(CameraGoalSize(camera) >= roomSize, "the lighting category shows the whole room");
            InWindow<CheckButton>(preview, "ShelfEditShadows").ButtonPressed = false;
            await Frame();
            await Frame();
            Require(!((DirectionalLight3D)Node("ShelfLamp")).ShadowEnabled && _database.Shelves.GetPreferences(profile.Id).Shadows == false,
                "turning the shadows off is seen at once");
            FindChildrenIn<Button>(preview).Single(button => button.Name == "Cancel").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            await Frame();
            Require(((DirectionalLight3D)Node("ShelfLamp")).ShadowEnabled && _database.Shelves.GetPreferences(profile.Id).Shadows
                && Mathf.IsEqualApprox(CameraGoalSize(camera), roomSize, 0.05f), "Descartar puts the shadows and the camera back");
            var lightDialog = await OpenEditPanel("Light");
            // R5: afternoon, day and night; no automatic cycle.
            var moments = InWindow<GridStepper>(lightDialog, "ShelfEditDayCycle");
            moments.Choose(9);
            Require(moments.Index == 2, "the room light offers afternoon, day and night, without an automatic cycle");
            PanelStep(lightDialog, "ShelfEditTemperature", 0);
            InWindow<CheckButton>(lightDialog, "ShelfEditShadows").ButtonPressed = false;
            await SaveEdit(lightDialog);
            Require(_database.Shelves.GetPreferences(profile.Id) is { DayCycle: ShelfDayCycle.Night, LightTemperature: 2700, Shadows: false }
                && Node("ShelfCeilingLight").Visible && !Node("ShelfSun").Visible && !((DirectionalLight3D)Node("ShelfLamp")).ShadowEnabled,
                "night lighting turns the ceiling light on, the sun off and the shadows off");
            await Capture("shelf-night-metal");

            // The decorative base: a clock is added, moved, rotated, scaled and removed.
            await EditAction("Decoration", "ShelfEditAddDecoration");
            var add = Dialog("ShelfDecorationEditor");
            await Apply(add);
            Require(add.Visible && FindChildrenIn<Label>(add).Single(label => label.Name == "ShelfDecorationStatus").Text.Length > 0,
                "a sticker without an image is rejected");
            FindChildrenIn<Button>(add).Single(button => button.Name == "ShelfDecorationKindClock").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            // 2026-12-17: a clock is a small piece of furniture with the Grid's face, and its model decides where it goes.
            Require(!FindChildrenIn<GridStepper>(add).Any(stepper => stepper.Name.ToString() is "ShelfDecorationFinish" or "ShelfDecorationPlace")
                && FindChildrenIn<MeshInstance3D>(Node("ShelfDecoration0")).Any(node => node.Name == "ShelfClockDial")
                && Node("ShelfDecoration0").Position.Y > 5, "a clock has no finish and stands on top of the bookcase while it is chosen");
            var model = FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfClockModel");
            model.Choose(4);
            await Frame();
            Require(Node("ShelfDecoration0").Position.Y > 9 && FindChildrenIn<GridStepper>(add).Any(stepper => stepper.Name == "GridAnalogStyle"),
                "a wall clock hangs on the wall with the Grid's analogue dials");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfClockModel").Choose(0);
            await Frame();
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfClockFormat").Choose(2);
            await Frame();
            await Capture("shelf-clock-editor");
            await Apply(add);
            var placed = _database.Shelves.Decorations(profile.Id).Single();
            Require(placed is { Kind: GridWidgetKind.Clock, Place: ShelfDecorationPlace.Top, Clock: { Model: ShelfClockModel.Alarm, Digital.Use24Hour: true } }
                && Node($"ShelfDecoration{placed.Id}") is not null && Surface().HasFocus(),
                "the alarm clock stands on top of the bookcase and the decoration mode starts");
            // It starts at the left end of the top: room to grow first.
            for (int step = 0; step < 8; step++)
                await Tap(JoyButton.DpadRight);
            placed = _database.Shelves.Decorations(profile.Id).Single();
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadUp);
            await Tap(JoyButton.RightShoulder);
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 1 });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
            var moved = _database.Shelves.Decorations(profile.Id).Single();
            Require(moved.X == Math.Min(placed.X + 20, ShelfStore.MaxDecorationX) && moved.Y == placed.Y && moved.Rotation == 15 && moved.Scale > 1.05f
                && Mathf.IsEqualApprox(Node($"ShelfDecoration{placed.Id}").RotationDegrees.Y, 15),
                $"the controller moves a desk clock along the top, turns it towards the room and scales it ({placed.X}→{moved.X}, {moved.Y}, {moved.Rotation}°, ×{moved.Scale}, {Node($"ShelfDecoration{placed.Id}").RotationDegrees})");
            // 2026-12-17: a decoration never leaves its surface.
            Require(_shelfFitDecoration?.Invoke(moved with { X = ShelfStore.MaxDecorationX }) is { } inside && inside.X < ShelfStore.MaxDecorationX
                && _shelfFitDecoration(inside) == inside, "a clock pushed past the end of the bookcase stays on its top");
            await Capture("shelf-decorate");
            // 2026-12-12: the inspect button removes the decoration being placed.
            await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            Require(_database.Shelves.Decorations(profile.Id).Count == 0 && Surface().HasFocus(), "the inspect button removes the decoration while placing it");
            // A GIF sticker is copied to managed storage and animates on the base unless motion is reduced.
            string gif = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "widget fixture.gif");
            await EditAction("Decoration", "ShelfEditAddDecoration");
            add = Dialog("ShelfDecorationEditor");
            // 2026-12-17: the image can come from a game of the library instead of a file.
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfDecorationSource").Step(1);
            await Frame();
            Require(FindChildrenIn<Button>(add).Any(button => button.Name == "ShelfDecorationGame")
                && FindChildrenIn<GridStepper>(add).Any(stepper => stepper.Name == "ShelfDecorationArt"), "a game's logo, cover or icon can be the image");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfDecorationSource").Step(-1);
            await Frame();
            _shelfDecorationFile?.Invoke(gif);
            await Frame();
            Require(FindChildrenIn<MeshInstance3D>(Node("ShelfDecoration0")).Single(node => node.Name == "ShelfDecorationImage").MaterialOverride is ShaderMaterial,
                "the chosen GIF shows on the base as a die-cut sticker before it is placed");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfDecorationSize").Step(1);
            await Frame();
            await Capture("shelf-decoration-editor");
            await Apply(add);
            var sticker = _database.Shelves.Decorations(profile.Id).Single();
            var stickerNode = Node($"ShelfDecoration{sticker.Id}");
            Require(sticker is { Kind: GridWidgetKind.Image, Media: not null, Finish: ShelfDecorationFinish.Sticker, Scale: > 1.05f and <= 1.5f }
                && _shelfFitDecoration?.Invoke(sticker) == sticker
                && _shelfFitDecoration(sticker with { X = ShelfStore.MaxDecorationX, Y = 1 }) is { } kept && kept.X < ShelfStore.MaxDecorationX
                && _database.GridMedia.PathOf(sticker.Media) is not null
                && FindChildrenIn<MeshInstance3D>(stickerNode).Any(node => node.Name == "ShelfDecorationImage")
                && FindChildrenIn<Godot.Timer>(stickerNode).Any() != profile.Settings.Display.ReduceMotion,
                "a large GIF sticker is placed on the base and animates only without reduced motion");
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser?.Name == "ShelfBrowser" && FindChildrenIn<PanelContainer>(_interfaceBrowser!).Single(panel => panel.Name == "ShelfInfoPanel").Visible,
                "Back ends the decoration mode");
            await CloseReturned("Decoration", "ending the decoration mode returns to the panel");
            await CheckShelfEditMode(profile, sticker);
            // Outside the decoration mode "Remove decoration…" is still offered and asks which one.
            await EditAction("Decoration", "ShelfEditRemoveDecoration");
            var removeList = Dialog("ShelfRemoveDecoration");
            FindChildrenIn<UniversalRow>(removeList).Single(row => row.Name == "ShelfRemoveDecoration0").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Shelves.Decorations(profile.Id).Count == 0, "a decoration is removed from the list outside the decoration mode");
            await CloseReturned("Decoration", "removing a decoration returns to the panel");

            // 2026-12-17: a poster on the wall stays where the room's views show it whole, at the farthest zoom.
            await EditAction("Decoration", "ShelfEditAddDecoration");
            add = Dialog("ShelfDecorationEditor");
            _shelfDecorationFile?.Invoke(gif);
            await Frame();
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfDecorationPlace").Step(1);
            await Frame();
            await Apply(add);
            var poster = _database.Shelves.Decorations(profile.Id).Single();
            Require(poster.Place == ShelfDecorationPlace.Wall && _shelfFitDecoration?.Invoke(poster) == poster && Node($"ShelfDecoration{poster.Id}").Position.Y > 9,
                "a new poster hangs on the wall where the room shows it whole");
            for (int step = 0; step < 40; step++)
                await Tap(JoyButton.DpadUp);
            var highest = _database.Shelves.Decorations(profile.Id).Single();
            await Tap(JoyButton.DpadUp);
            Require(_database.Shelves.Decorations(profile.Id).Single() == highest && highest.Y < 1 && _shelfFitDecoration?.Invoke(highest) == highest,
                $"up stops at the highest place the room shows ({highest.Y})");
            await Tap((JoyButton)_controls.Back);
            await CloseReturned("Decoration", "placing a poster returns to the panel");
            _database.Shelves.DeleteDecoration(profile.Id, poster.Id);

            // 2026-12-24: «Cuadro en la pared» is one more decoration: framed and on the wall without choosing either.
            await EditAction("Decoration", "ShelfEditAddDecoration");
            add = Dialog("ShelfDecorationEditor");
            FindChildrenIn<Button>(add).Single(button => button.Name == "ShelfDecorationKindWallPicture").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            _shelfDecorationFile?.Invoke(gif);
            await Frame();
            await Apply(add);
            var picture = _database.Shelves.Decorations(profile.Id).Single();
            Require(picture is { Kind: GridWidgetKind.Image, Place: ShelfDecorationPlace.Wall, Finish: ShelfDecorationFinish.Framed }
                && Node($"ShelfDecoration{picture.Id}").Position.Y > 9, "a picture hangs framed on the wall");
            await Tap((JoyButton)_controls.Back);
            await CloseReturned("Decoration", "placing a picture returns to the panel");
            _database.Shelves.DeleteDecoration(profile.Id, picture.Id);

            // 2026-12-17: the last game stands on top of the bookcase as its real case, and the time played as a counter,
            // a scoreboard, a screen, a framed newspaper on the wall or a brass plaque on the base.
            await EditAction("Decoration", "ShelfEditAddDecoration");
            add = Dialog("ShelfDecorationEditor");
            FindChildrenIn<Button>(add).Single(button => button.Name == "ShelfDecorationKindLastGame").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(FindChildrenIn<Node3D>(Node("ShelfDecoration0")).Any(node => node.Name == "ShelfShowcaseBase") && Node("ShelfDecoration0").Position.Y > 5
                && !FindChildrenIn<GridStepper>(add).Any(stepper => stepper.Name == "ShelfDecorationPlace"),
                "the last game starts as a stand on top of the bookcase");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfLastGameCount").Choose(1);
            await Frame();
            await Apply(add);
            var stand = _database.Shelves.Decorations(profile.Id).Single();
            Require(stand is { Kind: GridWidgetKind.LastGame, Place: ShelfDecorationPlace.Top, Look: { LastGame: ShelfLastGameModel.Stand, Count: 3 } }
                && _shelfFitDecoration?.Invoke(stand) == stand, "the stand of the last three games stands whole on top of the bookcase");
            await Tap((JoyButton)_controls.Back);
            await CloseReturned("Decoration", "placing the stand returns to the panel");
            await EditAction("Decoration", "ShelfEditAddDecoration");
            add = Dialog("ShelfDecorationEditor");
            FindChildrenIn<Button>(add).Single(button => button.Name == "ShelfDecorationKindPlayTime").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(FindChildrenIn<MeshInstance3D>(Node("ShelfDecoration0")).Any(node => node.Name == "ShelfPlayTimeWindow") && Node("ShelfDecoration0").Position.Y > 5
                && FindChildrenIn<GridStepper>(add).Any(stepper => stepper.Name == "ShelfPlayTimePeriod"),
                "the time played starts as a mechanical counter with the Grid's options");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfPlayTimeModel").Choose(4);
            await Frame();
            Require(Node("ShelfDecoration0").Position.Y > 9, "the framed newspaper hangs on the wall");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfPlayTimeModel").Choose(0);
            await Frame();
            Require(Node("ShelfDecoration0").Position.Y < 3.4f && FindChildrenIn<MeshInstance3D>(Node("ShelfDecoration0")).Any(node => node.Name == "ShelfPlaque"),
                "the brass plaque is screwed on the base");
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfPlayTimeModel").Choose(3);
            await Frame();
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfPlayTimeStyle").Choose((int)PlayTimeStyle.Crt);
            FindChildrenIn<GridStepper>(add).Single(stepper => stepper.Name == "ShelfPlayTimePeriod").Choose((int)PlayTimePeriod.Week);
            await Frame();
            await Apply(add);
            var counter = _database.Shelves.Decorations(profile.Id).Single(item => item.Kind == GridWidgetKind.PlayTime);
            Require(counter is { Place: ShelfDecorationPlace.Top, Look: { PlayTime: ShelfPlayTimeModel.Screen, Counter: { Style: PlayTimeStyle.Crt, Period: PlayTimePeriod.Week } } }
                && _shelfFitDecoration?.Invoke(counter) == counter, "the screen keeps the Grid's style and period and stands beside the stand");
            await Tap((JoyButton)_controls.Back);
            await CloseReturned("Decoration", "placing the counter returns to the panel");
            // The stand shows the real case of the game played last, and up from the top shelf selects it.
            var played = _library.ListByPlatform("Windows").Single();
            _database.Sessions.Close(_database.Sessions.Begin(profile.Id, played.Id, DateTimeOffset.Now.AddHours(-2)));
            ShowShelf(profile);
            await Frame();
            await Frame();
            Require(FindChildrenIn<Node3D>(Node($"ShelfDecoration{stand.Id}")).Any(node => node.Name == "ShelfShowcaseCase0"),
                "the stand shows the real case of the last game");
            for (int step = 0; step < 12 && !Platform().Text.StartsWith(T("Encima", "On top"), StringComparison.Ordinal) && !Platform().Text.Contains(WidgetName(GridWidgetKind.LastGame, shelf: true), StringComparison.Ordinal); step++)
                await Tap(JoyButton.DpadUp);
            for (int step = 0; step < 6 && Title().Text != played.Title; step++)
                await Tap(step < 3 ? JoyButton.DpadRight : JoyButton.DpadLeft);
            Require(Title().Text == played.Title && FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name == "ShelfInspect").Visible,
                $"up from the top shelf selects the stand, with the last game to play or inspect ({Title().Text} · {Platform().Text})");
            await Capture("shelf-widgets-top");
            await Tap(JoyButton.DpadDown);
            Require(!Platform().Text.Contains(WidgetName(GridWidgetKind.LastGame, shelf: true), StringComparison.Ordinal), "down returns to the top shelf");
            foreach (var item in _database.Shelves.Decorations(profile.Id))
                _database.Shelves.DeleteDecoration(profile.Id, item.Id);
            ShowShelf(profile);
            await Frame();

            // A game leaves the collection, the collection is renamed, and deleting it asks first and removes its shelf.
            ShowShelf(profile, "Favoritas");
            await Frame();
            Require(Title().Text == _library.ListByPlatform("Windows").Single().Title, "the collection shelf shows its game");
            await ShelfOption("Quitar de esta colección", "Remove from this collection");
            Require(_database.Shelves.Rows(profile.Id).Single(row => row.Name == "Favoritas").Games.Count == 0
                && Platform().Text == T("Estante vacío", "Empty shelf"), "a game is removed from the manual collection");
            await EditAction("Shelves", "ShelfEditEditCollection");
            editor = Dialog("ShelfCollectionEditor");
            FindChildrenIn<LineEdit>(editor).Single(field => field.Name == "ShelfCollectionName").Text = "Favoritas del salón";
            await Apply(editor);
            Require(Shelves().Contains("Favoritas del salón") && Title().Text == "Favoritas del salón", "the collection is renamed and stays selected");
            await EditAction("Shelves", "ShelfEditDeleteCollection");
            await Apply(Dialog("ShelfDeleteCollection"));
            Require(!Shelves().Any(name => name.StartsWith("Favoritas", StringComparison.Ordinal)), "the collection is deleted after confirming");
            await CloseReturned("Shelves", "deleting a collection returns to the panel");
            _database.Shelves.SavePreferences(profile.Id, ShelfPreferences.Default);
        }

        async Task CheckMetadataBatch()
        {
            _database.Metadata.Preferences = new MetadataPreferences(MetadataMode.OnRequest, MetadataSources.Wikidata);
            foreach (string suffix in new[] { "alpha", "beta", "gamma" })
            {
                string title = $"Batch {suffix}";
                _library.Import(new GameImport(GameSource.Cloud, $"https://example.test/batch-{suffix}", "Cloud", Title: title));
                long id = _library.ListPage(title).Entries.Single().Id;
                _database.Metadata.Request(id, title, LauncherLanguage.English);
                await _database.Metadata.RunNextAsync(new FixtureMetadataProvider());
            }
            var games = _database.Metadata.ListPendingApprovals().Games;
            Require(games.Count == 3, "the batch contains only the three ready reviews");
            await MenuTo("UniversalLibrary", "LibraryMetadataReview");
            // 2026-12-14: the batch is a page; the games are a list, and Confirm on one marks its match.
            List<Button> BatchRows(string prefix) => FindChildrenIn<Button>(SmokeScreen).Where(button => button.Name.ToString().StartsWith(prefix, StringComparison.Ordinal)).ToList();
            bool Ticked(Button row) => FindChildrenIn<PrismTick>(row).Single().On;
            var pendingRows = BatchRows("BatchGame");
            var apply = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "BatchApply");
            Require(apply.Disabled && pendingRows[0].HasFocus() && FindChildrenIn<VBoxContainer>(SmokeScreen).Single(node => node.Name == "BatchFields").GetChildCount() > 1,
                "opening the batch applies no suggestions, focuses the game list and shows the match's fields");
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            Require(pendingRows[1].HasFocus(), "controller selects a second pending game");
            await Tap((JoyButton)_controls.Confirm);
            await CheckFinish("BatchApply", null);
            Require(Ticked(pendingRows[0]) && Ticked(pendingRows[1]) && !Ticked(pendingRows[2]), "Confirm on a game marks its match");
            Require(games.All(game => _database.Metadata.GetDetails(game.GameId).ReleaseYear == ""), "marking each game leaves the library intact");
            await FocusAndConfirm("Aplicar a 2 juegos", "Apply to 2 games");
            Require(games.Take(2).All(game => _database.Metadata.GetDetails(game.GameId).ReleaseYear == "2007")
                && _database.Metadata.GetDetails(games[2].GameId).ReleaseYear == "", "batch applies only controller-approved games");
            await Tap((JoyButton)_controls.Back);
            // R2: the batch was opened from the menu, which comes back on the same option over the interface.
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "library"
                && menu.Dialog.GuiGetFocusOwner()?.Name == "LibraryMetadataReview", "Back from the batch returns to the menu on its option");
            await PressMenuRow("LibraryMetadataEdit");
            await Tap((JoyButton)_controls.Confirm);
            await Tap(JoyButton.DpadDown);
            await Tap((JoyButton)_controls.Confirm);
            Require(BatchRows("EditBatchGame").Count(Ticked) == 2, "the controller marks two games");
            FindChildrenIn<Button>(SmokeScreen).Single(node => node.Name == "EditBatchFieldGameModes").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            FindChildrenIn<LineEdit>(SmokeScreen).Single(node => node.Name == "EditBatchValue").Text = "Coop fixture";
            await FocusAndConfirm("Revisar cambios", "Review changes");
            var review = AllPopups().Single(popup => popup.Name == "ConfirmMetadataEditBatch");
            CheckPreferenceFooter(review);
            Require(FindChildrenIn<ItemList>(review).Single().ItemCount == 2, "the manual confirmation lists the specific games");
            await Tap((JoyButton)_controls.Confirm);
            Require(games.All(game => _database.Metadata.GetDetails(game.GameId).GameModes == ""), "the manual update defaults to cancel");
            await FocusAndConfirm("Revisar cambios", "Review changes");
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            Require(games.Take(2).All(game => _database.Metadata.GetDetails(game.GameId) is { ReleaseYear: "2007", GameModes: "Coop fixture" })
                && _database.Metadata.GetDetails(games[2].GameId).GameModes == "", "the confirmed manual edit updates one field on the marked games only");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false }, "Back from the edit returns to the menu");
        }

        async Task CheckSteamImport()
        {
            string folder = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "Steam fixture");
            string apps = Path.Combine(folder, "steamapps");
            Directory.CreateDirectory(Path.Combine(apps, "common", "SteamFixture"));
            File.WriteAllText(Path.Combine(apps, "libraryfolders.vdf"), "\"libraryfolders\" {}");
            File.WriteAllText(Path.Combine(apps, "appmanifest_700.acf"), """
                "AppState" { "appid" "700" "name" "Steam fixture game" "StateFlags" "4" "installdir" "SteamFixture" }
                """);
            string cache = Path.Combine(folder, "appcache");
            Directory.CreateDirectory(cache);
            using (var binary = new BinaryWriter(File.Create(Path.Combine(cache, "appinfo.vdf"))))
            {
                byte[] body = [0, .. "appinfo\0"u8, 0, .. "common\0"u8, 1, .. "type\0game\0"u8, 8, 8, 8];
                binary.Write(0x07564428U);
                binary.Write(1U);
                binary.Write(700U);
                binary.Write((uint)(60 + body.Length));
                binary.Write(new byte[60]);
                binary.Write(body);
                binary.Write(0U);
            }

            await MenuTo("UniversalUser", "SettingsResources", "ResourcesRegion");
            await SelectRegion(null, 2);
            Require(_database.Preferences.GetArtworkRegion().Effective == ArtworkRegion.Spain, "the global artwork region is saved");
            await MenuTo("UniversalLibrary", "LibraryManage");
            await FocusAndConfirm("Añadir juego", "Add game");
            await FocusAndConfirm("Steam instalado", "Installed Steam games");
            FindChildrenIn<LineEdit>(SmokeScreen).Single().Text = folder;
            await FocusAndConfirm("Detectar juegos", "Detect games");
            var list = FindChildrenIn<VBoxContainer>(SmokeScreen).Single(node => node.Name == "SteamDetectedGames");
            var apply = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "ImportSubmit");
            await Until(() => list.GetChildCount() == 1 && !apply.Disabled, "Steam preview lists the identified game before saving");
            await Tap((JoyButton)_controls.Confirm);
            Require(apply.Disabled, "a game can be left out of the import");
            await Tap((JoyButton)_controls.Confirm);
            Require(!apply.Disabled, "and marked again");
            await CheckFinish("ImportSubmit", null);
            Require(_library.ListPage("Steam fixture game").Entries.Count == 0, "the Steam preview is read-only");
            var auto = FindChildrenIn<PrismToggle>(SmokeScreen).Single(node => node.Name == "StoreAutoRefresh");
            Require(!auto.ButtonPressed, "automatic refresh is opt-in");
            auto.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await FocusAndConfirm("Importar 1 juego", "Import 1 game");
            await Until(() => _library.ListPage("Steam fixture game").Entries.SingleOrDefault()?.Availability == GameAvailability.Installed
                && !auto.Disabled, "controller imports the Steam game into the real catalog");
            Require(_database.Steam.GetSettings()?.AutoRefresh == true, "the selected background refresh preference persists");
            auto.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _database.Steam.GetSettings()?.AutoRefresh == false, "the same screen can disable automatic refresh");
            await CloseAddGame();
            await PickLibraryFilter("LibrarySource", 4);
            var filtered = LibraryRows();
            Require(filtered.Count == 1 && filtered[0].AccessibilityName.StartsWith("Steam fixture game", StringComparison.Ordinal),
                "the controller applies the Steam source filter to the shared library");
            string libraryCache = Directory.CreateDirectory(Path.Combine(cache, "librarycache", "700")).FullName;
            using (var picture = Image.CreateEmpty(64, 36, false, Image.Format.Rgba8))
            {
                picture.Fill(Colors.Aqua);
                Require(picture.SaveJpg(Path.Combine(libraryCache, "library_hero.jpg")) == Error.Ok, "Steam artwork fixture is saved");
                Require(picture.SaveJpg(Path.Combine(libraryCache, "library_hero_spanish.jpg")) == Error.Ok, "Spanish Steam artwork fixture is saved");
                picture.Fill(Colors.Coral);
                Require(picture.SaveJpg(Path.Combine(libraryCache, "library_hero_latam.jpg")) == Error.Ok, "Latin American Steam artwork fixture is saved");
            }
            LibraryRows()[0].GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DetailsTabResources").GrabFocus();
            long steamGame = _library.ListPage(source: GameSource.Steam).Entries.Single().Id;
            await AddResource(null);
            await SelectRegion("ResourceRegion", 2);
            Require(_database.Preferences.GetArtworkRegion(steamGame).Effective == ArtworkRegion.LatinAmerica, "game artwork overrides the global region");
            InWindow<Button>(Dialog("ResourceImport"), "ResourceFromSteam").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var artDialog = AllPopups().Single(popup => popup.Name == "SteamArtwork");
            var (copy, _) = CheckPreferenceFooter(artDialog);
            await Tap(JoyButton.DpadDown);
            Require(copy.HasFocus(), "the controller reaches Copy from the Steam artwork selector");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !IsInstanceValid(artDialog) && _database.Resources.List(steamGame)
                .Any(resource => resource.Kind == ResourceKind.Background && resource.Name == "library_hero_latam.jpg"),
                "the controller copies the region-specific Steam background");
            await Tap((JoyButton)_controls.Back);

            async Task SelectRegion(string? from, int steps)
            {
                if (from is not null)
                {
                    InWindow<Button>(Dialog("ResourceImport"), from).GrabFocus();
                    await Tap((JoyButton)_controls.Confirm);
                }
                var popup = AllPopups().Single(panel => panel.Name == "ArtworkRegionDialog");
                var (applyRegion, _) = CheckPreferenceFooter(popup);
                await Tap((JoyButton)_controls.Confirm);
                for (int index = 0; index < steps; index++)
                    await Tap(JoyButton.DpadDown);
                await Tap((JoyButton)_controls.Confirm);
                var regions = InWindow<OptionButton>(popup, "ArtworkRegionPicker");
                await Until(() => !regions.GetPopup().Visible && regions.HasFocus(), "the list of regions closes on the one chosen");
                await Tap(JoyButton.DpadDown);
                Require(applyRegion.HasFocus(), $"the controller can confirm an artwork preference (focus on {GetViewport().GuiGetFocusOwner()?.Name}, region {regions.Selected})");
                await Tap((JoyButton)_controls.Confirm);
            }
        }

        async Task CheckEpicImport()
        {
            string root = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "epic");
            string manifests = Directory.CreateDirectory(Path.Combine(root, "Manifests")).FullName;
            string install = Directory.CreateDirectory(Path.Combine(root, "Installed")).FullName;
            File.WriteAllText(Path.Combine(install, "fixture.exe"), "Synthetic installation");
            File.WriteAllText(Path.Combine(manifests, "base.item"), System.Text.Json.JsonSerializer.Serialize(new
            {
                AppName = "Fixture", CatalogNamespace = "epic", CatalogItemId = "fixture", DisplayName = "Epic fixture game",
                InstallLocation = install, LaunchExecutable = "fixture.exe", AppCategories = new[] { "games" }, MainGameAppName = ""
            }));
            ShowLibrary(_store.GetActiveProfile()!);
            await Frame();
            // The library screen opens the same inspection, with the games around the selected one.
            LibraryRows()[0].GrabFocus();
            await Tap(LauncherInput.Button(ShortcutAction.Inspect));
            await CheckInspectionSteps("Library");
            await Tap((JoyButton)_controls.Back);
            Require(_inspection is null && LibraryRows()[0].HasFocus(), "Back returns from the inspection to the same game of the library");
            await FocusAndConfirm("Añadir juego", "Add game");
            await FocusAndConfirm("Epic Games instalado", "Installed Epic Games");
            FindChildrenIn<LineEdit>(SmokeScreen).Single().Text = manifests;
            await FocusAndConfirm("Detectar juegos", "Detect games");
            var detected = FindChildrenIn<VBoxContainer>(SmokeScreen).Single(node => node.Name == "EpicDetectedGames");
            await Until(() => detected.GetChildCount() == 1 && !AllPopups().Single(panel => panel.Name == "AddGame").GetMeta("busy").AsBool(), "the Epic manifest appears in the preview");
            Require(_library.ListPage(source: GameSource.Epic).Entries.Count == 0, "Epic detection leaves the library unchanged");
            await FocusAndConfirm("Importar 1 juego", "Import 1 game");
            await Until(() => _library.ListPage(source: GameSource.Epic).Entries.SingleOrDefault()?.Availability == GameAvailability.Installed,
                "the controller imports the detected Epic game");
            await CloseAddGame();
            await PickLibraryFilter("LibrarySource", 5);
            var filtered = LibraryRows();
            Require(filtered.Count == 1 && filtered[0].AccessibilityName.StartsWith("Epic fixture game", StringComparison.Ordinal),
                "the controller applies the Epic source filter");
        }

        async Task CheckImageEditor()
        {
            var active = _store.GetActiveProfile()!;
            const string title = "Image edit fixture";
            _library.Import(new GameImport(GameSource.Cloud, "https://example.test/image-editor", "Media", Title: title));
            var game = _library.ListPage(title).Entries.Single();
            string path = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "image-editor-fixture.png");
            using var original = Image.CreateEmpty(8, 6, false, Image.Format.Rgba8);
            original.Fill(Colors.Black);
            original.SetPixel(0, 4, Colors.Red);
            original.FillRect(new Rect2I(3, 1, 5, 5), Colors.Red);
            Require(original.SavePng(path) == Error.Ok, "image editing fixture saves");
            byte[] originalBytes = File.ReadAllBytes(path);
            var resources = _database.Resources;
            resources.Import(game.Id, ResourceKind.Icon, path);
            ShowMetadata(active, game, () => ShowLibrary(active, title));
            await Frame();
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DetailsTabResources").GrabFocus();
            await AddResource("ResourceFromCommons");
            Require(InWindow<Button>(Dialog("ResourceImport"), "ResourceImportSave").Disabled, "a Commons search cannot queue a file before selection");
            await Tap((JoyButton)_controls.Back);
            await ChooseResource("Icono", "Icon");

            var popup = await OpenEditor();
            var (save, cancel) = CheckPreferenceFooter(popup);
            Require(save.Disabled, "an untouched image does not produce a derivative");
            FindChildrenIn<HSlider>(popup).Single(slider => slider.Name == "ImageBrightness").Value = 50;
            Require(!save.Disabled, "a color adjustment enables saving");
            cancel.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(resources.ReadImageForEdit(game.Id, ResourceKind.Icon, 0)?.EditedHash is null,
                "cancelling leaves the original associated");

            popup = await OpenEditor();
            (save, _) = CheckPreferenceFooter(popup);
            var right = FindChildrenIn<Button>(popup).Single(button => button.Name == "RotateRight");
            right.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var margin = FindChildrenIn<HSlider>(popup).Single(slider => slider.Name == "CropMargin0");
            margin.GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(margin.Value == 1, "the controller trims one pixel at the left edge");
            for (int index = 0; index < 8; index++)
                await Tap(JoyButton.DpadDown);
            Require(save.HasFocus(), "the controller reaches Save from the crop adjustments");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !IsInstanceValid(popup) && resources.List(game.Id).Single().Edited,
                "the crop and rotation save to the selected resource");
            using var crop = DecodePresentationImage(resources.ReadPresentationImage(game.Id, ResourceKind.Icon)!)!;
            Require(crop.GetSize() == new Vector2I(5, 8) && crop.GetPixel(0, 0).IsEqualApprox(Colors.Red),
                "the presentation reads the edited dimensions and rotated pixel");

            popup = await OpenEditor();
            (save, _) = CheckPreferenceFooter(popup);
            FindChildrenIn<HSlider>(popup).Single(slider => slider.Name == "ImageScale").Value = 80;
            FindChildrenIn<HSlider>(popup).Single(slider => slider.Name == "ImageSaturation").Value = 0;
            save.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !IsInstanceValid(popup), "the second edit saves the scale");
            using var scaled = DecodePresentationImage(resources.ReadPresentationImage(game.Id, ResourceKind.Icon)!)!;
            Color adjusted = scaled.GetPixel(0, 4);
            Require(scaled.GetSize() == new Vector2I(4, 6) && adjusted.R > 0.1f && adjusted.R < 0.9f
                && Mathf.IsEqualApprox(adjusted.R, adjusted.G) && Mathf.IsEqualApprox(adjusted.R, adjusted.B),
                "scale and saturation are applied to the effective image");

            await FocusAndConfirm("Restaurar original", "Restore original");
            InWindow<Button>(Dialog("DataConfirm"), "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(resources.ReadPresentationImage(game.Id, ResourceKind.Icon)!.Bytes.SequenceEqual(originalBytes)
                && File.ReadAllBytes(path).SequenceEqual(originalBytes) && !resources.List(game.Id).Single().Edited,
                "restoring keeps the original bytes and removes the derivative association");

            async Task<PopupPanel> OpenEditor()
            {
                await FocusAndConfirm("Editar imagen", "Edit image");
                return AllPopups().Single(dialog => dialog.Name == "ImageEditor");
            }
        }

        async Task CheckCoverSplit()
        {
            var active = _store.GetActiveProfile()!;
            const string title = "Cover split fixture";
            _library.Import(new GameImport(GameSource.Cloud, "https://example.test/cover-split", "Media", Title: title));
            var game = _library.ListPage(title).Entries.Single();
            var resources = _database.Resources;
            string path = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "split-fixture.png");
            using var cover = Image.CreateEmpty(25, 12, false, Image.Format.Rgba8);
            cover.Fill(Colors.Green);
            cover.FillRect(new Rect2I(0, 0, 11, 12), Colors.Blue);
            cover.FillRect(new Rect2I(13, 0, 12, 12), Colors.Red);
            Require(cover.SavePng(path) == Error.Ok, "the full-cover fixture saves");
            byte[] original = File.ReadAllBytes(path);
            resources.Import(game.Id, ResourceKind.FullCover, path);
            ShowMetadata(active, game, () => ShowLibrary(active, title));
            await Frame();
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DetailsTabResources").GrabFocus();
            await ChooseResource("Carátula completa", "Full cover");

            await FocusAndConfirm("Dividir carátula", "Split cover");
            var popup = AllPopups().Single(dialog => dialog.Name == "CoverSplit");
            var (save, _) = CheckPreferenceFooter(popup);
            var left = FindChildrenIn<HSlider>(popup).Single(slider => slider.Name == "CoverLeftCut");
            Require(left.HasFocus() && left.Value == 11, "a proposed cut is ready when the split editor opens");
            await Tap(JoyButton.DpadRight);
            Require(left.Value == 12, "the controller moves the proposed cut by one pixel");
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            var reverse = FindChildrenIn<PrismToggle>(popup).Single(button => button.Name == "CoverFrontOnLeft");
            Require(reverse.HasFocus(), "the controller reaches cover orientation");
            await Tap((JoyButton)_controls.Confirm);
            // Save is beside the switch.
            await Tap(JoyButton.DpadRight);
            Require(save.HasFocus(), "the controller reaches Save after editing the cut");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !IsInstanceValid(popup) && resources.List(game.Id).Count == 4, "the three cover parts persist together");
            CheckPart(ResourceKind.FrontCover, 12, Colors.Blue);
            CheckPart(ResourceKind.Spine, 1, Colors.Green);
            CheckPart(ResourceKind.BackCover, 12, Colors.Red);
            Require(resources.ReadPresentationImage(game.Id, ResourceKind.FullCover)!.Bytes.SequenceEqual(original),
                "the complete cover remains unchanged");

            await FocusAndConfirm("Dividir carátula", "Split cover");
            popup = AllPopups().Single(dialog => dialog.Name == "CoverSplit");
            var (replace, cancel) = CheckPreferenceFooter(popup);
            Require(replace.Text is "Reemplazar las tres piezas" or "Replace the three parts", "existing parts get an explicit replacement action");
            cancel.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            CheckPart(ResourceKind.FrontCover, 12, Colors.Blue);

            void CheckPart(ResourceKind kind, int width, Color color)
            {
                using var part = DecodePresentationImage(resources.ReadPresentationImage(game.Id, kind)!)!;
                Require(part.GetSize() == new Vector2I(width, 12) && part.GetPixel(0, 0).IsEqualApprox(color),
                    $"the stored {kind} has the selected dimensions and pixels");
            }
        }

        async Task CheckLaunch()
        {
            var active = _store.GetActiveProfile()!;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string folder = Path.Combine(directory, "LaunchFixture");
            Directory.CreateDirectory(folder);
            string exe = Path.Combine(folder, "LaunchFixture.exe");
            File.Copy(Path.Combine(System.Environment.SystemDirectory, "whoami.exe"), exe, overwrite: true);
            _library.Import(new GameImport(GameSource.Windows, exe, "Windows"));
            var game = _library.ListPage("LaunchFixture").Entries.Single();
            _sessionPoll = TimeSpan.FromMilliseconds(100);
            ShowXmb(active, "Windows", game.Id);
            await Frame();
            Require(FindChildrenIn<Label>(_interfaceBrowser!).Single(label => label.Name == "XmbSelectedTitle").Text == "LaunchFixture",
                "XMB selects the game to launch");
            var surface = FindChildrenIn<Control>(_interfaceBrowser!).Single(node => node.Name == "XmbNavigation");
            Require(surface.HasFocus(), "XMB focuses the game to launch");
            // The music library pauses while a game runs and continues afterwards.
            var songs = _database.Music.Albums(null).SelectMany(album => _database.Music.Tracks(album.Id)).Select(track => track.Id).ToArray();
            _music.SetRepeat(MusicRepeat.All);
            _music.Play(songs);
            Require(_music.Playing, "music plays before launching a game");
            await Tap((JoyButton)_controls.Confirm);
            Require(_gameRunning || _database.Sessions.Get(active.Id, game.Id).Launches == 1, "XMB confirmation starts a tracked session directly");
            Require(!_gameRunning || !_music.Playing && _music.Suspended, "music pauses while the game runs");
            for (int wait = 0; wait < 100 && _gameRunning; wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            await Frame();
            Require(_music.Playing && !_music.Suspended, "music continues when the game ends");
            _music.Stop();
            Require(!_gameRunning && RenderingServer.RenderLoopEnabled && surface.HasFocus(),
                "the launcher draws again and returns focus to the same XMB game when it ends");
            Require(_database.Sessions.Get(active.Id, game.Id) is { Launches: 1, UnmeasuredLaunches: 0 } && LaunchStatusText().Contains("LaunchFixture"),
                "the session is recorded with its observed time");
            await OpenInterfaceDetails();
            var play = FindChildrenIn<Button>(SmokeScreen).SingleOrDefault(button => button.Name == "PlayGame");
            Require(play is not null && play.HasFocus() && play.Text is "Jugar" or "Play", "XMB Details opens the game with Play focused");
            Require(FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "PlayStats").Text.Contains(": 1"),
                "the details show the recorded session");
            Require(File.ReadAllText(Path.Combine(directory, "logs", "launch.log")).Contains($"game {game.Id} | Windows | Play | None"),
                "the successful launch is written to the technical log");
            await Tap((JoyButton)_controls.Back);
            Require(_interfaceBrowser is not null && FindChildrenIn<Label>(_interfaceBrowser).Single(label => label.Name == "XmbSelectedTitle").Text == "LaunchFixture",
                "Back returns to the launched game in XMB");
            await CheckInspection();
        }

        async Task CheckInspection()
        {
            var profile = _store.GetActiveProfile()!;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string rom = Path.Combine(Directory.CreateDirectory(Path.Combine(directory, "Inspection")).FullName, "Inspect Fixture (Disc 1).cue");
            File.WriteAllText(rom, "Synthetic cue sheet.");
            _library.Import(new GameImport(GameSource.Rom, rom, "PlayStation", Title: "Inspect Fixture"));
            var game = _library.ListPage("Inspect Fixture").Entries.Single();
            _database.Metadata.SaveDetails(game.Id, new GameDetails(DiscCount: "2", Developer: "Fixture Studio", Description: "Synthetic game."));
            // A second PlayStation game, for going to the next game without closing the inspection.
            string neighbourRom = Path.Combine(directory, "Inspection", "Neighbour Fixture.cue");
            File.WriteAllText(neighbourRom, "Synthetic cue sheet.");
            _library.Import(new GameImport(GameSource.Rom, neighbourRom, "PlayStation", Title: "Neighbour Fixture"));
            string fixture = Path.Combine(directory, "fixture.png");
            _database.Resources.Import(game.Id, ResourceKind.FrontCover, fixture);
            _database.Resources.Import(game.Id, ResourceKind.Disc, fixture);
            Control Overlay() => GetChildren().OfType<Control>().SingleOrDefault(child => child.Name == "GameInspection" && !child.IsQueuedForDeletion())!;
            string Facts() => string.Join("\n", FindChildrenIn<Label>(FindChildrenIn<Control>(Overlay()).Single(group => group.Name == "InspectionFormat")).Select(label => label.Text));
            bool Viewing(int view) => Action($"InspectionViewPreset{view}").GetMeta("prism_on").AsBool();
            Node3D Part(string name) => FindChildrenIn<Node3D>(Overlay()).Single(node => node.Name == name);
            Button Action(string name) => FindChildrenIn<Button>(Overlay()).Single(button => button.Name == name);
            var inspect = LauncherInput.Button(ShortcutAction.Inspect);

            ShowXmb(profile, "PlayStation", game.Id);
            await Frame();
            var xmbFocus = GetViewport().GuiGetFocusOwner();
            await Tap(inspect);
            Require(Overlay() is not null && FindChildrenIn<SubViewportContainer>(Overlay()).Single().HasFocus(),
                "the inspect button opens the shared 3D inspection from XMB with the view focused");
            Require(Part("Medium1") is not null && Part("Medium2") is not null && Part("FrontCover") is not null
                && FindChildrenIn<Node3D>(Overlay()).Count(node => node.Name == "DiscLabel") == 2
                && Facts().Contains(T("multidisco", "Multi-disc")),
                "a two-disc PlayStation game uses the multi-disc jewel case with its cover and every disc inside");
            Require(!FindChildrenIn<Node3D>(Overlay()).Any(node => node.Name == "BackCover"), "a surface without artwork stays empty");
            // 2026-12-18: the bumpers go to the previous and next game of the XMB without closing the inspection.
            Require(Action("InspectionNext").Visible && Action("InspectionPrevious").Visible, "the inspection offers the previous and next games of the XMB");
            {
                string Shown() => FindChildrenIn<Label>(Overlay()).First(label => label.GetParent().Name == "InspectionTitle").Text;
                await Tap(JoyButton.RightShoulder);
                Require(Overlay() is not null && Shown() != game.Title && FindChildrenIn<SubViewportContainer>(Overlay()).Single().HasFocus(),
                    "a bumper shows the next game without closing the inspection");
                await Tap(JoyButton.LeftShoulder);
                Require(Shown() == game.Title, "the other bumper comes back to the game");
                GD.Print("Controller smoke: inspection neighbours OK (XMB games).");
            }
            var turntable = Part("InspectionTurntable");
            // 2026-12-24: the D-pad goes along the options and the sticks turn the object, whatever has the focus.
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner() is Button && Mathf.IsZeroApprox(turntable.RotationDegrees.Y), "the D-pad goes to the options without turning the model");
            await Tap(JoyButton.DpadDown);
            Require(GetViewport().GuiGetFocusOwner() is Button { Name: var chosen } && chosen.ToString().StartsWith("Inspection", StringComparison.Ordinal), "and moves along them");
            await MoveStick(JoyAxis.LeftX, 1);
            await MoveStick(JoyAxis.LeftX, 0);
            Require(Mathf.IsEqualApprox(turntable.RotationDegrees.Y, 15), $"the left stick turns the model by steps from any option ({turntable.RotationDegrees.Y})");
            FindChildrenIn<SubViewportContainer>(Overlay()).Single().GrabFocus();
            await Tap(inspect);
            await Until(() => Mathf.IsEqualApprox(turntable.RotationDegrees.Y, 180) && Viewing(1),
                "the inspect button moves to the next view, named on its button");
            float distance = Part("InspectionCamera").Position.Z;
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 1 });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
            Require(Part("InspectionCamera").Position.Z < distance, "a trigger zooms in");
            Require(Action("InspectionPlay").Disabled, "a physical game cannot launch before its disc is taken out");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Mathf.IsEqualApprox(Part("CaseHinge").RotationDegrees.Y, -165), "Confirm opens the case");
            Require(Mathf.IsEqualApprox(Part("CaseLeaf").RotationDegrees.Y, -140) && Part("Medium2").GetParent().Name == "CaseLeaf",
                "the multi-disc case turns its leaf, which holds the second disc, instead of stacking the discs");
            await Tap((JoyButton)_controls.Confirm);
            // R4.2: the disc leaves its hub, the case slides left out of view and hides, and the disc waits at the centre.
            await Until(() => Part("Medium1").GetParent().Name == "InspectionHeld" && Part("Medium1").Position.Length() < 0.001f
                && !Part("InspectionTurntable").Visible && Part("InspectionTurntable").Position.X < -1 && !Action("InspectionPlay").Disabled,
                "Confirm takes the first disc to the centre, slides the case out of view and enables Play");
            Require(Action("InspectionMedia").Text.Contains('2'), "the next disc of a multi-disc game is offered");
            Action("InspectionMedia").EmitSignal(Button.SignalName.Pressed);
            await Until(() => Part("Medium2").GetParent().Name == "InspectionHeld" && Part("Medium2").Position.Length() < 0.001f
                && Part("Medium1").GetParent().Name == "InspectionModel" && Part("Medium1").Position.Z < 0.2f && !Part("InspectionTurntable").Visible,
                "the first disc goes home with the case, then the second leaves the leaf for the centre");
            await Tap((JoyButton)_controls.Back);
            await Until(() => Part("Medium2").GetParent().Name == "CaseLeaf" && Part("InspectionTurntable").Visible
                && Part("InspectionTurntable").Position.IsZeroApprox(), "the case comes back from the left and the second disc returns to the leaf");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Part("Medium1").GetParent().Name == "InspectionHeld", "Confirm takes out the first disc again");
            await Tap((JoyButton)_controls.Back);
            await Until(() => Part("Medium1").GetParent().Name == "InspectionModel" && Part("Medium1").Position.Z < 0.2f, "Back puts the disc away");
            await Tap((JoyButton)_controls.Back);
            await Until(() => Mathf.IsEqualApprox(Part("CaseHinge").RotationDegrees.Y, 0), "Back closes the case");
            await Tap((JoyButton)_controls.Back);
            Require(Overlay() is null && GetViewport().GuiGetFocusOwner() == xmbFocus && _interfaceBrowser?.Name == "XmbBrowser",
                "Back leaves the inspection and returns to the same XMB selection");

            ShowShelf(profile, "PlayStation", game.Id);
            await Frame();
            await Tap(inspect);
            Require(Overlay() is not null, "the inspect button opens the inspection from Shelf");
            await Tap(LauncherInput.Button(ShortcutAction.ViewOptions));
            Require(Action("InspectionOpen").HasFocus(), "Options moves focus to the inspection actions");
            var formatButton = Action("InspectionFormatButton");
            formatButton.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var dialog = AllPopups().Single(panel => panel.Name == "InspectionFormatDialog" && panel.Visible);
            var choice = FindChildrenIn<PrismChoice>(dialog).Single();
            Require(choice.First!.HasFocus() && choice.Selected == 0, "the format dialog starts on the automatic proposal");
            choice.Select(PhysicalFormats.All.ToList().FindIndex(format => format.Key == PhysicalFormats.CodeCardKey) + 1);
            var customDimensions = FindChildrenIn<PrismToggle>(dialog).Single(button => button.Name == "CustomDimensions");
            customDimensions.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var widthField = FindChildrenIn<LineEdit>(dialog).Single(field => field.Name == "PhysicalWidth");
            Require(customDimensions.ButtonPressed && widthField.IsVisibleInTree(), "Confirm on the check box shows the custom dimension fields");
            widthField.Text = "0";
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(dialog.Visible && !_database.PhysicalFormats.Assign(game).Manual
                && FindChildrenIn<Label>(dialog).Any(label => label.Text.Contains("600 mm")),
                "a dimension out of range is rejected with an explanation and keeps the dialog open");
            widthField.Text = "147,5";
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            string FormatText() => Facts();
            Require(FormatText().Contains(T("medidas personalizadas", "custom dimensions")) && FormatText().Contains("147"),
                "the format summary classifies custom dimensions");
            Require(_database.PhysicalFormats.Assign(game).Format is { Width: 147.5f, DimensionSource: DimensionSource.Custom }
                && Part("DecorativeCode") is Label3D code
                && code.Text.Contains(PhysicalFormats.DecorativeCode(game.Id)) && Part("BackMetadata") is Label3D back && back.Text.Contains("Fixture Studio")
                && !Action("InspectionPlay").Disabled && !Action("InspectionOpen").Visible,
                "a manual format change rebuilds the model as a booklet with metadata, a decorative code and direct play");
            // Unticking the custom dimensions restores the catalogue size of the chosen format.
            Action("InspectionFormatButton").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            dialog = AllPopups().Single(panel => panel.Name == "InspectionFormatDialog" && panel.Visible);
            customDimensions = FindChildrenIn<PrismToggle>(dialog).Single(button => button.Name == "CustomDimensions");
            Require(customDimensions.ButtonPressed, "the format dialog remembers the custom dimensions");
            customDimensions.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            FindChildrenIn<Button>(dialog).Single(button => button.Name == "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            // The booklet takes the proportions of the game's cover (2026-12-13), so its catalogue width follows the cover.
            float bookletWidth = _database.Resources.ImageSize(game.Id, ResourceKind.FrontCover) is { Width: > 0, Height: > 0 } cover
                ? PhysicalFormats.FitToCover(PhysicalFormats.Find(PhysicalFormats.CodeCardKey)!, cover.Width / (float)cover.Height).Width : 100;
            Require(_database.PhysicalFormats.Assign(game) is { Manual: true, Format: { Key: PhysicalFormats.CodeCardKey, DimensionSource: DimensionSource.Design } } resetBooklet
                && resetBooklet.Format.Width == bookletWidth
                && FormatText().Contains(T("plantilla virtual", "virtual template")) && FormatText().Contains(T("Fuente", "Source")),
                "resetting the custom dimensions restores the catalogue size and its source");
            Action("InspectionClose").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(Overlay() is null && _interfaceBrowser?.Name == "ShelfBrowser", "the Back action closes the inspection in Shelf");
            _database.PhysicalFormats.Choose(game.Id, null);

            ShowGrid(profile, 0);
            await Frame();
            var arrangement = _database.GridLayouts.Arrange(profile.Id, _database.Collections.List(profile.Id, GameFilter.All));
            int slot = arrangement.ToList().FindIndex(item => item?.Game?.Id == game.Id);
            ShowGrid(profile, -1, game.Id);
            await Frame();
            await Frame();
            GridTiles().FocusSlot(slot);
            await Tap(inspect);
            Require(Overlay() is not null && !_database.PhysicalFormats.Assign(game).Manual, "the inspect button opens the inspection from the Grid");
            // R2: Back closes the inspection (the old menu screen no longer replaces it).
            await Tap((JoyButton)_controls.Back);
            await Until(() => Overlay() is null, "Back closes the inspection");

            // A GLB that meets the contract replaces the procedural model; the procedural model itself serves as the fixture.
            var withFourDiscs = new GameDetails(DiscCount: "4", Developer: "Fixture Studio", Description: "Synthetic game.");
            _database.Metadata.SaveDetails(game.Id, withFourDiscs);
            ShowXmb(profile, "PlayStation", game.Id);
            await Frame();
            await Tap(inspect);
            string models = Directory.CreateDirectory(Path.Combine(directory, "models")).FullName;
            string glb = Path.Combine(models, "cd-jewel-multi.glb");
            // The fixture carries its own animations, distinct from the procedural ones: the lid opens to -120° and the
            // first disc rises instead of coming forward.
            var fixtureModel = Part("InspectionModel");
            var fixtureDisc = Part("Medium1");
            Vector3 discHome = fixtureDisc.Position;
            var included = new AnimationLibrary();
            Animation Included(Node3D node, bool rotation, float length)
            {
                var animation = new Animation { Length = length };
                int track = animation.AddTrack(rotation ? Animation.TrackType.Rotation3D : Animation.TrackType.Position3D);
                animation.TrackSetPath(track, fixtureModel.GetPathTo(node));
                if (rotation)
                {
                    animation.RotationTrackInsertKey(track, 0, Quaternion.Identity);
                    animation.RotationTrackInsertKey(track, length, Quaternion.FromEuler(new Vector3(0, Mathf.DegToRad(-120), 0)));
                }
                else
                {
                    animation.PositionTrackInsertKey(track, 0, discHome);
                    animation.PositionTrackInsertKey(track, length, discHome + new Vector3(0, 0.5f, 0));
                }
                return animation;
            }
            included.AddAnimation("Open", Included(Part("CaseHinge"), true, 0.3f));
            included.AddAnimation("Medium1Extract", Included(fixtureDisc, false, 0.3f));
            var fixturePlayer = new AnimationPlayer { Name = "FixtureAnimations" };
            fixtureModel.AddChild(fixturePlayer);
            fixturePlayer.AddAnimationLibrary("", included);
            var document = new GltfDocument();
            var state = new GltfState();
            Require(document.AppendFromScene(Part("InspectionModel"), state) == Error.Ok && document.WriteToFilesystem(state, glb) == Error.Ok,
                "the procedural jewel case exports to GLB");
            await Tap((JoyButton)_controls.Back);
            _database.Metadata.SaveDetails(game.Id, withFourDiscs with { DiscCount = "2" });
            await Tap(inspect);
            Require(Facts().Contains("cd-jewel-multi.glb")
                && Part("Medium2").Visible && !Part("Medium3").Visible && Part("FrontCover").Visible,
                "a GLB that meets the contract is used, with the game's discs and artwork");
            Require(Part("CaseBack") is MeshInstance3D caseBack && caseBack.GetActiveMaterial(0) is BaseMaterial3D { Roughness: < 0.3f },
                "the GLB keeps its own PBR material for the jewel case plastic");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Math.Abs(Part("CaseHinge").RotationDegrees.Y + 120) < 0.5f, "the GLB's own Open animation opens the case");
            await Tap((JoyButton)_controls.Confirm);
            // The disc follows the GLB's own animation, rests where it left it, and then goes to the centre as any other.
            await Until(() => Part("Medium1").GetParent().Name == "InspectionHeld" && !Part("InspectionTurntable").Visible
                && Part("Medium1").GetMeta("exit_position", Vector3.Zero).AsVector3() is var exit
                && exit.Y > discHome.Y + 0.45f && Math.Abs(exit.Z - discHome.Z) < 0.01f,
                "the GLB's own Medium1Extract animation takes the disc out before it goes to the centre");
            byte[] validModel = File.ReadAllBytes(glb);
            var lone = new GltfState();
            Require(new GltfDocument().AppendFromScene(Part("Medium1"), lone) == Error.Ok && new GltfDocument().WriteToFilesystem(lone, glb) == Error.Ok,
                "a disc alone exports to GLB");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            // The same model in a community package, chosen for the format, comes before the models folder.
            string modelPackage = Path.Combine(directory, "case-model" + PackageStore.Extension);
            PackageStore.Write(modelPackage, new PackageManifest("smoke.case-model", "Smoke case", "Smoke", "1.0", "CC0-1.0",
                [new PackageResource(PackageResourceType.Model, "Jewel", "models/package-case.glb", Format: "cd-jewel-multi")]),
                new Dictionary<string, byte[]> { ["models/package-case.glb"] = validModel });
            _database.Packages.Install(modelPackage);
            _database.Packages.Choose("model:cd-jewel-multi", ("smoke.case-model", "models/package-case.glb"));
            // Community content is suspended (R0): the chosen package model is kept but not used.
            await Tap(inspect);
            Require(!Facts().Contains("package-case.glb"),
                "a package model is not used while community content is suspended");
            await Tap((JoyButton)_controls.Back);
            // The preserved code still works with the switch on.
            LauncherFeatures.CommunityContent = true;
            await Tap(inspect);
            Require(Facts().Contains("package-case.glb")
                && Part("Medium2").Visible, "a format model chosen from a package is used in the inspection");
            await Tap((JoyButton)_controls.Back);
            LauncherFeatures.CommunityContent = LauncherFeatures.CommunityContentDefault;
            _database.Packages.Uninstall("smoke.case-model");
            await Tap(inspect);
            Require(Facts().Contains(T("Modelo procedural", "Procedural model"))
                && Part("CaseHinge") is not null, "a GLB without the contract pivots falls back to the procedural model");
            await Tap((JoyButton)_controls.Back);
            File.Delete(glb);

            string comic = Path.Combine(directory, "Inspection", "manual.cbz");
            using (var zip = System.IO.Compression.ZipFile.Open(comic, System.IO.Compression.ZipArchiveMode.Create))
            {
                using (var entry = zip.CreateEntry("page2.png").Open())
                    entry.Write(File.ReadAllBytes(fixture));
                using (var entry = zip.CreateEntry("page1.png").Open())
                    entry.Write(File.ReadAllBytes(fixture));
            }
            _database.Resources.Import(game.Id, ResourceKind.Manual, comic);
            ShowMetadata(profile, game, () => ShowGrid(profile, 0));
            await Frame();
            var detailsButton = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "InspectGame");
            detailsButton.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(Overlay() is not null, "the details screen opens the inspection");
            var manualButton = Action("InspectionManual");
            Require(manualButton.Visible, "a game with a manual offers to read it");
            manualButton.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var reader = AllPopups().Single(panel => panel.Name == "ManualReader" && panel.Visible);
            Label PageNumber() => FindChildrenIn<Label>(reader).Single(label => label.Name == "ManualPageNumber");
            // Pages are rendered in the background, so that turning them never starves the music.
            Task PageRendered() => Until(() => FindChildrenIn<TextureRect>(reader).Single(sheet => sheet.Name == "ManualPage").Texture is not null, "the manual page is rendered");
            await PageRendered();
            Require(FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualNext").HasFocus()
                && (PageNumber().Text == T("Página 1 de 2", "Page 1 of 2") || PageNumber().Text == T("Portada", "Cover")),
                "the manual opens on its first page with Next focused");
            await Tap(JoyButton.RightShoulder);
            Require(PageNumber().Text == T("Página 2 de 2", "Page 2 of 2"), "a bumper turns the manual page");
            await Tap((JoyButton)_controls.Confirm);
            Require(PageNumber().Text == T("Página 2 de 2", "Page 2 of 2"), "the last page does not go further");
            FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualClose").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require((!IsInstanceValid(reader) || !reader.Visible) && manualButton.HasFocus(), "closing the manual returns to the inspection actions");
            string pdfPath = Path.Combine(directory, "Inspection", "manual.pdf");
            File.WriteAllBytes(pdfPath, ProjectLauncher.Fixtures.ManualPdfFixture.TwoPages());
            _database.Resources.Import(game.Id, ResourceKind.Manual, pdfPath);
            await Tap((JoyButton)_controls.Confirm);
            reader = AllPopups().Single(panel => panel.Name == "ManualReader" && panel.Visible);
            var pdfPage = FindChildrenIn<TextureRect>(reader).Single(sheet => sheet.Name == "ManualPage");
            await PageRendered();
            Require(PageNumber().Text == T("Página 2 de 2", "Page 2 of 2"), "the PDF resumes at the saved page");
            await Tap(JoyButton.LeftShoulder);
            await Until(() => pdfPage.Texture!.GetHeight() > pdfPage.Texture.GetWidth(), "the previous PDF page is rendered");
            Require((PageNumber().Text == T("Página 1 de 2", "Page 1 of 2") || PageNumber().Text == T("Portada", "Cover")),
                "the previous PDF page has portrait geometry");
            float beforeZoom = pdfPage.Size.Y;
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 1 });
            await Frame();
            Require(pdfPage.Size.Y > beforeZoom, "the trigger zooms the PDF");
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.TriggerRight, AxisValue = 0 });
            await Tap(JoyButton.RightShoulder);
            await Tap((JoyButton)_controls.Back);
            Require(reader.Visible && FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualClose").Visible && pdfPage.Size.Y <= beforeZoom * 1.5f, "Back leaves the magnified page first");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Confirm);
            reader = AllPopups().Single(panel => panel.Name == "ManualReader" && panel.Visible);
            Require(PageNumber().Text == T("Página 2 de 2", "Page 2 of 2"), "reopening the PDF restores its last page");
            await Tap((JoyButton)_controls.Back);
            // R4: the hints of the inspection, the information panel that folds away and the manual inside the case.
            await Frame();
            RefreshInputHints();
            Require(HintText.Contains(T("Objeto", "Object")) && HintText.Contains(T("Volver", "Back")),
                $"the inspection shows its own hints ({HintText})");
            var infoPanel = FindChildrenIn<PanelContainer>(Overlay()).Single(panel => panel.Name == "InspectionPanel");
            bool infoShown = infoPanel.Visible;
            Action("InspectionInfoToggle").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(infoPanel.Visible != infoShown, "the information panel folds and unfolds");
            await Tap((JoyButton)_controls.Confirm);
            Require(infoPanel.Visible == infoShown, "the information panel comes back");
            var view3d = FindChildrenIn<SubViewportContainer>(Overlay()).Single();
            view3d.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => Mathf.IsEqualApprox(Part("CaseHinge").RotationDegrees.Y, -165), "Confirm opens the case with the manual");
            Action("InspectionMedia").GrabFocus();
            for (int press = 0; press < 3; press++)
            {
                Action("InspectionMedia").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
            }
            await Until(() => Part("Manual").GetParent().Name == "InspectionHeld" && Action("InspectionMedia").Text == T("Guardar manual", "Put the manual back")
                && Action("InspectionPlay").Disabled, "after the discs the manual slides out of the lid");
            await Until(() => Part("Manual").Position.Length() < 0.001f && !Part("InspectionTurntable").Visible, "the manual comes to the centre with the case out of view");
            view3d.GrabFocus();
            await Frame();
            var turntableNow = Part("InspectionTurntable").RotationDegrees;
            var manualTurn = Part("Manual").Quaternion;
            await MoveStick(JoyAxis.LeftX, 1);
            await MoveStick(JoyAxis.LeftX, 0);
            Require(Part("InspectionTurntable").RotationDegrees == turntableNow && !Part("Manual").Quaternion.IsEqualApprox(manualTurn),
                "with the manual out, the left stick turns the manual and not the case");
            RefreshInputHints();
            Require(HintText.Contains(T("Leer", "Read")) && HintText.Contains(T("Guardar", "Put back")), $"the hints follow the manual in hand ({HintText})");
            await Tap((JoyButton)_controls.Confirm);
            reader = AllPopups().Single(panel => panel.Name == "ManualReader" && panel.Visible);
            Require(reader.Visible, "Confirm on the manual in hand opens the reader");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            await Until(() => Part("Manual").GetParent().Name == "CaseHinge", "Back puts the manual back in the lid");
            await Tap((JoyButton)_controls.Back);
            await Until(() => Mathf.IsEqualApprox(Part("CaseHinge").RotationDegrees.Y, 0), "Back closes the case after the manual");
            // A longer manual opens as a booklet: the cover alone, then facing pages.
            string booklet = Path.Combine(directory, "Inspection", "booklet.cbz");
            using (var zip = System.IO.Compression.ZipFile.Open(booklet, System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (string name in new[] { "page1.png", "page2.png", "page3.png" })
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(File.ReadAllBytes(fixture));
                }
            }
            _database.Resources.Import(game.Id, ResourceKind.Manual, booklet);
            _database.Resources.SaveManualPage(profile.Id, game.Id, 0);
            Action("InspectionManual").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            reader = AllPopups().Single(panel => panel.Name == "ManualReader" && panel.Visible);
            await Frame();
            Require(PageNumber().Text == T("Portada", "Cover"), "the booklet opens on its cover alone");
            await Tap(JoyButton.RightShoulder);
            Require(PageNumber().Text == T("Páginas 2–3 de 3", "Pages 2–3 of 3"), "the next turn moves to two facing pages");
            await Until(() => FindChildrenIn<TextureRect>(reader).Single(sheet => sheet.Name == "ManualFacing").Visible, "the next turn shows two facing pages");
            await Tap(JoyButton.LeftShoulder);
            Require(PageNumber().Text == T("Portada", "Cover"), "turning back returns to the cover");
            // All the pages: the pair chosen is the one read next.
            FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualPages").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(FindChildrenIn<Button>(reader).Count(button => button.Name.ToString().StartsWith("ManualSheet", StringComparison.Ordinal) && button is PrismCard) == 2
                && FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualSheet0").HasFocus(), "all the pages are shown, with the one being read selected");
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            Require(PageNumber().Text == T("Páginas 2–3 de 3", "Pages 2–3 of 3") && FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualPages").Visible,
                "choosing a pair goes back to reading at it");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            Require(Overlay() is null && detailsButton.HasFocus(), "closing returns to the details button");
        }

        async Task CheckEmulators()
        {
            var active = _store.GetActiveProfile()!;
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string romFolder = Path.Combine(directory, "Emulator ROMs");
            Directory.CreateDirectory(romFolder);
            string rom = Path.Combine(romFolder, "Fixture Quest (USA).sfc");
            File.WriteAllText(rom, "Synthetic ROM.");
            _library.Import(new GameImport(GameSource.Rom, rom, "Fixture console"));
            var game = _library.ListPage("Fixture Quest").Entries.Single();
            string emulatorFolder = Path.Combine(directory, "Fixture emulator");
            Directory.CreateDirectory(emulatorFolder);
            string program = Path.Combine(emulatorFolder, "fixture-emu.exe");
            // cmd.exe stands in for an emulator and exits at once; it only checks that the ROM path arrives intact.
            File.Copy(Path.Combine(System.Environment.SystemDirectory, "cmd.exe"), program, overwrite: true);

            ShowXmb(active, "Fixture console", game.Id);
            await Frame();
            await Tap((JoyButton)_controls.Confirm);
            Require(LaunchStatusText().Contains("Fixture console") && _database.Sessions.Get(active.Id, game.Id).Launches == 0,
                "a ROM without an emulator explains where to add one");

            await MenuTo("UniversalUser", "SettingsEmulators");
            await FocusAndConfirm("Añadir emulador", "Add emulator");
            LineEdit Field(string name) => FindChildrenIn<LineEdit>(SmokeScreen).Single(field => field.Name == name);
            // The ready-made profiles come first; «Custom» opens the whole editor.
            var presets = Dialog("EmulatorPresets");
            InWindow<PrismLine>(presets, "EmulatorProfiledolphin").EmitSignal(BaseButton.SignalName.Pressed);
            Require(FindChildrenIn<Label>(presets).Any(label => label.Text.Contains("Dolphin", StringComparison.Ordinal) && label.Text != "Dolphin"), "a ready-made profile asks for its own program");
            InWindow<Button>(presets, "EmulatorPresetAdd").EmitSignal(BaseButton.SignalName.Pressed);
            Require(_database.Emulators.List().Count == 0 && InWindow<Label>(presets, "EmulatorStatus").Visible, "a profile without its program is not added");
            InWindow<Button>(presets, "EmulatorProfileCustom").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var editor = Dialog("EmulatorEditor");
            LineEdit EditorField(string name) => FindChildrenIn<LineEdit>(editor).Single(field => field.Name == name);
            EditorField("EmulatorName").Text = "Fixture emulator";
            EditorField("EmulatorExecutable").Text = Path.Combine(emulatorFolder, "missing.exe");
            EditorField("EmulatorArguments").Text = "/c if exist {rom} (exit 0) else (exit 3)";
            var platformChip = FindChildrenIn<Button>(editor).Single(chip => chip.TooltipText == "Fixture console");
            platformChip.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Tap((JoyButton)_controls.Confirm);
            Require(platformChip.GetMeta("platform_state").AsInt32() == 2, "a second press makes the emulator the default of the console");
            InWindow<Button>(editor, "EmulatorSave").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Emulators.List().Count == 0 && InWindow<Label>(editor, "EmulatorStatus").Text.Length > 0, "the emulator editor rejects a missing executable");
            EditorField("EmulatorExecutable").Text = program;
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Count == 0, "saving the emulator returns to the consoles");
            var emulator = _database.Emulators.List().SingleOrDefault();
            Require(emulator is { Name: "Fixture emulator" } && emulator.Platforms.Single() is { Platform: "Fixture console", IsDefault: true }
                && GetViewport().GuiGetFocusOwner() is PrismCard { TooltipText: "Fixture console" } ready && ready.AccessibilityName.Contains("Fixture emulator", StringComparison.Ordinal),
                "the controller saves an emulator as the platform default");

            ShowXmb(active, "Fixture console", game.Id);
            await Frame();
            var surface = FindChildrenIn<Control>(_interfaceBrowser!).Single(node => node.Name == "XmbNavigation");
            await Tap((JoyButton)_controls.Confirm);
            for (int wait = 0; wait < 100 && _gameRunning; wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            await Frame();
            Require(!_gameRunning && surface.HasFocus() && _database.Sessions.Get(active.Id, game.Id) is { Launches: 1, UnmeasuredLaunches: 0 },
                "XMB launches the ROM with its emulator and records the session");
            Require(File.ReadAllText(Path.Combine(directory, "logs", "launch.log")).Contains($"game {game.Id} | Rom | Play | None"),
                "the emulator launch is written to the technical log");

            await OpenInterfaceDetails();
            Require(FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "GameEmulatorSummary").Text.Contains("Fixture emulator"),
                "the ROM details show the emulator in use");
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DetailsTabEmulation").GrabFocus();
            await Tap(JoyButton.DpadDown);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "GameEmulatorDefault", "down from the tab reaches what opens the game");
            var saveEmulator = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "GameEmulatorSave");
            FindChildrenIn<LineEdit>(SmokeScreen).Single(field => field.Name == "GameEmulatorArguments").Text = "/c exit 0";
            saveEmulator.GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Emulators.GetGameArguments(game.Id, emulator!.Id) == "/c exit 0" && _database.Emulators.GetGameEmulator(game.Id) is null,
                "the controller saves custom arguments for this game and keeps the platform default");

            // The ROM folder import offers the consoles with a 3D case and searches each one's own files.
            string discs = Path.Combine(directory, "Emulator discs");
            Directory.CreateDirectory(discs);
            File.WriteAllText(Path.Combine(discs, "Fixture Disc (USA).cue"), "Synthetic cue.");
            File.WriteAllText(Path.Combine(discs, "Fixture Disc (USA).bin"), "Synthetic track.");
            ShowImport(GameSource.Rom, () => ShowEmulators(active), folder: true);
            await Frame();
            var importPlatform = FindChildrenIn<OptionButton>(SmokeScreen).Single(choice => choice.Name == "ImportPlatform");
            Control FieldRow(string name) => (Control)Field(name).GetParent();
            Require(importPlatform.ItemCount == RomPlatforms.All.Count + 1 && importPlatform.GetItemText(0) == "PlayStation"
                && !FieldRow("ImportPlatformName").Visible && !FieldRow("ImportExtensions").Visible
                && FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "ImportSearchedFiles").Text.Contains(".cue"),
                "the ROM folder import offers the case consoles with their own files");
            importPlatform.Select(RomPlatforms.All.Count);
            importPlatform.EmitSignal(OptionButton.SignalName.ItemSelected, importPlatform.Selected);
            Require(FieldRow("ImportPlatformName").Visible && FieldRow("ImportExtensions").Visible, "«Other platform» keeps the free name and extensions");
            importPlatform.Select(0);
            importPlatform.EmitSignal(OptionButton.SignalName.ItemSelected, importPlatform.Selected);
            FindChildrenIn<LineEdit>(SmokeScreen).First().Text = discs;
            // The emulator of the console is set up right there, and the games found use it.
            await FocusAndConfirm("Configurar uno nuevo", "Set up a new one");
            var setup = AllPopups().Single(panel => panel.Name == "EmulatorSetup" && panel.Visible);
            Require(FindChildrenIn<Button>(setup).Any(button => button.Name.ToString().StartsWith("EmulatorProfile", StringComparison.Ordinal) && button.Name != "EmulatorProfileCustom"),
                "the ready-made profiles of the console are offered");
            FindChildrenIn<LineEdit>(setup).Single(field => field.Name == "EmulatorName").Text = "Folder emulator";
            FindChildrenIn<LineEdit>(setup).Single(field => field.Name == "EmulatorExecutable").Text = _database.Emulators.Get(emulator!.Id)!.Executable;
            FindChildrenIn<Button>(setup).Single(button => button.Name == "EmulatorSave").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Count == 1, "the new emulator is saved");
            await Frame();
            await Frame();
            var made = _database.Emulators.List().Single(item => item.Name == "Folder emulator");
            Require(made.Platforms.Any(item => item.Platform == "PlayStation" && item.IsDefault)
                && FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == $"ImportEmulator{made.Id}").GetMeta("prism_on").AsBool(), "the new emulator serves its console and is the one chosen");
            long spare = _database.Emulators.Save(null, new EmulatorDraft("Spare emulator", made.Executable, EmulatorStore.DefaultArguments, [new EmulatorPlatform("PlayStation", false)]));
            importPlatform.EmitSignal(OptionButton.SignalName.ItemSelected, importPlatform.Selected);
            await FocusAndConfirm("Spare emulator", "Spare emulator");
            await FocusAndConfirm("Importar", "Import");
            for (int wait = 0; wait < 100 && _library.ListPage("Fixture Disc").Entries.Count == 0; wait++)
                await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            await Frame();
            var disc = _library.ListPage("Fixture Disc").Entries.SingleOrDefault();
            Require(disc is { Platform: "PlayStation" }, "the ROM folder import finds the console's games by its extensions");
            await Until(() => _database.Emulators.GetGameEmulator(disc!.Id) == spare, "the games found use the emulator chosen for them");
            await CloseAddGame();
            _library.Remove(disc!.Id);
            _database.Emulators.Delete(spare);
            _database.Emulators.Delete(made.Id);
        }

        // F12-05: every focusable control a screen reader can reach has a name, in the three interfaces, the music
        // section, the universal menu and the controls screen; with 145 % text, high contrast and reduced motion the
        // interfaces still fit the window and keep the focus visible.
        async Task CheckAccessibility()
        {
            var profile = _store.GetActiveProfile()!;
            var original = profile.Settings;
            var game = _database.Library.ListAll(profile.Id).First();
            var screens = new (string Name, Action Show)[]
            {
                ("Grid", () => ShowGrid(_store.GetActiveProfile()!)),
                ("Shelf", () => ShowShelf(_store.GetActiveProfile()!, game.Platform, game.Id)),
                ("XMB", () => ShowXmb(_store.GetActiveProfile()!, null, game.Id)),
                ("Music", () => ShowMusic(_store.GetActiveProfile()!, () => ShowGrid(_store.GetActiveProfile()!))),
                ("Profile selector", ShowProfileSelector)
            };
            foreach (bool demanding in new[] { false, true })
            {
                if (demanding)
                    _store.UpdateSettings(profile.Id, original with { Display = original.Display with { TextPercent = 145, HighContrast = true, ReduceMotion = true } });
                foreach (var (name, show) in screens)
                {
                    show();
                    await Frame();
                    await Frame();
                    AuditNames(this, name);
                    if (demanding)
                    {
                        var viewport = GetViewport().GetVisibleRect();
                        var focused = GetViewport().GuiGetFocusOwner();
                        Require(focused is not null && focused.IsVisibleInTree() && viewport.Grow(2).Encloses(focused.GetGlobalRect().Intersection(viewport)),
                            $"{name} keeps a visible focus with 145 % text and high contrast ({focused?.Name})");
                        // R1: no shared toolbar; the control hints take its place and must fit the window too.
                        var hints = _hintBar.GetChildren().OfType<Control>().Where(hint => hint.Visible).ToList();
                        var outside = hints.Where(hint => !viewport.Grow(2).Encloses(hint.GetGlobalRect())).Select(hint => $"{hint.TooltipText} {hint.GetGlobalRect()} in {viewport}").ToList();
                        Require(!FindChildrenIn<Button>(_interfaceBrowser!).Any(button => button.Name.ToString() is "InterfaceDetails" or "InterfaceUniversal")
                            && hints.Count > 0 && outside.Count == 0, $"{name}'s control hints fit the window with 145 % text (outside: {string.Join(", ", outside)})");
                    }
                }
            }
            ShowGrid(_store.GetActiveProfile()!);
            await Frame();
            foreach (var page in new[] { "root", "interfaces", "library", "options", "settings", "users", "startup", "resources", "system", "apps", "quick", "power" })
            {
                ShowUniversalMenu(_store.GetActiveProfile()!, null, page);
                await Frame();
                AuditNames(this, $"the universal menu ({page})");
                FinishMenuClose(_menu!);
                await Frame();
            }
            _store.UpdateSettings(profile.Id, original);
            await MenuTo("UniversalUser", "SettingsControls");
            AuditNames(this, "the controls screen");
            GetTree().NodeAdded -= WatchDialog;
            GD.Print($"Accessibility audit: {audited.Count} dialogs checked.");
            Require(audited.Count >= 25, $"the accessibility audit saw the dialogs of the regression ({audited.Count})");
            Require(unnamed.Count == 0, $"every dialog opened by the regression names its focusable controls (missing {unnamed.Count}: {string.Join(", ", unnamed.Take(60))})");
            ShowStartupInterface(_store.GetActiveProfile()!);
            await Frame();
        }

        void AuditNames(Node root, string where)
        {
            var missing = Unnamed(root);
            Require(missing.Count == 0, $"every focusable control in {where} has an accessible name (missing {missing.Count}: {string.Join(", ", missing.Take(40))})");
        }

        async Task CheckStatistics()
        {
            var active = _store.GetActiveProfile()!;
            var game = _library.ListPage("LaunchFixture").Entries.Single();
            await MenuTo("UniversalLibrary", "LibraryStatistics");
            string[] Read(string list) => FindChildrenIn<PrismCard>(FindChildrenIn<Control>(SmokeScreen).Single(node => node.Name == list)).Select(row => row.AccessibilityName).ToArray();
            Require(FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "StatisticsGames").HasFocus(), "statistics open on the section shown");
            Require(Read("StatisticsPlatforms").Any(text => text.StartsWith("Windows: ")) && Read("StatisticsPlatforms").Any(text => text.StartsWith("Fixture console: "))
                && Read("StatisticsRanking").Any(text => text.Contains("LaunchFixture")) && Read("StatisticsRecent").Any(text => text.Contains("Fixture Quest (USA)")),
                "statistics list platforms, most played games and recent sessions");
            var totals = _database.Sessions.ByPlatform(active.Id);
            Require(totals.Sum(platform => platform.Launches) >= 3 && FindChildrenIn<Label>(FindChildrenIn<Control>(SmokeScreen).Single(node => node.Name == "StatisticsFigures"))
                    .Any(label => label.Text == totals.Sum(platform => platform.Launches).ToString())
                && FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "StatisticsUnmeasured").Text.StartsWith($"{totals.Sum(platform => platform.UnmeasuredLaunches)} "),
                $"the figures count the sessions and tell apart the cloud launch without a duration (launches {totals.Sum(platform => platform.Launches)}, unmeasured {totals.Sum(platform => platform.UnmeasuredLaunches)}, shown {string.Join(", ", FindChildrenIn<Label>(FindChildrenIn<Control>(SmokeScreen).Single(node => node.Name == "StatisticsFigures")).Select(label => label.Text))})");
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner() is Control inside && !inside.Name.ToString().StartsWith("StatisticsMusic", StringComparison.Ordinal) && inside.Name != "StatisticsGames",
                "right goes from the sections into the statistics");
            FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "StatisticsAll").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var played = Dialog("StatisticsAllGames");
            string First() => InWindow<PrismCard>(played, "StatisticsRow0").AccessibilityName;
            Require(First().StartsWith(_database.Sessions.MostPlayed(active.Id)[0].Title, StringComparison.Ordinal), "the table of games starts with the most played");
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            Require(First().StartsWith(_database.Sessions.MostPlayed(active.Id, 5000).Select(each => each.Title).Order(StringComparer.CurrentCultureIgnoreCase).First(), StringComparison.Ordinal),
                "and can be ordered by name");
            await Tap((JoyButton)_controls.Back);
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "library"
                && menu.Dialog.GuiGetFocusOwner()?.Name == "LibraryStatistics", "Back returns to the interface with the menu on Statistics");
            FinishMenuClose(_menu!);

            ShowXmb(active, "Windows", game.Id);
            await Frame();
            await OpenInterfaceDetails();
            await FocusAndConfirm("Ver todas", "See all");
            var popup = AllPopups().Single(panel => panel.Name == "SessionHistory" && panel.Visible);
            var history = FindChildrenIn<PrismCard>(popup).Where(row => row.Name.ToString().StartsWith("SessionHistoryRow")).ToArray();
            Require(history.Length == 1 && history[0].HasFocus() && !history[0].AccessibilityName.Contains("sin duración") && !history[0].AccessibilityName.Contains("no measured"),
                "the game details list its measured session");
            await Tap((JoyButton)_controls.Back);
            Require(!IsInstanceValid(popup) || !popup.Visible, "Back closes the session history");
        }

        // R14: downloads as cards by state (resource queue and YouTube), storage chart and list, statistics charts.
        async Task CheckDownloadsStorageR14()
        {
            var active = _store.GetActiveProfile()!;
            var game = _library.ListAll(active.Id).First();
            T2 Pick<T2>(string name) where T2 : Node => FindChildrenIn<T2>(SmokeScreen).First(node => node.Name == name && !node.IsQueuedForDeletion());
            foreach (var stale in _database.Downloads.List(active))
                _database.Downloads.Remove(active.Id, stale.Id);
            _database.Profiles.UpdateSettings(active.Id, active.Settings with { Resources = active.Settings.Resources with { Mode = ResourceDownloadMode.OnDemand } });
            Require(_database.Downloads.Enqueue(active.Id, game.Id, ResourceKind.Logo, "https://example.invalid/r14-logo.png", "r14-logo.png", false),
                "seed an on-demand resource download");
            using var cancellation = new CancellationTokenSource();
            var song = _downloadActivity.Start("track", "R14 song", "R14 album", cancellation);
            song.Report(0.5);
            var finished = _downloadActivity.Start("video", "R14 trailer");
            finished.Complete();

            await MenuTo("UniversalDownloads");
            await Until(() => SmokeScreen.Name == "DownloadsScreen", "Downloads opens as a full screen");
            Control Card(string prefix) => FindChildrenIn<Button>(SmokeScreen).FirstOrDefault(button => button.Name.ToString().StartsWith(prefix, StringComparison.Ordinal)
                && button.AccessibilityName.Contains(prefix switch { "DownloadCardres" => game.Title, "DownloadCardact" => "R14 song", _ => "R14 trailer" }))!;
            await Until(() => Card("DownloadCardres") is not null && Card("DownloadCardact") is not null, "downloads lists the resource and the YouTube song as cards");
            bool InGroup(Control card, DownloadState state) => FindChildrenIn<GridContainer>(SmokeScreen).Any(grid => grid.Name == $"DownloadsCards{state}" && grid.IsAncestorOf(card));
            Require(InGroup(Card("DownloadCardres"), DownloadState.Pending) && InGroup(Card("DownloadCardact"), DownloadState.Active)
                && FindChildrenIn<Button>(SmokeScreen).Any(button => InGroup(button, DownloadState.Completed)
                    && button.AccessibilityName.Contains("R14 trailer")), "cards are grouped by state: in progress, pending and finished");
            Require(Card("DownloadCardact").AccessibilityName.Contains("50") && FindChildrenIn<ProgressBar>(Card("DownloadCardact")).Single().Value == 50,
                "an active download shows its percentage and progress bar");
            Card("DownloadCardres").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var retry = FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DownloadsRetry" && button.IsVisibleInTree());
            Require(retry.HasFocus() && !retry.Disabled, "confirming a pending card moves to Download now");
            await Tap((JoyButton)_controls.Confirm);
            Require(_database.Downloads.List(active).Single().Ready, "Download now asks the queue for the resource");
            Card("DownloadCardact").GrabFocus();
            await Frame();
            Button Cancelling() => FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "DownloadsCancel" && button.IsVisibleInTree() && !button.IsQueuedForDeletion());
            Cancelling().GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            InWindow<Button>(Dialog("DataConfirm"), "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => cancellation.IsCancellationRequested && !_downloadActivity.List().Any(item => item.Title == "R14 song"),
                "cancelling a YouTube download stops it and removes its card");
            Card("DownloadCardres").GrabFocus();
            await Frame();
            Cancelling().GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            InWindow<Button>(Dialog("DataConfirm"), "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _database.Downloads.List(active).Count == 0, "cancelling a queued resource removes it from the queue");
            // The panel filters by state; choosing a filter goes to its first download.
            await FocusAndConfirmNamed("DownloadsFilterFailed");
            Require(FindChildrenIn<Label>(SmokeScreen).Any(label => label.Name == "DownloadsEmpty") && !FindChildrenIn<Button>(SmokeScreen).Any(button => button.AccessibilityName.Contains("R14 trailer")),
                "a filter shows only the downloads in its state");
            await FocusAndConfirmNamed("DownloadsFilterCompleted");
            Require(GetViewport().GuiGetFocusOwner() is Button chosen && InGroup(chosen, DownloadState.Completed)
                && FindChildrenIn<Button>(SmokeScreen).Any(button => button.AccessibilityName.Contains("R14 trailer")), "the finished ones are in their filter");
            await FocusAndConfirm("Quitar completadas", "Clear finished");
            await Until(() => _downloadActivity.List().Count == 0 && FindChildrenIn<Label>(SmokeScreen).Any(label => label.Name == "DownloadsEmpty"),
                "clearing the finished downloads empties the screen");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false } menu && menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalDownloads", "Back returns to the menu on Downloads");
            FinishMenuClose(_menu!);

            await MenuTo("UniversalUser", "SettingsStorage", "StorageOpen");
            await Until(() => SmokeScreen.Name == "StorageScreen" && !FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "StorageTotal").Text.EndsWith('…'), "Storage adds up what PRISM takes");
            Require(FindChildrenIn<PanelContainer>(SmokeScreen).Count(block => block.Name.ToString().StartsWith("StorageBlock", StringComparison.Ordinal) && !block.IsQueuedForDeletion()) == 8,
                "each content type has its block with its size");
            await Until(() => FindChildrenIn<PrismLine>(SmokeScreen).Any(row => row.Name == "StorageLargest0"), "storage lists the largest resources");
            FindChildrenIn<PrismLine>(SmokeScreen).Single(row => row.Name == "StorageLargest0").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => SmokeScreen.Name == "GameDetailsScreen" && FindChildrenIn<Control>(SmokeScreen).Any(node => node.Name == "DetailsPageResources" && node.Visible),
                "confirming a large resource opens its game on the Resources tab");
            await Tap((JoyButton)_controls.Back);
            await Until(() => SmokeScreen.Name == "StorageScreen", "Back returns from the game to Storage");

            ShowStatistics(active);
            await Frame();
            Require(new[] { "StatisticsPlatforms", "StatisticsMonths", "StatisticsRanking" }.All(name => FindChildrenIn<Control>(SmokeScreen).Single(item => item.Name == name).GetChildCount() > 0),
                "game statistics show the platform, month and ranking charts");
            var months = _database.Sessions.ByMonth(active.Id, TimeZoneInfo.Local, DateTimeOffset.Now);
            Require(FindChildrenIn<Control>(SmokeScreen).Single(item => item.Name == "StatisticsMonths").GetChildCount() == months.Count,
                "the month chart has one column per month, from the recorded sessions");
            await FocusAndConfirm("Álbumes", "Albums");
            await Until(() => SmokeScreen.Name == "StatisticsScreen" && Pick<Button>("StatisticsMusicAlbums").ButtonPressed, "the albums tab opens the music statistics");
            var music = _database.Music.Statistics(active.Id, MusicSection.Albums);
            Require(music.Plays == 0 || FindChildrenIn<Control>(SmokeScreen).Any(item => item.Name == "StatisticsArtists"),
                "music statistics chart the plays by artist when there are any");
            await FocusAndConfirm("Bandas sonoras", "Soundtracks");
            await Until(() => Pick<Button>("StatisticsMusicSoundtracks").ButtonPressed, "soundtracks have their own statistics");
            await Tap((JoyButton)_controls.Back);
            await Frame();
        }

        async Task CheckPresentationCache()
        {
            var active = _store.GetActiveProfile()!;
            const string title = "Presentation cache fixture";
            _library.Import(new GameImport(GameSource.Cloud, "https://example.test/image-cache", "Media", Title: title));
            var game = _library.ListPage(title).Entries.Single();
            string path = Path.Combine(System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!, "cache-fixture.png");
            using var original = Image.CreateEmpty(384, 192, false, Image.Format.Rgba8);
            original.Fill(Colors.Red);
            Require(original.SavePng(path) == Error.Ok, "the presentation cache fixture saves");
            byte[] originalBytes = File.ReadAllBytes(path);
            var resources = _database.Resources;
            var cache = _database.Presentation;
            resources.Import(game.Id, ResourceKind.Icon, path);
            var source = resources.FindPresentationSource(game.Id, ResourceKind.Icon)!;
            using var texture = LoadPresentationArt(game.Id, ResourceKind.Icon);
            Require(texture?.GetSize() == new Vector2(192, 96), "presentation shows the resized icon on a cold cache");
            await Until(() => cache.Read(source, 192) is not null, "presentation writes the derivative in the background");
            using var cached = DecodePresentationImage(new PresentationImage(".png", cache.Read(source, 192)!))!;
            Require(cached.GetSize() == new Vector2I(192, 96) && cached.GetPixel(0, 0).IsEqualApprox(Colors.Red),
                "the cached icon has the same rendered dimensions and pixels");

            original.Fill(Colors.Blue);
            var edit = resources.ReadImageForEdit(game.Id, ResourceKind.Icon, 0)!;
            Require(resources.SaveImageEdit(game.Id, ResourceKind.Icon, 0, edit, original.SavePngToBuffer()),
                "a new effective image is stored");
            var edited = resources.FindPresentationSource(game.Id, ResourceKind.Icon)!;
            Require(source.Hash != edited.Hash && cache.Read(edited, 192) is null, "an edit receives a different cache entry");
            using var editedTexture = LoadPresentationArt(game.Id, ResourceKind.Icon);
            await Until(() => cache.Read(edited, 192) is not null, "presentation caches the new edit");
            using var editedPreview = DecodePresentationImage(new PresentationImage(".png", cache.Read(edited, 192)!))!;
            Require(editedPreview.GetPixel(0, 0).IsEqualApprox(Colors.Blue), "the derivative displays edited pixels");

            ShowStorage(active);
            var button = FindChildrenIn<Button>(SmokeScreen).Single(item => item.Name == "StorageClearCache");
            await Until(() => !button.Disabled, "storage reports the cache and enables cleanup");
            await FocusAndConfirmNamed("StorageClearCache");
            InWindow<Button>(Dialog("DataConfirm"), "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => !button.Disabled && cache.Inspect().Files == 0, "the controller clears the derivatives through Storage");
            Require(resources.ReadImageForEdit(game.Id, ResourceKind.Icon, 0)!.EditedHash == edited.Hash
                && File.ReadAllBytes(path).SequenceEqual(originalBytes), "cache cleanup preserves both the edit and original");

            await FocusAndConfirm("Preferir compresión portátil", "Prefer portable compression");
            Require(resources.PreferPortableCompression, "the portable storage setting saves through Storage");
            string bitmap = Path.ChangeExtension(path, ".bmp");
            const int width = 384;
            const int height = 192;
            byte[] pixels = new byte[width * height * 3];
            for (int offset = 2; offset < pixels.Length; offset += 3)
                pixels[offset] = 255;
            using (var writer = new BinaryWriter(File.Create(bitmap)))
            {
                writer.Write("BM"u8);
                writer.Write(54 + pixels.Length);
                writer.Write(0);
                writer.Write(54);
                writer.Write(40);
                writer.Write(width);
                writer.Write(height);
                writer.Write((ushort)1);
                writer.Write((ushort)24);
                writer.Write(0);
                writer.Write(pixels.Length);
                writer.Write(new byte[16]);
                writer.Write(pixels);
            }
            resources.Import(game.Id, ResourceKind.Background, bitmap);
            Require(resources.Usage(gameId: game.Id, kind: ResourceKind.Background).CompressionSavings > 0,
                "a large artwork item is stored in a smaller portable representation");
            using var originalArt = DecodePresentationImage(resources.ReadPresentationImage(game.Id, ResourceKind.Background)!)!;
            using var portableArt = LoadPresentationArt(game.Id, ResourceKind.Background);
            Require(originalArt.GetPixel(0, 0).IsEqualApprox(Colors.Red) && portableArt?.GetSize() == new Vector2(width, height),
                "the compressed bitmap keeps its pixels and displays in the presentation loader");
        }

        async Task Until(Func<bool> condition, string checkpoint)
        {
            // R3: at least 120 frames and 4 seconds, since artwork arrives from background threads and headless frames are fast.
            var waited = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 0; (frame < 120 || waited.Elapsed.TotalSeconds < 4) && !condition(); frame++)
                await Frame();
            Require(condition(), checkpoint);
        }

        // A trigger pulled and let go (the triggers are axes).
        async Task Pull(JoyAxis axis)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = 1 });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = axis, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
            await Frame();
        }

        // The menu button goes to the main button of the window on show and Back to the item left; the window stays open.
        async Task CheckFinish(string button, string? item)
        {
            var window = _windowLayer.Active!;
            var from = window.GuiGetFocusOwner();
            RefreshInputHints();
            Require(from is not null && (item is null || from.Name == item) && HintText.Contains(T("Ir a ", "Go to "), StringComparison.Ordinal),
                $"the way to {button} is announced ({from?.Name}; {HintText})");
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            Require(window.GuiGetFocusOwner()?.Name == button && _windowLayer.Active == window && !UniversalMenuOpen,
                $"the menu button goes to {button} without pressing it ({window.GuiGetFocusOwner()?.Name})");
            Require(HintText.Contains(T("Seguir eligiendo", "Keep choosing"), StringComparison.Ordinal), $"Back is announced as the way to go on choosing ({HintText})");
            await Tap((JoyButton)_controls.Back);
            Require(_windowLayer.Active == window && window.GuiGetFocusOwner() == from, $"Back returns to the item left ({window.GuiGetFocusOwner()?.Name})");
        }

        async Task Tap(JoyButton button)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = true });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = false });
            Input.FlushBufferedEvents();
            await Frame();
            await Frame();
        }

        // R15: an interactive tutorial, done for real: moving, each shortcut (its window opens and is closed again) and
        // confirming at the end, which finishes it without starting a game. The prompts follow the device in use.
        async Task FinishTutorial(LauncherProfile owner, LauncherInterface type, bool keyboardFirst)
        {
            await Until(() => _tutorial is { } started && started.Type == type && started.Overlay.Visible, $"{type} shows its interactive tutorial on first use");
            var run = _tutorial!;
            Require(!_store.HasCompletedTutorial(owner.Id, type) && run.Overlay.Name == $"{type}Tutorial" && run.Index == 0,
                $"the {type} tutorial starts pending at its first step");
            // Look «Foco» (2026-12-24): a welcome first, where left and right choose and nothing reaches the interface.
            Require(run.Stage == TutorialStage.Welcome && !run.OnSkip, "the tutorial welcomes with «Start» chosen");
            var selectedBefore = _interface?.SelectedGame()?.Id;
            await Tap(JoyButton.DpadLeft);
            Require(run.OnSkip && run.Stage == TutorialStage.Welcome, "left goes to skipping");
            await Tap(JoyButton.DpadRight);
            Require(!run.OnSkip && _interface?.SelectedGame()?.Id == selectedBefore, "right goes back to starting, and the interface does not move");
            await Tap((JoyButton)_controls.Confirm);
            Require(_tutorial == run && run.Stage == TutorialStage.Steps && run.Index == 0 && _windowLayer.Count == 0, "Confirm starts the steps and no game");
            await Frame();
            Require(GetViewportRect().Size.X < 900 || !run.Card.GetGlobalRect().Intersects(run.Target ?? default) && GetViewportRect().Grow(1).Encloses(run.Card.GetGlobalRect()),
                $"the step stands beside the selection, inside the screen ({run.Card.GetGlobalRect()} {run.Target})");
            if (keyboardFirst)
            {
                await PressKey(Key.Right);
                await Frame();
                Require(run.Key.Text == "← ↑ ↓ →", $"with the keyboard the tutorial shows the arrow keys ({run.Key.Text})");
                await PressKey(Key.Left);
                await Frame();
                Require(run.Index == 1 && run.Key.Text == LauncherInput.KeyName(LauncherInput.KeyOf(ShortcutAction.Inspect)),
                    $"two moves pass the first step and the next prompt shows the key ({run.Key.Text})");
                await Tap(JoyButton.DpadLeft);
                await Frame();
                Require(run.Key.Text == LauncherInput.ButtonName(LauncherInput.Button(ShortcutAction.Inspect), CurrentSymbols()),
                    $"the prompt changes to the controller button as soon as the controller is used ({run.Key.Text})");
            }
            bool Covered() => _windowLayer.Count > 0 || _menu is not null || _inspection is not null;
            var seen = new HashSet<ShortcutAction>();
            for (int guard = 0; guard < 400 && _tutorial == run; guard++)
            {
                if (Covered())
                {
                    if (_menu is { Closing: true })
                        await Frame();
                    else
                        await Tap((JoyButton)_controls.Back);
                    continue;
                }
                if (!run.Overlay.Visible)
                {
                    await Frame();
                    continue;
                }
                if (run.Stage == TutorialStage.Done)
                {
                    Require(_store.HasCompletedTutorial(owner.Id, type) && run.Moved.GetChildCount() == 4, "the end sums up the buttons learnt, with the tutorial already kept");
                    await Tap((JoyButton)_controls.Confirm);
                    continue;
                }
                switch (run.Step.Kind)
                {
                    case TutorialStepKind.Navigate:
                        // Right and back left: the interface keeps its selection for the checks that follow.
                        await Tap(run.Moves == 0 ? JoyButton.DpadRight : JoyButton.DpadLeft);
                        break;
                    case TutorialStepKind.Action:
                        seen.Add(run.Step.Action);
                        await Tap(LauncherInput.Button(run.Step.Action));
                        await Frame();
                        break;
                    default:
                        Require(_interfaceBrowser is not null && _windowLayer.Count == 0, "the last step waits over the interface");
                        await Tap((JoyButton)_controls.Confirm);
                        break;
                }
            }
            Require(_tutorial is null && _store.HasCompletedTutorial(owner.Id, type) && seen.Count == 4 && _windowLayer.Count == 0 && _menu is null,
                $"the {type} tutorial goes through inspect, options, search and the universal menu and is completed without starting a game");
            Require(_interface?.Type == type && FrontInterface() is not null, $"the {type} interface stays in front after its tutorial");
        }

        // R15: the assistant's steps, the avatar picker and the interface cards.
        async Task CheckWizardR15()
        {
            Require(WizardStep() == 2 && FindChildrenIn<Button>(SmokeScreen).Count(card => card.Name.ToString().StartsWith("WizardCard", StringComparison.Ordinal)) == Interfaces.Length
                && Interfaces.All(type => InterfacePicture(type) is not null), "the interfaces step shows every interface with its picture");
            Button Row(string name) => FindChildrenIn<Button>(SmokeScreen).Single(row => row.Name == name);
            // Without the one that starts, the first active one takes its place; the last active one cannot be switched off.
            Row("WizardCardShelf").GrabFocus();
            await FocusAndConfirmNamed("WizardStartup");
            await FocusAndConfirmNamed("WizardUse");
            Row("WizardCardGrid").GrabFocus();
            Require(FindChildrenIn<Label>(Row("WizardStartup")).Any(label => label.Text == T("Inicio", "Startup")), "switching the startup interface off chooses another one");
            await FocusAndConfirmNamed("WizardUse");
            Require(Row("WizardUse").ButtonPressed && FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "WizardStatus").Text.Length > 0,
                "at least one interface stays active, and the assistant says so");
            Row("WizardCardShelf").GrabFocus();
            await FocusAndConfirmNamed("WizardUse");
            await Tap((JoyButton)_controls.Back);
            Require(WizardStep() == 1, "Back returns to the previous step of the assistant without losing the draft");
            Require(FindChildrenIn<LineEdit>(SmokeScreen).Single().Text == "a", "the draft survives moving between steps");
            await FocusAndConfirm("Elegir avatar", "Choose avatar");
            var picker = Dialog("AvatarPicker");
            var options = FindChildrenIn<Button>(picker).Where(button => button.Name.ToString().StartsWith("Avatar", StringComparison.Ordinal)
                && button.Name != "AvatarLoad" && button.Name != "AvatarBrowse").ToList();
            Require(options.Count == 13 && options[0].HasFocus() && options[0].Name == "AvatarInitial"
                && FindChildrenIn<Button>(picker).Any(button => button.Name == "AvatarBrowse"),
                "the avatar picker offers the initial and twelve default avatars, with the current one selected");
            await Tap(JoyButton.DpadRight);
            await Tap(JoyButton.A);
            Require(options[1].ButtonPressed && !options[0].ButtonPressed, "the controller picks a default avatar");
            // The avatars move as a grid: up and down between rows, right at the end of a row to the next one, and
            // below them the row of picture buttons, then Apply.
            async Task Move(JoyButton button, Control expected, string what)
            {
                await Tap(button);
                Require(expected.HasFocus(), $"{what} (focus on {picker.GuiGetFocusOwner()?.Name})");
            }
            await Move(JoyButton.DpadDown, options[8], "down moves to the avatar below");
            await Move(JoyButton.DpadUp, options[1], "up moves to the avatar above");
            for (int index = 2; index <= 6; index++)
                await Tap(JoyButton.DpadRight);
            Require(options[6].HasFocus(), "right moves along the first row of avatars");
            await Move(JoyButton.DpadRight, options[7], "right at the end of a row goes to the next row");
            await Move(JoyButton.DpadUp, options[0], "up from the second row goes to the first");
            await Move(JoyButton.DpadDown, options[7], "down from the first row goes to the second");
            await Move(JoyButton.DpadDown, FindChildrenIn<LineEdit>(picker).Single(field => field.Name == "AvatarPath"), "down from the last row goes to the picture row, from its left");
            // User's instruction (2026-12-18): no «On-screen keyboard» buttons; Confirm on a text field opens the keyboard.
            Require(!FindChildrenIn<Button>(picker).Any(button => button.Text == T("Teclado en pantalla", "On-screen keyboard")),
                "the picture row has no on-screen keyboard button");
            var avatarPath = FindChildrenIn<LineEdit>(picker).Single(field => field.Name == "AvatarPath");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible), "Confirm on the picture path opens the on-screen keyboard");
            await Tap((JoyButton)_controls.Back);
            await Until(() => !AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible) && avatarPath.HasFocus(),
                "Back closes the keyboard and returns to the picture path");
            await Move(JoyButton.DpadRight, InWindow<Button>(picker, "AvatarBrowse"), "right moves from the picture path to its buttons");
            await Move(JoyButton.DpadDown, InWindow<Button>(picker, "Apply"), "down from the picture buttons goes to Apply");
            await Move(JoyButton.DpadUp, InWindow<Button>(picker, "AvatarLoad"), "up from Apply goes back to the picture buttons");
            // Holding a direction on the controller repeats it (after a pause), and letting go stops it.
            options[1].GrabFocus();
            async Task HoldFor(JoyButton button, double seconds)
            {
                Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = true });
                Input.FlushBufferedEvents();
                var held = System.Diagnostics.Stopwatch.StartNew();
                while (held.Elapsed.TotalSeconds < seconds)
                    await Frame();
                Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = false });
                Input.FlushBufferedEvents();
                await Frame();
            }
            await HoldFor(JoyButton.DpadRight, 0.2);
            Require(options[2].HasFocus(), "a short press moves once");
            await HoldFor(JoyButton.DpadRight, 0.75);
            int reached = options.FindIndex(option => option.HasFocus());
            Require(reached >= 5, $"holding right on the controller keeps moving (reached {reached})");
            var stopWatch = System.Diagnostics.Stopwatch.StartNew();
            while (stopWatch.Elapsed.TotalSeconds < 0.3)
                await Frame();
            Require(options[reached].HasFocus(), "letting go stops the repeat");
            // Leaving the launcher (another window, another monitor, Alt+Tab) and coming back keeps the window open.
            GetTree().Root.PropagateNotification((int)NotificationApplicationFocusOut);
            await Frame();
            await Frame();
            Require(IsInstanceValid(picker) && picker.Visible, "losing the focus of the application keeps the open window");
            GetTree().Root.EmitSignal(Window.SignalName.FocusEntered);
            GetTree().Root.PropagateNotification((int)NotificationApplicationFocusIn);
            await Frame();
            await Frame();
            Require(IsInstanceValid(picker) && picker.Visible, "taking the focus back keeps the open window");
            await Until(() => picker.PopupWindow, "the window is a popup again once the launcher is back");
            options[1].GrabFocus();
            var path = FindChildrenIn<LineEdit>(picker).Single(field => field.Name == "AvatarPath");
            path.Text = Path.Combine(Path.GetTempPath(), "missing-avatar.png");
            InWindow<Button>(picker, "AvatarLoad").EmitSignal(BaseButton.SignalName.Pressed);
            Require(FindChildrenIn<Label>(picker).Single(label => label.Name == "AvatarStatus").Text.Length > 0 && options[1].ButtonPressed,
                "a missing picture is explained and keeps the chosen avatar");
            InWindow<Button>(picker, "Apply").GrabFocus();
            await Tap(JoyButton.A);
            Require((!IsInstanceValid(picker) || !picker.Visible) && FindChildrenIn<PrismHex>(SmokeScreen).Single(preview => preview.Name == "WizardAvatarPreview").Icon is not null,
                "Apply closes the picker and the assistant shows the avatar");
            // The character avatars: categories at the left and the characters of the one open; Back keeps the avatar.
            var preview = FindChildrenIn<PrismHex>(SmokeScreen).Single(picture => picture.Name == "WizardAvatarPreview");
            string? before = preview.Icon;
            await FocusAndConfirm("Avatares de personajes", "Character avatars");
            var characters = Dialog("CharacterAvatars");
            var catalog = Characters;
            Require(catalog.Avatars.Count == 500 && catalog.Categories.Count == 71, $"the installed catalogue is found ({catalog.Avatars.Count} avatars, {catalog.Categories.Count} categories)");
            var categories = FindChildrenIn<Button>(characters).Where(button => button.Name.ToString().StartsWith("CharacterCategory_", StringComparison.Ordinal)).ToList();
            List<Button> Tiles() => [.. FindChildrenIn<Button>(characters).Where(tile => !tile.IsQueuedForDeletion() && tile.Name.ToString().StartsWith("Character_", StringComparison.Ordinal))];
            Require(categories.Count == catalog.Categories.Count && !FindChildrenIn<LineEdit>(characters).Any() && !FindChildrenIn<OptionButton>(characters).Any(),
                "every category in the list, no search box nor filters");
            Require(Tiles()[0].HasFocus(), $"the screen opens on the first avatar (focus on {characters.GuiGetFocusOwner()?.Name})");
            Require(HintText.Contains(T("Categoría", "Category"), StringComparison.OrdinalIgnoreCase) && HintText.Contains(T("Volver", "Back"), StringComparison.Ordinal),
                $"the screen shows its controls ({HintText})");
            await Tap(JoyButton.DpadRight);
            Require(Tiles()[1].HasFocus(), "right moves along the characters");
            await Tap(JoyButton.DpadLeft);
            Require(Tiles()[0].HasFocus(), "left goes back");
            await Until(() => FindChildrenIn<PrismHex>(Tiles()[0]).Any(hex => hex.Picture is not null), "the pictures on screen are loaded");
            int seen = Tiles().Count;
            for (int category = 1; category < categories.Count; category++)
            {
                await Tap(JoyButton.RightShoulder);
                Require(Tiles().Any(tile => tile.HasFocus()) && Tiles()[0].Name.ToString().StartsWith($"Character_{catalog.Categories[category].Key}_", StringComparison.Ordinal),
                    $"the controller reaches {catalog.Categories[category].Key}");
                seen += Tiles().Count;
            }
            Require(seen >= catalog.Avatars.Count, $"every avatar is in some category ({seen})");
            await Until(() => FindChildrenIn<PrismHex>(Tiles()[0]).Any(hex => hex.Picture is not null), "the last category loads on demand");
            await Tap(JoyButton.LeftShoulder);
            Require(Tiles()[0].Name.ToString().StartsWith($"Character_{catalog.Categories[^2].Key}_", StringComparison.Ordinal), "LB goes back to the category above");
            await Tap((JoyButton)_controls.Back);
            Require((!IsInstanceValid(characters) || !characters.Visible) && preview.Icon == before && preview.Picture is null, "Back leaves the screen and keeps the avatar");
            await FocusAndConfirm("Avatares de personajes", "Character avatars");
            characters = Dialog("CharacterAvatars");
            await Tap(JoyButton.RightShoulder);
            await Tap(JoyButton.DpadRight);
            var focusedTile = characters.GuiGetFocusOwner() as Button ?? throw new InvalidOperationException("no avatar in focus");
            string chosenId = focusedTile.Name.ToString()[(focusedTile.Name.ToString().IndexOf('_', "Character_".Length) + 1)..];
            await Tap(JoyButton.A);
            Require((!IsInstanceValid(characters) || !characters.Visible) && preview.Picture is not null,
                "choosing a character applies it and goes back, with the preview updated");
            Require(GetViewport().GuiGetFocusOwner()?.Name == "WizardCharacterAvatars", "the focus goes back to the button");
            _smokeCharacter = CharacterAvatarCatalog.PresetPrefix + chosenId;
            await FocusAndConfirm("Siguiente", "Next");
            await FocusAndConfirm("Siguiente", "Next");
            await FocusAndConfirm("Siguiente", "Next");
            string summary = string.Join("\n", FindChildrenIn<Label>(FindChildrenIn<VBoxContainer>(SmokeScreen).Single(node => node.Name == "WizardSummary")).Select(label => label.Text));
            Require(WizardStep() == 4 && (summary.Contains("Librero", StringComparison.Ordinal) || summary.Contains("Shelf", StringComparison.Ordinal)),
                "the last step sums up the choices");
            // A choice of the summary goes back to its step.
            await FocusAndConfirmNamed("WizardFactResources");
            Require(WizardStep() == 3 && FindChildrenIn<Control>(SmokeScreen).Any(section => section.Name == "WizardResourcesSection"), "a choice of the summary opens its section");
            await FocusAndConfirmNamed("WizardMetadata");
            await FocusAndConfirmNamed("LocalSource");
            await FocusAndConfirmNamed("WikidataSource");
            Require(FindChildrenIn<Button>(SmokeScreen).Single(row => row.Name == "WikidataSource").ButtonPressed, "at least one metadata source stays on");
            await FocusAndConfirmNamed("LocalSource");
        }

        // R18: the launcher's own file browser, with the controller: folders, a file, Back up one level, and a save
        // that asks before replacing.
        async Task CheckFileBrowserR18()
        {
            string root = Path.Combine(_dataDirectory, "r18-files");
            Directory.CreateDirectory(Path.Combine(root, "Juegos"));
            File.WriteAllBytes(Path.Combine(root, "Juegos", "juego.exe"), [1]);
            File.WriteAllBytes(Path.Combine(root, "notas.txt"), [1]);
            string? picked = null;
            ShowFileBrowser("SmokeBrowser", "Smoke", null, FileBrowserMode.OpenFile, [".exe"], root, null, path => picked = path);
            var browser = Dialog("SmokeBrowser");
            await Until(() => browser.Visible && browser.GuiGetFocusOwner() is PrismLine { Name: var focused } && focused == "FileBrowserFolder",
                "the file browser opens on its first folder");
            Require(InWindow<Label>(browser, "FileBrowserPath").TooltipText == root && !FindChildrenIn<PrismLine>(browser).Any(row => row.Title == "notas.txt"),
                "the browser shows where it is and only the wanted files");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => InWindow<Label>(browser, "FileBrowserPath").TooltipText == Path.Combine(root, "Juegos")
                && browser.GuiGetFocusOwner() is PrismLine { Title: "juego.exe" }, "Confirm enters the folder and selects its file");
            await Tap((JoyButton)_controls.Back);
            await Until(() => InWindow<Label>(browser, "FileBrowserPath").TooltipText == root && browser.GuiGetFocusOwner() is PrismLine { Title: "Juegos" },
                "Back goes up one level and selects the folder left");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => browser.GuiGetFocusOwner() is PrismLine { Title: "juego.exe" }, "into the folder again");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => picked == Path.Combine(root, "Juegos", "juego.exe") && (!IsInstanceValid(browser) || !browser.Visible), "Confirm on a file chooses it and closes the browser");

            picked = null;
            File.WriteAllBytes(Path.Combine(root, "copia.plbackup"), [1]);
            ShowFileBrowser("SmokeSave", "Smoke", null, FileBrowserMode.SaveFile, [".plbackup"], root, "copia", path => picked = path);
            var save = Dialog("SmokeSave");
            await Until(() => save.Visible, "the save browser opens");
            var choose = InWindow<Button>(save, "FileBrowserChoose");
            choose.EmitSignal(BaseButton.SignalName.Pressed);
            Require(picked is null && InWindow<Label>(save, "FileBrowserStatus").Visible, "saving over an existing file asks first");
            choose.EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => picked == Path.Combine(root, "copia.plbackup"), "a second press replaces it, with the extension added");
            await Until(() => !IsInstanceValid(save) || !save.Visible, "the save browser closes");
            Require(!FindChildrenIn<FileDialog>(GetTree().Root).Any(), "no Godot file dialog is used");
        }

        // R17: the graphics profiles apply at once to the open scenes, «high» is the default, the Shelf's art arrives
        // without blocking, and no scene uses bloom, upscaling, temporal smoothing or HDR.
        async Task CheckGraphicsR17(LauncherProfile owner)
        {
            Require(CurrentGraphics == GraphicsPreferences.Default && CurrentGraphics.Preset == GraphicsPreset.High, "the first start uses the «high» graphics profile");
            string folder = Path.Combine(_dataDirectory, "r17-smoke");
            Directory.CreateDirectory(folder);
            string rom = Path.Combine(folder, "r17.bin");
            File.WriteAllBytes(rom, [1]);
            string art = Path.Combine(folder, "r17-spine.png");
            using (var image = Image.CreateEmpty(120, 1500, false, Image.Format.Rgba8))
            {
                image.Fill(Colors.OrangeRed);
                image.SavePng(art);
            }
            _database.Library.ImportMany([new GameImport(GameSource.Rom, rom, "PlayStation", Title: "R17 graphics")]);
            var game = _database.Library.ListAll(owner.Id).Single(entry => entry.Title == "R17 graphics");
            _database.Resources.Import(game.Id, ResourceKind.Spine, art);
            ShowShelf(FreshProfile(owner), ShelfStore.PlatformKey("PlayStation"), game.Id);
            await Until(() => _interface?.Type == LauncherInterface.Shelf, "the Shelf opens for the graphics check");
            SubViewport View() => FindChildrenIn<SubViewport>(this).Single(viewport => viewport.Name == "ShelfViewport");
            DirectionalLight3D Lamp() => FindChildrenIn<DirectionalLight3D>(this).Single(light => light.Name == "ShelfLamp");
            WorldEnvironment World() => FindChildrenIn<WorldEnvironment>(this).Single(world => world.Name == "ShelfEnvironment");
            // The spine is decoded away from the main thread, reduced to the spine size and with mipmaps for the angle.
            await Until(() => FindChildrenIn<MeshInstance3D>(this).Any(mesh => mesh.Name == "ShelfSpine"
                && mesh.MaterialOverride is StandardMaterial3D { AlbedoTexture: { } texture, Transparency: BaseMaterial3D.TransparencyEnum.Disabled }
                && texture.GetHeight() == CurrentGraphics.SpineMax && texture.GetImage().HasMipmaps()), "the Shelf's spine arrives from the background loader at the spine size: "
                + string.Join("; ", FindChildrenIn<MeshInstance3D>(this).Where(mesh => mesh.Name.ToString().StartsWith("ShelfSpine") || mesh.Name.ToString().StartsWith("ShelfCover"))
                    .Select(mesh => mesh.MaterialOverride is StandardMaterial3D m ? $"{mesh.Name} {m.Transparency} {m.AlbedoTexture?.GetHeight()} {m.AlbedoTexture?.GetImage()?.HasMipmaps()}" : mesh.Name.ToString()))
                + $" boxes {FindChildrenIn<MeshInstance3D>(this).Count(mesh => mesh.Name.ToString().StartsWith("ShelfBox"))}");
            Require(View().Msaa3D == Viewport.Msaa.Msaa4X && Lamp().ShadowEnabled && World().Environment.SsaoEnabled
                && View().AnisotropicFilteringLevel == Viewport.AnisotropicFiltering.Anisotropy8X, "«high» smooths, shadows and darkens the Shelf");
            SaveGraphics(GraphicsPreferences.For(GraphicsPreset.Low));
            Require(View().Msaa3D == Viewport.Msaa.Disabled && View().ScreenSpaceAA == Viewport.ScreenSpaceAAEnum.Fxaa && !Lamp().ShadowEnabled
                && !World().Environment.SsaoEnabled, "«low» applies at once to the open Shelf: FXAA, no shadows and no ambient occlusion");
            SaveGraphics(GraphicsPreferences.For(GraphicsPreset.Ultra));
            Require(View().Msaa3D == Viewport.Msaa.Msaa8X && Lamp().ShadowEnabled && View().AnisotropicFilteringLevel == Viewport.AnisotropicFiltering.Anisotropy16X,
                "«ultra» applies at once too");
            SaveGraphics((CurrentGraphics with { Reflections = false }).Recomputed());
            Require(_database.GetGraphicsPreferences().Preset == GraphicsPreset.Custom, "an individual option makes the profile custom");
            // The Shelf's own shadow switch still rules over the profile.
            SaveGraphics(GraphicsPreferences.Default);
            Require(View().Msaa3D == Viewport.Msaa.Msaa4X && Lamp().ShadowEnabled, "back to «high»");
            foreach (var viewport in FindChildrenIn<SubViewport>(this).Append<Viewport>(GetViewport()))
                Require(Mathf.IsEqualApprox(viewport.Scaling3DScale, 1) && viewport.Scaling3DMode == Viewport.Scaling3DModeEnum.Bilinear && !viewport.UseTaa && !viewport.UseHdr2D,
                    $"{viewport.Name} renders at native resolution, without FSR, temporal smoothing or HDR");
            foreach (var world in FindChildrenIn<WorldEnvironment>(this))
                Require(world.Environment?.GlowEnabled != true, $"{world.Name} has no bloom");
            // Settings shows the profile and its options; the quick window offers the profile.
            var options = SettingsCategories(FreshProfile(owner)).Single(category => category.Name == "SettingsDisplay").Options().Select(option => option.Name).ToList();
            foreach (string name in new[] { "GraphicsPreset", "GraphicsShadows", "GraphicsAntialiasing", "GraphicsReflections", "GraphicsOcclusion", "GraphicsAnisotropy", "GraphicsTextures" })
                Require(options.Contains(name), $"Settings offers {name}");
            Require(SettingsCategories(FreshProfile(owner)).Single(category => category.Name == "SettingsStorage").Options().Any(option => option.Name == "StorageCacheLimit"),
                "Settings offers the cache limit");
            _database.Library.Remove(game.Id);
            ShowGrid(FreshProfile(owner));
            await Until(() => _interface?.Type == LauncherInterface.Grid, "back to the Grid after the graphics check");
        }

        // R16: the ambient music, the volume per category, the sounds of the active interface in the universal menu, the
        // discreet error, the notifications (stacked, none during a game) and the fast navigation.
        async Task CheckAudioR16(LauncherProfile owner)
        {
            await Until(() => _bootLayer is null, "the start logo leaves by itself in under two seconds");
            await Until(() => _ambient!.Current == LauncherInterface.Grid, "the Grid's ambient music plays while nothing else sounds");
            SaveSoundPreferences(owner.Id, sound => sound with { InterfaceVolume = 30, AmbientVolume = 0 });
            Require(Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(SoundPacks.Bus)), AudioPriority.Decibels(30))
                && AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(AmbientMusic.Bus)) <= -79, "each category has its own volume");
            SaveSoundPreferences(owner.Id, _ => SoundPreferences.Default);
            // The sounds are off by default (Controls); switched on for this check and restored after it.
            var controls = _controls;
            ApplyControls(controls with { Sounds = true });
            _gridSounds!.Enabled = true;
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is { Closing: false }, "the universal shortcut opens the menu");
            var before = _gridSounds!.LastCue;
            await Tap(JoyButton.DpadDown);
            Require(_gridSounds.LastCue == GridSounds.Cue.Move, $"the universal menu sounds with the active interface's set (was {before}, now {_gridSounds.LastCue})");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is null, "Back closes the universal menu");
            ShowNotice("R16ErrorNotice", NoticeKind.Error, "Error", "Test", null, null);
            Require(_gridSounds.LastCue == GridSounds.Cue.Edge, "an important error comes in a window with a discreet sound");
            Dialog("R16ErrorNotice").Hide();
            ApplyControls(controls);
            _gridSounds.Enabled = false;
            await Frame();
            foreach (var name in new[] { "R16A", "R16B", "R16C", "R16D" })
                ShowToast(name, null, name, "", "info");
            await Frame();
            await Frame();
            var cards = Toasts();
            Require(cards.Count == 3 && cards[^1].Name == "R16D" && cards[^1].Position.Y < cards[0].Position.Y && cards.All(card => card.FocusMode == FocusModeEnum.None),
                "at most three cards, the newest at the top, never taking the focus");
            _gameRunning = true;
            UpdateAudio();
            Require(Toasts().Count == 0 && ShowToast("R16Game", null, "Game", "", "info") is null && _ambient!.Current is null,
                "a running game clears the cards, drops new ones and silences the ambient music");
            _gameRunning = false;
            UpdateAudio();
            Require(_ambient!.Current == LauncherInterface.Grid && Toasts().Count == 0, "after the game the ambient music returns and no dropped card appears");
            UniversalMotion.Navigated(1_000);
            UniversalMotion.Navigated(1_100);
            Require(UniversalMotion.Rapid && UniversalMotion.Scaled(0.2, false) == 0.1 && UniversalMotion.Scaled(0.2, true) == 0, "fast navigation halves the animations");
            UniversalMotion.Navigated(2_000);
            Require(!UniversalMotion.Rapid, "a pause restores the normal speed");
        }

        async Task PressKey(Godot.Key key, bool ctrl = false)
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, CtrlPressed = ctrl, Pressed = true });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, CtrlPressed = ctrl, Pressed = false });
            Input.FlushBufferedEvents();
            await Frame();
        }

        // F12-09: version, credits, the third-party notices and the engine's licenses.
        // R2: the universal menu as a right-hand panel with its eleven sections, submenus in the same panel with the
        // selection restored on the way back, and Back doing nothing at the top level of an interface.
        // R12: the Settings screen. Every category with its options and descriptions, the controller route between
        // the two columns, the values that change in place and persist, no community content, and the way back.
        // R13: the global search over the XMB. With the controller the keyboard opens at once; typing on a physical
        // keyboard writes in it; the results come in sections with pictures (an application with its original Windows
        // icon); choosing a game returns to the interface with that game selected.
        async Task CheckGlobalSearchR13(GameEntry game)
        {
            string explorer = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Windows), "explorer.exe");
            long appId = _database.Apps.Add("Explorador fixture", explorer, "");
            await Tap(LauncherInput.Button(ShortcutAction.Search));
            await Until(() => AllPopups().Any(popup => popup.Name == "GlobalSearch" && popup.Visible), "the XMB search shortcut opens the global search");
            await Frame();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible),
                "Confirm on the search field opens the keyboard");
            var search = Dialog("GlobalSearch");
            var field = FindChildrenIn<LineEdit>(search).Single(item => item.Name == "GlobalSearchField");
            foreach (char character in game.Title)
            {
                Input.ParseInputEvent(new InputEventKey { Unicode = character, Pressed = true });
                Input.FlushBufferedEvents();
                await Frame();
                Input.ParseInputEvent(new InputEventKey { Unicode = character, Pressed = false });
                Input.FlushBufferedEvents();
            }
            await PressKey(Key.Enter);
            Require(field.Text == game.Title && !AllPopups().Any(popup => popup.Name == "OnScreenKeyboard" && popup.Visible),
                $"the physical keyboard types in the on-screen keyboard and Enter confirms ({field.Text})");
            await Until(() => FindChildrenIn<Button>(search).Any(button => button.Name == $"SearchGame{game.Id}"),
                "the search finds the game in the video games section");
            Require(FindChildrenIn<Control>(search).Any(node => node.Name == "GlobalSearchGames"), "the games have their own section");

            void Search(string text)
            {
                field.Text = text;
                field.EmitSignal(LineEdit.SignalName.TextChanged, text);
            }
            Search("explorador FIXTURE");
            await Until(() => FindChildrenIn<Button>(search).Any(button => button.Name == $"SearchApp{appId}"),
                "the search ignores case and finds the application");
            var app = _database.Apps.List().Single(item => item.Id == appId);
            var picture = TilePicture(FindChildrenIn<Button>(search).Single(button => button.Name == $"SearchApp{appId}"));
            Require(AppIconTexture(app) is { } icon && picture.Texture == icon && icon.GetWidth() >= 32,
                "the application shows its original Windows icon");
            if (_database.Music.Albums().FirstOrDefault() is { } album)
            {
                Search(album.Title);
                await Until(() => FindChildrenIn<Button>(search).Any(button => button.Name == $"SearchAlbum{album.Id}"),
                    "the search finds an album in the music section");
            }
            Search(game.Title);
            await Until(() => FindChildrenIn<Button>(search).Any(button => button.Name == $"SearchGame{game.Id}"), "the game is found again");
            FindChildrenIn<Button>(search).Single(button => button.Name == $"SearchGame{game.Id}").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Count == 0 && _interfaceBrowser?.Name == "XmbBrowser"
                && FindChildrenIn<Label>(_interfaceBrowser!).Any(label => label.Name == "XmbSelectedTitle" && label.Text == game.Title),
                $"choosing a game returns to the XMB with that game selected (screen {_interfaceBrowser?.Name}, windows {_windowLayer.Count}, "
                + $"title {(_interfaceBrowser is { } shown ? FindChildrenIn<Label>(shown).FirstOrDefault(label => label.Name == "XmbSelectedTitle")?.Text : "-")}, wanted {game.Title})");
            _database.Apps.Remove(appId);
        }

        // The providers screen: sections, rows with their value, the card of the selected provider, the order of the album
        // art and the record search, every change saved at once.
        async Task CheckProviderSettings()
        {
            Control Live(string name) => FindChildrenIn<Control>(SmokeScreen).Single(node => node.Name == name && !node.IsQueuedForDeletion());
            bool Has(string name) => FindChildrenIn<Control>(SmokeScreen).Any(node => node.Name == name && !node.IsQueuedForDeletion());
            async Task Focus(string name)
            {
                await Until(() => Has(name), $"the providers screen shows {name}");
                Live(name).GrabFocus();
                await Frame();
            }
            async Task Press(string name)
            {
                await Focus(name);
                await Tap((JoyButton)_controls.Confirm);
                await Frame();
            }
            async Task Section(string name)
            {
                await Focus(name);
                await Until(() => _providersView!.Section == name, $"the providers screen shows the section {name}");
            }
            string Names(Node parent, string prefix) => string.Join(",", parent.GetChildren().OfType<HBoxContainer>().Select(row => row.Name.ToString())
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).Select(name => name[prefix.Length..]));
            Require(_providersView!.Sections.GetChildren().OfType<PrismCard>().Select(row => row.Name.ToString())
                .SequenceEqual(["ProvidersGames", "ProvidersCover", "ProvidersBack", "ProvidersVinyl"]) && Has("ProvidersCoverGroup"),
                "the providers screen has the games and the album's front, back and record");

            // Games: one order for every image.
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "ProviderEnabledlaunchbox", "right enters the game providers, on the first one");
            string games = Names(_providersView.Content, "Provider");
            Require(games == "launchbox,steamgriddb,commons,bing,archive", $"the games list only the providers of game images, in order ({games})");
            Require(((ProviderLine)Live("ProviderEnabledlaunchbox")).On == true, "each provider shows whether it is on");
            await Focus("ProviderEnabledsteamgriddb");
            Require(((LineEdit)Live("ProviderKeysteamgriddb")).Secret && Has("ProviderTeststeamgriddb"), "the card of a provider with a key shows the key hidden and its check");
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "ProviderUpsteamgriddb", "right goes from a provider to its arrows");
            await Tap(JoyButton.DpadLeft);
            await Press("ProviderEnabledbing");
            await Until(() => !_database.Providers.Order().Single(item => item.Provider.Id == "bing").Enabled
                && GetViewport().GuiGetFocusOwner()?.Name == "ProviderEnabledbing" && ((ProviderLine)Live("ProviderEnabledbing")).On == false,
                "Confirm switches a provider off at once and keeps it selected");
            await Press("ProviderEnabledbing");
            await Until(() => _database.Providers.Order().Single(item => item.Provider.Id == "bing").Enabled, "and on again");
            await Press("ProviderDownsteamgriddb");
            string order = string.Join(",", _database.Providers.Order().Select(item => item.Provider.Id));
            Require(order == "launchbox,commons,steamgriddb,musicbrainz,discogs,itunes,theaudiodb,deezer,bing,archive", $"the games keep the new order at once ({order})");
            await Focus("ProviderEnabledlaunchbox");
            Require(Has("ProviderLaunchBoxUpdate") && Has("ProviderLaunchBoxInfo"), "the games have the LaunchBox database and its state");
            await Tap((JoyButton)_controls.Back);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "ProvidersGames", "Back goes from the rows to their section");

            // Albums: the front and the back, each with its order.
            await Section("ProvidersCover");
            string cover = Names(Live("ProviderMusicList"), "Provider");
            Require(cover == "discogs,musicbrainz,itunes,theaudiodb,deezer,bing" && Has("ProviderMusicLibrary"), $"the front lists its providers in its order ({cover})");
            await Focus("ProviderEnabledtheaudiodb");
            Require(((Label)Live("ProviderStatetheaudiodb")).Text.Contains(T("Contraportada", "Back cover")) && Has("ProviderTesttheaudiodb"),
                "the card says which album images a provider offers and can check it");
            await Section("ProvidersBack");
            string back = Names(Live("ProviderMusicList"), "Provider");
            Require(back == "discogs,musicbrainz,theaudiodb,bing", $"the back lists only the providers that offer it ({back})");
            await Press("ProviderDowndiscogs");
            string backOrder = string.Join(",", _database.Providers.MusicOrder(MusicArt.Back).Select(item => item.Id));
            Require(backOrder == "musicbrainz,discogs,theaudiodb,bing", $"the back keeps its own order at once ({backOrder})");
            Require(string.Join(",", _database.Providers.MusicOrder(MusicArt.Cover).Select(item => item.Id)) == cover, "and the front keeps its own");
            await Press("ProviderMusicReset");
            await Until(() => string.Join(",", _database.Providers.MusicOrder(MusicArt.Back).Select(item => item.Id)) == back, "the back's default order can be restored");

            // The record: its own order and switches, and the options of its search.
            await Section("ProvidersVinyl");
            var vinylRows = FindChildrenIn<VinylSourceRow>(SmokeScreen).Where(row => !row.IsQueuedForDeletion()).Select(row => row.SourceId).ToArray();
            Require(vinylRows.SequenceEqual(["discogs", "musicbrainz", "bing"]) && ((ProviderLine)Live("VinylSourceEnabledbing")).On == false
                && ((ProviderLine)Live("VinylLevel")).Value == T("Rápida", "Quick") && Has("VinylEscalate") && Has("VinylUncertainDefault") && Has("ProviderMusicLibrary"),
                $"the record lists its providers in order with Bing off, and its search options ({string.Join(",", vinylRows)})");
            await Focus("VinylSourceEnableddiscogs");
            Require(((LineEdit)Live("ProviderKeydiscogs")).Secret, "the record's providers have their card with the key");
            await Press("VinylSourceUpmusicbrainz");
            await Press("VinylSourceEnabledbing");
            await Until(() => _database.VinylSearch.Settings().Sources.Single(item => item.Id == "bing").Enabled, "a record provider switches on at once");
            var vinylSaved = _database.VinylSearch.Settings();
            Require(vinylSaved.Sources[0].Id == "musicbrainz" && vinylSaved.Sources[1].Id == "discogs", "the record keeps its new order");
            Require(_database.Providers.Order().Single(item => item.Provider.Id == "bing").Enabled, "the record's switches do not touch the other images");
            await Press("VinylSourcesReset");
            await Until(() => _database.VinylSearch.Settings().Sources[0].Id == "discogs"
                && !_database.VinylSearch.Settings().Sources.Single(item => item.Id == "bing").Enabled, "the default order of the record can be restored");
            await Tap((JoyButton)_controls.Back);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "ProvidersVinyl", "Back returns to the section");
            _database.VinylSearch.Save(new VinylSearchSettings());
            _database.Providers.Save([]);
            foreach (var art in new[] { MusicArt.Cover, MusicArt.Back, MusicArt.Vinyl })
                _database.Providers.SaveMusicOrder(art, []);
        }

        async Task CheckSettingsR12(LauncherProfile profile)
        {
            await PressMenuRow("UniversalUser");
            await Until(() => SettingsShown && GetViewport().GuiGetFocusOwner()?.Name == "SettingsUsers" && _menu is null,
                "User and settings opens the Settings screen with the first category selected");
            string[] expected = ["SettingsUsers", "SettingsInterfaces", "SettingsDisplay", "SettingsAudio", "SettingsControls", "SettingsEmulators",
                "SettingsMetadata", "SettingsResources", "SettingsStorage", "SettingsWindows", "SettingsSystem"];
            Require(SettingsRows("categories").Select(row => row.Name.ToString()).SequenceEqual(expected), "Settings lists its eleven categories in order");
            for (int index = 0; index < expected.Length; index++)
            {
                if (index > 0)
                    await Tap(JoyButton.DpadDown);
                await Until(() => GetViewport().GuiGetFocusOwner()?.Name == expected[index] && _settingsView!.Category == expected[index], $"down selects {expected[index]}");
                await Frame();
                Require(SettingsRows("categories").Where(row => row.ButtonPressed).Select(row => row.Name.ToString()).SequenceEqual([expected[index]]),
                    $"only the current Settings category {expected[index]} remains selected");
                var options = _settingsView!.Rows.ToArray();
                Require(options.Length > 0 && options.All(row => !string.IsNullOrWhiteSpace(row.Description)) && Stacked([.. options.Where(row => row.GetParent() is VBoxContainer)])
                    && _settingsView!.Title.Text == SettingsRows("categories")[index].Text, $"{expected[index]} shows its options, each with a description");
            }
            var every = SettingsCategories(_store.GetActiveProfile()!).SelectMany(category => category.Options().Select(option => option.Name)).ToHashSet();
            foreach (string name in new[] { "UsersEdit", "UsersNew", "SettingsStartup", "StartupEnabled", "DisplayTextSize", "DisplayContrast", "DisplayMotion", "DisplayFps",
                "UniversalMonitor", "UniversalAudio", "SettingsMusic", "SettingsVideo", "ControlsOpen", "EmulatorsOpen", "MetadataSources", "ResourcesRegion",
                "ResourcesPerInterface", "ResourcesPcFormat", "ResourcesProviders", "StorageOpen", "StorageDownloads", "UniversalSettings", "SystemBackup", "SystemWizard", "SystemAbout" })
                Require(every.Contains(name), $"Settings keeps {name}");
            string PcFormatValue() => SettingsCategories(_store.GetActiveProfile()!).SelectMany(category => category.Options()).Single(option => option.Name == "ResourcesPcFormat").Value!;
            Require(PcFormatValue() == T("Caja de DVD", "DVD case"), "Settings shows the DVD case as the PC default (2026-12-18)");
            _database.PhysicalFormats.PcDefault = PcPresentation.Booklet;
            Require(PcFormatValue() == T("Folleto digital", "Digital booklet"), "Settings shows the booklet once chosen");
            _database.PhysicalFormats.PcDefault = PcPresentation.Dvd;
            Require(!SettingsCategories(_store.GetActiveProfile()!).SelectMany(category => category.Options().Select(option => option.Title + option.Description).Append(category.Title + category.Description))
                .Any(text => text.Contains("omunitari", StringComparison.OrdinalIgnoreCase) || text.Contains("ommunity", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("paquete", StringComparison.OrdinalIgnoreCase) || text.Contains("package", StringComparison.OrdinalIgnoreCase)),
                "no category or option of Settings offers community content");

            // Right enters the options, Left goes back to the category; a value changes in place and persists.
            SettingsRows("categories").Single(row => row.Name == "SettingsDisplay").GrabFocus();
            await Until(() => _settingsView!.Category == "SettingsDisplay", "Display is selected");
            await Tap(JoyButton.DpadRight);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "DisplayPreset", "right enters the options of the category");
            await Tap(JoyButton.DpadLeft);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "SettingsDisplay", "left goes back to the category");
            await Tap(JoyButton.DpadRight);
            var start = _store.GetActiveProfile()!.Settings.Display;
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            Require(GetViewport().GuiGetFocusOwner()?.Name == "DisplayContrast", "down moves through the options");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _store.GetActiveProfile()!.Settings.Display.HighContrast != start.HighContrast && GetViewport().GuiGetFocusOwner()?.Name == "DisplayContrast"
                && SettingsOptionRow("DisplayContrast").Value == OnOff(!start.HighContrast),
                "high contrast changes in place, is saved and keeps its option selected");
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _store.GetActiveProfile()!.Settings.Display.HighContrast == start.HighContrast, "pressing again restores it");
            await Tap(JoyButton.DpadUp);
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _store.GetActiveProfile()!.Settings.Display.TextPercent == NextOf(TextSizes, start.TextPercent)
                && Theme.DefaultFontSize > 16 * start.TextPercent / 100, "the text size is saved and applied to the whole launcher");
            SaveProfileSettings(profile.Id, settings => settings with { Display = start });
            Require(_display == start, "the original appearance is back");

            // The startup interface cycles among the enabled interfaces.
            var interfaces = SettingsRows("categories").Single(row => row.Name == "SettingsInterfaces");
            interfaces.GrabFocus();
            await Until(() => _settingsView!.Category == "SettingsInterfaces", "Interfaces is selected");
            var startup = _store.GetActiveProfile()!.Settings.StartupInterface;
            SettingsRows("options").Single(row => row.Name == "SettingsStartup").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _store.GetActiveProfile()!.Settings.StartupInterface != startup, "the startup interface changes in place and is saved");
            SaveProfileSettings(profile.Id, settings => settings with { StartupInterface = startup });

            // The user's report (2026-12-24): the interfaces are chosen on one page of their own, not through the steps of the profile.
            var hadInterfaces = _store.GetActiveProfile()!.Settings;
            var turned = Interfaces.First(type => type != hadInterfaces.StartupInterface && type != MenuInterface());
            async Task TurnInterface(bool save)
            {
                await PressSettingsRow("StartupEnabled");
                await Until(() => FindChildrenIn<Button>(SmokeScreen).Any(button => button.Name == $"WizardCard{turned}"), "the interfaces open on their page");
                Require(!FindChildrenIn<Control>(SmokeScreen).Any(part => part.Name.ToString() is "WizardProgress" or "WizardNext"), "the page of the interfaces has no steps");
                FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == $"WizardCard{turned}").GrabFocus();
                await Tap((JoyButton)_controls.Confirm);
                if (save)
                {
                    FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == "WizardSave").EmitSignal(BaseButton.SignalName.Pressed);
                    await Frame();
                    if (AllPopups().FirstOrDefault(popup => popup.Name == "DisabledResourcesConfirm" && popup.Visible) is { } kept)
                        FindChildrenIn<Button>(kept).Single(button => button.Text == T("Conservar", "Keep")).EmitSignal(BaseButton.SignalName.Pressed);
                }
                else
                    await Tap((JoyButton)_controls.Back);
                await Until(() => SettingsShown && GetViewport().GuiGetFocusOwner()?.Name == "StartupEnabled", "the interfaces return to their option in Settings");
            }
            // 2026-12-25: the start of the consoles is turned on and off here, and going through the interfaces keeps it.
            SettingsRows("options").Single(row => row.Name == "SettingsIntros").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(!_store.GetActiveProfile()!.Settings.Intros, "the start animations are switched off in Settings");
            await TurnInterface(save: false);
            Require(_store.GetActiveProfile()!.Settings.Interfaces == hadInterfaces.Interfaces, "Back leaves the interfaces as they were");
            await TurnInterface(save: true);
            Require(_store.GetActiveProfile()!.Settings.Interfaces == (hadInterfaces.Interfaces ^ turned), "Confirm on an interface turns it on or off, and Save keeps it");
            Require(!_store.GetActiveProfile()!.Settings.Intros, "saving the interfaces leaves the start animations switched off");
            SaveProfileSettings(profile.Id, settings => settings with { Intros = true, Interfaces = hadInterfaces.Interfaces, StartupInterface = hadInterfaces.StartupInterface });
            RefreshSettingsOptions(_settingsView!);

            // 2026-12-18: the image providers are a full screen with the layout of Settings; Back returns to their option.
            SettingsRows("categories").Single(row => row.Name == "SettingsResources").GrabFocus();
            await Until(() => _settingsView!.Category == "SettingsResources", "Artwork is selected");
            await PressSettingsRow("ResourcesProviders");
            await Until(() => ProvidersShown && GetViewport().GuiGetFocusOwner()?.Name == "ProvidersGames", "the image providers open as a full screen on their first section");
            await CheckProviderSettings();
            await Tap((JoyButton)_controls.Back);
            await Until(() => SettingsShown && !ProvidersShown && GetViewport().GuiGetFocusOwner()?.Name == "ResourcesProviders",
                "Back from the providers returns to their option in Settings");

            // A window opened from Settings returns to its option.
            SettingsRows("categories").Single(row => row.Name == "SettingsMetadata").GrabFocus();
            await Until(() => _settingsView!.Category == "SettingsMetadata", "Library and metadata is selected");
            await Tap(JoyButton.DpadRight);
            await Tap((JoyButton)_controls.Confirm);
            var sources = Dialog("MetadataSourcesDialog");
            await Tap((JoyButton)_controls.Back);
            await Until(() => (!IsInstanceValid(sources) || !sources.Visible) && GetViewport().GuiGetFocusOwner()?.Name == "MetadataSources",
                "closing a window of Settings returns to its option");

            // Back: from the options to the category, then out of Settings to the menu where it was.
            await Tap((JoyButton)_controls.Back);
            await Until(() => GetViewport().GuiGetFocusOwner()?.Name == "SettingsMetadata", "Back goes from the options to the categories");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false } menu && menu.Path.Count == 1 && menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalUser" && !SettingsShown,
                "Back leaves Settings for the menu, with User and settings selected");
        }

        async Task CheckUniversalMenuR2(LauncherProfile profile)
        {
            var browser = _interfaceBrowser!;
            var focus = GetViewport().GuiGetFocusOwner();
            {
                await Tap((JoyButton)_controls.Back);
                await PressKey(Key.Escape);
                Require(_interfaceBrowser == browser && _windowLayer.Count == 0 && _menu is null && GetViewport().GuiGetFocusOwner() == focus
                    && !FindChildrenIn<Label>(this).Any(label => label.Text == T("Perfiles locales", "Local profiles")),
                    "B and Esc do nothing at the top level of the interface and never open the old profile menu");
            }
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is { Closing: false }, "Menu opens the universal menu");
            Require(MenuRows().Length == 7 && MenuRows()[0].HasFocus(), "the menu opens with its seven sections and the first one selected");
            await Frame();
            // Over the Grid the later groups sit two to a line: each line below the previous one, never overlapping.
            var menuRows = MenuRows();
            bool sideBySide = menuRows.Zip(menuRows.Skip(1)).All(pair => pair.Second.GetGlobalRect().Position.Y >= pair.First.GetGlobalRect().End.Y - 1
                || (Mathf.IsEqualApprox(pair.Second.GetGlobalRect().Position.Y, pair.First.GetGlobalRect().Position.Y)
                    && pair.Second.GetGlobalRect().Position.X >= pair.First.GetGlobalRect().End.X - 1));
            Require(_menu?.Floating == true ? sideBySide && menuRows.All(row => row.Size.Y >= row.GetThemeDefaultFontSize()) : Stacked(menuRows),
                $"the menu rows are laid out one below the other ({string.Join(", ", menuRows.Select(row => row.GetGlobalRect()))})");
            await Tap(JoyButton.DpadDown);
            Require(MenuRows()[1].HasFocus() && _interfaceBrowser == browser, "the controller moves in the menu, not in the interface below");
            // 2026-12-18: the quick settings are above the sections (no power: it is in Exit and power).
            Require(FindChildrenIn<Button>(_menu!.Side).Select(button => button.Name.ToString()).Where(name => name is "UniversalAudio" or "UniversalGraphics"
                    or "UniversalMonitor" or "UniversalSettings").SequenceEqual(["UniversalAudio", "UniversalGraphics", "UniversalMonitor", "UniversalSettings"]),
                "the quick settings are Audio, graphics performance, Monitor and Windows settings");
            // R12: the quick graphics settings save at once.
            int savedFps = _store.GetActiveProfile()!.Settings.Display.Fps;
            await PressMenuRow("UniversalGraphics");
            var graphics = Dialog("GraphicsQuick");
            // Look «Equipo» (2026-12-24): one more section of the computer's page; the graphics quality comes first.
            string InGraphics() => graphics.GuiGetFocusOwner()?.Name.ToString() ?? "";
            Require(InGraphics() == $"GraphicsQuality{CurrentGraphics.Preset}", $"the performance section starts on the quality in use ({InGraphics()})");
            var savedGraphics = CurrentGraphics;
            await Tap(JoyButton.DpadLeft);
            await Tap((JoyButton)_controls.Confirm);
            Require(CurrentGraphics.Preset != savedGraphics.Preset && InGraphics() == $"GraphicsQuality{CurrentGraphics.Preset}", "Confirm on another quality applies it at once");
            SaveGraphics(savedGraphics);
            await Tap(JoyButton.DpadDown);
            Require(InGraphics().StartsWith("GraphicsFps", StringComparison.Ordinal), $"down goes to the frame rate limits ({InGraphics()})");
            InWindow<Button>(graphics, "GraphicsFps144").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(_store.GetActiveProfile()!.Settings.Display.Fps == 144, "the frame rate limit is saved at once");
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            Require(InGraphics() == "GraphicsLowPower", $"the switches follow ({InGraphics()})");
            bool savedMotion = _store.GetActiveProfile()!.Settings.Display.ReduceMotion;
            await Tap((JoyButton)_controls.Confirm);
            Require(_store.GetActiveProfile()!.Settings.Display is { Fps: 30, ReduceMotion: true } && InWindow<Button>(graphics, "GraphicsMotion").ButtonPressed, "Low power holds the frames and the motion");
            await Tap((JoyButton)_controls.Confirm);
            Require(_store.GetActiveProfile()!.Settings.Display.Fps == DisplayPreferences.Default.Fps, "and gives them back");
            await Tap(JoyButton.LeftShoulder);
            Require(InGraphics().StartsWith("WindowsMode", StringComparison.Ordinal), $"the shoulders go along the sections ({InGraphics()})");
            await Tap(JoyButton.RightShoulder);
            SaveProfileSettings(profile.Id, settings => settings with { Display = settings.Display with { ReduceMotion = savedMotion } });
            SaveProfileSettings(profile.Id, settings => settings with { Display = settings.Display with { Fps = savedFps } });
            await Tap((JoyButton)_controls.Back);
            await Until(() => !IsInstanceValid(graphics) || !graphics.Visible, "Back closes the graphics window");
            await Until(() => _menu is { Closing: false } menu && menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalGraphics", "the menu selects graphics again");
            await Tap(JoyButton.DpadRight);
            Require(_menu!.Dialog.GuiGetFocusOwner()?.Name == "UniversalMonitor", "right moves along the quick settings");
            // 2026-12-23: the volume has its own row, where left and right change it; the left face button makes the quick change.
            await Tap(JoyButton.DpadUp);
            Require(_menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalAudio", "up goes from the tiles to the volume");
            // 2026-12-23: an option with a page of its own opens only with Confirm, never with right.
            MenuRows().Single(row => row.Name == "UniversalLibrary").GrabFocus();
            await Tap(JoyButton.DpadRight);
            Require(_menu.Path.Count == 1, "right does not open the page of an option");
            FindChildrenIn<Button>(_menu.Side).Single(button => button.Name == "UniversalAudio").GrabFocus();
            await Frame();
            var realAudio = _systemAudio;
            var quickAudio = new SmokeAudio { Master = 0.32f };
            _systemAudio = quickAudio;
            string QuickValue(string tile) => FindChildrenIn<Label>(FindChildrenIn<Button>(_menu!.Side).Single(button => button.Name == tile))
                .Single(label => label.Name == "UniversalTileValue").Text;
            var quickButton = (JoyButton)(int)MenuQuickButton();
            await Tap(JoyButton.DpadRight);
            Require(Math.Abs(quickAudio.Master - 0.35f) < 0.001f && QuickValue("UniversalAudio") == "35 %" && _menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalAudio",
                $"right raises the volume to the next step without leaving it ({quickAudio.Master})");
            await Tap(JoyButton.DpadLeft);
            Require(Math.Abs(quickAudio.Master - 0.3f) < 0.001f, $"left lowers the volume ({quickAudio.Master})");
            await Tap(quickButton);
            Require(quickAudio.MasterMuted && QuickValue("UniversalAudio") == T("Silencio", "Muted"), "the quick button mutes");
            await Tap(JoyButton.DpadRight);
            Require(!quickAudio.MasterMuted && QuickValue("UniversalAudio") == "35 %", "changing the volume brings the sound back");
            _systemAudio = realAudio;
            await Tap(JoyButton.DpadDown);
            Require(_menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalGraphics", "down goes from the volume to the tiles");
            var quickGraphics = CurrentGraphics;
            await Tap(quickButton);
            Require(CurrentGraphics.Preset == NextGraphicsPreset(quickGraphics).Preset && QuickValue("UniversalGraphics") == GraphicsPresetName(CurrentGraphics.Preset),
                "the quick button changes to the next quality and the tile shows it");
            SaveGraphics(quickGraphics);
            await Tap(JoyButton.DpadLeft);
            Require(_menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalSettings", "the three tiles are one row");
            var quickMode = _database.GetWindowsPreferences().Mode;
            await Tap(quickButton);
            Require(_database.GetWindowsPreferences().Mode != quickMode && _windowLayer.Count > 0, "the quick button changes the Windows mode and the menu stays open");
            await Tap(quickButton);
            Require(_database.GetWindowsPreferences().Mode == quickMode, "and changes it back");
            await Tap(JoyButton.DpadUp);
            await Tap(JoyButton.DpadUp);
            Require(_menu.Dialog.GuiGetFocusOwner()?.Name.ToString() is "UniversalUser" or "UniversalSwitchUser", "up goes from the volume to the profile");
            // Switch user: the profiles with the active one marked; Back returns to the root on Switch user.
            await PressMenuRow("UniversalSwitchUser");
            await Until(() => _menu is { Closing: false } menu && menu.Path[^1].Key == "profiles", "Switch user opens the profiles in the panel");
            Require(MenuRows().Single(row => row.Name == $"UniversalProfile{profile.Id}").Trail == RowTrail.Current && MenuRows().Any(row => row.Name == "UniversalProfileNew"),
                "the profiles show the active one marked and a new profile");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false } menu && menu.Path.Count == 1 && menu.Dialog.GuiGetFocusOwner()?.Name == "UniversalSwitchUser",
                "Back returns to the root with Switch user selected");
            await PressMenuRow("UniversalSwitchUser");
            await PressKey(Key.Escape);
            await Until(() => _menu is { } menu && menu.Path.Count == 1, "Esc goes back one level too");
            Require(!new[] { "root", "library", "quick" }.SelectMany(page => MenuPageFor(page, profile)!.Entries.Select(entry => entry.Title))
                .Any(title => title.Contains(T("comunitario", "Community"), StringComparison.Ordinal) || title == T("Rendimiento", "Performance")),
                "no page of the menu offers the suspended community content or performance monitor");
            await PressMenuRow("UniversalSwitchUser");
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is null && _windowLayer.Count == 0, "Menu closes the whole menu from a submenu");
            Require(GetViewport().GuiGetFocusOwner() == focus && _hintBar.Visible, "closing the menu returns the focus and the hints to the interface");
            // Fast presses do not stack menus, and a press while it slides out reopens it cleanly.
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Tap(LauncherInput.Button(ShortcutAction.Universal));
            await Until(() => _menu is not { Closing: true }, "the menu settles");
            Require(AllPopups().Count(panel => panel.Name == "UniversalMenu" && panel.Visible) <= 1, "fast presses never open two menus");
            if (_menu is { } open)
                FinishMenuClose(open);
            await Frame();
            Require(_windowLayer.Count == 0, "no invisible layer is left blocking the interface");
            // A new profile from the menu asks only for its own data, not for the general setup.
            await MenuTo("UniversalUser", "SettingsUsers");
            await Until(() => _settingsView!.Rows.Any(row => row.Name == $"UsersProfile{profile.Id}" && row.Value == T("Activo", "Active"))
                && SettingsRows("options").Any(row => row.Name == "UsersNew"), "Users and profiles marks the active profile and offers a new one");
            await Tap((JoyButton)_controls.Back);
            await Until(() => GetViewport().GuiGetFocusOwner()?.Name == "SettingsUsers", "Back returns from the profiles to their category");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _menu is { Closing: false }, "Back leaves Settings for the menu");
            await CheckSettingsR12(profile);
            // F1 opens Settings directly; Back returns to the interface without the menu.
            FinishMenuClose(_menu!);
            await Frame();
            string interfaceName = _interfaceBrowser!.Name;
            await PressKey(Key.F1);
            await Until(() => SettingsShown && GetViewport().GuiGetFocusOwner()?.Name == "SettingsUsers", "F1 opens the Settings screen");
            await Tap((JoyButton)_controls.Back);
            await Until(() => !SettingsShown && _interfaceBrowser?.Name == interfaceName && _menu is null, "Back from Settings opened with F1 returns to the interface");
            await Frame();
        }

        // Rows of a list: each one tall enough for its text and below the previous one, never on top of it.
        bool Stacked(IReadOnlyList<Control> rows) => rows.Count > 0 && rows.All(row => row.Size.Y >= row.GetThemeDefaultFontSize())
            && rows.Zip(rows.Skip(1)).All(pair => pair.Second.GetGlobalRect().Position.Y >= pair.First.GetGlobalRect().End.Y - 1);

        // R2: the game options window (Y / O): a header with the game, its own actions only, and a safe removal.
        async Task CheckGameOptionsR2(LauncherProfile profile)
        {
            _library.Import(new GameImport(GameSource.Cloud, "https://example.test/options", "Cloud", Title: "Options fixture"));
            var game = _library.ListAll(profile.Id).Single(entry => entry.Title == "Options fixture");
            bool Present() => _library.ListAll(profile.Id).Any(entry => entry.Id == game.Id);
            ShowGrid(profile, -1, game.Id);
            await Frame();
            await Frame();
            var focus = GetViewport().GuiGetFocusOwner();
            await PressKey(Key.O);
            var window = Dialog("GameOptions");
            string[] rows = [.. FindChildrenIn<Button>(window).Where(button => button.Visible && button.Name.ToString().StartsWith("GameOptions", StringComparison.Ordinal))
                .Select(button => button.Name.ToString())];
            // Organise is there for every game, even in a Grid without folders: adding to a collection works everywhere.
            // 2026-12-20: over the Grid, a balloon: Jugar, three shortcuts, then the list (high contrast keeps the universal list);
            // «Organizar» lives in Ajustes in both.
            bool balloon = window.FindChild("GameOptionsHeader", true, false) is not null;
            Require(rows.SequenceEqual(balloon
                    ? new[] { "GameOptionsPlay", "GameOptionsInspect", "GameOptionsDetails", "GameOptionsVideos", "GameOptionsResources",
                        "GameOptionsSoundtracks", "GameOptionsFavorite", "GameOptionsSettings", "GameOptionsHide", "GameOptionsRemove" }
                    : new[] { "GameOptionsPlay", "GameOptionsInspect", "GameOptionsDetails", "GameOptionsResources", "GameOptionsVideos",
                        "GameOptionsSoundtracks", "GameOptionsFavorite", "GameOptionsSettings", "GameOptionsHide", "GameOptionsRemove" }),
                $"the game options offer the approved actions in order ({string.Join(", ", rows)})");
            Require(FindChildrenIn<Label>(window).Any(label => label.Text == "Options fixture")
                && !FindChildrenIn<Button>(window).Any(button => button.Text.Contains(T("Buscar", "Search"), StringComparison.Ordinal)
                    || button.Text.Contains(T("Cambiar de interfaz", "Switch interface"), StringComparison.Ordinal)),
                "the header names the game and no general option is offered");
            Require(_windowLayer.Active == window && _backdropShown, "the game options open over a dimmed, blurred interface");
            await Frame();
            string[] listNames = balloon ? ["GameOptionsResources", "GameOptionsSoundtracks", "GameOptionsFavorite", "GameOptionsSettings", "GameOptionsHide", "GameOptionsRemove"]
                : [.. rows];
            var optionRows = listNames.Select(name => (Control)InWindow<Button>(window, name)).ToArray();
            Require(Stacked(optionRows), $"the game options rows are laid out one below the other ({string.Join(", ", optionRows.Select(row => row.GetGlobalRect()))})");
            if (balloon)
            {
                var surfaceRect = GridTiles().SelectedScreenRect();
                Require(surfaceRect is { } selectedRect && (window.Position.X >= selectedRect.End.X || window.Position.X + window.Size.X <= selectedRect.Position.X),
                    $"the balloon opens beside the selected game ({window.Position}, {window.Size}, {surfaceRect})");
                Require(InWindow<Button>(window, "GameOptionsPlay").HasFocus(), "Jugar is selected when the balloon opens");
            }
            // Ajustes del videojuego holds what «Organizar videojuego» offered: adding the game to a collection.
            InWindow<Button>(window, "GameOptionsSettings").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Frame();
            Require(!FindChildrenIn<Button>(window).Any(button => button.Name == "GameOptionsOrganize" && button.IsVisibleInTree())
                && SettingsAction(T("Añadir a una colección…", "Add to a collection…")) is not null,
                "the game settings offer adding the game to a collection, and «Organizar videojuego» is gone");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Active == window && InWindow<Button>(window, "GameOptionsSettings").HasFocus(),
                "Back returns from the settings to the options with Ajustes selected");
            InWindow<Button>(window, "GameOptionsRemove").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            var confirm = Dialog("GameRemoveConfirm");
            Require(InWindow<Button>(confirm, "Cancel").HasFocus()
                && InWindow<Label>(confirm, "ConfirmMessage").Text.Contains(T("no se desinstala", "not uninstalled"), StringComparison.OrdinalIgnoreCase),
                "removing asks with Cancel selected and says the game is not uninstalled");
            var optionsContent = window.GetChildren().OfType<Control>().First();
            Require(optionsContent.Modulate.R < 0.8f && window.GuiGetFocusOwner() is null && _backdropShown && AllPopups().Count(panel => panel.Name == "UniversalBackdrop") == 0
                && GetTree().Root.FindChildren("UniversalBackdrop", "", true, false).Count == 1,
                "under the confirmation the game options are dimmed and show no selection, with a single blur");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Active == window, "cancelling returns to the game options");
            Require(optionsContent.Modulate.R > 0.99f && InWindow<Button>(window, "GameOptionsRemove").HasFocus(),
                "the game options come back at full brightness with Remove selected");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes the game options");
            Require(GetViewport().GuiGetFocusOwner() == focus && Present(), "the selection is restored and nothing was removed");
            await PressKey(Key.O);
            InWindow<Button>(Dialog("GameOptions"), "GameOptionsHide").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            Require(!Present(), "hiding omits the game from the current profile");
            await MenuTo("UniversalLibrary", "LibraryShowHidden");
            await Until(() => Present(), "the library menu switch shows hidden games again");
            ShowGrid(profile, selected: game.Id);
            await Frame();
            await PressKey(Key.O);
            InWindow<Button>(Dialog("GameOptions"), "GameOptionsRemove").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            confirm = Dialog("GameRemoveConfirm");
            InWindow<PrismToggle>(confirm, "GameRemoveExclude").ButtonPressed = true;
            InWindow<Button>(confirm, "Apply").GrabFocus();
            await Tap((JoyButton)_controls.Confirm);
            await Until(() => _windowLayer.Count == 0, "the removal closes its windows");
            Require(!Present(), "confirming removes the game from the library");
            Require(_library.Exclusions().Any(entry => entry.Title == game.Title), "the selected exclusion is saved with the removal");
            _library.RemoveExclusion(_library.Exclusions().Single(entry => entry.Title == game.Title));
            _library.SetShowHidden(profile.Id, false);
            // A notice: title, brief message, details on request.
            ShowNotice("SmokeNotice", NoticeKind.Error, "Smoke", "Brief", "Technical details", null);
            var notice = Dialog("SmokeNotice");
            Require(!InWindow<Label>(notice, "NoticeDetails").Visible, "a notice hides its technical details at first");
            InWindow<Button>(notice, "NoticeShowDetails").EmitSignal(BaseButton.SignalName.Pressed);
            Require(InWindow<Label>(notice, "NoticeDetails").Visible, "the details show on request");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes the notice");
        }

        async Task CheckAbout()
        {
            await MenuTo("UniversalUser", "SettingsSystem", "SystemAbout");
            Require(FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "AboutVersion").Text.Contains(LauncherVersion.Current.ToString(), StringComparison.Ordinal), "About shows the version");
            await FocusAndConfirmNamed("AboutNoticesOpen");
            var notices = Dialog("AboutNotices");
            var vlc = FindChildrenIn<PrismLine>(notices).Single(row => row.Title.StartsWith("LibVLC (", StringComparison.Ordinal));
            Require(FindChildrenIn<PrismLine>(notices).Count() >= 10 && vlc.TooltipText.Contains("LGPL-2.1", StringComparison.Ordinal), "the third-party notices list each component with its license");
            vlc.EmitSignal(BaseButton.SignalName.Pressed);
            await Frame();
            Require(InWindow<TextEdit>(Dialog("AboutLicense"), "AboutText").Text.Contains("GNU LESSER GENERAL PUBLIC LICENSE", StringComparison.Ordinal), "a component opens the text of its license");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 1, "Back closes the license");
            InWindow<Button>(notices, "AboutOptional").EmitSignal(BaseButton.SignalName.Pressed);
            Require(FindChildrenIn<PrismLine>(notices).Any(row => row.Title == "yt-dlp"), "the optional downloads have their own list");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes the notices");
            await FocusAndConfirmNamed("AboutGodotOpen");
            string engine = InWindow<TextEdit>(Dialog("AboutLicense"), "AboutText").Text;
            Require(engine.StartsWith($"Godot Engine {Engine.GetVersionInfo()["major"]}.{Engine.GetVersionInfo()["minor"]}", StringComparison.Ordinal) && engine.Contains("FreeType", StringComparison.Ordinal)
                && engine.Contains("License texts", StringComparison.Ordinal), "About shows Godot's license and its components");
            await Tap((JoyButton)_controls.Back);
            await Until(() => _windowLayer.Count == 0, "Back closes the engine licenses");
            await FocusAndConfirm("Volver", "Back");
            // R2: leaving a screen of the menu restores the interface and reopens the menu where it was.
            // R12: a screen opened from Settings returns to Settings, on the option that opened it.
            await Until(() => SettingsShown && GetViewport().GuiGetFocusOwner()?.Name == "SystemAbout",
                "Back from About returns to Settings › System with About selected");
            Require(_settingsView!.Category == "SettingsSystem", "Settings shows System again");
        }

        // F12-01: the global shortcuts are reassigned by capturing a button and a key, conflicts block the save and
        // the reset brings the automatic assignment back.
        async Task CheckShortcutRemapping()
        {
            Require((long)Godot.Key.F1 == ControlShortcuts.KeyF1 && (long)Godot.Key.Escape == ControlShortcuts.KeyEscape
                && (long)Godot.Key.Down == ControlShortcuts.KeyDown && (long)Godot.Key.Shift == ControlShortcuts.KeyShift
                && (long)Godot.Key.Alt == ControlShortcuts.KeyAlt && (long)Godot.Key.KpAdd == ControlShortcuts.KeyPadAdd
                && (long)Godot.Key.KpSubtract == ControlShortcuts.KeyPadSubtract && (int)JoyButton.Touchpad == ControlShortcuts.Touchpad
                && (int)JoyButton.Misc1 == ControlShortcuts.Misc1 && (int)JoyButton.Paddle1 == ControlShortcuts.Paddle1
                && (int)JoyButton.Paddle2 == ControlShortcuts.Paddle2 && (long)Godot.Key.I == ControlShortcuts.KeyI && (long)Godot.Key.O == ControlShortcuts.KeyO
                && (long)Godot.Key.F == ControlShortcuts.KeyF && (long)Godot.Key.Tab == ControlShortcuts.KeyTab
                && (long)KeyModifierMask.CodeMask == ControlShortcuts.KeyCodeMask && (long)KeyModifierMask.MaskCtrl == ControlShortcuts.KeyMaskCtrl
                && (long)KeyModifierMask.MaskShift == ControlShortcuts.KeyMaskShift && (long)KeyModifierMask.MaskAlt == ControlShortcuts.KeyMaskAlt
                && (long)KeyModifierMask.MaskMeta == ControlShortcuts.KeyMaskMeta,
                "the core's key and button codes match the engine's");
            await MenuTo("UniversalUser", "SettingsControls");
            Button Shortcut(string name) => FindChildrenIn<Button>(SmokeScreen).Single(button => button.Name == name);
            string ShownKey(string name) => Shortcut(name) switch { PadLabel pad => pad.Shown, KeyRow key => key.Shown, _ => "" };
            Label Status() => FindChildrenIn<Label>(SmokeScreen).Single(label => label.Name == "ShortcutStatus");
            Require(ShownKey("ShortcutPadUniversal") == "+" && ShownKey("ShortcutKeyUniversal") == "Tab"
                && ShownKey("ShortcutKeySearch") == LauncherInput.KeyName((Godot.Key)(ControlShortcuts.KeyMaskCtrl | ControlShortcuts.KeyF))
                && ShownKey("ShortcutPadMenu") == "P1" && ShownKey("ShortcutKeyMenu") == "F1" && Status().Text == "",
                "the shortcuts show the automatic assignment in the chosen symbols");
            // Esc cancels a capture and leaves the shortcut as it was.
            Shortcut("ShortcutPadMenu").EmitSignal(BaseButton.SignalName.Pressed);
            await PressKey(Godot.Key.Escape);
            Require(ShownKey("ShortcutPadMenu") == "P1" && _back is not null, "Esc cancels the capture without leaving the screen");
            Shortcut("ShortcutPadMenu").EmitSignal(BaseButton.SignalName.Pressed);
            await Tap(JoyButton.Misc1);
            Shortcut("ShortcutKeyMenu").EmitSignal(BaseButton.SignalName.Pressed);
            await PressKey(Godot.Key.F9);
            Require(ShownKey("ShortcutPadMenu") == "Capture" && ShownKey("ShortcutKeyMenu") == "F9" && Status().Text == "",
                "a pressed button and key are captured for the menu");
            // A key with Ctrl is captured with it, and Ctrl alone waits for the key.
            Shortcut("ShortcutKeyMusic").EmitSignal(BaseButton.SignalName.Pressed);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Ctrl, Keycode = Godot.Key.Ctrl, CtrlPressed = true, Pressed = true });
            Input.FlushBufferedEvents();
            await Frame();
            await PressKey(Godot.Key.M, ctrl: true);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Godot.Key.Ctrl, Keycode = Godot.Key.Ctrl, Pressed = false });
            await Frame();
            Require(ShownKey("ShortcutKeyMusic") == LauncherInput.KeyName((Godot.Key)(ControlShortcuts.KeyMaskCtrl | (long)Godot.Key.M))
                && Status().Text == "", "Ctrl and a key are captured together");
            // The same button for two shortcuts, and a reserved key, are conflicts that block the save.
            Shortcut("ShortcutPadInspect").EmitSignal(BaseButton.SignalName.Pressed);
            await Tap(JoyButton.Misc1);
            Shortcut("ShortcutKeyMusic").EmitSignal(BaseButton.SignalName.Pressed);
            await PressKey(Godot.Key.Space);
            Require(Status().Text.Contains(T("el mismo botón", "the same button"), StringComparison.Ordinal)
                && Status().Text.Contains(T("tecla reservada", "reserved key"), StringComparison.Ordinal), "conflicts are listed while editing");
            await FocusAndConfirm("Guardar controles", "Save controls");
            Require(_back is not null && Shortcut("ShortcutPadMenu").IsInsideTree() && _database.Shortcuts.Get().Count == 0,
                "a conflicting assignment is not saved");
            Shortcut("ControlsKeyTab").EmitSignal(BaseButton.SignalName.Pressed);
            await FocusAndConfirm("Restablecer atajos", "Reset shortcuts");
            Require(ShownKey("ShortcutPadInspect") != "Capture" && Status().Text == "", "reset brings the automatic shortcuts back");
            Shortcut("ShortcutPadMenu").EmitSignal(BaseButton.SignalName.Pressed);
            await Tap(JoyButton.Misc1);
            Shortcut("ShortcutKeyMenu").EmitSignal(BaseButton.SignalName.Pressed);
            await PressKey(Godot.Key.F9);
            await FocusAndConfirm("Guardar controles", "Save controls");
            Require(_database.Shortcuts.Get()[ShortcutAction.Menu] == new ShortcutBinding(ControlShortcuts.Misc1, (long)Godot.Key.F9)
                && InputMap.EventIsAction(new InputEventJoypadButton { ButtonIndex = JoyButton.Misc1, Pressed = true }, "launcher_menu")
                && InputMap.EventIsAction(new InputEventKey { PhysicalKeycode = Godot.Key.F9, Pressed = true }, "launcher_menu")
                && !InputMap.EventIsAction(new InputEventJoypadButton { ButtonIndex = JoyButton.Start, Pressed = true }, "launcher_menu"),
                "the saved shortcut replaces the menu button and key");
            // Back to the automatic shortcuts for the rest of the regression.
            await MenuTo("UniversalUser", "SettingsControls");
            Shortcut("ControlsKeyTab").EmitSignal(BaseButton.SignalName.Pressed);
            await FocusAndConfirm("Restablecer atajos", "Reset shortcuts");
            await FocusAndConfirm("Guardar controles", "Save controls");
            Require(_database.Shortcuts.Get().Count == 0 && LauncherInput.Button(ShortcutAction.Menu) == JoyButton.Paddle1
                && LauncherInput.KeyOf(ShortcutAction.Menu) == Godot.Key.F1, "the reset is saved");
            // R1: the approved assignment: X/I inspect, Y/O game options, View/Ctrl+F search, Menu/Tab universal menu, and Guide too.
            Require(LauncherInput.Button(ShortcutAction.Inspect) == JoyButton.X && LauncherInput.KeyOf(ShortcutAction.Inspect) == Godot.Key.I
                && LauncherInput.Button(ShortcutAction.ViewOptions) == JoyButton.Y && LauncherInput.KeyOf(ShortcutAction.ViewOptions) == Godot.Key.O
                && LauncherInput.Button(ShortcutAction.Search) == JoyButton.Back && (long)LauncherInput.KeyOf(ShortcutAction.Search) == (ControlShortcuts.KeyMaskCtrl | (long)Godot.Key.F)
                && LauncherInput.Button(ShortcutAction.Universal) == JoyButton.Start && LauncherInput.KeyOf(ShortcutAction.Universal) == Godot.Key.Tab
                && InputMap.EventIsAction(new InputEventKey { PhysicalKeycode = Godot.Key.F, CtrlPressed = true, Pressed = true }, "launcher_search", true)
                && !InputMap.EventIsAction(new InputEventKey { PhysicalKeycode = Godot.Key.F, Pressed = true }, "launcher_search")
                && InputMap.EventIsAction(new InputEventJoypadButton { ButtonIndex = JoyButton.Guide, Pressed = true }, "launcher_universal"),
                "the automatic shortcuts are the approved ones");
        }

        async Task MoveMouse(Window dialog, Vector2 delta)
        {
            Vector2 position = (Vector2)dialog.Position + (Vector2)dialog.Size / 2;
            Input.ParseInputEvent(new InputEventMouseMotion
            {
                Position = position + delta,
                GlobalPosition = position + delta,
                Relative = delta,
                ScreenRelative = delta
            });
            Input.FlushBufferedEvents();
            await Frame();
        }

        static bool CursorIs(Input.MouseModeEnum mode) => DisplayServer.GetName() == "headless" || Input.MouseMode == mode;
    }

    /// <summary>Focusable, visible controls a screen reader could not name: no accessible name, and no readable text.</summary>
    private static List<string> Unnamed(Node root)
    {
        static bool Named(Control control) => !string.IsNullOrWhiteSpace(control.AccessibilityName) || control switch
        {
            Button button => button.Text.Count(char.IsLetterOrDigit) >= 2,
            LineEdit edit => !string.IsNullOrWhiteSpace(edit.PlaceholderText) || control.AccessibilityLabeledByNodes.Count > 0,
            _ => control.AccessibilityLabeledByNodes.Count > 0
        };
        return FindChildrenIn<Control>(root)
            .Where(control => control.IsVisibleInTree() && control.FocusMode != Control.FocusModeEnum.None && !Named(control))
            .Select(control => $"{control.GetType().Name}:{control.Name}").Distinct().ToList();
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Where the shelf camera is going: it glides there unless motion is reduced.</summary>
    private static Vector3 CameraGoal(Camera3D camera) => camera.GetMeta("goal", camera.Position).AsVector3();

    private static float CameraGoalSize(Camera3D camera) => camera.GetMeta("goal_size", camera.Size).AsSingle();

    private sealed class SmokeWindows : IWindowsSystem
    {
        public readonly List<PowerAction> Executed = [];
        public readonly PowerPlan[] Plans = [new(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e"), "Equilibrado", true), new(Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), "Alto rendimiento", false)];
        public Guid ActivePlan = Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e");
        private bool _starts;
        public IReadOnlySet<PowerAction> AvailablePowerActions() => new HashSet<PowerAction> { PowerAction.CloseLauncher, PowerAction.Sleep, PowerAction.Restart, PowerAction.ShutDown };
        public void Execute(PowerAction action) => Executed.Add(action);
        public IReadOnlyList<PowerPlan> PowerPlans() => [.. Plans.Select(plan => plan with { Active = plan.Id == ActivePlan })];
        public void ActivatePowerPlan(Guid plan) => ActivePlan = plan;
        public SystemSnapshot Snapshot() => new(37, 8L << 30, 16L << 30, 64, false, DateTimeOffset.Now);
        public void OpenSettings(string page) { }
        public bool StartsWithWindows() => _starts;
        public void SetStartWithWindows(bool enabled, string executable) => _starts = enabled;
    }

    private sealed class SmokeAudio : ISystemAudio
    {
        public float Master = 0.5f;
        private readonly List<AudioSession> _sessions = [new(4242, "Smoke Chat", 0.8f, false), new(4343, "Protected Player", null, null)];
        public float? MasterVolume { get => Master; set => Master = value ?? Master; }
        public bool MasterMuted { get; set; }
        public IReadOnlyList<AudioSession> Sessions() => _sessions;
        public void SetSessionVolume(int processId, float volume)
        {
            int index = _sessions.FindIndex(session => session.ProcessId == processId);
            _sessions[index] = _sessions[index] with { Volume = volume };
        }
        public void SetSessionMuted(int processId, bool muted) { }
    }

    private sealed class FixtureMetadataProvider : IMetadataProvider
    {
        public Task<IReadOnlyList<MetadataCandidate>> FindAsync(MetadataLookup lookup, CancellationToken cancellation)
        {
            if (lookup.Title is not ("ControllerFixture" or "Batch alpha" or "Batch beta" or "Batch gamma"))
                throw new InvalidOperationException("Unexpected synthetic lookup.");
            return Task.FromResult<IReadOnlyList<MetadataCandidate>>(
                [new MetadataCandidate("wikidata:Q12", lookup.Title, new GameDetails(ReleaseYear: "2007", ExternalRatings: "90/100"))]);
        }
    }

    /// <summary>The screen on show: a full screen (library, game details, R13) or the form of the other screens.</summary>
    private Control SmokeScreen => _windowLayer.Active is Popup page && page.HasMeta(PrismPageMeta) ? page.GetNode<Control>("Bounds") : !_form.Visible && _interfaceBrowser is { } browser && IsInstanceValid(browser) ? browser : _content;

    /// <summary>A control on a hidden tab of the game details: its tab is shown first.</summary>
    private T Reveal<T>(T control) where T : Control
    {
        if (control.IsVisibleInTree())
            return control;
        for (Node? node = control; node is not null; node = node.GetParent())
            if (node.Name.ToString().StartsWith("DetailsPage", StringComparison.Ordinal))
            {
                _detailsSelectTab?.Invoke(node.Name.ToString()["DetailsPage".Length..]);
                break;
            }
        return control;
    }

    /// <summary>The games shown on the library screen (R13), in order.</summary>
    private List<Button> LibraryRows() => _interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == "LibraryScreen"
        ? FindChildrenIn<Button>(browser).Where(button => button.Name.ToString().StartsWith("LibraryGame", StringComparison.Ordinal)).ToList() : [];

    private static IEnumerable<T> FindChildrenIn<T>(Node root) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is T match)
                yield return match;
            foreach (T descendant in FindChildrenIn<T>(child))
                yield return descendant;
        }
    }

    /// <summary>A file where every checkpoint is written as it is reached, to see where a run stops; off without it.</summary>
    /// <summary>PROJECT_LAUNCHER_SMOKE_PARTS=Videos,Music runs only those of the independent parts; empty runs them all.</summary>
    private static readonly string[] SmokeParts = (System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_SMOKE_PARTS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
    private static bool Part(string name) => SmokeParts.Length == 0 || SmokeParts.Contains(name, StringComparer.OrdinalIgnoreCase);
    private static readonly string? SmokeTrace = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_SMOKE_TRACE");

    private static void Require(bool passed, string checkpoint)
    {
        if (SmokeTrace is not null)
            File.AppendAllText(SmokeTrace, $"{DateTime.Now:HH:mm:ss.fff} {(passed ? "ok" : "FAILED")} {checkpoint}\n");
        if (!passed)
            throw new InvalidOperationException($"Controller smoke: {checkpoint}.");
    }

    /// <summary>Answers like yt-dlp for the controller regression, without the network.</summary>
    /// <summary>The game suggestions of the regression: one game on two consoles.</summary>
    private sealed class SmokeGameReleases : IGameReleaseFinder
    {
        public Task<IReadOnlyList<GameRelease>> SuggestAsync(string text, LauncherLanguage language, CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<GameRelease>>(text.Contains("smoke", StringComparison.OrdinalIgnoreCase)
                ? [new("Q1", "Smoke Quest", "PlayStation 2", "2004"), new("Q1", "Smoke Quest", "Game Boy", "2005")]
                : []);

        public Task<IReadOnlyList<GameRelease>> SuggestWorksAsync(string text, MusicKind kind, LauncherLanguage language, CancellationToken cancellation) =>
            kind == MusicKind.Game ? SuggestAsync(text, language, cancellation)
            : Task.FromResult<IReadOnlyList<GameRelease>>(kind == MusicKind.Movie && text.Contains("smoke", StringComparison.OrdinalIgnoreCase)
                ? [new("Q2", "Smoke Movie", "", "1999", "película de 1999")] : []);
    }

    private sealed class SmokeYouTube(string tone, byte[] cover) : IYouTubeBackend
    {
        public int Resolved, Downloads;
        public bool Available => true;

        public int Delay;
        public bool Offline;
        /// <summary>The local picture and sound a "YouTube" video streams and downloads in the regression.</summary>
        public string VideoFile = "", AudioFile = "";
        public int VideoResolved, VideoDownloads, LastHeight;

        private async Task Wait(CancellationToken cancellation)
        {
            if (Delay > 0)
                await Task.Delay(Delay, cancellation);
            if (Offline)
                throw new YouTubeException("ERROR: Unable to download API page: [Errno 11001] getaddrinfo failed");
        }

        public async Task<string> ReadAsync(string url, CancellationToken cancellation)
        {
            await Wait(cancellation);
            if (url.Contains("MPREb_", StringComparison.Ordinal))
                return """
                    {"_type": "playlist", "title": "Album - Smoke Quest Original Soundtrack", "webpage_url": "https://www.youtube.com/playlist?list=OLAK5uy_smokeofficial0001",
                     "entries": [{"id": "SmokeTrack3", "title": "Title Screen", "duration": 2, "channel": "Smoke Composer - Topic"},
                                 {"id": "SmokeTrack4", "title": "Overworld", "duration": 2, "channel": "Smoke Composer - Topic"}]}
                    """;
            if (url.Contains("SmokeGplay1", StringComparison.Ordinal))
                return """{"id": "SmokeGplay1", "title": "Smoke Quest 100% walkthrough part 1", "duration": 2400, "channel": "Smoke Player"}""";
            if (url.Contains("PLsmokefanlist", StringComparison.Ordinal))
                return """
                    {"_type": "playlist", "title": "Smoke Quest OST piano covers", "channel": "Fan Pianist",
                     "entries": [{"id": "SmokeTrack5", "title": "Title Screen (piano)", "duration": 2},
                                 {"id": "SmokeTrack6", "title": "Overworld (piano)", "duration": 2}]}
                    """;
            return Starfall;
        }

        public async Task<string> ListAsync(string url, int limit, CancellationToken cancellation)
        {
            await Wait(cancellation);
            if (url.StartsWith("ytsearch", StringComparison.Ordinal))
                return """
                    {"_type": "playlist", "entries": [
                     {"id": "SmokeVid001", "title": "Smoke Quest - Official Launch Trailer", "duration": 95, "channel": "Smoke Studio"},
                     {"id": "SmokeVid002", "title": "Smoke Quest Gameplay Walkthrough Part 1", "duration": 1800, "channel": "Player One"},
                     {"id": "SmokeVid003", "title": "Smoke Quest developer interview", "duration": 300, "channel": "Smoke Studio"},
                     {"id": "SmokeVid004", "title": "Smoke Quest tráiler oficial español", "duration": 90, "channel": "Smoke Studio ES"}]}
                    """;
            return url.StartsWith("https://music.youtube.com/search", StringComparison.Ordinal)
                ? """{"_type": "playlist", "entries": [{"_type": "url", "url": "https://music.youtube.com/browse/MPREb_SmokeOfficial1"}]}"""
                : """{"_type": "playlist", "entries": [{"_type": "url", "url": "https://www.youtube.com/playlist?list=PLsmokefanlist01", "title": "Smoke Quest OST piano covers", "channel": "Fan Pianist"}]}""";
        }

        private const string Starfall = """
            {"_type": "playlist", "title": "Album - Starfall Original Soundtrack", "channel": "Nova Composer - Topic",
             "thumbnails": [{"url": "https://i.ytimg.com/starfall.jpg", "width": 544}],
             "entries": [{"id": "SmokeTrack1", "title": "Starfall Overture", "duration": 2},
                         {"id": "SmokeTrack2", "title": "Comet Lullaby", "duration": 2}]}
            """;

        public Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation)
        {
            Resolved++;
            return Task.FromResult(tone);
        }

        public async Task<string> DownloadAsync(string videoId, string target, IProgress<double>? progress, CancellationToken cancellation)
        {
            Downloads++;
            progress?.Report(0.5);
            await Task.Delay(50, cancellation);
            File.Copy(tone, target + ".wav", overwrite: true);
            return target + ".wav";
        }

        public Task<byte[]?> ImageAsync(string url, CancellationToken cancellation) => Task.FromResult<byte[]?>(cover);

        public async Task<VideoStreams> ResolveVideoAsync(string videoId, int maxHeight, CancellationToken cancellation)
        {
            await Wait(cancellation);
            VideoResolved++;
            LastHeight = maxHeight;
            return new VideoStreams(VideoFile, AudioFile, Math.Min(maxHeight, 480));
        }

        public async Task<VideoStreams> DownloadVideoAsync(string videoId, string target, int maxHeight, IProgress<double>? progress, CancellationToken cancellation)
        {
            await Wait(cancellation);
            VideoDownloads++;
            progress?.Report(0.5);
            await Task.Delay(50, cancellation);
            File.Copy(VideoFile, target + ".video.avi", overwrite: true);
            File.Copy(AudioFile, target + ".audio.wav", overwrite: true);
            progress?.Report(1);
            return new VideoStreams(target + ".video.avi", target + ".audio.wav", Math.Min(maxHeight, 480));
        }
    }
    /// <summary>
    /// What the record search answers in the regression: a drawn photo of a black record on white (free of any rights),
    /// cut out by the real detection, and the same disc as a CD, which is never shown among the records.
    /// </summary>
    private static IReadOnlyList<VinylCandidate> SmokeRecordCandidates()
    {
        var photo = new RgbaImage(1000, 1000);
        for (int y = 0; y < 1000; y++)
            for (int x = 0; x < 1000; x++)
            {
                float radius = MathF.Sqrt((x - 500) * (x - 500) + (y - 500) * (y - 500));
                if (radius > 470 || radius < 12)
                    photo.Set(x, y, 245, 245, 242);
                else if (radius < 155)
                    photo.Set(x, y, 235, 200, 64);
                else
                {
                    byte groove = (byte)(16 + 6 * MathF.Sin(radius * 2.8f));
                    photo.Set(x, y, groove, groove, (byte)(groove + 2));
                }
            }
        byte[] png = PngCodec.Encode(photo);
        var hints = new DiscHints(MusicFormat.Vinyl, "Vinyl, LP, Album", 100);
        var origin = new VinylImageRef("musicbrainz", "MusicBrainz · Cover Art Archive", new ArtworkCandidate("musicbrainz", "Smoke record",
            new Uri("https://coverartarchive.org/release/smoke/1-500.jpg"), new Uri("https://coverartarchive.org/release/smoke/1.jpg"), 1000, 1000,
            "Cover Art Archive", new Uri("https://musicbrainz.org/release/smoke")), hints, Web: false) { Edition = "1983 · GB", KeepOriginal = true };
        var analysis = DiscDetector.Analyse(photo, hints);
        var found = VinylArtworkSearch.CandidatesOf(origin, analysis, png, ".png", ImageFingerprint.Exact(png)).ToList();
        if (found.FirstOrDefault() is { } record)
        {
            var cd = record.Disc with { Kind = DiscKind.Cd };
            found.Add(record with { Key = record.Key + "-cd", Extracted = record.Extracted with { Disc = cd }, Evaluation = DiscEvaluator.Evaluate(cd, 100, true) });
        }
        return found;
    }
}
