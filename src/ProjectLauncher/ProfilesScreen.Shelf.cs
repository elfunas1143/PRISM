using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const float ShelfPitch = 1.45f;
    private const float ShelfCardPitch = 0.24f;
    private const float ShelfFirstCard = 0.48f;
    private const float ShelfCardHeight = 0.88f;

    private void ShowShelf(LauncherProfile active, string? initialPlatform = null, long initialGame = 0)
    {
        var browser = BeginInterface(active, "ShelfBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Shelf);
        var selector = new Button { Text = T("Interfaces", "Interfaces") };
        selector.Pressed += () => ShowInterfaceSelector(active, selector);
        tools.AddChild(selector);
        tools.MoveChild(selector, 1);
        Control surface = BuildShelf(browser, active, active.Settings.Display, preview: false, initialPlatform, initialGame, library, details);
        ConnectInterfaceToolbar(tools, surface);
        surface.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Shelf, browser, surface, "ShelfTutorial",
            T($"Arriba y abajo cambian de estante. Izquierda y derecha recorren los juegos. Confirma para jugar. Usa {ToolbarShortcut()} para enfocar la barra superior, donde Ficha abre los datos del juego.",
                $"Up and down change shelves. Left and right browse games. Confirm to play. Use {ToolbarShortcut()} to focus the toolbar, where Details opens the game information."));
    }

    private Control BuildShelf(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview,
        string? initialPlatform = null, long initialGame = 0, Button? libraryButton = null, Button? detailsButton = null)
    {
        var rows = _library.CountByPlatform().ToArray();
        bool samples = preview && rows.Length == 0;
        if (samples)
            rows = [("Windows", 3), (T("Consola", "Console"), 2)];

        var surface = new SubViewportContainer
        {
            Name = "ShelfNavigation", Stretch = true, MouseTarget = true, ClipContents = true,
            FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 100)
        };
        browser.AddChild(surface);
        var viewport = new SubViewport { Name = "ShelfViewport", OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        surface.AddChild(viewport);
        var scene = new Node3D { Name = "ShelfScene" };
        viewport.AddChild(scene);
        var camera = new Camera3D { Name = "ShelfCamera", Projection = Camera3D.ProjectionType.Orthogonal, Current = true, Size = 3.6f };
        scene.AddChild(camera);
        var light = new DirectionalLight3D { RotationDegrees = new Vector3(-34, -20, 0), LightEnergy = 1.15f };
        scene.AddChild(light);
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("171512"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("fff0dd"), AmbientLightEnergy = 0.58f
        })
            environment.Environment = settings;
        scene.AddChild(environment);

        var details = new HBoxContainer();
        var title = new Label
        {
            Name = "ShelfSelectedTitle", SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        var platformLabel = new Label { Name = "ShelfSelectedPlatform", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        details.AddChild(title);
        details.AddChild(platformLabel);
        browser.AddChild(details);
        Label? launchStatus = null;
        if (!preview)
        {
            browser.AddChild(new Label { Text = T("Barra superior · ", "Toolbar · ") + ToolbarShortcut() });
            launchStatus = AddLaunchStatus(browser);
        }

        var rack = new Node3D { Name = "ShelfGeometry" };
        scene.AddChild(rack);
        using var wood = new StandardMaterial3D { AlbedoColor = display.HighContrast ? new Color("a4a4a4") : new Color("936344"), Roughness = 0.83f };
        using var walls = new StandardMaterial3D { AlbedoColor = display.HighContrast ? new Color("242424") : new Color("53483e"), Roughness = 0.95f };
        int rowCount = Math.Max(1, rows.Length);
        int largestRow = rows.Length == 0 ? 0 : rows.Max(row => row.Count);
        float width = Math.Max(2.35f, ShelfFirstCard * 2 + largestRow * ShelfCardPitch);
        float lowest = RowY(rowCount - 1);
        float height = -lowest + ShelfPitch + 0.9f;
        ShelfBox(scene, new Vector3(width + 4, height, 0.18f), new Vector3(width / 2, lowest + height / 2 - 0.2f, -0.89f), walls);
        ShelfBox(scene, new Vector3(width + 4, 0.18f, 5.5f), new Vector3(width / 2, lowest - 0.40f, 1.65f), walls);
        foreach (float edge in new[] { -1.40f, width + 1.40f })
            ShelfBox(scene, new Vector3(0.18f, height, 4.4f), new Vector3(edge, lowest + height / 2 - 0.2f, 1.29f), walls);
        ShelfBox(scene, new Vector3(width, 0.27f, 0.77f), new Vector3(width / 2, lowest - 0.19f, 0.02f), wood);
        ShelfBox(scene, new Vector3(width, 0.17f, 0.71f), new Vector3(width / 2, ShelfPitch, 0), wood);
        foreach (float edge in new[] { 0f, width })
            ShelfBox(scene, new Vector3(0.17f, -lowest + ShelfPitch, 0.71f), new Vector3(edge, (lowest + ShelfPitch) / 2, 0), wood);

        var library = new Dictionary<string, IReadOnlyList<GameEntry>>();
        int row = initialPlatform is null ? rows.Length / 2 : Array.FindIndex(rows, item => item.Name == initialPlatform);
        row = Math.Max(0, row);
        int column = rows.Length == 0 ? 0 : rows[row].Count / 2;
        Vector2? dragOrigin = null;
        Vector2 dragTravel = Vector2.Zero;
        bool dragged = false;
        if (libraryButton is not null)
            libraryButton.Pressed += () => ShowLibrary(profile!, returnTo: ReturnToSelection());

        if (rows.Length > 0 && initialGame != 0)
        {
            var games = Entries(row);
            column = Enumerable.Range(0, games.Count).FirstOrDefault(index => games[index].Id == initialGame);
        }

        surface.GuiInput += input =>
        {
            if (rows.Length == 0)
                return;
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                Move(0, -1);
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                Move(0, 1);
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                Move(-1, 0);
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                Move(1, 0);
            else if (input.IsActionPressed("ui_accept"))
            {
                surface.AcceptEvent();
                Open();
                return;
            }
            else if (input is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    surface.GrabFocus();
                    dragOrigin = button.Position;
                    dragTravel = Vector2.Zero;
                    dragged = false;
                }
                else if (dragOrigin is Vector2 origin)
                {
                    dragOrigin = null;
                    if (!dragged && origin.DistanceTo(button.Position) <= 8)
                    {
                        surface.AcceptEvent();
                        Pick(button.Position);
                        return;
                    }
                }
            }
            else if (input is InputEventMouseMotion motion && dragOrigin is not null && motion.ButtonMask.HasFlag(MouseButtonMask.Left))
            {
                dragTravel += motion.Relative;
                if (Mathf.Abs(dragTravel.X) >= 46)
                {
                    dragged = true;
                    Move(0, -Math.Sign(dragTravel.X));
                    dragTravel.X = 0;
                }
                if (Mathf.Abs(dragTravel.Y) >= 65)
                {
                    dragged = true;
                    Move(-Math.Sign(dragTravel.Y), 0);
                    dragTravel.Y = 0;
                }
            }
            else if (input is InputEventMouseButton { Pressed: true } scroll && scroll.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                Move(scroll.ButtonIndex == MouseButton.WheelUp ? -1 : 1, 0);
            else
                return;
            surface.AcceptEvent();
        };

        surface.Resized += Render;
        Render();
        if (detailsButton is not null)
        {
            detailsButton.Disabled = rows.Length == 0;
            detailsButton.Pressed += () => OpenDetails();
            _inspect = () =>
            {
                if (rows.Length > 0)
                    ShowInspection(profile!, Entries(row)[column], surface);
            };
        }
        return surface;

        IReadOnlyList<GameEntry> Entries(int shelf)
        {
            string platform = rows[shelf].Name;
            if (!library.TryGetValue(platform, out var entries))
            {
                entries = samples
                    ? Enumerable.Range(0, rows[shelf].Count).Select(index => new GameEntry(0, GameSource.Rom, "",
                        T($"Juego de ejemplo {index + 1}", $"Sample game {index + 1}"), platform, "")).ToArray()
                    : _library.ListByPlatform(platform);
                library.Add(platform, entries);
            }
            return entries;
        }

        void Move(int vertical, int horizontal)
        {
            int targetRow = Math.Clamp(row + vertical, 0, rows.Length - 1);
            int targetColumn = Math.Clamp(column + horizontal, 0, rows[targetRow].Count - 1);
            Select(targetRow, targetColumn);
        }

        void Select(int targetRow, int targetColumn)
        {
            if (row == targetRow && column == targetColumn)
                return;
            row = targetRow;
            column = targetColumn;
            Render();
        }

        void Pick(Vector2 local)
        {
            Vector3 start = camera.ProjectRayOrigin(local);
            Vector3 direction = camera.ProjectRayNormal(local);
            if (Mathf.IsZeroApprox(direction.Z))
                return;
            Vector3 point = start + direction * ((0.31f - start.Z) / direction.Z);
            int hitRow = Mathf.RoundToInt(-(point.Y - 0.55f) / ShelfPitch);
            int hitColumn = Mathf.RoundToInt((point.X - ShelfFirstCard) / ShelfCardPitch);
            if (hitRow < 0 || hitRow >= rows.Length || hitColumn < 0 || hitColumn >= rows[hitRow].Count
                || Mathf.Abs(point.Y - (RowY(hitRow) + 0.55f)) > ShelfCardHeight / 2
                || Mathf.Abs(point.X - CardX(hitColumn)) > 0.10f)
                return;
            if (hitRow == row && hitColumn == column)
                Open();
            else
                Select(hitRow, hitColumn);
        }

        void Open()
        {
            if (preview || rows.Length == 0 || launchStatus is null)
                return;
            PlayGame(profile!, Entries(row)[column], surface, launchStatus, () => { });
        }

        void OpenDetails()
        {
            if (preview || rows.Length == 0)
                return;
            ShowMetadata(profile!, Entries(row)[column], ReturnToSelection());
        }

        Action ReturnToSelection()
        {
            string? platform = rows.Length > 0 ? rows[row].Name : null;
            long game = rows.Length > 0 ? Entries(row)[column].Id : 0;
            return () => ShowShelf(profile!, platform, game);
        }

        void Render()
        {
            foreach (var node in rack.GetChildren())
            {
                rack.RemoveChild(node);
                node.QueueFree();
            }
            // These materials are rebuilt with the visible portion of the rack; meshes retain their own references.
            using var board = new StandardMaterial3D { AlbedoColor = display.HighContrast ? new Color("a4a4a4") : new Color("936344"), Roughness = 0.83f };
            using var idle = new StandardMaterial3D { AlbedoColor = display.HighContrast ? new Color("e2e2e2") : new Color("63727a"), Roughness = 0.72f };
            using var accent = new StandardMaterial3D { AlbedoColor = display.HighContrast ? new Color("ffff38") : new Color("f3ae65"), Roughness = 0.65f };
            float x = rows.Length == 0 ? width / 2 : CardX(column);
            float y = RowY(row) + 0.64f;
            camera.LookAtFromPosition(new Vector3(x + 0.33f, y + 0.40f, 7.2f), new Vector3(x, y, 0), Vector3.Up);
            int first = Math.Max(0, row - 2);
            int last = Math.Min(rowCount - 1, row + 2);
            float aspect = surface.Size.X / Math.Max(1f, surface.Size.Y);
            int radius = Mathf.CeilToInt(camera.Size * Math.Clamp(aspect, 1f, 4f) / ShelfCardPitch / 2) + 2;
            radius = Math.Clamp(radius, 12, 36);
            for (int shelf = first; shelf <= last; shelf++)
            {
                float elevation = RowY(shelf);
                ShelfBox(rack, new Vector3(width, 0.15f, 0.72f), new Vector3(width / 2, elevation, 0), board);
                if (rows.Length == 0)
                    continue;
                var engraved = new Label3D
                {
                    Text = rows[shelf].Name, FontSize = 36, PixelSize = 0.004f,
                    Position = new Vector3(x, elevation + 0.01f, 0.365f), Modulate = new Color("291c14"), OutlineSize = 0
                };
                rack.AddChild(engraved);
                for (int slot = Math.Max(0, column - radius); slot < Math.Min(rows[shelf].Count, column + radius + 1); slot++)
                {
                    bool selected = shelf == row && slot == column;
                    ShelfBox(rack, new Vector3(0.183f, ShelfCardHeight, 0.41f),
                        new Vector3(CardX(slot), elevation + 0.54f, selected ? 0.20f : 0.02f), selected ? accent : idle);
                }
            }
            if (rows.Length == 0)
            {
                title.Text = T("Biblioteca vacía · Importa juegos desde Biblioteca.", "Library is empty · Import games from Library.");
                return;
            }
            GameEntry game = Entries(row)[column];
            title.Text = game.Title;
            platformLabel.Text = $"{rows[row].Name} · {column + 1}/{rows[row].Count}";
            if (!samples && (profile is null || profile.Settings.Resources.Allows(LauncherInterface.Shelf, ResourceKind.Spine)))
            {
                using var spine = LoadPresentationArt(game.Id, ResourceKind.Spine);
                if (spine is not null)
                    AddSpine(rack, new Vector3(x, RowY(row) + 0.54f, 0.407f), spine);
            }
        }
    }

    private static float RowY(int row) => -row * ShelfPitch;
    private static float CardX(int column) => ShelfFirstCard + column * ShelfCardPitch;

    private static void ShelfBox(Node3D parent, Vector3 size, Vector3 position, StandardMaterial3D material)
    {
        using var mesh = new BoxMesh { Size = size };
        parent.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = position });
    }

    private static void AddSpine(Node3D parent, Vector3 position, Texture2D texture)
    {
        using var mesh = new QuadMesh { Size = new Vector2(0.165f, 0.81f) };
        using var material = new StandardMaterial3D { AlbedoTexture = texture, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        parent.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = position });
    }
}
