using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R4 and R4.1: the screenshots of the physical objects and the 3D inspection for visual review (scripts/PhysicalGallery.ps1).
/// Only in a throwaway data folder (build/physical-gallery-*): it builds a test library over the public store artwork
/// downloaded for the Grid gallery, gives each game the console whose case is shown, and photographs the inspection.
/// Games are on their real console where the artwork allows (R4.1); nothing of the user's library is read.
/// </summary>
public partial class ProfilesScreen
{
    private async Task RunPhysicalGallery(string art, string output)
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

            // Each shot: a name, the title (its artwork folder), the console and the facts that pick its case, or a case chosen
            // by hand. Games are on their real console wherever the downloaded artwork allows; the rest are marked stand-ins.
            var cases = new (string Key, string Title, string Platform, string Edition, GameDetails Details, bool Art, string? Format)[]
            {
                ("ps1", "Portal", "PlayStation", "", new GameDetails(Developer: "Valve", ReleaseYear: "2007"), true, null),
                ("ps1-multi", "The Witcher 3: Wild Hunt", "PlayStation", "", new GameDetails(DiscCount: "4", Developer: "CD PROJEKT RED", ReleaseYear: "2015"), true, null),
                ("ps1-pal", "Outer Wilds", "PlayStation", "", new GameDetails(Region: "Europe", DiscCount: "2", Developer: "Mobius Digital", ReleaseYear: "2019"), true, null),
                ("ps1-longbox", "Valheim", "PlayStation", "Longbox", new GameDetails(Developer: "Iron Gate", ReleaseYear: "2021"), true, null),
                ("ps2", "God of War", "PlayStation 2", "", new GameDetails(Region: "Europe", Developer: "Santa Monica Studio", ReleaseYear: "2005"), true, null),
                ("xbox", "Half-Life 2", "Xbox", "", new GameDetails(Developer: "Valve", ReleaseYear: "2005"), true, null),
                ("xbox360", "Portal 2", "Xbox 360", "", new GameDetails(Developer: "Valve", ReleaseYear: "2011"), true, null),
                ("wii", "Celeste", "Wii", "", new GameDetails(Developer: "Maddy Makes Games", ReleaseYear: "2018", Genre: "Plataformas"), true, null),
                ("wiiu", "Terraria", "Wii U", "", new GameDetails(Developer: "Re-Logic", ReleaseYear: "2016"), true, null),
                ("gamecube", "Resident Evil 4", "GameCube", "", new GameDetails(DiscCount: "2", Developer: "Capcom", ReleaseYear: "2005"), true, null),
                ("gamecube-jp", "Sekiro: Shadows Die Twice", "GameCube", "", new GameDetails(Region: "Japan", Developer: "FromSoftware", ReleaseYear: "2019"), true, null),
                ("ps3", "Portal", "PlayStation 3", "", new GameDetails(Developer: "Valve", ReleaseYear: "2007"), true, null),
                ("ps4", "Marvel's Spider-Man Remastered", "PlayStation 4", "", new GameDetails(Developer: "Insomniac Games", ReleaseYear: "2018",
                    Publisher: "Sony Interactive Entertainment", Genre: "Acción y aventura", Players: "1",
                    Description: "Biblioteca de prueba de la galería R4.1: el arte es el promocional público de la tienda."), true, null),
                ("xboxone", "Red Dead Redemption 2", "Xbox One", "", new GameDetails(DiscCount: "2", Developer: "Rockstar Games", ReleaseYear: "2018"), true, null),
                ("ds", "Vampire Survivors", "Nintendo DS", "", new GameDetails(Developer: "poncle", ReleaseYear: "2022"), true, null),
                ("ds-eu", "DAVE THE DIVER", "Nintendo DS", "", new GameDetails(Region: "Europe", Developer: "MINTROCKET", ReleaseYear: "2023"), true, null),
                ("3ds", "Terraria", "Nintendo 3DS", "", new GameDetails(Developer: "Re-Logic", ReleaseYear: "2016"), true, null),
                ("switch", "Hades", "Nintendo Switch", "", new GameDetails(Developer: "Supergiant Games", ReleaseYear: "2020"), true, null),
                ("switch-steelbook", "Hollow Knight", "Nintendo Switch", "SteelBook", new GameDetails(Developer: "Team Cherry", ReleaseYear: "2018"), true, null),
                ("psp", "Dead Cells", "PSP", "", new GameDetails(Developer: "Motion Twin", ReleaseYear: "2018"), true, null),
                ("vita", "Stardew Valley", "PlayStation Vita", "", new GameDetails(Developer: "ConcernedApe", ReleaseYear: "2018"), true, null),
                ("steelbook", "ELDEN RING", "PlayStation 5", "SteelBook", new GameDetails(Developer: "FromSoftware", ReleaseYear: "2022"), true, null),
                ("n64", "Cuphead", "Nintendo 64", "", new GameDetails(Developer: "Studio MDHR", ReleaseYear: "2017"), true, null),
                ("pc-bigbox", "Half-Life 2", "Windows", "Big Box", new GameDetails(Developer: "Valve", ReleaseYear: "2004"), false, null),
                ("code-card", "Balatro", "Windows", "", new GameDetails(Developer: "LocalThunk", ReleaseYear: "2024", Genre: "Cartas",
                    Description: "Folleto digital para un juego sin copia física."), true, PhysicalFormats.CodeCardKey),
                ("virtual-case", "Deep Rock Galactic", "Amiga", "", new GameDetails(Developer: "Ghost Ship Games", ReleaseYear: "2020"), true, PhysicalFormats.VirtualCaseKey)
            };
            var folders = Directory.GetDirectories(art).ToDictionary(folder => File.ReadAllText(Path.Combine(folder, "title.txt")).Trim(), folder => folder);
            string roms = Directory.CreateDirectory(Path.Combine(_dataDirectory, "physical-gallery-games")).FullName;
            var files = cases.ToDictionary(item => item.Key, item => Path.Combine(roms, item.Key + ".game"));
            foreach (string file in files.Values)
                File.WriteAllBytes(file, [1]);
            _database.Library.ImportMany(cases.Select(item => new GameImport(GameSource.Rom, files[item.Key], item.Platform, Edition: item.Edition, Title: item.Title)).ToList());
            var byLocation = _database.Library.ListAll(profile.Id).ToDictionary(game => Path.GetFullPath(game.Location), game => game.Id, StringComparer.OrdinalIgnoreCase);
            var ids = cases.ToDictionary(item => item.Key, item => byLocation[Path.GetFullPath(files[item.Key])]);
            foreach (var item in cases)
            {
                long id = ids[item.Key];
                _database.Metadata.SaveDetails(id, item.Details);
                if (item.Format is { } chosen)
                    _database.PhysicalFormats.Choose(id, chosen);
                if (!item.Art || !folders.TryGetValue(item.Title, out var folder))
                    continue;
                ImportArt(id, folder);
                // The disc and the cartridge label take the game's background, cut to their shape.
                if (File.Exists(Path.Combine(folder, "hero.jpg")))
                    _database.Resources.Import(id, ResourceKind.Disc, Path.Combine(folder, "hero.jpg"));
            }
            // A manual for one game: covers of the test library stand in for its pages.
            string manualFile = Path.Combine(_dataDirectory, "physical-gallery-manual.cbz");
            using (var zip = System.IO.Compression.ZipFile.Open(manualFile, System.IO.Compression.ZipArchiveMode.Create))
            {
                int page = 1;
                foreach (string title in new[] { "Celeste", "Hades", "Hollow Knight", "Dead Cells", "Stardew Valley" })
                {
                    if (!folders.TryGetValue(title, out var folder) || !File.Exists(Path.Combine(folder, "capsule.jpg")))
                        continue;
                    using var entry = zip.CreateEntry($"page{page++:D2}.jpg").Open();
                    entry.Write(File.ReadAllBytes(Path.Combine(folder, "capsule.jpg")));
                }
            }
            _database.Resources.Import(ids["wii"], ResourceKind.Manual, manualFile);
            GD.Print($"Physical gallery: {cases.Length} games ready.");

