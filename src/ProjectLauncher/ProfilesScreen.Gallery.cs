using System.Globalization;
using System.Text.Json;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R3: the screenshots of the Grid for visual review (scripts/GridGallery.ps1). Only in a throwaway data folder
/// (build/grid-gallery-*): it builds a test library out of public store artwork downloaded by the script, then shows each
/// state of the Grid at the window's size and saves what the viewport shows. Nothing of the user's library is read.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record GalleryGame(string Folder, string Title, string Platform, string Year, string Genre, bool Epic);

    private async Task RunGridGallery(string art, string output)
    {
        try
        {
            Directory.CreateDirectory(output);
            if (_store.GetActiveProfile() is null)
                _store.CreateAndActivate("Galería",
                    new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb, LauncherInterface.Grid));
            var profile = _store.GetActiveProfile()!;
            foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                _store.CompleteTutorial(profile.Id, type);
            profile = _store.GetActiveProfile()!;
            ApplyAppearance(profile.Settings.Display);

            var window = GetWindow();
            window.Mode = Window.ModeEnum.Windowed;
            window.Borderless = true;
            window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
            window.Size = new Vector2I(1920, 1080);

            var games = Seed(profile, art);
            GD.Print($"Gallery: {games.Count} games ready.");
            long Id(string title) => games[title];
            var layouts = _database.GridLayouts;

            async Task Settle(int frames = 50)
            {
                for (int frame = 0; frame < frames; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                // The artwork arrives from worker threads; give it time, then let the fades finish.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < 2.2)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            async Task Shot(string name, Action? validate = null)
            {
                await Settle();
                validate?.Invoke();
                using var image = GetViewport().GetTexture().GetImage();
                // JPEG at high quality: the captures are photographs of artwork, ten times smaller than PNG.
                image.SaveJpg(Path.Combine(output, name + ".jpg"), 0.9f);
                GD.Print($"Gallery: {name}.");
            }
            void Look(Func<GridAppearance, GridAppearance> change, GridTileSize? size = null, GridNavigation? navigation = null)
            {
                var preferences = _database.Collections.GetGridPreferences(profile.Id);
                _database.Collections.SaveGridPreferences(profile.Id, preferences with
                {
                    TileSize = size ?? preferences.TileSize,
                    Navigation = navigation ?? preferences.Navigation,
                    Appearance = change(preferences.Appearance)
                });
            }
            void Show(string title, int slot = -1)
            {
                CloseAllWindows();
                _gridEditing = false;
                ShowGrid(profile, -1, title.Length > 0 ? Id(title) : 0, slot: slot);
            }

            bool playTimeEditorOnly = OS.GetCmdlineUserArgs().Contains("--grid-play-time-editor-only");
            if (playTimeEditorOnly || OS.GetCmdlineUserArgs().Contains("--grid-play-time-only"))
            {
                await CapturePlayTime(profile, output, () => Settle(5), playTimeEditorOnly);
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-scroll-only"))
            {
                Show("");
                await Settle(5);
                ShowGridWidgetEditor(profile, null, _gridSurface, [], null, _ => { });
                var editor = _windowLayer.Active ?? throw new InvalidOperationException("The widget editor did not open.");
                var scroll = (ScrollContainer)editor.FindChild("GridWidgetSettingsScroll", true, false);
                Control Find(string name) => (Control)editor.FindChild(name, true, false);
                float Offset(Control control) => control.GetGlobalRect().Position.Y - scroll.GetGlobalRect().Position.Y;

                async Task<float> FocusRow(string name, int inset)
                {
                    await Settle(5);
                    var control = Find(name);
                    control.GrabFocus();
                    scroll.ScrollVertical += Mathf.RoundToInt(Offset(control)) - inset;
                    await Settle(5);
                    return Offset(control);
                }

                void CheckRow(string name, float previous)
                {
                    var control = Find(name);
                    float current = Offset(control);
                    if (!control.HasFocus() || Mathf.Abs(current - previous) > 1.5f)
                        throw new InvalidOperationException($"Widget editor selection moved: {name} at {previous:F1} px became {current:F1} px (scroll {scroll.ScrollVertical}).");
                }

                ((GridStepper)Find("GridClockStyle")).Choose((int)GridClockStyle.Minimal);
                const string analog = "GridWidgetKindAnalogClock";
                float firstOffset = await FocusRow(analog, 9);
                await Shot("antes-de-elegir-reloj-analogico");
                ((Button)Find(analog)).EmitSignal(BaseButton.SignalName.Pressed);
                await Shot("despues-de-elegir-reloj-analogico", () => CheckRow(analog, firstOffset));

                const string style = "GridAnalogStyle";
                float styleOffset = await FocusRow(style, 88);
                ((GridStepper)Find(style)).Choose((int)GridAnalogStyle.DarkHour);
                await Settle(5);
                CheckRow(style, styleOffset);

                const string variant = "GridTheme_variant";
                float variantOffset = await FocusRow(variant, 140);
                ((GridStepper)Find(variant)).Choose(1);
                await Settle(5);
                CheckRow(variant, variantOffset);
                if (editor.FindChild("GridTheme_moon", true, false) is null)
                    throw new InvalidOperationException("The selected clock variant did not expose its dependent option.");

                const string playTime = "GridWidgetKindPlayTime";
                var playTimeOffset = await FocusRow(playTime, 24);
                ((Button)Find(playTime)).EmitSignal(BaseButton.SignalName.Pressed);
                await Settle(5);
                CheckRow(playTime, playTimeOffset);
                const string scope = "GridPlayTimeScope";
                var scopeOffset = await FocusRow(scope, 120);
                ((GridStepper)Find(scope)).Choose(1);
                await Settle(5);
                CheckRow(scope, scopeOffset);
                if (editor.FindChild("GridPlayTimeChoose", true, false) is null)
                    throw new InvalidOperationException("The specific scope did not expose the game picker.");
                GD.Print("Gallery: widget cards, clock style, clock variant and play time scope kept their visible offsets.");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            async Task CaptureImageBackgrounds()
            {
                void CheckLayers(bool separatePresentation)
                {
                    if (_interfaceBrowser?.FindChild("GridBackdrop", true, false) is not GridBackdrop { Picture: not null }
                        || _interfaceBrowser.FindChild("GridPresentation", true, false) is not GridHero { Visible: true, BlendIntoImageBackground: true } presentation
                        || (presentation.Picture is not null) != separatePresentation)
                        throw new InvalidOperationException("The expected Grid background and presentation artwork did not load.");
                }

                string picture = _database.GridMedia.Import(Path.Combine(art, "753640", "hero.jpg"));
                Look(look => look with { Background = GridBackgroundKind.Gradient, Color = "9c586f", Color2 = "305c9e",
                    ImageMode = GridBackgroundImage.Custom, BackgroundImage = picture, Distribution = GridDistribution.Presentation, PresentationHeight = 44 },
                    GridTileSize.Medium, GridNavigation.Pages);
                Show("Hades");
                await Shot("r3-18-custom-background", () => CheckLayers(separatePresentation: true));
                Look(look => look with { ImageMode = GridBackgroundImage.Game, BackgroundImage = null });
                Show("Cyberpunk 2077");
                await Shot("r3-19-game-background", () => CheckLayers(separatePresentation: false));
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-background-blend-only"))
            {
                await CaptureImageBackgrounds();
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-case-option-only"))
            {
                Show("Hollow Knight");
                await Settle(8);
                if (_interfaceBrowser?.FindChild("GridCasePresentation", true, false) is not PresentationTurntable { Visible: true })
                    throw new InvalidOperationException("The Grid case must appear with the default settings.");
                FrontInterface()?.EditInterface?.Invoke(null);
                var panel = _windowLayer.Active ?? throw new InvalidOperationException("The Grid edit panel did not open.");
                var toggle = (CheckButton)panel.FindChild("GridEditShowCases", true, false);
                toggle.GrabFocus();
                toggle.ButtonPressed = false;
                await Shot("cajas-3d-desactivadas", () =>
                {
                    if (toggle.ButtonPressed || !_windowLayer.Active!.Visible
                        || _interfaceBrowser?.FindChild("GridCasePresentation", true, false) is not null)
                        throw new InvalidOperationException("Disabling 3D cases must remove the stage from the live preview.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-presentation-row-only"))
            {
                const string game = "Hogwarts Legacy";
                _database.PhysicalFormats.Choose(Id(game), "pc-bigbox");
                string trailer = Path.Combine(_dataDirectory, "trailer.avi");
                SyntheticVideo.WriteAvi(trailer, width: 64, height: 48, fps: 10, seconds: 1, audio: false);
                _database.Videos.AddLocal(Id(game), trailer);
                var start = DateTimeOffset.Now.AddHours(-3);
                long session = _database.Sessions.Begin(profile.Id, Id(game), start);
                _database.Sessions.Observe(session, new SessionObservation(start, start.AddMinutes(45)));
                _database.Sessions.Close(session);
                Look(look => look with { Distribution = GridDistribution.Presentation, ImageMode = GridBackgroundImage.Game });
                Show(game);
                await Settle(8);
                var stage = (PresentationTurntable)_interfaceBrowser!.FindChild("GridCasePresentation", true, false);
                float angle = stage.Pivot.Rotation.Y;
                await Shot("presentacion-caja-y-trailer", () =>
                {
                    var row = (Control)_interfaceBrowser.FindChild("GridPresentationRow", true, false);
                    var chips = (HBoxContainer)row.GetNode("GridPresentationChips");
                    var logo = (TextureRect)_interfaceBrowser.FindChild("GridPresentationLogo", true, false);
                    var clock = (Control)_interfaceBrowser.FindChild("GridClockPill", true, false);
                    var rowRect = row.GetGlobalRect();
                    if (chips.GetChildCount() < 5 || !logo.Visible || logo.GetGlobalRect().End.Y > rowRect.Position.Y
                        || rowRect.End.Y > _gridSurface!.GetGlobalRect().Position.Y || !stage.Visible || Mathf.IsEqualApprox(angle, stage.Pivot.Rotation.Y)
                        || stage.GetGlobalRect().Position.Y < clock.GetGlobalRect().End.Y || stage.GetGlobalRect().End.Y > rowRect.Position.Y)
                        throw new InvalidOperationException("The Grid presentation must show the logo and the metadata row below the turning case.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-title-and-selection-only"))
            {
                Look(look => look with { Distribution = GridDistribution.Presentation, ImageMode = GridBackgroundImage.Game });
                Show("Hollow Knight");
                await Shot("presentacion-con-logo", () =>
                {
                    if (_interfaceBrowser?.FindChild("GridPresentationLogo", true, false) is not TextureRect { Visible: true, Texture: not null }
                        || _interfaceBrowser.FindChild("GridSelectionTitle", true, false) is not Label { Visible: false })
                        throw new InvalidOperationException("The Grid presentation must show the logo in place of the title.");
                });

                ShowSettings(profile);
                var settings = _settingsView!;
                var categories = settings.Categories.GetChildren().OfType<UniversalRow>().ToArray();
                foreach (var row in categories)
                    row.GrabFocus();
                await Shot("ajustes-una-categoria", () =>
                {
                    if (settings.Category != "SettingsSystem" || categories.SingleOrDefault(row => row.ButtonPressed)?.Name != "SettingsSystem")
                        throw new InvalidOperationException("Only the last Settings category should remain highlighted.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-layouts-only"))
            {
                // The four layouts, the music panel and the cinema (2026-12-20).
                string[] names = ["a-escaparate", "b-barra", "c-panel", "d-portatil"];
                foreach (var distribution in new[] { GridDistribution.Presentation, GridDistribution.Full, GridDistribution.Panel, GridDistribution.Handheld })
                {
                    Look(look => look with { Distribution = distribution }, GridTileSize.Medium,
                        distribution == GridDistribution.Handheld ? GridNavigation.Horizontal : GridNavigation.Pages);
                    Show("Hollow Knight");
                    await Settle(30);
                    await Shot("distribucion-" + names[(int)distribution]);
                }
                ShowGridMusicPlayer(profile, _gridSurface!);
                await Settle(20);
                await Shot("reproductor-musica");
                _back?.Invoke();
                ShowGridCinema(profile, _database.Library.ListAll(profile.Id).First(game => game.Title == "Hollow Knight"), _gridSurface!, () => { }, _ => { });
                await Settle(20);
                await Shot("reproductor-video");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-bars-only"))
            {
                // The bars of the four layouts (canvas approved 2026-12-23): a button selected while a song plays, and A in the dark.
                string songs = Directory.CreateDirectory(Path.Combine(_dataDirectory, "bars-gallery")).FullName, song = Path.Combine(songs, "01 Out of Tartarus.wav");
                using (var writer = new BinaryWriter(File.Create(song)))
                {
                    const int rate = 22050, samples = rate * 120;
                    writer.Write("RIFF"u8);
                    writer.Write(36 + samples * 2);
                    writer.Write("WAVEfmt "u8);
                    writer.Write(16);
                    writer.Write((short)1);
                    writer.Write((short)1);
                    writer.Write(rate);
                    writer.Write(rate * 2);
                    writer.Write((short)2);
                    writer.Write((short)16);
                    writer.Write("data"u8);
                    writer.Write(samples * 2);
                    writer.Write(new byte[samples * 2]);
                }
                long album = _database.Music.Import(new MusicAlbumProposal(songs, "Hades", "Compositor de prueba", "2020", "", MusicKind.Game,
                    [new MusicTrackProposal(song, "Out of Tartarus", "Compositor de prueba", 1, 1, 120_000)], null, null, null, null), MusicKind.Game);
                _music.Play(_database.Music.Tracks(album).Select(track => track.Id).ToArray());
                foreach (var (distribution, night, button, name) in new[]
                {
                    (GridDistribution.Presentation, false, "GridSearchButton", "a-escaparate"), (GridDistribution.Full, false, "GridVideosButton", "b-barra"),
                    (GridDistribution.Panel, false, "GridSearchButton", "c-panel"), (GridDistribution.Handheld, false, "GridCollectionButton", "d-portatil"),
                    (GridDistribution.Full, true, "GridVideosButton", "b-barra-oscura")
                })
                {
                    Look(_ => (night ? GridLooks.Presets[1].Look : GridAppearance.Default) with { Distribution = distribution }, GridTileSize.Medium,
                        distribution == GridDistribution.Handheld ? GridNavigation.Horizontal : GridNavigation.Pages);
                    Show("Hollow Knight");
                    await Settle(10);
                    _interfaceBrowser!.FindChildren(button, "Button", true, false).OfType<Button>().First(item => item.IsVisibleInTree()).GrabFocus();
                    await Shot("botones-" + name);
                }
                _music.Stop();
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-music-only"))
            {
                // The music panel (canvas approved 2026-12-23): its three tabs in the usual theme, and two other themes.
                string songs = Directory.CreateDirectory(Path.Combine(_dataDirectory, "music-gallery")).FullName;
                MusicTrackProposal Song(string title, int number, int seconds)
                {
                    string path = Path.Combine(songs, $"{title}.wav");
                    const int rate = 8000;
                    int bytes = rate * seconds * 2;
                    using var writer = new BinaryWriter(File.Create(path));
                    writer.Write("RIFF"u8);
                    writer.Write(36 + bytes);
                    writer.Write("WAVEfmt "u8);
                    writer.Write(16);
                    writer.Write((short)1);
                    writer.Write((short)1);
                    writer.Write(rate);
                    writer.Write(rate * 2);
                    writer.Write((short)2);
                    writer.Write((short)16);
                    writer.Write("data"u8);
                    writer.Write(bytes);
                    writer.Write(new byte[bytes]);
                    return new(path, title, "Compositor de prueba", 1, number, seconds * 1000L);
                }
                var imported = new List<long>();
                foreach (var (gameArt, title, titles) in new[]
                {
                    ("620", "Portal 2", new[] { "Prueba uno" }), ("413150", "Stardew Valley", ["Prueba dos"]), ("504230", "Celeste", ["Prueba tres"]),
                    ("367520", "Hollow Knight", ["Greenpath", "City of Tears"]), ("1145360", "Hades", ["Out of Tartarus", "No Escape", "Good Riddance", "In the Blood"])
                })
                    imported.Add(_database.Music.Import(new MusicAlbumProposal(Path.Combine(songs, gameArt), title, "Compositor de prueba", "2020", "", MusicKind.Game,
                        titles.Select((name, index) => Song(name, index + 1, 150 + index * 17)).ToArray(), Path.Combine(art, gameArt, "capsule.jpg"), null, null, null), MusicKind.Game));
                long[] all = [.. imported.AsEnumerable().Reverse().SelectMany(id => _database.Music.Tracks(id)).Select(track => track.Id)];
                _database.Music.AddToPlaylist(_database.Music.CreatePlaylist(profile.Id, "Para jugar de noche"), all.Take(5));
                _database.Music.SetFavoriteTrack(profile.Id, all[0], true);
                _music.Play(all);
                SetInputKind(InputKind.Controller);
                foreach (var (preset, page, name) in new[] { ("Nube", 0, "sonando"), ("Nube", 2, "tu-musica"), ("Neón", 1, "cola-neon"), ("Papel", 0, "papel"), ("Noche", 0, "vacio-noche") })
                {
                    Look(_ => GridLooks.Presets.First(item => item.Spanish == preset).Look with { Distribution = GridDistribution.Presentation }, GridTileSize.Medium, GridNavigation.Pages);
                    Show("Hollow Knight");
                    await Settle(10);
                    if (name.StartsWith("vacio"))
                        _music.Stop();
                    else
                        _music.Seek(64_000);
                    ShowGridMusicPlayer(profile, _gridSurface!);
                    if (page > 0)
                        ((Button)FindChild($"GridMusicTab{page}", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
                    if (page == 1)
                        ((Control)FindChild("GridMusicLibrary", true, false)).GrabFocus();
                    if (page == 2)
                        ((Control)FindChild("GridMusicBody", true, false)).FindChildren("GridMusicAlbum*", "Button", true, false).OfType<Button>().First().GrabFocus();
                    await Shot("musica-" + name);
                    _gridMusicClose?.Invoke();
                }
                _music.Stop();
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-customize-only"))
            {
                // Personalizar Cuadrícula (2026-12-20): the band at the left with a few of its ten categories.
                Look(look => look with { Distribution = GridDistribution.Presentation }, GridTileSize.Medium, GridNavigation.Pages);
                Show("Hollow Knight");
                await Settle(20);
                _gridCustomize?.Invoke(_gridSurface);
                await Settle(20);
                var panel = AllPopups().Single(window => window.Name == "GridEditInterface" && window.Visible);
                string[] shots = ["Layout", "Background", "Icons", "Selection", "Themes"];
                foreach (string category in shots)
                {
                    FindChildrenIn<Button>(panel).Single(button => button.Name == $"GridEditTab{category}").EmitSignal(BaseButton.SignalName.Pressed);
                    await Settle(12);
                    await Shot("personalizar-" + category.ToLowerInvariant());
                }
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-colours-only"))
            {
                // The panels in the colours of the user's look (2026-12-23): Personalizar, the widget editor and the side menu.
                void Dress(string preset)
                {
                    Look(_ => GridLooks.Presets.First(item => item.Spanish == preset).Look with { Distribution = GridDistribution.Presentation }, GridTileSize.Medium, GridNavigation.Pages);
                    Show("Hollow Knight");
                }
                async Task Panel(string category, string name)
                {
                    await Settle(10);
                    _gridCustomize?.Invoke(_gridSurface);
                    await Settle(10);
                    var panel = AllPopups().Single(window => window.Name == "GridEditInterface" && window.Visible);
                    FindChildrenIn<Button>(panel).Single(button => button.Name == $"GridEditTab{category}").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot(name);
                }
                Dress("Neón");
                await Panel("Themes", "colores-estilos-neon");
                Dress("Papel");
                await Panel("Selection", "colores-seleccion-papel");
                Dress("Noche");
                await Settle(10);
                ShowGridWidgetEditor(profile, null, _gridSurface!, [], null, _ => { });
                await Shot("colores-widgets-noche");
                foreach (string preset in new[] { "Neón", "Papel" })
                {
                    Dress(preset);
                    await Settle(10);
                    ShowUniversalMenu(profile, _gridSurface);
                    await Shot(preset == "Neón" ? "colores-menu-neon" : "colores-menu-papel");
                    CloseUniversalMenu(instant: true);
                }
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-windows-only"))
            {
                // The Grid's own windows (2026-12-20): search, game options and settings, side menu and edit mode.
                Look(look => look with { Distribution = GridDistribution.Presentation, RecentSearches = ["bosque", "rally", "luz de ondas"] },
                    GridTileSize.Medium, GridNavigation.Pages);
                var hollow = _database.Library.ListAll(profile.Id).First(game => game.Title == "Hollow Knight");
                long lately = _database.Sessions.Begin(profile.Id, hollow.Id, DateTimeOffset.Now.AddHours(-3));
                _database.Sessions.Close(lately);
                Show("Hollow Knight");
                await Settle(20);
                if (OS.GetCmdlineUserArgs().Contains("--grid-windows-edit"))
                {
                    // The edit mode's menus (at most five per set): an empty cell, a game, the Grid menu outside edit mode.
                    _interfaceOptions?.Invoke(_gridSurface!);
                    await Settle(15);
                    await Shot("menu-cuadricula");
                    CloseAllWindows();
                    _gridEditing = true;
                    ShowGrid(profile, -1, hollow.Id);
                    await Settle(15);
                    _gridSurface!.GrabFocus();
                    await Settle(3);
                    _interfaceOptions?.Invoke(_gridSurface!);
                    await Settle(15);
                    await Shot("modo-edicion-juego");
                    var editMenu = AllPopups().Single(popup => popup.Name == "GridContextMenu" && popup.Visible);
                    FindChildrenIn<Button>(editMenu).Single(button => button.AccessibilityName == T("Restablecer diseño", "Reset layout")).EmitSignal(BaseButton.SignalName.Pressed);
                    await Settle(15);
                    await Shot("confirmar-restablecer");
                    CloseAllWindows();
                    await Settle(5);
                    ShowGridWidgetEditor(profile, null, _gridSurface!, [], null, _ => { });
                    await Settle(20);
                    await Shot("anadir-widget");
                    CloseAllWindows();
                    await Settle(5);
                    ShowGridFolderEditor(profile, null, _gridSurface!, [], null, _ => { });
                    await Settle(20);
                    await Shot("nueva-carpeta");
                    CloseAllWindows();
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("--grid-windows-menu"))
                {
                    // The quick settings of the side menu (2026-12-23), over the Grid and with the universal look.
                    var menuAudio = new SmokeAudio { Master = 0.32f };
                    _systemAudio = menuAudio;
                    void Select(string tile) => FindChildrenIn<Button>(_menu!.Side).Single(button => button.Name == tile).GrabFocus();
                    ShowUniversalMenu(profile, _gridSurface);
                    await Settle(15);
                    Select("UniversalAudio");
                    await Settle(15);
                    await Shot("menu-accesos-cuadricula");
                    menuAudio.MasterMuted = true;
                    Select("UniversalSettings");
                    Select("UniversalAudio");
                    await Settle(15);
                    await Shot("menu-accesos-silencio");
                    CloseUniversalMenu(instant: true);
                    menuAudio.MasterMuted = false;
                    ShowXmb(profile);
                    await Settle(20);
                    ShowUniversalMenu(profile, null);
                    await Settle(15);
                    Select("UniversalGraphics");
                    await Settle(15);
                    await Shot("menu-accesos-xmb");
                    CloseUniversalMenu(instant: true);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                ShowGlobalSearch(profile, _gridSurface, LauncherInterface.Grid);
                await Settle(15);
                await Shot("buscar-vacio");
                var field = FindChildrenIn<LineEdit>(AllPopups().Single(window => window.Name == "GlobalSearch" && window.Visible)).Single(item => item.Name == "GlobalSearchField");
                field.Text = "ho";
                field.EmitSignal(LineEdit.SignalName.TextSubmitted, field.Text);
                await Settle(15);
                await Shot("buscar-resultados");
                foreach (var open in AllPopups().Where(popup => popup.Visible).ToList())
                    open.Hide();
                await Settle(5);
                _gridSurface?.GrabFocus();
                await Settle(5);
                ShowGameOptions(_interface!, _interface!.SelectedGame()!, _gridSurface);
                await Settle(15);
                await Shot("opciones-juego");
                var options = AllPopups().Single(popup => popup.Name == "GameOptions" && popup.Visible);
                FindChildrenIn<Button>(options).Single(button => button.Name == "GameOptionsSettings").EmitSignal(BaseButton.SignalName.Pressed);
                await Settle(15);
                await Shot("ajustes-juego");
                foreach (var open in AllPopups().Where(popup => popup.Visible).ToList())
                    open.Hide();
                await Settle(5);
                if (_store.GetActiveProfile() is { } menuProfile)
                {
                    ShowUniversalMenu(menuProfile, _gridSurface);
                    await Settle(20);
                    await Shot("menu-lateral");
                    CloseUniversalMenu(instant: true);
                    await Settle(5);
                }
                // MORE-WINDOW-SHOTS
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-designs-only"))
            {
                // Every design of the last game, random game, image, application and music widgets in 1 × 1 and 2 × 1 (2026-12-20).
                foreach (var (game, hours) in new[] { ("Hollow Knight", 26.0), ("Celeste", 2.0), ("Hades", 5.0), ("Hollow Knight", 2.5) })
                {
                    var start = DateTimeOffset.Now.AddHours(-hours);
                    long session = _database.Sessions.Begin(profile.Id, Id(game), start);
                    _database.Sessions.Observe(session, new SessionObservation(start, start.AddMinutes(50)));
                    _database.Sessions.Close(session);
                }
                _database.Library.SavePersonalDetails(profile.Id, Id("Hollow Knight"), new PersonalGameDetails(true, 5, GameStatus.Playing));
                long appId = _database.Apps.Add("Bloc de notas", Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.System), "notepad.exe"));
                long paintId = _database.Apps.Add("Paint", Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.System), "mspaint.exe"));
                string picture = Path.Combine(art, "753640", "hero.jpg");
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var designs = new List<(GridWidgetKind Kind, GridWidgetLook Look)>();
                foreach (var kind in new[] { GridWidgetKind.LastGame, GridWidgetKind.RandomGame, GridWidgetKind.Image, GridWidgetKind.App, GridWidgetKind.Music })
                    for (int style = 0; style < GridWidgetLook.Count(kind); style++)
                    {
                        var design = new GridWidgetLook { Style = style };
                        if (kind == GridWidgetKind.App && style == 2)
                            design = design.With("app2", paintId.ToString(CultureInfo.InvariantCulture));
                        if (kind == GridWidgetKind.Image && style is 1 or 2)
                            design = design.With("caption", "Mi colección");
                        designs.Add((kind, design));
                    }
                int page = 0;
                for (int start = 0; start < designs.Count; start += 7)
                {
                    foreach (var widget in layouts.Widgets(profile.Id))
                        layouts.DeleteWidget(profile.Id, widget.Id);
                    var ids = new List<long>();
                    int slot = 0;
                    foreach (var (kind, design) in designs.Skip(start).Take(7))
                    {
                        string? image = kind == GridWidgetKind.Image ? picture : null;
                        string? target = kind switch { GridWidgetKind.App => $"app:{appId}", GridWidgetKind.Music => "music:favorites", _ => null };
                        ids.Add(layouts.CreateWidget(profile.Id, kind, image, layouts.Arrange(profile.Id, []), slot++, target, look: design));
                        long wide = layouts.CreateWidget(profile.Id, kind, image, layouts.Arrange(profile.Id, []), slot, target, look: design);
                        layouts.ResizeWidget(profile.Id, wide, 2, 1);
                        ids.Add(wide);
                        slot += 2;
                    }
                    Show("", slot: 0);
                    await Settle(20);
                    await Shot($"widgets-{++page}", () =>
                    {
                        if (_gridSurface is not { } surface ||
                            ids.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                            throw new InvalidOperationException("The widget designs did not all appear on the first page.");
                    });
                }
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-images-only"))
            {
                string data = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
                string svg = Path.Combine(data, "Órbitas.svg");
                string jpeg = Path.Combine(data, "Órbitas.jpeg");
                File.WriteAllText(svg, """
                    <svg xmlns="http://www.w3.org/2000/svg" width="960" height="540" viewBox="0 0 960 540">
                      <ellipse cx="480" cy="270" rx="410" ry="128" fill="none" stroke="#42bddb" stroke-width="9" transform="rotate(-21 480 270)"/>
                      <ellipse cx="480" cy="270" rx="350" ry="112" fill="none" stroke="#8065d3" stroke-width="6" transform="rotate(26 480 270)"/>
                      <circle cx="480" cy="270" r="140" fill="#1c3462"/>
                      <path d="M349 225 Q480 329 611 225 M349 315 Q480 414 610 315" fill="none" stroke="#41d7e8" stroke-width="14"/>
                      <circle cx="750" cy="121" r="28" fill="#ffad74"/>
                      <circle cx="200" cy="162" r="14" fill="#f6bc61"/>
                    </svg>
                    """);
                using var transparent = new Image();
                using var opaque = Image.CreateEmpty(1920, 1080, false, Image.Format.Rgba8);
                if (transparent.LoadSvgFromString(File.ReadAllText(svg), 2f) != Error.Ok)
                    throw new InvalidOperationException("The widget image fixture could not be rasterized.");
                opaque.Fill(new Color("151e38"));
                opaque.BlendRect(transparent, new Rect2I(Vector2I.Zero, opaque.GetSize()), Vector2I.Zero);
                if (opaque.SaveJpg(jpeg, 0.95f) != Error.Ok)
                    throw new InvalidOperationException("The JPEG widget fixture could not be saved.");

                Look(_ => GridAppearance.Default with { Background = GridBackgroundKind.Gradient, Color = "e0efff", Color2 = "e9d8ff" });
                Show("");
                await Settle(8);
                ShowGridWidgetEditor(profile, null, _gridSurface, [], null, _ => { });
                var editor = _windowLayer.Active ?? throw new InvalidOperationException("The Grid widget editor did not open.");
                ((Button)editor.FindChild("GridWidgetKindImage", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
                ((GridStepper)editor.FindChild("GridWidgetSize", true, false)).Choose(GridWidget.Sizes(GridWidgetKind.Image).Count - 1);
                var tile = FindChildrenIn<GridTile>(editor).Single();
                _gridWidgetEditorFile?.Invoke(jpeg);
                await Shot("widget-jpeg", () =>
                {
                    if (tile.Picture?.GetWidth() != 1920 || tile.PictureOverFill)
                        throw new InvalidOperationException("The editor did not show the full-resolution JPEG preview.");
                });
                _gridWidgetEditorFile?.Invoke(svg);
                await Shot("widget-transparente", () =>
                {
                    if (tile.Picture?.GetWidth() != 2048 || !tile.PictureOverFill)
                        throw new InvalidOperationException("The editor did not show the transparent SVG over the Grid fill.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-clock-characters-only"))
            {
                if (!GridClockCharacterArt.HasCompleteTransparentSet())
                    throw new InvalidOperationException("The local clock cutouts need an alpha channel and the GIF must have frames.");
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var widgets = new List<long>();
                for (int index = 0; index < 4; index++)
                {
                    bool analog = index >= 2;
                    var options = new GridClockThemes().For(GridClockTheme.Jewel).Set("variant", index % 2 == 0 ? "1" : "2");
                    var slots = layouts.Arrange(profile.Id, []);
                    long id = analog
                        ? layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, arrangement: slots, slot: index,
                            analog: new GridAnalogClock { Style = GridAnalogStyle.Jewel, Themes = options })
                        : layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, arrangement: slots, slot: index,
                            clock: new GridClock { Style = GridClockStyle.Jewel, Themes = options });
                    widgets.Add(id);
                }
                Show("", slot: 0);
                await Shot("biboo-y-pebbles", () =>
                {
                    if (_gridSurface is not { } surface ||
                        widgets.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                        throw new InvalidOperationException("The illustrated digital and analog widgets are missing from the Grid.");
                });
                foreach (long id in new[] { widgets[0], widgets[2] })
                {
                    CloseAllWindows();
                    var illustrated = layouts.Widgets(profile.Id).Single(widget => widget.Id == id);
                    ShowGridWidgetEditor(profile, illustrated, _gridSurface, layouts.Arrange(profile.Id, []), null, _ => { });
                    var editor = _windowLayer.Active ?? throw new InvalidOperationException("The clock editor did not open.");
                    if (new[] { "GridTheme_dayCharacters", "GridTheme_outfit", "GridTheme_expression" }
                        .Any(name => editor.FindChild(name, true, false) is not null))
                        throw new InvalidOperationException("The editor still shows retired Biboo controls.");
                    var sizes = (GridStepper)editor.FindChild("GridWidgetSize", true, false);
                    for (int index = 0; index < GridWidget.Sizes(illustrated.Kind).Count; index++)
                    {
                        sizes.Choose(index);
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        var holder = (Control)editor.FindChild("GridWidgetPreview", true, false);
                        var tile = FindChildrenIn<GridTile>(holder).Single();
                        if (!holder.GetGlobalRect().Encloses(tile.GetGlobalRect()) || tile.Size.X <= 0 || tile.Size.Y <= 0)
                            throw new InvalidOperationException("The illustrated clock preview exceeds the panel.");
                    }
                    if (illustrated.Kind == GridWidgetKind.AnalogClock)
                        await Shot("biboo-analogico-editor");
                }
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-clock-themes-only"))
            {
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var ids = new List<long>();
                foreach (bool analog in new[] { false, true })
                {
                    foreach (long id in ids)
                        layouts.DeleteWidget(profile.Id, id);
                    ids.Clear();
                    int slot = 0;
                    foreach (var theme in Enum.GetValues<GridClockTheme>())
                    {
                        for (int variant = 0; variant < 4; variant++)
                        {
                            var look = new GridClockThemes().For(theme).Set("variant", variant.ToString(CultureInfo.InvariantCulture));
                            var grid = layouts.Arrange(profile.Id, []);
                            long id = analog
                                ? layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, arrangement: grid, slot: slot,
                                    analog: new GridAnalogClock { Style = (GridAnalogStyle)((int)GridAnalogStyle.DarkHour + (int)theme), Themes = look, Sweep = true })
                                : layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, arrangement: grid, slot: slot,
                                    clock: new GridClock { Style = (GridClockStyle)((int)GridClockStyle.DarkHour + (int)theme),
                                        Themes = look, ShowSeconds = true, Use24Hour = false });
                            int width = !analog && theme == GridClockTheme.DarkHour && variant == 2 ? 2 : 1;
                            if (width == 2)
                                layouts.ResizeWidget(profile.Id, id, width, 1);
                            slot += width;
                            ids.Add(id);
                        }
                    }
                    Show("", slot: 0);
                    await Shot(analog ? "temas-analogicos" : "temas-digitales", () =>
                    {
                        if (_gridSurface is not { } surface ||
                            ids.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                            throw new InvalidOperationException("The clock designs are not all visible.");
                    });
                }
                var flashlight = layouts.Widgets(profile.Id).Single(widget => widget.AnalogClock is { Style: GridAnalogStyle.Fog } analog
                    && analog.Themes.For(GridClockTheme.Fog).Selected == 2);
                ShowGridWidgetEditor(profile, flashlight, _gridSurface, layouts.Arrange(profile.Id, []), null, _ => { });
                await Shot("editor-niebla-linterna", () =>
                {
                    if (_windowLayer.Active?.FindChild("GridTheme_beamSize", true, false) is not GridStepper ||
                        _windowLayer.Active.FindChild("GridTheme_glow", true, false) is not null)
                        throw new InvalidOperationException("The editor did not restrict the controls to the flashlight design.");
                });
                if (_gridSounds?.FindChild("GridClockRadio", false, false) is not null ||
                    _windowLayer.Active?.FindChild("GridTheme_radio", true, false) is not null)
                    throw new InvalidOperationException("Fog clocks still expose radio static.");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-analog-clocks-only"))
            {
                // Every analog design in 1 × 1 and 2 × 1, seven designs a page (2026-12-20).
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var designs = new List<GridAnalogClock>();
                foreach (var style in Enum.GetValues<GridAnalogStyle>())
                {
                    var look = new GridAnalogClock { Style = style, Sweep = true, ShowSecondHand = designs.Count % 3 != 2 };
                    if (look.Theme is { } theme)
                    {
                        for (int variant = 0; variant < (theme == GridClockTheme.Jewel ? 8 : 4); variant++)
                            designs.Add(look with { Themes = new GridClockThemes().For(theme).Set("variant", variant.ToString(CultureInfo.InvariantCulture)) });
                        continue;
                    }
                    designs.Add(style == GridAnalogStyle.Glass ? look.With("opacity", "4").With("blur", "3") : look);
                }
                int page = 0;
                for (int start = 0; start < designs.Count; start += 7)
                {
                    foreach (var widget in layouts.Widgets(profile.Id))
                        layouts.DeleteWidget(profile.Id, widget.Id);
                    var ids = new List<long>();
                    int slot = 0;
                    foreach (var design in designs.Skip(start).Take(7))
                    {
                        ids.Add(layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, slot: slot++, arrangement: layouts.Arrange(profile.Id, []), analog: design));
                        long wide = layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, slot: slot, arrangement: layouts.Arrange(profile.Id, []), analog: design);
                        layouts.ResizeWidget(profile.Id, wide, 2, 1);
                        ids.Add(wide);
                        slot += 2;
                    }
                    Show("", slot: 0);
                    await Shot($"relojes-analogicos-{++page}", () =>
                    {
                        if (_gridSurface is not { } surface ||
                            ids.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                            throw new InvalidOperationException("The analog clock designs did not all appear on the first page.");
                    });
                }
                foreach (var widget in layouts.Widgets(profile.Id))
                    layouts.DeleteWidget(profile.Id, widget.Id);
                layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, slot: 0, arrangement: layouts.Arrange(profile.Id, []),
                    analog: new GridAnalogClock { Style = GridAnalogStyle.Glass }.With("opacity", "4").With("blur", "3"));
                Show("", slot: 0);
                var glass = layouts.Widgets(profile.Id).Single(widget => widget.AnalogClock?.Style == GridAnalogStyle.Glass);
                ShowGridWidgetEditor(profile, glass, _gridSurface, layouts.Arrange(profile.Id, []), null, _ => { });
                await Shot("reloj-analogico-editor", () =>
                {
                    if (_windowLayer.Active?.FindChild("GridAnalog_blur", true, false) is not GridStepper ||
                        _windowLayer.Active.FindChild("GridClockGlass", true, false) is not ColorRect { Visible: true })
                        throw new InvalidOperationException("The glass clock's blur preview did not appear.");
                });
                if (_windowLayer.Active?.FindChild("GridAnalogTick", true, false) is not null ||
                    _gridSounds?.FindChild("GridClockTickPlayer", false, false) is not null)
                    throw new InvalidOperationException("Analog clocks still expose tick-tock sound.");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-digital-designs-only"))
            {
                // Every digital design in 1 × 1 and 2 × 1, seven designs a page (2026-12-18).
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var designs = new List<GridClock>();
                foreach (var style in Enum.GetValues<GridClockStyle>().Where(value => new GridClock { Style = value }.Theme is null))
                    designs.Add(new GridClock
                    {
                        Style = style, ShowSeconds = designs.Count % 2 == 0, Use24Hour = designs.Count % 3 != 1,
                        MinimalDark = style == GridClockStyle.Minimal, Typeface = GridClockTypeface.Serif, VerticalBackground = "f3ead8",
                        VerticalInk = "2b1d14", NotePaper = 1
                    });
                foreach (var theme in Enum.GetValues<GridClockTheme>())
                    for (int variant = 0; variant < (theme == GridClockTheme.Jewel ? 8 : 4); variant++)
                        designs.Add(new GridClock
                        {
                            Style = (GridClockStyle)((int)GridClockStyle.DarkHour + (int)theme), ShowSeconds = variant % 2 == 0,
                            Use24Hour = variant != 3, Themes = new GridClockThemes().For(theme).Set("variant", variant.ToString(CultureInfo.InvariantCulture))
                        });
                int page = 0;
                for (int start = 0; start < designs.Count; start += 7)
                {
                    foreach (var widget in layouts.Widgets(profile.Id))
                        layouts.DeleteWidget(profile.Id, widget.Id);
                    var ids = new List<long>();
                    int slot = 0;
                    foreach (var design in designs.Skip(start).Take(7))
                    {
                        ids.Add(layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, slot: slot++, arrangement: layouts.Arrange(profile.Id, []), clock: design));
                        long wide = layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, slot: slot, arrangement: layouts.Arrange(profile.Id, []), clock: design);
                        layouts.ResizeWidget(profile.Id, wide, 2, 1);
                        ids.Add(wide);
                        slot += 2;
                    }
                    Show("", slot: 0);
                    await Shot($"relojes-digitales-{++page}", () =>
                    {
                        if (_gridSurface is not { } surface ||
                            ids.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                            throw new InvalidOperationException("The digital clock designs did not all appear on the first page.");
                    });
                }
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-clocks-only"))
            {
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Full }, GridTileSize.Medium, GridNavigation.Pages);
                var ids = new List<long>();
                for (int slot = 0; slot < 4; slot += 2)
                {
                    long wide = layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, slot: slot, arrangement: Slots(),
                        clock: new GridClock { Use24Hour = slot == 0, ShowSeconds = slot != 0, HideDefaultDate = slot != 0 });
                    layouts.ResizeWidget(profile.Id, wide, 2, 1);
                    ids.Add(wide);
                }
                foreach (var style in Enum.GetValues<GridClockStyle>().Where(value => value <= GridClockStyle.Vertical))
                    ids.Add(layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, slot: ids.Count + 2, arrangement: Slots(),
                        clock: new GridClock { Style = style, Use24Hour = style != GridClockStyle.Vertical, ShowSeconds = style != GridClockStyle.Flip }));
                ids.Add(layouts.CreateWidget(profile.Id, GridWidgetKind.AnalogClock, slot: ids.Count + 2, arrangement: Slots()));
                Show("", slot: 0);
                await Shot("relojes", () =>
                {
                    if (_gridSurface is not { } surface ||
                        ids.Any(id => surface.TileNode(surface.SlotOf(tile => tile.Widget && tile.Id == id))?.WidgetId != id))
                        throw new InvalidOperationException("The clock widgets did not all appear on the first page.");
                });
                var circular = layouts.Widgets(profile.Id).Single(widget => widget.Clock?.Style == GridClockStyle.Circular);
                ShowGridWidgetEditor(profile, circular, _gridSurface, Slots(), null, _ => { });
                await Shot("reloj-circular-editor", () =>
                {
                    if (_windowLayer.Active?.FindChild("GridClockRingColor", true, false) is not GridSwatch)
                        throw new InvalidOperationException("The circular clock's ring colour is missing from the editor.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;

                IReadOnlyList<GridItem?> Slots() => layouts.Arrange(profile.Id, []);
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-editing-changes-only"))
            {
                Look(look => look with { FolderOpen = GridFolderOpen.Window, Background = GridBackgroundKind.Gradient,
                    Color = "9c586f", Color2 = "305c9e" });
                Show("Hades");
                await Settle(8);
                ShowGridWidgetEditor(profile, null, _gridSurface, [], null, _ => { });
                if (_windowLayer.Active is not { } editor)
                    throw new InvalidOperationException("The Grid widget editor did not open.");
                ((Button)editor.FindChild("GridWidgetKindImage", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
                _gridWidgetEditorFile?.Invoke(Path.Combine(art, "753640", "hero.jpg"));
                ((GridStepper)editor.FindChild("GridWidgetSize", true, false)).Choose(GridWidget.Sizes(GridWidgetKind.Image).Count - 1);
                await Shot("widget-preview");
                CloseAllWindows();

                long folderId = layouts.CreateFolder(profile.Id, "Aventura", null, GridFolderOpen.Window);
                foreach (string title in new[] { "Hades", "Outer Wilds", "Celeste" })
                    layouts.AddToFolder(profile.Id, folderId, Id(title));
                ShowGrid(profile, selectedFolder: folderId);
                await Settle(8);
                OpenGridFolder(profile, layouts.Folders(profile.Id).Single(folder => folder.Id == folderId), _gridSurface);
                if (_windowLayer.Active?.FindChild("GridFolderTakeOut", true, false) is not Button takeOut)
                    throw new InvalidOperationException("The Grid folder window did not open.");
                takeOut.EmitSignal(BaseButton.SignalName.Pressed);
                await Shot("folder-removal");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-selection-only"))
            {
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Presentation });
                long widget = layouts.CreateWidget(profile.Id, GridWidgetKind.Clock, arrangement: [null], slot: 0);
                Show("", slot: 0);
                await Shot("widget-sin-titulo", () =>
                {
                    if (_gridSurface is not { FocusedSlot: 0 } surface || surface.WidgetAt(0) != widget
                        || _interfaceBrowser?.FindChild("GridSelectionTitle", true, false) is not Label { Visible: false }
                        || _interfaceBrowser.FindChild("GridPresentationChips", true, false)?.GetChildCount() != 0)
                        throw new InvalidOperationException("The selected widget must show no text in the Grid presentation.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-widget-placement-only"))
            {
                Look(_ => GridAppearance.Default with { Distribution = GridDistribution.Presentation, PresentationHeight = 44,
                    Background = GridBackgroundKind.Gradient, Color = "9c586f", Color2 = "305c9e" }, GridTileSize.Medium, GridNavigation.Pages);
                long widget = layouts.CreateWidget(profile.Id, GridWidgetKind.Image, Path.Combine(art, "753640", "hero.jpg"), [null], 0);
                layouts.ResizeWidget(profile.Id, widget, 3, 2);
                Show("Hades");
                SetInputKind(InputKind.Controller);
                await Shot("controller-edit-hint");

                _gridEditing = true;
                ShowGrid(profile, slot: 0);
                await Settle(8);
                var surface = _gridSurface!;
                surface.Lift(0);
                surface.SelectPage(1);
                await Shot("large-widget-next-page", () =>
                {
                    if (surface.Page != 1 || surface.TileNode(0) is not { Held: true } held || !surface.GetGlobalRect().Encloses(held.GetGlobalRect()))
                        throw new InvalidOperationException("The large widget is not fully visible on the next page.");
                });
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-panel-and-scrolling-only"))
            {
                SetInputKind(InputKind.Keyboard);
                Look(_ => GridAppearance.Default, GridTileSize.Medium, GridNavigation.Horizontal);
                Show("Hades");
                await Settle(8);
                _gridSurface!._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
                await Settle(8);
                FrontInterface()?.EditInterface?.Invoke(null);
                await Shot("edit-panel-top-right");

                Look(_ => GridAppearance.Default, GridTileSize.Medium, GridNavigation.Vertical);
                Show("Hades");
                await Settle(8);
                _gridSurface!._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
                await Shot("vertical-scroll-whole-icons");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            if (OS.GetCmdlineUserArgs().Contains("--grid-library-visibility-only"))
            {
                Show("Hades");
                await Settle(8);
                var context = FrontInterface()!;
                ShowGameOptions(context, context.SelectedGame()!, context.Surface);
                var options = _windowLayer.Active!;
                ((Button)options.FindChild("GameOptionsRemove", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
                await Shot("game-remove-exclusion");
                CloseAllWindows();

                Show("Hades");
                await Settle(8);
                ShowUniversalMenu(profile, _gridSurface, "library");
                await Shot("library-hidden-switch");
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
            }

            // 1–3: the presentation on top and the full grid.
            Look(_ => GridAppearance.Default, GridTileSize.Medium, GridNavigation.Horizontal);
            Show("Hades");
            await Shot("r3-01-presentation");
            Look(look => look with { Distribution = GridDistribution.Full });
            Show("Hollow Knight");
            await Shot("r3-02-full-grid");
            Look(look => look with { Distribution = GridDistribution.Presentation, PresentationHeight = 58 });
            Show("ELDEN RING");
            await Shot("r3-03-presentation-hero-logo");

            // 4–5: the two icon formats.
            Look(look => look with { PresentationHeight = 44, IconStyle = GridIconStyle.Image });
            Show("Celeste");
            await Shot("r3-04-full-images");
            Look(look => look with { IconStyle = GridIconStyle.Logo });
            layouts.SetGameIcon(profile.Id, Id("Cuphead"), GridIconStyle.Image, null);
            Show("Cuphead");
            await Shot("r3-05-logos-custom-backgrounds");
            Look(look => look with { IconStyle = GridIconStyle.Auto });

            // 6: the five sizes, on the full grid.
            Look(look => look with { Distribution = GridDistribution.Full });
            foreach (var (size, name) in new[] { (GridTileSize.ExtraSmall, "xs"), (GridTileSize.Small, "s"), (GridTileSize.Medium, "m"),
                         (GridTileSize.Large, "l"), (GridTileSize.ExtraLarge, "xl") })
            {
                Look(look => look, size, GridNavigation.Vertical);
                Show("Portal 2");
                await Shot("r3-06-size-" + name);
            }

            // 7: games of several platforms, mixed in one grid.
            Look(look => look with { Distribution = GridDistribution.Presentation }, GridTileSize.Medium, GridNavigation.Horizontal);
            Show("Hollow Knight");
            await Shot("r3-07-platforms");

            // 8–13: a free layout with folders, widgets and gaps.
            long souls = layouts.CreateFolder(profile.Id, "Soulslike", null, GridFolderOpen.Inline);
            foreach (string title in new[] { "DARK SOULS III", "Sekiro: Shadows Die Twice", "ELDEN RING" })
                layouts.AddToFolder(profile.Id, souls, Id(title));
            long valve = layouts.CreateFolder(profile.Id, "Valve", null, GridFolderOpen.Window);
            foreach (string title in new[] { "Portal", "Portal 2", "Half-Life 2" })
                layouts.AddToFolder(profile.Id, valve, Id(title));
            long sony = layouts.CreateFolder(profile.Id, "PlayStation", null, GridFolderOpen.FullScreen);
            layouts.SetFolderLook(profile.Id, sony, GridFolderLook.Platform, platform: "PlayStation 5");
            foreach (string title in new[] { "God of War", "Marvel's Spider-Man Remastered", "Resident Evil 4" })
                layouts.AddToFolder(profile.Id, sony, Id(title));
            long clock = layouts.CreateWidget(profile.Id, GridWidgetKind.Clock);
            layouts.ResizeWidget(profile.Id, clock, 2, 1);
            long played = layouts.CreateWidget(profile.Id, GridWidgetKind.PlayTime);
            long app = _database.Apps.Add("Bloc de notas", Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.System), "notepad.exe"));
            long notes = layouts.CreateWidget(profile.Id, GridWidgetKind.App, target: $"app:{app}");
            long last = layouts.CreateWidget(profile.Id, GridWidgetKind.LastGame);
            long dice = layouts.CreateWidget(profile.Id, GridWidgetKind.RandomGame);
            // The order of the free layout, with two deliberate gaps (null).
            var placed = layouts.Arrange(profile.Id, _database.Library.ListAll(profile.Id)).OfType<GridItem>().ToList();
            GridItem Folder(long id) => placed.Single(item => item.Folder?.Id == id);
            GridItem Widget(long id) => placed.Single(item => item.Widget?.Id == id);
            GridItem Game(string title) => placed.Single(item => item.Game?.Id == Id(title));
            var loose = placed.Where(item => item.Game is not null).ToList();
            var order = new List<GridItem?> { Widget(clock), Game("Hades"), Game("Hollow Knight"), Folder(souls), Game("Celeste"),
                Widget(played), Folder(valve), null, Game("Outer Wilds"), Folder(sony), null, Widget(notes), Widget(last), Widget(dice) };
            order.AddRange(loose.Where(item => !order.Contains(item)));
            layouts.SavePlaced(profile.Id, order, order.Select((item, index) => (item, index)).Where(pair => pair.item is not null)
                .Select(pair => (pair.index, pair.index)).ToList());

            Show("Hades");
            await Shot("r3-08-folders-widgets");
            // 2026-12-16: the random game widget right after it lands, with its confetti in the air.
            Show("", _gridSurface!.SlotOf(tile => tile.Widget && tile.Id == dice));
            await Settle(10);
            var diceTile = _gridSurface!.TileNode(_gridSurface.SlotOf(tile => tile.Widget && tile.Id == dice))!;
            _gridSurface.Activate();
            for (int frame = 0; frame < 2000 && (diceTile.Shuffling || diceTile.ConfettiCount == 0); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (int frame = 0; frame < 8; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            using (var confetti = GetViewport().GetTexture().GetImage())
                confetti.SaveJpg(Path.Combine(output, "r3-08b-random-game.jpg"), 0.9f);
            GD.Print($"Gallery: the random game widget landed with {diceTile.ConfettiCount} pieces of confetti.");
            int FolderSlot(long id) => _gridSurface!.SlotOf(tile => tile.Folder && tile.Id == id);
            Show("", FolderSlot(souls));
            await Settle(10);
            _gridSurface!.Activate();
            await Shot("r3-09-folder-inline");
            Show("", FolderSlot(valve));
            await Settle(10);
            _gridSurface!.Activate();
            await Shot("r3-10-folder-window");
            CloseAllWindows();
            Show("", FolderSlot(sony));
            await Settle(10);
            _gridSurface!.Activate();
            await Shot("r3-11-folder-full-screen");
            CloseAllWindows();
            _gridEditing = true;
            ShowGrid(profile, -1, Id("Terraria"));
            await Shot("r3-12-edit-mode");
            Show("Celeste");
            await Shot("r3-13-manual-gaps");

            // 14: games that are not installed, favourites and progress.
            Show("Rocket League");
            await Shot("r3-14-not-installed-indicators");

            // 15–17: the Grid's options, the universal menu and a game's options.
            Show("Hades");
            await Settle(10);
            FrontInterface()?.EditInterface?.Invoke(null);
            await Shot("r3-15-edit-interface");
            CloseAllWindows();
            Show("Hades");
            await Settle(10);
            FrontInterface()?.EditInterface?.Invoke(null);
            await Settle(4);
            if (_windowLayer.Active?.FindChild("GridEditTabBackground", true, false) is Button backgroundTab)
                backgroundTab.EmitSignal(BaseButton.SignalName.Pressed);
            await Shot("r3-15b-edit-interface-background");
            CloseAllWindows();
            // The widget editor: settings on the left, the live preview on the right.
            Show("Hades");
            await Settle(10);
            ShowGridWidgetEditor(profile, null, _gridSurface!, [], null, _ => { });
            await Settle(6);
            await Shot("r3-15c-widget-editor");
            CloseAllWindows();
            Show("Hades");
            await Settle(10);
            ShowUniversalMenu(profile, _gridSurface);
            await Shot("r3-16-universal-menu");
            Show("Hades");
            await Settle(10);
            _viewOptions?.Invoke(null);
            await Shot("r3-17-game-options");

            // 18–19: a custom picture behind the Grid, and the selected game's own artwork.
            await CaptureImageBackgrounds();

            // 20: a large library (2 000 more games over the same artwork) on vertical scrolling.
            layouts.Reset(profile.Id);
            SeedLarge(profile, art, 2000);
            Look(_ => GridAppearance.Default, GridTileSize.Small, GridNavigation.Vertical);
            Show("Balatro");
            await Shot("r3-20-large-library");

            GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    /// <summary>The test library: every folder of the script's art becomes a game, with its card, background, logo and cover.</summary>
    private Dictionary<string, long> Seed(LauncherProfile profile, string art)
    {
        // Real platforms of these games; a few are imported from a fake Epic folder that is then removed (not installed).
        var details = new Dictionary<string, (string Platform, string Year, string Genre, bool Epic)>
        {
            ["Hades"] = ("Windows", "2020", "Roguelike", false), ["Hollow Knight"] = ("Nintendo Switch", "2017", "Metroidvania", false),
            ["Stardew Valley"] = ("Nintendo Switch", "2016", "Simulación", false), ["Celeste"] = ("Nintendo Switch", "2018", "Plataformas", false),
            ["Cyberpunk 2077"] = ("Windows", "2020", "Rol", false), ["The Witcher 3: Wild Hunt"] = ("Windows", "2015", "Rol", false),
            ["ELDEN RING"] = ("PlayStation 5", "2022", "Rol de acción", false), ["Portal 2"] = ("Windows", "2011", "Puzles", false),
            ["Red Dead Redemption 2"] = ("Windows", "2019", "Acción y aventura", true), ["Baldur's Gate 3"] = ("Windows", "2023", "Rol", false),
            ["The Elder Scrolls V: Skyrim Special Edition"] = ("Windows", "2016", "Rol", false), ["Terraria"] = ("Windows", "2011", "Aventura", false),
            ["Vampire Survivors"] = ("Windows", "2022", "Roguelite", true), ["Slay the Spire"] = ("Windows", "2019", "Cartas", false),
            ["Cuphead"] = ("Windows", "2017", "Acción", false), ["Dead Cells"] = ("Nintendo Switch", "2018", "Roguelite", false),
            ["Outer Wilds"] = ("Windows", "2019", "Exploración", false), ["DAVE THE DIVER"] = ("Windows", "2023", "Aventura", false),
            ["Hogwarts Legacy"] = ("Windows", "2023", "Rol de acción", true), ["God of War"] = ("PlayStation 4", "2018", "Acción y aventura", false),
            ["Resident Evil 4"] = ("PlayStation 5", "2023", "Terror", false), ["DARK SOULS III"] = ("Windows", "2016", "Rol de acción", false),
            ["Sekiro: Shadows Die Twice"] = ("Windows", "2019", "Acción", false), ["Deep Rock Galactic"] = ("Windows", "2020", "Disparos", false),
            ["Valheim"] = ("Windows", "2021", "Supervivencia", false), ["Rocket League"] = ("Windows", "2015", "Deportes", true),
            ["Balatro"] = ("Windows", "2024", "Cartas", false), ["Portal"] = ("Windows", "2007", "Puzles", false),
            ["Half-Life 2"] = ("Windows", "2004", "Disparos", false), ["Marvel's Spider-Man Remastered"] = ("PlayStation 4", "2018", "Acción y aventura", false)
        };
        string roms = Directory.CreateDirectory(Path.Combine(_dataDirectory, "gallery-games")).FullName;
        string epic = Directory.CreateDirectory(Path.Combine(_dataDirectory, "gallery-epic")).FullName;
        // The scan below needs the folder even when no Epic game has art in this gallery.
        Directory.CreateDirectory(Path.Combine(epic, "Manifests"));
        var folders = Directory.GetDirectories(art).Select(folder => (folder, title: File.ReadAllText(Path.Combine(folder, "title.txt")).Trim()))
            .Where(item => details.ContainsKey(item.title)).OrderBy(item => item.title, StringComparer.OrdinalIgnoreCase).ToList();
        var imports = new List<GameImport>();
        var removed = new List<string>();
        foreach (var (folder, title) in folders)
        {
            var info = details[title];
            if (info.Epic)
            {
                string install = Directory.CreateDirectory(Path.Combine(epic, "Installed", Path.GetFileName(folder))).FullName;
                File.WriteAllText(Path.Combine(install, "game.exe"), "Gallery fixture");
                Directory.CreateDirectory(Path.Combine(epic, "Manifests"));
                File.WriteAllText(Path.Combine(epic, "Manifests", Path.GetFileName(folder) + ".item"), JsonSerializer.Serialize(new
                {
                    AppName = "Gallery" + Path.GetFileName(folder), CatalogNamespace = "gallery", CatalogItemId = Path.GetFileName(folder),
                    DisplayName = title, InstallLocation = install, LaunchExecutable = "game.exe", AppCategories = new[] { "games" }, MainGameAppName = ""
                }));
                removed.Add(install);
                continue;
            }
            string file = Path.Combine(roms, Path.GetFileName(folder) + ".game");
            File.WriteAllBytes(file, [1]);
            imports.Add(new GameImport(GameSource.Rom, file, info.Platform, Title: title));
        }
        _database.Library.ImportMany(imports);
        _database.Epic.Import(EpicScanner.Scan(Path.Combine(epic, "Manifests")), autoRefresh: false);
        foreach (string install in removed)
            Directory.Delete(install, recursive: true);

        var ids = _database.Library.ListAll(profile.Id).ToDictionary(game => game.Title, game => game.Id);
        var now = DateTimeOffset.Now;
        int index = 0;
        foreach (var (folder, title) in folders)
        {
            if (!ids.TryGetValue(title, out long id))
                continue;
            ImportArt(id, folder);
            var info = details[title];
            _database.Metadata.SaveDetails(id, new GameDetails(ReleaseYear: info.Year, Genre: info.Genre));
            // Some favourites, some in progress or completed, and a few hours of play on others.
            var status = (index % 5) switch { 0 => GameStatus.Playing, 2 => GameStatus.Completed, _ => GameStatus.Pending };
            _database.Library.SavePersonalDetails(profile.Id, id, new PersonalGameDetails(Favorite: index % 4 == 1, Status: status));
            if (index % 3 == 0)
            {
                var start = now.AddDays(-index - 1);
                long session = _database.Sessions.Begin(profile.Id, id, start);
                _database.Sessions.Observe(session, new SessionObservation(start, start.AddMinutes(45 + index * 23)));
                _database.Sessions.Close(session);
            }
            index++;
        }
        return ids;
    }

    private void ImportArt(long id, string folder)
    {
        foreach (var (file, kind) in new[] { ("header.jpg", ResourceKind.Card), ("hero.jpg", ResourceKind.Background),
                     ("logo.png", ResourceKind.Logo), ("capsule.jpg", ResourceKind.FrontCover) })
        {
            string path = Path.Combine(folder, file);
            if (File.Exists(path))
                _database.Resources.Import(id, kind, path);
        }
    }

    /// <summary>More games for the large-library screenshot, each with the artwork of one of the test games.</summary>
    private void SeedLarge(LauncherProfile profile, string art, int count)
    {
        string roms = Directory.CreateDirectory(Path.Combine(_dataDirectory, "gallery-large")).FullName;
        var folders = Directory.GetDirectories(art).OrderBy(folder => folder, StringComparer.Ordinal).ToArray();
        var imports = new List<GameImport>(count);
        for (int index = 0; index < count; index++)
        {
            string file = Path.Combine(roms, $"game-{index:D5}.game");
            File.WriteAllBytes(file, [1]);
            // Numbered titles keep the alphabetical order equal to the order of the artwork, so it varies along the grid.
            imports.Add(new GameImport(GameSource.Rom, file, "Windows", Edition: $"#{index.ToString(CultureInfo.InvariantCulture)}",
                Title: $"Biblioteca {index:D4}"));
        }
        _database.Library.ImportMany(imports);
        var byEdition = _database.Library.ListAll(profile.Id).Where(game => game.Edition.StartsWith('#')).ToList();
        foreach (var game in byEdition)
        {
            int index = int.Parse(game.Edition[1..], CultureInfo.InvariantCulture);
            string folder = folders[index % folders.Length];
            foreach (var (file, kind) in new[] { ("hero.jpg", ResourceKind.Background), ("logo.png", ResourceKind.Logo) })
                _database.Resources.Import(game.Id, kind, Path.Combine(folder, file));
        }
    }
}
