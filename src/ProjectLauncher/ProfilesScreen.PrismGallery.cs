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
            var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb, LauncherInterface.Grid) with { Display = display };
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
            Button Find(string name) => (_windowLayer.Active is { } front ? FindChildrenIn<Button>(front) : FindChildrenIn<Button>(_interfaceBrowser!)).First(button => button.Name == name);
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
            foreach (var (name, avatar) in new[] { ("Alex", ""), ("Dani", "controller"), ("Funas", "music"), ("Invitado", "") })
            {
                long id = _database.Profiles.CreateAndActivate(name, settings);
                if (avatar.Length > 0)
                    _database.Profiles.SetAvatar(id, new ProfileAvatar(avatar, null));
                foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                    _store.CompleteTutorial(id, type);
            }
            _database.Profiles.Activate(_store.ListProfiles().Single(each => each.Name == "Funas").Id);
            var profile = _store.GetActiveProfile()!;
            _language = LauncherLanguage.Spanish;
            ApplyAppearance(profile.Settings.Display);

            // Games with the public art of each one.
            string files = Directory.CreateDirectory(Path.Combine(_dataDirectory, "prism-games")).FullName;
            var games = new List<(string File, string Title, string Art, bool Rom)>();
            foreach (string folder in Directory.GetDirectories(art).Where(each => File.Exists(Path.Combine(each, "title.txt"))))
            {
                string title = File.ReadAllText(Path.Combine(folder, "title.txt")).Trim();
                bool rom = games.Count % 3 == 1;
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
                ShowGameSoundtracks(profile, played, () => { });
                await shot("vacia", 1);
                MusicAlbumProposal record(string title, string artist, string[] songs) => new("", title, artist, "", "", MusicKind.Game,
                    [.. songs.Select((song, index) => new MusicTrackProposal($"https://www.youtube.com/watch?v=galeria{title.Length % 10}{index:000}", song, artist, 1, index + 1, 72_000 + index * 67_000 % 150_000))], null, null, null, null);
                string[] themes = ["Tema principal", "Menú", "Cruces olvidados", "Senda verde", "Ciudad de lágrimas", "Nido profundo", "Jefe final", "Salón blanco", "Créditos", "Tema extra"];
                long[] ids = [_database.Music.Import(record("Hollow Knight: banda sonora", "Artista de ejemplo", themes), MusicKind.Game), _database.Music.Import(record("Hollow Knight: temas extra", "Artista de ejemplo", themes[..4]), MusicKind.Game)];
                foreach (long id in ids)
                    _database.Music.LinkGame(played.Id, id);
                for (int index = 1; index <= 6; index++)
                    _database.Music.Import(record($"Álbum de ejemplo {index}", "Artista", themes[..(3 + index)]), MusicKind.Album);
                ShowGameSoundtracks(profile, played, () => { });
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
}
