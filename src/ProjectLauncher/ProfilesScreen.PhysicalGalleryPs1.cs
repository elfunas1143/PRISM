using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R4.2: the screenshots of the PlayStation models (scripts/PhysicalGallery.ps1 -Set ps1). One test game in the three
/// formats, every surface generated from the public artwork of a single game (Hades) and stamped as a test resource, so
/// no demonstration mixes images of different games. Only in a throwaway data folder, as the general gallery.
/// </summary>
public partial class ProfilesScreen
{
    private const string Ps1GalleryArt = "Hades";

    private async Task RunPs1Gallery(string art, string output)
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

            string folder = Directory.GetDirectories(art).Single(path => File.ReadAllText(Path.Combine(path, "title.txt")).Trim() == Ps1GalleryArt);
            Image Source(string file) => Image.LoadFromFile(Path.Combine(folder, file));
            using var capsule = Source("capsule.jpg");
            using var hero = Source("hero.jpg");
            using var header = Source("header.jpg");
            using var logo = Source("logo.png");
            string generated = Directory.CreateDirectory(Path.Combine(_dataDirectory, "ps1-test-art")).FullName;
            const string Stamp = "RECURSO DE PRUEBA · Project Launcher";

            // Each surface is laid out with controls and rendered once, then saved as the game's artwork.
            async Task<string> Compose(string name, Vector2I size, Action<Control> build, bool spine = false)
            {
                var view = new SubViewport { Size = size, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
                AddChild(view);
                var root = new Panel { Size = size };
                using (var fill = new StyleBoxFlat { BgColor = new Color("101114") })
                    root.AddThemeStyleboxOverride("panel", fill);
                view.AddChild(root);
                build(root);
                for (int frame = 0; frame < 4; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = view.GetTexture().GetImage();
                if (spine)
                    image.Rotate90(ClockDirection.Clockwise);
                string path = Path.Combine(generated, name + ".png");
                image.SavePng(path);
                view.QueueFree();
                return path;
            }
            TextureRect Picture(Control parent, Image image, Rect2 area, bool cover = true)
            {
                // A covered picture overflows its rectangle: a clipping frame keeps it inside.
                var frame = new Control { Position = area.Position, Size = area.Size, ClipContents = true };
                parent.AddChild(frame);
                var rect = new TextureRect
                {
                    Texture = ImageTexture.CreateFromImage(image), Size = area.Size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = cover ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered
                };
                frame.AddChild(rect);
                return rect;
            }
            Label Text(Control parent, string text, Rect2 area, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Center)
            {
                var label = new Label
                {
                    Text = text, Position = area.Position, Size = area.Size, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                label.AddThemeFontSizeOverride("font_size", size);
                label.AddThemeColorOverride("font_color", color);
                parent.AddChild(label);
                return label;
            }
            void Band(Control parent, Rect2 area, Color color)
            {
                var band = new ColorRect { Color = color, Position = area.Position, Size = area.Size };
                parent.AddChild(band);
            }
            // The front: the game's capsule art under a black PlayStation band, with the test stamp at the foot.
            async Task<string> Front(string name, Vector2I size) => await Compose(name, size, root =>
            {
                Picture(root, capsule, new Rect2(0, 0, size.X, size.Y));
                Band(root, new Rect2(0, 0, size.X, size.Y * 0.09f), new Color("0b0b0d"));
                Text(root, "PlayStation", new Rect2(24, 0, size.X - 48, size.Y * 0.09f), (int)(size.Y * 0.045f), Colors.White, HorizontalAlignment.Left);
                Band(root, new Rect2(0, size.Y * 0.94f, size.X, size.Y * 0.06f), new Color(0, 0, 0, 0.75f));
                Text(root, Stamp, new Rect2(0, size.Y * 0.94f, size.X, size.Y * 0.06f), (int)(size.Y * 0.026f), new Color("ffd25a"));
            });
            async Task<string> Back(string name, Vector2I size) => await Compose(name, size, root =>
            {
                Picture(root, hero, new Rect2(0, 0, size.X, size.Y * 0.5f));
                Picture(root, header, new Rect2(size.X * 0.06f, size.Y * 0.54f, size.X * 0.42f, size.Y * 0.2f));
                Picture(root, logo, new Rect2(size.X * 0.54f, size.Y * 0.54f, size.X * 0.4f, size.Y * 0.2f), cover: false);
                Text(root, "Contraportada de prueba generada con el arte público de Hades (Supergiant Games). No es la carátula real del juego.",
                    new Rect2(size.X * 0.06f, size.Y * 0.76f, size.X * 0.88f, size.Y * 0.12f), (int)(size.Y * 0.03f), new Color("dfe3ea"));
                Band(root, new Rect2(0, size.Y * 0.9f, size.X, size.Y * 0.1f), new Color("0b0b0d"));
                Text(root, Stamp, new Rect2(0, size.Y * 0.9f, size.X, size.Y * 0.1f), (int)(size.Y * 0.032f), new Color("ffd25a"));
            });
            async Task<string> Spine(string name, Vector2I size) => await Compose(name, size, root =>
            {
                Band(root, new Rect2(0, 0, size.Y * 2.2f, size.Y), new Color("0b0b0d"));
                Text(root, "PS", new Rect2(0, 0, size.Y * 2.2f, size.Y), (int)(size.Y * 0.6f), Colors.White);
                Picture(root, logo, new Rect2(size.Y * 2.6f, size.Y * 0.1f, size.X * 0.42f, size.Y * 0.8f), cover: false);
                Text(root, "PRUEBA", new Rect2(size.X * 0.78f, 0, size.X * 0.2f, size.Y), (int)(size.Y * 0.42f), new Color("ffd25a"));
            }, spine: true);

            string jewelFront = await Front("jewel-front", new Vector2I(1024, 1024));
            string longFront = await Front("longbox-front", new Vector2I(1000, 1428));
            string jewelBack = await Back("jewel-back", new Vector2I(1376, 1180));
            string longBack = await Back("longbox-back", new Vector2I(1000, 1428));
            string jewelSpine = await Spine("jewel-spine", new Vector2I(1200, 80));
            string longSpine = await Spine("longbox-spine", new Vector2I(1200, 120));
            string disc = await Compose("disc", new Vector2I(1024, 1024), root =>
            {
                Picture(root, hero, new Rect2(0, 0, 1024, 1024));
                Picture(root, logo, new Rect2(212, 90, 600, 260), cover: false);
                Text(root, "DISCO DE PRUEBA", new Rect2(0, 700, 1024, 80), 44, Colors.White);
                Text(root, Stamp, new Rect2(0, 790, 1024, 60), 26, new Color("ffd25a"));
            });
            // The manual: its cover is the front, then pages with the same game's art, and a back cover.
            var pages = new List<string> { jewelFront };
            for (int page = 2; page <= 5; page++)
            {
                int number = page;
                pages.Add(await Compose($"manual-{page}", new Vector2I(1024, 1024), root =>
                {
                    Band(root, new Rect2(0, 0, 1024, 1024), new Color("f1ede4"));
                    Picture(root, number % 2 == 0 ? hero : header, new Rect2(64, 64, 896, 470));
                    Text(root, $"Página {number} del manual de prueba", new Rect2(64, 570, 896, 90), 46, new Color("1f232b"));
                    Text(root, "Texto de ejemplo para comprobar la lectura del manual en la inspección y en el lector a doble página.",
                        new Rect2(64, 670, 896, 200), 32, new Color("3a3f49"));
                    Text(root, Stamp, new Rect2(0, 930, 1024, 60), 24, new Color("8a6d1c"));
                }));
            }
            pages.Add(await Compose("manual-back", new Vector2I(1024, 1024), root =>
            {
                Picture(root, logo, new Rect2(212, 300, 600, 260), cover: false);
                Text(root, "Contraportada del manual de prueba", new Rect2(0, 600, 1024, 80), 40, Colors.White);
                Text(root, Stamp, new Rect2(0, 900, 1024, 60), 26, new Color("ffd25a"));
            }));
            string manualFile = Path.Combine(generated, "manual.cbz");
            using (var zip = System.IO.Compression.ZipFile.Open(manualFile, System.IO.Compression.ZipArchiveMode.Create))
            {
                for (int index = 0; index < pages.Count; index++)
                {
                    using var entry = zip.CreateEntry($"page{index + 1:D2}.png").Open();
                    entry.Write(File.ReadAllBytes(pages[index]));
                }
            }

            // The three formats, each a separate test game with the same art; the multi-disc one has four discs.
            var cases = new (string Key, string Title, string Edition, GameDetails Details, string Front, string Back, string Spine)[]
            {
                ("jewel", "Hades · prueba PS1", "", new GameDetails(Region: "USA", Developer: "Supergiant Games", ReleaseYear: "2020",
                    Description: "Juego de prueba de la galería R4.2: el arte se generó a partir del arte público de Hades."), jewelFront, jewelBack, jewelSpine),
                ("multi", "Hades · prueba PS1 (4 discos)", "", new GameDetails(Region: "Europe", DiscCount: "4", Developer: "Supergiant Games", ReleaseYear: "2020"),
                    jewelFront, jewelBack, jewelSpine),
                ("longbox", "Hades · prueba PS1 (long box)", "Long Box", new GameDetails(Region: "USA", Developer: "Supergiant Games", ReleaseYear: "2020"),
                    longFront, longBack, longSpine)
            };
            string roms = Directory.CreateDirectory(Path.Combine(_dataDirectory, "ps1-gallery-games")).FullName;
            foreach (var item in cases)
                File.WriteAllBytes(Path.Combine(roms, item.Key + ".cue"), [1]);
            _database.Library.ImportMany(cases.Select(item => new GameImport(GameSource.Rom, Path.Combine(roms, item.Key + ".cue"), "PlayStation",
                Edition: item.Edition, Title: item.Title)).ToList());
            var byLocation = _database.Library.ListAll(profile.Id).ToDictionary(game => Path.GetFullPath(game.Location), game => game.Id, StringComparer.OrdinalIgnoreCase);
            var ids = cases.ToDictionary(item => item.Key, item => byLocation[Path.GetFullPath(Path.Combine(roms, item.Key + ".cue"))]);
            foreach (var item in cases)
            {
                long id = ids[item.Key];
                _database.Metadata.SaveDetails(id, item.Details);
                _database.Resources.Import(id, ResourceKind.FrontCover, item.Front);
                _database.Resources.Import(id, ResourceKind.BackCover, item.Back);
                _database.Resources.Import(id, ResourceKind.Spine, item.Spine);
                _database.Resources.Import(id, ResourceKind.Disc, disc);
                _database.Resources.Import(id, ResourceKind.Manual, manualFile);
            }
            GD.Print("PS1 gallery: test games ready.");

            async Task Wait(double seconds)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < seconds)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            int shot = 0;
            async Task Snap(string name)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                image.SaveJpg(Path.Combine(output, $"r42-{++shot:D2}-{name}.jpg"), 0.9f);
                GD.Print($"PS1 gallery: {name}.");
            }
            async Task Shot(string name, double seconds = 1.6)
            {
                await Wait(seconds);
                await Snap(name);
            }
            GameEntry Game(string key) => _database.Library.ListAll(profile.Id).Single(game => game.Id == ids[key]);
            Node3D Part(string name) => FindChildrenIn<Node3D>(_inspection!).First(node => node.Name == name);
            void Press(string name) => FindChildrenIn<Button>(_inspection!).Single(button => button.Name == name).EmitSignal(Button.SignalName.Pressed);
            async Task Inspect(string key, float yaw = -28, float pitch = 8)
            {
                CloseAllWindows();
                CloseInspection();
                ShowGrid(profile, -1, ids[key]);
                await Wait(0.8);
                ShowInspection(profile, Game(key), null);
                if (_inspectionInfoShown)
                    Press("InspectionInfoToggle");
                await Wait(0.7);
                Part("InspectionTurntable").RotationDegrees = new Vector3(pitch, yaw, 0);
            }
            void Turn(float yaw, float pitch) => Part("InspectionTurntable").RotationDegrees = new Vector3(pitch, yaw, 0);
            // The held item turns with the D-pad as a user would turn it.
            async Task TurnHeld(int steps)
            {
                var view = FindChildrenIn<SubViewportContainer>(_inspection!).Single();
                view.GrabFocus();
                for (int step = 0; step < steps; step++)
                {
                    view.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = "ui_right", Pressed = true });
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }

