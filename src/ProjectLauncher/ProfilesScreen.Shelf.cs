using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    // One unit is 100 mm, as in the inspection contract, so boxes keep the real size of their format.
    private const float ShelfMm = 0.01f;
    private const float ShelfBoard = 0.22f;
    private const float ShelfSide = 0.25f;
    /// <summary>Seconds the camera takes to go to the television and back (R11).</summary>
    private const double ShelfTelevisionGlide = 0.9;
    private const float ShelfBaseHeight = 3.4f;
    /// <summary>R5: the camera's field of view and the tangent of its half, to turn a framing height into a distance.</summary>
    private const float ShelfFov = 26f;
    private static readonly float ShelfTan = MathF.Tan(ShelfFov / 2 * MathF.PI / 180);
    /// <summary>How far in front of the shelf the selected box floats, in shelf units.</summary>
    private const float ShelfFloat = 2.2f;
    /// <summary>Plaques repeat along long shelves every this many shelf units.</summary>
    private const float ShelfPlaqueRepeat = 24f;
    private static readonly StandardMaterial3D ShelfDimMaterial = new()
    {
        AlbedoColor = new Color(0, 0, 0, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };
    private const float ShelfTvZone = 15f;
    private const float ShelfMusicZone = 10f;
    private const int ShelfSpineCacheLimit = 256;
    private static readonly float[] ShelfZoomSizes = [5.5f, 9f, 15f];

    private enum ShelfMode { Browse, MoveGame, MoveShelf, Decorate }

    /// <summary>Leaves a move or decoration mode of the Shelf; false when the Shelf is already browsing.</summary>
    private Func<bool>? _shelfCancelMode;

    /// <summary>Opens the Shelf on <paramref name="initialShelf"/> (a shelf key or name) and <paramref name="initialGame"/>.</summary>
    /// <paramref name="trailers"/> opens it facing the television with its list of trailers.
    private void ShowShelf(LauncherProfile active, string? initialShelf = null, long initialGame = 0, bool trailers = false)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "ShelfBrowser", LauncherInterface.Shelf);
        Control surface = BuildShelf(browser, active, active.Settings.Display, preview: false, initialShelf, initialGame, trailers);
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
        string? initialShelf = null, long initialGame = 0, bool openTrailers = false)
    {
        long profileId = profile?.Id ?? 0;
        var preferences = preview ? ShelfPreferences.Default : _database.Shelves.GetPreferences(profileId);
        var design=preview?new InterfaceDesign():_design;
        if(design.Count>0)preferences=preferences with {
            LightIntensity=design.Scale("light.main",(int)(preferences.LightIntensity*100)),
            LightTemperature=design.Number("light.temperature",preferences.LightTemperature,2500,8000),
            Shadows=design.On("light.shadows",preferences.Shadows)};
        float board=design.Scale("case.board",22);
        IReadOnlyList<ShelfRow> rows = [];
        ShelfLayout layout = null!;
        bool samples = false;
        // Art and its material per game face, bounded; evicted entries release their textures and materials at once
        // instead of waiting for the garbage collector, so browsing a large library does not pile up video memory.
        var spines = new Dictionary<long, StandardMaterial3D?>();
        // R17: art being decoded away from the main thread, at most two at a time.
        var pendingArt = new System.Collections.Concurrent.ConcurrentDictionary<long, byte>();
        var artSlots = new SemaphoreSlim(2);
        int artGeneration = 0;
        var artUse = new Dictionary<long, int>();
        int renderCount = 0;
        var boxMaterials = new Dictionary<(PhysicalLook, bool), StandardMaterial3D>();
        StandardMaterial3D BoxMaterial(PhysicalAssignment assignment, GameEntry game, bool contrast)
        {
            var look = PhysicalLooks.For(assignment.Format, assignment.DisplayPlatform ?? game.Platform, assignment.Region);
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
        bool watching = false, cameraWatching = false;
        // 2026-12-12: the room has three zones the shoulders go through: the television, the bookcase and the cabinet.
        bool atTelevision = false;
        // While an options window is open the camera goes to the part being edited, and comes back when it closes.
        ShelfZoom? aimZoom = null;
        (int Zone, ShelfZoom? Zoom, int RecordRow)? aimBack = null;
        bool leftTrigger = false, rightTrigger = false;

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
        // R5: a perspective camera that always faces the shelf squarely; the zoom presets are framing heights at the shelf.
        var camera = new Camera3D { Name = "ShelfCamera", Projection = Camera3D.ProjectionType.Perspective, Fov = ShelfFov, Current = true, Near = 0.1f, Far = 200 };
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
            var transform = camera.Transform;
            camera.Transform = cameraGoal;
            var projected = camera.UnprojectPosition(point);
            camera.Transform = transform;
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
        // R5: the selected game's case, the R4 model, out of the shelf and floating in front of it.
        var floating = new Node3D { Name = "ShelfFloating" };
        scene.AddChild(floating);
        long floatingGame = 0;
        bool floatingShown = false;
        Vector3 floatingSize = Vector3.Zero;
        Tween? floatingMove = null;
        var logoTextures = new Dictionary<string, Texture2D?>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, string> logos = new Dictionary<string, string>();
        // Availability looks at the disk each time it is read: it is read once per game and load.
        var availability = new Dictionary<long, GameAvailability>();
        GameAvailability AvailabilityOf(GameEntry game)
        {
            if (!availability.TryGetValue(game.Id, out var value))
                availability[game.Id] = value = game.Availability;
            return value;
        }

        // The floating panel follows the selected box; its buttons play directly or open the inspection.
        // Only its buttons take the mouse, so clicks on the boxes it overlaps still reach the shelf.
        var panel = new PanelContainer { Name = "ShelfInfoPanel", MouseFilter = MouseFilterEnum.Ignore };
        // R5: a card floating beside the box, like a museum label: dark glass with a thin brass edge on its left.
        using (var style = new StyleBoxFlat { BgColor = display.HighContrast ? Colors.Black : new Color(0.06f, 0.05f, 0.04f, 0.82f),
            BorderColor = display.HighContrast ? Colors.Yellow : new Color("c39a4e"), ContentMarginLeft = 16, ContentMarginRight = 14,
            ContentMarginTop = 10, ContentMarginBottom = 10, ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 12 })
        {
            style.SetBorderWidthAll(display.HighContrast ? 2 : 0);
            style.BorderWidthLeft = 3;
            style.SetCornerRadiusAll(8);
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
        title.AddThemeFontSizeOverride("font_size", Theme.DefaultFontSize + 4);
        platformLabel.AddThemeColorOverride("font_color", display.HighContrast ? Colors.White : new Color("d9b77a"));
        info.AddChild(title);
        info.AddChild(platformLabel);
        info.AddChild(facts);
        var actions = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        // 2026-12-12: the buttons are for the keyboard and mouse; with a controller the hints say what each button does.
        var actionsHolder = new MarginContainer { Name = "ShelfActions", MouseFilter = MouseFilterEnum.Ignore, Visible = _lastInput != InputKind.Controller };
        actionsHolder.AddChild(actions);
        info.AddChild(actionsHolder);
        var playButton = new Button { Name = "ShelfPlay", Text = T("Jugar", "Play"), FocusMode = FocusModeEnum.None };
        var inspectButton = new Button { Name = "ShelfInspect", Text = T("Inspeccionar caja", "Inspect box"), FocusMode = FocusModeEnum.None };
        var videosButton = new Button { Name = "ShelfVideos", Text = T("Vídeos", "Videos"), FocusMode = FocusModeEnum.None };
        // User's instruction (2026-12-14): beside Inspect record, the record's colour.
        var colorButton = new Button { Name = "ShelfVinylColor", Text = T("Cambiar color de vinilo", "Change record colour"), FocusMode = FocusModeEnum.None, Visible = false };
        actions.AddChild(playButton);
        actions.AddChild(inspectButton);
        actions.AddChild(colorButton);
        actions.AddChild(videosButton);
        actions.Visible = !preview;

        // User's instruction (2026-12-12): the album's songs stand in their own card on the left while the turntable is
        // selected; up and down go through them, Confirm plays the one chosen (or pauses the one playing).
        var trackPanel = new PanelContainer { Name = "ShelfRecordTracksPanel", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        trackPanel.AddThemeStyleboxOverride("panel", panel.GetThemeStylebox("panel"));
        stage.AddChild(trackPanel);
        var trackColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        trackPanel.AddChild(trackColumn);
        var trackHeading = new Label { Name = "ShelfRecordTracksTitle", Text = T("Canciones", "Songs") };
        trackHeading.AddThemeColorOverride("font_color", display.HighContrast ? Colors.White : new Color("d9b77a"));
        trackColumn.AddChild(trackHeading);
        var trackList = new ItemList { Name = "ShelfRecordTracks", FocusMode = FocusModeEnum.None, AutoHeight = false, SelectMode = ItemList.SelectModeEnum.Single,
            CustomMinimumSize = new Vector2(340, 0), SizeFlagsVertical = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseDefaultCursorShape = CursorShape.PointingHand };
        trackList.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 2));
        trackList.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        trackList.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        using (var chosen = new StyleBoxFlat { BgColor = display.HighContrast ? new Color(1, 1, 0, 0.35f) : new Color(0.76f, 0.6f, 0.3f, 0.3f),
            BorderColor = display.HighContrast ? Colors.Yellow : new Color("c39a4e") })
        {
            chosen.SetBorderWidthAll(1);
            chosen.SetCornerRadiusAll(4);
            trackList.AddThemeStyleboxOverride("selected", chosen);
            trackList.AddThemeStyleboxOverride("selected_focus", chosen);
        }
        trackColumn.AddChild(trackList);

        // User's instruction (2026-12-14): Confirm at the television opens a panel on the right with every trailer added
        // to the games, the last one added first, and a button that adds one more (choose a game, then search). Up and
        // down go through them, Confirm plays the one chosen on the television and Back closes the panel.
        var trailerPanel = new PanelContainer { Name = "ShelfTelevisionTrailers", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        trailerPanel.AddThemeStyleboxOverride("panel", panel.GetThemeStylebox("panel"));
        stage.AddChild(trailerPanel);
        var trailerColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        trailerColumn.AddThemeConstantOverride("separation", 8);
        trailerPanel.AddChild(trailerColumn);
        var trailerHeading = new Label { Name = "ShelfTelevisionTrailersTitle", Text = T("Tráilers", "Trailers") };
        trailerHeading.AddThemeFontSizeOverride("font_size", Theme.DefaultFontSize + 4);
        trailerColumn.AddChild(trailerHeading);
        var trailerEmpty = new Label { Name = "ShelfTelevisionTrailersEmpty", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(240, 0),
            Text = T("Todavía no has añadido tráilers a tus juegos. Añade uno con el botón de abajo.", "You have not added trailers to your games yet. Add one with the button below.") };
        trailerColumn.AddChild(trailerEmpty);
        var trailerList = new ItemList { Name = "ShelfTelevisionTrailerList", FocusMode = FocusModeEnum.None, AutoHeight = false, SelectMode = ItemList.SelectModeEnum.Single,
            SizeFlagsVertical = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FixedIconSize = new Vector2I(96, 54),
            MouseDefaultCursorShape = CursorShape.PointingHand, AccessibilityName = T("Tráilers", "Trailers") };
        trailerList.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        trailerList.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var trailerChosen = (StyleBox)trackList.GetThemeStylebox("selected").Duplicate();
        trailerList.AddThemeStyleboxOverride("selected", trailerChosen);
        trailerList.AddThemeStyleboxOverride("selected_focus", trailerChosen);
        trailerColumn.AddChild(trailerList);
        var trailerDetail = new Label { Name = "ShelfTelevisionTrailerDetail", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(240, 0) };
        trailerDetail.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 2));
        trailerDetail.AddThemeColorOverride("font_color", display.HighContrast ? Colors.White : new Color("d9b77a"));
        trailerColumn.AddChild(trailerDetail);
        var addTrailer = new Button { Name = "ShelfTelevisionAddTrailer", Text = T("Añadir tráiler…", "Add a trailer…"), FocusMode = FocusModeEnum.None,
            Icon = UniversalIcons.Get("plus", Math.Max(16, Theme.DefaultFontSize)), Alignment = HorizontalAlignment.Left };
        trailerColumn.AddChild(addTrailer);
        bool trailersOpen = false;
        // The cursor goes through the trailers and, after the last one, the add button.
        int trailerCursor = 0;
        var trailers = new List<(GameVideo Video, GameEntry Game)>();
        Tween? trailerSlide = null;
        // The song under the cursor of the list; it follows the song playing until the user moves it.
        int trackCursor = 0;
        long cursorTrack = 0, lastPlaying = 0;

        // User's instruction (2026-12-13): on the turntable the mini player gives way to a card of its own under the
        // album's card, with the controls (shuffle, previous, play or pause, next, repeat the album, repeat the song),
        // the timeline and the volume. The mouse clicks them; with the keyboard and the controller Right goes from the
        // songs to the controls, Left and Right go through them, Confirm presses one and Up and Down set the volume.
        var deckPanel = new PanelContainer { Name = "ShelfRecordPlayer", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        deckPanel.AddThemeStyleboxOverride("panel", panel.GetThemeStylebox("panel"));
        stage.AddChild(deckPanel);
        var deckColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        deckColumn.AddThemeConstantOverride("separation", 4);
        deckPanel.AddChild(deckColumn);
        var deckProgress = new HSlider { Name = "ShelfRecordProgress", MinValue = 0, MaxValue = 1, Step = 0.001, FocusMode = FocusModeEnum.None,
            AccessibilityName = T("Posición", "Position"), MouseDefaultCursorShape = CursorShape.PointingHand };
        deckColumn.AddChild(deckProgress);
        var deckTimes = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var deckPosition = new Label { Name = "ShelfRecordPosition", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var deckLength = new Label { Name = "ShelfRecordLength" };
        foreach (var label in new[] { deckPosition, deckLength })
        {
            label.AddThemeFontSizeOverride("font_size", Math.Max(11, Theme.DefaultFontSize - 5));
            label.AddThemeColorOverride("font_color", display.HighContrast ? Colors.White : new Color(1, 1, 1, 0.7f));
            deckTimes.AddChild(label);
        }
        deckColumn.AddChild(deckTimes);
        var deckRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        deckRow.AddThemeConstantOverride("separation", 4);
        deckColumn.AddChild(deckRow);
        int deckIcon = (int)Math.Round(Theme.DefaultFontSize * 1.4);
        var deckControls = new List<Button>();
        Action refreshDeck = () => { };
        // The control under the keyboard and controller cursor, or -1 while the cursor is on the songs.
        int deckCursor = -1;
        var deckFocus = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.14f), BorderColor = display.HighContrast ? Colors.Yellow : new Color("c39a4e") };
        deckFocus.SetBorderWidthAll(2);
        deckFocus.SetCornerRadiusAll(6);
        Button DeckButton(string name, string icon, string tooltip, Action pressed)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, deckIcon), TooltipText = tooltip, AccessibilityName = tooltip,
                // Not flat: a flat button never draws its box, and the keyboard and controller cursor is drawn there.
                FocusMode = FocusModeEnum.None, ExpandIcon = false, IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center,
                CustomMinimumSize = new Vector2(deckIcon + 14, deckIcon + 14), SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseDefaultCursorShape = CursorShape.PointingHand };
            var hover = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.14f) };
            hover.SetCornerRadiusAll(6);
            button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", hover);
            button.AddThemeStyleboxOverride("hover_pressed", hover);
            button.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            foreach (string color in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
                button.AddThemeColorOverride(color, Colors.White);
            button.AddThemeColorOverride("icon_disabled_color", new Color(1, 1, 1, 0.35f));
            button.Pressed += () =>
            {
                surface.GrabFocus();
                pressed();
                refreshDeck();
            };
            deckRow.AddChild(button);
            deckControls.Add(button);
            return button;
        }
        var deckShuffle = DeckButton("ShelfRecordShuffle", "shuffle", T("Reproducción aleatoria", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        var deckPrevious = DeckButton("ShelfRecordPrevious", "previous", T("Anterior", "Previous"), () => _music.Previous());
        var deckToggle = DeckButton("ShelfRecordToggle", "pause", T("Pausar", "Pause"), () => _music.Toggle());
        var deckNext = DeckButton("ShelfRecordNext", "next", T("Siguiente", "Next"), () => _music.Next());
        var deckRepeatAlbum = DeckButton("ShelfRecordRepeatAlbum", "repeat", T("Repetir el álbum", "Repeat the album"),
            () => _music.SetRepeat(_music.Queue.Repeat == MusicRepeat.All ? MusicRepeat.Off : MusicRepeat.All));
        var deckRepeatSong = DeckButton("ShelfRecordRepeatSong", "repeat-one", T("Repetir la canción", "Repeat the song"),
            () => _music.SetRepeat(_music.Queue.Repeat == MusicRepeat.One ? MusicRepeat.Off : MusicRepeat.One));
        deckRow.AddChild(new Control { CustomMinimumSize = new Vector2(10, 0), MouseFilter = MouseFilterEnum.Ignore });
        deckRow.AddChild(new TextureRect { Name = "ShelfRecordVolumeIcon", Texture = UniversalIcons.Get("audio", Math.Max(16, Theme.DefaultFontSize + 2)),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color(1, 1, 1, 0.75f), MouseFilter = MouseFilterEnum.Ignore });
        var deckVolume = new HSlider { Name = "ShelfRecordVolume", MinValue = 0, MaxValue = 100, Step = 5, FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(90, 0),
            AccessibilityName = T("Volumen", "Volume"), TooltipText = T("Volumen", "Volume"), MouseDefaultCursorShape = CursorShape.PointingHand };
        deckRow.AddChild(deckVolume);
        bool deckUpdating = false, deckDragging = false;
        deckProgress.DragStarted += () => deckDragging = true;
        deckProgress.DragEnded += _ =>
        {
            deckDragging = false;
            if (_music.LengthMs > 0)
                _music.Seek((long)(deckProgress.Value * _music.LengthMs));
        };
        // A click on the line (not a drag) jumps there at once.
        deckProgress.ValueChanged += value =>
        {
            if (!deckUpdating && !deckDragging && _music.LengthMs > 0)
                _music.Seek((long)(value * _music.LengthMs));
        };
        deckVolume.ValueChanged += value =>
        {
            if (!deckUpdating)
                _music.SetVolume((int)value);
        };
        void UpdateDeck()
        {
            if (!IsInstanceValid(deckPanel) || !deckPanel.Visible)
                return;
            deckUpdating = true;
            long length = _music.LengthMs;
            if (!deckDragging)
                deckProgress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            deckProgress.Editable = _music.Active && length > 0;
            deckPosition.Text = _music.Active ? MusicTime(_music.PositionMs) : "0:00";
            deckLength.Text = length > 0 ? MusicTime(length) : "";
            deckToggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", deckIcon);
            deckToggle.TooltipText = deckToggle.AccessibilityName = _music.Playing ? T("Pausar", "Pause") : T("Reanudar", "Resume");
            foreach (var button in new[] { deckPrevious, deckToggle, deckNext })
                button.Disabled = !_music.Active;
            // The modes are lit while they are on.
            var lit = display.HighContrast ? Colors.Yellow : new Color("f3ae65");
            var unlit = new Color(1, 1, 1, 0.55f);
            foreach (var (button, on) in new[] { (deckShuffle, _music.Queue.Shuffle), (deckRepeatAlbum, _music.Queue.Repeat == MusicRepeat.All),
                (deckRepeatSong, _music.Queue.Repeat == MusicRepeat.One) })
            {
                foreach (string color in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
                    button.AddThemeColorOverride(color, on ? lit : unlit);
                string state = on ? T(" (activado)", " (on)") : T(" (desactivado)", " (off)");
                button.AccessibilityName = button.TooltipText.Split(" (")[0] + state;
            }
            for (int index = 0; index < deckControls.Count; index++)
            {
                if (index == deckCursor)
                    deckControls[index].AddThemeStyleboxOverride("normal", deckFocus);
                else
                    deckControls[index].AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            }
            deckVolume.Value = _music.Volume;
            deckUpdating = false;
        }
        refreshDeck = UpdateDeck;
        var deckClock = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        deckClock.Timeout += UpdateDeck;
        deckPanel.AddChild(deckClock);
        // The songs of the list wear a play or pause icon instead of a symbol; the others keep its room empty.
        int markSize = Math.Max(12, Theme.DefaultFontSize - 2);
        var blankMark = ImageTexture.CreateFromImage(Image.CreateEmpty(markSize, markSize, false, Image.Format.Rgba8));
        trackList.FixedIconSize = new Vector2I(markSize, markSize);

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
        // In the record cabinet the hints are keys and words like those of the shell at the bottom right.
        var recordHints = new HFlowContainer { Name = "ShelfRecordHints", Visible = false };
        notes.AddChild(recordHints);
        string recordHintKey = "";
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
        // R5: the floating case is built once the selection rests a moment, so fast browsing only slides spines.
        var floatTimer = new Godot.Timer { Name = "ShelfFloatTimer", OneShot = true, WaitTime = 0.14 };
        stage.AddChild(floatTimer);
        floatTimer.Timeout += () => BuildFloating();
        // R5: launching fades the room to black.
        var launchFade = new ColorRect { Name = "ShelfLaunchFade", Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        stage.AddChild(launchFade);
        launchFade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        clock.Timeout += () =>
        {
            lighting.Apply(preferences, display.HighContrast);
            RefreshWidgets();
        };
        // User's instruction (2026-12-14): at the turntable, after a few seconds without the keyboard, the mouse or the
        // controller every card and hint fades out, leaving the record alone; any input brings them back at once.
        if (!preview)
        {
            var idleClock = new Godot.Timer { Name = "ShelfIdleClock", WaitTime = 0.2, Autostart = true };
            stage.AddChild(idleClock);
            bool hidden = false;
            Tween? idleFade = null;
            idleClock.Timeout += () =>
            {
                bool idle = inRecords && mode == ShelfMode.Browse && records.Row == ShelfRecords.Turntable && _windowLayer.Count == 0
                    && Time.GetTicksMsec() - _lastInputMs > ShelfIdleSeconds * 1000;
                if (idle == hidden)
                    return;
                hidden = idle;
                idleFade?.Kill();
                float alpha = idle ? 0 : 1;
                double seconds = UniversalMotion.Scaled(idle ? 0.6 : 0.18, display.ReduceMotion);
                Control[] faded = [panel, deckPanel, trackPanel, notes, _hintBar];
                if (seconds <= 0)
                {
                    foreach (var control in faded)
                        control.Modulate = new Color(control.Modulate, alpha);
                    return;
                }
                idleFade = stage.CreateTween().SetParallel();
                foreach (var control in faded)
                    idleFade.TweenProperty(control, "modulate:a", alpha, seconds);
            };
            // The hints belong to the shell: they come back whatever happens to the Shelf.
            stage.TreeExiting += () => _hintBar.Modulate = Colors.White;
        }

        Vector2? dragOrigin = null;
        Vector2 dragTravel = Vector2.Zero;
        bool dragged = false;

        Load();
        SelectInitial();
        void InputKindSwitched()
        {
            if (!IsInstanceValid(actionsHolder))
                return;
            actionsHolder.Visible = _lastInput != InputKind.Controller;
            Render();
        }
        InputKindChanged += InputKindSwitched;
        actionsHolder.TreeExiting += () => InputKindChanged -= InputKindSwitched;
        // A click on a song plays it (or pauses it when it is the one playing).
        trackList.ItemClicked += (index, _, button) =>
        {
            if (button != (long)MouseButton.Left || _music.Album is null)
                return;
            trackCursor = (int)index;
            cursorTrack = _database.Music.Tracks(_music.Album.Id)[trackCursor].Id;
            PlayCursor();
            surface.GrabFocus();
            Render();
        };

        surface.GuiInput += input =>
        {
            if(Designing && _onCanvas && _freeCamera)
            {
                surface.AcceptEvent();
                if(input is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Left))
                    _cameraAngles+=new Vector3(-m.Relative.Y,-m.Relative.X,0)*0.12f;
                else if(input.IsActionPressed("ui_left",true)) _cameraOffset.X-=0.7f;
                else if(input.IsActionPressed("ui_right",true)) _cameraOffset.X+=0.7f;
                else if(input.IsActionPressed("ui_up",true)) _cameraOffset.Y+=0.7f;
                else if(input.IsActionPressed("ui_down",true)) _cameraOffset.Y-=0.7f;
                else if(input is InputEventJoypadButton {Pressed:true,ButtonIndex:JoyButton.LeftShoulder} or InputEventKey {Pressed:true, Keycode:Key.Q} or InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.WheelDown})_cameraOffset.Z+=1;
                else if(input is InputEventJoypadButton {Pressed:true,ButtonIndex:JoyButton.RightShoulder} or InputEventKey {Pressed:true, Keycode:Key.E} or InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.WheelUp})_cameraOffset.Z-=1;
                else if(input is InputEventJoypadMotion {Axis:JoyAxis.RightX or JoyAxis.RightY} stick && Math.Abs(stick.AxisValue)>0.2f)
                    _cameraAngles-=(stick.Axis==JoyAxis.RightX?Vector3.Up:Vector3.Right)*stick.AxisValue*3;
                else return;
                Render();
                return;
            }
            if (mode == ShelfMode.Decorate)
            {
                if (Decorate(input))
                    surface.AcceptEvent();
                return;
            }
            // 2026-12-12: the shoulders (Q and E) go between the television, the bookcase and the record cabinet; the
            // triggers zoom, RT closer and LT further as in the inspection, one step per press.
            if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } trigger)
            {
                bool right = trigger.Axis == JoyAxis.TriggerRight;
                bool held = right ? rightTrigger : leftTrigger;
                if (trigger.AxisValue > 0.6f && !held)
                    Zoom(right ? -1 : 1);
                if (trigger.AxisValue > 0.6f || trigger.AxisValue < 0.3f)
                {
                    if (right)
                        rightTrigger = trigger.AxisValue > 0.6f;
                    else
                        leftTrigger = trigger.AxisValue > 0.6f;
                }
                surface.AcceptEvent();
                return;
            }
            if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } shoulder)
            {
                SetZone(Zone() + (shoulder.ButtonIndex == JoyButton.RightShoulder ? 1 : -1));
                surface.AcceptEvent();
                return;
            }
            if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q or Key.E } zoneKey && !preview)
            {
                SetZone(Zone() + (zoneKey.Keycode == Key.E ? 1 : -1));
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
        // Back from adding a trailer the Shelf opens facing the television, with its trailers.
        if (openTrailers && !preview && television is not null)
            atTelevision = true;
        Render();
        if (openTrailers && !preview)
            OpenTrailers();
        trailerList.ItemClicked += (index, _, button) =>
        {
            if (button != (long)MouseButton.Left)
                return;
            trailerCursor = (int)index;
            surface.GrabFocus();
            ChooseTrailer();
        };
        addTrailer.Pressed += () =>
        {
            trailerCursor = trailers.Count;
            surface.GrabFocus();
            ChooseTrailer();
        };
        if (!preview)
        {
            void Follow()
            {
                if (!IsInstanceValid(surface))
                    return;
                records.Follow(force: false);
                if (inRecords)
                    RenderPanel();
            }
            _music.Changed += Follow;
            surface.TreeExiting += () => _music.Changed -= Follow;
        }
        playButton.Pressed += () => { surface.GrabFocus(); Play(); };
        inspectButton.Pressed += () => { surface.GrabFocus(); Inspect(); };
        colorButton.Pressed += () => { surface.GrabFocus(); ChangeVinylColor(colorButton); };
        videosButton.Pressed += () => { surface.GrabFocus(); OpenVideos(surface); };
        if (!preview)
        {
            _inspect = Inspect;
            _shelfCancelMode = () =>
            {
                // Back on the trailers closes their panel; at the television, it returns to the bookcase.
                if (IsInstanceValid(surface) && trailersOpen && !watching)
                {
                    trailersOpen = false;
                    Render();
                    return true;
                }
                if (IsInstanceValid(surface) && mode == ShelfMode.Browse && atTelevision && !watching)
                {
                    SetZone(1);
                    return true;
                }
                // Back on the controls returns to the songs; on the songs, to the compartment the turntable was reached from.
                if (IsInstanceValid(surface) && DeckShown() && deckCursor >= 0)
                {
                    deckCursor = -1;
                    Render();
                    return true;
                }
                if (IsInstanceValid(surface) && mode == ShelfMode.Browse && inRecords && records.Row == ShelfRecords.Turntable)
                {
                    records.Vertical(1);
                    Render();
                    return true;
                }
                if (!IsInstanceValid(surface) || mode == ShelfMode.Browse)
                    return false;
                EndMode();
                return true;
            };
            // Every Shelf dialog returns the focus to the shelf when it closes.
            var context = new InterfaceContext(profile!, LauncherInterface.Shelf, surface,
                () => !inRecords && !atTelevision && !samples && mode == ShelfMode.Browse ? Selected()?.Game : null,
                () => !samples && mode == ShelfMode.Browse && !atTelevision && (inRecords ? (records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is not null : Selected() is not null),
                OpenDetails, ReturnToSelection)
            {
                Play = Play,
                Videos = OpenVideos,
                InterfaceActions = ShelfActions,
                // The turntable has its own controls under the album's card (2026-12-13).
                HidesMiniPlayer = () => IsInstanceValid(deckPanel) && deckPanel.Visible
            };
            // 2026-12-12: on a record (a sleeve or the turntable) the options key opens the record's options, as it opens a
            // game's options on a box.
            context = context with
            {
                Options = opener =>
                {
                    var target = opener ?? surface;
                    if (inRecords && mode == ShelfMode.Browse && (records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is { } album)
                        ShowVinylOptions(context, album, target, () =>
                        {
                            records.Play(album);
                            Render();
                        }, () =>
                        {
                            if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                                return;
                            BuildRoom();
                            Render();
                            surface.GrabFocus();
                        });
                    else if (atTelevision && mode == ShelfMode.Browse)
                        ShowTelevisionOptions(target);
                    else if (context.SelectedGame() is { } game)
                        ShowGameOptions(context, game, target);
                    else
                        _interfaceOptions?.Invoke(target);
                }
            };
            _designRow=()=>rows.Count>row && row>=0?rows[row]:null;
            RegisterInterface(context);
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
                if(!preview)
                {
                    int extra=design.Number("case.extra",0,0,12);
                    rows=DesignRows([..rows,..Enumerable.Range(1,extra).Select(i=>new ShelfRow("extra:"+i,T("Estante ","Shelf ")+i,null,[]))],false);
                }
                layout = ShelfLayout.Build(rows, _database.PhysicalFormats.AssignMany(rows.SelectMany(item => item.Games).DistinctBy(game => game.Id).ToArray()),design);
            }
            decorations = preview ? [] : _database.Shelves.Decorations(profileId);
            logos = preview ? new Dictionary<string, string>() : _database.Shelves.Logos();
            availability.Clear();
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
            else if (initialGame != 0 && rows.ToList().FindIndex(item => item.Games.Any(game => game.Id == initialGame)) is int holding and >= 0)
                row = holding;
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
        float Pitch() => Units(layout.RowHeight) + board;
        float Rest(int line) => ShelfBaseHeight + (Math.Max(1, rows.Count) - 1 - line) * Pitch();
        float Top() => ShelfBaseHeight + Math.Max(1, rows.Count) * Pitch();
        float Width() => Units(layout.Width);
        float Depth() => Units(layout.Depth);
        float Ceiling() => Math.Max(Top() + 5f, 20f);
        // R5: room for a plant left of the television and a floor lamp right of the music cabinet.
        (float Left, float Right) Walls() => (-ShelfTvZone - 3f, Width() + ShelfMusicZone + 4f);

        void BuildRoom()
        {
            foreach (var node in room.GetChildren())
            {
                room.RemoveChild(node);
                node.QueueFree();
            }
            var look = ShelfRoomMaterials(preferences, display.HighContrast);
            var furniture = look.Furniture;
            float width = Width(), depth = Depth(), top = Top(), ceiling = Ceiling();
            var (left, right) = Walls();
            float back = -depth / 2 - 0.3f;
            var frame = new ShelfRoomFrame(width, depth, top, ceiling, left, right, back);
            BuildShelfShell(room, frame, look);
            BuildShelfCase(room, frame, look, Enumerable.Range(0, Math.Max(0, rows.Count - 1)).Select(Rest));
            // The TV stands at its place on the left and the music cabinet beside the shelf; they gain their media in
            // later phases (R9, R11).
            var dark = PhysicalMaterial(new Color("111216"), display.HighContrast, 0.35f);
            var videoLook = preview ? VideoPreferences.Default : _database.GetVideoPreferences(profileId);
            videoLook=videoLook with {Television=(TelevisionStyle)design.Number("media.tv",(int)videoLook.Television,0,4)};
            television = new ShelfTelevision(room, videoLook, display.HighContrast, display.ReduceMotion,
                !preview && design.Keys.Any(k=>k.StartsWith("media.stand"))?DesignMaterial("media.stand",videoLook.Stand.Color):ShelfSurfaceMaterial(videoLook.Stand, display.HighContrast, "a4a4a4", 2.5f), back, preview ? null : LoadPackageModel("tv"));
            if (preview)
            {
                var cabinet = ShelfBox(room, "ShelfMusicCabinet", new Vector3(8f, 9f, 4f), new Vector3(width + 5f, 4.5f, back + 2.2f), furniture);
                using var turntable = new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.5f, Height = 0.12f };
                cabinet.AddChild(new MeshInstance3D { Name = "ShelfTurntable", Mesh = turntable, MaterialOverride = dark, Position = new Vector3(0, 4.56f, 0) });
            }
            else
                records.Build(room, new Vector3(width + 5f, 4.5f, back + 2.2f),
                    design.Keys.Any(k=>k.StartsWith("media.cabinet"))?DesignMaterial("media.cabinet","2f2a26"):ShelfSurfaceMaterial(_database.Music.GetPreferences(profileId).Cabinet, display.HighContrast, "a4a4a4", 2.5f),
                    (TurntableStyle)design.Number("media.deck",(int)_database.Music.GetPreferences(profileId).Turntable,0,2));
            BuildShelfProps(room, frame, look, display.HighContrast);
            // A brass plaque with the shelf's name and logo is screwed to each board's front edge, repeated along long
            // shelves so one is always in view. They are built once with the room; the renderer culls those out of view.
            var plaques = new Node3D { Name = "ShelfPlaques" };
            room.AddChild(plaques);
            for (int line = 0; line < rows.Count; line++)
            {
                string plaqueText = rows[line].Name + (rows[line].Collection is { } collection
                    ? collection.Automatic ? T(" · colección automática", " · automatic collection") : T(" · colección", " · collection") : "");
                var plaqueLogo = DesignImage(design.Text("case.logo."+rows[line].Key))??ShelfLogo(rows[line].Key);
                for (int repeat = 0; repeat == 0 || repeat * ShelfPlaqueRepeat + 0.5f <= width - 4f; repeat++)
                    ShelfPlaque(plaques, repeat == 0 ? $"ShelfName{line}" : $"ShelfName{line}-{repeat}", plaqueText, plaqueLogo,
                        new Vector3(repeat * ShelfPlaqueRepeat + 0.5f, Rest(line) - board / 2, depth / 2 + 0.013f), display.HighContrast);
            }
            if(!preview && design.Count>0)
                DressRoom(room,frame,Rest,rows.Count,board,display.HighContrast);
            lighting.Room = new Aabb(new Vector3(left, 0, back), new Vector3(right - left, ceiling, 16f));
        }

        void BuildDecorations()
        {
            foreach (var node in decor.GetChildren())
            {
                decor.RemoveChild(node);
                node.QueueFree();
            }
            // Stickers sit on the cupboard doors of the base; posters hang on the back wall above the wainscot (R5).
            float z = Depth() / 2 + 0.06f, wallZ = -Depth() / 2 - 0.3f + 0.03f;
            float wallBottom = ShelfWainscot + 2.5f, wallTop = Ceiling() - 3f;
            for (int index = 0; index < decorations.Count; index++)
            {
                var item = decorations[index];
                bool poster = item.Place == ShelfDecorationPlace.Wall;
                var holder = new Node3D
                {
                    Name = $"ShelfDecoration{item.Id}",
                    Position = poster
                        ? new Vector3(Math.Min(Units(item.X), Walls().Right - 2f), wallBottom + item.Y * Math.Max(0, wallTop - wallBottom), wallZ + index * 0.002f)
                        : new Vector3(Math.Min(Units(item.X), Width()), 0.3f + item.Y * (ShelfBaseHeight - 0.6f), z + index * 0.002f),
                    RotationDegrees = new Vector3(0, 0, -item.Rotation), Scale = Vector3.One * item.Scale * (poster ? 2f : 1f)
                };
                decor.AddChild(holder);
                bool selected = mode == ShelfMode.Decorate && index == decoration;
                if (item.Kind == GridWidgetKind.Image && LoadGridMedia(item.Media, profile?.Settings.Display.ReduceMotion ?? true) is var (frames, delays))
                {
                    float aspect = frames[0].GetWidth() / (float)Math.Max(1, frames[0].GetHeight());
                    var size = aspect >= 1 ? new Vector2(2.2f, 2.2f / aspect) : new Vector2(2.2f * aspect, 2.2f);
                    if (selected)
                        ShelfPlate(holder, "ShelfDecorationFocus", size + Vector2.One * 0.25f, -0.001f, display.HighContrast ? Colors.Yellow : new Color("f3ae65"));
                    // Lit by the room like printed paper, so a poster belongs to the wall instead of glowing on it.
                    var material = new StandardMaterial3D { AlbedoTexture = frames[0], Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        Roughness = 0.85f, ShadingMode = display.HighContrast ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel };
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
            float aspect = Math.Clamp(surface.Size.X / Math.Max(1f, surface.Size.Y), 0.5f, 4f);
            // R11: close to the television, leaving room on its right for the player's panel.
            float size = (watching || atTelevision) && television is not null ? Math.Max(television.Body.Y * 1.45f, television.Body.X * 1.8f / aspect) : ShelfZoomSizes[(int)(aimZoom ?? preferences.Zoom)];
            // R18 (P-R16-02): the empty room frames the whole piece of furniture with its message, not a close-up of a board.
            if (rows.Count == 0 && !watching && !atTelevision && !inRecords && mode != ShelfMode.Decorate)
                size = Math.Max(size, Math.Max(Top() * 1.5f, (Walls().Right - Walls().Left) * 0.8f / aspect));
            // R5: the camera stands squarely in front of the shelf at the distance where "size" is the framed height of
            // its front. The room is closed on every side, so a perspective view never shows past a wall.
            float distance = size / (2 * ShelfTan), front = Depth() / 2;
            float halfHeight = size / 2, halfWidth = halfHeight * aspect;
            Vector2 focus = Focus();
            var (left, right) = Walls();
            float x = Clamp(focus.X, left + halfWidth, right - halfWidth);
            float y = Clamp(focus.Y, Math.Min(halfHeight, 4f), Ceiling() - Math.Min(halfHeight, 4f));
            // While a video plays the camera faces the television squarely, even when a wide window shows past the wall.
            if (watching || atTelevision)
                (x, y) = (focus.X, focus.Y);
            Transform3D goal;
            if (inRecords && records.Row == ShelfRecords.Turntable)
            {
                // The turntable is seen from above, so the record on the platter shows. The camera keeps that angle but
                // comes closer when the zoom would lift it through the room's ceiling, which then hid the whole view.
                float lift = Math.Min(distance, Math.Max(1f, (Ceiling() - 0.6f - y) / 0.8f));
                // Centred on the turntable at every zoom (2026-12-12): seen from above, a far zoom shows the room's side
                // wall rather than sliding the view sideways, which left the turntable off centre.
                x = focus.X;
                float deckZ = records.Deck.Z;
                goal = new Transform3D(Basis.Identity, new Vector3(x, y + lift * 0.8f, deckZ + lift * 0.75f))
                    .LookingAt(new Vector3(x, y, deckZ), Vector3.Up);
            }
            else
            {
                float planeZ = (watching || atTelevision) && television is not null ? television.Center.Z + television.Body.Z / 2 : inRecords ? records.Front : front;
                goal = new Transform3D(Basis.Identity, new Vector3(x, y, planeZ + distance));
            }
            if(!watching && !atTelevision && !inRecords && !preview)
            {
                var origin=goal.Origin;
                origin.Z+=distance*(design.Scale("camera.distance")-1);
                origin.Y+=design.Number("camera.y",0,-150,150)/10f;
                origin.X+=design.Number("camera.x",0,-250,250)/10f;
                var angles=new Vector3(design.Number("camera.tilt",0,-75,75),design.Number("camera.pan",0,-90,90),0);
                if(_freeCamera && Designing)
                {
                    origin+=_cameraOffset;
                    origin=origin.Clamp(new Vector3(left,0.3f,1),new Vector3(right,Ceiling()-0.3f,54));
                    angles+=_cameraAngles;
                }
                if(EditScene && _section is "objects" or "light" or "background" or "media" or "case")
                {
                    origin=new Vector3(Width()/2,Top()/2,Math.Max(Top()*2.7f,Width()*1.6f)+(_section=="media"?28:8));
                    angles=Vector3.Zero;
                }
                goal=new Transform3D(Basis.FromEuler(angles*(Mathf.Pi/180)),origin);
            }
            cameraMove?.Kill();
            cameraMove = null;
            bool glide = cameraPlaced && !display.ReduceMotion && !preview && camera.IsInsideTree() && camera.Transform.Origin.DistanceTo(goal.Origin) > 0.01f;
            // While gliding, the boxes between the old and the new framing stay built.
            var from = shownCentre;
            float fromHalfHeight = cameraGoalSize / 2;
            // Boxes are culled by the view at their back, a little wider than the view at their front.
            float reach = (distance + Depth() / 2) / distance;
            float spanWidth = Math.Max(halfWidth, fromHalfHeight * aspect) * reach, spanHeight = Math.Max(halfHeight, fromHalfHeight) * reach;
            // R11: going to the television and back is a slow, smooth move; ordinary moves stay quick.
            bool facing = watching || atTelevision;
            bool toTelevision = facing != cameraWatching;
            cameraWatching = facing;
            if (glide)
            {
                cameraMove = toTelevision
                    ? camera.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut)
                    : camera.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                cameraMove.TweenProperty(camera, "transform", goal, toTelevision ? ShelfTelevisionGlide : 0.32);
            }
            else
                camera.Transform = goal;
            cameraGoal = goal;
            cameraGoalSize = size;
            camera.SetMeta("goal", goal.Origin);
            camera.SetMeta("goal_size", size);
            cameraPlaced = true;
            shownCentre = new Vector2(x, y);
            float cullLeft = glide ? Math.Min(x, from.X) - spanWidth : x - halfWidth * reach, cullRight = glide ? Math.Max(x, from.X) + spanWidth : x + halfWidth * reach;
            float cullBottom = glide ? Math.Min(y, from.Y) - spanHeight : y - halfHeight * reach, cullTop = glide ? Math.Max(y, from.Y) + spanHeight : y + halfHeight * reach;

            if(Designing || design.Keys.Any(k=>k.StartsWith("camera.")))
            {
                float range=Math.Max(halfWidth,camera.Position.Z*0.6f);
                cullLeft=Math.Min(cullLeft,camera.Position.X-range);
                cullRight=Math.Max(cullRight,camera.Position.X+range);
                cullBottom=0;cullTop=Top();
            }
            var accent = PhysicalMaterial(display.HighContrast ? new Color("ffff38") : new Color("f3ae65"), false, 0.6f);
            for (int line = 0; line < rows.Count; line++)
            {
                float rest = Rest(line);
                if (rest > cullTop + 1 || rest + Units(layout.RowHeight) < cullBottom - 1)
                    continue;
                var (first, last) = layout.Visible(line, (cullLeft - 1) / ShelfMm, (cullRight + 1) / ShelfMm);
                for (int index = first; index <= last; index++)
                {
                    var slot = layout.Lines[line].Slots[index];
                    bool selected = (!EditScene || _section=="books") && line == row && index == column && mode != ShelfMode.MoveShelf && !inRecords;
                    float boxDepth = Units(slot.Depth);
                    // R5: the selected box comes fully out of the shelf; once its case floats in front, the spine hides.
                    float z = Depth() / 2 - 0.05f - boxDepth / 2 + (selected ? boxDepth + 0.15f : 0);
                    bool hidden = selected && floatingShown && floatingGame == slot.Game.Id;
                    bool dim = AvailabilityOf(slot.Game) is GameAvailability.NotInstalled or GameAvailability.MissingFile;
                    var shellSize = new Vector3(Units(slot.Thickness), Units(slot.Height), boxDepth);
                    var shellPosition = new Vector3(Units(slot.Center), rest + Units(slot.Height) / 2 + Units(slot.Lift), z);
                    if(selected && EditScene && _moveOrigin>=0)
                    {
                        var ghost=new StandardMaterial3D {Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=new Color(1,0.75f,0.3f,0.45f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded};
                        ShelfBox(rack,"Placement",shellSize, shellPosition-Vector3.Back*(boxDepth+0.15f),ghost);
                    }
                    var shellMaterial = selected && mode == ShelfMode.MoveGame ? accent : BoxMaterial(slot.Assignment, slot.Game, display.HighContrast);
                    var artMaterial = Art(slot.Game, slot.FaceOut ? ResourceKind.FrontCover : ResourceKind.Spine);
                    string artKey = $"{slot.FaceOut}:{artMaterial?.GetInstanceId() ?? 0}:{dim}";
                    if (kept.Remove(slot.Game.Id, out var reused) && reused.Mesh is BoxMesh reusedMesh && reusedMesh.Size.IsEqualApprox(shellSize)
                        && (string)reused.GetMeta("art") == artKey)
                    {
                        reused.Position = shellPosition;
                        reused.MaterialOverride = shellMaterial;
                        reused.Visible = !hidden;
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
                    box.Visible = !hidden;
                    box.SetMeta("game", slot.Game.Id);
                    box.SetMeta("art", artKey);
                    // The visible face takes its art, or stays empty when there is none.
                    if (artMaterial is not null)
                    {
                        using var quad = new QuadMesh { Size = slot.Stacked?new Vector2(Units(slot.Height), Units(slot.Thickness)):new Vector2(Units(slot.Thickness), Units(slot.Height)) };
                        box.AddChild(new MeshInstance3D
                        {
                            Name = slot.FaceOut ? "ShelfCover" : "ShelfSpine", Mesh = quad, RotationDegrees = new Vector3(0,0,slot.Stacked?90:0), Position = new Vector3(0, 0, boxDepth / 2 + 0.002f),
                            MaterialOverride = artMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                        });
                    }
                    // A game that is not installed stands dimmed, as if in the shade of its neighbours.
                    if (dim)
                    {
                        using var shade = new QuadMesh { Size = new Vector2(Units(slot.Thickness), Units(slot.Height)) };
                        box.AddChild(new MeshInstance3D
                        {
                            Name = "ShelfDim", Mesh = shade, Position = new Vector3(0, 0, boxDepth / 2 + 0.004f), MaterialOverride = ShelfDimMaterial,
                            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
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
            UpdateFloating();
            RenderPanel();
        }

        Texture2D? ShelfLogo(string key)
        {
            if (!logos.TryGetValue(key, out var media))
                return null;
            if (!logoTextures.TryGetValue(media, out var texture))
                logoTextures[media] = texture = LoadGridMedia(media, reduceMotion: true) is var (frames, _) ? frames[0] : null;
            return texture;
        }

        // ---- R5: the selected case floating in front of the shelf ----
        ShelfSlot? FloatingSlot() => mode == ShelfMode.Browse && !inRecords && !watching && !atTelevision && !preview && !samples && profile is not null ? Selected() : null;

        Vector3 SpinePosition(ShelfSlot slot, int line) =>
            new(Units(slot.Center), Rest(line) + Units(slot.Height) / 2, Depth() / 2 - 0.05f + 0.15f + Units(slot.Depth) / 2);

        Vector3 FloatPosition(ShelfSlot slot, int line) =>
            new(Units(slot.Center), Rest(line) + Units(layout.RowHeight) / 2 + 0.15f, Depth() / 2 + ShelfFloat);

        void ClearFloating()
        {
            floatingMove?.Kill();
            floatingMove = null;
            floatTimer.Stop();
            foreach (var node in floating.GetChildren())
            {
                floating.RemoveChild(node);
                node.QueueFree();
            }
            floatingShown = false;
            floatingSize = Vector3.Zero;
        }

        void UpdateFloating()
        {
            long id = EditScene?0:FloatingSlot()?.Game.Id ?? 0;
            if (id == floatingGame)
            {
                // The shelf may have moved under the case (zoom, reorder): it keeps floating at its place.
                if (floatingShown && FloatingSlot() is { } same && floatingMove is null)
                    floating.Position = FloatPosition(same, row);
                return;
            }
            ClearFloating();
            floatingGame = id;
            if (id != 0)
                floatTimer.Start(display.ReduceMotion ? 0.01 : 0.14);
        }

        void BuildFloating()
        {
            if (FloatingSlot() is not { } slot || slot.Game.Id != floatingGame || !IsInstanceValid(floating))
                return;
            var game = slot.Game;
            var built = BuildPhysicalModel(floating, "ShelfFloatingModel", profile!, game, slot.Assignment, _database.Metadata.GetDetails(game.Id));
            // The model is in metres; the shelf counts in tenths of a metre.
            built.Root.Scale = Vector3.One * (Millimetre / ShelfMm);
            floatingSize = built.Size * (Millimetre / ShelfMm);
            floatingShown = true;
            if (rack.GetNodeOrNull<MeshInstance3D>($"ShelfBox{game.Id}") is { } spine)
                spine.Visible = false;
            // It leaves the shelf spine first, as it stood, then turns its cover to the room while it floats out.
            var target = FloatPosition(slot, row);
            var turned = new Vector3(0, slot.FaceOut ? 0 : -16, 0);
            if (display.ReduceMotion)
            {
                floating.Position = target;
                floating.RotationDegrees = turned;
            }
            else
            {
                floating.Position = SpinePosition(slot, row);
                floating.RotationDegrees = new Vector3(0, slot.FaceOut ? 0 : 90, 0);
                floatingMove = floating.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                floatingMove.TweenProperty(floating, "position", target, 0.42);
                floatingMove.TweenProperty(floating, "rotation_degrees", turned, 0.5);
                floatingMove.Chain().TweenCallback(Callable.From(() =>
                {
                    // Then it hovers gently until the selection changes.
                    floatingMove = floating.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                    floatingMove.TweenProperty(floating, "position:y", target.Y + 0.05f, 1.6);
                    floatingMove.TweenProperty(floating, "position:y", target.Y - 0.05f, 1.6);
                }));
            }
            RenderPanel();
        }

        Vector2 Focus()
        {
            if ((watching || atTelevision) && television is not null)
                return new Vector2(television.Center.X + television.Body.X * 0.35f, television.Center.Y);
            if (inRecords)
                return records.Focus();
            if (mode == ShelfMode.Decorate)
            {
                if (decoration >= 0 && decoration < decorations.Count && decor.GetNodeOrNull<Node3D>($"ShelfDecoration{decorations[decoration].Id}") is { } shown)
                    return new Vector2(shown.Position.X, shown.Position.Y);
                return new Vector2(Width() / 2, ShelfBaseHeight / 2 + 0.6f);
            }
            if (rows.Count == 0)
                return new Vector2((Walls().Left + Walls().Right) / 2, Top() / 2);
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
                    : T($"Decorar: mueve con la cruceta, gira con los hombros, escala con los gatillos o + y -, {InspectShortcut()} o Supr la quita, Confirmar elige la siguiente y Atrás termina.",
                        $"Decorate: move with the D-pad, rotate with the shoulders, scale with the triggers or + and -, {InspectShortcut()} or Delete removes it, Confirm picks the next one and Back finishes."),
                // While browsing, the control hints of the shell already say it (R1).
                _ => ""
            };
            hint.Visible = hint.Text.Length > 0;
            var slot = Selected();
            inspectButton.Visible = videosButton.Visible = playButton.Visible = true;
            colorButton.Visible = false;
            foreach (var label in new[] { title, platformLabel, facts })
                label.CustomMinimumSize = new Vector2(260, 0);
            deckPanel.Visible = false;
            if (!inRecords || mode != ShelfMode.Browse || preview)
                trackPanel.Visible = false;
            if (!atTelevision || mode != ShelfMode.Browse || preview)
                trailersOpen = false;
            trailerPanel.Visible = trailersOpen && !watching;
            if (!inRecords && !atTelevision || mode != ShelfMode.Browse || preview)
            {
                recordHints.Visible = false;
                recordHintKey = "";
            }
            if (atTelevision && mode == ShelfMode.Browse && !preview)
            {
                RenderTelevisionPanel();
                return;
            }
            if (inRecords)
            {
                actions.Visible = true;
                RenderRecordsPanel();
                return;
            }
            playButton.Text = T("Jugar", "Play");
            inspectButton.Text = T("Inspeccionar caja", "Inspect box");
            if (rows.Count == 0)
            {
                title.Text = T("Los estantes están vacíos", "The shelves are empty");
                platformLabel.Text = T("Añade juegos en Menú › Biblioteca de juegos", "Add games in Menu › Game library");
                facts.Text = "";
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
                var parts = new List<string>();
                if (!samples && game.Id > 0)
                {
                    // R5: platform, year, rating and status, then the format and the play time.
                    var personal = profile is null ? game.Personal : _library.GetPersonalDetails(profile.Id, game.Id);
                    string yearText = ShelfStore.ReleaseYear(_database.Metadata.GetDetails(game.Id)) is int year
                        ? year.ToString(System.Globalization.CultureInfo.InvariantCulture) : T("Año desconocido", "Unknown year");
                    platformLabel.Text = $"{game.Platform} · {yearText}";
                    string stars = personal.Rating is int rating ? new string('★', rating) + new string('☆', 5 - rating) : T("Sin valorar", "Unrated");
                    parts.Add($"{stars} · {GameStatusLabel(personal.Status)}"
                        + (AvailabilityOf(game) switch
                        {
                            GameAvailability.NotInstalled => T(" · No instalado", " · Not installed"),
                            GameAvailability.MissingFile => T(" · Archivo no encontrado", " · File not found"),
                            _ => ""
                        }));
                }
                parts.Add($"{format.Name(_language)} · {format.Width:0.#} × {format.Height:0.#} × {format.Depth:0.#} mm");
                if (!samples && game.Id > 0)
                {
                    if (profile is not null && _database.Sessions.Get(profile.Id, game.Id) is { Launches: > 0 } stats)
                        parts.Add(T($"{FormatPlayTime(stats.Observed)} jugado", $"{FormatPlayTime(stats.Observed)} played"));
                }
                facts.Text = string.Join("\n", parts);
            }
            playButton.Disabled = inspectButton.Disabled = videosButton.Disabled = slot is null || samples;
            // R16: the empty room shows only its message, without actions that do nothing.
            actions.Visible = rows.Count > 0;
            videosButton.Text = slot is not null && !samples && _database.Videos.List(slot.Game.Id).Count is int count and > 0
                ? T($"Vídeos ({count})", $"Videos ({count})") : T("Vídeos", "Videos");
            panel.ResetSize();
            // Beside the floating case (or the spine until it floats), on its right, centred on it.
            float halfCase = floatingShown ? Math.Max(floatingSize.X, floatingSize.Z) / 2 + 0.15f : Units(slot?.Thickness ?? 0) / 2;
            Vector2 anchor = slot is null
                ? new Vector2(stage.Size.X - panel.Size.X - 12, 12)
                : Project((floatingShown ? FloatPosition(slot, row) : SpinePosition(slot, row)) + new Vector3(halfCase, 0, 0)) + new Vector2(24, -panel.Size.Y / 2);
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - panel.Size.X - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - 8)));
            panel.Visible = !Designing && mode != ShelfMode.Decorate && !watching;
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
            // R11: the controls float in a panel beside the television, centred on its screen.
            Rect2 Beside()
            {
                if (television is null || !IsInstanceValid(stage))
                    return default;
                var area = stage.GetGlobalRect();
                var edge = Project(television.Center + new Vector3(television.Body.X / 2 + 0.4f, 0, 0));
                float width = Math.Min(area.Size.X * 0.28f, area.Size.X - edge.X - 16);
                float height = Math.Max(120, area.Size.Y * 0.17f);
                return width < 140 ? default
                    : new Rect2(area.Position + new Vector2(edge.X, Clamp(edge.Y - height / 2, 8, area.Size.Y - height - 8)), new Vector2(width, height));
            }
            PlayVideo(profile!, video, VideoSurface.Television, surface, region: Beside, television: texture => television?.Show(texture), closed: () =>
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
            bool onDeck = records.Row == ShelfRecords.Turntable;
            var album = onDeck ? _music.Album : records.Selected;
            if (mode == ShelfMode.Browse && !preview)
            {
                RenderRecordHints(onDeck);
                RenderTracks(onDeck ? album : null);
            }
            if (records.Row == ShelfRecords.Turntable)
            {
                title.Text = album?.Title ?? T("Tornamesa", "Turntable");
                platformLabel.Text = _music.Track is { } track ? (_music.Playing ? "" : T("En pausa · ", "Paused · ")) + track.Title : T("Sin disco", "No record");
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
            colorButton.Visible = !preview;
            colorButton.Disabled = album is null;
            // The records have no videos: that button belongs to the games.
            videosButton.Visible = false;
            // On the turntable the transport card replaces the Play button.
            bool deck = onDeck && album is not null && mode == ShelfMode.Browse && !preview;
            playButton.Visible = !deck;
            if (!deck)
                deckCursor = -1;
            // User's instruction (2026-12-14): on the turntable the card takes the room on its right, so its text wraps
            // less and the card is lower, and it stands near the bottom: the sleeve behind it stays in view.
            Vector2 side = Project(records.Anchor()) + new Vector2(18, 0);
            float textWidth = deck ? Math.Clamp(stage.Size.X - Math.Max(8, side.X) - 16 - 30, 260, 620) : 260;
            foreach (var label in new[] { title, platformLabel, facts })
                label.CustomMinimumSize = new Vector2(textWidth, 0);
            panel.ResetSize();
            deckPanel.Visible = deck;
            float below = 0;
            if (deck)
            {
                deckPanel.ResetSize();
                deckPanel.Size = new Vector2(Math.Max(panel.Size.X, deckPanel.GetCombinedMinimumSize().X), deckPanel.GetCombinedMinimumSize().Y);
                below = 8 + deckPanel.Size.Y;
            }
            Vector2 anchor = side + new Vector2(0, -(panel.Size.Y + below) / 2);
            if (deck)
                anchor.Y = stage.Size.Y - panel.Size.Y - below - 110;
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - Math.Max(panel.Size.X, deckPanel.Size.X) - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - below - 8)));
            panel.Visible = mode != ShelfMode.Decorate;
            if (deck)
            {
                if (deckPanel.Size.X < panel.Size.X)
                    deckPanel.Size = new Vector2(panel.Size.X, deckPanel.Size.Y);
                deckPanel.Position = panel.Position + new Vector2(0, panel.Size.Y + 8);
                UpdateDeck();
            }
        }

        // The keys of the cabinet as chips and words, like the shell's hints; rebuilt only when they change.
        void RenderRecordHints(bool onDeck)
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            string confirm = controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
            string back = controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
            var list = onDeck && deckCursor >= 0
                ? new List<ControlHint>
                {
                    new("←→", T("Control", "Control"), null),
                    new(confirm, T("Pulsar", "Press"), null),
                    new("↑↓", T("Volumen", "Volume"), null),
                    new(back, T("Volver a las canciones", "Back to the songs"), null)
                }
                : onDeck
                ? new List<ControlHint>
                {
                    new("↑↓", T("Canción", "Song"), null),
                    new(confirm, T("Reproducir o pausar", "Play or pause"), null),
                    new("→", T("Controles", "Controls"), null),
                    new(HintKey(ShortcutAction.Inspect), T("Inspeccionar la funda", "Inspect the sleeve"), null),
                    new(back, T("Volver al mueble", "Back to the cabinet"), null)
                }
                : new List<ControlHint>
                {
                    new(confirm, T("Reproducir el álbum", "Play the album"), null),
                    new(HintKey(ShortcutAction.Inspect), T("Inspeccionar vinilo", "Inspect record"), null),
                    new(HintKey(ShortcutAction.ViewOptions), T("Opciones del vinilo", "Record options"), null),
                    new("↑", T("Tornamesa", "Turntable"), null),
                    new("←", T("Juegos", "Games"), null)
                };
            list.Add(new(ZoneKeys(), T("Tele · librero · vinilos", "TV · bookcase · records"), null));
            Chips(list);
        }

        // LB / RB (Q / E on the keyboard) go from zone to zone.
        string ZoneKeys() => _lastInput == InputKind.Controller
            ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, CurrentSymbols())} {LauncherInput.ButtonName(JoyButton.RightShoulder, CurrentSymbols())}" : "Q E";

        void Chips(List<ControlHint> list)
        {
            hint.Visible = false;
            recordHints.Visible = true;
            string key = string.Join("|", list.Select(item => item.Key + item.Text)) + _style.GetHashCode();
            if (key == recordHintKey)
                return;
            recordHintKey = key;
            foreach (var child in recordHints.GetChildren())
            {
                recordHints.RemoveChild(child);
                child.QueueFree();
            }
            int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
            recordHints.AddThemeConstantOverride("h_separation", _style.HintSpacing);
            foreach (var item in list)
                recordHints.AddChild(HintItem(item, _style, size));
        }

        // The songs of the album on the turntable, in the card on the left, with the cursor and the song playing.
        void RenderTracks(MusicAlbum? album)
        {
            // While the record's colour is chosen the songs stay aside (2026-12-14).
            trackPanel.Visible = album is not null && _windowLayer.Active?.Name != "VinylColor";
            if (album is null)
                return;
            var songs = _database.Music.Tracks(album.Id);
            int playing = songs.ToList().FindIndex(song => song.Id == _music.Track?.Id);
            long now = _music.Track?.Id ?? 0;
            // The cursor follows the song playing while it rests on it; moved elsewhere, it stays where the user left it.
            int cursor = songs.ToList().FindIndex(song => song.Id == cursorTrack);
            if (cursor < 0 || now != lastPlaying && cursorTrack == lastPlaying)
            {
                cursorTrack = now;
                cursor = playing;
            }
            lastPlaying = now;
            trackCursor = cursor >= 0 ? cursor : Math.Max(0, playing);
            if (trackList.ItemCount != songs.Count || (long)trackList.GetMeta("album", 0L) != album.Id)
            {
                trackList.Clear();
                trackList.SetMeta("album", album.Id);
                foreach (var song in songs)
                    trackList.AddItem("");
            }
            for (int index = 0; index < songs.Count; index++)
            {
                var song = songs[index];
                var color = index == playing ? (display.HighContrast ? Colors.Yellow : new Color("f3ae65")) : Colors.White;
                trackList.SetItemText(index, $"{song.Number:00}  {song.Title}  {MusicTime(song.DurationMs)}");
                trackList.SetItemIcon(index, index == playing ? UniversalIcons.Get(_music.Playing ? "play" : "pause", markSize) : blankMark);
                trackList.SetItemIconModulate(index, color);
                trackList.SetItemCustomFgColor(index, color);
            }
            // With the cursor on the controls no song is marked: only one place shows the cursor (2026-12-14).
            if (deckCursor >= 0)
                trackList.DeselectAll();
            else if (songs.Count > 0 && (!trackList.IsSelected(trackCursor) || trackList.GetSelectedItems().Length != 1))
            {
                trackList.Select(trackCursor);
                trackList.EnsureCurrentIsVisible();
            }
            // On the left of the window, centred in height between the top and the hints.
            float height = Math.Min(stage.Size.Y * 0.62f, 60 + songs.Count * (trackList.GetThemeFontSize("font_size") + 12));
            trackPanel.Size = new Vector2(trackPanel.GetCombinedMinimumSize().X, height);
            trackPanel.Position = new Vector2(24, Math.Max(16, (stage.Size.Y - height) / 2 - 40));
        }

        // The transport card is on screen (the turntable with a record, browsing).
        bool DeckShown() => IsInstanceValid(deckPanel) && deckPanel.Visible && inRecords && records.Row == ShelfRecords.Turntable && mode == ShelfMode.Browse;

        // Up and down on the turntable: the cursor of the songs. Returns false when there is no list.
        bool MoveTrackCursor(int step)
        {
            if (_music.Album is not { } album)
                return false;
            var songs = _database.Music.Tracks(album.Id);
            if (songs.Count == 0)
                return false;
            // The list wraps: down from the last song goes to the first, up from the first to the last (instrucción del usuario, 2026-12-14).
            trackCursor = ((trackCursor + step) % songs.Count + songs.Count) % songs.Count;
            cursorTrack = songs[trackCursor].Id;
            return true;
        }

        // Confirm on the turntable: the song under the cursor plays; on the one playing it pauses or resumes.
        void PlayCursor()
        {
            if (_music.Album is not { } album)
                return;
            var songs = _database.Music.Tracks(album.Id);
            if (trackCursor < 0 || trackCursor >= songs.Count || songs[trackCursor].Id == _music.Track?.Id)
                _music.Toggle();
            else
                _music.Play([.. songs.Select(song => song.Id)], trackCursor);
        }

        // The television as a zone of its own: Confirm opens the panel of trailers on the right.
        void RenderTelevisionPanel()
        {
            bool controller = _lastInput == InputKind.Controller;
            string confirm = controller ? LauncherInput.ButtonLabel(CurrentSymbols(), _controls.Confirm) : "Enter";
            string back = controller ? LauncherInput.ButtonLabel(CurrentSymbols(), _controls.Back) : "Esc";
            if (trailersOpen)
            {
                Chips(
                [
                    new("↑↓", T("Elegir", "Choose"), null),
                    new(confirm, trailerCursor < trailers.Count ? T("Reproducir", "Play") : T("Añadir tráiler", "Add a trailer"), null),
                    new(back, T("Cerrar los tráilers", "Close the trailers"), null)
                ]);
                panel.Visible = false;
                RenderTrailers();
                return;
            }
            Chips(
            [
                new(confirm, T("Tráilers", "Trailers"), null),
                new(HintKey(ShortcutAction.ViewOptions), T("Opciones del televisor", "Television options"), null),
                new(back, T("Volver al librero", "Back to the bookcase"), null),
                new(ZoneKeys(), T("Tele · librero · vinilos", "TV · bookcase · records"), null)
            ]);
            int count = samples ? 0 : TrailerCount();
            actions.Visible = true;
            title.Text = T("Televisor", "Television");
            platformLabel.Text = TelevisionName(_database.GetVideoPreferences(profileId).Television, T);
            facts.Text = count > 0 ? T($"{count} tráiler(s) en tus juegos", $"{count} trailer(s) in your games")
                : T("Sin tráilers todavía: ábrelos para añadir uno.", "No trailers yet: open them to add one.");
            playButton.Text = T("Tráilers", "Trailers");
            playButton.Disabled = samples;
            inspectButton.Visible = false;
            videosButton.Visible = false;
            panel.ResetSize();
            Vector2 anchor = television is null ? new Vector2(stage.Size.X - panel.Size.X - 12, 12)
                : Project(television.Center + new Vector3(television.Body.X / 2 + 0.4f, 0, 0)) + new Vector2(0, -panel.Size.Y / 2);
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - panel.Size.X - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - 8)));
            panel.Visible = !watching;
        }

        // The trailers of the games in the library, the one added last first.
        int TrailerCount()
        {
            var games = _library.ListAll(profileId).Select(game => game.Id).ToHashSet();
            return _database.Videos.All().Count(video => games.Contains(video.GameId));
        }

        void LoadTrailers()
        {
            var games = _library.ListAll(profileId).ToDictionary(game => game.Id);
            trailers.Clear();
            foreach (var video in _database.Videos.All())
                if (games.TryGetValue(video.GameId, out var game))
                    trailers.Add((video, game));
            trailerList.Clear();
            var placeholder = UniversalIcons.Get("video", 54);
            foreach (var (video, game) in trailers)
            {
                int index = trailerList.AddItem(video.Title, VideoThumbnail(video.Thumbnail) ?? placeholder);
                trailerList.SetItemTooltip(index, $"{game.Title} · {VideoLine(video)}");
            }
            trailerCursor = Math.Clamp(trailerCursor, 0, trailers.Count);
        }

        void OpenTrailers()
        {
            if (preview || samples || television is null || mode != ShelfMode.Browse || watching)
                return;
            atTelevision = true;
            inRecords = false;
            trailerCursor = 0;
            LoadTrailers();
            trailersOpen = true;
            Render();
            // It slides in from the right, like the universal menu.
            trailerSlide?.Kill();
            trailerSlide = null;
            if (!display.ReduceMotion && stage.Size.X > 0)
            {
                var goal = trailerPanel.Position;
                trailerPanel.Position = new Vector2(stage.Size.X, goal.Y);
                trailerSlide = trailerPanel.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                trailerSlide.TweenProperty(trailerPanel, "position:x", goal.X, 0.25);
            }
        }

        void RenderTrailers()
        {
            trailerEmpty.Visible = trailers.Count == 0;
            trailerList.Visible = trailers.Count > 0;
            if (trailerCursor < trailers.Count)
            {
                if (!trailerList.IsSelected(trailerCursor))
                    trailerList.Select(trailerCursor);
                trailerList.EnsureCurrentIsVisible();
                var (video, game) = trailers[trailerCursor];
                var parts = new List<string> { game.Title, VideoKindName(video.Kind) };
                if (video.DurationMs > 0)
                    parts.Add(MusicTime(video.DurationMs));
                parts.Add(VideoWhere(video));
                trailerDetail.Text = string.Join(" · ", parts);
                addTrailer.RemoveThemeStyleboxOverride("normal");
            }
            else
            {
                trailerList.DeselectAll();
                trailerDetail.Text = T("Elige un juego y busca su tráiler en YouTube.", "Choose a game and find its trailer on YouTube.");
                addTrailer.AddThemeStyleboxOverride("normal", trailerChosen);
            }
            trailerDetail.Visible = trailerDetail.Text.Length > 0;
            float width = Math.Min(Math.Max(320, stage.Size.X * 0.34f), Math.Max(200, stage.Size.X - 32));
            float height = Math.Max(160, stage.Size.Y - 16 - 110);
            trailerPanel.Size = new Vector2(width, height);
            var place = new Vector2(stage.Size.X - width - 16, 16);
            if (trailerSlide is null || !trailerSlide.IsRunning())
                trailerPanel.Position = place;
            else
                trailerPanel.Position = new Vector2(trailerPanel.Position.X, place.Y);
        }

        // Confirm on the trailers: the one under the cursor plays on the television; on the button, a new one is added.
        void ChooseTrailer()
        {
            if (!trailersOpen || watching)
                return;
            if (trailerCursor < trailers.Count)
            {
                WatchVideo(trailers[trailerCursor].Video);
                return;
            }
            // Choose the game, search and add; going back returns to the television with the list, the new one first.
            string? key = rows.Count > 0 ? rows[row].Key : null;
            var selected = Selected()?.Game;
            ShowTrailerGamePicker(profile!, selected, () => ShowShelf(profile!, key, selected?.Id ?? 0, trailers: true));
        }

        // The camera to a zone (and a zoom) while an options window edits it; EndAim puts back where the user was.
        void AimAt(int zone, ShelfZoom? zoom = null, int recordRow = -1)
        {
            if (!IsInstanceValid(surface) || watching || mode != ShelfMode.Browse)
                return;
            aimBack ??= (Zone(), aimZoom, records.Row);
            aimZoom = zoom;
            atTelevision = zone == 0 && television is not null;
            if (zone == 2 && !preview)
            {
                if (!inRecords)
                    EnterRecords();
                if (recordRow >= 0 && records.Row != recordRow)
                    records.Row = recordRow;
            }
            else
                inRecords = false;
            Render();
        }

        void EndAim()
        {
            if (aimBack is not { } back || !IsInstanceValid(surface))
                return;
            aimBack = null;
            aimZoom = back.Zoom;
            atTelevision = back.Zone == 0 && television is not null;
            inRecords = back.Zone == 2 && !preview;
            records.Row = back.RecordRow;
            Render();
        }

        // Each field aims the camera when it takes the focus; the window's first aim happens as it opens.
        void Aims(PopupPanel dialog, Action first, params (IEnumerable<Control> Fields, Action Aim)[] parts)
        {
            foreach (var (fields, aim) in parts)
                foreach (var field in fields)
                    field.FocusEntered += aim;
            first();
            dialog.PopupHide += EndAim;
        }

        // The television's options, with the camera on the television while they change.
        void ShowTelevisionOptions(Control opener)
        {
            var dialog = ShowTelevisionLook(profile!, opener, () =>
            {
                BuildRoom();
                Render();
            });
            Aims(dialog, () => AimAt(0));
        }

        // LB / RB: television ← bookcase → cabinet. Returns the zone now shown (0 television, 1 bookcase, 2 cabinet).
        int Zone() => atTelevision ? 0 : inRecords ? 2 : 1;

        void SetZone(int zone)
        {
            zone = Math.Clamp(zone, television is null ? 1 : 0, preview ? 1 : 2);
            if (zone == Zone() || mode != ShelfMode.Browse || watching)
                return;
            atTelevision = zone == 0;
            if (zone == 2)
                EnterRecords();
            else
            {
                inRecords = false;
                Render();
            }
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
            // R17: the art is decoded away from the main thread and the box shows no face until it arrives, so
            // browsing never waits for a picture. When it arrives the view is drawn again (once per frame at most) with an
            // ordinary opaque material: no transparent stand-in, whose extra shader variant stalled the first opening.
            if (pendingArt.ContainsKey(key))
                return null;
            pendingArt[key] = 0;
            int limit = kind == ResourceKind.Spine ? CurrentGraphics.SpineMax : CurrentGraphics.TextureMax;
            long gameId = game.Id;
            int generation = artGeneration;
            _ = Task.Run(async () =>
            {
                await artSlots.WaitAsync();
                Image? image = null;
                try
                {
                    // Boxes that left the view before their turn are not decoded.
                    if (pendingArt.ContainsKey(key))
                    {
                        image = LoadPresentationImage(gameId, kind, limit);
                        image?.GenerateMipmaps();
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                finally { artSlots.Release(); }
                var decoded = image;
                Callable.From(() =>
                {
                    using (decoded)
                    {
                        if (generation != artGeneration || !pendingArt.TryRemove(key, out _) || !IsInstanceValid(surface) || !surface.IsInsideTree())
                            return;
                        // The texture's own reference is released at once: the material keeps it alive, and an
                        // undisposed wrapper would hold its video memory until the garbage collector ran.
                        using var texture = decoded is null ? null : ImageTexture.CreateFromImage(decoded);
                        spines[key] = texture is null ? null : new StandardMaterial3D
                        {
                            AlbedoTexture = texture, Roughness = 0.6f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
                        };
                        artUse[key] = renderCount;
                        if (spines[key] is { } arrived)
                            AttachArt(key, arrived);
                    }
                }).CallDeferred();
            });
            return null;
        }

        // R17: the face of a box whose art has just arrived is added to that box alone, without drawing the view again.
        void AttachArt(long key, StandardMaterial3D material)
        {
            bool cover = key < 0;
            foreach (var node in rack.GetChildren())
            {
                if (node is not MeshInstance3D { Mesh: BoxMesh mesh } box || !box.HasMeta("game") || (long)box.GetMeta("game") != Math.Abs(key)
                    || box.IsQueuedForDeletion() || ((string)box.GetMeta("art")).Split(':') is not [var faceOut, _, var dim] || bool.Parse(faceOut) != cover
                    || box.GetNodeOrNull(cover ? "ShelfCover" : "ShelfSpine") is not null)
                    continue;
                using var quad = new QuadMesh { Size = new Vector2(mesh.Size.X, mesh.Size.Y) };
                box.AddChild(new MeshInstance3D
                {
                    Name = cover ? "ShelfCover" : "ShelfSpine", Mesh = quad, Position = new Vector3(0, 0, mesh.Size.Z / 2 + 0.002f),
                    MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
                box.SetMeta("art", $"{faceOut}:{material.GetInstanceId()}:{dim}");
            }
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
                pendingArt.TryRemove(stale, out _);
            }
        }

        void ReleaseArt()
        {
            foreach (var material in spines.Values)
                material?.Dispose();
            spines.Clear();
            artUse.Clear();
            pendingArt.Clear();
            artGeneration++;
        }

        void Horizontal(int step)
        {
            // From the television, right returns to the bookcase (not while its trailers are open).
            if (atTelevision)
            {
                if (step > 0 && !trailersOpen)
                    SetZone(1);
                return;
            }
            if (inRecords)
            {
                // On the turntable Right goes from the songs to the controls, and Left from the first control back.
                if (DeckShown())
                {
                    deckCursor = deckCursor < 0 ? (step > 0 ? 0 : -1) : deckCursor + step < 0 ? -1 : Math.Min(deckCursor + step, deckControls.Count - 1);
                    Render();
                    return;
                }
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
            if (trailersOpen)
            {
                trailerCursor = Math.Clamp(trailerCursor + step, 0, trailers.Count);
                Render();
                return;
            }
            if (atTelevision)
                return;
            if (inRecords)
            {
                // On the controls up and down set the volume.
                if (DeckShown() && deckCursor >= 0)
                {
                    _music.SetVolume(Math.Clamp(_music.Volume - step * 5, 0, 100));
                    UpdateDeck();
                    return;
                }
                // On the turntable up and down go round the songs; Back returns to the cabinet.
                if (!(records.Row == ShelfRecords.Turntable && mode == ShelfMode.Browse && MoveTrackCursor(step)))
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
            if (!preview && !Designing)
                _database.Shelves.SavePreferences(profileId, preferences);
            Render();
        }

        void Pick(Vector2 local)
        {
            // A click while facing the television closes its trailers, or returns to the bookcase.
            if (atTelevision)
            {
                if (trailersOpen)
                    trailersOpen = false;
                else
                    atTelevision = false;
                Render();
                return;
            }
            Vector3 start = camera.ProjectRayOrigin(local);
            Vector3 direction = camera.ProjectRayNormal(local);
            if(EditScene && _onCanvas && _section=="objects" && _objectId.Length>0 && Math.Abs(direction.Z)>0.001f)
            {
                string p="object."+_objectId+".";
                if(design.On(p+"locked"))return;
                Vector3 hit=start+direction*((Depth()/2-start.Z)/direction.Z);
                int nearest=Enumerable.Range(0,Math.Max(1,rows.Count)).OrderBy(i=>Math.Abs(Rest(i)-hit.Y)).First();
                var walls=Walls();
                int place=hit.Y<1.5f?2:hit.X>=0 && hit.X<=Width() && hit.Y<Top()?0:hit.X<0 && hit.Y<8?3:hit.X>Width() && hit.Y<11?4:1;
                float x=place switch {0=>hit.X/Width(),3=>(hit.X+ShelfTvZone)/7+0.5f,4=>(hit.X-Width()-1)/8,_=>(hit.X-walls.Left)/(walls.Right-walls.Left)};
                ChangeDesign(T("Colocar","Place"),d=>{
                    d[p+"surface"]=place.ToString();
                    d[p+"x"]=Math.Clamp((int)Math.Round(x*100),0,100).ToString();
                    d[p+"row"]=(nearest+1).ToString();
                    d[p+"y"]=place==1?Math.Clamp((int)((hit.Y-Top()*0.75f)*10),0,200).ToString():"0";
                });
                return;
            }
            if(EditScene && _onCanvas && _section=="background")
            {
                _onCanvas=false;
                _designMessage=direction.Y< -0.08f?T("Suelo","Floor"):T("Paredes","Walls");
                _focusTool=direction.Y< -0.08f?3:1;
                DrawTools();
                return;
            }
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
                // Test the floating case of the selection first, then the spine plane of the shelf.
                foreach (float outset in new[] { ShelfFloat + 0.05f, 0f })
                {
                    float plane = Depth() / 2 - 0.05f + outset;
                    if (Mathf.IsZeroApprox(direction.Z))
                        return;
                    Vector3 point = start + direction * ((plane - start.Z) / direction.Z);
                    if (outset > 0)
                    {
                        if (line == row && Selected() is { } held && floatingShown)
                        {
                            var centre = FloatPosition(held, row);
                            if (Math.Abs(point.X - centre.X) <= Math.Max(floatingSize.X, floatingSize.Z) / 2 + 0.1f && Math.Abs(point.Y - centre.Y) <= floatingSize.Y / 2 + 0.1f)
                            {
                                Play();
                                return;
                            }
                        }
                        continue;
                    }
                    if (point.Y < rest || point.Y > rest + Units(layout.RowHeight))
                        continue;
                    int index = layout.SlotAt(line, point.X / ShelfMm);
                    if(index>=0 && layout.Lines[line].Slots[index].Stacked)
                    {
                        var stack=layout.Lines[line].Slots;
                        index=Enumerable.Range(0,stack.Count).FirstOrDefault(i=>stack[i].Stacked && point.X>=Units(stack[i].X)
                            && point.X<=Units(stack[i].X+stack[i].Thickness) && point.Y>=rest+Units(stack[i].Lift)
                            && point.Y<=rest+Units(stack[i].Lift+stack[i].Height),-1);
                    }
                    if (index < 0 || point.Y > rest + Units(layout.Lines[line].Slots[index].Height+layout.Lines[line].Slots[index].Lift))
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
            if (Designing)return;
            if (atTelevision && !preview && mode == ShelfMode.Browse)
            {
                if (trailersOpen)
                    ChooseTrailer();
                else
                    OpenTrailers();
                return;
            }
            if (inRecords && !preview && mode == ShelfMode.Browse)
            {
                if (records.Row == ShelfRecords.Turntable && DeckShown() && deckCursor >= 0)
                    deckControls[deckCursor].EmitSignal(BaseButton.SignalName.Pressed);
                else if (records.Row == ShelfRecords.Turntable)
                    PlayCursor();
                else if (records.Selected is { } album)
                    records.Play(album);
                Render();
                return;
            }
            if (preview || samples || launchStatus is null || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            // R5: the room fades to black as the game starts; the fade never delays the launch.
            bool fade = !display.ReduceMotion && AvailabilityOf(slot.Game) != GameAvailability.NotInstalled;
            Tween? fading = null;
            if (fade)
            {
                launchFade.Visible = true;
                launchFade.Modulate = Colors.Transparent;
                fading = launchFade.CreateTween();
                fading.TweenProperty(launchFade, "modulate:a", 1f, 0.3);
            }
            PlayGame(profile!, slot.Game, surface, launchStatus, Render);
            if (fading is not null)
            {
                fading.TweenInterval(_gameRunning ? 1.2 : 0.15);
                fading.TweenProperty(launchFade, "modulate:a", 0f, 0.35);
                fading.TweenCallback(Callable.From(() => launchFade.Visible = false));
            }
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

        // User's instruction (2026-12-14): the colour of the record on the turntable or of the selected sleeve.
        void ChangeVinylColor(Control opener)
        {
            if (inRecords && !preview && mode == ShelfMode.Browse && (records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is { } album)
                ShowVinylColor(album, opener, () =>
                {
                    if (IsInstanceValid(surface) && surface.IsInsideTree())
                        surface.GrabFocus();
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
            atTelevision = false;
            if (next == ShelfMode.Decorate)
                decoration = decorations.Count == 0 ? -1 : 0;
            BuildDecorations();
            Render();
            surface.GrabFocus();
        }

        bool Decorate(InputEvent input)
        {
            // 2026-12-12: while placing, the inspect key (X / I) or Delete removes the decoration being placed.
            if (input.IsActionPressed("launcher_inspect") || input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Delete })
            {
                RemoveDecoration(decoration);
                return true;
            }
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
            changed = changed with { X = Math.Min(changed.X, changed.Place == ShelfDecorationPlace.Wall ? (Walls().Right - 2f) / ShelfMm : layout.Width) };
            var placed = _database.Shelves.PlaceDecoration(profileId, changed);
            decorations = decorations.Select(existing => existing.Id == placed.Id ? placed : existing).ToArray();
            BuildDecorations();
            Render();
            return true;
        }

        void RemoveDecoration(int index)
        {
            if (index < 0 || index >= decorations.Count)
                return;
            _database.Shelves.DeleteDecoration(profileId, decorations[index].Id);
            Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            if (mode == ShelfMode.Decorate)
            {
                decoration = decorations.Count == 0 ? -1 : Math.Min(index, decorations.Count - 1);
                BuildDecorations();
                Render();
            }
            surface.GrabFocus();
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
            if (current is not null && !preview)
                organize.Add((T("Logotipo del estante…", "Shelf logo…"), () => ShowShelfLogo(opener, current)));
            actions.Add((T("Personalizar habitación…", "Customise room…"), () => ShowShelfRoom(opener)));
            actions.Add((T("Mueble de vinilos…", "Record cabinet…"), () => ShowCabinetLook(opener)));
            actions.Add((T("Iluminación…", "Lighting…"), () => ShowShelfLighting(opener)));
            actions.Add((T("Televisor…", "Television…"), () => ShowTelevisionOptions(opener)));
            actions.Add((T("Decorar la base", "Decorate the base"), () => StartMode(ShelfMode.Decorate)));
            actions.Add((T("Añadir decoración…", "Add decoration…"), () => ShowAddDecoration(opener)));
            // Always offered while there are decorations: the one being placed, or one chosen from the list.
            if (decorations.Count > 0)
                actions.Add((T("Quitar decoración…", "Remove decoration…"), () =>
                {
                    if (mode == ShelfMode.Decorate && decoration >= 0 && decoration < decorations.Count)
                        RemoveDecoration(decoration);
                    else
                        ShowGameActionList("ShelfRemoveDecoration", T("Quitar decoración", "Remove decoration"),
                            [.. decorations.Select((item, index) => ($"{WidgetName(item.Kind)} {index + 1} · {(item.Place == ShelfDecorationPlace.Wall ? T("pared", "wall") : T("base", "base"))}",
                                (Action)(() => RemoveDecoration(index))))], opener);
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
            var original = preferences;
            void Save(bool final)
            {
                preferences = preferences with { Order = (ShelfGameOrder)order.Selected, RowOrder = (ShelfRowOrder)rowOrder.Selected, Zoom = (ShelfZoom)zoom.Selected };
                _database.Shelves.SavePreferences(profileId, preferences);
                if (final)
                    dialog.Hide();
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            }
            apply.Pressed += () => Save(final: true);
            LivePreview(dialog, body, apply, () => Save(final: false), () =>
            {
                preferences = original;
                _database.Shelves.SavePreferences(profileId, preferences);
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            });
            // The order and the zoom are seen on the bookcase, at the zoom being chosen.
            Aims(dialog, () => AimAt(1, preferences.Zoom), ([order, rowOrder, zoom], () => AimAt(1, preferences.Zoom)));
            SetPreferencesFocus(apply, cancel, order, rowOrder, zoom);
            OpenPreferencesDialog(dialog, new Vector2I(560, 420), order);
        }

        void ShowShelfRoom(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfRoom", T("Personalizar habitación", "Customise room"), opener);
            var fields = new List<BaseButton>();
            var editors = new List<Func<ShelfSurface>>();
            var peeks = new List<Func<ShelfSurface>>();
            var aims = new List<(IEnumerable<Control> Fields, Action Aim)>();
            var original = preferences;
            Action keep = () => { };
            var status = new Label { Name = "ShelfRoomStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            // R5: ready-made rooms; choosing one applies its surfaces and light at once.
            int presetIndex = Math.Max(0, ShelfRoomPresets.All.ToList().FindIndex(item => item.Key == preferences.Preset));
            var preset = ShelfChoice(body, "ShelfRoomPreset", T("Habitación prediseñada", "Ready-made room"), presetIndex,
                [.. ShelfRoomPresets.All.Select(item => item.Name(_language))]);
            var usePreset = new Button { Name = "ShelfRoomPresetApply", Text = T("Usar esta habitación", "Use this room") };
            body.AddChild(usePreset);
            fields.Add(preset);
            fields.Add(usePreset);
            usePreset.Pressed += () =>
            {
                keep();
                preferences = preferences.WithPreset(ShelfRoomPresets.All[preset.Selected]);
                _database.Shelves.SavePreferences(profileId, preferences);
                dialog.Hide();
                lighting.Apply(preferences, display.HighContrast);
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            };
            foreach (var (key, caption, surfaceValue) in new[]
            {
                ("Furniture", T("Librero", "Bookcase"), preferences.Furniture),
                ("Walls", T("Paredes", "Walls"), preferences.Walls),
                ("Floor", T("Suelo", "Floor"), preferences.Floor),
                ("Rug", T("Alfombra", "Rug"), preferences.Rug),
                ("Trim", T("Zócalo, friso y moldura", "Skirting, wainscot and cornice"), preferences.Trim)
            })
            {
                int before = fields.Count;
                editors.Add(SurfaceEditor(body, key, caption, surfaceValue, fields, peeks));
                // The bookcase is seen close; the walls, floor, rug and trim with the whole room in view.
                aims.Add((fields.Skip(before).ToList(), key == "Furniture" ? () => AimAt(1) : () => AimAt(1, ShelfZoom.Far)));
            }
            aims.Add(([preset, usePreset], () => AimAt(1, ShelfZoom.Far)));
            var restore = new Button { Name = "ShelfRoomDefaults", Text = T("Restablecer la habitación elegida", "Restore the chosen room") };
            body.AddChild(restore);
            body.AddChild(status);
            fields.Add(restore);
            restore.Pressed += () =>
            {
                keep();
                var chosen = ShelfRoomPresets.Find(preferences.Preset) ?? ShelfRoomPresets.Default;
                preferences = preferences with { Furniture = chosen.Furniture, Walls = chosen.Walls, Floor = chosen.Floor, Rug = chosen.Rug, Trim = chosen.Trim };
                _database.Shelves.SavePreferences(profileId, preferences);
                dialog.Hide();
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            };
            apply.Pressed += () =>
            {
                try
                {
                    var surfaces = editors.Select(read => read()).ToArray();
                    preferences = preferences with { Furniture = surfaces[0], Walls = surfaces[1], Floor = surfaces[2], Rug = surfaces[3], Trim = surfaces[4] };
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
            keep = LivePreview(dialog, body, apply, () =>
            {
                var surfaces = peeks.Select(read => read()).ToArray();
                preferences = preferences with { Furniture = surfaces[0], Walls = surfaces[1], Floor = surfaces[2], Rug = surfaces[3], Trim = surfaces[4] };
                _database.Shelves.SavePreferences(profileId, preferences);
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            }, () =>
            {
                preferences = original;
                _database.Shelves.SavePreferences(profileId, preferences);
                lighting.Apply(preferences, display.HighContrast);
                Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
            });
            Aims(dialog, () => AimAt(1, ShelfZoom.Far), [.. aims]);
            SetPreferencesFocus(apply, cancel, [.. fields]);
            OpenPreferencesDialog(dialog, new Vector2I(640, 760), fields[0]);
        }

        void ShowShelfLogo(Control opener, ShelfRow shelf)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfLogo", T("Logotipo del estante", "Shelf logo"), opener);
            body.AddChild(new Label
            {
                Text = T($"La placa de «{shelf.Name}» muestra este logotipo junto a su nombre.", $"The plaque of “{shelf.Name}” shows this logo beside its name."),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            var path = new LineEdit { Name = "ShelfLogoImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = T("Archivo PNG, JPEG, WebP o BMP (hasta 20 MB)", "PNG, JPEG, WebP or BMP file (up to 20 MB)") };
            body.AddChild(path);
            var browse = new Button { Name = "ShelfLogoBrowse", Text = T("Explorar…", "Browse…") };
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp", T("Imágenes", "Images"));
            body.AddChild(browse);
            var clear = new CheckBox { Name = "ShelfLogoClear", Text = T("Quitar el logotipo", "Remove the logo"), ButtonPressed = false,
                Disabled = !logos.ContainsKey(shelf.Key) };
            body.AddChild(clear);
            var status = new Label { Name = "ShelfLogoStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            apply.Pressed += () =>
            {
                try
                {
                    if (clear.ButtonPressed)
                        _database.Shelves.SetLogo(shelf.Key, null);
                    else if (path.Text.Trim().Length > 0)
                        _database.Shelves.SetLogo(shelf.Key, path.Text.Trim());
                    dialog.Hide();
                    Reload(shelf.Key, Selected()?.Game.Id ?? 0);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : T("Elige una imagen PNG, JPEG, WebP o BMP válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP or BMP image up to 20 MB.");
                }
            };
            SetPreferencesFocus(apply, cancel, browse, clear);
            OpenPreferencesDialog(dialog, new Vector2I(560, 360), browse);
        }

        void ShowCabinetLook(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfCabinet", T("Mueble de vinilos", "Record cabinet"), opener);
            var fields = new List<BaseButton>();
            var music = _database.Music.GetPreferences(profileId);
            var peeks = new List<Func<ShelfSurface>>();
            var read = SurfaceEditor(body, "Cabinet", T("Mueble de vinilos", "Record cabinet"), music.Cabinet, fields, peeks);
            var cabinetFields = fields.ToList<Control>();
            // R9: three turntable models.
            var model = ShelfChoice(body, "ShelfTurntableModel", T("Tornamesa", "Turntable"), (int)music.Turntable,
                [.. Enum.GetValues<TurntableStyle>().Select(style => TurntableName(style, T))]);
            fields.Add(model);
            var status = new Label { Name = "ShelfCabinetStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            apply.Pressed += () =>
            {
                try
                {
                    _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Cabinet = read(), Turntable = (TurntableStyle)model.Selected });
                    dialog.Hide();
                    Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
                }
            };
            LivePreview(dialog, body, apply, () =>
            {
                _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Cabinet = peeks[0](), Turntable = (TurntableStyle)model.Selected });
                BuildRoom();
                Render();
            }, () =>
            {
                _database.Music.SavePreferences(profileId, music);
                BuildRoom();
                Render();
            });
            // The cabinet seen from the front; the turntable model on the turntable itself.
            Aims(dialog, () => AimAt(2, recordRow: ShelfRecords.Albums),
                (cabinetFields, () => AimAt(2, recordRow: ShelfRecords.Albums)), ([model], () => AimAt(2, recordRow: ShelfRecords.Turntable)));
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
            // R5: natural light without an automatic cycle: afternoon, bright day or night with the lamps lit.
            ShelfDayCycle[] moments = [ShelfDayCycle.Off, ShelfDayCycle.Day, ShelfDayCycle.Night];
            var cycle = ShelfChoice(body, "ShelfDayCycle", T("Luz natural", "Natural light"), Math.Max(0, Array.IndexOf(moments, preferences.DayCycle)),
                T("Tarde cálida", "Warm afternoon"), T("Día luminoso", "Bright day"), T("Noche con lámparas", "Night with lamps"));
            var original = preferences;
            void Save(bool final)
            {
                preferences = preferences with
                {
                    LightIntensity = ShelfIntensities[intensity.Selected], LightTemperature = ShelfTemperatures[temperature.Selected],
                    Shadows = shadows.ButtonPressed, DayCycle = moments[cycle.Selected]
                };
                _database.Shelves.SavePreferences(profileId, preferences);
                if (final)
                    dialog.Hide();
                lighting.Apply(preferences, display.HighContrast);
                Render();
            }
            apply.Pressed += () => Save(final: true);
            LivePreview(dialog, body, apply, () => Save(final: false), () =>
            {
                preferences = original;
                _database.Shelves.SavePreferences(profileId, preferences);
                lighting.Apply(preferences, display.HighContrast);
                Render();
            });
            // The light is judged on the whole room.
            Aims(dialog, () => AimAt(1, ShelfZoom.Far));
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
            // R5: a sticker goes on the bookcase's base; a poster hangs on the wall.
            var place = new OptionButton { Name = "ShelfDecorationPlace", AccessibilityName = T("Lugar", "Place") };
            place.AddItem(T("Pegatina en la base del librero", "Sticker on the bookcase base"));
            place.AddItem(T("Póster en la pared", "Poster on the wall"));
            place.Select(0);
            body.AddChild(place);
            var status = new Label { Name = "ShelfDecorationStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            kind.ItemSelected += _ => Refresh();
            apply.Pressed += () =>
            {
                bool fromPackage = kind.Selected >= kinds.Length;
                var chosen = fromPackage ? GridWidgetKind.Image : kinds[kind.Selected];
                // A new decoration appears in front of the current view so it can be placed right away.
                var where = (ShelfDecorationPlace)place.Selected;
                float x = Math.Clamp(camera.GetMeta("goal", camera.Position).AsVector3().X / ShelfMm,
                    where == ShelfDecorationPlace.Wall ? ShelfStore.MinWallX : 0, layout.Width);
                try
                {
                    _database.Shelves.AddDecoration(profileId, chosen, fromPackage ? placeable[packageChoice.Selected].Media : chosen == GridWidgetKind.Image ? path.Text : null, x, 0.5f, where);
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
                SetPreferencesFocus(apply, cancel, imageBox.Visible ? [kind, browse, place] : packageChoice.Visible ? [kind, packageChoice, place] : [kind, place]);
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

    /// <summary>Zoom with + and - or the numeric keypad (the triggers zoom in the Shelf's own input): -1 closer, +1 further.</summary>
    private static int ZoomStep(InputEvent input) => input switch
    {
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
    private Func<ShelfSurface> SurfaceEditor(VBoxContainer body, string key, string caption, ShelfSurface surfaceValue, List<BaseButton> fields,
        List<Func<ShelfSurface>>? peeks = null)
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
        // The live preview reads without importing: a new texture waits for Apply.
        peeks?.Add(() => new ShelfSurface(color.Color.ToHtml(false), (ShelfMaterial)material.Selected, clear.ButtonPressed ? null : kept));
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
    private StandardMaterial3D ShelfSurfaceMaterial(ShelfSurface surface, bool contrast, string contrastColor, float tile, ShelfPattern pattern = ShelfPattern.Grain)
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
        else if (pattern != ShelfPattern.Grain)
            material.AlbedoTexture = ShelfPatternTexture(pattern);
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
                // Wood grain runs along the boards: its noise is stretched horizontally.
                float n = kind == ShelfMaterial.Wood ? noise.GetNoise2D(x * 0.12f, y) : noise.GetNoise2D(x, y);
                float value = kind switch
                {
                    // Wood: long rings bent by the noise. Stone: soft speckles. Fabric: a fine weave.
                    ShelfMaterial.Wood => 0.86f + 0.14f * Mathf.Sin((y * 0.09f + n * 2.6f) * Mathf.Pi) - 0.05f * Math.Abs(n),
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

        private readonly SpotLight3D _window;
        private readonly WorldEnvironment _world;
        public Aabb Room { get; set; }

        /// <summary>From 0 at night to 1 at full day.</summary>
        public float Daylight { get; private set; }

        public ShelfLighting(Node3D scene)
        {
            // The orthographic camera stands 40 units from the shelf: two shadow splits up to 60 units cover the room with
            // half the shadow passes of the default four splits over 100 units (measured with 5000 games, F12-06).
            _lamp = new DirectionalLight3D { Name = "ShelfLamp", RotationDegrees = new Vector3(-34, -20, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 45 };
            _sun = new DirectionalLight3D { Name = "ShelfSun", RotationDegrees = new Vector3(-28, 52, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 45 };
            _ceiling = new OmniLight3D { Name = "ShelfCeilingLight", OmniRange = 60, OmniAttenuation = 0.6f };
            // R5: daylight comes through a window outside the view, as the pattern of its panes on the room.
            _window = new SpotLight3D { Name = "ShelfWindowLight", SpotAngle = 32, SpotRange = 70, ShadowEnabled = false, LightProjector = ShelfWindowLight() };
            scene.AddChild(_lamp);
            scene.AddChild(_sun);
            scene.AddChild(_ceiling);
            scene.AddChild(_window);
            // R5: filmic tone mapping keeps the warm light from clipping, and ambient occlusion (with the shadows) darkens
            // the inside of the shelves and the corners of the room. No glow or bloom.
            _environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("171512"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, TonemapMode = Godot.Environment.ToneMapper.Filmic,
                TonemapExposure = 1.05f, SsaoRadius = 1.2f, SsaoIntensity = 2.2f, SsaoPower = 1.6f
            };
            _world = new WorldEnvironment { Name = "ShelfEnvironment", Environment = _environment };
            scene.AddChild(_world);
        }

        public void Apply(ShelfPreferences preferences, bool contrast)
        {
            Color warm = Temperature(preferences.LightTemperature);
            // R5: no automatic cycle. Off is a warm afternoon; Day and Night are fixed moments.
            Daylight = preferences.DayCycle switch
            {
                ShelfDayCycle.Day => 1,
                ShelfDayCycle.Night => 0,
                _ => 0.6f
            };
            float day = Daylight;
            float intensity = preferences.LightIntensity;
            _lamp.LightColor = warm;
            _lamp.LightEnergy = intensity * (1.05f + 0.35f * day);
            WantShadow(_lamp, preferences.Shadows);
            _sun.Visible = day > 0.05f;
            _sun.LightColor = new Color("fff1dc").Lerp(new Color("ffd9a8"), 1 - day);
            _sun.LightEnergy = 0.8f * day;
            WantShadow(_sun, preferences.Shadows);
            // The window's light falls from the right onto the wall and the shelf, longer and warmer in the afternoon.
            _window.Visible = day > 0.05f && !contrast;
            _window.LightColor = _sun.LightColor;
            _window.LightEnergy = intensity * 9f * day;
            _window.Position = new Vector3(Room.End.X - 4f, Room.End.Y - 1.5f, Room.Position.Z + 14f);
            var spot = new Vector3(Room.End.X - 22f - 8f * (1 - day), 6f, Room.Position.Z);
            if (_window.Position.DistanceTo(spot) > 0.1f)
                _window.LookAtFromPosition(_window.Position, spot, Vector3.Up);
            // At night the ceiling lamp lights the room in the chosen colour.
            _ceiling.Visible = day < 0.95f;
            _ceiling.LightColor = warm;
            _ceiling.LightEnergy = intensity * 5f * (1 - day);
            _ceiling.Position = Room.GetCenter() with { Y = Room.End.Y - 0.5f, Z = Room.Position.Z + 6f };
            _environment.AmbientLightColor = warm.Lerp(new Color("dfe9ff"), 0.45f * day);
            _environment.AmbientLightEnergy = contrast ? 1 : intensity * (0.55f + 0.07f * day);
            WantOcclusion(_world, preferences.Shadows && !contrast);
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
