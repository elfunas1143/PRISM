using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    // One unit is 100 mm, as in the inspection contract, so boxes keep the real size of their format.
    private const float ShelfMm = 0.01f;
    private const float ShelfBoard = 0.22f;
    private const float ShelfSide = 0.25f;
    private const float ShelfBaseHeight = 3.4f;
    private const float ShelfOutset = 0.45f;
    private const float ShelfTvZone = 15f;
    private const float ShelfMusicZone = 10f;
    private const int ShelfSpineCacheLimit = 256;
    private static readonly float[] ShelfZoomSizes = [5.5f, 8f, 12f];

    private enum ShelfMode { Browse, MoveGame, MoveShelf, Decorate }

    /// <summary>Leaves a move or decoration mode of the Shelf; false when the Shelf is already browsing.</summary>
    private Func<bool>? _shelfCancelMode;

    /// <summary>Opens the Shelf on <paramref name="initialShelf"/> (a shelf key or name) and <paramref name="initialGame"/>.</summary>
    private void ShowShelf(LauncherProfile active, string? initialShelf = null, long initialGame = 0)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "ShelfBrowser", LauncherInterface.Shelf);
        Control surface = BuildShelf(browser, active, active.Settings.Display, preview: false, initialShelf, initialGame);
        var exit = _back;
        _back = () =>
        {
            if (_shelfCancelMode?.Invoke() == true)
                return;
            exit?.Invoke();
        };
        surface.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Shelf, browser, surface, "ShelfTutorial", InterfaceTutorialText(LauncherInterface.Shelf));
    }

    private string InspectShortcut() => ShortcutHint(ShortcutAction.Inspect);

    private string OptionsShortcut() => ShortcutHint(ShortcutAction.ViewOptions);

    private Control BuildShelf(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview,
        string? initialShelf = null, long initialGame = 0)
    {
        long profileId = profile?.Id ?? 0;
        var preferences = preview ? ShelfPreferences.Default : _database.Shelves.GetPreferences(profileId);
        IReadOnlyList<ShelfRow> rows = [];
        ShelfLayout layout = null!;
        bool samples = false;
        // Art and its material per game face, bounded; evicted entries release their textures and materials at once
        // instead of waiting for the garbage collector, so browsing a large library does not pile up video memory.
        var spines = new Dictionary<long, StandardMaterial3D?>();
        var artUse = new Dictionary<long, int>();
        int renderCount = 0;
        var boxMaterials = new Dictionary<(PhysicalLook, bool), StandardMaterial3D>();
        StandardMaterial3D BoxMaterial(PhysicalAssignment assignment, GameEntry game, bool contrast)
        {
            var look = PhysicalLooks.For(assignment.Format, game.Platform, assignment.Region);
            if (!boxMaterials.TryGetValue((look, contrast), out var material))
                boxMaterials[(look, contrast)] = material = ShelfBoxMaterial(look, contrast);
            return material;
        }
        var mode = ShelfMode.Browse;
        int row = 0, column = -1, decoration = -1;
        IReadOnlyList<ShelfDecoration> decorations = [];
        // The record cabinet beside the shelf is a second zone: right from the end of a shelf enters it.
        var records = new ShelfRecords(this, display.HighContrast, display.ReduceMotion);
        bool inRecords = false;
        // The television at the left of the room plays the game's videos; the camera faces it while one plays.
        ShelfTelevision? television = null;
        bool watching = false;

        var stage = new Control { Name = "ShelfStage", SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 100), ClipContents = true };
        browser.AddChild(stage);
        var surface = new SubViewportContainer
        {
            Name = "ShelfNavigation", Stretch = true, MouseTarget = true, ClipContents = true, FocusMode = FocusModeEnum.All,
            AccessibilityName = T("Librero", "Shelf")
        };
        stage.AddChild(surface);
        surface.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var viewport = new SubViewport { Name = "ShelfViewport", OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        surface.AddChild(viewport);
        var scene = new Node3D { Name = "ShelfScene" };
        viewport.AddChild(scene);
        var camera = new Camera3D { Name = "ShelfCamera", Projection = Camera3D.ProjectionType.Orthogonal, Current = true, Size = ShelfZoomSizes[1], Far = 120 };
        // The camera glides to each new framing in a quarter of a second, or jumps with reduced motion. Where it is
        // going is kept as metadata ("goal", "goal_size") for the code that needs the final framing.
        Tween? cameraMove = null;
        bool cameraPlaced = false;
        Vector2 shownCentre = Vector2.Zero;
        Transform3D cameraGoal = Transform3D.Identity;
        float cameraGoalSize = ShelfZoomSizes[1];
        // Floating panels are placed where the selection will be once the camera arrives.
        Vector2 Project(Vector3 point)
        {
            if (cameraMove is null || !cameraMove.IsRunning())
                return camera.UnprojectPosition(point);
            var (transform, size) = (camera.Transform, camera.Size);
            camera.Transform = cameraGoal;
            camera.Size = cameraGoalSize;
            var projected = camera.UnprojectPosition(point);
            camera.Transform = transform;
            camera.Size = size;
            return projected;
        }
        scene.AddChild(camera);
        var lighting = new ShelfLighting(scene);
        var room = new Node3D { Name = "ShelfRoom" };
        scene.AddChild(room);
        var rack = new Node3D { Name = "ShelfGeometry" };
        scene.AddChild(rack);
        var decor = new Node3D { Name = "ShelfDecorations" };
        scene.AddChild(decor);

        // The floating panel follows the selected box; its buttons play directly or open the inspection.
        // Only its buttons take the mouse, so clicks on the boxes it overlaps still reach the shelf.
        var panel = new PanelContainer { Name = "ShelfInfoPanel", MouseFilter = MouseFilterEnum.Ignore };
        using (var style = new StyleBoxFlat { BgColor = display.HighContrast ? Colors.Black : new Color(0.07f, 0.07f, 0.09f, 0.88f),
            BorderColor = display.HighContrast ? Colors.Yellow : new Color("f3ae65"), ContentMarginLeft = 12, ContentMarginRight = 12,
            ContentMarginTop = 8, ContentMarginBottom = 8 })
        {
            style.SetBorderWidthAll(2);
            style.SetCornerRadiusAll(6);
            panel.AddThemeStyleboxOverride("panel", style);
        }
        stage.AddChild(panel);
        var info = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(info);
        var title = new Label { Name = "ShelfSelectedTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(260, 0) };
        // Wrapped labels measure their height at their current width: with the title's width from the start, the card
        // does not grow tall before the first layout.
        var platformLabel = new Label { Name = "ShelfSelectedPlatform", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(260, 0) };
        var facts = new Label { Name = "ShelfSelectedFacts", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(260, 0) };
        // A screen reader describes the shelf with the selected game, its format and its facts.
        Callable.From(() =>
        {
            if (IsInstanceValid(surface) && surface.IsInsideTree() && title.IsInsideTree())
                surface.AccessibilityDescribedByNodes = [surface.GetPathTo(title), surface.GetPathTo(platformLabel), surface.GetPathTo(facts)];
        }).CallDeferred();
        facts.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 4));
        info.AddChild(title);
        info.AddChild(platformLabel);
        info.AddChild(facts);
        var actions = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        info.AddChild(actions);
        var playButton = new Button { Name = "ShelfPlay", Text = T("Jugar", "Play"), FocusMode = FocusModeEnum.None };
        var inspectButton = new Button { Name = "ShelfInspect", Text = T("Inspeccionar caja", "Inspect box"), FocusMode = FocusModeEnum.None };
        var videosButton = new Button { Name = "ShelfVideos", Text = T("Vídeos", "Videos"), FocusMode = FocusModeEnum.None };
        actions.AddChild(playButton);
        actions.AddChild(inspectButton);
        actions.AddChild(videosButton);
        actions.Visible = !preview;

        // Floating controls above the turntable, in step with the global player.
        var deckPanel = new PanelContainer { Name = "ShelfTurntableControls", Visible = false };
        using (var deckStyle = new StyleBoxFlat { BgColor = display.HighContrast ? Colors.Black : new Color(0.05f, 0.05f, 0.07f, 0.82f),
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 })
        {
            deckStyle.SetCornerRadiusAll(6);
            deckPanel.AddThemeStyleboxOverride("panel", deckStyle);
        }
        stage.AddChild(deckPanel);
        var deckRow = new HBoxContainer();
        deckPanel.AddChild(deckRow);
        Button DeckButton(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text, FocusMode = FocusModeEnum.None };
            button.Pressed += () => { pressed(); surface.GrabFocus(); };
            deckRow.AddChild(button);
            return button;
        }
        DeckButton("ShelfDeckPrevious", "⏮", () => _music.Previous());
        var deckToggle = DeckButton("ShelfDeckToggle", "⏯", () => _music.Toggle());
        DeckButton("ShelfDeckNext", "⏭", () => _music.Next());
        var deckTitle = new Label { Name = "ShelfDeckTitle", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(160, 0) };
        deckRow.AddChild(deckTitle);

        // The mode hint and the launch status float over the room, so the 3D scene fills the whole window (R1).
        var notes = new VBoxContainer { Name = "ShelfNotes", MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(notes);
        notes.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        notes.GrowVertical = GrowDirection.Begin;
        notes.OffsetLeft = 24;
        notes.OffsetRight = -24;
        notes.OffsetBottom = preview ? -8 : -52;
        var hint = new Label { Name = "ShelfModeHint", AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        hint.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 4));
        notes.AddChild(hint);
        Label? launchStatus = null;
        if (!preview)
            launchStatus = AddLaunchStatus(notes);
        foreach (var note in notes.GetChildren().OfType<Label>())
        {
            note.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
            note.AddThemeConstantOverride("shadow_offset_x", 1);
            note.AddThemeConstantOverride("shadow_offset_y", 1);
        }

        var clock = new Godot.Timer { Name = "ShelfClock", WaitTime = 30, Autostart = true };
        stage.AddChild(clock);
        clock.Timeout += () =>
        {
            lighting.Apply(preferences, display.HighContrast);
            RefreshWidgets();
        };

        Vector2? dragOrigin = null;
        Vector2 dragTravel = Vector2.Zero;
        bool dragged = false;

        Load();
        SelectInitial();

        surface.GuiInput += input =>
        {
            if (mode == ShelfMode.Decorate)
            {
                if (Decorate(input))
                    surface.AcceptEvent();
                return;
            }
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                Horizontal(-1);
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                Horizontal(1);
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                Vertical(-1);
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                Vertical(1);
            else if (input.IsActionPressed("ui_accept"))
            {
                surface.AcceptEvent();
                if (mode == ShelfMode.Browse)
                    Play();
                else
                    EndMode();
                return;
            }
            else if (ZoomStep(input) is int step and not 0)
                Zoom(step);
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
                    Horizontal(-Math.Sign(dragTravel.X));
                    dragTravel.X = 0;
                }
                if (Mathf.Abs(dragTravel.Y) >= 65)
                {
                    dragged = true;
                    Vertical(-Math.Sign(dragTravel.Y));
                    dragTravel.Y = 0;
                }
            }
            else if (input is InputEventMouseButton { Pressed: true } scroll && scroll.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                if (scroll.CtrlPressed)
                    Zoom(scroll.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
                else
                    Vertical(scroll.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            }
            else
                return;
            surface.AcceptEvent();
        };

        surface.Resized += Render;
        Render();
        if (!preview)
        {
            void Follow()
            {
                if (!IsInstanceValid(surface))
                    return;
                records.Follow(force: false);
                RenderDeck();
                if (inRecords)
                    RenderPanel();
            }
            _music.Changed += Follow;
            surface.TreeExiting += () => _music.Changed -= Follow;
        }
        playButton.Pressed += () => { surface.GrabFocus(); Play(); };
        inspectButton.Pressed += () => { surface.GrabFocus(); Inspect(); };
        videosButton.Pressed += () => { surface.GrabFocus(); OpenVideos(surface); };
        if (!preview)
        {
            _inspect = Inspect;
            _shelfCancelMode = () =>
            {
                if (!IsInstanceValid(surface) || mode == ShelfMode.Browse)
                    return false;
                EndMode();
                return true;
            };
            // Every Shelf dialog returns the focus to the shelf when it closes.
            RegisterInterface(new InterfaceContext(profile!, LauncherInterface.Shelf, surface,
                () => !inRecords && !samples && mode == ShelfMode.Browse ? Selected()?.Game : null,
                () => !samples && mode == ShelfMode.Browse && (inRecords ? (records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is not null : Selected() is not null),
                OpenDetails, ReturnToSelection)
            {
                Play = Play,
                Videos = OpenVideos,
                InterfaceActions = ShelfActions
            });
        }
        return surface;

        void Load()
        {
            if (preview && _library.CountByPlatform().Count == 0)
            {
                samples = true;
                var sample = (string platform, int count, int offset) => Enumerable.Range(0, count)
                    .Select(index => new GameEntry(-(offset + index + 1), GameSource.Rom, "", T($"Juego de ejemplo {offset + index + 1}", $"Sample game {offset + index + 1}"), platform, ""))
                    .ToArray();
                rows = [new ShelfRow("sample:pc", "Windows", null, sample("Windows", 3, 0)), new ShelfRow("sample:console", T("Consola", "Console"), null, sample("PlayStation", 2, 3))];
                layout = ShelfLayout.Build(rows, rows.SelectMany(item => item.Games).ToDictionary(game => game.Id, game =>
                {
                    var format = PhysicalFormats.Propose(game, new GameDetails());
                    return new PhysicalAssignment(format, format.Capacity > 0 ? 1 : 0, false, format);
                }));
            }
            else
            {
                rows = _database.Shelves.Rows(profileId);
                layout = ShelfLayout.Build(rows, _database.PhysicalFormats.AssignMany(rows.SelectMany(item => item.Games).DistinctBy(game => game.Id).ToArray()));
            }
            decorations = preview ? [] : _database.Shelves.Decorations(profileId);
            BuildRoom();
            BuildDecorations();
            lighting.Apply(preferences, display.HighContrast);
        }

        void SelectInitial()
        {
            row = 0;
            if (initialShelf is not null)
                row = Math.Max(0, rows.ToList().FindIndex(item => item.Key == initialShelf
                    || string.Equals(item.Name, initialShelf, StringComparison.CurrentCultureIgnoreCase)));
            else if (rows.Count > 0)
            {
                // Without a previous selection the Shelf opens in its central zone, on a shelf that has games.
                row = rows.Count / 2;
                if (rows[row].Games.Count == 0 && rows.ToList().FindIndex(item => item.Games.Count > 0) is int filled and >= 0)
                    row = filled;
            }
            if (rows.Count == 0)
            {
                column = -1;
                return;
            }
            var slots = layout.Lines[row].Slots;
            column = slots.Count == 0 ? -1 : slots.Count / 2;
            if (initialGame != 0 && slots.ToList().FindIndex(slot => slot.Game.Id == initialGame) is int found and >= 0)
                column = found;
        }

        ShelfSlot? Selected() => rows.Count > 0 && column >= 0 && column < layout.Lines[row].Slots.Count ? layout.Lines[row].Slots[column] : null;

        float Units(float millimetres) => millimetres * ShelfMm;
        float Pitch() => Units(layout.RowHeight) + ShelfBoard;
        float Rest(int line) => ShelfBaseHeight + (Math.Max(1, rows.Count) - 1 - line) * Pitch();
        float Top() => ShelfBaseHeight + Math.Max(1, rows.Count) * Pitch();
        float Width() => Units(layout.Width);
        float Depth() => Units(layout.Depth);
        float Ceiling() => Math.Max(Top() + 4f, 16f);
        (float Left, float Right) Walls() => (-ShelfTvZone - 1f, Width() + ShelfMusicZone + 1f);

        void BuildRoom()
        {
            foreach (var node in room.GetChildren())
            {
                room.RemoveChild(node);
                node.QueueFree();
            }
            var furniture = ShelfSurfaceMaterial(preferences.Furniture, display.HighContrast, "a4a4a4", 2.5f);
            var walls = ShelfSurfaceMaterial(preferences.Walls, display.HighContrast, "242424", 6f);
            var floor = ShelfSurfaceMaterial(preferences.Floor, display.HighContrast, "3a3a3a", 4f);
            float width = Width(), depth = Depth(), top = Top(), ceiling = Ceiling();
            var (left, right) = Walls();
            float back = -depth / 2 - 0.3f;
            ShelfBox(room, "ShelfBackWall", new Vector3(right - left, ceiling + 1, 0.2f), new Vector3((left + right) / 2, ceiling / 2 - 0.5f, back - 0.1f), walls);
            ShelfBox(room, "ShelfFloor", new Vector3(right - left, 0.2f, 16f), new Vector3((left + right) / 2, -0.1f, back + 8f), floor);
            ShelfBox(room, "ShelfLeftWall", new Vector3(0.2f, ceiling + 1, 16f), new Vector3(left - 0.1f, ceiling / 2 - 0.5f, back + 8f), walls);
            ShelfBox(room, "ShelfRightWall", new Vector3(0.2f, ceiling + 1, 16f), new Vector3(right + 0.1f, ceiling / 2 - 0.5f, back + 8f), walls);
            // Furniture: back panel, sides, top, decorative base and one board under each upper shelf.
            ShelfBox(room, "ShelfBackPanel", new Vector3(width + 2 * ShelfSide, top, 0.08f), new Vector3(width / 2, top / 2, -depth / 2 - 0.04f), furniture);
            foreach (var (name, x) in new[] { ("ShelfLeftSide", -ShelfSide / 2), ("ShelfRightSide", width + ShelfSide / 2) })
                ShelfBox(room, name, new Vector3(ShelfSide, top, depth), new Vector3(x, top / 2, 0), furniture);
            ShelfBox(room, "ShelfTop", new Vector3(width + 2 * ShelfSide, ShelfBoard, depth), new Vector3(width / 2, top - ShelfBoard / 2, 0), furniture);
            ShelfBox(room, "ShelfBase", new Vector3(width, ShelfBaseHeight, depth), new Vector3(width / 2, ShelfBaseHeight / 2, 0), furniture);
            for (int line = 0; line < rows.Count - 1; line++)
                ShelfBox(room, $"ShelfBoard{line}", new Vector3(width, ShelfBoard, depth), new Vector3(width / 2, Rest(line) - ShelfBoard / 2, 0), furniture);
            // The TV stands at its place on the left and the music cabinet beside the shelf; they gain their media in
            // later phases.
            var dark = PhysicalMaterial(new Color("111216"), display.HighContrast, 0.35f);
            television = new ShelfTelevision(room, preview ? VideoPreferences.Default : _database.GetVideoPreferences(profileId), display.HighContrast,
                display.ReduceMotion, furniture, back, preview ? null : LoadPackageModel("tv"));
            if (preview)
            {
                var cabinet = ShelfBox(room, "ShelfMusicCabinet", new Vector3(8f, 9f, 4f), new Vector3(width + 5f, 4.5f, back + 2.2f), furniture);
                using var turntable = new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.5f, Height = 0.12f };
                cabinet.AddChild(new MeshInstance3D { Name = "ShelfTurntable", Mesh = turntable, MaterialOverride = dark, Position = new Vector3(0, 4.56f, 0) });
            }
            else
                records.Build(room, new Vector3(width + 5f, 4.5f, back + 2.2f),
                    ShelfSurfaceMaterial(_database.Music.GetPreferences(profileId).Cabinet, display.HighContrast, "a4a4a4", 2.5f));
            var window = new MeshInstance3D { Name = "ShelfWindow", Position = new Vector3(width + 5f, Math.Min(ceiling - 3.5f, 13f), back + 0.02f) };
            using (var pane = new QuadMesh { Size = new Vector2(7f, 4.5f) })
                window.Mesh = pane;
            room.AddChild(window);
            lighting.Window = window;
            lighting.Room = new Aabb(new Vector3(left, 0, back), new Vector3(right - left, ceiling, 16f));
        }

        void BuildDecorations()
        {
            foreach (var node in decor.GetChildren())
            {
                decor.RemoveChild(node);
                node.QueueFree();
            }
            float z = Depth() / 2 + 0.01f;
            for (int index = 0; index < decorations.Count; index++)
            {
                var item = decorations[index];
                var holder = new Node3D
                {
                    Name = $"ShelfDecoration{item.Id}",
                    Position = new Vector3(Math.Min(Units(item.X), Width()), 0.3f + item.Y * (ShelfBaseHeight - 0.6f), z + index * 0.002f),
                    RotationDegrees = new Vector3(0, 0, -item.Rotation), Scale = Vector3.One * item.Scale
                };
                decor.AddChild(holder);
                bool selected = mode == ShelfMode.Decorate && index == decoration;
                if (item.Kind == GridWidgetKind.Image && LoadGridMedia(item.Media, profile?.Settings.Display.ReduceMotion ?? true) is var (frames, delays))
                {
                    float aspect = frames[0].GetWidth() / (float)Math.Max(1, frames[0].GetHeight());
                    var size = aspect >= 1 ? new Vector2(2.2f, 2.2f / aspect) : new Vector2(2.2f * aspect, 2.2f);
                    if (selected)
                        ShelfPlate(holder, "ShelfDecorationFocus", size + Vector2.One * 0.25f, -0.001f, display.HighContrast ? Colors.Yellow : new Color("f3ae65"));
                    var material = new StandardMaterial3D { AlbedoTexture = frames[0], Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                    using var quad = new QuadMesh { Size = size };
                    holder.AddChild(new MeshInstance3D { Name = "ShelfDecorationImage", Mesh = quad, MaterialOverride = material });
                    if (frames.Length > 1)
                        AnimateDecoration(holder, material, frames, delays);
                }
                else if (item.Kind != GridWidgetKind.Image)
                {
                    if (selected)
                        ShelfPlate(holder, "ShelfDecorationFocus", new Vector2(3.05f, 1.35f), -0.001f, display.HighContrast ? Colors.Yellow : new Color("f3ae65"));
                    ShelfPlate(holder, "ShelfDecorationPlate", new Vector2(2.8f, 1.1f), 0, display.HighContrast ? Colors.Black : new Color(0.08f, 0.08f, 0.1f));
                    holder.AddChild(new Label3D
                    {
                        Name = "ShelfDecorationText", Text = WidgetText(profile!, new GridWidget(item.Id, item.Kind, null)), FontSize = 40, PixelSize = 0.006f,
                        Position = new Vector3(0, 0, 0.003f), Modulate = Colors.White, Width = 2.6f / 0.006f,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart
                    });
                }
            }
        }

        void AnimateDecoration(Node3D holder, StandardMaterial3D material, Texture2D[] frames, float[] delays)
        {
            int frame = 0;
            var timer = new Godot.Timer { Name = "ShelfDecorationAnimation", WaitTime = Math.Max(0.02f, delays[0]), Autostart = true };
            holder.AddChild(timer);
            timer.Timeout += () =>
            {
                frame = (frame + 1) % frames.Length;
                material.AlbedoTexture = frames[frame];
                timer.WaitTime = Math.Max(0.02f, delays[frame]);
            };
        }

        void RefreshWidgets()
        {
            foreach (var item in decorations.Where(item => item.Kind != GridWidgetKind.Image))
            {
                if (decor.GetNodeOrNull<Label3D>($"ShelfDecoration{item.Id}/ShelfDecorationText") is { } text)
                    text.Text = WidgetText(profile!, new GridWidget(item.Id, item.Kind, null));
            }
        }

        void Render()
        {
            renderCount++;
            // Boxes still in view are kept and moved instead of being rebuilt: with thousands of games each step used
            // to recreate every visible box (F12-06). Everything else in the rack is rebuilt.
            var kept = new Dictionary<long, MeshInstance3D>();
            foreach (var node in rack.GetChildren())
            {
                // A game shown on several shelves (collections) keeps only one box to reuse.
                if (node is MeshInstance3D old && old.HasMeta("game") && old.HasMeta("art") && kept.TryAdd((long)old.GetMeta("game"), old))
                    continue;
                rack.RemoveChild(node);
                node.QueueFree();
            }
            float size = watching && television is not null ? television.Body.Y * 1.45f : ShelfZoomSizes[(int)preferences.Zoom];
            float aspect = Math.Clamp(surface.Size.X / Math.Max(1f, surface.Size.Y), 0.5f, 4f);
            float halfHeight = size / 2, halfWidth = halfHeight * aspect;
            Vector2 focus = Focus();
            var (left, right) = Walls();
            float x = Clamp(focus.X, left + halfWidth, right - halfWidth);
            float y = Clamp(focus.Y, -0.6f + halfHeight, Ceiling() - halfHeight);
            // While a video plays the camera faces the television squarely, even when a wide window shows past the wall.
            if (watching)
                (x, y) = (focus.X, focus.Y);
            // The turntable is seen from above so the record on the platter shows.
            float elevation = inRecords && records.Row == ShelfRecords.Turntable ? 16f : 2.2f;
            var goal = new Transform3D(Basis.Identity, new Vector3(x + 1.8f, y + elevation, 40f)).LookingAt(new Vector3(x, y, 0), Vector3.Up);
            cameraMove?.Kill();
            cameraMove = null;
            bool glide = cameraPlaced && !display.ReduceMotion && !preview && camera.IsInsideTree()
                && (camera.Transform.Origin.DistanceTo(goal.Origin) > 0.01f || !Mathf.IsEqualApprox(camera.Size, size));
            // While gliding, the boxes between the old and the new framing stay built.
            var from = shownCentre;
            float spanWidth = Math.Max(halfWidth, camera.Size / 2 * aspect), spanHeight = Math.Max(halfHeight, camera.Size / 2);
            if (glide)
            {
                cameraMove = camera.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                cameraMove.TweenProperty(camera, "transform", goal, 0.25);
                cameraMove.TweenProperty(camera, "size", size, 0.25);
            }
            else
            {
                camera.Transform = goal;
                camera.Size = size;
            }
            cameraGoal = goal;
            cameraGoalSize = size;
            camera.SetMeta("goal", goal.Origin);
            camera.SetMeta("goal_size", size);
            cameraPlaced = true;
            shownCentre = new Vector2(x, y);
            float cullLeft = glide ? Math.Min(x, from.X) - spanWidth : x - halfWidth, cullRight = glide ? Math.Max(x, from.X) + spanWidth : x + halfWidth;
            float cullBottom = glide ? Math.Min(y, from.Y) - spanHeight : y - halfHeight, cullTop = glide ? Math.Max(y, from.Y) + spanHeight : y + halfHeight;

            var accent = PhysicalMaterial(display.HighContrast ? new Color("ffff38") : new Color("f3ae65"), false, 0.6f);
            var engraving = display.HighContrast ? Colors.White : new Color("2a1c12");
            for (int line = 0; line < rows.Count; line++)
            {
                float rest = Rest(line);
                if (rest > cullTop + 1 || rest + Units(layout.RowHeight) < cullBottom - 1)
                    continue;
                // The shelf name is engraved on the front edge of the board it stands on.
                rack.AddChild(new Label3D
                {
                    Name = $"ShelfName{line}", Text = rows[line].Name + (rows[line].Collection is { } collection
                        ? collection.Automatic ? T(" · colección automática", " · automatic collection") : T(" · colección", " · collection") : ""),
                    FontSize = 34, PixelSize = 0.0045f, OutlineSize = 0, Modulate = engraving,
                    Position = new Vector3(Clamp(x - halfWidth + 2.2f, 1.6f, Math.Max(1.6f, Width() - 1.6f)), rest - ShelfBoard / 2, Depth() / 2 + 0.003f),
                    HorizontalAlignment = HorizontalAlignment.Left
                });
                var (first, last) = layout.Visible(line, (cullLeft - 1) / ShelfMm, (cullRight + 1) / ShelfMm);
                for (int index = first; index <= last; index++)
                {
                    var slot = layout.Lines[line].Slots[index];
                    bool selected = line == row && index == column && mode != ShelfMode.MoveShelf && !inRecords;
                    float boxDepth = Units(slot.Depth);
                    float z = Depth() / 2 - 0.05f - boxDepth / 2 + (selected ? ShelfOutset : 0);
                    var shellSize = new Vector3(Units(slot.Thickness), Units(slot.Height), boxDepth);
                    var shellPosition = new Vector3(Units(slot.Center), rest + Units(slot.Height) / 2, z);
                    var shellMaterial = selected && mode == ShelfMode.MoveGame ? accent : BoxMaterial(slot.Assignment, slot.Game, display.HighContrast);
                    var artMaterial = Art(slot.Game, slot.FaceOut ? ResourceKind.FrontCover : ResourceKind.Spine);
                    string artKey = $"{slot.FaceOut}:{artMaterial?.GetInstanceId() ?? 0}";
                    if (kept.Remove(slot.Game.Id, out var reused) && reused.Mesh is BoxMesh reusedMesh && reusedMesh.Size.IsEqualApprox(shellSize)
                        && (string)reused.GetMeta("art") == artKey)
                    {
                        reused.Position = shellPosition;
                        reused.MaterialOverride = shellMaterial;
                        if (reused.GetNodeOrNull("ShelfSelection") is { } marker)
                        {
                            reused.RemoveChild(marker);
                            marker.QueueFree();
                        }
                        if (selected)
                            ShelfBox(reused, "ShelfSelection", new Vector3(Units(slot.Thickness) + 0.06f, 0.05f, 0.05f),
                                new Vector3(0, -Units(slot.Height) / 2 - 0.05f, boxDepth / 2), accent);
                        continue;
                    }
                    if (reused is not null)
                    {
                        rack.RemoveChild(reused);
                        reused.QueueFree();
                    }
                    var box = ShelfBox(rack, $"ShelfBox{slot.Game.Id}", shellSize, shellPosition, shellMaterial);
                    box.SetMeta("game", slot.Game.Id);
                    box.SetMeta("art", artKey);
                    // The visible face takes its art, or stays empty when there is none.
                    if (artMaterial is not null)
                    {
                        using var quad = new QuadMesh { Size = new Vector2(Units(slot.Thickness), Units(slot.Height)) };
                        box.AddChild(new MeshInstance3D
                        {
                            Name = slot.FaceOut ? "ShelfCover" : "ShelfSpine", Mesh = quad, Position = new Vector3(0, 0, boxDepth / 2 + 0.002f),
                            MaterialOverride = artMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                        });
                    }
                    if (selected)
                        ShelfBox(box, "ShelfSelection", new Vector3(Units(slot.Thickness) + 0.06f, 0.05f, 0.05f),
                            new Vector3(0, -Units(slot.Height) / 2 - 0.05f, boxDepth / 2), accent);
                }
                if (mode == ShelfMode.MoveShelf && line == row)
                    ShelfBox(rack, "ShelfMovingShelf", new Vector3(Width(), 0.08f, 0.08f), new Vector3(Width() / 2, rest + Units(layout.RowHeight) - 0.1f, Depth() / 2), accent);
            }
            TrimArt();
            foreach (var unused in kept.Values)
            {
                rack.RemoveChild(unused);
                unused.QueueFree();
            }
            if (!preview)
                records.RenderSleeves(inRecords);
            RenderPanel();
            RenderDeck();
        }

        void RenderDeck()
        {
            deckPanel.Visible = !preview && _music.Active && mode != ShelfMode.Decorate && !watching;
            if (!deckPanel.Visible)
                return;
            deckToggle.Text = _music.Playing ? "⏸" : "▶";
            deckTitle.Text = _music.Track?.Title ?? "";
            deckPanel.ResetSize();
            var point = Project(new Vector3(records.Center.X - 1.2f, records.Top + 2.2f, records.Center.Z));
            deckPanel.Position = new Vector2(Clamp(point.X - deckPanel.Size.X / 2, 8, Math.Max(8, stage.Size.X - deckPanel.Size.X - 8)),
                Clamp(point.Y - deckPanel.Size.Y, 8, Math.Max(8, stage.Size.Y - deckPanel.Size.Y - 8)));
            deckPanel.Visible = !camera.IsPositionBehind(records.Center) && point.X > -deckPanel.Size.X && point.X < stage.Size.X + deckPanel.Size.X;
            // The floating panel of the selection has priority; the controls move to a free corner of the stage.
            if (panel.Visible && deckPanel.GetRect().Intersects(panel.GetRect()))
            {
                deckPanel.Visible = true;
                foreach (var corner in new[] { new Vector2(8, stage.Size.Y - deckPanel.Size.Y - 8), new Vector2(8, 8),
                    new Vector2(stage.Size.X - deckPanel.Size.X - 8, stage.Size.Y - deckPanel.Size.Y - 8) })
                {
                    deckPanel.Position = corner;
                    if (!deckPanel.GetRect().Intersects(panel.GetRect()))
                        break;
                }
            }
        }

        Vector2 Focus()
        {
            if (watching && television is not null)
                return new Vector2(television.Center.X, television.Center.Y);
            if (inRecords)
                return records.Focus();
            if (mode == ShelfMode.Decorate)
            {
                float focusX = decoration >= 0 && decoration < decorations.Count ? Units(decorations[decoration].X) : Width() / 2;
                return new Vector2(focusX, ShelfBaseHeight / 2 + 0.6f);
            }
            if (rows.Count == 0)
                return new Vector2(Width() / 2, ShelfBaseHeight + Pitch() / 2);
            float rowMiddle = Rest(row) + Units(layout.RowHeight) / 2;
            return Selected() is { } slot ? new Vector2(Units(slot.Center), rowMiddle) : new Vector2(Units(ShelfLayout.Margin) + 2f, rowMiddle);
        }

        void RenderPanel()
        {
            hint.Text = mode switch
            {
                ShelfMode.MoveGame => T("Mover juego: izquierda y derecha lo desplazan. Confirmar o Atrás terminan.", "Move game: left and right shift it. Confirm or Back finish."),
                ShelfMode.MoveShelf => T("Mover estante: arriba y abajo lo desplazan. Confirmar o Atrás terminan.", "Move shelf: up and down shift it. Confirm or Back finish."),
                ShelfMode.Decorate => decorations.Count == 0
                    ? T("La base no tiene decoraciones. Añade una desde Opciones. Atrás termina.", "The base has no decorations. Add one from Options. Back finishes.")
                    : T("Decorar: mueve con la cruceta, gira con los hombros, escala con los gatillos o + y -, Confirmar elige la siguiente y Atrás termina.",
                        "Decorate: move with the D-pad, rotate with the shoulders, scale with the triggers or + and -, Confirm picks the next one and Back finishes."),
                // While browsing, the control hints of the shell already say it (R1).
                _ => ""
            };
            hint.Visible = hint.Text.Length > 0;
            var slot = Selected();
            if (inRecords)
            {
                RenderRecordsPanel();
                return;
            }
            playButton.Text = T("Jugar", "Play");
            inspectButton.Text = T("Inspeccionar caja", "Inspect box");
            if (rows.Count == 0)
            {
                title.Text = T("Biblioteca vacía · Importa juegos desde Biblioteca.", "Library is empty · Import games from Library.");
                platformLabel.Text = facts.Text = "";
            }
            else if (slot is null)
            {
                title.Text = rows[row].Name;
                platformLabel.Text = T("Estante vacío", "Empty shelf");
                facts.Text = rows[row].Collection is { Automatic: false }
                    ? T("Añade juegos desde Opciones con otro juego seleccionado.", "Add games from Options with another game selected.") : "";
            }
            else
            {
                var game = slot.Game;
                title.Text = game.Title;
                platformLabel.Text = $"{rows[row].Name} · {column + 1}/{layout.Lines[row].Slots.Count}";
                var format = slot.Assignment.Format;
                var parts = new List<string> { $"{format.Name(_language)} · {format.Width:0.#} × {format.Height:0.#} × {format.Depth:0.#} mm" };
                if (!samples && game.Id > 0)
                {
                    if (ShelfStore.ReleaseYear(_database.Metadata.GetDetails(game.Id)) is int year)
                        parts.Add(year.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (profile is not null && _database.Sessions.Get(profile.Id, game.Id) is { Launches: > 0 } stats)
                        parts.Add(T($"{FormatPlayTime(stats.Observed)} jugado", $"{FormatPlayTime(stats.Observed)} played"));
                }
                facts.Text = string.Join("\n", parts);
            }
            playButton.Disabled = inspectButton.Disabled = videosButton.Disabled = slot is null || samples;
            videosButton.Text = slot is not null && !samples && _database.Videos.List(slot.Game.Id).Count is int count and > 0
                ? T($"Vídeos ({count})", $"Videos ({count})") : T("Vídeos", "Videos");
            panel.ResetSize();
            Vector2 anchor = slot is null
                ? new Vector2(stage.Size.X - panel.Size.X - 12, 12)
                : Project(new Vector3(Units(slot.Center) + Units(slot.Thickness) / 2,
                    Rest(row) + Units(slot.Height), Depth() / 2 + ShelfOutset)) + new Vector2(18, -panel.Size.Y / 2);
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - panel.Size.X - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - 8)));
            panel.Visible = mode != ShelfMode.Decorate && !watching;
        }

        void OpenVideos(Control opener)
        {
            if (preview || samples || inRecords || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            ShowVideoPicker(profile!, slot.Game, opener, WatchVideo, () => ShowGameVideos(profile!, slot.Game, ReturnToSelection()));
        }

        void WatchVideo(GameVideo video)
        {
            watching = true;
            Render();
            PlayVideo(profile!, video, VideoSurface.Television, surface, television: texture => television?.Show(texture), closed: () =>
            {
                // At the end the camera returns to the selected game.
                watching = false;
                if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                    return;
                Render();
                surface.GrabFocus();
            });
        }

        void RenderRecordsPanel()
        {
            hint.Visible = true;
            hint.Text = records.Row == ShelfRecords.Turntable
                ? T($"Tornamesa · Confirmar: pausa o reproducir · Izquierda y derecha: canción anterior o siguiente · {InspectShortcut()}: inspeccionar la funda actual",
                    $"Turntable · Confirm: pause or play · Left and right: previous or next song · {InspectShortcut()}: inspect the current sleeve")
                : T($"Confirmar: reproducir el álbum · {InspectShortcut()}: inspeccionar vinilo · Arriba: tornamesa · Izquierda desde el primero: juegos",
                    $"Confirm: play the album · {InspectShortcut()}: inspect record · Up: turntable · Left from the first one: games");
            var album = records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected;
            if (records.Row == ShelfRecords.Turntable)
            {
                title.Text = album?.Title ?? T("Tornamesa", "Turntable");
                platformLabel.Text = _music.Track is { } track ? $"{(_music.Playing ? "▶" : "⏸")} {track.Title}" : T("Sin disco", "No record");
                facts.Text = album is null ? T("Elige un álbum del mueble para escucharlo.", "Choose an album from the cabinet to listen to it.") : AlbumFacts(album);
                playButton.Text = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
                playButton.Disabled = !_music.Active;
            }
            else if (album is null)
            {
                title.Text = records.Row == ShelfRecords.Soundtracks ? T("Bandas sonoras", "Soundtracks") : T("Álbumes", "Albums");
                platformLabel.Text = T("Compartimento vacío", "Empty compartment");
                facts.Text = T("Importa música desde la sección Música.", "Import music from the Music section.");
                playButton.Text = T("Reproducir", "Play");
                playButton.Disabled = true;
            }
            else
            {
                title.Text = album.Title;
                platformLabel.Text = $"{(records.Row == ShelfRecords.Soundtracks ? T("Bandas sonoras", "Soundtracks") : T("Álbumes", "Albums"))} · {records.Column + 1}/{records.Compartment(records.Row).Count}";
                facts.Text = AlbumFacts(album);
                playButton.Text = T("Reproducir", "Play");
                playButton.Disabled = false;
            }
            inspectButton.Text = T("Inspeccionar vinilo", "Inspect record");
            inspectButton.Disabled = album is null;
            panel.ResetSize();
            Vector2 anchor = Project(records.Anchor()) + new Vector2(18, -panel.Size.Y / 2);
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - panel.Size.X - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - 8)));
            panel.Visible = mode != ShelfMode.Decorate;
        }

        string AlbumFacts(MusicAlbum album) => string.Join("\n", new[]
        {
            string.Join(" · ", new[] { album.Artist, album.Year }.Where(value => value.Length > 0)),
            MusicKindName(album.Kind),
            T($"{album.TrackCount} canción(es) · {MusicTime(album.DurationMs)}", $"{album.TrackCount} song(s) · {MusicTime(album.DurationMs)}")
        }.Where(value => value.Length > 0));

        // Only the art of the boxes in view is loaded, and a bounded cache keeps it while browsing nearby.
        StandardMaterial3D? Art(GameEntry game, ResourceKind kind)
        {
            if (samples || game.Id <= 0 || (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Shelf, kind)))
                return null;
            long key = kind == ResourceKind.Spine ? game.Id : -game.Id;
            artUse[key] = renderCount;
            if (spines.TryGetValue(key, out var cached))
                return cached;
            var loaded = LoadPresentationArt(game.Id, kind);
            var material = loaded is null ? null : new StandardMaterial3D { AlbedoTexture = loaded, Roughness = 0.6f };
            loaded?.Dispose();
            spines[key] = material;
            return material;
        }

        // After each render the art least recently in view goes, never the art of the current view: with thousands of
        // games one view can hold more boxes than the limit, and evicting while rendering reloaded it on each step.
        void TrimArt()
        {
            if (spines.Count <= ShelfSpineCacheLimit)
                return;
            foreach (long stale in artUse.Where(use => use.Value < renderCount).OrderBy(use => use.Value)
                .Take(spines.Count - ShelfSpineCacheLimit).Select(use => use.Key).ToList())
            {
                if (spines.Remove(stale, out var material))
                    material?.Dispose();
                artUse.Remove(stale);
            }
        }

        void ReleaseArt()
        {
            foreach (var material in spines.Values)
                material?.Dispose();
            spines.Clear();
            artUse.Clear();
        }

        void Horizontal(int step)
        {
            if (inRecords)
            {
                if (!records.Horizontal(step))
                    inRecords = rows.Count == 0;
                Render();
                return;
            }
            bool canEnter = !preview && mode == ShelfMode.Browse && step > 0;
            if (rows.Count == 0 || layout.Lines[row].Slots.Count == 0)
            {
                if (canEnter)
                    EnterRecords();
                return;
            }
            if (mode == ShelfMode.MoveShelf)
                return;
            int count = layout.Lines[row].Slots.Count;
            int target = Math.Clamp(column + step, 0, count - 1);
            if (target == column)
            {
                if (canEnter)
                    EnterRecords();
                return;
            }
            if (mode == ShelfMode.MoveGame)
            {
                long moving = layout.Lines[row].Slots[column].Game.Id;
                _database.Shelves.MoveGame(profileId, rows, rows[row].Key, column, target);
                preferences = _database.Shelves.GetPreferences(profileId);
                Reload(rows[row].Key, moving);
                return;
            }
            column = target;
            Render();
        }

        void EnterRecords()
        {
            inRecords = true;
            if (records.Row != ShelfRecords.Turntable && records.Compartment(records.Row).Count == 0
                && records.Compartment(ShelfRecords.Albums).Count > 0)
                records.Row = ShelfRecords.Albums;
            records.Column = 0;
            Render();
        }

        void Vertical(int step)
        {
            if (inRecords)
            {
                records.Vertical(step);
                Render();
                return;
            }
            if (rows.Count == 0)
                return;
            int target = Math.Clamp(row + step, 0, rows.Count - 1);
            if (target == row)
                return;
            if (mode == ShelfMode.MoveGame)
                return;
            if (mode == ShelfMode.MoveShelf)
            {
                string key = rows[row].Key;
                long game = Selected()?.Game.Id ?? 0;
                _database.Shelves.MoveRow(profileId, rows, row, target);
                preferences = _database.Shelves.GetPreferences(profileId);
                Reload(key, game);
                return;
            }
            float x = Selected()?.Center ?? ShelfLayout.Margin;
            row = target;
            column = layout.Nearest(row, x);
            Render();
        }

        void Zoom(int step)
        {
            int zoom = Math.Clamp((int)preferences.Zoom + step, 0, ShelfZoomSizes.Length - 1);
            if (zoom == (int)preferences.Zoom)
                return;
            preferences = preferences with { Zoom = (ShelfZoom)zoom };
            if (!preview)
                _database.Shelves.SavePreferences(profileId, preferences);
            Render();
        }

        void Pick(Vector2 local)
        {
            Vector3 start = camera.ProjectRayOrigin(local);
            Vector3 direction = camera.ProjectRayNormal(local);
            if (!preview && mode == ShelfMode.Browse && records.Pick(start, direction) is var (recordRow, recordColumn))
            {
                if (inRecords && records.Row == recordRow && (recordRow == ShelfRecords.Turntable || records.Column == recordColumn))
                    Play();
                else
                {
                    inRecords = true;
                    records.Row = recordRow;
                    records.Column = recordColumn;
                    Render();
                }
                return;
            }
            for (int line = 0; line < rows.Count; line++)
            {
                float rest = Rest(line);
                // Test the spine plane of the shelf, with the selected box further forward.
                foreach (float outset in new[] { ShelfOutset, 0f })
                {
                    float plane = Depth() / 2 - 0.05f + outset;
                    if (Mathf.IsZeroApprox(direction.Z))
                        return;
                    Vector3 point = start + direction * ((plane - start.Z) / direction.Z);
                    if (point.Y < rest || point.Y > rest + Units(layout.RowHeight))
                        continue;
                    int index = layout.SlotAt(line, point.X / ShelfMm);
                    if (index < 0 || point.Y > rest + Units(layout.Lines[line].Slots[index].Height))
                        continue;
                    if ((outset > 0) != (line == row && index == column))
                        continue;
                    if (line == row && index == column)
                        Play();
                    else
                    {
                        row = line;
                        column = index;
                        Render();
                    }
                    return;
                }
            }
        }

        void Play()
        {
            if (inRecords && !preview && mode == ShelfMode.Browse)
            {
                if (records.Row == ShelfRecords.Turntable)
                    _music.Toggle();
                else if (records.Selected is { } album)
                    records.Play(album);
                Render();
                return;
            }
            if (preview || samples || launchStatus is null || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            PlayGame(profile!, slot.Game, surface, launchStatus, Render);
        }

        void Inspect()
        {
            if (inRecords && !preview && mode == ShelfMode.Browse)
            {
                // During playback any album can be inspected, and the turntable inspects the current sleeve.
                if ((records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is { } album)
                    ShowVinylInspection(profile!, album, surface);
                return;
            }
            if (preview || samples || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            string key = rows[row].Key;
            ShowInspection(profile!, slot.Game, surface, closed: () =>
            {
                if (IsInstanceValid(surface) && surface.IsInsideTree())
                    Reload(key, slot.Game.Id);
            });
        }

        void OpenDetails()
        {
            if (preview || Selected() is not { } slot)
                return;
            ShowMetadata(profile!, slot.Game, ReturnToSelection());
        }

        Action ReturnToSelection()
        {
            string? key = rows.Count > 0 ? rows[row].Key : null;
            long game = Selected()?.Game.Id ?? 0;
            return () => ShowShelf(profile!, key, game);
        }

        void Reload(string? key, long game)
        {
            ReleaseArt();
            Load();
            initialShelf = key;
            initialGame = game;
            SelectInitial();
            if (mode == ShelfMode.Decorate)
                decoration = Math.Clamp(decoration, -1, decorations.Count - 1);
            BuildDecorations();
            Render();
        }

        void EndMode()
        {
            mode = ShelfMode.Browse;
            decoration = -1;
            BuildDecorations();
            Render();
        }

        void StartMode(ShelfMode next)
        {
            mode = next;
            inRecords = false;
            if (next == ShelfMode.Decorate)
                decoration = decorations.Count == 0 ? -1 : 0;
            BuildDecorations();
            Render();
            surface.GrabFocus();
        }

        bool Decorate(InputEvent input)
        {
            if (input.IsActionPressed("ui_accept"))
            {
                if (decorations.Count > 0)
                    decoration = (decoration + 1) % decorations.Count;
                BuildDecorations();
                Render();
                return true;
            }
            if (decoration < 0 || decoration >= decorations.Count)
                return false;
            var item = decorations[decoration];
            ShelfDecoration? changed = null;
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                changed = item with { X = item.X - 20 };
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                changed = item with { X = item.X + 20 };
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                changed = item with { Y = item.Y + 0.05f };
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                changed = item with { Y = item.Y - 0.05f };
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } || input is InputEventKey { Pressed: true, Keycode: Key.Q })
                changed = item with { Rotation = item.Rotation - 15 };
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } || input is InputEventKey { Pressed: true, Keycode: Key.E })
                changed = item with { Rotation = item.Rotation + 15 };
            else if (ScaleStep(input) is int scale and not 0)
                changed = item with { Scale = item.Scale * (scale > 0 ? 1.1f : 1 / 1.1f) };
            if (changed is null)
                return false;
            changed = changed with { X = Math.Min(changed.X, layout.Width) };
            var placed = _database.Shelves.PlaceDecoration(profileId, changed);
            decorations = decorations.Select(existing => existing.Id == placed.Id ? placed : existing).ToArray();
            BuildDecorations();
            Render();
            return true;
        }

        InterfaceActionSet ShelfActions(Control opener)
        {
            var actions = new List<(string Text, Action Run)>();
            var organize = new List<(string Text, Action Run)>();
            var slot = Selected();
            var current = rows.Count > 0 ? rows[row] : null;
            actions.Add((T("Vista y orden…", "View and order…"), () => ShowShelfView(opener)));
            if (slot is not null)
                organize.Add((T("Mover juego", "Move game"), () => StartMode(ShelfMode.MoveGame)));
            if (rows.Count > 1)
                actions.Add((T("Mover estante", "Move shelf"), () => StartMode(ShelfMode.MoveShelf)));
            var manual = _database.UserCollections.List(profileId).Where(item => !item.Automatic && item.Id != current?.Collection?.Id).ToArray();
            if (slot is not null && manual.Length > 0)
                organize.Add((T("Añadir a una colección…", "Add to a collection…"), () => ShowAddToCollection(profileId, opener, slot.Game, manual, () => Reload(rows[row].Key, slot.Game.Id))));
            if (slot is not null && current?.Collection is { Automatic: false } from)
                organize.Add((T("Quitar de esta colección", "Remove from this collection"), () =>
                {
                    _database.UserCollections.Remove(from.Id, slot.Game.Id);
                    Reload(current.Key, 0);
                }));
            actions.Add((T("Nueva colección…", "New collection…"), () => ShowCollectionEditor(profileId, opener, null, id => Reload(ShelfStore.CollectionKey(id), 0))));
            if (current?.Collection is { } shown)
            {
                actions.Add((T("Editar colección…", "Edit collection…"), () => ShowCollectionEditor(profileId, opener, shown, id => Reload(ShelfStore.CollectionKey(id), 0))));
                actions.Add((T("Eliminar colección…", "Delete collection…"), () => ConfirmDeleteCollection(profileId, opener, shown, () => Reload(null, 0))));
            }
            actions.Add((T("Personalizar habitación…", "Customise room…"), () => ShowShelfRoom(opener)));
            actions.Add((T("Mueble de vinilos…", "Record cabinet…"), () => ShowCabinetLook(opener)));
            actions.Add((T("Iluminación…", "Lighting…"), () => ShowShelfLighting(opener)));
            actions.Add((T("Televisor…", "Television…"), () => ShowTelevisionLook(profile!, opener, () =>
            {
                BuildRoom();
                Render();
            })));
            actions.Add((T("Decorar la base", "Decorate the base"), () => StartMode(ShelfMode.Decorate)));
            actions.Add((T("Añadir decoración…", "Add decoration…"), () => ShowAddDecoration(opener)));
            if (mode == ShelfMode.Decorate && decoration >= 0 && decoration < decorations.Count)
                actions.Add((T("Quitar decoración", "Remove decoration"), () =>
                {
                    _database.Shelves.DeleteDecoration(profileId, decorations[decoration].Id);
                    Reload(current?.Key, slot?.Game.Id ?? 0);
                }));
            return new InterfaceActionSet(actions, organize);
        }

        void ShowShelfView(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfView", T("Vista y orden del librero", "Shelf view and order"), opener);
            var order = ShelfChoice(body, "ShelfGameOrder", T("Orden de los juegos", "Game order"), (int)preferences.Order,
                T("Título", "Title"), T("Año de lanzamiento", "Release year"), T("Jugado recientemente", "Recently played"), T("Manual", "Manual"));
            var rowOrder = ShelfChoice(body, "ShelfRowOrder", T("Orden de los estantes", "Shelf order"), (int)preferences.RowOrder,
                T("Automático: plataformas y después colecciones", "Automatic: platforms, then collections"), T("Manual", "Manual"));
            var zoom = ShelfChoice(body, "ShelfZoom", T("Zoom", "Zoom"), (int)preferences.Zoom, T("Cercano", "Near"), T("Normal", "Normal"), T("Lejano", "Far"));
            body.AddChild(new Label
            {
                Text = T("Mover un juego o un estante cambia ese orden a manual.", "Moving a game or a shelf switches that order to manual."),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            apply.Pressed += () =>
            {
                preferences = preferences with { Order = (ShelfGameOrder)order.Selected, RowOrder = (ShelfRowOrder)rowOrder.Selected, Zoom = (ShelfZoom)zoom.Selected };
                _database.Shelves.SavePreferences(profileId, preferences);
                dialog.Hide();
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            };
            SetPreferencesFocus(apply, cancel, order, rowOrder, zoom);
            OpenPreferencesDialog(dialog, new Vector2I(560, 420), order);
        }

        void ShowShelfRoom(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfRoom", T("Personalizar habitación", "Customise room"), opener);
            var fields = new List<BaseButton>();
            var editors = new List<Func<ShelfSurface>>();
            var status = new Label { Name = "ShelfRoomStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            foreach (var (key, caption, surfaceValue) in new[]
            {
                ("Furniture", T("Mueble", "Furniture"), preferences.Furniture),
                ("Walls", T("Paredes", "Walls"), preferences.Walls),
                ("Floor", T("Suelo", "Floor"), preferences.Floor)
            })
                editors.Add(SurfaceEditor(body, key, caption, surfaceValue, fields));
            var restore = new Button { Name = "ShelfRoomDefaults", Text = T("Restablecer apariencia", "Restore appearance") };
            body.AddChild(restore);
            body.AddChild(status);
            fields.Add(restore);
            restore.Pressed += () =>
            {
                preferences = preferences with { Furniture = ShelfPreferences.Default.Furniture, Walls = ShelfPreferences.Default.Walls, Floor = ShelfPreferences.Default.Floor };
                _database.Shelves.SavePreferences(profileId, preferences);
                dialog.Hide();
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            };
            apply.Pressed += () =>
            {
                try
                {
                    var surfaces = editors.Select(read => read()).ToArray();
                    preferences = preferences with { Furniture = surfaces[0], Walls = surfaces[1], Floor = surfaces[2] };
                    _database.Shelves.SavePreferences(profileId, preferences);
                    dialog.Hide();
                    Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
                }
            };
            SetPreferencesFocus(apply, cancel, [.. fields]);
            OpenPreferencesDialog(dialog, new Vector2I(620, 720), fields[0]);
        }

        void ShowCabinetLook(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfCabinet", T("Mueble de vinilos", "Record cabinet"), opener);
            var fields = new List<BaseButton>();
            var music = _database.Music.GetPreferences(profileId);
            var read = SurfaceEditor(body, "Cabinet", T("Mueble de vinilos", "Record cabinet"), music.Cabinet, fields);
            var status = new Label { Name = "ShelfCabinetStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            apply.Pressed += () =>
            {
                try
                {
                    _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Cabinet = read() });
                    dialog.Hide();
                    Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
                }
            };
            SetPreferencesFocus(apply, cancel, [.. fields]);
            OpenPreferencesDialog(dialog, new Vector2I(600, 420), fields[0]);
        }

        void ShowShelfLighting(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfLighting", T("Iluminación", "Lighting"), opener);
            var intensity = ShelfChoice(body, "ShelfLightIntensity", T("Intensidad", "Intensity"),
                Array.IndexOf(ShelfIntensities, ShelfIntensities.MinBy(value => Math.Abs(value - preferences.LightIntensity))),
                [.. ShelfIntensities.Select(value => $"{value * 100:0} %")]);
            var temperature = ShelfChoice(body, "ShelfLightTemperature", T("Temperatura de color", "Colour temperature"),
                Array.IndexOf(ShelfTemperatures, ShelfTemperatures.MinBy(value => Math.Abs(value - preferences.LightTemperature))),
                [.. ShelfTemperatures.Select(value => value switch
                {
                    <= 3000 => T($"{value} K · cálida", $"{value} K · warm"),
                    >= 5500 => T($"{value} K · fría", $"{value} K · cool"),
                    _ => T($"{value} K · neutra", $"{value} K · neutral")
                })]);
            var shadows = new CheckBox { Name = "ShelfShadows", Text = T("Sombras", "Shadows"), ButtonPressed = preferences.Shadows };
            body.AddChild(shadows);
            var cycle = ShelfChoice(body, "ShelfDayCycle", T("Ciclo de día y noche", "Day and night cycle"), (int)preferences.DayCycle,
                T("Desactivado", "Off"), T("Según la hora del equipo", "Follow the computer's clock"), T("Siempre de día", "Always day"), T("Siempre de noche", "Always night"));
            apply.Pressed += () =>
            {
                preferences = preferences with
                {
                    LightIntensity = ShelfIntensities[intensity.Selected], LightTemperature = ShelfTemperatures[temperature.Selected],
                    Shadows = shadows.ButtonPressed, DayCycle = (ShelfDayCycle)cycle.Selected
                };
                _database.Shelves.SavePreferences(profileId, preferences);
                dialog.Hide();
                lighting.Apply(preferences, display.HighContrast);
                Render();
            };
            SetPreferencesFocus(apply, cancel, intensity, temperature, shadows, cycle);
            OpenPreferencesDialog(dialog, new Vector2I(520, 440), intensity);
        }

        void ShowAddDecoration(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfDecorationAdd", T("Añadir decoración", "Add decoration"), opener);
            apply.Text = T("Añadir", "Add");
            var kinds = new[] { GridWidgetKind.Image, GridWidgetKind.Clock, GridWidgetKind.LastGame, GridWidgetKind.PlayTime };
            var kind = new OptionButton { Name = "ShelfDecorationKind", AccessibilityName = T("Decoración", "Decoration") };
            foreach (var value in kinds)
                kind.AddItem(value == GridWidgetKind.Image ? T("Sticker o póster: imagen o GIF", "Sticker or poster: image or GIF") : WidgetName(value));
            // Widgets and decorations of installed packages, after the built-in kinds.
            var placeable = PlaceablePackageResources();
            var packageChoice = new OptionButton { Name = "ShelfDecorationPackage", AccessibilityName = T("Contenido comunitario", "Community content") };
            foreach (var (text, _) in placeable)
                packageChoice.AddItem(text);
            if (placeable.Count > 0)
            {
                kind.AddItem(T("Del contenido comunitario", "From community content"));
                packageChoice.Select(0);
            }
            kind.Select(0);
            body.AddChild(kind);
            body.AddChild(packageChoice);
            var imageBox = new VBoxContainer();
            body.AddChild(imageBox);
            var path = new LineEdit { Name = "ShelfDecorationImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = T("Archivo PNG, JPEG, WebP, BMP o GIF (hasta 20 MB)", "PNG, JPEG, WebP, BMP or GIF file (up to 20 MB)") };
            imageBox.AddChild(path);
            var browse = new Button { Name = "ShelfDecorationBrowse", Text = T("Explorar…", "Browse…") };
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
            imageBox.AddChild(browse);
            var status = new Label { Name = "ShelfDecorationStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            kind.ItemSelected += _ => Refresh();
            apply.Pressed += () =>
            {
                bool fromPackage = kind.Selected >= kinds.Length;
                var chosen = fromPackage ? GridWidgetKind.Image : kinds[kind.Selected];
                // A new decoration appears in front of the current view so it can be placed right away.
                float x = Math.Clamp((camera.GetMeta("goal", camera.Position).AsVector3().X - 1.8f) / ShelfMm, 0, layout.Width);
                try
                {
                    _database.Shelves.AddDecoration(profileId, chosen, fromPackage ? placeable[packageChoice.Selected].Media : chosen == GridWidgetKind.Image ? path.Text : null, x, 0.5f);
                    dialog.Hide();
                    decorations = _database.Shelves.Decorations(profileId);
                    mode = ShelfMode.Decorate;
                    decoration = decorations.Count - 1;
                    BuildDecorations();
                    Render();
                    surface.GrabFocus();
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                {
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : error is InvalidOperationException ? T("La base está llena.", "The base is full.")
                        : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
                }
            };
            Refresh();
            OpenPreferencesDialog(dialog, new Vector2I(520, 360), kind);

            void Refresh()
            {
                imageBox.Visible = kind.Selected == 0;
                packageChoice.Visible = kind.Selected >= kinds.Length;
                SetPreferencesFocus(apply, cancel, imageBox.Visible ? [kind, browse] : packageChoice.Visible ? [kind, packageChoice] : [kind]);
                if (imageBox.Visible)
                {
                    kind.FocusNeighborBottom = kind.FocusNext = kind.GetPathTo(path);
                    path.FocusNeighborTop = path.FocusPrevious = path.GetPathTo(kind);
                    path.FocusNeighborBottom = path.FocusNext = path.GetPathTo(browse);
                    browse.FocusNeighborTop = browse.FocusPrevious = browse.GetPathTo(path);
                }
            }
        }
    }

    private static readonly float[] ShelfIntensities = [0.2f, 0.4f, 0.6f, 0.8f, 1f, 1.25f, 1.5f, 1.75f, 2f];
    private static readonly int[] ShelfTemperatures = [2700, 3000, 3500, 4200, 5000, 5500, 6500];

    private static float Clamp(float value, float minimum, float maximum) =>
        minimum > maximum ? (minimum + maximum) / 2 : Math.Clamp(value, minimum, maximum);

    /// <summary>Zoom with the shoulders, + and - or the numeric keypad: -1 closer, +1 further.</summary>
    private static int ZoomStep(InputEvent input) => input switch
    {
        InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
        InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
        InputEventKey { Pressed: true, Keycode: Key.Plus or Key.KpAdd or Key.Equal } => -1,
        InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract } => 1,
        _ => 0
    };

    /// <summary>Scale with the triggers, + and -: +1 larger, -1 smaller.</summary>
    private static int ScaleStep(InputEvent input) => input switch
    {
        InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.6f } => 1,
        InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.6f } => -1,
        InputEventKey { Pressed: true, Keycode: Key.Plus or Key.KpAdd or Key.Equal } => 1,
        InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract } => -1,
        _ => 0
    };

    private void ShowAddToCollection(long profileId, Control opener, GameEntry game, UserCollection[] manual, Action added)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfAddToCollection", T("Añadir a una colección", "Add to a collection"), opener);
        apply.Text = T("Añadir", "Add");
        body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var choice = new OptionButton { Name = "ShelfCollectionChoice", AccessibilityName = T("Colección", "Collection") };
        foreach (var collection in manual)
            choice.AddItem(collection.Name);
        choice.Select(0);
        body.AddChild(choice);
        apply.Pressed += () =>
        {
            _database.UserCollections.Add(profileId, manual[choice.Selected].Id, game.Id);
            dialog.Hide();
            added();
        };
        SetPreferencesFocus(apply, cancel, choice);
        OpenPreferencesDialog(dialog, new Vector2I(460, 260), choice);
    }

    private void ShowCollectionEditor(long profileId, Control opener, UserCollection? existing, Action<long> saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfCollectionEditor",
            existing is null ? T("Nueva colección", "New collection") : T("Editar colección", "Edit collection"), opener);
        apply.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T("Nombre", "Name") });
        var name = new LineEdit { Name = "ShelfCollectionName", Text = existing?.Name ?? "", MaxLength = UserCollections.NameLimit,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var nameRow = new HBoxContainer();
        nameRow.AddChild(name);
        var keyboard = TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish);
        nameRow.AddChild(keyboard);
        body.AddChild(nameRow);
        var kind = new OptionButton { Name = "ShelfCollectionKind", AccessibilityName = T("Tipo", "Type") };
        kind.AddItem(T("Manual: contiene los juegos que añadas", "Manual: holds the games you add"));
        kind.AddItem(T("Automática: muestra los juegos de un filtro", "Automatic: shows the games of a filter"));
        kind.Select(existing?.Automatic == true ? 1 : 0);
        body.AddChild(kind);
        var filterBox = new VBoxContainer { Name = "ShelfCollectionFilter" };
        body.AddChild(filterBox);
        var editor = AddFilterEditor(filterBox, existing?.Filter ?? GameFilter.All, "ShelfCollection");
        var status = new Label { Name = "ShelfCollectionStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        if (existing is { Automatic: false })
            body.AddChild(new Label
            {
                Text = T("Si la conviertes en automática, se olvidarán los juegos añadidos a mano.", "If you make it automatic, the games added by hand are forgotten."),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        kind.ItemSelected += _ => Refresh();
        apply.Pressed += () =>
        {
            GameFilter? filter = kind.Selected == 1 ? editor.Read() : null;
            try
            {
                long id = existing?.Id ?? 0;
                if (existing is null)
                    id = _database.UserCollections.Create(profileId, name.Text, filter);
                else
                    _database.UserCollections.Update(profileId, existing.Id, name.Text, filter);
                dialog.Hide();
                saved(id);
            }
            catch (InvalidCollectionNameException error)
            {
                status.Text = error.Message == "duplicate"
                    ? T("Ya existe una colección con ese nombre.", "A collection with that name already exists.")
                    : error.Message == "limit" ? T("Has alcanzado el límite de colecciones.", "You have reached the collection limit.")
                    : T("Escribe un nombre para la colección.", "Enter a name for the collection.");
            }
        };
        Refresh();
        OpenPreferencesDialog(dialog, new Vector2I(580, 680), name);

        void Refresh()
        {
            filterBox.Visible = kind.Selected == 1;
            BaseButton[] fields = filterBox.Visible ? [keyboard, kind, .. editor.Fields] : [keyboard, kind];
            SetPreferencesFocus(apply, cancel, fields);
            name.FocusNeighborBottom = name.FocusNext = name.GetPathTo(kind);
            name.FocusNeighborRight = name.GetPathTo(keyboard);
            kind.FocusNeighborTop = kind.FocusPrevious = kind.GetPathTo(name);
        }
    }

    private void ConfirmDeleteCollection(long profileId, Control opener, UserCollection collection, Action deleted)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfDeleteCollection", T("Eliminar colección", "Delete collection"), opener);
        apply.Text = T("Eliminar", "Delete");
        body.AddChild(new Label
        {
            Text = T($"¿Eliminar «{collection.Name}»? Los juegos siguen en la biblioteca.", $"Delete \"{collection.Name}\"? The games stay in the library."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        apply.Pressed += () =>
        {
            _database.UserCollections.Delete(profileId, collection.Id);
            dialog.Hide();
            deleted();
        };
        SetPreferencesFocus(apply, cancel);
        OpenPreferencesDialog(dialog, new Vector2I(460, 240), cancel);
    }

    private OptionButton ShelfChoice(VBoxContainer body, string name, string caption, int selected, params string[] options)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = caption, CustomMinimumSize = new Vector2(200, 0) });
        var choice = new OptionButton { Name = name, AccessibilityName = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string option in options)
            choice.AddItem(option);
        choice.Select(Math.Clamp(selected, 0, options.Length - 1));
        row.AddChild(choice);
        body.AddChild(row);
        return choice;
    }

    /// <summary>A universal window with one row per action; choosing one closes the window and runs it.</summary>
    private void ShowShelfActionList(Control opener, IReadOnlyList<(string Text, Action Run)> actions, string name = "ShelfOptions", string? title = null)
    {
        var window = CreateUniversalWindow(name, title ?? T("Opciones del librero", "Shelf options"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        var indicator = AddSelection(window);
        var rows = new List<Control>();
        int index = 0;
        foreach (var (text, run) in actions)
        {
            var row = new UniversalRow($"{name}Item{index++}", "chevron", text) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pressed += () =>
            {
                window.Dialog.Hide();
                run();
            };
            window.Body.AddChild(row);
            rows.Add(row);
        }
        indicator.Scope = window.Scroll;
        rows.Add(window.Cancel);
        SetFocusCycle(rows);
        OpenPreferencesDialog(window.Dialog, new Vector2I(480, 560), rows[0]);
    }

    /// <summary>Colour, material and own texture fields for one surface; the function reads the edited surface.</summary>
    private Func<ShelfSurface> SurfaceEditor(VBoxContainer body, string key, string caption, ShelfSurface surfaceValue, List<BaseButton> fields)
    {
        body.AddChild(new Label { Text = caption });
        var color = new ColorPickerButton { Name = $"Shelf{key}Color", Color = new Color("#" + surfaceValue.Color), EditAlpha = false,
            CustomMinimumSize = new Vector2(120, 36), AccessibilityName = caption + " · " + T("color", "colour") };
        var material = ShelfChoice(body, $"Shelf{key}Material", T("Material", "Material"), (int)surfaceValue.Material,
            T("Madera", "Wood"), T("Pintado", "Painted"), T("Lacado", "Lacquer"), T("Metal", "Metal"), T("Piedra", "Stone"), T("Tela", "Fabric"));
        body.AddChild(color);
        var texture = new LineEdit { Name = $"Shelf{key}Texture", PlaceholderText = T("Textura propia (opcional): PNG, JPEG, WebP, BMP o GIF", "Own texture (optional): PNG, JPEG, WebP, BMP or GIF"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var textureRow = new HBoxContainer();
        textureRow.AddChild(texture);
        var browse = new Button { Name = $"Shelf{key}Browse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(texture, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        textureRow.AddChild(browse);
        var clear = new CheckBox { Name = $"Shelf{key}ClearTexture", Text = T("Sin textura propia", "No own texture"), ButtonPressed = surfaceValue.Texture is null };
        body.AddChild(textureRow);
        body.AddChild(clear);
        fields.AddRange([color, material, browse, clear]);
        string? kept = surfaceValue.Texture;
        Func<ShelfSurface> read = () =>
        {
            string? name = clear.ButtonPressed ? null : texture.Text.Trim().Length > 0 ? _database.GridMedia.Import(texture.Text) : kept;
            return new ShelfSurface(color.Color.ToHtml(false), (ShelfMaterial)material.Selected, name);
        };
        texture.TextChanged += _ => clear.ButtonPressed = texture.Text.Trim().Length == 0 && kept is null;
        return read;
    }

    private static MeshInstance3D ShelfBox(Node3D parent, string name, Vector3 size, Vector3 position, Material material)
    {
        using var mesh = new BoxMesh { Size = size };
        var instance = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position };
        parent.AddChild(instance);
        return instance;
    }

    private static void ShelfPlate(Node3D parent, string name, Vector2 size, float z, Color color)
    {
        using var quad = new QuadMesh { Size = size };
        parent.AddChild(new MeshInstance3D
        {
            Name = name, Mesh = quad, Position = new Vector3(0, 0, z),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
        });
    }

    /// <summary>The shell of a box on the shelf, in the colour of its real case.</summary>
    /// <summary>
    /// The plastic of a box on the shelf, in the colour each console sells it in (R4, <see cref="PhysicalLooks"/>). The
    /// shelf box is solid, so clear and tinted plastics become opaque in their colour; their artwork covers the faces.
    /// </summary>
    private static StandardMaterial3D ShelfBoxMaterial(PhysicalLook look, bool contrast)
    {
        var kind = look.Kind switch
        {
            ShellKind.Clear => ShellKind.Opaque,
            ShellKind.Translucent => ShellKind.Opaque,
            _ => look.Kind
        };
        var colour = look.Kind == ShellKind.Clear ? new Color("c9ced4") : new Color("#" + look.Shell);
        return ShellMaterial(colour, kind, contrast);
    }

    /// <summary>
    /// The material of a room surface: its colour and material, with a procedural grain for wood, stone and fabric, or
    /// the user's own texture tiled over the surface.
    /// </summary>
    private StandardMaterial3D ShelfSurfaceMaterial(ShelfSurface surface, bool contrast, string contrastColor, float tile)
    {
        var color = contrast ? new Color("#" + contrastColor) : new Color("#" + surface.Color);
        var material = new StandardMaterial3D
        {
            AlbedoColor = color, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One / tile,
            Roughness = surface.Material switch
            {
                ShelfMaterial.Lacquer => 0.18f, ShelfMaterial.Metal => 0.32f, ShelfMaterial.Wood => 0.72f, ShelfMaterial.Painted => 0.88f, _ => 0.96f
            },
            Metallic = surface.Material == ShelfMaterial.Metal ? 0.85f : 0
        };
        if (surface.Material == ShelfMaterial.Lacquer)
        {
            material.ClearcoatEnabled = true;
            material.Clearcoat = 0.8f;
        }
        if (contrast)
            return material;
        if (surface.Texture is { } texture && LoadGridMedia(texture, reduceMotion: true) is var (frames, _))
        {
            material.AlbedoTexture = frames[0];
            material.AlbedoColor = Colors.White.Lerp(color, 0.25f);
        }
        else if (surface.Material is ShelfMaterial.Wood or ShelfMaterial.Stone or ShelfMaterial.Fabric)
            material.AlbedoTexture = ShelfGrain(surface.Material);
        return material;
    }

    private static readonly Dictionary<ShelfMaterial, ImageTexture> ShelfGrains = [];

    /// <summary>A small greyscale pattern, generated once per material, that the albedo colour tints.</summary>
    private static ImageTexture ShelfGrain(ShelfMaterial kind)
    {
        if (ShelfGrains.TryGetValue(kind, out var cached) && IsInstanceValid(cached))
            return cached;
        const int size = 128;
        using var noise = new FastNoiseLite { Seed = (int)kind + 7, Frequency = kind == ShelfMaterial.Fabric ? 0.35f : 0.045f };
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = noise.GetNoise2D(x, y);
                float value = kind switch
                {
                    // Wood: long rings bent by the noise. Stone: soft speckles. Fabric: a fine weave.
                    ShelfMaterial.Wood => 0.84f + 0.16f * Mathf.Sin((y * 0.22f + n * 9f) * Mathf.Pi),
                    ShelfMaterial.Stone => 0.8f + 0.2f * n,
                    _ => 0.86f + 0.08f * (((x + y) & 1) == 0 ? 1 : -1) + 0.06f * n
                };
                image.SetPixel(x, y, new Color(value, value, value));
            }
        }
        var texture = ImageTexture.CreateFromImage(image);
        ShelfGrains[kind] = texture;
        return texture;
    }

    /// <summary>
    /// The room light, with the profile's intensity, colour temperature and shadows, and the daylight of the window when
    /// the day and night cycle is on.
    /// </summary>
    private sealed class ShelfLighting
    {
        private readonly DirectionalLight3D _lamp;
        private readonly DirectionalLight3D _sun;
        private readonly OmniLight3D _ceiling;
        private readonly Godot.Environment _environment;

        public MeshInstance3D? Window { get; set; }
        public Aabb Room { get; set; }

        /// <summary>From 0 at night to 1 at full day; null while the cycle is off.</summary>
        public float? Daylight { get; private set; }

        public ShelfLighting(Node3D scene)
        {
            // The orthographic camera stands 40 units from the shelf: two shadow splits up to 60 units cover the room with
            // half the shadow passes of the default four splits over 100 units (measured with 5000 games, F12-06).
            _lamp = new DirectionalLight3D { Name = "ShelfLamp", RotationDegrees = new Vector3(-34, -20, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 60 };
            _sun = new DirectionalLight3D { Name = "ShelfSun", RotationDegrees = new Vector3(-28, 52, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 60 };
            _ceiling = new OmniLight3D { Name = "ShelfCeilingLight", OmniRange = 40 };
            scene.AddChild(_lamp);
            scene.AddChild(_sun);
            scene.AddChild(_ceiling);
            _environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("171512"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color
            };
            scene.AddChild(new WorldEnvironment { Name = "ShelfEnvironment", Environment = _environment });
        }

        public void Apply(ShelfPreferences preferences, bool contrast)
        {
            Color warm = Temperature(preferences.LightTemperature);
            Daylight = preferences.DayCycle switch
            {
                ShelfDayCycle.Day => 1,
                ShelfDayCycle.Night => 0,
                ShelfDayCycle.Clock => DaylightAt(DateTime.Now.TimeOfDay),
                _ => null
            };
            float day = Daylight ?? 0.6f;
            float intensity = preferences.LightIntensity;
            _lamp.LightColor = warm;
            _lamp.LightEnergy = intensity * (Daylight is null ? 1.1f : 0.55f + 0.45f * day);
            _lamp.ShadowEnabled = preferences.Shadows;
            _sun.Visible = Daylight is > 0.05f;
            _sun.LightColor = new Color("fff4e0");
            _sun.LightEnergy = 0.9f * day;
            _sun.ShadowEnabled = preferences.Shadows;
            // At night the ceiling lamp lights the room in the chosen colour.
            _ceiling.Visible = Daylight is < 0.95f;
            _ceiling.LightColor = warm;
            _ceiling.LightEnergy = intensity * 1.6f * (1 - (Daylight ?? 1));
            _ceiling.Position = Room.GetCenter() with { Y = Room.End.Y - 0.5f, Z = Room.Position.Z + 6f };
            _environment.AmbientLightColor = warm.Lerp(new Color("dfe9ff"), Daylight is null ? 0 : 0.5f * day);
            _environment.AmbientLightEnergy = contrast ? 1 : intensity * (Daylight is null ? 0.58f : 0.25f + 0.4f * day);
            if (Window is not null)
            {
                var sky = new Color("0c1430").Lerp(new Color("9cc8f0"), Daylight ?? 0.7f);
                Window.MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = sky, EmissionEnabled = true, Emission = sky, EmissionEnergyMultiplier = 0.6f + day,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
            }
        }

        /// <summary>Night until 6:00, dawn until 8:00, day until 18:00, dusk until 20:00.</summary>
        public static float DaylightAt(TimeSpan time)
        {
            double hours = time.TotalHours;
            return (float)(hours switch
            {
                < 6 or >= 20 => 0,
                < 8 => (hours - 6) / 2,
                < 18 => 1,
                _ => (20 - hours) / 2
            });
        }

        /// <summary>The colour of a black body at <paramref name="kelvin"/>, by the usual curve fit.</summary>
        public static Color Temperature(int kelvin)
        {
            double t = kelvin / 100.0;
            double red = t <= 66 ? 255 : 329.698727446 * Math.Pow(t - 60, -0.1332047592);
            double green = t <= 66 ? 99.4708025861 * Math.Log(t) - 161.1195681661 : 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
            double blue = t >= 66 ? 255 : t <= 19 ? 0 : 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
            static float Channel(double value) => (float)Math.Clamp(value, 0, 255) / 255f;
            return new Color(Channel(red), Channel(green), Channel(blue));
        }
    }
}
