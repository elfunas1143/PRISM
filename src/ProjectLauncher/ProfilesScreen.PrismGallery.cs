using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The screenshots of the violet screens (scripts/PhysicalGallery.ps1 -Set prisma-perfil, prisma-asistente…), at the size
/// the window opens with (the canvas is 1680 × 1050). Only in a throwaway data folder, with public promotional art.
/// </summary>
public partial class ProfilesScreen
{
    private async Task RunPrismGallery(string art, string output, string group)
    {
        try
        {
            Directory.CreateDirectory(output);
            var display = DisplayPreferences.Default with
            {
                TextPercent = int.TryParse(System.Environment.GetEnvironmentVariable("PRISM_GALLERY_TEXT"), out int text) ? text : 100,
                HighContrast = System.Environment.GetEnvironmentVariable("PRISM_GALLERY_CONTRAST") == "1"
            };
            var settings = new ProfileSettings(System.Environment.GetEnvironmentVariable("PRISM_GALLERY_LANGUAGE") == "en" ? LauncherLanguage.English : LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb, LauncherInterface.Grid) with { Display = display };
            var window = GetWindow();
            window.Mode = Window.ModeEnum.Windowed;
            window.Borderless = true;
            window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
            var asked = System.Environment.GetEnvironmentVariable("PRISM_GALLERY_SIZE")?.Split('x').Select(int.Parse).ToArray() ?? [1680, 1050];
            window.Size = new Vector2I(asked[0], asked[1]);

            async Task Wait(double seconds)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < seconds)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            async Task Shot(string name, double seconds = 0.7)
            {
                await Wait(seconds);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                image.SavePng(Path.Combine(output, $"{group}-{name}.png"));
                GD.Print($"Prism gallery: {name}.");
            }
            Window Front() => AllPopups().Last(panel => panel.Visible);
            Button Find(string name) => (_windowLayer.Active is { } front ? FindChildrenIn<Button>(front) : FindChildrenIn<Button>(_inspection ?? _interfaceBrowser!)).First(button => button.Name == name);
            void Press(string name) => Find(name).EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.3);

            if (group == "asistente")
            {
                ShowEditor();
                await Shot("ficha");
                ShowCharacterAvatars(new ProfileAvatar(null, null), _ => { }, Find("WizardCharacterAvatars"));
                await Shot("indice", 1.6);
                CloseAllWindows();
            }
            bool invented = group.StartsWith("readme", StringComparison.Ordinal) || group.StartsWith("trailer-", StringComparison.Ordinal);
            string owner = invented ? "Vega" : "Funas";
            foreach (var (name, avatar) in new[] { ("Alex", ""), ("Dani", "controller"), (owner, "music"), (invented ? "Sam" : "Invitado", "") })
            {
                long id = _database.Profiles.CreateAndActivate(name, settings);
                if (avatar.Length > 0)
                    _database.Profiles.SetAvatar(id, new ProfileAvatar(avatar, null));
                foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                    _store.CompleteTutorial(id, type);
            }
            _database.Profiles.Activate(_store.ListProfiles().Single(each => each.Name == owner).Id);
            var profile = _store.GetActiveProfile()!;
            _language = profile.Settings.Language;
            ApplyAppearance(profile.Settings.Display);