            // ---- Standard jewel case ----
            await Inspect("jewel");
            await Shot("jewel-closed-front");
            Turn(152, 8);
            await Shot("jewel-closed-back", 0.6);
            Turn(68, 4);
            await Shot("jewel-closed-spine", 0.6);
            Turn(-14, 26);
            Press("InspectionOpen");
            await Shot("jewel-open-disc-and-manual");
            // The extraction in steps: the disc leaves its hub, the case slides left, the disc arrives at the centre.
            Press("InspectionMedia");
            await Shot("jewel-extract-1-disc-leaves", 0.3);
            await Shot("jewel-extract-2-case-slides", 0.35);
            await Shot("jewel-extract-3-disc-centre", 1.2);
            await TurnHeld(12);
            await Shot("jewel-disc-back", 0.8);
            // The manual next: the disc goes back while the case returns, then the manual slides out of the lid.
            Press("InspectionMedia");
            await Shot("jewel-store-1-case-returns", 0.35);
            await Shot("jewel-store-2-disc-home", 0.5);
            await Shot("jewel-manual-leaves-lid", 0.55);
            await Shot("jewel-manual-centre", 1.4);
            await TurnHeld(12);
            await Shot("jewel-manual-back", 0.8);
            ShowManual(profile.Id, Game("jewel"), null);
            await Wait(0.6);
            if (AllPopups().LastOrDefault(panel => panel.Name == "ManualReader" && panel.Visible) is { } reader)
                FindChildrenIn<Button>(reader).Single(button => button.Name == "ManualNext").EmitSignal(Button.SignalName.Pressed);
            await Shot("jewel-manual-open");
            CloseAllWindows();
            Press("InspectionMedia");
            await Shot("jewel-manual-stored", 1.6);