            async Task Settle(double seconds = 1.6)
            {
                for (int frame = 0; frame < 20; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < seconds)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            int shot = 0;
            async Task Shot(string name, double seconds = 1.6)
            {
                await Settle(seconds);
                using var image = GetViewport().GetTexture().GetImage();
                image.SaveJpg(Path.Combine(output, $"r41-{++shot:D2}-{name}.jpg"), 0.88f);
                GD.Print($"Physical gallery: {name}.");
            }
            GameEntry Game(string key) => _database.Library.ListAll(profile.Id).Single(game => game.Id == ids[key]);
            Node3D Part(string name) => FindChildrenIn<Node3D>(_inspection!).First(node => node.Name == name);
            void Press(string name) => FindChildrenIn<Button>(_inspection!).Single(button => button.Name == name).EmitSignal(Button.SignalName.Pressed);
            async Task Inspect(string key, bool info = false, float yaw = -28, float pitch = 8)
            {
                CloseAllWindows();
                CloseInspection();
                ShowGrid(profile, -1, ids[key]);
                await Settle(0.8);
                ShowInspection(profile, Game(key), null);
                if (_inspectionInfoShown != info)
                    Press("InspectionInfoToggle");
                await Settle(0.7);
                Part("InspectionTurntable").RotationDegrees = new Vector3(pitch, yaw, 0);
            }
            // Every case closed, then open (yaw −14°, looking down 14° more); some with what they hold taken out.
            async Task Closed(string key, string name, bool info = false, float yaw = -28, float pitch = 8)
            {
                await Inspect(key, info, yaw, pitch);
                await Shot(name + "-closed");
            }
            async Task Opened(string key, string name, int takeOut = 0, float yaw = -14, float pitch = 14)
            {
                await Inspect(key, false, yaw, pitch);
                Press("InspectionOpen");
                await Shot(name + "-open");
                for (int item = 1; item <= takeOut; item++)
                {
                    await Settle(0.3);
                    Press("InspectionMedia");
                    await Shot(name + (item == 1 ? "-out" : $"-out-{item}"));
                }
            }

            await Closed("ps1", "ps1-jewel");
            await Opened("ps1", "ps1-jewel");
            await Closed("ps1-multi", "ps1-multi-disc", yaw: -40);
            await Opened("ps1-multi", "ps1-multi-disc", takeOut: 2, yaw: -6, pitch: 22);
            await Closed("ps1-pal", "ps1-pal");
            await Opened("ps1-pal", "ps1-pal", yaw: -6, pitch: 22);
            await Closed("ps1-longbox", "ps1-longbox");
            await Opened("ps1-longbox", "ps1-longbox");
            await Closed("ps2", "ps2-pal", info: true);
            await Opened("ps2", "ps2-pal", takeOut: 1);
            await Closed("xbox", "xbox");
            await Closed("xbox360", "xbox-360");
            await Opened("xbox360", "xbox-360");
            await Closed("wii", "wii");
            await Opened("wii", "wii");
            await Closed("wiiu", "wii-u");
            await Opened("wiiu", "wii-u");
            await Closed("gamecube", "gamecube");
            await Opened("gamecube", "gamecube", takeOut: 2, yaw: -6, pitch: 20);
            await Closed("gamecube-jp", "gamecube-jp");
            await Opened("gamecube-jp", "gamecube-jp");
            await Closed("ps3", "ps3");
            await Opened("ps3", "ps3");
            await Closed("ps4", "ps4", info: true);
            await Opened("ps4", "ps4", takeOut: 1);
            await Closed("xboxone", "xbox-one-back", yaw: 150, pitch: 6);
            await Opened("xboxone", "xbox-one", yaw: -6, pitch: 20);
            await Closed("ds", "ds");
            await Opened("ds", "ds", takeOut: 1);
            await Closed("ds-eu", "ds-eu");
            await Opened("ds-eu", "ds-eu");
            await Closed("3ds", "3ds");
            await Opened("3ds", "3ds", takeOut: 1);
            await Closed("switch", "switch");
            await Opened("switch", "switch", takeOut: 1);
            await Closed("switch-steelbook", "switch-steelbook");
            await Opened("switch-steelbook", "switch-steelbook");
            await Closed("psp", "psp");
            await Opened("psp", "psp", takeOut: 1);
            await Closed("vita", "vita");
            await Opened("vita", "vita", takeOut: 1);
            await Closed("steelbook", "steelbook");
            await Opened("steelbook", "steelbook");
            await Closed("n64", "n64-box", yaw: -24, pitch: 12);
            await Opened("n64", "n64-box", takeOut: 1, yaw: -24, pitch: 18);
            await Closed("pc-bigbox", "pc-big-box-placeholder", info: true);
            await Opened("pc-bigbox", "pc-big-box", yaw: -24, pitch: 18);
            await Closed("code-card", "digital-booklet");
            await Closed("code-card", "digital-booklet-back", yaw: 160);
            await Closed("virtual-case", "virtual-case");
            await Opened("virtual-case", "virtual-case");
            // The manual: out of the case, its edge with the staples, then read as a booklet.
            await Inspect("wii", false, yaw: -8, pitch: 10);
            Press("InspectionOpen");
            await Settle(0.8);
            Press("InspectionMedia");
            await Settle(0.6);
            Press("InspectionMedia");
            await Shot("manual-out");
            Part("Manual").RotationDegrees = new Vector3(8, -62, 0);
            await Shot("manual-edge", 0.6);
            ShowManual(profile.Id, Game("wii"), null);
            await Settle(0.6);
            if (AllPopups().LastOrDefault(panel => panel.Name == "ManualReader" && panel.Visible) is { } reader)
                FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualNext").EmitSignal(Button.SignalName.Pressed);
            await Shot("manual-booklet");
            CloseAllWindows();
            CloseInspection();

            // P-R4-01: what the floor reflection costs the GPU, measured on the inspection's own viewport.
            await Inspect("ps4", false);
            await Settle(0.6);
            var view = FindChildrenIn<SubViewport>(_inspection!).Single();
            var probe = FindChildrenIn<ReflectionProbe>(_inspection!).Single();
            RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
            async Task<double> Measure()
            {
                await Settle(0.4);
                double total = 0;
                for (int frame = 0; frame < 180; frame++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    total += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view.GetViewportRid());
                }
                return total / 180;
            }
            double withProbe = await Measure();
            probe.Visible = false;
            double without = await Measure();
            GD.Print($"Physical gallery: inspection GPU {withProbe:0.000} ms with the floor reflection, {without:0.000} ms without.");
            CloseInspection();

            GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