            // Games with the public art of each one.
            string files = Directory.CreateDirectory(Path.Combine(_dataDirectory, "prism-games")).FullName;
            var games = new List<(string File, string Title, string Art, bool Rom)>();
            foreach (string folder in Directory.GetDirectories(art).Where(each => File.Exists(Path.Combine(each, "title.txt"))))
            {
                string title = File.ReadAllText(Path.Combine(folder, "title.txt")).Trim();
                if (group.StartsWith("trailer-", StringComparison.Ordinal) && TrailerLeavesOut.Contains(title))
                    continue;
                bool rom = !invented && games.Count % 3 == 1;
                string file = Path.Combine(files, $"{games.Count:00}{(rom ? ".iso" : ".exe")}");
                File.WriteAllBytes(file, [1]);
                games.Add((file, title, folder, rom));
            }
            _database.Library.ImportMany([.. games.Select(game => new GameImport(game.Rom ? GameSource.Rom : GameSource.Windows, game.File, game.Rom ? "PlayStation 2" : "Windows", Title: game.Title))]);
            var all = _database.Library.ListAll(profile.Id);
            GameEntry Game(string title) => all.First(entry => entry.Title == title);
            foreach (var game in games)
            {
                var entry = Game(game.Title);
                _database.Metadata.SaveDetails(entry.Id, new GameDetails(Developer: "Estudio de prueba", ReleaseYear: "2020"));
                _database.Resources.Import(entry.Id, ResourceKind.FrontCover, Path.Combine(game.Art, "capsule.jpg"));
                _database.Resources.Import(entry.Id, ResourceKind.Background, Path.Combine(game.Art, "hero.jpg"));
            }
            if (group == "readme")
                await RunReadmeGallery(art, profile, Game, Shot, Wait, Press);
            else if (group == "readme-interfaces")
                await RunReadmeInterfaces(art, profile, Game, Shot);
            else if (group.StartsWith("trailer-", StringComparison.Ordinal))
                await RunTrailer(art, group["trailer-".Length..], profile, Game);
            else
                await RunPrismGroup(group, profile, Game, Shot, Wait, Press, Find, Front);
            GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr($"Prism gallery failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task RunPrismGroup(string group, LauncherProfile profile, Func<string, GameEntry> game, Func<string, double, Task> shot, Func<double, Task> wait,
        Action<string> press, Func<string, Button> find, Func<Window> front)
    {
        switch (group)
        {
            case "interfaces":
                // The pictures of the assistant (Branding/interface-*.jpg) come from here, at 1920 × 1080.
                ShowGrid(profile, -1, game("Hollow Knight").Id);
                await shot("grid", 4);
                // PC games face outwards, so the shelf shows their covers.
                _database.PhysicalFormats.PcDefault = PcPresentation.Booklet;
                ShowShelf(profile, "Windows", game("Hollow Knight").Id);
                await shot("shelf", 14);
                ShowXmb(profile);
                await shot("xmb", 4);
                break;
            case "ficha":
                var ficha = _database.Library.ListAll(profile.Id).First(each => each.Source == GameSource.Rom);
                foreach (var preset in RomPlatforms.Presets.Where(preset => preset.Platforms.Contains("PlayStation 2")).Take(2))
                {
                    string player = Path.Combine(_dataDirectory, preset.Key + ".exe");
                    File.Copy(Path.Combine(System.Environment.SystemDirectory, "where.exe"), player, true);
                    _database.Emulators.Save(null, new EmulatorDraft(preset.Name, player, preset.Arguments, [new EmulatorPlatform("PlayStation 2", true)]));
                }
                _database.Metadata.SaveDetails(ficha.Id, new GameDetails());
                ShowMetadata(profile, ficha, () => ShowGrid(profile));
                await shot("vacia", 2);
                _database.Metadata.SaveDetails(ficha.Id, new GameDetails(OriginalTitle: ficha.Title, Description: "Un texto de prueba que ocupa varias líneas para ver cómo queda la descripción del juego en la pestaña General, con su interlineado y su ancho.",
                    Developer: "Estudio de prueba", Publisher: "Editora de prueba", ReleaseYear: "2003", Genre: "Carreras", Players: "1 a 4", Franchise: "Saga de prueba"));
                _library.SavePersonalDetails(profile.Id, ficha.Id, new PersonalGameDetails(true, 4, GameStatus.Playing));
                foreach (int day in new[] { 9, 6, 4, 3, 2, 1 })
                {
                    var from = DateTimeOffset.Now.AddDays(-day);
                    long session = _database.Sessions.Begin(profile.Id, ficha.Id, from);
                    _database.Sessions.Observe(session, new SessionObservation(from, from.AddMinutes(20 + day * 9)));
                    _database.Sessions.Close(session);
                }
                foreach (string list in new[] { "Carreras", "Para jugar en compañía", "Infancia" })
                    _database.UserCollections.Create(profile.Id, list, null);
                _database.UserCollections.Add(profile.Id, _database.UserCollections.List(profile.Id)[0].Id, ficha.Id);
                _database.Metadata.Request(ficha.Id, "Batch alpha", LauncherLanguage.Spanish);
                await _database.Metadata.RunNextAsync(new FixtureMetadataProvider());
                ShowMetadata(profile, ficha, () => ShowGrid(profile));
                await shot("general", 2);
                foreach (string tab in new[] { "Metadata", "Resources", "Emulation", "Extras" })
                {
                    find("DetailsTab" + tab).GrabFocus();
                    await shot(tab.ToLowerInvariant(), 0.8);
                }
                find("DetailsTabGeneral").GrabFocus();
                foreach (var (button, name) in new[] { ("PersonalDetails", "mis-datos"), ("SessionHistory", "historial"), ("MetadataEdit", "campos"), ("GameResourceAdd", "anadir"), ("DetailsMore", "mas") })
                {
                    press(button);
                    await shot(name, 0.8);
                    if (name == "campos")
                    {
                        press("MetadataGroup1");
                        await shot("campos-publicacion", 0.5);
                    }
                    CloseAllWindows();
                }
                ShowAddToCollection(profile.Id, find("DetailsMore"), ficha, [], () => { });
                await shot("coleccion", 0.8);
                CloseAllWindows();
                ShowTitleEditor(ficha, () => { });
                await shot("titulo", 0.8);
                CloseAllWindows();
                break;
            case "recursos":
                await RunResourceGallery(profile, game, shot, press, find);
                break;
            case "paginas":
                ShowControls(profile);
                await shot("mando", 0.8);
                press("ControlsKeyTab");
                await shot("mando-teclado", 0.6);
                string programs = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Emuladores")).FullName;
                foreach (var preset in RomPlatforms.Presets.Take(3))
                {
                    string exe = Path.Combine(programs, preset.Key + ".exe");
                    File.Copy(Path.Combine(System.Environment.SystemDirectory, "where.exe"), exe, true);
                    _database.Emulators.Save(null, new EmulatorDraft(preset.Name, exe, preset.Arguments, [.. preset.Platforms.Select(platform => new EmulatorPlatform(platform, true))]));
                }
                ShowEmulators(profile);
                await shot("consolas", 0.8);
                press("EmulatorConsole0");
                await shot("consolas-elegir", 0.8);
                find("ConsoleEmulatorEdit" + _database.Emulators.List()[0].Id).EmitSignal(BaseButton.SignalName.Pressed);
                await shot("consolas-editor", 0.8);
                CloseAllWindows();
                press("EmulatorAdd");
                await shot("consolas-anadir", 0.8);
                CloseAllWindows();
                ShowStorage(profile);
                await shot("bloques", 2.5);
                ShowProviderSettings();
                await shot("orden", 0.8);
                find("ProviderEnabledsteamgriddb").GrabFocus();
                await shot("orden-clave", 0.6);
                find("ProvidersVinyl").GrabFocus();
                await shot("orden-vinilo", 0.6);
                ShowDataTools(profile);
                await shot("caminos", 0.8);
                press("DataCreate");
                await shot("caminos-crear", 0.8);
                CloseAllWindows();
                ShowAbout(profile);
                await shot("presentacion", 0.8);
                press("AboutNoticesOpen");
                await shot("presentacion-avisos", 0.8);
                CloseAllWindows();
                break;
            case "ventanas":
                ShowGrid(profile, -1, game("Hollow Knight").Id);
                await wait(2.5);
                string place = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Juegos")).FullName;
                foreach (string folder in new[] { "GameCube", "PlayStation", "PlayStation 2", "Wii" })
                    for (int item = 0; item < folder.Length; item++)
                        Directory.CreateDirectory(Path.Combine(place, folder, item.ToString()));
                foreach (string file in new[] { "Aventura", "Carreras", "Plataformas", "Puzles" })
                {
                    File.WriteAllBytes(Path.Combine(place, file + ".iso"), new byte[file.Length * 90000]);
                    File.WriteAllBytes(Path.Combine(place, file + ".plbackup"), new byte[file.Length * 70000]);
                }
                ShowFileBrowser("GalleryBrowser", "Elegir un juego", null, FileBrowserMode.OpenFile, [".iso"], place, null, _ => { });
                await wait(0.5);
                FindChildrenIn<PrismLine>(front()).First(row => row.Title == "Carreras.iso").GrabFocus();
                await shot("lugares", 0.6);
                CloseAllWindows();
                ShowFileBrowser("GallerySave", "Guardar el respaldo", null, FileBrowserMode.SaveFile, [".plbackup"], place, "PRISM-20261223.plbackup", _ => { });
                await shot("lugares-guardar", 0.8);
                CloseAllWindows();
                ShowGlobalSearch(profile, null, LauncherInterface.Grid);
                await wait(0.6);
                var typing = FindChildrenIn<LineEdit>(front()).First();
                typing.Text = "ha";
                OpenKeyboard(typing, typing);
                await shot("franja", 0.8);
                CloseAllWindows();
                await wait(0.3);
                ConfirmRemoveGame(game("Hollow Knight"), this, () => { });
                await shot("banda", 0.8);
                CloseAllWindows();
                ConfirmPower(PowerAction.CloseLauncher, null);
                await shot("banda-salir", 0.8);
                CloseAllWindows();
                ShowNotice("GalleryNotice", NoticeKind.Error, "No se pudo abrir el juego", "El archivo ya no está en su carpeta. Conecta el disco o elige la nueva ubicación.", "FileNotFoundException\nD:\\Juegos\\Carreras.iso", null);
                press("NoticeShowDetails");
                await shot("banda-error", 0.8);
                CloseAllWindows();
                ShowToast("GalleryMusic", null, "Suena ahora", "Hollow Knight, tema principal");
                ShowToast("GalleryDone", null, "Descarga terminada", "Hollow Knight, banda sonora", "check");
                await shot("banda-notas", 0.8);
                ClearToasts();
                foreach (var (app, path) in new[] { ("Discord", "D:\\Programas\\Discord\\Discord.exe"), ("OBS Studio", "C:\\Program Files\\obs\\obs64.exe"), ("Spotify", "C:\\Spotify\\Spotify.exe"), ("Steam", "C:\\Steam\\steam.exe") })
                    _database.Apps.Add(app, path, "");
                ShowMachine(MachineSection.Apps, null);
                await shot("centro", 0.8);
                press("ExternalAppAdd");
                await shot("centro-anadir", 0.8);
                CloseAllWindows();
                foreach (var section in new[] { MachineSection.Audio, MachineSection.Monitor, MachineSection.Windows })
                {
                    ShowMachine(section, null);
                    await shot($"centro-{section.ToString().ToLowerInvariant()}", 1);
                    CloseAllWindows();
                }
                ShowLinkDownload(profile, game("Hollow Knight"), () => { });
                await shot("vitrina-enlace", 1.5);
                CloseAllWindows();
                foreach (var type in new[] { LauncherInterface.Xmb, LauncherInterface.Grid })
                {
                    ShowInterfacePreview(type, profile, profile.Settings.Display, null!, _ => { });
                    await shot($"vitrina-previa-{type.ToString().ToLowerInvariant()}", 3);
                    CloseAllWindows();
                }
                ShowTrailerGamePicker(profile, game("Hollow Knight"), () => { });
                await shot("vitrina-trailer", 2.5);
                break;
            case "ajustes":
                ShowSettings(profile);
                await shot("usuarios", 0.8);
                ShowSettings(profile, "SettingsDisplay");
                await shot("pantalla", 0.8);
                ShowSettings(profile, "SettingsAudio", "SoundMusicVolume");
                await shot("sonido", 0.8);
                break;
            case "descargas":
                ShowDownloads(profile);
                await shot("vacia", 0.8);
                _database.Downloads.Enqueue(profile.Id, game("Cuphead").Id, ResourceKind.FrontCover, "https://example.invalid/cuphead.png", "cuphead.png", false);
                _database.Downloads.Enqueue(profile.Id, game("Hades").Id, ResourceKind.Logo, "https://example.invalid/hades.png", "hades.png", false);
                using (var stop = new CancellationTokenSource())
                {
                    var album = _downloadActivity.Start("album", "Hollow Knight, banda sonora", "", stop);
                    album.Report(0.35);
                    _downloadActivity.Start("track", "City of Tears", "").Complete();
                    ShowDownloads(profile);
                    find($"DownloadCardres{_database.Downloads.List(profile)[0].Id}").GrabFocus();
                    await shot("cola", 1.5);
                }
                break;
            case "biblioteca":
                var library = new LibraryState("", 0, null, null, 0, null, 0, LibraryInstallFilter.All);
                _libraryGrid = true;
                ShowLibraryScreen(profile, library, null, game("Hollow Knight").Id);
                await shot("cartel", 1.5);
                find("LibraryFilters").EmitSignal(BaseButton.SignalName.Pressed);
                await shot("filtros", 0.8);
                CloseAllWindows();
                _libraryGrid = false;
                ShowLibraryScreen(profile, library);
                await shot("lista", 1.2);
                _libraryGrid = true;
                ShowLibraryScreen(profile, library);
                await wait(0.5);
                ShowAddGame(AddGameKind.Windows, () => { });
                await shot("archivo", 0.8);
                find("ImportKindRom").GrabFocus();
                await shot("rom", 0.8);
                string program = System.Environment.GetFolderPath(System.Environment.SpecialFolder.System) + @"\cmd.exe";
                _database.Emulators.Save(null, new EmulatorDraft("PCSX2", program, EmulatorStore.DefaultArguments, [new EmulatorPlatform(RomPlatforms.All[0].Name, true)]));
                find("ImportKindRomFolder").GrabFocus();
                await shot("carpeta", 0.8);
                find("ImportEmulatorNew").EmitSignal(BaseButton.SignalName.Pressed);
                await shot("emulador", 0.8);
                CloseAllWindows();
                await wait(0.3);
                string steam = Path.Combine(_dataDirectory, "steam-galeria");
                BuildGallerySteam(steam);
                ShowAddGame(AddGameKind.Steam, () => { });
                await wait(0.4);
                FindChildrenIn<LineEdit>(front()).First(field => field.Name == "StoreFolder").Text = steam;
                press("StoreScan");
                await shot("steam", 1.5);
                CloseAllWindows();
                await wait(0.3);
                ShowBatch(false, () => { });
                await shot("revisar", 0.8);
                press("BatchPartEdit");
                await wait(0.4);
                foreach (var row in FindChildrenIn<Button>(front()).Where(button => button.Name.ToString().StartsWith("EditBatchGame", StringComparison.Ordinal)).Take(3).ToList())
                    row.EmitSignal(BaseButton.SignalName.Pressed);
                await shot("editar", 0.8);
                CloseAllWindows();
                break;
            case "videos":
                var watched = game("Hollow Knight");
                byte[] cinema(Color colour)
                {
                    var image = Image.CreateEmpty(640, 360, false, Image.Format.Rgb8);
                    for (int row = 0; row < 360; row++)
                        image.FillRect(new Rect2I(0, row, 640, 1), colour.Darkened(row / 480f));
                    return image.SavePngToBuffer();
                }
                _database.Videos.Add(watched.Id, "Hollow Knight - Release Trailer", VideoKind.Trailer, YouTubeLinks.TrackPath("galeria0001"), "", 81_000, null);
                ShowGrid(profile, -1, watched.Id);
                await wait(1);
                ShowVideoPicker(profile, watched, null!, _ => { }, () => { });
                await shot("uno", 1);
                CloseAllWindows();
                _database.Videos.Add(watched.Id, "Anuncio de televisión", VideoKind.Advertisement, YouTubeLinks.TrackPath("galeria0002"), "", 30_000, cinema(new Color("#7a5ad0")));
                _database.Videos.Add(watched.Id, "Entrevista con el equipo", VideoKind.Interview, YouTubeLinks.TrackPath("galeria0003"), "", 372_000, null);
                ShowGridCinema(profile, watched, _gridSurface!, () => { }, _ => { });
                await shot("cine", 1.2);
                PlayVideo(profile, _database.Videos.List(watched.Id)[0], VideoSurface.FullScreen, null, look: NewPrism());
                await shot("cine-viendo", 1.5);
                _back?.Invoke();
                await wait(0.3);
                _back?.Invoke();
                await wait(0.5);
                ShowGridCinema(profile, game("Celeste"), _gridSurface!, () => { }, _ => { });
                await shot("cine-vacio", 1.2);
                _back?.Invoke();
                await wait(0.5);
                ShowGraphicsQuick(profile, null);
                await shot("rendimiento", 0.8);
                FindChildrenIn<Button>(front()).Single(button => button.Name == "GraphicsLowPower").ButtonPressed ^= true;
                await shot("rendimiento-ahorro", 0.8);
                FindChildrenIn<Button>(front()).Single(button => button.Name == "GraphicsLowPower").ButtonPressed ^= true;
                CloseAllWindows();
                ShowVideoPicker(profile, watched, null!, _ => { }, () => { });
                await shot("ver", 1);
                press("VideoManage");
                await shot("gestionar", 0.8);
                press("VideoSettings");
                await shot("preferencias", 0.8);
                press("VideoBack");
                YouTubeBackendOverride = new SmokeYouTube("", cinema(new Color("#3f7fb0")));
                press("VideoAdd");
                await wait(1);
                press("VideoResult0");
                press("VideoResult1");
                await shot("buscar", 0.8);
                press("VideoSource1");
                await shot("enlace", 0.6);
                CloseAllWindows();
                YouTubeBackendOverride = null;
                break;
            case "bandas":
                var played = game("Hollow Knight");
                ShowGameSoundtracks(profile, played, () => { }, 0);
                await shot("vacia", 1);
                MusicAlbumProposal record(string title, string artist, string[] songs) => new("", title, artist, "", "", MusicKind.Game,
                    [.. songs.Select((song, index) => new MusicTrackProposal($"https://www.youtube.com/watch?v=galeria{title.Length % 10}{index:000}", song, artist, 1, index + 1, 72_000 + index * 67_000 % 150_000))], null, null, null, null);
                string[] themes = ["Tema principal", "Menú", "Cruces olvidados", "Senda verde", "Ciudad de lágrimas", "Nido profundo", "Jefe final", "Salón blanco", "Créditos", "Tema extra"];
                long[] ids = [_database.Music.Import(record("Hollow Knight: banda sonora", "Artista de ejemplo", themes), MusicKind.Game), _database.Music.Import(record("Hollow Knight: temas extra", "Artista de ejemplo", themes[..4]), MusicKind.Game)];
                foreach (long id in ids)
                    _database.Music.LinkGame(played.Id, id);
                for (int index = 1; index <= 6; index++)
                    _database.Music.Import(record($"Álbum de ejemplo {index}", "Artista", themes[..(3 + index)]), MusicKind.Album);
                ShowGameSoundtracks(profile, played, () => { }, 0);
                await shot("album", 1);
                press("SoundtrackLinkExisting");
                await wait(0.5);
                FindChildrenIn<PrismCard>(front()).First(row => row.Name.ToString().StartsWith("SoundtrackLibraryAlbum", StringComparison.Ordinal)).EmitSignal(BaseButton.SignalName.Pressed);
                await shot("biblioteca", 0.8);
                CloseAllWindows();
                await wait(0.3);
                find("SoundtrackMove").EmitSignal(BaseButton.SignalName.Pressed);
                await shot("mover", 1);
                CloseAllWindows();
                await wait(0.3);
                var tube = new SmokeYouTube("", Image.CreateEmpty(8, 8, false, Image.Format.Rgb8).SavePngToBuffer());
                YouTubeBackendOverride = tube;
                SoundtrackSearchOverride = new SoundtrackSearch([new YouTubeSoundtrackProvider(tube)]);
                find("SoundtrackSearchOpen").EmitSignal(BaseButton.SignalName.Pressed);
                await wait(1);
                press("SoundtrackResult0");
                await shot("buscar", 1);
                CloseAllWindows();
                (YouTubeBackendOverride, SoundtrackSearchOverride) = (null, null);
                break;
            case "musica":
                ShowMusic(profile, () => ShowGrid(profile));
                await shot("vacia", 1);
                string audio = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Musica")).FullName;
                var colours = new[] { ("2B5C8A", "F2B84B"), ("7A2E3B", "F0E2C8"), ("1F6F54", "D9F26B"), ("40307A", "FF8FB1"), ("8A5A2B", "FBE3A2"), ("20333A", "7FE0E8"), ("5C1F5E", "FFD36E"), ("30353F", "C8D2E0"), ("9A3412", "FFE3C2") };
                var made = new List<long>();
                for (int index = 0; index < colours.Length; index++)
                {
                    string cover = Path.Combine(audio, $"portada-{index}.png");
                    using (var art = Image.CreateEmpty(480, 480, false, Image.Format.Rgba8))
                    {
                        art.Fill(new Color("#" + colours[index].Item1));
                        for (int y = 0; y < 480; y++)
                            for (int x = 0; x < 480; x++)
                                if ((x - 240) * (x - 240) + (y - 240) * (y - 240) < 26000 || (x + y * (index + 1) / 3) % 96 < 10)
                                    art.SetPixel(x, y, new Color("#" + colours[index].Item2));
                        art.SavePng(cover);
                    }
                    var songsOf = Enumerable.Range(1, 9 + index).Select(at => new MusicTrackProposal(index % 3 == 1 ? YouTubeLinks.TrackPath($"GALERIA{index:00}{at:00}") : Path.Combine(audio, $"{index}-{at}.flac"),
                        $"Canción de ejemplo {at}", index == 2 ? $"Invitado {at}" : "", 1, at, 150000 + at * 17000)).ToArray();
                    var type = index switch { 0 or 3 or 6 => MusicKind.Game, 7 => MusicKind.Movie, _ => MusicKind.Album };
                    long id = _database.Music.Import(new MusicAlbumProposal(audio, $"Disco de ejemplo {index + 1}", "Grupo de prueba", (1998 + index).ToString(), "Electrónica", type, songsOf, cover, null, null, null), type);
                    if (type == MusicKind.Game)
                        _database.Music.SetGame(id, index == 6 ? "Saga de prueba" : $"Juego {index}", index == 6 ? "PlayStation 2" : "Windows");
                    made.Add(id);
                }
                long another = _database.Music.Import(new MusicAlbumProposal(audio, "Disco de ejemplo 7 (portátil)", "Grupo de prueba", "2005", "", MusicKind.Game,
                    [new MusicTrackProposal(Path.Combine(audio, "p-1.flac"), "Tema portátil", "", 1, 1, 91000)], null, null, null, null), MusicKind.Game);
                _database.Music.SetGame(another, "Saga de prueba", "Game Boy");
                foreach (string listName in new[] { "Para concentrarse", "Carreras" })
                    _database.Music.AddToPlaylist(_database.Music.CreatePlaylist(profile.Id, listName), [.. made.Take(4).Select(id => _database.Music.Tracks(id)[0].Id)]);
                _database.Music.SetFavoriteAlbum(profile.Id, made[1], true);
                _database.Music.SetFavoriteTrack(profile.Id, _database.Music.Tracks(made[2])[2].Id, true);
                ShowMusic(profile, () => ShowGrid(profile));
                await shot("escenario", 1.5);
                press("MusicViewList");
                await shot("lista", 1);
                press("MusicViewGrid");
                press("MusicPlaylists");
                await shot("playlists", 1);
                ShowMusic(profile, () => ShowGrid(profile), MusicTab.Albums, made[2]);
                await shot("album", 1.5);
                press("MusicMore");
                await shot("album-mas", 0.6);
                press("MusicMore");
                press("MusicTabInfo");
                await shot("album-informacion", 0.6);
                press("MusicTabArt");
                await shot("album-arte", 0.8);
                ShowMusic(profile, () => ShowGrid(profile), MusicTab.Soundtracks, made[6]);
                press("MusicTabVersions");
                await shot("album-versiones", 1);
                var opener = find("MusicPlay");
                foreach (var way in Enum.GetValues<MusicImportFrom>())
                {
                    ShowMusicImport(profile, opener, () => { }, (_, _) => { }, way);
                    await shot($"importar-{way.ToString().ToLowerInvariant()}", 0.8);
                    CloseAllWindows();
                }
                ShowMusicClassification(opener, [new MusicAlbumProposal(audio, "Disco nuevo", "Grupo de prueba", "", "", MusicKind.Album, [new MusicTrackProposal("a.flac", "Uno", "", 1, 1, 1000)], Path.Combine(audio, "portada-1.png"), null, null, null),
                    new MusicAlbumProposal(audio, "Película de prueba", "", "", "", MusicKind.Movie, [new MusicTrackProposal("b.flac", "Dos", "", 1, 1, 1000)], Path.Combine(audio, "portada-4.png"), null, null, null)], () => { });
                await shot("clasificar", 0.8);
                CloseAllWindows();
                foreach (var (picture, open) in new (string, Action)[]
                {
                    ("nueva-playlist", () => ShowPlaylistName(profile.Id, opener, null, _ => { })),
                    ("a-playlist", () => ShowAddToPlaylist(profile.Id, opener, [1, 2, 3], () => { })),
                    ("imagen-playlist", () => ShowPlaylistImage(profile.Id, opener, _database.Music.Playlists(profile.Id)[0], () => { })),
                    ("color", () => ShowVinylColor(_database.Music.Album(made[0])!, opener)),
                    ("cancion", () => ShowMusicTrackEditor(opener, _database.Music.Tracks(made[2])[0], () => { })),
                    ("editar-album", () => ShowMusicAlbumEditor(profile, opener, _database.Music.Album(made[0])!, () => { })),
                    ("preferencias", () => ShowMusicPreferences(profile.Id, opener)),
                    ("cola", () => ShowMusicQueue(opener)),
                    ("menu-rapido", () => ShowMusicQuickMenu(profile)),
                    ("quitar", () => ConfirmMusic(opener, "MusicDeleteConfirm", "¿Quitar «Disco de ejemplo 1» de la biblioteca? Los archivos no se borran.", () => { }))
                })
                {
                    open();
                    await shot(picture, 0.8);
                    CloseAllWindows();
                    await wait(0.2);
                }
                ShowSoundtrackGamePicker(profile, false, () => { }, _ => { });
                await shot("otra-obra", 0.8);
                ShowSoundtrackGamePicker(profile, true, () => { }, _ => { });
                await shot("juego", 1.5);
                break;
            case "musicapanel":
            {
                // The music as the user asked on 2026-12-24: the album with its moving bars, the options of a song, the text
                // taken out of the titles and the panel over the three interfaces.
                string folder = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Musica")).FullName;
                foreach (string song in new[] { "uno", "dos", "tres" })
                    File.WriteAllBytes(Path.Combine(folder, song + ".wav"), [.. "RIFF"u8, .. BitConverter.GetBytes(36 + 960000), .. "WAVEfmt "u8, .. BitConverter.GetBytes(16), 1, 0, 1, 0,
                        .. BitConverter.GetBytes(16000), .. BitConverter.GetBytes(32000), 2, 0, 16, 0, .. "data"u8, .. BitConverter.GetBytes(960000), .. new byte[960000]]);
                long album = _database.Music.Import(new MusicAlbumProposal(folder, "Banda sonora de prueba", "Grupo de prueba", "2003", "Electrónica", MusicKind.Game,
                    [.. new[] { "uno", "dos", "tres" }.Select((song, at) => new MusicTrackProposal(Path.Combine(folder, song + ".wav"), $"Tema {song} (OST)", "", 1, at + 1, 30000)),
                        .. Enumerable.Range(4, 16).Select(at => new MusicTrackProposal(Path.Combine(folder, "uno.wav"), $"Tema número {at}", "", 1, at, 30000))], null, null, null, null), MusicKind.Game);
                var scored = _database.Library.ListAll(profile.Id)[1];
                _database.Music.LinkGame(scored.Id, album);
                ShowGrid(profile);
                await wait(1);
                ShowGameSoundtracks(profile, scored, () => ShowGrid(profile));
                await wait(0.5);
                press("MusicPlay");
                await wait(0.8);
                var list = (Tree)FindChild("MusicTracks", true, false);
                list.GrabFocus();
                await shot("album-sonando", 0.6);
                _viewOptions?.Invoke(list);
                await shot("opciones-cancion", 0.5);
                _back?.Invoke();
                press("MusicMore");
                await shot("mas", 0.5);
                press("MusicEnqueue");
                await shot("aviso-cola", 0.6);
                await shot("aviso-cola-se-va", 7);
                ShowMusicStripText(find("MusicPlay"), _database.Music.Album(album)!, _ => { });
                await wait(0.4);
                var typed = (LineEdit)front().FindChild("MusicStripInput", true, false);
                typed.Text = "ost";
                typed.EmitSignal(LineEdit.SignalName.TextChanged, "ost");
                await shot("quitar-texto", 0.6);
                CloseAllWindows();
                foreach (var (name, open) in new (string, Action)[] { ("cuadricula", () => ShowGrid(profile)), ("librero", () => ShowShelf(profile)), ("xmb", () => ShowXmb(profile)) })
                {
                    open();
                    await wait(3);
                    OpenMusicControls(profile);
                    await shot($"panel-{name}", 1);
                    ((Button)GetTree().Root.FindChild("GridMusicTab1", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
                    await shot($"panel-{name}-cola", 0.6);
                    _gridMusicClose?.Invoke();
                    if (name == "xmb")
                    {
                        ShowToast("ResourceMusicToast", null, "Canción aplicada correctamente", "Prueba", "check");
                        await shot("xmb", 1);
                        ShowXmb(profile, XmbMusicKey);
                        await shot("xmb-sonando", 3);
                        ShowXmb(profile, XmbMusicKey, XmbNowPlayingItem);
                        await shot("xmb-sonando-elegida", 3);
                    }
                }
                _music.Stop();
                break;
            }
            case "estadisticas":
                ShowStatistics(profile);
                await shot("vacia", 1);
                var owned = _database.Library.ListAll(profile.Id).Take(9).ToArray();
                for (int index = 0; index < 60; index++)
                {
                    var when = DateTimeOffset.Now.AddHours(-3).AddDays(-index * 5.4);
                    long play = _database.Sessions.Begin(profile.Id, owned[index * index % owned.Length].Id, when);
                    if (index % 17 != 5)
                        _database.Sessions.Observe(play, new SessionObservation(when, when.AddMinutes(25 + index * 37 % 140)));
                    _database.Sessions.Close(play);
                }
                ShowStatistics(profile);
                await shot("tablero", 1.5);
                press("StatisticsAll");
                await shot("todos", 1);
                CloseAllWindows();
                break;
            case "inspeccion":
                var shown = _database.Library.ListAll(profile.Id).First(each => each.Source == GameSource.Rom);
                _database.Metadata.SaveDetails(shown.Id, new GameDetails(Developer: "Estudio de prueba", Publisher: "Editora de prueba", ReleaseYear: "2003", Genre: "Carreras",
                    Description: "Un texto de prueba que ocupa varias líneas para ver la descripción en el panel."));
                var near = _database.Library.ListAll(profile.Id).ToArray();
                ShowGrid(profile);
                await wait(1);
                _inspectionInfoShown = false;
                ShowInspection(profile, shown, null, siblings: near);
                await shot("caja", 2);
                press("InspectionInfoToggle");
                await shot("informacion", 1);
                press("InspectionInfoToggle");
                press("InspectionOpen");
                await shot("abierta", 2);
                press("InspectionMedia");
                await shot("disco", 2.5);
                press("InspectionPutBack");
                await wait(2);
                press("InspectionFormatButton");
                await shot("formato", 1);
                CloseAllWindows();
                CloseInspection();
                long vinyl = _database.Music.Import(new MusicAlbumProposal(files_(), "Disco de ejemplo", "Grupo de prueba", "2011", "Electrónica", MusicKind.Game,
                    [new MusicTrackProposal(Path.Combine(files_(), "1.flac"), "Canción", "", 1, 1, 180000)], front_(shown), null, null, null), MusicKind.Game);
                ShowVinylInspection(profile, _database.Music.Albums().First(each => each.Id == vinyl), null);
                await shot("vinilo", 2);
                press("InspectionMedia");
                await shot("vinilo-fuera", 2.5);
                CloseInspection();
                break;
                string files_() => _dataDirectory;
                string front_(GameEntry entry)
                {
                    string path = Path.Combine(_dataDirectory, "portada-vinilo.png");
                    using var image = DecodePresentationImage(_database.Resources.ReadPresentationImage(entry.Id, ResourceKind.FrontCover)!)!;
                    image.SavePng(path);
                    return path;
                }
            case "propias":
                foreach (string word in new[] { "celeste", "hades" })
                {
                    var saved = _database.Collections.GetGridPreferences(profile.Id);
                    _database.Collections.SaveGridPreferences(profile.Id, saved with { Appearance = saved.Appearance with { RecentSearches = [word, .. saved.Appearance.RecentSearches] } });
                }
                var lately = _database.Library.ListAll(profile.Id).Take(5).ToArray();
                foreach (var each in lately)
                    _database.Sessions.Close(_database.Sessions.Begin(profile.Id, each.Id, DateTimeOffset.Now.AddHours(-each.Id)));
                long tune = _database.Music.Import(new MusicAlbumProposal(_dataDirectory, "Cantos de Celeste", "Grupo de prueba", "2018", "", MusicKind.Album,
                    [new MusicTrackProposal(Path.Combine(_dataDirectory, "c.flac"), "Celeste al amanecer", "", 1, 1, 180000)], null, null, null, null), MusicKind.Album);
                foreach (var type in new[] { LauncherInterface.Shelf, LauncherInterface.Xmb })
                {
                    ShowInterfaceAt(profile, type, lately[1].Id);
                    await wait(5);
                    var over = FrontInterface()!;
                    ShowGlobalSearch(profile, over.Surface, type);
                    await shot($"{type}-buscar", 1.2);
                    CloseAllWindows();
                    ShowGlobalSearch(profile, over.Surface, type, "ce");
                    await shot($"{type}-resultados", 1.2);
                    CloseAllWindows();
                    if (type == LauncherInterface.Shelf)
                    {
                        ShowGameOptions(over, lately[1], over.Surface);
                        await shot($"{type}-opciones", 1);
                        press("GameOptionsSettings");
                        await shot($"{type}-ajustes", 1);
                        CloseAllWindows();
                        ShowVinylOptions(over, _database.Music.Album(tune)!, over.Surface, () => { }, () => { });
                        await shot($"{type}-vinilo", 1);
                        CloseAllWindows();
                    }
                    else
                    {
                        _viewOptions?.Invoke(over.Surface);
                        await shot($"{type}-opciones", 1);
                        press("XmbOptionGame");
                        await shot($"{type}-opciones-juego", 1);
                        _back?.Invoke();
                        _back?.Invoke();
                    }
                    ShowCollectionEditor(profile.Id, over.Surface, null, _ => { });
                    await shot($"{type}-coleccion", 1);
                    CloseAllWindows();
                }
                break;
            case "arreglos":
            {
                // What the user asked on 2026-12-24: the Grid's collections, the sharp game behind its options, the hints,
                // the side menu of each interface and the framed picture of the Shelf.
                var entries = _database.Library.ListAll(profile.Id);
                _database.UserCollections.Create(profile.Id, "Imprescindibles", new GameFilter { FavoritesOnly = true });
                _database.UserCollections.Create(profile.Id, "Todo lo de PlayStation 2", new GameFilter { Platforms = ["PlayStation 2"] });
                void Layout(GridDistribution layout, bool dark = false)
                {
                    var now = _database.Collections.GetGridPreferences(profile.Id);
                    _database.Collections.SaveGridPreferences(profile.Id, now with { Appearance = GridAppearance.Default with { Distribution = layout } });
                }
                foreach (var layout in Enum.GetValues<GridDistribution>())
                {
                    Layout(layout);
                    ShowGrid(profile, -1, entries[2].Id);
                    await shot($"cuadricula-{layout}", 2);
                }
                Layout(GridDistribution.Presentation);
                ShowGrid(profile, -1, entries[2].Id);
                await wait(1.5);
                press("GridCollectionButton");
                await shot("cuadricula-lista", 1);
                CloseAllWindows();
                ShowGameOptions(FrontInterface()!, entries[2], FrontInterface()!.Surface);
                await shot("cuadricula-opciones", 1);
                CloseAllWindows();
                _gridCustomize!(FrontInterface()!.Surface);
                await shot("cuadricula-editar", 1);
                CloseAllWindows();
                foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                {
                    ShowInterfaceAt(profile, type, entries[2].Id);
                    await shot($"{type}", 5);
                    if (type == LauncherInterface.Shelf)
                    {
                        ShowGameOptions(FrontInterface()!, entries[2], FrontInterface()!.Surface);
                        await shot("Shelf-opciones", 1);
                        CloseAllWindows();
                    }
                    ShowUniversalMenu(profile, FrontInterface()!.Surface);
                    await wait(0.8);
                    _menu!.Options[Math.Max(0, _menu.Options.Count - 3)].GrabFocus();
                    await shot($"{type}-menu", 0.8);
                    CloseUniversalMenu(instant: true);
                }
                var hung = game("Hollow Knight");
                string poster = Path.Combine(_dataDirectory, "cuadro.png");
                using (var picture = DecodePresentationImage(_database.Resources.ReadPresentationImage(hung.Id, ResourceKind.Background)!)!)
                    picture.SavePng(poster);
                _database.Shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, _database.GridMedia.Import(poster), 400, 0.7f, ShelfDecorationFinish.Framed, 1.5f,
                    ShelfDecorationPlace.Wall);
                ShowInterfaceAt(profile, LauncherInterface.Shelf, entries[2].Id);
                await shot("Shelf-cuadro", 5);
                foreach (var (key, name) in new[] { (Key.Q, "tele"), (Key.E, ""), (Key.E, "vinilos") })
                {
                    Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
                    Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
                    await wait(2.5);
                    if (name.Length > 0)
                        await shot($"Shelf-cuadro-{name}", 0.2);
                }
                // The empty library: the handheld's buttons in their place, and the bookcase close and lit as always.
                foreach (var entry in entries)
                    _library.Remove(entry.Id, false);
                Layout(GridDistribution.Handheld);
                ShowGrid(profile);
                await shot("vacia-portatil", 1.5);
                ShowInterfaceAt(profile, LauncherInterface.Shelf, 0);
                await shot("vacia-librero", 5);
                // A new user with no games: the tutorial with its samples in each interface, and the library after it.
                long fresh = _database.Profiles.CreateAndActivate("Nuevo", profile.Settings);
                var newcomer = _store.GetActiveProfile()!;
                foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                {
                    ShowInterfaceAt(newcomer, type, 0);
                    await shot($"tutorial-{type}", 5);
                }
                EndTutorial(completed: true);
                await shot("tutorial-despues", 2);
                if (_library.ListAll(fresh).Count > 0)
                    throw new InvalidOperationException("The samples of the tutorial stayed in the library.");
                break;
            }
            case "tutorial":
                foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                {
                    EndTutorial(completed: false);
                    _tutorialRequest = type;
                    ShowInterfaceAt(profile, type, game("Celeste").Id);
                    await shot($"{type}-bienvenida", 3);
                    StageTutorial(_tutorial!, TutorialStage.Steps);
                    _tutorial!.Moves = 1;
                    RefreshTutorial(_tutorial);
                    await shot($"{type}-1", 1);
                    SetInputKind(InputKind.Controller);
                    _tutorial.Index = type == LauncherInterface.Xmb ? 4 : 1;
                    RefreshTutorial(_tutorial);
                    await shot($"{type}-mando", 1);
                    StageTutorial(_tutorial, TutorialStage.Done);
                    await shot($"{type}-final", 0.8);
                    SetInputKind(InputKind.Keyboard);
                }
                EndTutorial(completed: true);
                break;
            case "manual":
                var read = game("Hollow Knight");
                string pages = Path.Combine(_dataDirectory, "manual-galeria.cbz");
                using (var zip = System.IO.Compression.ZipFile.Open(pages, System.IO.Compression.ZipArchiveMode.Create))
                    for (int index = 0; index < 28; index++)
                    {
                        using var entry = zip.CreateEntry($"p{index:00}.png").Open();
                        var sheet = Image.CreateEmpty(632, 1000, false, Image.Format.Rgb8);
                        sheet.Fill(Color.FromHsv(index / 28f, 0.35f, 0.9f));
                        for (int line = 0; line < 14; line++)
                            sheet.FillRect(new Rect2I(60, 120 + line * 56, 512 - line * 37 % 160, 14), new Color("#3a3350"));
                        entry.Write(sheet.SavePngToBuffer());
                    }
                _database.Resources.Import(read.Id, ResourceKind.Manual, pages);
                _database.Resources.SaveManualPage(profile.Id, read.Id, 5);
                ShowManual(profile.Id, read, null);
                await shot("leer", 2);
                press("ManualPages");
                await shot("paginas", 3);
                press("ManualResume");
                press("ManualZoom");
                await shot("ampliado", 1);
                CloseAllWindows();
                break;
            case "asistente":
                ShowProfileSelector();
                await shot("prisma", 0.8);
                ShowEditor(editing: profile, previous: profile, repeat: true);
                await wait(0.3);
                for (int page = 0; page < 4; page++)
                {
                    _wizardShowPage?.Invoke(page);
                    await shot($"paso-{page + 1}", 1.0);
                }
                _wizardShowPage?.Invoke(2);
                foreach (string part in new[] { "WizardResources", "WizardMetadata" })
                {
                    find(part).EmitSignal(BaseButton.SignalName.Pressed);
                    await shot(part[6..].ToLowerInvariant(), 1.0);
                }
                break;
        }
    }

    /// <summary>A made-up Steam folder with three games.</summary>
    private static void BuildGallerySteam(string folder)
    {
        string apps = Directory.CreateDirectory(Path.Combine(folder, "steamapps")).FullName;
        File.WriteAllText(Path.Combine(apps, "libraryfolders.vdf"), "\"libraryfolders\" {}");
        using var info = new BinaryWriter(File.Create(Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "appcache")).FullName, "appinfo.vdf")));
        info.Write(0x07564428U);
        info.Write(1U);
        byte[] body = [0, .. "appinfo\0"u8, 0, .. "common\0"u8, 1, .. "type\0game\0"u8, 8, 8, 8];
        foreach (var (id, title) in new[] { (10, "Balatro"), (20, "Celeste"), (30, "Portal 2") })
        {
            info.Write((uint)id);
            info.Write((uint)(60 + body.Length));
            info.Write(new byte[60]);
            info.Write(body);
            Directory.CreateDirectory(Path.Combine(apps, "common", title));
            File.WriteAllText(Path.Combine(apps, $"appmanifest_{id}.acf"), $"\"AppState\"\n{{\n\"appid\" \"{id}\"\n\"name\" \"{title}\"\n\"StateFlags\" \"4\"\n\"installdir\" \"{title}\"\n}}\n");
        }
        info.Write(0U);
    }

    /// <summary>The resource manager with synthetic providers: the art of the fixture games stands for the versions found.</summary>
    private async Task RunResourceGallery(LauncherProfile profile, Func<string, GameEntry> game, Func<string, double, Task> shot, Action<string> press, Func<string, Button> find)
    {
        var all = _database.Library.ListAll(profile.Id);
        var target = all.First(each => each.Source == GameSource.Rom);
        string At(GameEntry entry, ResourceKind kind)
        {
            string file = Path.Combine(_dataDirectory, $"gallery-{entry.Id}-{kind}.png");
            using var image = DecodePresentationImage(_database.Resources.ReadPresentationImage(entry.Id, kind)!)!;
            image.SavePng(file);
            return file;
        }
        string front = At(target, ResourceKind.FrontCover), hero = At(target, ResourceKind.Background);
        using (var spine = Image.LoadFromFile(front))
        {
            string file = Path.Combine(_dataDirectory, "gallery-spine.png");
            using var strip = spine.GetRegion(new Rect2I(spine.GetWidth() / 3, 0, Math.Max(3, (int)(spine.GetHeight() * 0.074f)), spine.GetHeight()));
            strip.SavePng(file);
            foreach (var entry in all)
                _database.Resources.Import(entry.Id, ResourceKind.Spine, file);
        }
        _database.Resources.Import(target.Id, ResourceKind.FullCover, hero);
        _database.Metadata.SaveDetails(target.Id, new GameDetails(Region: "Europe"));
        string[] regions = ["Germany", "Spain", "North America", "Europe", "Japan", "World", "France", "Italy", "United Kingdom", "Korea"];
        var covers = all.Select(entry => File.ReadAllBytes(At(entry, ResourceKind.FrontCover))).ToArray();
        ArtworkCandidate Found(string provider, int index, string region) => new(provider, $"Version {index}", new Uri($"https://images.launchbox-app.com/v{index}.png"),
            new Uri($"https://images.launchbox-app.com/v{index}.png"), 600 + index * 97, 900 + index * 131, "", new Uri("https://example.test/")) { Region = region, Variant = (ArtworkVariant)(1 + index % 4) };
        _artworkSearchOverride = (query, request) => request.Kind == ResourceKind.FullCover ? new ArtworkSearchResult([], [])
            : new ArtworkSearchResult([.. regions.Select((region, index) => Found(index == 5 ? "steamgriddb" : "launchbox", index, region))],
                [new("launchbox", ProviderOutcomeKind.Found, 9), new("steamgriddb", ProviderOutcomeKind.Found, 1), new("commons", ProviderOutcomeKind.Empty, 0), new("bing", ProviderOutcomeKind.Offline, 0)]);
        _artworkFetchOverride = (candidate, _) => (covers[Math.Abs(candidate.Title.GetHashCode()) % covers.Length], ".png");
        _artworkSetsOverride = _ => [.. new[] { "Spain", "North America", "Germany" }.Select((region, at) => new ArtworkSet("launchbox", region, "Sony Playstation 2",
            [(ResourceKind.FrontCover, 0, Found("launchbox", at, region)), (ResourceKind.BackCover, 0, Found("launchbox", at + 3, region)), (ResourceKind.Spine, 0, Found("launchbox", at + 6, region))]))];
        ShowGrid(profile, -1, target.Id);
        await shot("cuadricula", 3);
        ShowResourceManager(_interface!, profile, target, null);
        await shot("taller", 2);
        find("ResourceResult1").GrabFocus();
        await shot("version", 0.6);
        press("ResourceResult1");
        await shot("comparar", 1);
        press("ResourceUse");
        await shot("confirmar", 0.8);
        press("Cancel");
        press("ResourcePreviewBack");
        press("ResourceFiltersToggle");
        await shot("filtros", 0.8);
        press("ResourceFiltersDone");
        press("ResourceTools");
        await shot("mas", 0.8);
        press("ResourceToolEdit");
        await shot("editar", 1.2);
        press("Cancel");
        await shot("vuelta", 0.6);
        press("ResourceTools");
        await shot("mas2", 0.5);
        press("ResourceToolSplit");
        await shot("dividir", 1.2);
        press("Cancel");
        foreach (var (tab, name) in new[] { ("ResourceTabSets", "conjuntos"), ("ResourceTabFormat", "formato") })
        {
            press(tab);
            await shot(name, 1.2);
        }
        press(FindChildrenIn<Button>(_windowLayer.Active!).First(button => button.Text == T("Música", "Music") && button.Name.ToString().StartsWith("ResourceTab")).Name);
        await shot("musica", 1);
        CloseAllWindows();
        // With a song in use, and the tools of YouTube at hand: everything fits and the list marks it.
        YouTubeBackendOverride = new SmokeYouTube("", []);
        _database.Themes.Set(target.Id, "galeria0009", "Down by the River (versión con un título bastante largo para la ventana)", "YouTube", "Banda sonora original");
        ShowResourceManager(_interface!, profile, target, null);
        await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        press(FindChildrenIn<Button>(_windowLayer.Active!).First(button => button.Text == T("Música", "Music") && button.Name.ToString().StartsWith("ResourceTab")).Name);
        await shot("musica-en-uso", 1.2);
        CloseAllWindows();
        YouTubeBackendOverride = null;
        ShowArtworkRegion(null, new Button());
        await shot("region", 0.8);
        CloseAllWindows();
    }
}