            // ---- Multi-disc jewel case ----
            await Inspect("multi", yaw: -32);
            await Shot("multi-closed-front");
            Turn(68, 4);
            await Shot("multi-closed-spine", 0.6);
            Turn(-6, 24);
            Press("InspectionOpen");
            await Shot("multi-open-leaf");
            for (int item = 1; item <= 4; item++)
            {
                Press("InspectionMedia");
                // The third disc is on top of the leaf: the leaf lies back down on the base before it leaves.
                if (item == 3)
                    await Shot("multi-leaf-laid-down-for-disc-3", 1.75);
                await Shot($"multi-disc-{item}-out", item == 3 ? 0.9 : 2.4);
            }
            Press("InspectionMedia");
            await Shot("multi-manual-out", 2.4);
            Press("InspectionOpen");
            await Shot("multi-closed-again", 2.6);

            // ---- Long box ----
            await Inspect("longbox", yaw: -26, pitch: 6);
            await Shot("longbox-closed-front");
            Turn(154, 6);
            await Shot("longbox-closed-back", 0.6);
            Turn(64, 4);
            await Shot("longbox-closed-spine", 0.6);
            Turn(-20, 14);
            Press("InspectionOpen");
            await Shot("longbox-open-1-flap", 0.4);
            await Shot("longbox-open-2-case-rises", 0.5);
            await Shot("longbox-open-3-box-slides", 0.45);
            await Shot("longbox-open-4-jewel-open", 1.8);
            Press("InspectionMedia");
            await Shot("longbox-disc-out", 1.8);
            Press("InspectionMedia");
            await Shot("longbox-manual-out", 2.4);
            Press("InspectionOpen");
            await Shot("longbox-closing-1-case-returns", 2.0);
            await Shot("longbox-closing-2-into-box", 0.6);
            await Shot("longbox-closed-again", 2.2);
            CloseInspection();

            // ---- The same model in the XMB ----
            ShowXmb(profile, "PlayStation", ids["jewel"]);
            await Shot("xmb-jewel", 5);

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
