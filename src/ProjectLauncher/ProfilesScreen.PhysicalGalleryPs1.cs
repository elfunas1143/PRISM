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

    private async Task RunPs1Gallery(string art, string output, string set = "ps1")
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
            // The panel is also captured in other shapes of window: PhysicalGallery.ps1 -Height 1440.
            if ((set.StartsWith("panel", StringComparison.Ordinal) || set.StartsWith("wii", StringComparison.Ordinal) || set.StartsWith("spiral", StringComparison.Ordinal) || set.StartsWith("console-", StringComparison.Ordinal)) && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_GALLERY_SIZE")?.Split('x') is [var wide, var high])
                window.Size = new Vector2I(int.Parse(wide), int.Parse(high));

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
                    Texture = ImageTexture.CreateFromImage(image), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = cover ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered
                };
                // Sized only once the texture's own size no longer counts, or it would grow to the image.
                rect.Size = area.Size;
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
            async Task<string> Front(string name, Vector2I size, string band = "PlayStation") => await Compose(name, size, root =>
            {
                Picture(root, capsule, new Rect2(0, 0, size.X, size.Y));
                Band(root, new Rect2(0, 0, size.X, size.Y * 0.09f), new Color("0b0b0d"));
                Text(root, band, new Rect2(24, 0, size.X - 48, size.Y * 0.09f), (int)(size.Y * 0.045f), Colors.White, HorizontalAlignment.Left);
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
            async Task<string> Spine(string name, Vector2I size, string mark = "PS") => await Compose(name, size, root =>
            {
                Band(root, new Rect2(0, 0, size.Y * 2.2f, size.Y), new Color("0b0b0d"));
                Text(root, mark, new Rect2(0, 0, size.Y * 2.2f, size.Y), (int)(size.Y * (mark.Length > 2 ? 0.42f : 0.6f)), Colors.White);
                Picture(root, logo, new Rect2(size.Y * 2.6f, size.Y * 0.1f, size.X * 0.42f, size.Y * 0.8f), cover: false);
                Text(root, "PRUEBA", new Rect2(size.X * 0.78f, 0, size.X * 0.2f, size.Y), (int)(size.Y * 0.42f), new Color("ffd25a"));
            }, spine: true);

            string jewelFront = await Front("jewel-front", new Vector2I(1024, 1024));
            string jewelBack = await Back("jewel-back", new Vector2I(1376, 1180));
            string jewelSpine = await Spine("jewel-spine", new Vector2I(1200, 80));
            string disc = await Compose("disc", new Vector2I(1024, 1024), root =>
            {
                Picture(root, hero, new Rect2(0, 0, 1024, 1024));
                Picture(root, logo, new Rect2(212, 90, 600, 260), cover: false);
                Text(root, "DISCO DE PRUEBA", new Rect2(0, 700, 1024, 80), 44, Colors.White);
                Text(root, Stamp, new Rect2(0, 790, 1024, 60), 26, new Color("ffd25a"));
            });
            // The manual: its cover is the front, then pages with the same game's art, and a back cover.
            // The manual has its own cover, distinct from the case's front insert (R4.2).
            var pages = new List<string>
            {
                await Compose("manual-cover", new Vector2I(1024, 1024), root =>
                {
                    Band(root, new Rect2(0, 0, 1024, 1024), new Color("15161a"));
                    Picture(root, hero, new Rect2(0, 0, 1024, 620));
                    Picture(root, logo, new Rect2(212, 650, 600, 170), cover: false);
                    Text(root, "MANUAL DE INSTRUCCIONES", new Rect2(0, 830, 1024, 70), 44, Colors.White);
                    Text(root, Stamp, new Rect2(0, 940, 1024, 60), 24, new Color("ffd25a"));
                })
            };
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
                    jewelFront, jewelBack, jewelSpine)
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
            string prefix = "r42";
            async Task Snap(string name)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                image.SaveJpg(Path.Combine(output, $"{prefix}-{++shot:D2}-{name}.jpg"), 0.9f);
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

            // ---- R4.2, every other console: one test game per format, the same Hades test art fitted to each format ----
            if (set != "ps1")
            {
                prefix = "r43";
                var formats = new (string Name, string Format, string Platform, string Discs, string Region, bool Manual, bool Leaf)[]
                {
                    ("ps2", "dvd-case", "PlayStation 2", "1", "USA", true, false),
                    ("ps2-multi", "dvd-case", "PlayStation 2", "2", "USA", false, true),
                    ("ps3", "ps3-case", "PlayStation 3", "1", "USA", false, false),
                    ("ps4", "bluray-game", "PlayStation 4", "1", "USA", true, false),
                    ("ps5", "bluray-game", "PlayStation 5", "1", "USA", false, false),
                    ("n64", "n64-box", "Nintendo 64", "1", "USA", true, false),
                    ("gamecube", "gamecube-case", "GameCube", "2", "USA", true, true),
                    ("ds", "ds-case", "Nintendo DS", "1", "USA", true, false),
                    ("3ds", "3ds-case", "Nintendo 3DS", "1", "USA", false, false),
                    ("switch", "switch-case", "Nintendo Switch", "1", "USA", true, false),
                    ("switch2", "switch-case", "Nintendo Switch 2", "1", "USA", false, false),
                    ("xbox", "dvd-case", "Xbox", "1", "USA", false, false),
                    ("xbox360", "dvd-case", "Xbox 360", "1", "USA", false, false),
                    ("xboxone", "bluray-game", "Xbox One", "1", "USA", false, false),
                    ("wii", "dvd-case", "Wii", "1", "USA", false, false),
                    ("wiiu", "dvd-case", "Wii U", "1", "USA", false, false),
                    ("psp", "psp-case", "PSP", "1", "USA", true, false),
                    ("vita", "vita-case", "PlayStation Vita", "1", "USA", false, false),
                    ("pc-bigbox", "pc-bigbox", "Windows", "1", "USA", true, false),
                    ("pc-dvd", "dvd-case", "Windows", "1", "USA", false, false),
                    ("pc-jewel", "cd-jewel", "Windows", "1", "USA", false, false),
                    ("code-card", PhysicalFormats.CodeCardKey, "Windows", "", "USA", false, false),
                    ("virtual-case", PhysicalFormats.VirtualCaseKey, "Amiga", "", "USA", false, false),
                    ("nes", "nes-box", "NES", "1", "USA", false, false),
                    ("snes", "snes-box", "Super Nintendo", "1", "USA", false, false),
                    ("neogeo", "neogeo-box", "Neo Geo", "1", "USA", false, false),
                    ("sms", "sms-case", "Sega Master System", "1", "USA", false, false),
                    ("genesis", "genesis-case", "Sega Genesis", "1", "USA", false, false),
                    ("saturn", "cd-jewel", "Sega Saturn", "1", "USA", false, false),
                    ("dreamcast", "cd-jewel", "Dreamcast", "1", "USA", false, false),
                    ("gb", "gameboy-box", "Game Boy", "1", "USA", false, false),
                    ("gbc", "gameboy-box", "Game Boy Color", "1", "USA", false, false),
                    ("gba", "gba-box", "Game Boy Advance", "1", "USA", false, false),
                    ("gg", "gamegear-box", "Sega Game Gear", "1", "USA", false, false)
                };
                // R5: the Shelf needs a collection, not one game per format: several full shelves of test games.
                if (set.StartsWith("console-", StringComparison.Ordinal) || set is "shelf" or "xmb" or "xmbredesign" or "panel" or "panelmedia" or "panelmenus" or "panelsearch" or "paneltravel" or "wii" or "wiichannels" or "wiimedia" or "wiimenus" or "spiral" or "spiralmedia" or "spiralmenus" or "resources" or "music" or "tv" or "settings" or "library" or "downloads" or "profiles" or "sounds" or "graphics" or "final" or "pages" or "editpanels" or "menus" or "wall" or "clocks" or "widgets")
                    formats = new (string Key, string Format, string Platform, int Count)[]
                    {
                        ("ps1", "cd-jewel", "PlayStation", 24), ("ps1-multi", "cd-jewel-multi", "PlayStation", 3),
                        ("ps2", "dvd-case", "PlayStation 2", 38), ("ps5", "bluray-game", "PlayStation 5", 12), ("n64", "n64-box", "Nintendo 64", 14),
                        ("gamecube", "gamecube-case", "GameCube", 18), ("switch", "switch-case", "Nintendo Switch", 26),
                        ("pc-bigbox", "pc-bigbox", "Windows", 7), ("pc-dvd", "dvd-case", "Windows", 8), ("code-card", PhysicalFormats.CodeCardKey, "Windows", 4)
                    }.SelectMany(group => Enumerable.Range(1, group.Count).Select(index => (Name: $"{group.Key}-{index:D2}", group.Format, group.Platform,
                        group.Format == "cd-jewel-multi" ? "3" : group.Format == PhysicalFormats.CodeCardKey ? "" : "1", "USA", index == 1, false))).ToArray();
                string games = Directory.CreateDirectory(Path.Combine(_dataDirectory, "format-gallery-games")).FullName;
                foreach (var item in formats)
                    File.WriteAllBytes(Path.Combine(games, item.Name + ".rom"), [1]);
                _database.Library.ImportMany(formats.Select(item => new GameImport(GameSource.Rom, Path.Combine(games, item.Name + ".rom"), item.Platform,
                    Title: set.StartsWith("console-", StringComparison.Ordinal) || set is "shelf" or "xmb" or "xmbredesign" or "panel" or "panelmedia" or "panelmenus" or "panelsearch" or "paneltravel" or "wii" or "wiichannels" or "wiimedia" or "wiimenus" or "spiral" or "spiralmedia" or "spiralmenus" or "resources" or "music" or "tv" or "settings" or "library" or "downloads" or "profiles" or "sounds" or "graphics" or "final" or "pages" or "editpanels" or "menus" or "wall" or "clocks" or "widgets" ? $"Hades · prueba {item.Name}" : $"Hades · prueba {item.Platform}")).ToList());
                var located = _database.Library.ListAll(profile.Id).ToDictionary(game => Path.GetFullPath(game.Location), game => game.Id, StringComparer.OrdinalIgnoreCase);
                var prints = new Dictionary<string, (string Front, string Back, string Spine)>();
                foreach (var item in formats)
                {
                    long id = ids[item.Name] = located[Path.GetFullPath(Path.Combine(games, item.Name + ".rom"))];
                    _database.Metadata.SaveDetails(id, new GameDetails(Region: item.Region, DiscCount: item.Discs, Developer: "Supergiant Games", ReleaseYear: "2020",
                        Description: "Juego de prueba de la galería R4.2: el arte se generó a partir del arte público de Hades."));
                    _database.PhysicalFormats.Choose(id, item.Format);
                    var format = PhysicalFormats.Find(item.Format)!;
                    // The front of a jewel case is its square insert; every other format prints its whole face.
                    var face = item.Format == "cd-jewel" ? new Vector2(120.6f, 120.6f) : new Vector2(format.Width, format.Height);
                    float scale = 1200 / Math.Max(face.X, face.Y);
                    string size = $"{face.X:0}x{face.Y:0}x{format.Depth:0}-{item.Platform}";
                    if (!prints.TryGetValue(size, out var set3))
                    {
                        var pixels = new Vector2I((int)(face.X * scale), (int)(face.Y * scale));
                        string tag = prints.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        set3 = prints[size] = (await Front($"front-{tag}", pixels, item.Platform), await Back($"back-{tag}", pixels),
                            await Spine($"spine-{tag}", new Vector2I(1200, Math.Max(48, (int)(1200 * format.Depth / format.Height))), Mark(item.Platform)));
                    }
                    _database.Resources.Import(id, ResourceKind.FrontCover, set3.Front);
                    _database.Resources.Import(id, ResourceKind.BackCover, set3.Back);
                    _database.Resources.Import(id, ResourceKind.Spine, set3.Spine);
                    if (format.Media != PhysicalMedia.None)
                        _database.Resources.Import(id, ResourceKind.Disc, disc);
                    if (item.Manual)
                        _database.Resources.Import(id, ResourceKind.Manual, manualFile);
                }
                GD.Print($"Format gallery: {formats.Length} test games ready.");
                // The spine's platform mark, a neutral text: no console logos are drawn.
                static string Mark(string platform) => platform switch
                {
                    "PlayStation 2" => "PS2", "PlayStation 3" => "PS3", "PlayStation 4" => "PS4", "PlayStation 5" => "PS5",
                    "PlayStation Vita" => "VITA", "PSP" => "PSP", "Nintendo 64" => "N64", "GameCube" => "GC", "Nintendo DS" => "DS",
                    "Nintendo 3DS" => "3DS", "Nintendo Switch" => "NSW", "Xbox" => "XB", "Xbox 360" => "360", "Xbox One" => "XB1",
                    "Wii" => "Wii", "Wii U" => "WiiU", "Windows" => "PC", _ => platform[..Math.Min(3, platform.Length)].ToUpperInvariant()
                };
                // ---- R7: the resource manager with the same test games, at most five captures ----
                // The searches answer with the gallery's own test art: no provider is contacted for the captures.
                if (set == "resources")
                {
                    prefix = "r7";
                    string Candidate(string name, Image source, Vector2I size)
                    {
                        string file = Path.Combine(generated, $"candidate-{name}.png");
                        using var copy = (Image)source.Duplicate();
                        copy.Resize(size.X, size.Y, Image.Interpolation.Lanczos);
                        copy.SavePng(file);
                        return file;
                    }
                    var candidates = new (string Name, Image Source, Vector2I Size)[]
                    {
                        ("capsule", capsule, new Vector2I(600, 900)), ("header", header, new Vector2I(920, 430)), ("hero", hero, new Vector2I(960, 310)),
                        ("square", capsule, new Vector2I(800, 800)), ("wide", hero, new Vector2I(1280, 720)), ("tall", header, new Vector2I(600, 900))
                    }.Select(item => (item.Name, File: Candidate(item.Name, item.Source, item.Size), item.Size)).ToArray();
                    // Fake origins for the captures: test art labelled as LaunchBox, the web and Commons (no provider is contacted).
                    var looks = new (string Provider, string Region, ArtworkVariant Variant)[]
                    {
                        ("launchbox", "North America", ArtworkVariant.Scan), ("launchbox", "Europe", ArtworkVariant.Reconstructed),
                        ("launchbox", "Japan", ArtworkVariant.Scan), ("bing", "www.example.org", ArtworkVariant.Web),
                        ("commons", "", ArtworkVariant.Unknown), ("launchbox", "North America", ArtworkVariant.FanArt)
                    };
                    ArtworkCandidate Fake(int index, string name, Vector2I size) => new(looks[index % looks.Length].Provider, $"RECURSO DE PRUEBA · {name}",
                        new Uri($"https://upload.wikimedia.org/test/{name}.png"), new Uri($"https://upload.wikimedia.org/test/{name}.png"), size.X, size.Y, "Prueba", null)
                        { Region = looks[index % looks.Length].Region, Variant = looks[index % looks.Length].Variant };
                    _artworkSearchOverride = (query, request) => new ArtworkSearchResult(
                        [.. candidates.Select((item, index) => Fake(index, item.Name, item.Size))],
                        [new ProviderOutcome("launchbox", ProviderOutcomeKind.Found, 4), new ProviderOutcome("bing", ProviderOutcomeKind.Found, 1),
                            new ProviderOutcome("commons", ProviderOutcomeKind.Found, 1), new ProviderOutcome("steamgriddb", ProviderOutcomeKind.NeedsCredential, 0)]);
                    _artworkSetsOverride = query => [.. new[] { "North America", "Europe", "Japan" }.Select(region => new ArtworkSet("launchbox", region, "Sony Playstation",
                        [(ResourceKind.FrontCover, 0, Fake(0, "square", new Vector2I(800, 800)) with { Region = region }),
                         (ResourceKind.BackCover, 0, Fake(0, "wide", new Vector2I(1280, 720)) with { Region = region }),
                         (ResourceKind.Spine, 0, Fake(0, "hero", new Vector2I(960, 310)) with { Region = region }),
                         (ResourceKind.Disc, 0, Fake(0, "header", new Vector2I(920, 430)) with { Region = region })]))];
                    _artworkFetchOverride = (candidate, thumbnail) =>
                        (File.ReadAllBytes(candidates.Single(item => candidate.Title.EndsWith(item.Name, StringComparison.Ordinal)).File), ".png");
                    var game = Game("ps1-multi-01");
                    _database.Resources.ImportAt(game.Id, ResourceKind.Disc, 1, Candidate("disc-two", hero, new Vector2I(800, 800)));
                    CloseAllWindows();
                    ShowGrid(profile, -1, game.Id);
                    await Wait(1.0);
                    ShowResourceManager(_interface!, profile, game, null);
                    await Wait(0.6);
                    var manager = AllPopups().Single(panel => panel.Name == "ResourceManager" && panel.Visible);
                    T Find<T>(string name) where T : Node => FindChildrenIn<T>(manager).First(node => node.Name == name && !node.IsQueuedForDeletion());
                    void Click(string name) => Find<Button>(name).EmitSignal(BaseButton.SignalName.Pressed);
                    Button TabNamed(string text) => FindChildrenIn<Button>(manager).First(button => button.Text == text && !button.IsQueuedForDeletion());
                    Click("ResourceSearch");
                    await Wait(1.2);
                    // The version under the cursor is compared beside the one in use (2026-12-18).
                    Find<Button>("ResourceResult1").GrabFocus();
                    await Shot("search-results", 1.0);
                    Click("ResourceResult0");
                    await Shot("preview-compare", 1.6);
                    Click("ResourcePreviewBack");
                    Click("ResourceFiltersToggle");
                    await Shot("filters", 1.0);
                    Click("ResourceFiltersToggle");
                    Click("ResourceTabSets");
                    await Shot("sets", 1.6);
                    TabNamed("Disco 2").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("disc-two", 1.4);
                    // 2026-12-18: a full screen with the layout of Settings; the games with a provider's card, and the album's record.
                    ShowProviderSettings();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    FindChildrenIn<Button>(_interfaceBrowser!).First(node => node.Name == "ProviderEnabledsteamgriddb").GrabFocus();
                    await Shot("providers", 1.2);
                    RenderProviderSection(_providersView!, "ProvidersVinyl", focus: true);
                    await Shot("providers-vinyl", 1.2);
                    _artworkSearchOverride = null;
                    _artworkFetchOverride = null;
                    _artworkSetsOverride = null;
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R8: the music library with test albums made from the gallery art and generated tones, five captures ----
                if (set.StartsWith("console-", StringComparison.Ordinal) || set is "music" or "records" or "xmbmusic" or "miniplayer" or "xmbredesign" or "panel" or "panelmedia" or "panelmenus" or "panelsearch" or "paneltravel" or "wii" or "wiichannels" or "wiimedia" or "wiimenus" or "spiral" or "spiralmedia" or "spiralmenus")
                {
                    prefix = set == "music" ? "r8" : set == "records" ? "r9" : set == "miniplayer" ? "mini" : "r10";
                    string library = Directory.CreateDirectory(Path.Combine(_dataDirectory, "music-gallery")).FullName;
                    static void Tone(string path, double seconds, double pitch)
                    {
                        const int rate = 22050;
                        int samples = (int)(rate * seconds);
                        using var writer = new BinaryWriter(File.Create(path));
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
                        for (int index = 0; index < samples; index++)
                            writer.Write((short)(Math.Sin(index * pitch * 2 * Math.PI / rate) * 6000));
                    }
                    // Square covers cut from the Hades test art at different places, with the test stamp.
                    string Cover(string name, Image source, float x, float y, Color tint)
                    {
                        int side = Math.Min(source.GetWidth(), source.GetHeight());
                        using var square = source.GetRegion(new Rect2I((int)((source.GetWidth() - side) * x), (int)((source.GetHeight() - side) * y), side, side));
                        square.Resize(600, 600, Image.Interpolation.Lanczos);
                        square.Convert(Image.Format.Rgba8);
                        for (int row = 0; row < 600; row += 1)
                            for (int column = 0; column < 600; column += 1)
                                square.SetPixel(column, row, square.GetPixel(column, row).Lerp(tint, 0.28f));
                        string file = Path.Combine(generated, $"album-{name}.png");
                        square.SavePng(file);
                        return file;
                    }
                    var albums = new (string Title, string Artist, MusicKind Kind, Image Art, float X, float Y, Color Tint, string[] Songs)[]
                    {
                        ("Hades · prueba Original Soundtrack", "Compositor de prueba", MusicKind.Game, capsule, 0.5f, 0.15f, new Color("#c0392b"),
                            ["No Escape", "Out of Tartarus", "The Painful Way", "Mouth of Styx", "Wretched Shades", "Good Riddance"]),
                        ("Inframundo · prueba", "Orquesta de prueba", MusicKind.Game, hero, 0.2f, 0.5f, new Color("#2c3e94"), ["Obertura", "Asfódelo", "Elíseo"]),
                        ("Noches de prueba", "Artista de prueba", MusicKind.Album, header, 0.1f, 0.5f, new Color("#8e44ad"), ["Aurora", "Polar", "Medianoche", "Brasas"]),
                        ("Brasas · prueba", "Banda de prueba", MusicKind.Album, capsule, 0.5f, 0.85f, new Color("#e67e22"), ["Chispa", "Llama"]),
                        ("Río Estigia · prueba", "Artista de prueba", MusicKind.Ep, hero, 0.85f, 0.5f, new Color("#16a085"), ["Barquero", "Óbolo", "Orilla"]),
                        ("Olimpo · prueba", "Coro de prueba", MusicKind.Compilation, header, 0.9f, 0.5f, new Color("#f1c40f"), ["Rayo", "Tridente", "Cosecha", "Vino"]),
                        ("Ecos · prueba", "Artista de prueba", MusicKind.Single, capsule, 0.2f, 0.45f, new Color("#2980b9"), ["Eco"])
                    };
                    var imported = new List<long>();
                    for (int index = 0; index < albums.Length; index++)
                    {
                        var item = albums[index];
                        string albumFolder = Directory.CreateDirectory(Path.Combine(library, $"album-{index}")).FullName;
                        var songs = item.Songs.Select((song, number) =>
                        {
                            string file = Path.Combine(albumFolder, $"{number + 1:00} {song}.wav");
                            Tone(file, 6, 220 + 40 * number + 15 * index);
                            return new MusicTrackProposal(file, song, item.Artist, 1, number + 1, 150_000 + 23_000 * number);
                        }).ToArray();
                        long album = _database.Music.Import(new MusicAlbumProposal(albumFolder, item.Title, item.Artist, "2020", "", item.Kind, songs, null, null, null, null), item.Kind);
                        _database.Music.SetArt(album, MusicArt.Cover, Cover($"{index}", item.Art, item.X, item.Y, item.Tint));
                        imported.Add(album);
                    }
                    // An album imported from the internet, half downloaded: it shows the online and offline marks.
                    string fetchedFolder = Directory.CreateDirectory(Path.Combine(library, "fetched")).FullName;
                    string fetched = Path.Combine(fetchedFolder, "01 Descargada.wav");
                    Tone(fetched, 6, 330);
                    long online = _database.Music.Import(new MusicAlbumProposal(fetchedFolder, "Sesiones en línea · prueba", "Artista de prueba", "2021", "", MusicKind.Album,
                        [new MusicTrackProposal(YouTubeLinks.TrackPath("AAAAAAAAAAA"), "Descargada", "Artista de prueba", 1, 1, 180_000),
                         new MusicTrackProposal(YouTubeLinks.TrackPath("BBBBBBBBBBB"), "En línea", "Artista de prueba", 1, 2, 200_000)], null, null, null, null), MusicKind.Album);
                    _database.Music.SetArt(online, MusicArt.Cover, Cover("online", hero, 0.5f, 0.5f, new Color("#34495e")));
                    _database.Music.SetTrackPath(_database.Music.Tracks(online)[0].Id, fetched);
                    long trip = _database.Music.CreatePlaylist(profile.Id, "Viaje · prueba");
                    _database.Music.AddToPlaylist(trip, imported.SelectMany(album => _database.Music.Tracks(album).Take(1)).Select(track => track.Id));
                    _database.Music.CreatePlaylist(profile.Id, "Lista vacía · prueba");
                    foreach (var track in _database.Music.Tracks(imported[0]).Take(3).Concat(_database.Music.Tracks(imported[2]).Take(2)))
                        _database.Music.SetFavoriteTrack(profile.Id, track.Id, true);
                    _database.Music.SetFavoriteAlbum(profile.Id, imported[0], true);
                    CloseAllWindows();

                    // ---- A song playing: the Grid, the XMB and the side menu (there is no mini player since 2026-12-23) ----
                    if (set == "miniplayer")
                    {
                        _music.SetRepeat(MusicRepeat.All);
                        _music.Play(_database.Music.Tracks(imported[0]).Select(track => track.Id).ToArray());
                        ShowGrid(profile);
                        await Wait(1.0);
                        await Shot("grid", 1.0);
                        ShowXmb(profile);
                        await Wait(1.0);
                        await Shot("xmb", 1.0);
                        // 2026-12-23: the card of what plays in the side menu, with the look of the XMB and of the Shelf.
                        ShowUniversalMenu(profile, null);
                        await Shot("xmb-menu", 1.0);
                        CloseUniversalMenu(instant: true);
                        ShowShelf(profile);
                        await Wait(1.0);
                        ShowUniversalMenu(profile, null);
                        await Shot("shelf-menu", 1.0);
                        CloseUniversalMenu(instant: true);
                        _music.Stop();
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }

                    // ---- 2026-12-24: the panel in the manner of the first Xbox, screen by screen, to compare with its canvas ----
                    if (set.StartsWith("console-", StringComparison.Ordinal))
                    {
                        if (set.StartsWith("console-intro-", StringComparison.Ordinal))
                            await IntroPictures(profile, set["console-intro-".Length..], output);
                        else if (set.StartsWith("console-paths-", StringComparison.Ordinal))
                            await PathPictures(profile, ids, generated, set, output, Wait);
                        else if (set.StartsWith("console-players-", StringComparison.Ordinal))
                            await PlayerPictures(profile, set, Shot, Wait);
                        else
                            await ConsolePictures(profile, ids, folder, generated, set, Shot, Wait);
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }
                    if (set.StartsWith("spiral", StringComparison.Ordinal))
                    {
                        await SpiralPictures(profile, ids, folder, generated, set, Shot, Wait);
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }
                    if (set.StartsWith("wii", StringComparison.Ordinal))
                    {
                        await WiiPictures(profile, ids, folder, generated, set, Shot, Wait);
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }
                    if (set is "panel" or "panelmedia" or "panelmenus" or "panelsearch" or "paneltravel")
                    {
                        await PanelGallery(profile, ids, folder, generated, set, Shot, Wait);
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }

                    // ---- 2026-12-23: the whole redesign of the XMB, screen by screen, to compare with its canvas ----
                    if (set == "xmbredesign")
                    {
                        await XmbRedesignGallery(profile, ids, folder, generated, hero, Shot, Wait);
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }

                    // ---- R10: the Music category of the XMB, its PS3 player and the visualizers, five captures ----
                    if (set == "xmbmusic")
                    {
                        async Task SendInput(InputEvent pressed, InputEvent released)
                        {
                            Input.ParseInputEvent(pressed);
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            Input.ParseInputEvent(released);
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        }
                        Task Act(string action) => SendInput(new InputEventAction { Action = action, Pressed = true }, new InputEventAction { Action = action, Pressed = false });
                        Task PressKey(Godot.Key key) => SendInput(new InputEventKey { Keycode = key, Pressed = true }, new InputEventKey { Keycode = key, Pressed = false });
                        _music.SetRepeat(MusicRepeat.All);
                        _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { Visualizer = MusicVisualizer.Waves, AutoVisualizer = false });
                        // The folders of the Music category, as on the PS3.
                        ShowXmb(profile, XmbMusicKey);
                        await Shot("music-folders", 1.6);
                        // The soundtracks: after three seconds the album presents its sleeve and record.
                        ShowXmb(profile, XmbSoundtracksKey);
                        await Shot("soundtracks", 4.2);
                        // A song: the PS3 player over the waves visualizer.
                        await Act("ui_accept");
                        await Act("ui_down");
                        await Act("ui_accept");
                        await Wait(1.0);
                        _music.Seek(2_500);
                        await Shot("player-waves", 1.4);
                        // Q and E (or the shoulders) change the visualizer: the 2000s-style Magnetosphere and Swirl.
                        await PressKey(Godot.Key.Q);
                        await Shot("visualizer-magnetosphere", 1.6);
                        await PressKey(Godot.Key.Q);
                        await Shot("visualizer-swirl", 1.6);
                        _music.Stop();
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }

                    // ---- R9: the record cabinet and the three turntables of the Shelf, five captures ----
                    if (set == "records")
                    {
                        async Task Act(string action)
                        {
                            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true });
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        }
                        Button ShelfButton(string name) => FindChildrenIn<Button>(_interfaceBrowser!).First(button => button.Name == name);
                        // Right along the first shelf until the cabinet, as a user would walk to it.
                        async Task ToCabinet()
                        {
                            ShowShelf(profile);
                            await Wait(1.2);
                            for (int step = 0; step < 120 && ShelfButton("ShelfInspect").Text != "Inspeccionar vinilo"; step++)
                                await Act("ui_right");
                        }
                        async Task ToTurntable(TurntableStyle style)
                        {
                            _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { Turntable = style });
                            await ToCabinet();
                            await Act("ui_up");
                            await Act("ui_up");
                        }
                        _music.SetRepeat(MusicRepeat.All);
                        await ToCabinet();
                        // The second soundtrack floats out of the cabinet.
                        await Act("ui_right");
                        await Shot("cabinet", 2.0);
                        // Confirm: the music starts and the record goes onto the classic turntable, seen from above.
                        await Act("ui_accept");
                        await Wait(5.5);
                        _music.Seek(48_000);
                        // After 5 s without input the cards fade (2026-12-14): this view shows the record alone.
                        await Shot("turntable-classic", 1.2);
                        // The card beside the sleeve, wider and lower, and the record's colour window with the cover's colours.
                        SetInputKind(InputKind.Keyboard);
                        _lastInputMs = Time.GetTicksMsec();
                        await Shot("turntable-card", 0.8);
                        // Right from the songs: the cursor on the turntable's controls, no song marked.
                        await Act("ui_right");
                        _lastInputMs = Time.GetTicksMsec();
                        await Shot("turntable-controls", 0.5);
                        await Act("ui_left");
                        if (_music.Album is { } playing)
                            ShowVinylColor(playing, ShelfButton("ShelfVinylColor"));
                        await Wait(0.4);
                        if (_windowLayer.Active is { } colorWindow)
                        {
                            var swatch = FindChildrenIn<Button>(colorWindow).FirstOrDefault(button => button.Name == "VinylColorSwatch1");
                            swatch?.EmitSignal(BaseButton.SignalName.Pressed);
                        }
                        _lastInputMs = Time.GetTicksMsec();
                        await Shot("vinyl-color", 0.8);
                        if (_windowLayer.Active is { } open)
                            open.Hide();
                        await ToTurntable(TurntableStyle.Dj);
                        await Shot("turntable-dj", 2.2);
                        await ToTurntable(TurntableStyle.Retro);
                        await Shot("turntable-retro", 2.2);
                        // The record of an album without record art, in its cover's colours, in the inspection's record view.
                        _database.Music.SavePreferences(profile.Id, _database.Music.GetPreferences(profile.Id) with { Turntable = TurntableStyle.Classic });
                        await ToCabinet();
                        await Act("ui_down");
                        ShelfButton("ShelfInspect").EmitSignal(BaseButton.SignalName.Pressed);
                        await Wait(0.6);
                        FindChildrenIn<Button>(this).First(button => button.Name == "InspectionMedia").EmitSignal(BaseButton.SignalName.Pressed);
                        await Shot("record-view", 1.6);
                        _music.Stop();
                        GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                        GetTree().Quit();
                        return;
                    }

                    T Find<T>(string name) where T : Node => FindChildrenIn<T>(_interfaceBrowser!).First(node => node.Name == name && !node.IsQueuedForDeletion());
                    void Click(string name) => Find<Button>(name).EmitSignal(BaseButton.SignalName.Pressed);
                    // 2026-12-18: the library (grid and list), an album's page, its «Más…» and its details.
                    _music.Play(_database.Music.Tracks(imported[0]).Select(track => track.Id).ToArray(), 1);
                    await Wait(1.0);
                    _music.Seek(62_000);
                    ShowMusic(profile, () => ShowGrid(profile), MusicTab.All);
                    await Wait(0.6);
                    Find<Button>("MusicCard1").GrabFocus();
                    await Shot("library", 1.2);
                    Click("MusicViewList");
                    await Wait(0.4);
                    Find<Button>("MusicCard1").GrabFocus();
                    await Shot("list", 1.0);
                    Click("MusicViewGrid");
                    Click("MusicSoundtracks");
                    Click("MusicCard0");
                    await Shot("album", 1.4);
                    Click("MusicMore");
                    await Shot("more", 0.8);
                    Click("MusicRename");
                    await Shot("rename", 0.8);
                    CloseAllWindows();
                    Click("MusicMore");
                    Click("MusicEdit");
                    await Shot("edit-album", 0.8);
                    CloseAllWindows();
                    Click("MusicTabInfo");
                    await Shot("details", 0.8);
                    Click("MusicTabArt");
                    await Shot("art", 1.0);
                    _back?.Invoke();
                    Click("MusicPlaylists");
                    await Shot("playlists", 1.2);
                    // Back to the games: the music keeps playing and the next song is announced over the Grid.
                    ShowGrid(profile);
                    await Wait(1.2);
                    _music.Next();
                    await Shot("toast-over-grid", 0.9);
                    // 2026-12-18: the universal menu while it plays: the card with the song and its controls.
                    await Wait(2.5);
                    ShowUniversalMenu(profile, null);
                    await Shot("menu-playing", 0.9);
                    if (_menu is { } playingMenu)
                        FinishMenuClose(playingMenu);
                    _music.Stop();
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R18: the launcher's own file browser (open and save), the empty Shelf framed whole, and the
                // three interfaces in their final state ----
                if (set == "final")
                {
                    prefix = "r18";
                    var active = _store.GetActiveProfile()!;
                    CloseAllWindows();
                    // A test folder with subfolders, games and other files (only the wanted ones are listed).
                    string files = Path.Combine(_dataDirectory, "Juegos de prueba");
                    foreach (string sub in new[] { "Emuladores", "PlayStation 2", "Nintendo Switch" })
                        Directory.CreateDirectory(Path.Combine(files, sub));
                    foreach (string file in new[] { "Hades · prueba.exe", "Lanzador de prueba.lnk", "notas.txt" })
                        File.WriteAllBytes(Path.Combine(files, file), new byte[2048]);
                    ShowGrid(active, -1, Game("ps2-01").Id);
                    await Wait(0.8);
                    // 1. Choosing a game's program with the controller (Library › Add game › Browse…).
                    ShowFileBrowser("GalleryBrowser", T("Elegir un ejecutable o acceso directo", "Choose an executable or shortcut"), null,
                        FileBrowserMode.OpenFile, [".exe", ".lnk"], files, null, _ => { });
                    await Shot("file-browser", 1.0);
                    CloseAllWindows();
                    // 2. Saving a backup: the name with the virtual keyboard button and the replace warning.
                    File.WriteAllBytes(Path.Combine(files, "Respaldo de prueba" + LauncherBackups.Extension), new byte[4096]);
                    ShowFileBrowser("GallerySave", T("Guardar el respaldo", "Save the backup"), null, FileBrowserMode.SaveFile,
                        [LauncherBackups.Extension], files, "Respaldo de prueba", _ => { });
                    await Wait(0.6);
                    if (FindChildrenIn<Button>(GetTree().Root).FirstOrDefault(button => button.Name == "FileBrowserChoose") is { } save)
                    {
                        save.EmitSignal(BaseButton.SignalName.Pressed);
                        save.GrabFocus();
                    }
                    await Shot("file-browser-save", 0.6);
                    CloseAllWindows();
                    // 3 and 4. The XMB and the Grid with the test library.
                    ShowXmb(active);
                    await Shot("xmb", 1.5);
                    ShowGrid(active, -1, Game("switch-01").Id);
                    await Shot("grid", 1.5);
                    // 5. The empty Shelf, now framing the whole piece of furniture (P-R16-02).
                    foreach (var game in _database.Library.ListAll(active.Id))
                        _database.Library.Remove(game.Id);
                    ShowShelf(active);
                    await Shot("empty-shelf", 2.0);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R17: the Shelf with each graphics profile, and the graphics options in Settings ----
                if (set == "graphics")
                {
                    prefix = "r17";
                    var active = _store.GetActiveProfile()!;
                    CloseAllWindows();
                    foreach (var preset in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra })
                    {
                        SaveGraphics(GraphicsPreferences.For(preset));
                        ShowShelf(active, ShelfStore.PlatformKey("PlayStation 2"), Game("ps2-03").Id);
                        await Shot("shelf-" + preset.ToString().ToLowerInvariant(), 3.0);
                    }
                    SaveGraphics(GraphicsPreferences.Default);
                    ShowSettings(active, "SettingsDisplay", "GraphicsPreset");
                    await Shot("settings", 1.2);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R16: the start logo, the notifications, the volumes per category and the empty states ----
                if (set == "sounds")
                {
                    prefix = "r16";
                    var active = _store.GetActiveProfile()!;
                    // 1. The start: the logo over black (shown again for the capture; the gallery skips it at start).
                    CloseAllWindows();
                    ShowGrid(active, -1, Game("ps2-01").Id);
                    ShowBootLogo();
                    await Shot("boot", 0.6);
                    await Wait(1.6);
                    // 2. Notifications over the Grid: three stacked cards with an icon or a picture.
                    ShowToast("R16Controller", null, T("Mando conectado", "Controller connected"), T("Mandos detectados: 1", "Controllers detected: 1"), "controller");
                    ShowToast("R16Download", null, T("Descarga completada", "Download finished"), "Hades · prueba ps2-01 · carátula", "download");
                    ShowToast("R16Music", null, "Tema del inframundo · prueba", "Compositor de prueba · Hades · banda sonora de prueba", "music");
                    await Shot("notifications", 0.8);
                    // 3. Settings › Sound, music and video: the volume of each category, the sound set and the ambient music.
                    ClearToasts();
                    ShowSettings(active, "SettingsAudio", "SoundInterfaceVolume");
                    await Shot("volumes", 1.2);
                    // 4 and 5. The empty states of the Shelf and the XMB (the test library is emptied).
                    foreach (var game in _database.Library.ListAll(active.Id))
                        _database.Library.Remove(game.Id);
                    ShowShelf(active);
                    await Shot("empty-shelf", 2.0);
                    ShowXmb(active, XmbEmptyGamesKey);
                    await Shot("empty-xmb", 1.5);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R15: the profile selector, the avatar picker, the setup assistant and an interactive tutorial ----
                // ---- The character avatars: the new button, the screen of rows, a row further down and the result ----
                if (set == "avatars")
                {
                    prefix = "avatars";
                    CloseAllWindows();
                    var owner = _store.GetActiveProfile()!;
                    ShowEditor(editing: owner, previous: owner, repeat: true);
                    await Wait(0.4);
                    _wizardShowPage?.Invoke(0);
                    await Shot("wizard", 1.0);
                    SetInputKind(InputKind.Controller);
                    FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name == "WizardCharacterAvatars").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("screen", 1.6);
                    var screen = AllPopups().Single(panel => panel.Name == "CharacterAvatars" && panel.Visible);
                    void Category(string key) => FindChildrenIn<Button>(screen).Single(button => button.Name == $"CharacterCategory_{key}").EmitSignal(BaseButton.SignalName.Pressed);
                    Category("hololive");
                    await Frame();
                    FindChildrenIn<Button>(screen).First(button => button.Name.ToString().StartsWith("Character_hololive_", StringComparison.Ordinal)).GrabFocus();
                    await Shot("hololive", 1.6);
                    Category("bijou");
                    await Frame();
                    var pick = FindChildrenIn<Button>(screen).Where(button => button.Name.ToString().StartsWith("Character_bijou_", StringComparison.Ordinal)).ElementAt(3);
                    pick.GrabFocus();
                    await Shot("bijou", 1.6);
                    pick.EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("chosen", 1.0);
                    _wizardShowPage = null;
                    _database.Profiles.SetAvatar(owner.Id, new ProfileAvatar(Characters.Avatars.First(avatar => avatar.Id == "nt-kirby").PresetKey, null));
                    ShowProfileSelector();
                    await Shot("selector", 1.2);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                if (set == "profiles")
                {
                    prefix = "r15";
                    var settings = profile.Settings;
                    _database.Profiles.SetAvatar(profile.Id, new ProfileAvatar("controller", null));
                    foreach (var (other, avatar) in new[] { ("Ana · prueba", "star"), ("Leo · prueba", "music"), ("Sam · prueba", "") })
                    {
                        long id = _database.Profiles.CreateAndActivate(other, settings);
                        if (avatar.Length > 0)
                            _database.Profiles.SetAvatar(id, new ProfileAvatar(avatar, null));
                    }
                    _database.Profiles.Activate(profile.Id);
                    CloseAllWindows();
                    // 1. The selector: large round avatars in a row, the selected one bigger with its name bright.
                    ShowProfileSelector();
                    await Shot("selector", 1.2);
                    var active = _store.GetActiveProfile()!;
                    // 2. The avatar picker over the first step of the assistant.
                    ShowEditor(editing: active, previous: active, repeat: true);
                    await Wait(0.4);
                    FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name == "WizardAvatar").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("avatar", 1.0);
                    CloseAllWindows();
                    _wizardShowPage?.Invoke(0);
                    await Shot("wizard-profile", 1.0);
                    // 3. The interfaces step: large cards with a drawing, the enabled switch and the real preview.
                    _wizardShowPage?.Invoke(1);
                    await Shot("wizard-interfaces", 1.0);
                    _wizardShowPage?.Invoke(2);
                    await Shot("wizard-content", 1.0);
                    // 4. The last step: the progress bar full and the summary.
                    _wizardShowPage?.Invoke(3);
                    await Shot("wizard-summary", 1.0);
                    // 5. The Grid tutorial over the real interface, with the controller's button.
                    _wizardShowPage = null;
                    _tutorialRequest = LauncherInterface.Grid;
                    ShowGrid(active, -1, Game("ps2-01").Id);
                    await Wait(1.0);
                    SetInputKind(InputKind.Controller);
                    if (_tutorial is { } run)
                    {
                        StageTutorial(run, TutorialStage.Steps);
                        run.Index = 1;
                        RefreshTutorial(run);
                    }
                    await Shot("tutorial", 1.2);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R14: downloads as cards, storage with its chart and list, game and music statistics ----
                if (set == "downloads")
                {
                    prefix = "r14";
                    // Recorded play: sessions on several games over the last year (test data, labelled as such by the titles).
                    var now = DateTimeOffset.Now;
                    var played = new[] { ("ps2-01", 11, 3.5), ("ps2-02", 9, 2.0), ("switch-01", 8, 4.2), ("switch-01", 6, 1.5), ("ps5-01", 5, 6.0),
                        ("ps5-01", 4, 2.5), ("n64-01", 3, 1.2), ("gamecube-01", 2, 2.8), ("pc-bigbox-01", 1, 5.5), ("pc-bigbox-01", 0, 1.8), ("ps1-01", 0, 0.9) };
                    foreach (var (key, monthsAgo, hours) in played)
                    {
                        var at = now.AddMonths(-monthsAgo).AddDays(-2);
                        long session = _database.Sessions.Begin(profile.Id, Game(key).Id, at);
                        _database.Sessions.Observe(session, new SessionObservation(at, at.AddHours(hours)));
                        _database.Sessions.Close(session);
                    }
                    _database.Sessions.Close(_database.Sessions.Begin(profile.Id, Game("ps2-03").Id, now.AddMonths(-7)));
                    // Recorded listening in albums and soundtracks.
                    string musicFolder = Directory.CreateDirectory(Path.Combine(_dataDirectory, "music-r14")).FullName;
                    var albums = new (string Title, string Artist, MusicKind Kind, string[] Songs, int[] Plays)[]
                    {
                        ("Ecos · prueba", "Artista de prueba", MusicKind.Album, ["Amanecer", "Marea", "Faro"], [14, 9, 4]),
                        ("Norte · prueba", "Banda de prueba", MusicKind.Album, ["Brújula", "Escarcha"], [7, 5]),
                        ("Luces · prueba", "Orquesta de prueba", MusicKind.Album, ["Preludio"], [3]),
                        ("Hades · banda sonora de prueba", "Compositor de prueba", MusicKind.Game, ["Tema del inframundo", "Huida", "Coro"], [12, 8, 6]),
                        ("Viaje · banda sonora de prueba", "Compositora de prueba", MusicKind.Game, ["Despegue", "Órbita"], [5, 2])
                    };
                    for (int index = 0; index < albums.Length; index++)
                    {
                        var item = albums[index];
                        string albumFolder = Directory.CreateDirectory(Path.Combine(musicFolder, $"album-{index}")).FullName;
                        var songs = item.Songs.Select((song, number) =>
                        {
                            string file = Path.Combine(albumFolder, $"{number + 1:00} {song}.wav");
                            File.WriteAllBytes(file, [0]);
                            return new MusicTrackProposal(file, song, item.Artist, 1, number + 1, 200_000);
                        }).ToArray();
                        long album = _database.Music.Import(new MusicAlbumProposal(albumFolder, item.Title, item.Artist, "2020", "", item.Kind, songs, null, null, null, null), item.Kind);
                        var tracks = _database.Music.Tracks(album);
                        for (int number = 0; number < tracks.Count; number++)
                            for (int play = 0; play < item.Plays[number]; play++)
                                _database.Music.RecordListening(profile.Id, tracks[number].Id, 180, true);
                    }
                    // Downloads: two YouTube downloads in progress, a finished one, a failed one and queued resources.
                    _database.Profiles.UpdateSettings(profile.Id, profile.Settings with { Resources = profile.Settings.Resources with { Mode = ResourceDownloadMode.OnDemand } });
                    _database.Downloads.Enqueue(profile.Id, Game("ps2-04").Id, ResourceKind.Logo, "https://example.invalid/r14/logo.png", "logo.png", false);
                    _database.Downloads.Enqueue(profile.Id, Game("switch-02").Id, ResourceKind.Background, "https://example.invalid/r14/fondo.jpg", "fondo.jpg", false);
                    _database.Downloads.Enqueue(profile.Id, Game("gamecube-02").Id, ResourceKind.Disc, "https://example.invalid/r14/disco.png", "disco.png", false);
                    var album1 = _downloadActivity.Start("album", "Hades · banda sonora de prueba", "Compositor de prueba", new CancellationTokenSource());
                    var trailer = _downloadActivity.Start("video", "Hades · tráiler de prueba", "", new CancellationTokenSource());
                    _downloadActivity.Start("track", "Faro · prueba").Complete();
                    _downloadActivity.Start("video", "Norte · vídeo de prueba").Fail("HTTP 403");
                    album1.Report(0.31, "canción 2 de 3");
                    trailer.Report(0.12);
                    CloseAllWindows();
                    ShowGrid(profile, -1, Game("ps2-01").Id);
                    await Wait(1.0);
                    album1.Report(0.38, "canción 2 de 3");
                    trailer.Report(0.2);
                    await Wait(1.0);
                    album1.Report(0.46, "canción 2 de 3");
                    trailer.Report(0.27);
                    // 1. Downloads: cards with picture and progress, grouped by state.
                    ShowDownloads(profile);
                    await Shot("downloads", 1.4);
                    // 2. Storage: the breakdown by content type and the largest resources.
                    ShowStorage(profile);
                    await Shot("storage", 2.5);
                    // 3. Game statistics: time by platform, by month and the most played.
                    ShowStatistics(profile);
                    await Shot("statistics-games", 1.2);
                    // 4. Music statistics, albums.
                    ShowStatistics(profile, true, MusicSection.Albums);
                    await Shot("statistics-albums", 1.2);
                    // 5. Music statistics, soundtracks: kept apart.
                    ShowStatistics(profile, true, MusicSection.Soundtracks);
                    await Shot("statistics-soundtracks", 1.2);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- 2026-12-14: the screens redesigned as PS5-style pages ----
                if (set == "pages")
                {
                    prefix = "pages";
                    CloseAllWindows();
                    // The pages of the manual import and the external soundtrack (the first sets of this set are in the history).
                    ShowImport(GameSource.Rom, () => ShowGrid(profile));
                    await Shot("import-rom", 1.0);
                    ShowImport(GameSource.Rom, () => ShowGrid(profile), folder: true);
                    await Shot("import-rom-folder", 1.0);
                    ShowStoreImport(GameSource.Steam, () => ShowGrid(profile));
                    await Shot("import-steam", 1.0);
                    ShowSoundtrackGamePicker(profile, false, () => ShowGrid(profile), _ => ShowGrid(profile));
                    await Shot("soundtrack-external-empty", 1.0);
                    // A film (real network: Wikidata's suggestions and the poster).
                    ShowSoundtrackGamePicker(profile, false, () => ShowGrid(profile), _ => ShowGrid(profile), "Akira", MusicKind.Movie);
                    await Shot("soundtrack-external-film", 8.0);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R13: the global search, the keyboard, the library as a list and as a grid, the game details ----
                if (set == "library")
                {
                    prefix = "r13";
                    var game = Game("ps1-multi-01");
                    string windowsFolder = System.Environment.GetFolderPath(System.Environment.SpecialFolder.Windows);
                    _database.Apps.Add("Hades · herramientas", Path.Combine(windowsFolder, "explorer.exe"), "");
                    _database.Apps.Add("Hades · notas", Path.Combine(windowsFolder, "System32", "notepad.exe"), "");
                    CloseAllWindows();
                    ShowGrid(profile, -1, game.Id);
                    await Wait(1.0);
                    // 1. The search over Grid: games and applications, each with its picture.
                    ShowGlobalSearch(profile, null, LauncherInterface.Grid, "hades");
                    await Shot("search", 1.2);
                    // 2. The PlayStation 5 style keyboard over the search.
                    var searchField = FindChildrenIn<LineEdit>(AllPopups().First(panel => panel.Name == "GlobalSearch" && panel.Visible)).First(field => field.Name == "GlobalSearchField");
                    searchField.Text = "Had";
                    OpenKeyboard(searchField, searchField);
                    await Shot("keyboard", 0.8);
                    CloseAllWindows();
                    // 3. The library as a grid of covers, with the selected game on the right (2026-12-18). Without the
                    // Grid's art loader, as when PRISM starts on the Shelf or the XMB: the library must load its pictures.
                    CloseAllWindows();
                    ShowLibrary(profile);
                    await Wait(0.2);
                    _gridArt?.QueueFree();
                    _gridArt = null;
                    _libraryGrid = true;
                    ShowLibraryScreen(profile, new LibraryState("", 0, null, null, 0, null, 0, LibraryInstallFilter.All), null, game.Id);
                    await Shot("library-grid", 1.5);
                    // 4. The library as a list, filtered by platform.
                    _libraryGrid = false;
                    ShowLibraryScreen(profile, new LibraryState("", 0, null, null, 0, "PlayStation 2", 0, LibraryInstallFilter.All));
                    await Shot("library-list", 1.2);
                    // 5. The filters window over the library.
                    _viewOptions?.Invoke(null);
                    await Shot("library-filters", 0.8);
                    CloseAllWindows();
                    _libraryGrid = true;
                    // 6. The game details: the art behind, the 3D box, the figures, Play and the tabs.
                    ShowMetadata(profile, game, () => ShowGrid(profile));
                    await Shot("details", 1.8);
                    // 7. «Más…» of the game details.
                    _detailsSelectTab?.Invoke("More");
                    await Shot("details-more", 0.6);
                    // 8. A window of the game details («Mis datos del juego») in the library's look.
                    ShowMetadata(profile, game, () => ShowGrid(profile));
                    await Wait(0.6);
                    var personalButton = FindChildrenIn<Button>(_interfaceBrowser!).Single(button => button.Name == "PersonalDetails");
                    ShowPersonalGameDetails(profile, game, personalButton, _ => { });
                    await Shot("details-window", 0.8);
                    CloseAllWindows();
                    // 9. A page of the library: where a game comes from.
                    ShowImportMenu(() => ShowLibrary(profile));
                    await Shot("import", 0.8);
                    // 10. The game's resources, and adding a local file and an HTTPS link to them.
                    ShowResources(profile, game, () => ShowLibrary(profile));
                    await Shot("resources", 0.8);
                    ShowResourceImport(profile, game, null, () => ShowLibrary(profile));
                    await Shot("resource-file", 0.8);
                    ShowLinkDownload(profile, game, () => ShowLibrary(profile));
                    await Shot("resource-link", 0.8);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R12: the Settings screen, a window and a confirmation over it, and the quick settings, five captures ----
                if (set == "settings")
                {
                    prefix = "r12";
                    var game = Game("ps1-multi-01");
                    CloseAllWindows();
                    ShowGrid(profile, -1, game.Id);
                    await Wait(1.0);
                    // 1. Display and accessibility, with the values that change in place.
                    ShowSettings(profile, "SettingsDisplay", "DisplayTextSize");
                    await Shot("display", 0.6);
                    // 2. Interfaces: the startup interface and the options of the active interface.
                    ShowSettings(profile, "SettingsInterfaces", "SettingsStartup");
                    await Shot("interfaces", 0.6);
                    // 3. A window of Settings, centred over it.
                    ShowSettings(profile, "SettingsResources", "ResourcesPerInterface");
                    await Wait(0.4);
                    FindChildrenIn<UniversalRow>(_interfaceBrowser!).First(row => row.Name == "ResourcesPerInterface").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("window", 0.8);
                    CloseAllWindows();
                    // 4. A small centred confirmation, no longer a Godot dialog.
                    ShowSettings(profile, "SettingsResources", "ResourcesRegion");
                    await Wait(0.4);
                    ConfirmDisabledResources(_ => { }, FindChildrenIn<UniversalRow>(_interfaceBrowser!).First(row => row.Name == "ResourcesRegion"));
                    await Shot("confirmation", 0.8);
                    CloseAllWindows();
                    // 5. The quick settings of the universal menu with the graphics window.
                    _settingsExit = null;
                    _settingsView = null;
                    ShowGrid(profile, -1, game.Id);
                    await Wait(1.0);
                    // 2026-12-18: the menu's root page (the profile, the quick settings as tiles, the sections in groups),
                    // Switch user with two more profiles, and a tile's window over it.
                    ShowUniversalMenu(profile, null);
                    await Shot("menu", 0.9);
                    if (_menu is { } shownMenu)
                        FinishMenuClose(shownMenu);
                    foreach (string other in new[] { "Ana", "Invitado" })
                        _store.CreateAndActivate(other, profile.Settings);
                    _store.Activate(profile.Id);
                    profile = _store.GetActiveProfile()!;
                    ShowUniversalMenu(profile, null, "profiles");
                    await Shot("menu-profiles", 0.9);
                    if (_menu is { } profilesMenu)
                        FinishMenuClose(profilesMenu);
                    ShowUniversalMenu(profile, null);
                    await Wait(0.8);
                    ShowGraphicsQuick(profile, FindChildrenIn<Button>(_menu!.Side).First(tile => tile.Name == "UniversalGraphics"));
                    await Shot("quick-graphics", 0.8);
                    CloseAllWindows();
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R11: the television and the trailers in the three interfaces, five captures ----
                // The "trailer" is generated here: a slow pan over the Hades test art, without network or outside files.
                if (set == "tv")
                {
                    prefix = "r11";
                    var game = Game("ps1-multi-01");
                    using var strip = (Image)hero.Duplicate();
                    const int videoWidth = 480, videoHeight = 270, fps = 12, frames = 96;
                    strip.Resize(Math.Max(videoWidth + 64, strip.GetWidth() * videoHeight / Math.Max(1, strip.GetHeight())), videoHeight, Image.Interpolation.Lanczos);
                    strip.Convert(Image.Format.Rgb8);
                    byte[] pixels = strip.GetData();
                    int stripWidth = strip.GetWidth();
                    string trailer = Path.Combine(generated, "Hades prueba trailer.avi");
                    SyntheticVideo.WriteAvi(trailer, videoWidth, videoHeight, fps, frames / (double)fps, audio: true, paint: (frame, x, y) =>
                    {
                        int at = (y * stripWidth + x + frame * (stripWidth - videoWidth) / frames) * 3;
                        return pixels[at] << 16 | pixels[at + 1] << 8 | pixels[at + 2];
                    });
                    long videoId = _database.Videos.AddLocal(game.Id, trailer, VideoKind.Trailer);
                    var videoPreferences = _database.GetVideoPreferences(profile.Id);
                    CloseAllWindows();
                    async Task Watch(Action open, double wait)
                    {
                        open();
                        await Wait(0.6);
                        if (AllPopups().FirstOrDefault(panel => panel.Name == "VideoPicker" && panel.Visible) is { } picker)
                            FindChildrenIn<UniversalRow>(picker).First(row => row.Name == "VideoPickerItem0").EmitSignal(BaseButton.SignalName.Pressed);
                        await Wait(wait);
                        _lastInputMs = Time.GetTicksMsec();
                    }
                    void Shelf() => _interface!.Videos!(_interface.Surface);
                    // 1. The widescreen CRT on its wooden unit, close up, with the player's panel beside it.
                    ShowShelf(profile, game.Platform, game.Id);
                    await Wait(1.2);
                    await Watch(Shelf, 2.2);
                    await Shot("crt-widescreen", 0.4);
                    // 2. Switching on: the bright line opening into the picture.
                    var screen = (ShaderMaterial)FindChildrenIn<MeshInstance3D>(_interfaceBrowser!).First(node => node.Name == "ShelfTelevisionScreen").MaterialOverride;
                    screen.SetShaderParameter("closing", false);
                    screen.SetShaderParameter("power", 0.18f);
                    await Shot("crt-power-on", 0.05);
                    _back?.Invoke();
                    await Wait(1.4);
                    // 3. The OLED panel with its reflection.
                    _database.SaveVideoPreferences(profile.Id, videoPreferences with { Television = TelevisionStyle.Modern });
                    ShowShelf(profile, game.Platform, game.Id);
                    await Wait(1.2);
                    await Watch(Shelf, 2.4);
                    await Shot("oled", 0.4);
                    _back?.Invoke();
                    await Wait(1.2);
                    _database.SaveVideoPreferences(profile.Id, videoPreferences);
                    // 4. The Grid: the trailer takes the presentation's place on top.
                    ShowGrid(profile, -1, game.Id);
                    await Wait(1.2);
                    await Watch(() => _interface!.Videos!(_interface.Surface), 2.0);
                    await Shot("grid-presentation", 0.4);
                    _back?.Invoke();
                    await Wait(0.6);
                    // 5. The XMB: the trailer full screen, with its own controls.
                    ShowXmb(profile, XmbVideosKey, videoId);
                    await Wait(1.2);
                    _interface?.Play?.Invoke();
                    await Wait(2.0);
                    _lastInputMs = Time.GetTicksMsec();
                    await Shot("xmb-player", 0.4);
                    _back?.Invoke();
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R6: the XMB with the same test games, at most five captures ----
                if (set == "xmb")
                {
                    prefix = "r6";
                    // The Hades test art as each game's icon, logo and background.
                    foreach (var (key, id) in ids.Where(item => item.Key.StartsWith("ps2-") || item.Key.StartsWith("switch-") || item.Key.StartsWith("gamecube-")))
                    {
                        _database.Resources.Import(id, ResourceKind.Icon, Path.Combine(folder, "header.jpg"));
                        _database.Resources.Import(id, ResourceKind.Logo, Path.Combine(folder, "logo.png"));
                        _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
                    }
                    // The original platform logos come with the program (2026-12-17).
                    _xmbLogos.Clear();
                    _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default);
                    CloseAllWindows();
                    ShowXmb(profile, ShelfStore.PlatformKey("PlayStation 2"), ids["ps2-05"]);
                    await Shot("bar-and-column", 1.4);
                    await Shot("presentation", 3.4);
                    _viewOptions?.Invoke(null);
                    await Shot("options-menu", 0.8);
                    _back?.Invoke();
                    _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default with { Theme = XmbTheme.Dark });
                    ShowXmb(profile, ShelfStore.PlatformKey("Nintendo Switch"), ids["switch-04"]);
                    await Shot("dark-theme", 1.4);
                    _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default with { Theme = XmbTheme.Classic });
                    ShowXmb(profile, ShelfStore.PlatformKey("GameCube"), ids["gamecube-03"]);
                    await Wait(1.2);
                    _interface?.Play?.Invoke();
                    await Shot("launch", 0.3);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- 2026-12-17: the clocks of the Shelf on top of the bookcase and on the wall, and a print kept on the base ----
                if (set == "clocks")
                {
                    prefix = "clocks";
                    var shelves = _database.Shelves;
                    shelves.SavePreferences(profile.Id, shelves.GetPreferences(profile.Id) with { Zoom = ShelfZoom.Normal });
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.2);
                    var placedClocks = new (ShelfClock Clock, float X, float Y)[]
                    {
                        (new ShelfClock { Model = ShelfClockModel.Alarm }, 150, 0.5f),
                        (new ShelfClock { Model = ShelfClockModel.Flip, Digital = new GridClock { Use24Hour = true } }, 520, 0.5f),
                        (new ShelfClock { Model = ShelfClockModel.Screen, Digital = new GridClock { Style = GridClockStyle.Circular } }, 900, 0.5f),
                        (new ShelfClock { Model = ShelfClockModel.Desk, Analog = new GridAnalogClock { Style = GridAnalogStyle.Elegant } }, 1250, 0.5f),
                        (new ShelfClock { Model = ShelfClockModel.Wall, Analog = new GridAnalogClock { Style = GridAnalogStyle.Retro } }, -1000, 0.6f)
                    };
                    string printPath = Path.Combine(generated, "clocks-print.png");
                    capsule.SavePng(printPath);
                    var added = placedClocks.Select(entry => shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Clock, null, entry.X, entry.Y, clock: entry.Clock)).ToList();
                    // A large framed print pushed past the right end and the top of the base: it is kept inside.
                    added.Add(shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, _database.GridMedia.Import(printPath), ShelfStore.MaxDecorationX, 1,
                        ShelfDecorationFinish.Framed, 1.5f));
                    // The Shelf opened again knows them all: each is fitted beside the others.
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    foreach (long id in added)
                    {
                        var item = shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
                        if ((_shelfFitDecoration ?? throw new InvalidOperationException("The Shelf's limits are not available.")).Invoke(item) is { } fitted)
                            shelves.PlaceDecoration(profile.Id, fitted);
                        var placedItem = shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
                        GD.Print($"PS1 gallery: {placedItem.Kind} {placedItem.Clock?.Model} {placedItem.Place} at {placedItem.X} mm, {placedItem.Y:0.00}, ×{placedItem.Scale:0.00}.");
                    }
                    async Task<Control> Open(ShelfZoom zoom, ShelfDayCycle cycle)
                    {
                        shelves.SavePreferences(profile.Id, shelves.GetPreferences(profile.Id) with { Zoom = zoom, DayCycle = cycle });
                        CloseAllWindows();
                        ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                        await Wait(1.0);
                        return _interface!.Surface;
                    }
                    void Repeat(Control target, string action, int times)
                    {
                        for (int step = 0; step < times; step++)
                            target.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = action, Pressed = true });
                    }
                    var clockRoom = await Open(ShelfZoom.Normal, ShelfDayCycle.Off);
                    Repeat(clockRoom, "ui_up", 12);
                    Repeat(clockRoom, "ui_left", 60);
                    await Shot("top", 2.4);
                    clockRoom = await Open(ShelfZoom.Far, ShelfDayCycle.Off);
                    Repeat(clockRoom, "ui_up", 12);
                    Repeat(clockRoom, "ui_left", 60);
                    await Shot("top-far", 2.4);
                    clockRoom.EmitSignal(Control.SignalName.GuiInput, new InputEventJoypadButton { ButtonIndex = JoyButton.LeftShoulder, Pressed = true });
                    await Shot("wall-clock", 2.4);
                    clockRoom = await Open(ShelfZoom.Far, ShelfDayCycle.Off);
                    Repeat(clockRoom, "ui_down", 12);
                    await Shot("base-limits", 2.4);
                    // The editor of the screen clock: in the edit mode at the base, Confirm places its print, Confirm again
                    // goes on to the next decorations, and Options edits the one being placed.
                    clockRoom = await Open(ShelfZoom.Normal, ShelfDayCycle.Off);
                    Repeat(clockRoom, "ui_down", 12);
                    (_gridHoldStart ?? throw new InvalidOperationException("The Shelf's edit mode is not available.")).Invoke();
                    Repeat(clockRoom, "ui_accept", 1);
                    Repeat(clockRoom, "ui_accept", 3);
                    (_interface!.Options ?? throw new InvalidOperationException("The Shelf's options are not available.")).Invoke(null);
                    await Shot("editor", 2.4);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- 2026-12-17: the last game and the time played on the Shelf: the stand with the last three cases, the
                // counters on top of the bookcase, the brass plaques on the base and the newspaper on the wall ----
                if (set == "widgets")
                {
                    prefix = "widgets";
                    var shelves = _database.Shelves;
                    // Three sessions of test games, the most recent last: the stand shows them from the most recent.
                    foreach (var (name, hours, minutes) in new[] { ("ps2-03", 50.0, 95), ("gamecube-02", 26.0, 40), ("switch-04", 2.0, 70) })
                    {
                        long session = _database.Sessions.Begin(profile.Id, ids[name], DateTimeOffset.Now.AddHours(-hours));
                        _database.Sessions.Observe(session, new SessionObservation(DateTimeOffset.Now.AddHours(-hours), DateTimeOffset.Now.AddHours(-hours).AddMinutes(minutes)));
                        _database.Sessions.Close(session);
                    }
                    var placedWidgets = new (GridWidgetKind Kind, ShelfWidgetLook Look, float X, float Y, float Scale)[]
                    {
                        (GridWidgetKind.LastGame, new ShelfWidgetLook { LastGame = ShelfLastGameModel.Stand, Count = ShelfWidgetLook.MaxGames }, 0, 0.5f, 0.62f),
                        (GridWidgetKind.PlayTime, new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Counter, Counter = new GridPlayTime { Format = PlayTimeFormat.Minutes } }, 420, 0.5f, 0.7f),
                        (GridWidgetKind.PlayTime, new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Scoreboard }, 620, 0.5f, 0.7f),
                        (GridWidgetKind.PlayTime, new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Screen, Counter = new GridPlayTime { Style = PlayTimeStyle.Synthwave, Period = PlayTimePeriod.Week } }, 820, 0.5f, 0.75f),
                        (GridWidgetKind.LastGame, new ShelfWidgetLook(), 250, 0.5f, 1f),
                        (GridWidgetKind.PlayTime, new ShelfWidgetLook { Counter = new GridPlayTime { Period = PlayTimePeriod.Month } }, 700, 0.5f, 1f),
                        (GridWidgetKind.PlayTime, new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Newspaper }, -1000, 0.6f, 1f)
                    };
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    var added = placedWidgets.Select(entry => shelves.AddStoredDecoration(profile.Id, entry.Kind, null, entry.X, entry.Y, scale: entry.Scale, look: entry.Look)).ToList();
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    foreach (long id in added)
                    {
                        var item = shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
                        if ((_shelfFitDecoration ?? throw new InvalidOperationException("The Shelf's limits are not available.")).Invoke(item) is { } fitted)
                            shelves.PlaceDecoration(profile.Id, fitted);
                        var placedItem = shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
                        GD.Print($"PS1 gallery: {placedItem.Kind} {placedItem.Look?.LastGame}/{placedItem.Look?.PlayTime} {placedItem.Place} at {placedItem.X} mm, {placedItem.Y:0.00}, ×{placedItem.Scale:0.00}.");
                    }
                    async Task<Control> Open(ShelfZoom zoom)
                    {
                        shelves.SavePreferences(profile.Id, shelves.GetPreferences(profile.Id) with { Zoom = zoom, DayCycle = ShelfDayCycle.Off });
                        CloseAllWindows();
                        ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                        await Wait(1.0);
                        return _interface!.Surface;
                    }
                    void Repeat(Control target, string action, int times)
                    {
                        for (int step = 0; step < times; step++)
                            target.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = action, Pressed = true });
                    }
                    var room = await Open(ShelfZoom.Normal);
                    Repeat(room, "ui_up", 14);
                    Repeat(room, "ui_left", 6);
                    await Shot("stand", 2.6);
                    room = await Open(ShelfZoom.Normal);
                    Repeat(room, "ui_up", 14);
                    Repeat(room, "ui_right", 8);
                    await Shot("counters", 2.6);
                    room = await Open(ShelfZoom.Far);
                    Repeat(room, "ui_up", 14);
                    Repeat(room, "ui_left", 8);
                    await Shot("newspaper", 2.6);
                    room = await Open(ShelfZoom.Normal);
                    Repeat(room, "ui_down", 14);
                    await Shot("plaques", 2.4);
                    // The editor of the screen counter: from the edit mode on top of the bookcase, Confirm places it and
                    // Options edits it.
                    room = await Open(ShelfZoom.Normal);
                    Repeat(room, "ui_up", 14);
                    (_gridHoldStart ?? throw new InvalidOperationException("The Shelf's edit mode is not available.")).Invoke();
                    Repeat(room, "ui_right", 8);
                    Repeat(room, "ui_accept", 1);
                    (_interface!.Options ?? throw new InvalidOperationException("The Shelf's options are not available.")).Invoke(null);
                    await Shot("editor", 2.4);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- 2026-12-17: posters on the wall pushed to its limits, seen from the four views at the farthest zoom ----
                if (set == "wall")
                {
                    prefix = "wall";
                    _database.Shelves.SavePreferences(profile.Id, _database.Shelves.GetPreferences(profile.Id) with { Zoom = ShelfZoom.Far });
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.2);
                    string Stored(string name, Image image)
                    {
                        string path = Path.Combine(generated, name + ".png");
                        image.SavePng(path);
                        return _database.GridMedia.Import(path);
                    }
                    // Each poster starts beyond a corner of the wall; the Shelf moves it to the nearest place in view.
                    var posters = new (string Name, Image Image, ShelfDecorationFinish Finish, float X, float Y)[]
                    {
                        ("wall-capsule", capsule, ShelfDecorationFinish.Framed, ShelfStore.MinWallX, 1),
                        ("wall-logo-left", logo, ShelfDecorationFinish.Sticker, ShelfStore.MinWallX, 0),
                        ("wall-header", header, ShelfDecorationFinish.Framed, 1500, 1),
                        ("wall-hero", hero, ShelfDecorationFinish.Plain, ShelfStore.MaxDecorationX, 1),
                        ("wall-logo-right", logo, ShelfDecorationFinish.Sticker, ShelfStore.MaxDecorationX, 0)
                    };
                    foreach (var poster in posters)
                    {
                        long id = _database.Shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, Stored(poster.Name, poster.Image), poster.X, poster.Y,
                            poster.Finish, 1, ShelfDecorationPlace.Wall);
                        var item = _database.Shelves.Decorations(profile.Id).Single(entry => entry.Id == id);
                        if ((_shelfFitDecoration ?? throw new InvalidOperationException("The wall's limits are not available.")).Invoke(item) is { } fitted)
                            _database.Shelves.PlaceDecoration(profile.Id, fitted);
                        else
                            _database.Shelves.DeleteDecoration(profile.Id, id);
                        GD.Print($"PS1 gallery: {poster.Name} {(_database.Shelves.Decorations(profile.Id).FirstOrDefault(entry => entry.Id == id) is { } placed ? $"at {placed.X} mm, {placed.Y:0.00}" : "without room")}.");
                    }
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    var wallRoom = _interface!.Surface;
                    void Zone(JoyButton shoulder) => wallRoom.EmitSignal(Control.SignalName.GuiInput, new InputEventJoypadButton { ButtonIndex = shoulder, Pressed = true });
                    await Shot("bookcase", 2.0);
                    // The highest shelf, at its left end: the view that reaches highest on the wall.
                    for (int step = 0; step < 12; step++)
                        wallRoom.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = "ui_up", Pressed = true });
                    for (int step = 0; step < 60; step++)
                        wallRoom.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = "ui_left", Pressed = true });
                    await Shot("bookcase-top", 2.0);
                    Zone(JoyButton.LeftShoulder);
                    await Shot("television", 2.4);
                    Zone(JoyButton.RightShoulder);
                    Zone(JoyButton.RightShoulder);
                    await Shot("records", 2.4);
                    for (int step = 0; step < 3; step++)
                        wallRoom.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = "ui_up", Pressed = true });
                    await Shot("turntable", 2.4);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- 2026-12-16: «Editar interfaz» of the XMB (its band at the right) and of the Shelf (beside the room) ----
                if (set == "menus")
                {
                    // 2026-12-23: the side menu with the look of the Shelf and of the XMB: the root page and a section.
                    prefix = "menu";
                    _systemAudio = new SmokeAudio { Master = 0.32f };
                    void Select(string option) => _menu!.Options.Single(item => item.Name == option).GrabFocus();
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.2);
                    ShowUniversalMenu(profile, null);
                    await Wait(0.5);
                    Select("UniversalAudio");
                    await Shot("shelf-volume", 0.8);
                    OpenMenuPage("library", forward: true);
                    await Shot("shelf-library", 0.8);
                    CloseUniversalMenu(instant: true);
                    _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default);
                    ShowXmb(profile, ShelfStore.PlatformKey("PlayStation 2"), ids["ps2-05"]);
                    await Wait(1.2);
                    ShowUniversalMenu(profile, null);
                    await Wait(0.5);
                    Select("UniversalMusic");
                    await Shot("xmb-music", 0.8);
                    Select("UniversalGraphics");
                    await Shot("xmb-quality", 0.8);
                    OpenMenuPage("library", forward: true);
                    await Shot("xmb-library", 0.8);
                    CloseUniversalMenu(instant: true);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                if (set == "editpanels")
                {
                    prefix = "edit";
                    _database.Xmb.SavePreferences(profile.Id, XmbPreferences.Default);
                    CloseAllWindows();
                    ShowXmb(profile, ShelfStore.PlatformKey("PlayStation 2"), ids["ps2-05"]);
                    await Wait(1.2);
                    (_interface?.EditInterface ?? throw new InvalidOperationException("Editar interfaz is not available.")).Invoke(null);
                    await Shot("xmb-theme", 1.4);
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.2);
                    (_interface?.EditInterface ?? throw new InvalidOperationException("Editar interfaz is not available.")).Invoke(null);
                    await Wait(0.6);
                    var shelfPanel = AllPopups().Last(panel => panel.Name == "ShelfEditInterface" && panel.Visible);
                    FindChildrenIn<Button>(shelfPanel).Single(button => button.Name == "ShelfEditTabRoom").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("shelf-room", 2.0);
                    // 2026-12-17: the rug seen from the lower camera, and the television's options at the right.
                    FindChildrenIn<GridStepper>(shelfPanel).Single(item => item.Name == "ShelfEditRugMaterial").GrabFocus();
                    await Shot("shelf-floor", 2.0);
                    FindChildrenIn<Button>(shelfPanel).Single(button => button.Name == "ShelfEditTabTelevision").EmitSignal(BaseButton.SignalName.Pressed);
                    await Shot("shelf-television", 2.6);
                    CloseAllWindows();
                    // The bookcase with its included logos and wood, without the panel.
                    await Shot("shelf-plaques", 1.6);
                    // 2026-12-17: the base below the lowest shelf with its decorations, and a game lifted in the edit mode.
                    _database.Shelves.AddDecoration(profile.Id, GridWidgetKind.Clock, null, 250, 0.5f);
                    // 2026-12-17: the game's logo as a die-cut sticker and its capsule as a framed print, beside the widgets.
                    string stickerImage = Path.Combine(generated, "shelf-sticker.png");
                    logo.SavePng(stickerImage);
                    _database.Shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, _database.GridMedia.Import(stickerImage), 600, 0.55f,
                        ShelfDecorationFinish.Sticker, 1f);
                    string printImage = Path.Combine(generated, "shelf-print.png");
                    capsule.SavePng(printImage);
                    _database.Shelves.AddStoredDecoration(profile.Id, GridWidgetKind.Image, _database.GridMedia.Import(printImage), 950, 0.5f,
                        ShelfDecorationFinish.Framed, 1f);
                    _database.Shelves.AddDecoration(profile.Id, GridWidgetKind.LastGame, null, 1300, 0.4f);
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    var room = _interface!.Surface;
                    void Send(string action)
                    {
                        room.EmitSignal(Control.SignalName.GuiInput, new InputEventAction { Action = action, Pressed = true });
                    }
                    for (int step = 0; step < 12; step++)
                        Send("ui_down");
                    await Shot("shelf-base", 1.6);
                    for (int step = 0; step < 2; step++)
                        Send("ui_up");
                    (_gridHoldStart ?? throw new InvalidOperationException("The Shelf's edit mode is not available.")).Invoke();
                    Send("ui_accept");
                    Send("ui_right");
                    await Shot("shelf-edit-lift", 1.6);
                    // The decoration editor over the base, with the sticker it edits in view.
                    CloseAllWindows();
                    ShowShelf(profile, "PlayStation 2", ids["ps2-05"]);
                    await Wait(1.0);
                    room = _interface!.Surface;
                    for (int step = 0; step < 12; step++)
                        Send("ui_down");
                    Send("ui_right");
                    _gridHoldStart!.Invoke();
                    Send("ui_accept");
                    (_interface.Options ?? throw new InvalidOperationException("The Shelf's options are not available.")).Invoke(null);
                    await Shot("shelf-decoration-editor", 2.0);
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                // ---- R5: the Shelf room with the same test games, at most five captures ----
                if (set == "shelf")
                {
                    prefix = "r5";
                    // A few games lose their file, so the shelf shows them dimmed.
                    foreach (string missing in new[] { "ps2-06", "ps2-07", "switch-03", "n64-04" })
                        File.Delete(Path.Combine(games, missing + ".rom"));
                    var ps2 = _database.Library.ListAll(profile.Id).Single(game => game.Id == ids["ps2-05"]);
                    _library.SavePersonalDetails(profile.Id, ps2.Id, new PersonalGameDetails(true, 4, GameStatus.Playing));
                    // A test logo for the PS2 plaque and a test poster for the wall, both marked as test resources.
                    string plaqueLogo = await Compose("shelf-logo", new Vector2I(360, 120), root =>
                    {
                        var text = new Label { Text = "LOGO\nDE PRUEBA", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                            Size = new Vector2(360, 120) };
                        text.AddThemeFontSizeOverride("font_size", 40);
                        root.AddChild(text);
                    });
                    _database.Shelves.SetLogo(ShelfStore.PlatformKey("PlayStation 2"), plaqueLogo);
                    string poster = await Compose("shelf-poster", new Vector2I(600, 840), root =>
                    {
                        Picture(root, capsule, new Rect2(0, 0, 600, 760));
                        var stamp = new Label { Text = Stamp, Position = new Vector2(16, 780), Size = new Vector2(568, 40), HorizontalAlignment = HorizontalAlignment.Center };
                        root.AddChild(stamp);
                    });
                    _database.Shelves.AddDecoration(profile.Id, GridWidgetKind.Image, poster, 1400, 0.2f);
                    async Task Room(string name, string preset, ShelfZoom zoom, string game, double seconds = 2.2)
                    {
                        var preferences = _database.Shelves.GetPreferences(profile.Id).WithPreset(ShelfRoomPresets.Find(preset)!) with { Zoom = zoom };
                        _database.Shelves.SavePreferences(profile.Id, preferences);
                        CloseAllWindows();
                        ShowShelf(profile, ShelfStore.PlatformKey(Game(game).Platform), ids[game]);
                        await Shot(name, seconds);
                    }
                    await Room("study-normal", "study", ShelfZoom.Normal, "ps2-05");
                    await Room("study-far", "study", ShelfZoom.Far, "n64-02");
                    await Room("study-near", "study", ShelfZoom.Near, "gamecube-03");
                    await Room("living-day", "living", ShelfZoom.Normal, "switch-04");
                    await Room("night-lamps", "night", ShelfZoom.Far, "pc-bigbox-02");
                    GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                    GetTree().Quit();
                    return;
                }
                foreach (var item in formats)
                {
                    var format = PhysicalFormats.Find(item.Format)!;
                    await Inspect(item.Name, yaw: 32, pitch: 8);
                    await Shot(item.Name + "-front-spine");
                    Turn(148, 8);
                    await Shot(item.Name + "-back-spine", 0.6);
                    if (format.Template is PhysicalTemplate.CodeCard or PhysicalTemplate.VirtualCase && format.Media == PhysicalMedia.None)
                    {
                        if (format.Template == PhysicalTemplate.VirtualCase)
                        {
                            Turn(-14, 18);
                            Press("InspectionOpen");
                            await Shot(item.Name + "-open", 1.8);
                        }
                        continue;
                    }
                    bool box = format.Template == PhysicalTemplate.CardboardBox;
                    Turn(box ? -24 : -14, box ? 18 : item.Leaf ? 22 : 16);
                    Press("InspectionOpen");
                    await Shot(item.Name + "-open", 1.8);
                    Press("InspectionMedia");
                    await Shot(item.Name + "-medium-leaves", 0.3);
                    await Shot(item.Name + "-medium-centre", 1.6);
                    if (item.Leaf)
                    {
                        Press("InspectionMedia");
                        await Shot(item.Name + "-disc-2-centre", 2.4);
                    }
                    if (item.Manual)
                    {
                        Press("InspectionMedia");
                        await Shot(item.Name + "-manual-centre", 2.6);
                    }
                    Press("InspectionOpen");
                    await Shot(item.Name + "-closed-again", 2.8);
                }
                CloseInspection();
                GD.Print("PROJECT_LAUNCHER_GALLERY_OK");
                GetTree().Quit();
                return;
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
