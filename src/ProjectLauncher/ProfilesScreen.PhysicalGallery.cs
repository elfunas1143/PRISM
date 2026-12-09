using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R4: the screenshots of the physical objects and the 3D inspection for visual review (scripts/PhysicalGallery.ps1).
/// Only in a throwaway data folder (build/physical-gallery-*): it builds a test library over the public store artwork
/// downloaded for the Grid gallery, gives each game the console whose case is shown, and photographs the inspection.
/// The titles are stand-ins for the shapes and colours of each case; nothing of the user's library is read.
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

            // Title (its artwork folder), the console and the facts that pick its case.
            var cases = new (string Title, string Platform, string Edition, GameDetails Details, bool Art)[]
            {
                ("God of War", "PlayStation 2", "", new GameDetails(Region: "Europe", Developer: "Santa Monica Studio", ReleaseYear: "2018"), true),
                ("Portal", "PlayStation", "", new GameDetails(Developer: "Valve", ReleaseYear: "2007"), true),
                ("The Witcher 3: Wild Hunt", "PlayStation", "", new GameDetails(DiscCount: "2", Developer: "CD PROJEKT RED", ReleaseYear: "2015"), true),
                ("Portal 2", "Xbox 360", "", new GameDetails(Developer: "Valve", ReleaseYear: "2011"), true),
                ("Celeste", "Wii", "", new GameDetails(Developer: "Maddy Makes Games", ReleaseYear: "2018", Genre: "Plataformas"), true),
                ("Hollow Knight", "Wii U", "", new GameDetails(Developer: "Team Cherry", ReleaseYear: "2017"), true),
                ("DARK SOULS III", "PlayStation 3", "", new GameDetails(Developer: "FromSoftware", ReleaseYear: "2016"), true),
                ("Marvel's Spider-Man Remastered", "PlayStation 4", "", new GameDetails(Developer: "Insomniac Games", ReleaseYear: "2018",
                    Publisher: "Sony Interactive Entertainment", Genre: "Acción y aventura", Players: "1",
                    Description: "Biblioteca de prueba de la galería R4: el arte es el promocional público de la tienda."), true),
                ("Red Dead Redemption 2", "Xbox One", "", new GameDetails(Developer: "Rockstar Games", ReleaseYear: "2018"), true),
                ("Cuphead", "GameCube", "", new GameDetails(Developer: "Studio MDHR", ReleaseYear: "2017"), true),
                ("Hades", "Nintendo Switch", "", new GameDetails(Developer: "Supergiant Games", ReleaseYear: "2020"), true),
                ("Stardew Valley", "Nintendo 3DS", "", new GameDetails(Developer: "ConcernedApe", ReleaseYear: "2016"), true),
                ("Dead Cells", "PSP", "", new GameDetails(Developer: "Motion Twin", ReleaseYear: "2018"), true),
                ("Slay the Spire", "PlayStation Vita", "", new GameDetails(Developer: "Mega Crit", ReleaseYear: "2019"), true),
                ("Terraria", "Nintendo 64", "", new GameDetails(Developer: "Re-Logic", ReleaseYear: "2011"), true),
                ("Half-Life 2", "Windows", "Big Box", new GameDetails(Developer: "Valve", ReleaseYear: "2004"), false),
                ("ELDEN RING", "PlayStation 5", "SteelBook", new GameDetails(Developer: "FromSoftware", ReleaseYear: "2022"), true),
                ("Balatro", "Nintendo Switch", "", new GameDetails(Developer: "LocalThunk", ReleaseYear: "2024"), true)
            };
            var folders = Directory.GetDirectories(art).ToDictionary(folder => File.ReadAllText(Path.Combine(folder, "title.txt")).Trim(), folder => folder);
            string roms = Directory.CreateDirectory(Path.Combine(_dataDirectory, "physical-gallery-games")).FullName;
            var imports = cases.Select((item, index) =>
            {
                string file = Path.Combine(roms, $"{index:D2}.game");
                File.WriteAllBytes(file, [1]);
                return new GameImport(GameSource.Rom, file, item.Platform, Edition: item.Edition, Title: item.Title);
            }).ToList();
            _database.Library.ImportMany(imports);
            var ids = _database.Library.ListAll(profile.Id).ToDictionary(game => game.Title, game => game.Id);
            foreach (var item in cases)
            {
                long id = ids[item.Title];
                _database.Metadata.SaveDetails(id, item.Details);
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
            _database.Resources.Import(ids["Celeste"], ResourceKind.Manual, manualFile);
            GD.Print($"Physical gallery: {cases.Length} games ready.");

            async Task Settle(double seconds = 1.6)
            {
                for (int frame = 0; frame < 20; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < seconds)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            async Task Shot(string name, double seconds = 1.6)
            {
                await Settle(seconds);
                using var image = GetViewport().GetTexture().GetImage();
                image.SaveJpg(Path.Combine(output, name + ".jpg"), 0.9f);
                GD.Print($"Physical gallery: {name}.");
            }
            GameEntry Game(string title) => _database.Library.ListAll(profile.Id).Single(game => game.Id == ids[title]);
            Node3D Part(string name) => FindChildrenIn<Node3D>(_inspection!).First(node => node.Name == name);
            void Press(string name) => FindChildrenIn<Button>(_inspection!).Single(button => button.Name == name).EmitSignal(Button.SignalName.Pressed);
            async Task Inspect(string title, bool info, float yaw = -28, float pitch = 8)
            {
                CloseAllWindows();
                CloseInspection();
                ShowGrid(profile, -1, ids[title]);
                await Settle(0.8);
                ShowInspection(profile, Game(title), null);
                if (_inspectionInfoShown != info)
                    Press("InspectionInfoToggle");
                await Settle(0.7);
                Part("InspectionTurntable").RotationDegrees = new Vector3(pitch, yaw, 0);
            }

            // 1–2: the PAL PlayStation 2 case closed with its information, then open with the disc out.
            await Inspect("God of War", info: true);
            await Shot("r4-01-ps2-pal-case-info");
            await Inspect("God of War", info: false, yaw: -18, pitch: 12);
            Press("InspectionOpen");
            await Settle(0.8);
            Press("InspectionMedia");
            await Shot("r4-02-ps2-open-disc-out");
            // 3–4: PlayStation jewel cases, single and multi-disc open.
            await Inspect("Portal", info: false);
            await Shot("r4-03-ps1-jewel-case");
            await Inspect("The Witcher 3: Wild Hunt", info: false, yaw: -10, pitch: 14);
            Press("InspectionOpen");
            await Shot("r4-04-ps1-multi-disc-open");
            // 5–10: the colour of each console on the shared formats.
            await Inspect("Portal 2", info: false);
            await Shot("r4-05-xbox-360-case");
            await Inspect("Celeste", info: false);
            await Shot("r4-06-wii-case");
            await Inspect("Hollow Knight", info: false);
            await Shot("r4-07-wii-u-case");
            await Inspect("DARK SOULS III", info: false);
            await Shot("r4-08-ps3-case");
            await Inspect("Marvel's Spider-Man Remastered", info: true);
            await Shot("r4-09-ps4-case-info");
            await Inspect("Red Dead Redemption 2", info: false, yaw: 150, pitch: 6);
            await Shot("r4-10-xbox-one-case-back");
            // 11–16: cases with smaller media, open.
            await Inspect("Cuphead", info: false, yaw: -12, pitch: 16);
            Press("InspectionOpen");
            await Shot("r4-11-gamecube-open");
            await Inspect("Hades", info: false, yaw: -12, pitch: 14);
            Press("InspectionOpen");
            await Settle(0.8);
            Press("InspectionMedia");
            await Shot("r4-12-switch-cartridge-out");
            await Inspect("Stardew Valley", info: false, yaw: -12, pitch: 14);
            Press("InspectionOpen");
            await Shot("r4-13-3ds-open");
            await Inspect("Dead Cells", info: false, yaw: -12, pitch: 12);
            Press("InspectionOpen");
            await Settle(0.8);
            Press("InspectionMedia");
            await Shot("r4-14-psp-umd-out");
            await Inspect("Slay the Spire", info: false);
            await Shot("r4-15-vita-case");
            await Inspect("Terraria", info: false, yaw: -24, pitch: 18);
            Press("InspectionOpen");
            await Shot("r4-16-n64-box-open");
            // 17: no artwork at all: the provisional cover with the name.
            await Inspect("Half-Life 2", info: true);
            await Shot("r4-17-pc-big-box-placeholder");
            await Inspect("ELDEN RING", info: false);
            await Shot("r4-18-steelbook");
            // 19–20: the manual out of the case, then read as a booklet.
            await Inspect("Celeste", info: false, yaw: -8, pitch: 10);
            Press("InspectionOpen");
            await Settle(0.8);
            Press("InspectionMedia");
            await Settle(0.6);
            Press("InspectionMedia");
            await Shot("r4-19-manual-out");
            ShowManual(profile.Id, Game("Celeste"), null);
            await Settle(0.6);
            if (AllPopups().LastOrDefault(panel => panel.Name == "ManualReader" && panel.Visible) is { } reader)
                FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualNext").EmitSignal(Button.SignalName.Pressed);
            await Shot("r4-20-manual-booklet");
            CloseAllWindows();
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
