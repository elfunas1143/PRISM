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
    // 2026-12-17: wide enough that the plant in the corner never stands in front of the widest television.
    private const float ShelfTvZone = 17f;
    private const float ShelfMusicZone = 10f;
    private const int ShelfSpineCacheLimit = 256;
    private static readonly float[] ShelfZoomSizes = [5.5f, 9f, 15f];

    /// <summary>
    /// Edit is the edit mode entered by holding the universal button or its key (2026-12-17): a game is lifted and
    /// moved within its own shelf, and the decorations of the base are placed from it.
    /// </summary>
    private enum ShelfMode { Browse, Edit, MoveShelf, Decorate }

    /// <summary>Leaves a move or decoration mode of the Shelf; false when the Shelf is already browsing.</summary>
    private Func<bool>? _shelfCancelMode;

    /// <summary>Opens the Shelf on <paramref name="initialShelf"/> (a shelf key or name) and <paramref name="initialGame"/>.</summary>
    /// <paramref name="trailers"/> opens it facing the television with its list of trailers.
    private void ShowShelf(LauncherProfile active, string? initialShelf = null, long initialGame = 0, bool trailers = false)
    {
        active = FreshProfile(active);
        PrepareTutorial(active, LauncherInterface.Shelf);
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
        // In the edit mode, the place the lifted game came from (-1 when nothing is lifted); Back puts it back there.
        int liftedFrom = -1;
        // A decoration placed from the edit mode returns to it (at the base) when its placing ends.
        bool editReturn = false;
        // 2026-12-17: below the lowest shelf the selection goes down to the base, to see its decorations up close;
        // baseCursor is the decoration in view there (-1 when the base has none).
        bool atBase = false;
        int baseCursor = -1;
        // 2026-12-17: above the top shelf the selection goes up to the pieces standing on the bookcase (clocks, the last
        // games' stand, the time played counters); topCursor is the one in view, showcasePart the case of the stand.
        bool atTop = false;
        int topCursor = -1, showcasePart = 0;
        // The latest session as RefreshWidgets last saw it: when it changes, the widgets are built again at once.
        string sessionState = "";
        IReadOnlyList<ShelfDecoration> decorations = [];
        // 2026-12-17: while the decoration editor is open, what it is making shows on the base as it changes (a new one
        // has Id 0), and the camera leaves room for the editor at the left.
        (ShelfDecoration Item, GridWidgetMedia? Media)? draft = null;
        // The decoration just put down presses onto the base once.
        long pressed = 0;
        // Decoded once per image while the Shelf is open; moving a decoration rebuilds the base on every step.
        var decorationMedia = new Dictionary<string, GridWidgetMedia?>();
        // The parts of the wall each of the room's views shows (see WallViews); rebuilt with the room or a new window size.
        List<(Rect2 Visible, Rect2[] Blocked)>? wallViews = null;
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
        // 2026-12-17: the floor and the rug are edited from a lower camera that looks down at them.
        bool floorView = false;
        // The panel's category a mode started from returns to when the mode ends (2026-12-17).
        string? afterMode = null;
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
        // Only the records, the television and the statistics use it: a game is played from its box (2026-12-23).
        var playButton = new Button { Name = "ShelfPlay", Text = T("Jugar", "Play"), FocusMode = FocusModeEnum.None };
        var inspectButton = new Button { Name = "ShelfInspect", Text = T("Inspeccionar caja", "Inspect box"), FocusMode = FocusModeEnum.None };
        // User's instruction (2026-12-14): beside Inspect record, the record's colour.
        var colorButton = new Button { Name = "ShelfVinylColor", Text = T("Cambiar color de vinilo", "Change record colour"), FocusMode = FocusModeEnum.None, Visible = false };
        actions.AddChild(playButton);
        actions.AddChild(inspectButton);
        actions.AddChild(colorButton);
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
        // 2026-12-17: a session that starts or ends shows on the widgets within two seconds, not at the next half minute.
        var sessionWatch = new Godot.Timer { Name = "ShelfSessionWatch", WaitTime = 2, Autostart = !preview };
        stage.AddChild(sessionWatch);
        sessionWatch.Timeout += () =>
        {
            if (surface.IsVisibleInTree() && decorations.Any(item => ShelfStore.IsWidget(item.Kind)) && SessionState() != sessionState)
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
                else if (mode == ShelfMode.Edit)
                    EditAccept();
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
        // The views of the wall depend on the window's shape.
        surface.Resized += () => wallViews = null;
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
                SelectionRect = SelectionOnScreen,
                Videos = OpenVideos,
                InterfaceActions = ShelfActions,
                EditInterface = opener => EditInterface(opener),
                // Only over the bookcase as it is browsed: a decoration just added is placed first (its mode returns later).
                EditInterfaceAt = key =>
                {
                    if (mode == ShelfMode.Browse && !watching)
                        EditInterface(surface, Enum.Parse<ShelfEditCategory>(key));
                }
            };
            // 2026-12-12: on a record (a sleeve or the turntable) the options key opens the record's options, as it opens a
            // game's options on a box.
            context = context with
            {
                Options = opener =>
                {
                    var target = opener ?? surface;
                    if (mode == ShelfMode.Decorate)
                        OpenDecorationEditor(decoration >= 0 && decoration < decorations.Count ? decorations[decoration] : null, target);
                    else if (mode == ShelfMode.Edit)
                        EditMenu(target);
                    else if (inRecords && mode == ShelfMode.Browse && (records.Row == ShelfRecords.Turntable ? _music.Album : records.Selected) is { } album)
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
                        EditInterface(target, ShelfEditCategory.Television);
                    else if (context.SelectedGame() is { } game)
                        ShowGameOptions(context, game, target);
                    else
                        _interfaceOptions?.Invoke(target);
                }
            };
            RegisterInterface(context);
            // 2026-12-17: holding the universal button (or its key) enters the edit mode, as on the Grid.
            _gridHoldStart = () => StartEdit();
            _holdStartReady = () => IsInstanceValid(surface) && surface.HasFocus() && mode == ShelfMode.Browse && !watching && rows.Count > 0;
            _shelfEditState = () => IsInstanceValid(surface) && mode == ShelfMode.Edit ? (liftedFrom >= 0, atBase) : null;
            _shelfFitDecoration = item => IsInstanceValid(surface) && surface.IsInsideTree() ? Fit(item) : null;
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
            sessionState = preview ? "" : SessionState();
            // 2026-12-17: one that sticks out of the base or the top of the bookcase (placed before the limits, or a shelf
            // that became narrower) goes back inside. The wall's limits depend on the window and are kept when it moves.
            // One at a time, each against the others as they already stand (two on top of the bookcase never overlap).
            if (!preview)
                for (int index = 0; index < decorations.Count; index++)
                {
                    var item = decorations[index];
                    if (item.Place != ShelfDecorationPlace.Wall && !Fits(item) && Fit(item) is { } inside)
                    {
                        var placedInside = _database.Shelves.PlaceDecoration(profileId, inside);
                        decorations = decorations.Select(other => other.Id == placedInside.Id ? placedInside : other).ToArray();
                    }
                }
            if (atTop && (topCursor < 0 || topCursor >= decorations.Count || decorations[topCursor].Place != ShelfDecorationPlace.Top))
                atTop = false;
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

        ShelfSlot? Selected() => !atBase && !atTop && rows.Count > 0 && column >= 0 && column < layout.Lines[row].Slots.Count ? layout.Lines[row].Slots[column] : null;

        float Units(float millimetres) => millimetres * ShelfMm;
        float Pitch() => Units(layout.RowHeight) + ShelfBoard;
        float Rest(int line) => ShelfBaseHeight + (Math.Max(1, rows.Count) - 1 - line) * Pitch();
        float Top() => ShelfBaseHeight + Math.Max(1, rows.Count) * Pitch();
        float Width() => Units(layout.Width);
        float Depth() => Units(layout.Depth);
        float Ceiling() => Math.Max(Top() + 5f, 20f);
        // R5: room for a plant left of the television and a floor lamp right of the music cabinet.
        (float Left, float Right) Walls() => (-ShelfTvZone - 3f, Width() + ShelfMusicZone + 4f);

        void BuildRoom()
        {
            wallViews = null;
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
            television = new ShelfTelevision(room, videoLook, display.HighContrast, display.ReduceMotion,
                ShelfSurfaceMaterial(videoLook.Stand, display.HighContrast, "a4a4a4", 2.5f), back, preview ? null : LoadPackageModel("tv"));
            if (preview)
            {
                var cabinet = ShelfBox(room, "ShelfMusicCabinet", new Vector3(8f, 9f, 4f), new Vector3(width + 5f, 4.5f, back + 2.2f), furniture);
                using var turntable = new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.5f, Height = 0.12f };
                cabinet.AddChild(new MeshInstance3D { Name = "ShelfTurntable", Mesh = turntable, MaterialOverride = dark, Position = new Vector3(0, 4.56f, 0) });
            }
            else
                records.Build(room, new Vector3(width + 5f, 4.5f, back + 2.2f),
                    ShelfSurfaceMaterial(_database.Music.GetPreferences(profileId).Cabinet, display.HighContrast, "a4a4a4", 2.5f),
                    _database.Music.GetPreferences(profileId).Turntable);
            BuildShelfProps(room, frame, look, display.HighContrast);
            // A brass plaque with the shelf's name and logo is screwed to each board's front edge, repeated along long
            // shelves so one is always in view. They are built once with the room; the renderer culls those out of view.
            var plaques = new Node3D { Name = "ShelfPlaques" };
            room.AddChild(plaques);
            for (int line = 0; line < rows.Count; line++)
            {
                // A collection's plaque shows only its name (2026-12-17).
                string plaqueText = rows[line].Name;
                var plaqueLogo = ShelfLogo(rows[line]);
                for (int repeat = 0; repeat == 0 || repeat * ShelfPlaqueRepeat + 0.5f <= width - 4f; repeat++)
                    ShelfPlaque(plaques, repeat == 0 ? $"ShelfName{line}" : $"ShelfName{line}-{repeat}", plaqueText, plaqueLogo,
                        new Vector3(repeat * ShelfPlaqueRepeat + 0.5f, Rest(line) - ShelfBoard / 2, depth / 2 + 0.013f), display.HighContrast);
            }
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
            float z = Depth() / 2 + 0.06f, wallZ = WallZ();
            var shown = decorations.ToList();
            int drafted = -1;
            if (draft is { } editing)
            {
                drafted = shown.FindIndex(item => item.Id == editing.Item.Id);
                if (drafted >= 0)
                    shown[drafted] = editing.Item;
                else
                {
                    shown.Add(editing.Item);
                    drafted = shown.Count - 1;
                }
            }
            bool reduceMotion = profile?.Settings.Display.ReduceMotion ?? true;
            var frameColour = ShelfFrameColour();
            for (int index = 0; index < shown.Count; index++)
            {
                var item = shown[index];
                bool poster = item.Place == ShelfDecorationPlace.Wall;
                // A desk clock stands on the bookcase's cornice, near its front, turned towards the room by its rotation.
                bool standing = item.Place == ShelfDecorationPlace.Top;
                bool selected = draft is not null ? index == drafted : mode == ShelfMode.Decorate ? index == decoration
                    : (atBase && index == baseCursor || atTop && index == topCursor) && !inRecords;
                // The decoration being placed stands a little off the base, as a lifted game; putting it down presses it on.
                bool lifted = draft is null && mode == ShelfMode.Decorate && index == decoration;
                var holder = new Node3D
                {
                    Name = $"ShelfDecoration{item.Id}",
                    Position = poster
                        ? new Vector3(WallCentre(item).X, WallCentre(item).Y, wallZ + index * 0.002f + (lifted ? 0.12f : 0))
                        : standing
                        ? new Vector3(Math.Clamp(Units(item.X), 0, Width()), StandHeight() + (lifted ? 0.35f : 0),
                            Depth() / 2 + 0.15f - ShelfObjectSize(item.Kind, item.Clock, item.Look).Z * item.Scale / 2)
                        : new Vector3(Math.Min(Units(item.X), Width()), 0.3f + item.Y * (ShelfBaseHeight - 0.6f), z + index * 0.002f + (lifted ? 0.12f : 0)),
                    RotationDegrees = standing ? new Vector3(0, item.Rotation, 0) : new Vector3(0, 0, -item.Rotation),
                    Scale = Vector3.One * item.Scale * (poster ? 2f : 1f)
                };
                decor.AddChild(holder);
                var media = index == drafted && draft?.Media is { } fresh ? fresh : DecorationMedia(item.Media, reduceMotion);
                if (item.Kind == GridWidgetKind.Image && media is not null)
                {
                    var extent = AddShelfDecorationPicture(holder, media, item.Finish, display.HighContrast, frameColour, () => InView(holder));
                    if (selected)
                        ShelfPlate(holder, "ShelfDecorationFocus", extent + Vector2.One * 0.25f, -0.001f, display.HighContrast ? Colors.Yellow : new Color("f3ae65"));
                }
                else if (item.Kind == GridWidgetKind.Clock && item.Clock is { } clock)
                {
                    AddShelfClock(holder, clock, item.Scale * (poster ? 2f : 1f), reduceMotion, display.HighContrast, frameColour, () => InView(holder));
                    if (selected)
                        AddShelfClockFocus(holder, clock.Model, display.HighContrast ? Colors.Yellow : new Color("f3ae65"));
                }
                else if (item.Kind != GridWidgetKind.Image)
                {
                    // 2026-12-17: the last game and the time played are pieces of the room (ProfilesScreen.ShelfWidgets.cs).
                    var look = item.Look ?? new ShelfWidgetLook();
                    var focusColour = display.HighContrast ? Colors.Yellow : new Color("f3ae65");
                    var size = ShelfObjectSize(item.Kind, item.Clock, look);
                    if (item.Kind == GridWidgetKind.LastGame && look.LastGame == ShelfLastGameModel.Stand)
                        AddShelfShowcase(holder, profile!, Showcase(look.Count), look.Count,
                            selected && draft is null && mode == ShelfMode.Browse ? Math.Clamp(showcasePart, 0, look.Count - 1) : -1, focusColour, display.HighContrast);
                    else if (item.Kind == GridWidgetKind.PlayTime && look.PlayTime != ShelfPlayTimeModel.Plaque)
                        AddShelfPlayTime(holder, profile!, look, item.Scale * (poster ? 2f : 1f), reduceMotion, display.HighContrast, frameColour, () => InView(holder));
                    else
                        AddShelfPlaque(holder, WidgetName(item.Kind, shelf: true), PlaqueText(item), display.HighContrast);
                    if (selected && !(item.Kind == GridWidgetKind.LastGame && look.LastGame == ShelfLastGameModel.Stand && draft is null && mode == ShelfMode.Browse))
                    {
                        if (standing || poster)
                            AddShelfObjectFocus(holder, size, standing, focusColour);
                        else
                            ShelfPlate(holder, "ShelfDecorationFocus", new Vector2(size.X, size.Y) + Vector2.One * 0.3f, -0.001f, focusColour);
                    }
                }
                if (item.Id == pressed && !reduceMotion)
                    PressShelfDecoration(holder);
            }
            pressed = 0;
        }

        GridWidgetMedia? DecorationMedia(string? name, bool reduceMotion)
        {
            if (name is null)
                return null;
            if (!decorationMedia.TryGetValue(name, out var media))
                decorationMedia[name] = media = LoadManagedMedia(name, reduceMotion, widgetQuality: true, ShelfDecorationPixels);
            return media;
        }

        // A frame's moulding in the colour of the bookcase, a little deeper, so it belongs to the furniture.
        Color ShelfFrameColour()
        {
            var furniture = preferences.Furniture;
            var colour = Color.FromString("#" + furniture.Color, new Color("5b3a22"));
            return furniture.Material == ShelfMaterial.Metal ? colour : colour.Darkened(0.28f);
        }

        // Whether a decoration is on screen: its corners in the camera's view, and the Shelf shown at all.
        bool InView(Node3D holder)
        {
            if (!IsInstanceValid(holder) || !holder.IsInsideTree() || !surface.IsVisibleInTree() || !camera.IsInsideTree())
                return false;
            foreach (var corner in new[] { Vector3.Zero, new(-1.2f, -1.2f, 0), new(1.2f, -1.2f, 0), new(-1.2f, 1.2f, 0), new(1.2f, 1.2f, 0) })
                if (camera.IsPositionInFrustum(holder.ToGlobal(corner)))
                    return true;
            return false;
        }

        // The text of a plaque: the last game's title, or the time played as the decoration's options count it.
        string PlaqueText(ShelfDecoration item)
        {
            if (item.Kind == GridWidgetKind.PlayTime && item.Look is { } look)
            {
                var options = look.Counter;
                string time = FormatPlayTime(_database.Sessions.ObservedPlayTime(profileId, options, DateTimeOffset.Now, TimeZoneInfo.Local));
                return options.Period == PlayTimePeriod.Total ? time : $"{time}\n{PlayTimePeriodName(options.Period)}";
            }
            // The heading already says what it is: the plaque engraves the title alone.
            return item.Kind == GridWidgetKind.LastGame
                ? Showcase(1) is [var last, ..] ? last.Game.Title : T("Todavía no hay partidas", "No sessions yet")
                : WidgetText(profile!, new GridWidget(item.Id, item.Kind, null));
        }

        // The last games for the stand, with when they were played and for how long.
        IReadOnlyList<ShelfShowcaseGame> Showcase(int count)
        {
            var games = _database.Library.ListAll(profileId).ToDictionary(game => game.Id);
            var recent = _database.Sessions.History(profileId, limit: 40, libraryOnly: true)
                .Select(session => session.GameId).Distinct().Where(games.ContainsKey).Take(count).Select(id => games[id]).ToArray();
            var assigned = _database.PhysicalFormats.AssignMany(recent);
            return recent.Select(game =>
            {
                var stats = _database.Sessions.Get(profileId, game.Id);
                return new ShelfShowcaseGame(game, assigned[game.Id], stats.LastLaunched is { } last ? TimeAgo(last) : "",
                    stats.Observed > TimeSpan.Zero ? T($"{FormatPlayTime(stats.Observed)} en total", $"{FormatPlayTime(stats.Observed)} in total") : "");
            }).ToArray();
        }

        // The games of the stand in view: the one the selection is on, from the most recent.
        GameEntry? ShowcaseGame(ShelfDecoration item) =>
            item.Kind == GridWidgetKind.LastGame && item.Look is { LastGame: ShelfLastGameModel.Stand } look
            && Showcase(look.Count) is { Count: > 0 } games ? games[Math.Clamp(showcasePart, 0, games.Count - 1)].Game : null;

        // 2026-12-17: the widgets change as soon as a session ends; the 30-second timer still keeps "hace X" and the
        // plaques' time current.
        void RefreshWidgets()
        {
            string state = SessionState();
            if (state != sessionState)
            {
                sessionState = state;
                if (decorations.Any(item => ShelfStore.IsWidget(item.Kind)))
                {
                    BuildDecorations();
                    if (atBase || atTop)
                        Render();
                }
                return;
            }
            foreach (var item in decorations.Where(item => ShelfStore.IsWidget(item.Kind)))
            {
                if (decor.GetNodeOrNull<Label3D>($"ShelfDecoration{item.Id}/ShelfDecorationText") is { } text)
                    text.Text = PlaqueText(item);
            }
        }

        // The latest session and whether it is still open: when it changes, a game started or ended.
        string SessionState() => _database.Sessions.History(profileId, limit: 1) is [var last, ..]
            ? $"{last.GameId}:{last.LaunchedAt.ToUnixTimeSeconds()}:{last.Duration?.TotalSeconds}:{_gameRunning}" : $"none:{_gameRunning}";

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
            // An empty bookcase takes the same zooms as a full one (2026-12-24): it used to stay far away, and going to the
            // television or the records and back changed the framing and the light.
            Vector2 focus = Focus();
            // The decoration editor stands at the left: what it edits shows in the right part of the view.
            if (draft is not null)
                focus.X -= size / 2 * aspect * 0.38f;
            var view = Frame(focus, size, aspect, (watching || atTelevision) && television is not null ? 0 : inRecords ? 2 : 1,
                inRecords && records.Row == ShelfRecords.Turntable, floorView && !inRecords && !atTelevision && !watching);
            var (goal, x, y) = (view.Goal, view.X, view.Y);
            lighting.Reach(view.Distance);
            float distance = view.Distance, halfHeight = size / 2, halfWidth = halfHeight * aspect;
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
                    bool selected = line == row && index == column && mode != ShelfMode.MoveShelf && !inRecords && !atBase;
                    float boxDepth = Units(slot.Depth);
                    // R5: the selected box comes fully out of the shelf; once its case floats in front, the spine hides.
                    float z = Depth() / 2 - 0.05f - boxDepth / 2 + (selected ? boxDepth + 0.15f : 0);
                    bool hidden = selected && floatingShown && floatingGame == slot.Game.Id;
                    bool dim = AvailabilityOf(slot.Game) is GameAvailability.NotInstalled or GameAvailability.MissingFile;
                    var shellSize = new Vector3(Units(slot.Thickness), Units(slot.Height), boxDepth);
                    // A game lifted in the edit mode rises above its neighbours, so it is clear which one moves.
                    bool lifted = selected && mode == ShelfMode.Edit && liftedFrom >= 0;
                    var shellPosition = new Vector3(Units(slot.Center), rest + Units(slot.Height) / 2 + (lifted ? Math.Min(Units(slot.Height) * 0.25f, Units(layout.RowHeight) - Units(slot.Height) + 0.4f) : 0), z);
                    var shellMaterial = lifted ? accent : BoxMaterial(slot.Assignment, slot.Game, display.HighContrast);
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
                        using var quad = new QuadMesh { Size = new Vector2(Units(slot.Thickness), Units(slot.Height)) };
                        box.AddChild(new MeshInstance3D
                        {
                            Name = slot.FaceOut ? "ShelfCover" : "ShelfSpine", Mesh = quad, Position = new Vector3(0, 0, boxDepth / 2 + 0.002f),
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

        // The user's logo for the shelf (chosen in the XMB) or, for a platform, the original logo included with the
        // program (2026-12-17); collections have none.
        Texture2D? ShelfLogo(ShelfRow shelf)
        {
            if (!logos.TryGetValue(shelf.Key, out var media))
                return shelf.Collection is null && !preview ? PlatformLogoAssets.For(shelf.Name) : null;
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

        // The selected game as it shows on screen: the box floating in front of its shelf, or its spine until it comes out.
        (Rect2, float)? SelectionOnScreen()
        {
            if (inRecords || atTelevision || atTop || atBase || Selected() is not { } slot || !camera.IsInsideTree())
                return null;
            bool box = floatingShown && IsInstanceValid(floating);
            var half = box ? floatingSize / 2 : new Vector3(Units(slot.Thickness), Units(slot.Height), Units(slot.Depth)) / 2;
            var turn = new Transform3D(box ? floating.Basis.Orthonormalized() : Basis.Identity, box ? FloatPosition(slot, row) : SpinePosition(slot, row));
            var rect = new Rect2(Project(turn * half), Vector2.Zero);
            for (int corner = 0; corner < 8; corner++)
                rect = rect.Expand(Project(turn * new Vector3((corner & 1) == 0 ? half.X : -half.X, (corner & 2) == 0 ? half.Y : -half.Y,
                    (corner & 4) == 0 ? half.Z : -half.Z)));
            var window = surface.GetGlobalTransformWithCanvas();
            return (new Rect2(window * rect.Position, rect.Size * window.Scale).Grow(6), 8);
        }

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
            long id = FloatingSlot()?.Game.Id ?? 0;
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
            if (draft is { } editing && decor.GetNodeOrNull<Node3D>($"ShelfDecoration{editing.Item.Id}") is { } previewed)
                return new Vector2(previewed.Position.X, previewed.Position.Y);
            if (mode == ShelfMode.Decorate)
            {
                if (decoration >= 0 && decoration < decorations.Count && decor.GetNodeOrNull<Node3D>($"ShelfDecoration{decorations[decoration].Id}") is { } shown)
                    return new Vector2(shown.Position.X, shown.Position.Y);
                return new Vector2(Width() / 2, ShelfBaseHeight / 2 + 0.6f);
            }
            if (rows.Count == 0)
                return new Vector2(Width() / 2, Top() / 2);
            if (atTop)
            {
                // The top of the bookcase, with the piece in view in the middle and the top shelf below it.
                if (topCursor >= 0 && topCursor < decorations.Count && decor.GetNodeOrNull<Node3D>($"ShelfDecoration{decorations[topCursor].Id}") is { } piece)
                    return new Vector2(piece.Position.X, StandHeight() + Standing(decorations[topCursor]).Y / 2);
                return new Vector2(Width() / 2, StandHeight());
            }
            if (atBase)
            {
                // The base fills the lower part of the view, with its decoration in the middle.
                float baseX = baseCursor >= 0 && baseCursor < decorations.Count ? BaseX(decorations[baseCursor])
                    : column >= 0 && column < layout.Lines[row].Slots.Count ? Units(layout.Lines[row].Slots[column].Center) : Width() / 2;
                return new Vector2(baseX, ShelfBaseHeight / 2 + 0.6f);
            }
            float rowMiddle = Rest(row) + Units(layout.RowHeight) / 2;
            return Selected() is { } slot ? new Vector2(Units(slot.Center), rowMiddle) : new Vector2(Units(ShelfLayout.Margin) + 2f, rowMiddle);
        }

        // ---- The wall's limits (instrucción del usuario, 2026-12-17) ----
        // A poster hangs only where the room shows it whole: in one of the views of the television, the bookcase (along
        // its shelves and its base), the record cabinet or the turntable, each at the farthest zoom, and not behind the
        // furniture or the room's own prints in that view.
        float WallZ() => -Depth() / 2 - 0.3f + 0.03f;

        // The wall above the wainscot's rail and below the cornice; a poster's Y (0 to 1) places its centre on it.
        (float Bottom, float Top) WallSpan() => (ShelfWainscot + 0.3f, Ceiling() - 0.8f);

        Vector2 WallCentre(ShelfDecoration item)
        {
            var (bottom, top) = WallSpan();
            return new Vector2(Math.Min(Units(item.X), Walls().Right - 1f), bottom + item.Y * Math.Max(0, top - bottom));
        }

        // The rectangle a poster covers on the wall, its rotation included.
        Rect2 WallRect(ShelfDecoration item, GridWidgetMedia? media)
        {
            var turned = Turned(item, media) * 2f;
            return new Rect2(WallCentre(item) - turned / 2, turned);
        }

        // The size a decoration covers on the base or the wall (before the wall's doubling), its rotation included.
        Vector2 Turned(ShelfDecoration item, GridWidgetMedia? media)
        {
            var extent = ShelfDecorationExtent(item.Kind, media ?? DecorationMedia(item.Media, profile?.Settings.Display.ReduceMotion ?? true), item.Finish,
                item.Clock, item.Look) * item.Scale;
            float angle = Mathf.DegToRad(item.Rotation);
            float cos = Math.Abs(MathF.Cos(angle)), sin = Math.Abs(MathF.Sin(angle));
            return new Vector2(extent.X * cos + extent.Y * sin, extent.X * sin + extent.Y * cos);
        }

        // ---- 2026-12-17: every decoration stays inside the surface it is on (instrucción del usuario) ----
        // On the base, within the front of the cupboard; on top of the bookcase, within its cornice and under the ceiling;
        // on the wall, where the room's views show it whole (WallFits).
        // The front of the base stops under the board of the lowest shelf.
        Rect2 BaseBounds() => new(0.1f, 0.06f, Math.Max(0.2f, Width() - 0.2f), ShelfBaseHeight - ShelfBoard - 0.12f);

        Vector2 BaseCentre(ShelfDecoration item) => new(Units(item.X), 0.3f + item.Y * (ShelfBaseHeight - 0.6f));

        float StandHeight() => Top() + 0.4f;

        // How wide a standing clock is seen from the room, turned towards it, and how tall.
        Vector2 Standing(ShelfDecoration item)
        {
            var size = ShelfObjectSize(item.Kind, item.Clock, item.Look) * item.Scale;
            float angle = Mathf.DegToRad(item.Rotation);
            return new Vector2(size.X * Math.Abs(MathF.Cos(angle)) + size.Z * Math.Abs(MathF.Sin(angle)), size.Y);
        }

        float StandRoom() => Ceiling() - StandHeight() - 0.6f;

        // The other pieces on top of the bookcase: two never stand one inside the other.
        IEnumerable<(float X, float Width)> StandingBeside(ShelfDecoration item) => decorations
            .Where(other => other.Id != item.Id && other.Place == ShelfDecorationPlace.Top)
            .Select(other => (Units(other.X), Standing(other).X));

        bool Fits(ShelfDecoration item, GridWidgetMedia? media = null)
        {
            switch (item.Place)
            {
                case ShelfDecorationPlace.Wall:
                    return WallFits(item, media);
                case ShelfDecorationPlace.Top:
                    var standing = Standing(item);
                    float x = Units(item.X);
                    return x - standing.X / 2 >= 0.05f && x + standing.X / 2 <= Width() - 0.05f && standing.Y <= StandRoom()
                        && !StandingBeside(item).Any(other => Math.Abs(other.X - x) < (other.Width + standing.X) / 2 + 0.05f);
                default:
                    var turned = Turned(item, media);
                    return BaseBounds().Encloses(new Rect2(BaseCentre(item) - turned / 2, turned));
            }
        }

        // The decoration moved, and made smaller if it must, to the nearest place inside its surface; null when it cannot fit.
        ShelfDecoration? Fit(ShelfDecoration item, GridWidgetMedia? media = null)
        {
            if (Fits(item, media))
                return item;
            if (item.Place == ShelfDecorationPlace.Wall)
                return FitOnWall(item, media);
            if (item.Place == ShelfDecorationPlace.Top)
            {
                var standing = Standing(item);
                float room = Width() - 0.1f;
                float shrink = Math.Min(room / standing.X, StandRoom() / standing.Y);
                // Only one too big for the surface is made smaller, a hair under the limit so it fits.
                shrink = shrink < 1 ? shrink * 0.999f : 1;
                if (item.Scale * shrink < 0.25f || room <= 0)
                    return null;
                standing *= shrink;
                var resized = item with { Scale = item.Scale * shrink };
                // The nearest free place along the top: where it is, or just beside one of the other clocks.
                float wanted = Units(item.X);
                var spots = StandingBeside(item).SelectMany(other => new[]
                    { other.X - (other.Width + standing.X) / 2 - 0.06f, other.X + (other.Width + standing.X) / 2 + 0.06f }).Append(wanted)
                    .Select(spot => Math.Clamp(spot, 0.05f + standing.X / 2, Width() - 0.05f - standing.X / 2))
                    .OrderBy(spot => Math.Abs(spot - wanted));
                foreach (float spot in spots)
                    if (Fits(resized with { X = spot / ShelfMm }))
                        return resized with { X = spot / ShelfMm };
                // No gap is wide enough: smaller, in the nearest gap between the others (or the ends) it fits in.
                var edges = StandingBeside(item).Select(other => (Left: other.X - other.Width / 2, Right: other.X + other.Width / 2))
                    .Append((Left: Width() - 0.05f, Right: Width() - 0.05f)).OrderBy(edge => edge.Left).ToList();
                float from = 0.05f;
                var gaps = new List<(float Centre, float Room)>();
                foreach (var edge in edges)
                {
                    if (edge.Left - from > 0.2f)
                        gaps.Add(((from + edge.Left) / 2, edge.Left - from - 0.14f));
                    from = Math.Max(from, edge.Right);
                }
                foreach (var gap in gaps.OrderBy(gap => Math.Abs(gap.Centre - wanted)))
                {
                    float smaller = resized.Scale * gap.Room / standing.X;
                    var squeezed = resized with { Scale = Math.Min(resized.Scale, smaller), X = gap.Centre / ShelfMm };
                    if (squeezed.Scale >= 0.25f && Fits(squeezed))
                        return squeezed;
                }
                return null;
            }
            var bounds = BaseBounds();
            var turned = Turned(item, media);
            float fit = Math.Min(bounds.Size.X / turned.X, bounds.Size.Y / turned.Y);
            fit = fit < 1 ? fit * 0.999f : 1;
            if (item.Scale * fit < 0.25f)
                return null;
            turned *= fit;
            var centre = BaseCentre(item);
            float cx = Math.Clamp(centre.X, bounds.Position.X + turned.X / 2, bounds.End.X - turned.X / 2);
            float cy = Math.Clamp(centre.Y, Math.Max(0.3f, bounds.Position.Y + turned.Y / 2), Math.Min(ShelfBaseHeight - 0.3f, bounds.End.Y - turned.Y / 2));
            return item with { Scale = item.Scale * fit, X = cx / ShelfMm, Y = Math.Clamp((cy - 0.3f) / (ShelfBaseHeight - 0.6f), 0, 1) };
        }

        bool WallFits(ShelfDecoration item, GridWidgetMedia? media = null)
        {
            var rect = WallRect(item, media);
            return WallViews().Any(view => view.Visible.Encloses(rect) && !view.Blocked.Any(blocked => blocked.Intersects(rect)));
        }

        // The nearest place to where the poster is now that the room shows whole; null when the wall has no room for it.
        ShelfDecoration? FitOnWall(ShelfDecoration item, GridWidgetMedia? media = null)
        {
            if (WallFits(item, media))
                return item;
            var (bottom, top) = WallSpan();
            var near = WallCentre(item);
            var candidates = new HashSet<Vector2I>();
            foreach (var (visible, _) in WallViews())
                for (int gx = Mathf.CeilToInt(visible.Position.X * 4); gx <= Mathf.FloorToInt(visible.End.X * 4); gx++)
                    for (int gy = Mathf.CeilToInt(visible.Position.Y * 4); gy <= Mathf.FloorToInt(visible.End.Y * 4); gy++)
                        candidates.Add(new Vector2I(gx, gy));
            foreach (var point in candidates.Select(cell => new Vector2(cell.X / 4f, cell.Y / 4f)).OrderBy(point => point.DistanceSquaredTo(near)))
            {
                var moved = item with { X = point.X / ShelfMm, Y = Math.Clamp((point.Y - bottom) / Math.Max(0.01f, top - bottom), 0, 1) };
                if (WallFits(moved, media))
                    return moved;
            }
            return null;
        }

        // What each view the room can show sees of the wall, and what its furniture hides there.
        List<(Rect2 Visible, Rect2[] Blocked)> WallViews()
        {
            if (wallViews is not null)
                return wallViews;
            float aspect = Math.Clamp(surface.Size.X / Math.Max(1f, surface.Size.Y), 0.5f, 4f);
            float far = ShelfZoomSizes[(int)ShelfZoom.Far], wall = WallZ();
            var (left, right) = Walls();
            var (bottom, top) = WallSpan();
            var span = new Rect2(left, bottom, right - left, top - bottom);
            // Everything that stands in front of the wall: the bookcase, the television, the cabinet, the plant, the lamp
            // and the room's prints. The walls, the floor, the ceiling, the rug and the mouldings along them do not count.
            string[] shell = ["ShelfBackWall", "ShelfFloor", "ShelfCeiling", "ShelfLeftWall", "ShelfRightWall", "ShelfWainscot", "ShelfChairRail", "ShelfRug"];
            var boxes = FindChildrenIn<MeshInstance3D>(room)
                .Where(mesh => mesh.Mesh is not null && mesh.IsVisibleInTree() && !shell.Contains(mesh.Name.ToString())
                    && !mesh.Name.ToString().EndsWith("Skirting", StringComparison.Ordinal) && !mesh.Name.ToString().EndsWith("Cornice", StringComparison.Ordinal))
                .Select(mesh => mesh.GlobalTransform * mesh.GetAabb())
                .Where(box => box.End.Z > wall + 0.005f).ToArray();
            var views = new List<(Vector2 Focus, float Size, int Zone, bool Turntable)>();
            if (television is not null)
                views.Add((new Vector2(television.Center.X + television.Body.X * 0.35f, television.Center.Y),
                    Math.Max(television.Body.Y * 1.45f, television.Body.X * 1.8f / aspect), 0, false));
            // Along every shelf and the base: each step moves the view by half its width, so a poster that fits one view whole is found.
            var heights = Enumerable.Range(0, rows.Count).Select(line => Rest(line) + Units(layout.RowHeight) / 2).Append(ShelfBaseHeight / 2 + 0.6f);
            float step = Math.Max(1f, far / 2 * aspect / 2);
            foreach (float y in heights)
                for (float x = 0; ; x += step)
                {
                    views.Add((new Vector2(Math.Min(x, Width()), y), far, 1, false));
                    if (x >= Width())
                        break;
                }
            if (!preview)
                foreach (var (focus, turntable) in records.Views())
                    views.Add((focus, far, 2, turntable));
            var found = new List<(Rect2 Visible, Rect2[] Blocked)>();
            var seen = new HashSet<Vector3I>();
            foreach (var (focus, size, zone, turntable) in views)
            {
                var goal = Frame(focus, size, aspect, zone, turntable, floor: false).Goal;
                var origin = goal.Origin;
                if (!seen.Add(new Vector3I(Mathf.RoundToInt(origin.X * 10), Mathf.RoundToInt(origin.Y * 10), Mathf.RoundToInt(origin.Z * 10) + zone * 100000)))
                    continue;
                // The view's corners on the wall; a view from above is a trapezoid there, and the rectangle inside it counts.
                Vector2? Hit(float across, float up)
                {
                    var direction = -goal.Basis.Z + goal.Basis.X * across * ShelfTan * aspect + goal.Basis.Y * up * ShelfTan;
                    if (direction.Z > -0.0001f)
                        return null;
                    float t = (wall - origin.Z) / direction.Z;
                    var point = origin + direction * t;
                    return new Vector2(point.X, point.Y);
                }
                if (Hit(-1, 1) is not { } topLeft || Hit(1, 1) is not { } topRight || Hit(-1, -1) is not { } bottomLeft || Hit(1, -1) is not { } bottomRight)
                    continue;
                var inside = new Rect2(Math.Max(topLeft.X, bottomLeft.X), Math.Max(bottomLeft.Y, bottomRight.Y), 0, 0);
                inside.End = new Vector2(Math.Min(topRight.X, bottomRight.X), Math.Min(topLeft.Y, topRight.Y));
                var visible = inside.Intersection(span);
                if (visible.Size.X <= 0.5f || visible.Size.Y <= 0.5f)
                    continue;
                // Each piece of furniture hides the wall behind it as seen from this view.
                var blocked = new List<Rect2>();
                foreach (var box in boxes)
                {
                    float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var point = box.GetEndpoint(corner);
                        float t = (wall - origin.Z) / (point.Z - origin.Z);
                        var hit = origin + (point - origin) * Math.Max(t, 0);
                        minX = Math.Min(minX, hit.X);
                        maxX = Math.Max(maxX, hit.X);
                        minY = Math.Min(minY, hit.Y);
                        maxY = Math.Max(maxY, hit.Y);
                    }
                    var shadow = new Rect2(minX, minY, maxX - minX, maxY - minY);
                    if (shadow.Intersects(visible))
                        blocked.Add(shadow);
                }
                found.Add((visible, [.. blocked]));
            }
            return wallViews = found;
        }

        // Where the camera stands for a focus and a framed height, in a zone (0 television, 1 bookcase, 2 cabinet). Render
        // places the camera with it, and the wall's limits for decorations use it for the views the room can show.
        (Transform3D Goal, float X, float Y, float Distance) Frame(Vector2 focus, float size, float aspect, int zone, bool turntable, bool floor)
        {
            // R5: the camera stands squarely in front of the shelf at the distance where "size" is the framed height of
            // its front. The room is closed on every side, so a perspective view never shows past a wall.
            float distance = size / (2 * ShelfTan), front = Depth() / 2;
            float halfHeight = size / 2, halfWidth = halfHeight * aspect;
            var (left, right) = Walls();
            float x = Clamp(focus.X, left + halfWidth, right - halfWidth);
            float y = Clamp(focus.Y, Math.Min(halfHeight, 4f), Ceiling() - Math.Min(halfHeight, 4f));
            // While a video plays the camera faces the television squarely, even when a wide window shows past the wall.
            if (zone == 0)
                (x, y) = (focus.X, focus.Y);
            if (zone == 2 && turntable)
            {
                // The turntable is seen from above, so the record on the platter shows. The camera keeps that angle but
                // comes closer when the zoom would lift it through the room's ceiling, which then hid the whole view.
                float lift = Math.Min(distance, Math.Max(1f, (Ceiling() - 0.6f - y) / 0.8f));
                // Centred on the turntable at every zoom (2026-12-12): seen from above, a far zoom shows the room's side
                // wall rather than sliding the view sideways, which left the turntable off centre.
                x = focus.X;
                float deckZ = records.Deck.Z;
                return (new Transform3D(Basis.Identity, new Vector3(x, y + lift * 0.8f, deckZ + lift * 0.75f))
                    .LookingAt(new Vector3(x, y, deckZ), Vector3.Up), x, y, distance);
            }
            if (floor && zone == 1)
            {
                // 2026-12-17: lower, looking down at the floor and the rug in front of the bookcase.
                float rugZ = front + 1.2f + ShelfRugDepth / 2;
                x = Clamp(Width() / 2, left + halfWidth, right - halfWidth);
                y = Math.Min(y, 6f);
                return (new Transform3D(Basis.Identity, new Vector3(x, 6.5f, front + distance * 0.85f))
                    .LookingAt(new Vector3(x, 0, rugZ), Vector3.Up), x, y, distance);
            }
            float planeZ = zone == 0 && television is not null ? television.Center.Z + television.Body.Z / 2 : zone == 2 ? records.Front : front;
            return (new Transform3D(Basis.Identity, new Vector3(x, y, planeZ + distance)), x, y, distance);
        }

        void RenderPanel()
        {
            hint.Text = mode switch
            {
                ShelfMode.Edit when liftedFrom >= 0 => T("Izquierda y derecha mueven el juego por su estante. Confirmar lo suelta; Atrás lo devuelve a su sitio.",
                    "Left and right move the game along its shelf. Confirm drops it; Back returns it to its place."),
                ShelfMode.Edit => T($"Modo edición: Confirmar levanta el juego o coloca la decoración de la base. {OptionsShortcut()} añade y edita decoraciones; Atrás termina.",
                    $"Edit mode: Confirm lifts the game or places the base's decoration. {OptionsShortcut()} adds and edits decorations; Back finishes."),
                ShelfMode.MoveShelf => T("Mover estante: arriba y abajo lo desplazan. Confirmar o Atrás terminan.", "Move shelf: up and down shift it. Confirm or Back finish."),
                ShelfMode.Decorate => decorations.Count == 0
                    ? T("La base no tiene decoraciones. Añade una desde Opciones. Atrás termina.", "The base has no decorations. Add one from Options. Back finishes.")
                    : T($"Decorar: mueve con la cruceta, gira con los hombros, escala con los gatillos o + y -, {OptionsShortcut()} la edita, {InspectShortcut()} o Supr la quita, Confirmar elige la siguiente y Atrás termina. Nunca sale de su sitio.",
                        $"Decorate: move with the D-pad, rotate with the shoulders, scale with the triggers or + and -, {OptionsShortcut()} edits it, {InspectShortcut()} or Delete removes it, Confirm picks the next one and Back finishes. It never leaves its place."),
                // While browsing, the control hints of the shell already say it (R1).
                _ => ""
            };
            hint.Visible = hint.Text.Length > 0;
            var slot = Selected();
            inspectButton.Visible = true;
            playButton.Visible = false;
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
            inspectButton.Text = T("Inspeccionar caja", "Inspect box");
            if (atTop && rows.Count > 0 && topCursor >= 0 && topCursor < decorations.Count)
            {
                RenderPiecePanel(decorations[topCursor], TopOrder());
                return;
            }
            if (atBase && rows.Count > 0 && baseCursor >= 0 && baseCursor < decorations.Count && ShelfStore.IsWidget(decorations[baseCursor].Kind) && mode == ShelfMode.Browse)
            {
                RenderPiecePanel(decorations[baseCursor], BaseOrder());
                return;
            }
            if (atBase && rows.Count > 0)
            {
                // The base: its decoration in view, without the game's actions.
                var order = BaseOrder();
                title.Text = T("Base del librero", "Bookcase base");
                platformLabel.Text = baseCursor >= 0 && baseCursor < decorations.Count
                    ? $"{WidgetName(decorations[baseCursor].Kind, shelf: true)} · {order.IndexOf(baseCursor) + 1}/{order.Count}"
                    : T("Sin decoraciones", "No decorations");
                facts.Text = mode == ShelfMode.Edit ? ""
                    : T("Las decoraciones se añaden y se colocan desde el modo edición.", "Decorations are added and placed from edit mode.");
                actions.Visible = false;
                panel.ResetSize();
                panel.Position = new Vector2(Math.Max(8, stage.Size.X - panel.Size.X - 24), 24);
                panel.Visible = !watching;
                return;
            }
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
            inspectButton.Disabled = slot is null || samples;
            // R16: the empty room shows only its message, without actions that do nothing. In the edit mode the game
            // is only moved: its name and its place on the shelf.
            actions.Visible = rows.Count > 0 && mode != ShelfMode.Edit;
            if (mode == ShelfMode.Edit && slot is not null)
            {
                platformLabel.Text = $"{rows[row].Name} · {column + 1}/{layout.Lines[row].Slots.Count}";
                facts.Text = "";
            }
            panel.ResetSize();
            // Beside the floating case (or the spine until it floats), on its right, centred on it.
            float halfCase = floatingShown ? Math.Max(floatingSize.X, floatingSize.Z) / 2 + 0.15f : Units(slot?.Thickness ?? 0) / 2;
            Vector2 anchor = slot is null
                ? new Vector2(stage.Size.X - panel.Size.X - 12, 12)
                : Project((floatingShown ? FloatPosition(slot, row) : SpinePosition(slot, row)) + new Vector3(halfCase, 0, 0)) + new Vector2(24, -panel.Size.Y / 2);
            panel.Position = new Vector2(Clamp(anchor.X, 8, Math.Max(8, stage.Size.X - panel.Size.X - 8)),
                Clamp(anchor.Y, 8, Math.Max(8, stage.Size.Y - panel.Size.Y - 8)));
            panel.Visible = mode != ShelfMode.Decorate && !watching;
        }

        void OpenVideos(Control opener)
        {
            if (preview || samples || inRecords || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            ShowVideoPicker(profile!, slot.Game, opener, WatchVideo, ReturnToSelection());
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
            playButton.Visible = true;
            inspectButton.Visible = false;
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
                trailerList.SetItemTooltip(index, $"{game.Title} · {video.Title} · {VideoKindName(video.Kind)} · {VideoWhere(video)}");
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
            floorView = false;
            aimZoom = back.Zoom;
            atTelevision = back.Zone == 0 && television is not null;
            inRecords = back.Zone == 2 && !preview;
            records.Row = back.RecordRow;
            Render();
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
            // The television, the bookcase and the records are reached only with the shoulders or Q and E (2026-12-24).
            if (atTelevision)
                return;
            if (inRecords)
            {
                // On the turntable Right goes from the songs to the controls, and Left from the first control back.
                if (DeckShown())
                {
                    deckCursor = deckCursor < 0 ? (step > 0 ? 0 : -1) : deckCursor + step < 0 ? -1 : Math.Min(deckCursor + step, deckControls.Count - 1);
                    Render();
                    return;
                }
                records.Horizontal(step);
                Render();
                return;
            }
            if (atTop)
            {
                // Along the top of the bookcase; on the stand, from one case to the next first.
                if (mode == ShelfMode.Browse && topCursor >= 0 && topCursor < decorations.Count
                    && decorations[topCursor].Look is { LastGame: ShelfLastGameModel.Stand } look && decorations[topCursor].Kind == GridWidgetKind.LastGame
                    && showcasePart + step >= 0 && showcasePart + step < Math.Min(look.Count, Showcase(look.Count).Count))
                {
                    showcasePart += step;
                    BuildDecorations();
                    Render();
                    return;
                }
                var tops = TopOrder();
                int next = tops.IndexOf(topCursor) + step;
                if (next >= 0 && next < tops.Count)
                {
                    topCursor = tops[next];
                    showcasePart = step < 0 && decorations[topCursor].Look is { } entered ? Math.Max(0, entered.Count - 1) : 0;
                    BuildDecorations();
                    Render();
                }
                return;
            }
            if (atBase)
            {
                // Along the base, from one decoration to the next by their place.
                var order = BaseOrder();
                int at = order.IndexOf(baseCursor);
                int next = at + step;
                if (order.Count > 0 && next >= 0 && next < order.Count)
                {
                    baseCursor = order[next];
                    BuildDecorations();
                    Render();
                }
                return;
            }
            if (rows.Count == 0 || layout.Lines[row].Slots.Count == 0)
                return;
            if (mode == ShelfMode.MoveShelf)
                return;
            int count = layout.Lines[row].Slots.Count;
            int target = Math.Clamp(column + step, 0, count - 1);
            if (target == column)
                return;
            if (mode == ShelfMode.Edit && liftedFrom >= 0)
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
            // A lifted game stays within its own shelf.
            if (mode == ShelfMode.Edit && liftedFrom >= 0)
                return;
            if (atBase)
            {
                if (step < 0)
                {
                    atBase = false;
                    BuildDecorations();
                    Render();
                }
                return;
            }
            if (atTop)
            {
                if (step > 0)
                {
                    atTop = false;
                    BuildDecorations();
                    Render();
                }
                return;
            }
            // Up from the top shelf: the pieces standing on the bookcase, when there are any.
            if (step < 0 && row == 0 && mode is ShelfMode.Browse or ShelfMode.Edit && TopOrder() is { Count: > 0 } standing)
            {
                float from = Selected()?.Center is float centre ? Units(centre) : Width() / 2;
                topCursor = standing.MinBy(index => Math.Abs(Units(decorations[index].X) - from));
                showcasePart = 0;
                atTop = true;
                BuildDecorations();
                Render();
                return;
            }
            // Down from the lowest shelf: the base and its decorations (not while a shelf is moved).
            if (step > 0 && row == rows.Count - 1 && mode is ShelfMode.Browse or ShelfMode.Edit)
            {
                float from = Selected()?.Center is float centre ? Units(centre) : Width() / 2;
                var order = BaseOrder();
                baseCursor = order.Count == 0 ? -1 : order.MinBy(index => Math.Abs(BaseX(decorations[index]) - from));
                atBase = true;
                BuildDecorations();
                Render();
                return;
            }
            int target = Math.Clamp(row + step, 0, rows.Count - 1);
            if (target == row)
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
                    if (index < 0 || point.Y > rest + Units(layout.Lines[line].Slots[index].Height))
                        continue;
                    if (line == row && index == column && !atBase && !atTop)
                        Play();
                    else
                    {
                        if (atBase || atTop)
                        {
                            atBase = atTop = false;
                            BuildDecorations();
                        }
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
            if ((atTop || atBase) && UsePiece())
                return;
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
                    ShowVinylInspection(profile!, album, surface, records.Row == ShelfRecords.Turntable ? null : records.Compartment(records.Row), turntable: true);
                return;
            }
            if (atTop && !preview && !samples && mode == ShelfMode.Browse && topCursor >= 0 && topCursor < decorations.Count
                && ShowcaseGame(decorations[topCursor]) is { } shown)
            {
                ShowInspection(profile!, shown, surface, closed: () =>
                {
                    if (IsInstanceValid(surface) && surface.IsInsideTree())
                        surface.GrabFocus();
                });
                return;
            }
            if (preview || samples || mode != ShelfMode.Browse || Selected() is not { } slot)
                return;
            string key = rows[row].Key;
            ShowInspection(profile!, slot.Game, surface, closed: () =>
            {
                if (IsInstanceValid(surface) && surface.IsInsideTree())
                    Reload(key, slot.Game.Id);
            }, siblings: [.. layout.Lines[row].Slots.Select(item => item.Game)]);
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
            baseCursor = Math.Clamp(baseCursor, -1, decorations.Count - 1);
            if (baseCursor >= 0 && decorations[baseCursor].Place != ShelfDecorationPlace.Base)
                baseCursor = -1;
            if (baseCursor < 0 && BaseOrder() is [var firstOnBase, ..])
                baseCursor = firstOnBase;
            BuildDecorations();
            Render();
        }

        void EndMode()
        {
            if (mode == ShelfMode.Edit && liftedFrom >= 0)
            {
                // Back with a game lifted: it returns to where it was, and the edit mode goes on.
                int from = liftedFrom;
                liftedFrom = -1;
                if (from != column && Selected() is { } held)
                {
                    _database.Shelves.MoveGame(profileId, rows, rows[row].Key, column, from);
                    preferences = _database.Shelves.GetPreferences(profileId);
                    Reload(rows[row].Key, held.Game.Id);
                }
                else
                    Render();
                RefreshInputHints();
                return;
            }
            if (mode == ShelfMode.Decorate && decoration >= 0 && decoration < decorations.Count)
                pressed = decorations[decoration].Id;
            if (mode == ShelfMode.Decorate && editReturn)
            {
                // Back to the edit mode, where the decoration just placed is: on top of the bookcase or at the base.
                editReturn = false;
                mode = ShelfMode.Edit;
                bool onTop = decoration >= 0 && decoration < decorations.Count && decorations[decoration].Place == ShelfDecorationPlace.Top;
                atTop = onTop;
                atBase = !onTop;
                topCursor = onTop ? decoration : -1;
                baseCursor = decoration >= 0 && decoration < decorations.Count && decorations[decoration].Place == ShelfDecorationPlace.Base ? decoration
                    : BaseOrder() is [var firstOnBase, ..] ? firstOnBase : -1;
                decoration = -1;
                BuildDecorations();
                Render();
                RefreshInputHints();
                return;
            }
            editReturn = false;
            liftedFrom = -1;
            mode = ShelfMode.Browse;
            decoration = -1;
            BuildDecorations();
            Render();
            RefreshInputHints();
            if (afterMode is { } category)
            {
                afterMode = null;
                ReturnToEdit(category);
            }
        }

        void StartMode(ShelfMode next)
        {
            mode = next;
            inRecords = false;
            atTelevision = false;
            // Moving a shelf happens among the shelves, not at the base.
            if (next == ShelfMode.MoveShelf)
                atBase = atTop = false;
            if (next == ShelfMode.Decorate)
                decoration = decorations.Count == 0 ? -1 : 0;
            BuildDecorations();
            Render();
            surface.GrabFocus();
        }

        // ---- The edit mode (2026-12-17) ----
        // Entered by holding the universal button or its key, as on the Grid. lift starts with the selected game lifted.
        void StartEdit(bool lift = false)
        {
            if (preview || samples || rows.Count == 0 || watching || mode != ShelfMode.Browse)
                return;
            trailersOpen = false;
            StartMode(ShelfMode.Edit);
            liftedFrom = lift && Selected() is not null ? column : -1;
            Render();
            RefreshInputHints();
        }

        // Confirm in the edit mode: lifts or drops the game; at the base, places the decoration in view.
        void EditAccept()
        {
            if (liftedFrom >= 0)
                liftedFrom = -1;
            else if (atBase || atTop)
            {
                int spot = atTop ? topCursor : baseCursor;
                if (spot < 0 || spot >= decorations.Count)
                    return;
                editReturn = true;
                mode = ShelfMode.Decorate;
                decoration = spot;
                atBase = atTop = false;
                BuildDecorations();
            }
            else if (Selected() is not null)
                liftedFrom = column;
            Render();
            RefreshInputHints();
        }

        // The menu of the edit mode (Options): the decorations of the base are edited and added from it.
        void EditMenu(Control opener)
        {
            var entries = new List<(string Text, Action Run)>();
            if (decorations.Count > 0)
                entries.Add((T("Editar decoraciones", "Edit decorations"), () =>
                {
                    editReturn = true;
                    liftedFrom = -1;
                    int first = atBase && baseCursor >= 0 ? baseCursor : atTop && topCursor >= 0 ? topCursor : BaseOrder() is [var onBase, ..] ? onBase : 0;
                    StartMode(ShelfMode.Decorate);
                    atBase = atTop = false;
                    decoration = first;
                    BuildDecorations();
                    Render();
                }));
            if ((atBase ? baseCursor : atTop ? topCursor : -1) is int spot && spot >= 0 && spot < decorations.Count)
            {
                var chosen = decorations[spot];
                entries.Add((T("Cambiar imagen, acabado y tamaño", "Change image, finish and size"), () =>
                {
                    liftedFrom = -1;
                    OpenDecorationEditor(chosen, surface);
                }));
            }
            entries.Add((T("Añadir decoración", "Add decoration"), () =>
            {
                editReturn = true;
                liftedFrom = -1;
                ShowAddDecoration(surface);
            }));
            entries.Add((T("Terminar edición", "Finish editing"), () => EndEdit()));
            ShowShelfActionList(opener, entries, "ShelfEditModeMenu", T("Modo edición", "Edit mode"));
        }

        // Leaves the edit mode where it is; a lifted game stays where it was dropped.
        void EndEdit()
        {
            if (mode != ShelfMode.Edit)
                return;
            liftedFrom = -1;
            EndMode();
            RefreshInputHints();
            surface.GrabFocus();
        }

        // The decorations of the base by their place, left to right.
        // Posters on the wall are not on the base: the base goes only through its own decorations.
        List<int> TopOrder() => Enumerable.Range(0, decorations.Count).Where(index => decorations[index].Place == ShelfDecorationPlace.Top)
            .OrderBy(index => decorations[index].X).ThenBy(index => index).ToList();

        // The panel of a piece the selection is on: what it shows, and what Confirm and Inspect do with it.
        void RenderPiecePanel(ShelfDecoration item, List<int> order)
        {
            int at = Math.Max(0, order.IndexOf(decorations.ToList().FindIndex(other => other.Id == item.Id)));
            title.Text = WidgetName(item.Kind, shelf: true);
            platformLabel.Text = $"{(item.Place == ShelfDecorationPlace.Top ? T("Encima del librero", "On top of the bookcase") : T("Base del librero", "Bookcase base"))} · {at + 1}/{order.Count}";
            facts.Text = "";
            playButton.Visible = inspectButton.Visible = false;
            var look = item.Look ?? new ShelfWidgetLook();
            if (item.Kind == GridWidgetKind.LastGame)
            {
                var games = Showcase(look.LastGame == ShelfLastGameModel.Stand ? look.Count : 1);
                if (games.Count > 0)
                {
                    var shown = games[look.LastGame == ShelfLastGameModel.Stand ? Math.Clamp(showcasePart, 0, games.Count - 1) : 0];
                    title.Text = shown.Game.Title;
                    platformLabel.Text = $"{WidgetName(item.Kind, shelf: true)} · {shown.Game.Platform}";
                    facts.Text = string.Join("\n", new[] { shown.Ago, shown.Played }.Where(text => text.Length > 0));
                    inspectButton.Text = T("Inspeccionar caja", "Inspect box");
                    inspectButton.Visible = true;
                    inspectButton.Disabled = false;
                }
                else
                    facts.Text = T("Todavía no hay partidas.", "No sessions yet.");
            }
            else if (item.Kind == GridWidgetKind.PlayTime)
            {
                facts.Text = PlaqueText(item);
                playButton.Text = T("Ver estadísticas", "View statistics");
                playButton.Visible = true;
                playButton.Disabled = false;
            }
            else
                facts.Text = mode == ShelfMode.Edit ? "" : T("Las decoraciones se colocan desde el modo edición.", "Decorations are placed from edit mode.");
            actions.Visible = mode == ShelfMode.Browse && (playButton.Visible || inspectButton.Visible);
            panel.ResetSize();
            panel.Position = new Vector2(Math.Max(8, stage.Size.X - panel.Size.X - 24), 24);
            panel.Visible = !watching;
        }

        // Confirm on a piece: the last game plays, the time played opens the statistics. False when it does nothing.
        bool UsePiece()
        {
            int index = atTop ? topCursor : atBase ? baseCursor : -1;
            if (preview || samples || mode != ShelfMode.Browse || index < 0 || index >= decorations.Count || launchStatus is null)
                return false;
            var item = decorations[index];
            if (item.Kind == GridWidgetKind.PlayTime)
            {
                ShowStatistics(profile!);
                return true;
            }
            if (item.Kind != GridWidgetKind.LastGame)
                return false;
            var look = item.Look ?? new ShelfWidgetLook();
            var games = Showcase(look.LastGame == ShelfLastGameModel.Stand ? look.Count : 1);
            if (games.Count == 0)
                return true;
            PlayGame(profile!, games[look.LastGame == ShelfLastGameModel.Stand ? Math.Clamp(showcasePart, 0, games.Count - 1) : 0].Game, surface, launchStatus, Render);
            return true;
        }

        List<int> BaseOrder() => Enumerable.Range(0, decorations.Count).Where(index => decorations[index].Place == ShelfDecorationPlace.Base)
            .OrderBy(index => decorations[index].X).ThenBy(index => index).ToList();

        float BaseX(ShelfDecoration item) => Math.Min(Units(item.X), Width());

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
                if (decoration >= 0 && decoration < decorations.Count)
                    pressed = decorations[decoration].Id;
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
            // A clock keeps its face upright; one on top of the bookcase turns towards the room instead, up to 45° each way,
            // and has no height to change.
            bool onTop = item.Place == ShelfDecorationPlace.Top, clockItem = item.Kind == GridWidgetKind.Clock || onTop;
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
            if (clockItem && changed.Rotation != item.Rotation)
                changed = onTop ? changed with { Rotation = Math.Clamp(changed.Rotation, -45, 45) } : item;
            if (onTop && changed.Y != item.Y)
                changed = item;
            changed = changed with { X = Math.Min(changed.X, changed.Place == ShelfDecorationPlace.Wall ? (Walls().Right - 2f) / ShelfMm : layout.Width) };
            // 2026-12-17: a decoration stays inside its surface (and a poster where the room's views show it whole); a step
            // that would take it out is not taken. One already out (a smaller window, say) goes back to the nearest place.
            if (!Fits(changed))
            {
                if (Fits(item))
                    return true;
                changed = Fit(changed) ?? item;
            }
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

        // The organisation of the selected game (its options, Y). The Shelf's own options are in «Editar interfaz».
        InterfaceActionSet ShelfActions(Control opener)
        {
            var organize = new List<(string Text, Action Run)>();
            var slot = Selected();
            var current = rows.Count > 0 ? rows[row] : null;
            if (slot is not null)
                organize.Add((T("Mover juego", "Move game"), () => StartEdit(lift: true)));
            var manual = _database.UserCollections.List(profileId).Where(item => item.Id != current?.Collection?.Id).ToArray();
            if (slot is not null && manual.Length > 0)
                organize.Add((T("Añadir a una colección…", "Add to a collection…"), () => ShowAddToCollection(profileId, opener, slot.Game, manual, () => Reload(rows[row].Key, slot.Game.Id))));
            if (slot is not null && current?.Collection is { } from && _database.UserCollections.AddedGames(from.Id).Contains(slot.Game.Id))
                organize.Add((T("Quitar de esta colección", "Remove from this collection"), () =>
                {
                    _database.UserCollections.Remove(from.Id, slot.Game.Id);
                    Reload(current.Key, 0);
                }));
            return new InterfaceActionSet([], organize);
        }

        // «Editar interfaz» (2026-12-16): the Shelf's panel by categories, at the left of the room.
        void EditInterface(Control? opener, ShelfEditCategory start = ShelfEditCategory.Shelves)
        {
            EndEdit();
            var current = rows.Count > 0 ? rows[row] : null;
            afterMode = null;
            ShelfEditView? aimed = null;
            ShowShelfEditPanel(profile!, opener ?? surface, new ShelfEditHooks(
                Apply: changed =>
                {
                    preferences = changed;
                    _database.Shelves.SavePreferences(profileId, preferences);
                    // The panel puts things back even after the Shelf has gone (the screen changed): only the saved values then.
                    if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                        return;
                    lighting.Apply(preferences, display.HighContrast);
                    Reload(rows.Count > 0 ? rows[row].Key : null, Selected()?.Game.Id ?? 0);
                },
                Refresh: () =>
                {
                    if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                        return;
                    BuildRoom();
                    Render();
                },
                // The camera goes to what is being edited: the category's part, and within it the floor and rug or the turntable.
                Aim: (view, again) =>
                {
                    if (view == aimed && !again)
                        return;
                    aimed = view;
                    floorView = view == ShelfEditView.Floor;
                    switch (view)
                    {
                        case ShelfEditView.Room or ShelfEditView.Floor:
                            AimAt(1, ShelfZoom.Far);
                            break;
                        case ShelfEditView.Records when !preview:
                            AimAt(2, recordRow: ShelfRecords.Albums);
                            break;
                        case ShelfEditView.Turntable when !preview:
                            AimAt(2, recordRow: ShelfRecords.Turntable);
                            break;
                        case ShelfEditView.Television when television is not null:
                            AimAt(0);
                            break;
                        default:
                            AimAt(1, preferences.Zoom);
                            break;
                    }
                },
                EndAim: () =>
                {
                    aimed = null;
                    EndAim();
                },
                // A mode started from the panel returns to it when it ends; a window, when it closes (EditPanel.Away).
                MoveShelf: rows.Count > 1 ? () =>
                {
                    afterMode = nameof(ShelfEditCategory.Shelves);
                    StartMode(ShelfMode.MoveShelf);
                } : null,
                Decorate: () =>
                {
                    afterMode = nameof(ShelfEditCategory.Decoration);
                    StartMode(ShelfMode.Decorate);
                },
                AddDecoration: () =>
                {
                    // Placing the new decoration is a mode; the panel returns after it.
                    afterMode = nameof(ShelfEditCategory.Decoration);
                    ShowAddDecoration(surface);
                },
                RemoveDecoration: decorations.Count > 0 ? () => ShowGameActionList("ShelfRemoveDecoration", T("Quitar decoración", "Remove decoration"),
                    [.. decorations.Select((item, index) => ($"{WidgetName(item.Kind, shelf: true)} {index + 1} · {(item.Place == ShelfDecorationPlace.Wall ? T("pared", "wall") : T("base", "base"))}",
                        (Action)(() => RemoveDecoration(index))))], surface) : null,
                NewCollection: () => ShowCollectionEditor(profileId, surface, null, id => Reload(ShelfStore.CollectionKey(id), 0)),
                EditCollection: current?.Collection is { } shown ? () => ShowCollectionEditor(profileId, surface, shown, id => Reload(ShelfStore.CollectionKey(id), 0)) : null,
                DeleteCollection: current?.Collection is { } doomed ? () => ConfirmDeleteCollection(profileId, surface, doomed, () => Reload(null, 0)) : null,
                ShelfName: current?.Name), start);
        }

        void ShowAddDecoration(Control opener) => OpenDecorationEditor(null, opener);

        // 2026-12-17: the decoration editor, with what it makes shown on the base as it changes.
        void OpenDecorationEditor(ShelfDecoration? existing, Control opener)
        {
            atTelevision = false;
            inRecords = false;
            // A new decoration goes on the base below the selected game, or below the view.
            float x = existing?.X ?? (Selected() is { } slot ? slot.Center
                : Math.Clamp(camera.GetMeta("goal", camera.Position).AsVector3().X / ShelfMm, 0, layout.Width));
            x = Math.Clamp(x, 0, layout.Width);
            ShowShelfDecorationEditor(profile!, existing, opener, new ShelfDecorationHooks(x, Selected()?.Game.Id,
                Preview: shown =>
                {
                    if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                        return;
                    draft = shown;
                    BuildDecorations();
                    Render();
                },
                Fit: (item, media) => Fit(item, media),
                Placed: id =>
                {
                    // Placing the new decoration is the decoration mode; it presses onto the base when that ends.
                    decorations = _database.Shelves.Decorations(profileId);
                    mode = ShelfMode.Decorate;
                    decoration = decorations.ToList().FindIndex(item => item.Id == id);
                },
                Saved: saved => decorations = decorations.Select(item => item.Id == saved.Id ? saved : item).ToArray(),
                Closed: () =>
                {
                    if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                        return;
                    draft = null;
                    BuildDecorations();
                    Render();
                    RefreshInputHints();
                    surface.GrabFocus();
                }));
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

    /// <summary>
    /// The collections of the profile, ticked where the game is (look «Portada» of the canvas): several at once, and a
    /// new one from here. A collection that takes the game by its filter shows it and cannot be unticked.
    /// </summary>
    private void ShowAddToCollection(long profileId, Control opener, GameEntry game, UserCollection[] offered, Action added)
    {
        var (window, ui, column) = CreatePrismBox("ShelfAddToCollection", T("Añadir a una colección", "Add to a collection"), opener, 760, 620, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Añadir a una colección", "Add to a collection"), window.Dialog);
        var all = _library.ListAll(profileId);
        // The ones the screen offers go first: it leaves out the one on show.
        var collections = _database.UserCollections.List(profileId).OrderBy(item => offered.Length > 0 && offered.All(other => other.Id != item.Id)).ToArray();
        var before = new HashSet<long>();
        var chosen = new HashSet<long>();
        var rows = new List<PrismLine>();
        if (collections.Length == 0)
            column.AddChild(ui.Label(T("Todavía no tienes colecciones.", "You have no collections yet."), 20, 400, ui.Soft, 30, wrap: true));
        else
        {
            var scroll = ui.Scroll("ShelfCollectionScroll");
            column.AddChild(ScrollRoom(ui, scroll));
            var list = ui.Column(10, "ShelfCollectionChoice");
            var inset = ui.Inset(list, 6, 6, 14, 6);
            SetWide(inset);
            scroll.AddChild(inset);
            foreach (var collection in collections)
            {
                var games = _database.UserCollections.Games(profileId, collection, all);
                bool byHand = _database.UserCollections.AddedGames(collection.Id).Contains(game.Id);
                bool byFilter = !byHand && games.Any(item => item.Id == game.Id);
                if (byHand)
                {
                    before.Add(collection.Id);
                    chosen.Add(collection.Id);
                }
                string count = games.Count == 1 ? T("1 juego", "1 game") : T($"{games.Count} juegos", $"{games.Count} games");
                var row = new PrismLine(ui, "ShelfCollection" + collection.Id, null, collection.Name, byFilter ? count + T(" · Ya entra por su filtro", " · Already in by its filter") : count, 78);
                var tick = new PrismTick(ui, byHand || byFilter);
                row.Line.AddChild(tick);
                row.Line.MoveChild(tick, 0);
                row.Mark(byHand);
                row.Pressed += () =>
                {
                    if (byFilter)
                        return;
                    if (!chosen.Remove(collection.Id))
                        chosen.Add(collection.Id);
                    tick.On = chosen.Contains(collection.Id);
                    row.Mark(tick.On);
                };
                list.AddChild(row);
                rows.Add(row);
            }
        }
        if (rows.Count == 0)
            column.AddChild(PrismUi.Spring(vertical: true));
        var foot = ui.Row(14);
        column.AddChild(foot);
        var create = ui.Button("ShelfCollectionNew", T("Colección nueva", "New collection"), "plus");
        create.Pressed += () => ShowCollectionEditor(profileId, create, null, id =>
        {
            _database.UserCollections.Add(profileId, id, game.Id);
            window.Dialog.Hide();
            added();
        });
        foot.AddChild(create);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main);
        save.Visible = rows.Count > 0;
        foot.AddChild(save);
        save.Pressed += () =>
        {
            foreach (long id in chosen.Except(before))
                _database.UserCollections.Add(profileId, id, game.Id);
            foreach (long id in before.Except(chosen))
                _database.UserCollections.Remove(id, game.Id);
            bool changed = !chosen.SetEquals(before);
            window.Dialog.Hide();
            if (changed)
                added();
        };
        SetFocusRows(null, [[close], .. rows.Select(row => new Control?[] { row }), [create, save]]);
        AddFinish(window, ui, () => (save, T("Guardar", "Save")));
        OpenFullScreenWindow(window.Dialog, rows.Count > 0 ? rows[0] : create);
    }

    private void ShowCollectionEditor(long profileId, Control opener, UserCollection? existing, Action<long> saved)
    {
        // Over the Grid (2026-12-20): its light window, the kind as two cards and how many games match.
        bool grid = (FrontInterface()?.Type is LauncherInterface.Grid or LauncherInterface.Wii or LauncherInterface.Spiral || FrontInterface()?.Type.IsConsole() == true) && !_display.HighContrast;
        string title = existing is null ? T("Nueva colección", "New collection") : T("Editar colección", "Edit collection");
        var (dialog, body, apply, cancel) = grid
            ? CreateGridWindow("ShelfCollectionEditor", title, opener) is var gridWindow ? (gridWindow.Dialog, gridWindow.Body, gridWindow.Apply, gridWindow.Cancel) : default
            : SkinOver(FrontInterface()?.Type) is { } own and not EditSkin.Grid && CreateEditWindow(own, "ShelfCollectionEditor", title, opener) is var ownWindow
                ? (ownWindow.Dialog, ownWindow.Body, ownWindow.Apply, ownWindow.Cancel)
            : CreateGameDialog("ShelfCollectionEditor", title, opener);
        apply.Text = T("Guardar", "Save");
        if (grid)
            body.AddThemeConstantOverride("separation", 10);
        body.AddChild(new Label { Text = T("Nombre", "Name") });
        var name = new LineEdit { Name = "ShelfCollectionName", Text = existing?.Name ?? "", MaxLength = UserCollections.NameLimit,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var nameRow = new HBoxContainer();
        nameRow.AddChild(name);
        body.AddChild(nameRow);
        var kind = new OptionButton { Name = "ShelfCollectionKind", AccessibilityName = T("Tipo", "Type") };
        kind.AddItem(T("Solo los juegos que añadas", "Only the games you add"));
        kind.AddItem(T("Un filtro y los juegos que añadas", "A filter and the games you add"));
        kind.Select(existing?.Automatic == true ? 1 : 0);
        body.AddChild(kind);
        var filterBox = new VBoxContainer { Name = "ShelfCollectionFilter" };
        body.AddChild(filterBox);
        var editor = AddFilterEditor(filterBox, existing?.Filter ?? GameFilter.All, "ShelfCollection");
        var status = new Label { Name = "ShelfCollectionStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        var count = new Label { Name = "ShelfCollectionCount", ThemeTypeVariation = "UniversalCaption", Visible = grid };
        if (grid)
        {
            // The two kinds as cards; the option button stays as the source of truth for the rest of the code.
            body.MoveChild(count, kind.GetIndex() + 1);
            kind.Visible = false;
            var cards = new HBoxContainer { Name = "ShelfCollectionKinds" };
            cards.AddThemeConstantOverride("separation", 8);
            body.AddChild(cards);
            body.MoveChild(cards, kind.GetIndex());
            (string Title, string Detail, string Icon)[] options =
            [
                (T("Elegida a mano", "Hand-picked"), T("Solo los juegos que añadas", "Only the games you add"), "star"),
                (T("Con un filtro", "With a filter"), T("Un filtro y los juegos que añadas", "A filter and the games you add"), "sets")
            ];
            for (int index = 0; index < options.Length; index++)
            {
                int choice = index;
                var card = new Button { Name = $"ShelfCollectionKind{index}", AccessibilityName = options[index].Detail, ToggleMode = true,
                    ButtonPressed = kind.Selected == index, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 92) };
                PaintGridCard(card, 18);
                card.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, 18, 2, GridKit.Glow, 8, 2));
                card.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Pressed, 18, 2, GridKit.Glow, 8, 2));
                var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
                column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                column.AddThemeConstantOverride("separation", 4);
                var glyph = GridGlyph(options[index].Icon, GridKit.IconTint(options[index].Icon), 34);
                glyph.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
                column.AddChild(glyph);
                column.AddChild(GridCardText(options[index].Title, 14, 800, GridKit.Ink, center: true));
                column.AddChild(GridCardText(options[index].Detail, 12, 600, GridKit.InkSoft, center: true));
                card.AddChild(column);
                card.Pressed += () =>
                {
                    kind.Select(choice);
                    foreach (var other in cards.GetChildren().OfType<Button>())
                        other.ButtonPressed = other == card;
                    Refresh();
                };
                cards.AddChild(card);
            }
        }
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
        // The count follows the filter as it changes.
        foreach (var field in editor.Fields)
            field.Pressed += () => Callable.From(Count).CallDeferred();

        void Count()
        {
            if (!grid || !IsInstanceValid(count))
                return;
            int games = kind.Selected == 1 ? _database.Collections.List(profileId, editor.Read()).Count : 0;
            count.Text = kind.Selected == 1
                ? T($"{games} juegos coinciden con el filtro, más los que añadas.", $"{games} games match the filter, plus the ones you add.")
                : T("Empieza vacía: añade juegos desde sus opciones.", "It starts empty: add games from their options.");
        }

        void Refresh()
        {
            filterBox.Visible = kind.Selected == 1;
            Count();
            Control kindControl = grid ? body.FindChild("ShelfCollectionKind0", true, false) as Control ?? kind : kind;
            if (grid)
            {
                var second = (Control)body.FindChild("ShelfCollectionKind1", true, false)!;
                var route = new List<IEnumerable<Control?>> { new Control?[] { name }, new Control?[] { kindControl, second } };
                if (filterBox.Visible)
                    route.AddRange(editor.Fields.Select(field => (IEnumerable<Control?>)new Control?[] { field }));
                route.Add(new Control?[] { cancel, apply });
                SetFocusRows(apply, [.. route]);
                return;
            }
            Control[] fields = filterBox.Visible ? [name, kind, .. editor.Fields] : [name, kind];
            SetPreferencesFocus(apply, cancel, fields);
            name.FocusNeighborBottom = name.FocusNext = name.GetPathTo(kind);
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
        else if (pattern == ShelfPattern.Planks)
        {
            // The included textures are larger tiles laid over a larger area (2026-12-17), so they repeat less.
            material.AlbedoTexture = ShelfPlanks();
            material.Uv1Scale = Vector3.One / (tile * ShelfPlankSpan);
        }
        else if (pattern != ShelfPattern.Grain)
            material.AlbedoTexture = ShelfPatternTexture(pattern);
        else if (surface.Material is ShelfMaterial.Wood or ShelfMaterial.Stone or ShelfMaterial.Fabric)
        {
            material.AlbedoTexture = ShelfGrain(surface.Material);
            material.Uv1Scale = Vector3.One / (tile * ShelfGrainSpan);
        }
        return material;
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

        private const float ShadowReach = 45;

        /// <summary>The shadows reach past what the camera sees at any distance; without them the room looks brighter.</summary>
        public void Reach(float distance) =>
            _lamp.DirectionalShadowMaxDistance = _sun.DirectionalShadowMaxDistance = Math.Max(ShadowReach, distance + 20);

        public ShelfLighting(Node3D scene)
        {
            // The orthographic camera stands 40 units from the shelf: two shadow splits up to 60 units cover the room with
            // half the shadow passes of the default four splits over 100 units (measured with 5000 games, F12-06).
            _lamp = new DirectionalLight3D { Name = "ShelfLamp", RotationDegrees = new Vector3(-34, -20, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = ShadowReach };
            _sun = new DirectionalLight3D { Name = "ShelfSun", RotationDegrees = new Vector3(-28, 52, 0),
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = ShadowReach };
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
