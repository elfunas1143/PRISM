using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Shared 3D inspection: one viewer for the details screen and the three interfaces. The model is built
/// procedurally from the physical format contract (docs/ARCHITECTURE.md): one unit is 100 mm, the origin is the centre
/// of the closed model, the front faces +Z and the spine is on -X.
/// </summary>
public partial class ProfilesScreen
{
    private const float Millimetre = 0.01f;
    private Control? _inspection;
    private Action? _inspect;

    private enum InspectionView { Front, Back, Spine, Inside }

    private void CloseInspection()
    {
        if (_inspection is null)
            return;
        var overlay = _inspection;
        _inspection = null;
        _inspectionHints = null;
        RemoveChild(overlay);
        overlay.QueueFree();
    }

    /// <summary>The render layer of the floor under an inspected object: the only one that takes the floor reflection.</summary>
    private const uint StandLayer = 2;

    /// <summary>Whether the information panel of the inspection is shown; remembered for the session (R4).</summary>
    private static bool _inspectionInfoShown;

    /// <summary>The control hints of the open inspection, which replace the generic ones while it is in front.</summary>
    private Func<List<ControlHint>>? _inspectionHints;
    private PrismUi? _inspectionPrism;
    /// <summary>How far over the middle of the window the object stands, over half its height, and the angle that keeps its size.</summary>
    private const float InspectionRise = 150 / 1050f, InspectionFov = 34.7f;

    /// <summary>
    /// What the shared inspection shows: a game's case or an album's record (instrucción del usuario, 2026-12-18: the
    /// record is inspected exactly as a game is). <paramref name="Build"/> makes the model under the turntable; the
    /// texts fill the title and the information panel; <paramref name="Extra"/> is the subject's own action
    /// (the physical format of a game, the colour of a record), which may rebuild the model.
    /// </summary>
    /// <param name="Open">Whether the media come out without opening anything first (a record slides out of its sleeve).</param>
    /// <param name="PlayNeedsMedium">Whether Play waits until the medium is out of the case.</param>
    /// <param name="Play">Plays the subject from the surface, with the launch status and a refresh of the texts; true closes the inspection.</param>
    /// <param name="InsideTakesOut">The fourth view is the medium itself (the record), taken out to look at it.</param>
    /// <param name="Neighbour">The previous (−1) or next (+1) item of the collection the inspection was opened from, or null.</param>
    private sealed record InspectionSubject(string Name, string Title, string AccessibleName, Func<Node3D, PhysicalModel> Build,
        Func<PhysicalModel, string> Subtitle, Func<PhysicalModel, IReadOnlyList<InspectionGroup>> Groups,
        Func<string> TakeOutText, Func<string> PutBackText, string PlayText, Func<Control, Label, Action, bool> Play, bool PlayNeedsMedium, string ExtraName, string ExtraText, string ExtraIcon,
        Action<Button, Action> Extra, GameEntry? Game = null, bool Open = false, float SpineYaw = 90, bool InsideTakesOut = false,
        Func<int, InspectionSubject?>? Neighbour = null);

    /// <summary>A group of the information panel: its rows and, under them, a text of its own.</summary>
    private sealed record InspectionGroup(string Name, string Heading, IReadOnlyList<(string Label, string Value)> Rows, string Note = "");

    /// <summary>
    /// The neighbour of the item at <paramref name="index"/> in a collection, going round at the ends; null when the
    /// collection has a single item or the item is not in it.
    /// </summary>
    private static Func<int, InspectionSubject?>? InspectionNeighbours<T>(IReadOnlyList<T>? items, int index, Func<T, InspectionSubject> subject) =>
        items is null || items.Count < 2 || index < 0 ? null
            : delta => subject(items[((index + delta) % items.Count + items.Count) % items.Count]);

    /// <param name="siblings">The games around this one where the inspection was opened, to go to the previous or next without closing.</param>
    private void ShowInspection(LauncherProfile profile, GameEntry game, Control? opener, Action? refreshStats = null, Action? closed = null,
        IReadOnlyList<GameEntry>? siblings = null) =>
        ShowInspection(profile, GameInspection(profile, game, refreshStats, siblings), opener, closed);

    private InspectionSubject GameInspection(LauncherProfile profile, GameEntry game, Action? refreshStats, IReadOnlyList<GameEntry>? siblings)
    {
        var assignment = _database.PhysicalFormats.Assign(game);
        var details = _database.Metadata.GetDetails(game.Id);
        var subject = new InspectionSubject("GameInspection", game.Title, T($"Inspección 3D de {game.Title}", $"3D inspection of {game.Title}"),
            turntable => BuildPhysicalModel(turntable, "InspectionModel", profile, game, assignment, details, manual: HasManual(game)),
            _ => $"{game.Platform} · {assignment.Format.Name(_language)}",
            Groups,
            () => assignment.Format.Media switch
            {
                PhysicalMedia.Disc => T("Sacar disco", "Take out disc"),
                PhysicalMedia.Umd => T("Sacar UMD", "Take out UMD"),
                _ => T("Sacar cartucho", "Take out cartridge")
            },
            () => assignment.Format.Media switch
            {
                PhysicalMedia.Disc => T("Guardar disco", "Put the disc back"),
                PhysicalMedia.Umd => T("Guardar UMD", "Put the UMD back"),
                _ => T("Guardar cartucho", "Put the cartridge back")
            },
            T("Jugar", "Play"), (surface, status, refresh) =>
            {
                PlayGame(profile, game, surface, status, () =>
                {
                    refreshStats?.Invoke();
                    refresh();
                });
                return false;
            }, PlayNeedsMedium: true,
            "InspectionFormatButton", T("Formato físico", "Physical format"), "inspect", ChooseFormat, Game: game,
            Neighbour: InspectionNeighbours(siblings, siblings?.ToList().FindIndex(item => item.Id == game.Id) ?? -1,
                item => GameInspection(profile, item, refreshStats, siblings)));
        return subject;

        IReadOnlyList<InspectionGroup> Groups(PhysicalModel built)
        {
            // The player's own sessions come first (instrucción del usuario, 2026-12-18).
            var stats = _database.Sessions.Get(profile.Id, game.Id);
            var played = stats.Launches == 0 ? new InspectionGroup("InspectionSessions", T("Tus partidas", "Your sessions"), [], T("Aún no lo has jugado.", "Not played yet."))
                : new InspectionGroup("InspectionSessions", T("Tus partidas", "Your sessions"),
                [
                    (T("Tiempo jugado", "Time played"), FormatPlayTime(stats.Observed)),
                    (T("Partidas", "Sessions"), stats.Launches.ToString(System.Globalization.CultureInfo.CurrentCulture)),
                    (T("Última", "Last"), FormatDate(stats.LastLaunched!.Value))
                ]);
            var record = new[]
            {
                (T("Año", "Year"), details.ReleaseYear), (T("Género", "Genre"), details.Genre), (T("Desarrollador", "Developer"), details.Developer),
                (T("Editor", "Publisher"), details.Publisher), (T("Jugadores", "Players"), details.Players), (T("Región", "Region"), details.Region)
            }.Where(row => row.Item2.Length > 0).ToList();
            var format = assignment.Format;
            string media = format.Media switch
            {
                PhysicalMedia.Disc => assignment.MediaCount == 1 ? T(", 1 disco", ", 1 disc") : T($", {assignment.MediaCount} discos", $", {assignment.MediaCount} discs"),
                PhysicalMedia.Cartridge => T(", cartucho", ", cartridge"),
                PhysicalMedia.Umd => ", UMD",
                _ => ""
            };
            string classification = format.DimensionSource switch
            {
                DimensionSource.Custom => T("medidas personalizadas", "custom dimensions"),
                DimensionSource.Verified => T("medidas verificadas", "verified dimensions"),
                DimensionSource.Design => T("plantilla virtual", "virtual template"),
                _ => T("medidas aproximadas", "approximate dimensions")
            };
            return
            [
                played,
                new("InspectionInfo", T("Ficha", "Record"), record, details.Description.Length > 0 ? details.Description : record.Count > 0 ? ""
                    : T("Sin metadatos guardados. El reverso queda vacío hasta que los confirmes en la ficha.",
                        "No saved metadata. The back stays empty until you confirm it in the details.")),
                new("InspectionFormat", T("Objeto físico", "Physical object"),
                [
                    (T("Formato", "Format"), format.Name(_language) + media),
                    (T("Medidas", "Size"), $"{format.Width:0.#} × {format.Height:0.#} × {format.Depth:0.#} mm, {classification}"),
                    (T("Origen", "Origin"), assignment.Manual ? T("Elegido por ti", "Chosen by you") : T("Propuesta automática", "Automatic proposal")),
                    (T("Modelo", "Model"), built.File is null ? T("Modelo procedural", "Procedural model") : Path.GetFileName(built.File)),
                    (T("Fuente", "Source"), format.Source(_language))
                ])
            ];
        }

        void ChooseFormat(Button formatButton, Action rebuild)
        {
            var (window, ui, column, close) = CreateMusicBox("InspectionFormatDialog", T("Formato físico", "Physical format"), formatButton, 980);
            var choice = new PrismChoice(ui, "InspectionFormatChoice", T("Formato", "Format"), 7);
            string proposed = assignment.Proposed.Name(_language);
            choice.AddItem(T($"Automático: {char.ToLower(proposed[0], System.Globalization.CultureInfo.CurrentCulture)}{proposed[1..]}", $"Automatic: {proposed}"));
            foreach (var format in PhysicalFormats.All)
                choice.AddItem(format.Name(_language));
            choice.Select(assignment.Manual ? PhysicalFormats.All.ToList().FindIndex(format => format.Key == assignment.Format.Key) + 1 : 0);
            column.AddChild(choice);
            var custom = new PrismToggle(ui, "CustomDimensions", T("Usar medidas propias", "Use your own dimensions"), T("En milímetros.", "In millimetres."),
                assignment.Format.DimensionSource == DimensionSource.Custom);
            column.AddChild(custom);
            var fields = ui.Row(18, "InspectionDimensions");
            column.AddChild(fields);
            LineEdit Dimension(string name, string caption, float initial)
            {
                var field = ui.Input(name, initial.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                field.AccessibilityName = caption + " (mm)";
                field.MaxLength = 12;
                var block = ui.Field(caption, field);
                SetWide(block);
                fields.AddChild(block);
                return field;
            }
            var width = Dimension("PhysicalWidth", T("Ancho", "Width"), assignment.Format.Width);
            var height = Dimension("PhysicalHeight", T("Alto", "Height"), assignment.Format.Height);
            var depth = Dimension("PhysicalDepth", T("Grosor", "Depth"), assignment.Format.Depth);
            LineEdit[] sizes = [width, height, depth];
            var (error, apply) = MusicFoot(ui, column, "InspectionFormatError", T("Guardar", "Save"), "check");
            void UpdateRoute()
            {
                // Without sizes of its own they stay in view, dimmed.
                fields.Modulate = new Color(1, 1, 1, custom.ButtonPressed ? 1 : 0.45f);
                foreach (var field in sizes)
                {
                    field.Editable = custom.ButtonPressed;
                    field.FocusMode = custom.ButtonPressed ? FocusModeEnum.All : FocusModeEnum.None;
                }
                SetFocusRows(null, [close], [choice.First], [custom], custom.ButtonPressed ? sizes : [], [apply]);
                choice.Between(close, custom);
            }
            PhysicalFormat Selected() => choice.Selected <= 0 ? assignment.Proposed : PhysicalFormats.All[choice.Selected - 1];
            choice.ItemSelected += _ =>
            {
                if (custom.ButtonPressed) return;
                var format = Selected();
                width.Text = format.Width.ToString(System.Globalization.CultureInfo.InvariantCulture);
                height.Text = format.Height.ToString(System.Globalization.CultureInfo.InvariantCulture);
                depth.Text = format.Depth.ToString(System.Globalization.CultureInfo.InvariantCulture);
            };
            custom.Toggled += _ => UpdateRoute();
            static float Parse(LineEdit field) => float.TryParse(field.Text.Trim().Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out float value) ? value : 0;
            apply.Pressed += () =>
            {
                var dimensions = custom.ButtonPressed ? new PhysicalDimensions(Parse(width), Parse(height), Parse(depth)) : null;
                try { _database.PhysicalFormats.Choose(game.Id, choice.Selected <= 0 ? null : Selected().Key, dimensions); }
                catch (ArgumentOutOfRangeException)
                {
                    error.Text = T("Ancho y alto: 1–600 mm. Grosor: 0,5–600 mm.", "Width and height: 1–600 mm. Depth: 0.5–600 mm.");
                    return;
                }
                assignment = _database.PhysicalFormats.Assign(game);
                window.Dialog.Hide();
                rebuild();
            };
            UpdateRoute();
            OpenFullScreenWindow(window.Dialog, choice.First ?? custom);
        }
    }

    /// <param name="enter">−1 or +1 when it comes from the previous or next item: the new object slides in from that side.</param>
    private void ShowInspection(LauncherProfile profile, InspectionSubject subject, Control? opener, Action? closed = null, int enter = 0)
    {
        CloseInspection();
        var previousBack = _back;
        var previousOptions = _viewOptions;
        var previousInspect = _inspect;
        bool previousShortcut = _interfaceShortcut;
        bool reduceMotion = profile.Settings.Display.ReduceMotion;
        bool contrast = profile.Settings.Display.HighContrast;
        var game = subject.Game;

        // R4: the object is shown full screen over the interface, which stays in place blurred and dimmed behind it.
        var overlay = new PanelContainer { Name = subject.Name, MouseFilter = MouseFilterEnum.Stop };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        using (var empty = new StyleBoxEmpty())
            overlay.AddThemeStyleboxOverride("panel", empty);
        _inspection = overlay;
        AddChild(overlay);
        RefreshFormSize();
        // Estudio (canvas approved 2026-12-24): the object over a violet glow, with its controls around it.
        var ui = NewPrism();
        _inspectionPrism = ui;
        var stage = new Control { Name = "InspectionStage", MouseFilter = MouseFilterEnum.Ignore };
        overlay.AddChild(stage);
        var backdrop = new UniversalBackdrop();
        stage.AddChild(backdrop);
        double opening = enter != 0 ? 0 : UniversalMotion.Scaled(UniversalMotion.WindowOpen, reduceMotion);
        backdrop.FadeTo(true, opening, contrast);
        var veil = new ColorRect { Name = "InspectionVeil", Color = contrast ? new Color(0, 0, 0, 0.92f) : new Color(19 / 255f, 14 / 255f, 36 / 255f, 0.9f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(veil);
        if (opening > 0)
            veil.CreateTween().TweenProperty(veil, "modulate:a", 1f, opening).From(0f);
        var glow = new TextureRect
        {
            Name = "InspectionGlow", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
            Visible = !contrast,
            Texture = new GradientTexture2D
            {
                Gradient = new Gradient { Offsets = [0, 1], Colors = [new Color(142 / 255f, 107 / 255f, 230 / 255f, 0.5f), new Color(142 / 255f, 107 / 255f, 230 / 255f, 0)] },
                Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Width = 256, Height = 64
            }
        };
        stage.AddChild(glow);

        var surface = new SubViewportContainer
        {
            Name = "InspectionView", Stretch = true, MouseTarget = true, ClipContents = true, FocusMode = FocusModeEnum.All,
            AccessibilityName = subject.AccessibleName
        };
        surface.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(surface);
        using (var noFocusFrame = new StyleBoxEmpty())
            surface.AddThemeStyleboxOverride("focus", noFocusFrame);
        var viewport = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
        };
        surface.AddChild(viewport);
        var scene = new Node3D { Name = "InspectionScene" };
        viewport.AddChild(scene);
        // The camera looks slightly down on the object, so the floor and its reflection read; it stays on that line as it zooms.
        const float CameraTilt = 9;
        float lift = Mathf.Tan(Mathf.DegToRad(CameraTilt));
        // Zooming with the wheel moves towards the cursor: the camera shifts sideways by pan as it comes closer.
        var pan = Vector2.Zero;
        Vector3 Orbit(float z) => new(pan.X, z * lift + pan.Y, z);
        var camera = new Camera3D { Name = "InspectionCamera", Fov = InspectionFov, Current = true, RotationDegrees = new Vector3(-CameraTilt, 0, 0) };
        scene.AddChild(camera);
        // A fixed studio light: a soft key with shadows, a fill from the other side and a rim from behind.
        scene.AddChild(new DirectionalLight3D
        {
            Name = "KeyLight", LightCullMask = 1, RotationDegrees = new Vector3(-42, -32, 0), LightEnergy = 1.15f, ShadowEnabled = true, ShadowBlur = 2.5f,
            LightAngularDistance = 2.5f
        });
        scene.AddChild(new DirectionalLight3D { Name = "FillLight", LightCullMask = 1, RotationDegrees = new Vector3(-12, 140, 0), LightEnergy = 0.38f, LightColor = new Color("dfe8ff") });
        scene.AddChild(new DirectionalLight3D { Name = "RimLight", LightCullMask = 1, RotationDegrees = new Vector3(-28, 195, 0), LightEnergy = 0.55f, LightColor = new Color("fff3e2") });
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.5f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapExposure = 1.05f,
            // Ambient occlusion gives the inside of a case its depth: corners, rims, hubs and pockets.
            SsaoEnabled = true, SsaoRadius = 0.18f, SsaoIntensity = 1.4f, SsaoPower = 1.3f, SsaoLightAffect = 0.12f
        })
            environment.Environment = settings;
        scene.AddChild(environment);
        var turntable = new Node3D { Name = "InspectionTurntable" };
        scene.AddChild(turntable);
        var stand = new Node3D { Name = "InspectionStand" };
        scene.AddChild(stand);
        // R4.2: what is taken out comes here, to the centre of the scene, apart from the case, which slides out of view.
        var held = new Node3D { Name = "InspectionHeld" };
        scene.AddChild(held);

        var page = new PrismStage(ui, Colors.Transparent) { MouseFilter = MouseFilterEnum.Ignore };
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(page);
        var board = page.Board;
        board.MouseFilter = MouseFilterEnum.Ignore;

        // The title stays in view; the rest of the information lives in a panel that folds away.
        var titleCard = ui.Column(name: "InspectionTitle");
        ui.At(board, titleCard, 56, 36, 1100);
        titleCard.AddChild(ui.Label(subject.Title, 36, 700, line: 46, cut: true));
        var subtitle = ui.Label("", 19, 400, ui.Soft, 26, cut: true, name: "InspectionSubtitle");
        titleCard.AddChild(subtitle);
        var status = AddLaunchStatus(titleCard);
        status.AddThemeFontSizeOverride("font_size", ui.Fs(18));

        var infoButton = ui.Button("InspectionInfoToggle", T("Información", "Information"), "info", height: 56);
        ui.Pin(board, infoButton, null, 40, 56, null);
        var panel = ui.Panel(ui.Window, 24, 2, ui.Stroke, 28, 26);
        panel.Name = "InspectionPanel";
        panel.MouseFilter = MouseFilterEnum.Stop;
        panel.CustomMinimumSize = ui.V(500, 0);
        ui.Pin(board, panel, null, 116, 56, null);
        // The information scrolls when it is longer than its room; the actions always stay in view.
        var facts = ui.Column(12);
        panel.AddChild(FitScroll(ui, ui.Scroll("InspectionDetails"), facts, 670));

        // Through the collection without closing (instrucción del usuario, 2026-12-18): each side names what it leads to.
        PrismCard Side(string name, string caption, string icon, int delta)
        {
            var card = new PrismCard(name, ui.Px(142)) { AccessibilityName = caption, Visible = subject.Neighbour is not null, CustomMinimumSize = ui.V(118, 142) };
            ui.Paint(card, Colors.Transparent, null, ui.Text);
            var column = ui.Column(10);
            card.Content.AddChild(column);
            var mark = ui.Badged(icon, 76, contrast ? null : new Color("4A3789"));
            mark.IconSize = 32;
            column.AddChild(mark);
            var label = ui.Label(subject.Neighbour?.Invoke(delta)?.Title ?? "", 17, 400, ui.Soft, 23, wrap: true, align: HorizontalAlignment.Center, name: "Neighbour");
            label.MaxLinesVisible = 3;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            column.AddChild(label);
            card.Pressed += () => Step(delta);
            board.AddChild(card);
            return card;
        }
        var previousButton = Side("InspectionPrevious", T("Anterior", "Previous"), "back", -1);
        var nextButton = Side("InspectionNext", T("Siguiente", "Next"), "chevron", 1);

        var foot = ui.Column(18, "InspectionFoot");
        foot.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        foot.OffsetBottom = -ui.Px(84);
        foot.GrowVertical = GrowDirection.Begin;
        board.AddChild(foot);
        var viewRow = ui.Row(8, "InspectionViews");
        viewRow.Alignment = BoxContainer.AlignmentMode.Center;
        foot.AddChild(viewRow);
        var barPanel = ui.Panel(ui.Window, 24, 2, ui.Edge, 12, 12);
        barPanel.Name = "InspectionActions";
        barPanel.MouseFilter = MouseFilterEnum.Stop;
        barPanel.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        foot.AddChild(barPanel);
        var bar = ui.Row(12);
        barPanel.AddChild(bar);
        var closeButton = ui.Button("InspectionClose", T("Volver", "Back"), "prism-back", height: 56);
        ui.Pin(board, closeButton, 56, null, null, 24);

        Node3D model = null!;
        Node3D? hinge = null, manualNode = null;
        float hingeOpen = 0;
        Vector3 hingeAxis = Vector3.Up, modelSize = Vector3.One;
        var media = new List<(Node3D Node, Vector3 Home)>();
        // Media that live on a leaf or in the lid leave it while they are out, and go back to it afterwards.
        // Where each item out of the case belongs, and the pose it had when it left its place.
        var homes = new Dictionary<Node3D, (Node3D Parent, Transform3D Local)>();
        var exitPoses = new Dictionary<Node3D, Transform3D>();
        var asideHomes = new Dictionary<Node3D, (Node3D Parent, Transform3D Local)>();
        var leaves = new List<(Node3D Pivot, float Open)>();
        IReadOnlyDictionary<Node3D, Vector3> exits = new Dictionary<Node3D, Vector3>();
        IReadOnlyDictionary<Node3D, float> leafPoses = new Dictionary<Node3D, float>();
        OuterBox? outer = null;
        Vector3 openShift = Vector3.Zero;
        // The case out of view while an item is at the centre, and the run of the current extraction, which later steps check.
        bool caseAside = false;
        int sequence = 0;
        Tween? caseMotion = null;
        PhysicalModel built = null!;
        // Animations included in a GLB/glTF model: Open for the lid and Medium<N>Extract for each medium.
        AnimationPlayer? openAnimation = null;
        var mediumAnimations = new Dictionary<Node3D, AnimationPlayer>();
        bool open = false;
        // The medium out of the case (0 … media.Count − 1), the manual (media.Count) or nothing (−1).
        int extracted = -1;
        Transform3D manualHome = Transform3D.Identity;
        float heldYaw = 0, heldPitch = 0;
        Tween? heldMotion = null, cameraMotion = null;
        var view = InspectionView.Front;
        // The camera frames the case at distance, or the item at the centre at range.
        float yaw = 0, pitch = 0, zoom = 1, distance = 3, range = 3;
        // The distance for the case in view: the case itself, or the jewel case once it is out of its long box.
        float caseRange = 3;
        Tween? motion = null;
        // The turn a mouse drag leaves when it is released, in degrees per second, which slows down little by little.
        var inertia = Vector2.Zero;
        ulong lastDrag = 0;
        // The action of the moment goes first, in lavender; the others beside it.
        Button openButton = null!, mediaButton = null!, playButton = null!, putBackButton = null!, manualButton = null!, formatButton = null!;
        Button[] viewChips = [];
        Button? primary = null;
        Button Action(string name, string text, string icon, System.Action pressed)
        {
            var button = ui.Button(name, text.Length > 0 ? text : " ", icon, height: 62);
            button.Pressed += pressed;
            bar.AddChild(button);
            return button;
        }
        openButton = Action("InspectionOpen", "", "layers", () => Advance(fromButton: true));
        mediaButton = Action("InspectionMedia", "", "disc", NextMedium);
        playButton = Action("InspectionPlay", subject.PlayText, "play", Play);
        putBackButton = Action("InspectionPutBack", "", "back", () => Extract(-1));

        manualButton = Action("InspectionManual", T("Leer manual", "Read manual"), "document", () => ShowManual(profile.Id, game!, manualButton));
        formatButton = Action(subject.ExtraName, subject.ExtraText, subject.ExtraIcon, () => subject.Extra(formatButton, () =>
        {
            Build();
            SetView(InspectionView.Front);
        }));
        infoButton.Pressed += () => ShowInfo(!panel.Visible);
        closeButton.Pressed += Close;
        viewChips = Enum.GetValues<InspectionView>().Select(target =>
        {
            string name = ViewName(target);
            var chip = ui.Chip($"InspectionViewPreset{(int)target}", char.ToUpper(name[0], System.Globalization.CultureInfo.CurrentCulture) + name[1..], false, size: 18, pad: 20);
            chip.Pressed += () =>
            {
                // The inside is seen with the case open.
                if (target == InspectionView.Inside && hinge is not null && !open)
                    SetOpen(true);
                SetView(target);
            };
            viewRow.AddChild(chip);
            return chip;
        }).ToArray();
        page.Resized += Arrange;

        Build();
        ShowInfo(_inspectionInfoShown);
        SetView(InspectionView.Front);
        // The next or previous item slides in from its side; otherwise a gentle approach when the inspection opens.
        if (enter != 0 && !reduceMotion)
        {
            turntable.Position = new Vector3(enter * Offscreen() * 0.6f, 0, 0);
            caseMotion = turntable.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            caseMotion.TweenProperty(turntable, "position", Vector3.Zero, 0.4);
        }
        else if (!reduceMotion)
        {
            camera.Position = Orbit(distance * 1.3f);
            CameraTo(distance * zoom, 0.6);
            surface.Modulate = new Color(1, 1, 1, 0);
            surface.CreateTween().TweenProperty(surface, "modulate:a", 1.0f, UniversalMotion.WindowOpen);
        }

        _back = StepBack;
        _inspect = null;
        _interfaceShortcut = false;
        _inspectionHints = Hints;
        Button FirstAction() => primary is { Visible: true, Disabled: false } ? primary : closeButton;
        _viewOptions = _ =>
        {
            if (surface.HasFocus())
                FirstAction().GrabFocus();
            else
                surface.GrabFocus();
        };
        surface.GuiInput += OnInput;
        Control? lastOption = null;
        var leftStick = Vector2I.Zero;
        Func<InputEvent, bool> direct = Direct;
        _inspectionInput = direct;
        var tree = GetTree();
        tree.ProcessFrame += Stick;
        overlay.TreeExiting += () =>
        {
            tree.ProcessFrame -= Stick;
            if (_inspectionInput == direct)
                _inspectionInput = null;
        };
        ConnectBar();
        surface.GrabFocus();

        void Build()
        {
            foreach (var node in turntable.GetChildren().Concat(stand.GetChildren()).Concat(held.GetChildren()))
            {
                node.GetParent().RemoveChild(node);
                node.QueueFree();
            }
            open = subject.Open;
            extracted = -1;
            sequence++;
            caseMotion?.Kill();
            caseAside = false;
            turntable.Position = Vector3.Zero;
            turntable.Visible = true;
            homes.Clear();
            exitPoses.Clear();
            asideHomes.Clear();
            built = subject.Build(turntable);
            model = built.Root;
            hinge = built.Hinge;
            hingeOpen = built.HingeOpen;
            hingeAxis = built.HingeAxis;
            manualNode = built.Manual;
            leaves.Clear();
            leaves.AddRange(built.Leaves ?? []);
            exits = built.Exits ?? new Dictionary<Node3D, Vector3>();
            leafPoses = built.LeafPoses ?? new Dictionary<Node3D, float>();
            outer = built.Outer;
            media.Clear();
            media.AddRange(built.Media);
            openShift = built.OpenShift;
            openAnimation = built.OpenAnimation;
            mediumAnimations.Clear();
            foreach (var (node, player) in built.MediumAnimations)
                mediumAnimations[node] = player;
            modelSize = built.Size;
            caseRange = range = distance = Math.Max(built.Size.X, built.Size.Y) * 2.6f + built.Size.Z;
            BuildStand(built.Size);
            RefreshTexts();
            RefreshActions();
        }

        // The floor under the object: a dark surface that fades out, with a discreet reflection and a contact shadow.
        void BuildStand(Vector3 size)
        {
            // Turning the object on its own axis never takes it through the floor.
            float floor = -new Vector2(size.Y, size.Z).Length() / 2 - 0.03f;
            float extent = Math.Max(size.X, size.Y) * 3.4f;
            var fade = new Gradient { Offsets = [0, 0.55f, 1], Colors = [new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0.25f), new Color(1, 1, 1, 0)] };
            var fadeTexture = new GradientTexture2D
            {
                Gradient = fade, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Width = 256, Height = 256
            };
            using (var plane = new PlaneMesh { Size = new Vector2(extent, extent) })
                stand.AddChild(new MeshInstance3D
                {
                    Name = "InspectionFloor", Mesh = plane, Position = new Vector3(0, floor, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = StandLayer,
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = contrast ? new Color(0.12f, 0.12f, 0.12f) : new Color("1b1533"), AlbedoTexture = fadeTexture,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.14f, MetallicSpecular = 0.7f
                    }
                });
            var shade = new Gradient { Offsets = [0, 1], Colors = [new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0)] };
            var shadeTexture = new GradientTexture2D
            {
                Gradient = shade, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Width = 128, Height = 128
            };
            using (var blob = new PlaneMesh { Size = new Vector2(Math.Max(size.X, size.Z) * 1.25f, Math.Max(size.Z, size.X * 0.55f) * 1.25f) })
                stand.AddChild(new MeshInstance3D
                {
                    Name = "InspectionContactShadow", Mesh = blob, Position = new Vector3(0, floor + 0.002f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Layers = StandLayer,
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoTexture = shadeTexture, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                    }
                });
            // The probe follows the object as it turns, so the floor reflects it softly. It sees only the object, from
            // just above the floor in front of it, and only the floor takes its reflection: the object keeps its own colours.
            stand.AddChild(new ReflectionProbe
            {
                Name = "InspectionReflection", Position = new Vector3(0, floor + size.Y / 2, 0), Size = new Vector3(extent, size.Y * 2.5f, extent),
                OriginOffset = new Vector3(0, -size.Y / 2 + 0.02f, Math.Min(size.Z / 2 + 0.3f, extent / 2 - 0.05f)),
                BoxProjection = true, UpdateMode = reduceMotion ? ReflectionProbe.UpdateModeEnum.Once : ReflectionProbe.UpdateModeEnum.Always,
                Intensity = 0.4f, MaxDistance = extent * 2, CullMask = 1, ReflectionMask = StandLayer
            });
        }

        void ShowInfo(bool shown)
        {
            _inspectionInfoShown = shown;
            panel.Visible = shown;
            infoButton.Text = shown ? T("Ocultar información", "Hide information") : T("Información", "Information");
            Arrange();
        }

        // With the panel open the object, its glow and the next one stand in the space left of it.
        void Arrange()
        {
            float unit = PrismUi.ScaleFor(stage.Size), shift = panel.Visible ? 380 * unit : 0;
            surface.OffsetRight = -shift;
            glow.AnchorLeft = glow.AnchorRight = 0.5f;
            glow.AnchorTop = glow.AnchorBottom = 1;
            (glow.OffsetLeft, glow.OffsetRight, glow.OffsetTop, glow.OffsetBottom) = (-400 * unit - shift / 2, 400 * unit - shift / 2, -270 * unit, -150 * unit);
            (previousButton.OffsetLeft, previousButton.OffsetTop) = (ui.Px(40), ui.Px(410));
            nextButton.AnchorLeft = nextButton.AnchorRight = 1;
            nextButton.OffsetRight = -ui.Px(panel.Visible ? 580 : 40);
            (nextButton.OffsetLeft, nextButton.OffsetTop) = (nextButton.OffsetRight - ui.Px(118), ui.Px(410));
        }

        void RefreshTexts()
        {
            subtitle.Text = subject.Subtitle(built);
            Empty(facts);
            foreach (var group in subject.Groups(built))
            {
                if (facts.GetChildCount() > 0)
                    facts.AddChild(new ColorRect { Color = contrast ? ui.Text : new Color("3B3060"), CustomMinimumSize = new Vector2(0, Math.Max(1, ui.Px(2))), MouseFilter = MouseFilterEnum.Ignore });
                var rows = ui.Column(12, group.Name);
                facts.AddChild(rows);
                rows.AddChild(ui.Caption(group.Heading));
                foreach (var (label, value) in group.Rows)
                {
                    var row = ui.Row(16);
                    var name = ui.Label(label, 19, 400, ui.Dim, 27);
                    name.CustomMinimumSize = ui.V(150, 0);
                    name.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                    row.AddChild(name);
                    var text = ui.Label(value, 19, 500, line: 27, wrap: true);
                    SetWide(text);
                    row.AddChild(text);
                    rows.AddChild(row);
                }
                if (group.Note.Length > 0)
                    rows.AddChild(ui.Label(group.Note, 18, 400, ui.Soft, 26, wrap: true));
            }
        }

        bool HoldsManual() => manualNode is not null && extracted == media.Count;

        string ViewName(InspectionView shown) => shown switch
        {
            InspectionView.Back => T("reverso", "back"),
            InspectionView.Spine => T("lomo", "spine"),
            InspectionView.Inside => subject.InsideTakesOut ? T("disco", "record") : T("interior", "inside"),
            _ => T("portada", "cover")
        };

        void RefreshActions()
        {
            bool hasMedia = media.Count > 0, hold = extracted >= 0;
            // The record view is the record itself, out of its sleeve.
            if (subject.InsideTakesOut)
                view = hold ? InspectionView.Inside : view == InspectionView.Inside ? InspectionView.Front : view;
            MarkView();
            var focused = GetViewport().GuiGetFocusOwner();
            bool follow = focused is not null && focused == primary;
            string putBack = HoldsManual() ? T("Guardar manual", "Put the manual back") : subject.PutBackText();
            openButton.Visible = hinge is not null && !hold;
            openButton.Text = open ? T("Cerrar caja", "Close case") : T("Abrir caja", "Open case");
            openButton.Icon = UniversalIcons.Get(open ? "back" : "layers", ui.Pi(24));
            int next = NextItem();
            bool manualNext = next >= 0 && next == media.Count;
            mediaButton.Visible = (hasMedia || manualNode is not null) && open;
            mediaButton.Text = next < 0 ? putBack
                : manualNext ? T("Sacar manual", "Take out manual")
                : hold ? T($"Siguiente disco ({next + 1} de {media.Count})", $"Next disc ({next + 1} of {media.Count})")
                : subject.TakeOutText();
            mediaButton.Icon = UniversalIcons.Get(next < 0 ? "back" : manualNext ? "document" : "disc", ui.Pi(24));
            putBackButton.Visible = hold && next >= 0;
            putBackButton.Text = putBack;
            manualButton.Visible = game is not null && HasManual(game) && !(hold && manualNext);
            formatButton.Visible = !hold || subject.InsideTakesOut;
            // Physical media launch from the disc or cartridge taken out of the case; digital templates launch directly.
            playButton.Disabled = subject.PlayNeedsMedium && hasMedia && (extracted < 0 || extracted >= media.Count);
            playButton.Visible = !playButton.Disabled;
            primary = hinge is not null && !open ? openButton
                : HoldsManual() && manualButton.Visible ? manualButton
                : !hold && next >= 0 && mediaButton.Visible ? mediaButton
                : playButton.Visible ? playButton
                : bar.GetChildren().OfType<Button>().FirstOrDefault(button => button.Visible);
            Button[] order = [openButton, playButton, putBackButton, mediaButton, manualButton, formatButton];
            int place = 0;
            foreach (var button in order.OrderBy(button => button == primary ? 0 : 1))
            {
                bar.MoveChild(button, place++);
                ui.Dress(button, button == primary ? PrismButton.Main : PrismButton.Plain, button == primary ? 21 : 20);
            }
            // The focus follows the action of the moment, and never stays on one that is gone.
            if (follow || focused is Button lost && lost.GetParent() == bar && !lost.Visible)
                primary?.GrabFocus();
            ConnectBar();
        }

        void MarkView()
        {
            for (int index = 0; index < viewChips.Length; index++)
                ui.MarkChip(viewChips[index], index == (int)view);
        }

        // The order in which Confirm or the media button takes things out: each medium, then the manual, then back in.
        int NextItem()
        {
            int next = extracted + 1;
            if (next < media.Count)
                return next;
            return next == media.Count && manualNode is not null ? next : -1;
        }

        void ConnectBar()
        {
            // The object in the middle, the ways around it at the sides, the views and the actions under it.
            var actions = bar.GetChildren().OfType<Button>().Where(button => button.Visible).ToArray();
            void Side(Control from, Control? left = null, Control? right = null, Control? up = null, Control? down = null)
            {
                from.FocusNeighborLeft = from.GetPathTo(left ?? from);
                from.FocusNeighborRight = from.GetPathTo(right ?? from);
                from.FocusNeighborTop = from.GetPathTo(up ?? from);
                from.FocusNeighborBottom = from.GetPathTo(down ?? from);
            }
            // The directions go only among the views, the actions and the information (instrucción del usuario, 2026-12-24);
            // the ways to the neighbours and Close are for the mouse and Tab: the shoulders and Back do the same.
            Control? before = subject.Neighbour is null ? null : previousButton, after = subject.Neighbour is null ? null : nextButton;
            Control front = actions.Length > 0 ? actions[0] : closeButton;
            Side(infoButton, left: viewChips[^1], down: viewChips[^1]);
            Side(closeButton, right: front, up: front);
            if (before is not null && after is not null)
            {
                Side(before, right: viewChips[0], down: viewChips[0]);
                Side(after, left: viewChips[^1], down: viewChips[^1]);
            }
            for (int index = 0; index < viewChips.Length; index++)
                Side(viewChips[index], index > 0 ? viewChips[index - 1] : null, index < viewChips.Length - 1 ? viewChips[index + 1] : infoButton, surface, front);
            for (int index = 0; index < actions.Length; index++)
                Side(actions[index], index > 0 ? actions[index - 1] : null, index < actions.Length - 1 ? actions[index + 1] : null, viewChips[(int)view]);
            Control[] around = [surface, .. (before is null || after is null ? Array.Empty<Control>() : [before, after]), infoButton, .. viewChips, .. actions, closeButton];
            for (int index = 0; index < around.Length; index++)
            {
                around[index].FocusNext = around[index].GetPathTo(around[(index + 1) % around.Length]);
                around[index].FocusPrevious = around[index].GetPathTo(around[(index + around.Length - 1) % around.Length]);
            }
            // The directions turn the object; nothing leads behind the inspection.
            surface.FocusNeighborTop = surface.FocusNeighborBottom = surface.FocusNeighborLeft = surface.FocusNeighborRight = surface.GetPathTo(surface);
        }

        // The hints of the inspection, with the action Confirm and Back take at each moment.
        List<ControlHint> Hints()
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            string confirm = controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
            string back = controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
            string confirmText = hinge is not null && !open ? T("Abrir", "Open")
                : HoldsManual() ? T("Leer", "Read")
                : extracted < 0 && NextItem() >= 0 ? T("Sacar", "Take out")
                : !playButton.Disabled ? subject.PlayText : "";
            string backText = extracted >= 0 ? T("Guardar", "Put back") : open && hinge is not null ? T("Cerrar", "Close") : T("Volver", "Back");
            var hints = new List<ControlHint>();
            if (surface.HasFocus())
            {
                hints.Add(new(controller ? T("Palancas", "Sticks") : T("Flechas", "Arrows"),
                    extracted >= 0 ? T("Girar objeto", "Turn item") : T("Girar", "Turn"), null));
                hints.Add(new(controller ? Shoulders(symbols, trigger: true) : "+ / −", T("Acercar", "Zoom"), null));
                hints.Add(new(controller ? LauncherInput.ButtonName(LauncherInput.Button(ShortcutAction.Inspect), symbols) : "V",
                    T($"Vista: {ViewName(view)}", $"View: {ViewName(view)}"), () => SetView((InspectionView)(((int)view + 1) % 4))));
                if (subject.Neighbour is not null)
                    hints.Add(new(controller ? Shoulders(symbols, trigger: false) : "Q / E", T("Anterior / siguiente", "Previous / next"), () => Step(1)));
                if (confirmText.Length > 0)
                    hints.Add(new(confirm, confirmText, () => Advance(fromButton: false)));
            }
            else
            {
                if (controller)
                    hints.Add(new(T("Palancas", "Sticks"), T("Girar", "Turn"), null));
                hints.Add(new(confirm, T("Seleccionar", "Select"), null));
            }
            hints.Add(new(back, backText, StepBack));
            hints.Add(new(HintKey(ShortcutAction.ViewOptions), surface.HasFocus() ? T("Acciones", "Actions") : T("Objeto", "Object"),
                () => _viewOptions?.Invoke(GetViewport().GuiGetFocusOwner())));
            return hints;
        }

        // Whatever has the focus (instrucción del usuario, 2026-12-24): the sticks always turn the object, the left one by
        // steps, and the D-pad goes only among the views, the actions and the information. The shoulders go through the
        // collection, the triggers zoom and the inspect button (V on the keyboard) goes through the views.
        bool Direct(InputEvent input)
        {
            if (_inspection != overlay || _windowLayer.Count > 0 || _menu is not null)
                return false;
            if (input is InputEventJoypadMotion { Axis: JoyAxis.LeftX or JoyAxis.LeftY or JoyAxis.RightX or JoyAxis.RightY } stick)
            {
                inertia = Vector2.Zero;
                if (Math.Abs(stick.AxisValue) > 0.5f)
                    HoldObject();
                if (stick.Axis is JoyAxis.LeftX or JoyAxis.LeftY)
                {
                    bool across = stick.Axis == JoyAxis.LeftX;
                    int now = Math.Abs(stick.AxisValue) > 0.5f ? Math.Sign(stick.AxisValue) : 0;
                    if (now != 0 && now != (across ? leftStick.X : leftStick.Y))
                        Turn(across ? now * 15 : 0, across ? 0 : now * 15);
                    leftStick = across ? new Vector2I(now, leftStick.Y) : new Vector2I(leftStick.X, now);
                }
                return true;
            }
            var direction = input.IsActionPressed("ui_left", true) ? Vector2I.Left : input.IsActionPressed("ui_right", true) ? Vector2I.Right
                : input.IsActionPressed("ui_up", true) ? Vector2I.Up : input.IsActionPressed("ui_down", true) ? Vector2I.Down : Vector2I.Zero;
            if (direction != Vector2I.Zero && (input is InputEventJoypadButton || LauncherInput.IsRepeat(input)))
            {
                inertia = Vector2.Zero;
                if (input is not InputEventJoypadButton && _directionFromStick)
                    Turn(direction.X * 15, direction.Y * 15);
                else
                    MoveOption(direction);
                return true;
            }
            switch (input)
            {
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.E }:
                    Step(1);
                    return true;
                case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q }:
                    Step(-1);
                    return true;
                case InputEventKey { Pressed: true, Echo: false, Keycode: Key.V }:
                    SetView((InspectionView)(((int)view + 1) % 4));
                    return true;
                case InputEventKey { Pressed: true, Echo: false, Keycode: Key.I }:
                    ShowInfo(!panel.Visible);
                    return true;
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f } or InputEventKey { Pressed: true, Keycode: Key.Equal or Key.KpAdd or Key.Pageup }:
                    Zoom(0.88f);
                    return true;
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f } or InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract or Key.Pagedown }:
                    Zoom(1 / 0.88f);
                    return true;
                case InputEventJoypadButton { Pressed: true } when input.IsActionPressed(LauncherInput.ActionName(ShortcutAction.Inspect), false, true):
                    SetView((InspectionView)(((int)view + 1) % 4));
                    return true;
            }
            return false;
        }

        Control[][] Options() => [[infoButton], viewChips, [.. bar.GetChildren().OfType<Button>().Where(button => button.Visible)]];

        // Back to the object, remembering the option to return to with the D-pad.
        void HoldObject()
        {
            if (surface.HasFocus())
                return;
            if (GetViewport().GuiGetFocusOwner() is { } owner && Options().Any(row => row.Contains(owner)))
                lastOption = owner;
            surface.GrabFocus();
        }

        void MoveOption(Vector2I direction)
        {
            var rows = Options().Where(row => row.Length > 0).ToArray();
            var owner = GetViewport().GuiGetFocusOwner();
            int at = Array.FindIndex(rows, row => row.Contains(owner));
            if (at < 0)
            {
                (lastOption is not null && IsInstanceValid(lastOption) && lastOption.IsVisibleInTree() ? lastOption : viewChips[(int)view]).GrabFocus();
                return;
            }
            int place = Array.IndexOf(rows[at], owner);
            if (direction.X != 0)
                rows[at][Math.Clamp(place + direction.X, 0, rows[at].Length - 1)].GrabFocus();
            else if (at + direction.Y >= 0 && at + direction.Y < rows.Length)
                (rows[at + direction.Y] == viewChips ? viewChips[(int)view] : rows[at + direction.Y][0]).GrabFocus();
        }

        void OnInput(InputEvent input)
        {
            bool handled = true;
            // The controller never carries the spin of a mouse drag.
            if (input is InputEventJoypadButton or InputEventJoypadMotion)
                inertia = Vector2.Zero;
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                Turn(-15, 0);
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                Turn(15, 0);
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                Turn(0, -15);
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                Turn(0, 15);
            else if (input.IsActionPressed("ui_accept", exactMatch: true))
                Advance(fromButton: false);
            else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
                Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? 0.88f : 1 / 0.88f, wheel.Position);
            // A double click goes back to the first view; a click stops the turn a drag left.
            else if (input is InputEventMouseButton { Pressed: true, DoubleClick: true, ButtonIndex: MouseButton.Left })
            {
                inertia = Vector2.Zero;
                SetView(InspectionView.Front);
            }
            else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                inertia = Vector2.Zero;
                handled = false;
            }
            else if (input is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag)
            {
                Turn(drag.Relative.X * 0.4f, drag.Relative.Y * 0.4f);
                // On release the object keeps the speed of the drag and slows down; a drag that stopped leaves none.
                inertia = (drag.Velocity * 0.4f).LimitLength(900);
                lastDrag = Time.GetTicksMsec();
            }
            else if (input is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left })
            {
                if (Time.GetTicksMsec() - lastDrag > 80)
                    inertia = Vector2.Zero;
                handled = false;
            }
            else
                handled = false;
            if (handled)
                surface.AcceptEvent();
        }

        void Step(int delta)
        {
            if (_inspection != overlay || subject.Neighbour?.Invoke(delta) is not { } next)
                return;
            CloseInspection();
            _back = previousBack;
            _viewOptions = previousOptions;
            _inspect = previousInspect;
            _interfaceShortcut = previousShortcut;
            ShowInspection(profile, next, opener, closed, Math.Sign(delta));
        }

        // The right stick rotates continuously, as the controls proposal asks.
        void Stick()
        {
            // The object stands over the controls: the picture is moved up without turning the camera.
            camera.VOffset = -camera.Position.Z * Mathf.Tan(Mathf.DegToRad(camera.Fov / 2)) * InspectionRise;
            float delta = (float)GetProcessDeltaTime();
            if (inertia != Vector2.Zero && !Input.IsMouseButtonPressed(MouseButton.Left))
            {
                Turn(inertia.X * delta, inertia.Y * delta);
                inertia *= Mathf.Exp(-3.5f * delta);
                if (inertia.Length() < 4)
                    inertia = Vector2.Zero;
            }
            if (_inspection != overlay || _windowLayer.Count > 0 || _menu is not null || ControllerHeldBack)
                return;
            foreach (int device in Input.GetConnectedJoypads())
            {
                float x = Input.GetJoyAxis(device, JoyAxis.RightX), y = Input.GetJoyAxis(device, JoyAxis.RightY);
                if (Math.Abs(x) > 0.25f || Math.Abs(y) > 0.25f)
                {
                    inertia = Vector2.Zero;
                    Turn(x * 140 * delta, y * 110 * delta);
                    return;
                }
            }
        }

        // With something taken out, that item turns at the centre on its own; otherwise the whole object turns.
        void Turn(float x, float y)
        {
            if (Held() is { } item && item.GetParent() == held)
            {
                if (heldMotion is { } running && running.IsValid() && running.IsRunning())
                {
                    running.Kill();
                    item.Position = Vector3.Zero;
                }
                heldYaw = Mathf.Wrap(heldYaw + x, -180, 180);
                heldPitch = Math.Clamp(heldPitch + y, -85, 85);
                item.Quaternion = HeldTurn();
                return;
            }
            yaw = Mathf.Wrap(yaw + x, -180, 180);
            pitch = Math.Clamp(pitch + y, -80, 80);
            motion?.Kill();
            turntable.RotationDegrees = new Vector3(pitch, yaw, 0);
        }

        Quaternion HeldTurn() => Quaternion.FromEuler(new Vector3(Mathf.DegToRad(heldPitch), Mathf.DegToRad(heldYaw), 0));

        void Zoom(float factor, Vector2? at = null)
        {
            float before = range * zoom;
            zoom = Math.Clamp(zoom * factor, 0.35f, 1.8f);
            float after = range * zoom, tan = Mathf.Tan(Mathf.DegToRad(camera.Fov / 2));
            // The point under the cursor stays under it; the shift fades out as the view goes back to its distance.
            if (at is { } point && surface.Size.Y > 0)
            {
                var offset = (point - surface.Size * new Vector2(0.5f, (1 - InspectionRise) / 2)) / (surface.Size.Y / 2);
                pan += new Vector2(offset.X, -offset.Y) * (before - after) * tan;
            }
            pan = pan.LimitLength(range * tan * Math.Max(0, 1 - zoom) * 1.2f);
            cameraMotion?.Kill();
            camera.Position = Orbit(range * zoom);
        }

        void CameraTo(float z, double seconds)
        {
            cameraMotion?.Kill();
            if (reduceMotion || seconds <= 0)
            {
                camera.Position = Orbit(z);
                return;
            }
            cameraMotion = camera.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            cameraMotion.TweenProperty(camera, "position", Orbit(z), seconds);
        }

        void SetView(InspectionView target)
        {
            view = target;
            MarkView();
            pan = Vector2.Zero;
            inertia = Vector2.Zero;
            // The record view takes the record out to look at it; the other views of a record put it back in its sleeve.
            if (subject.InsideTakesOut && open)
            {
                if (target == InspectionView.Inside && extracted < 0 && NextItem() >= 0)
                {
                    zoom = 1;
                    NextMedium();
                    RefreshActions();
                    return;
                }
                if (target != InspectionView.Inside && extracted >= 0)
                    Extract(-1);
            }
            var (presetPitch, presetYaw) = target switch
            {
                InspectionView.Back => (0f, 180f),
                InspectionView.Spine => (0f, subject.SpineYaw),
                InspectionView.Inside => (-25f, 28f),
                _ => (0f, 0f)
            };
            zoom = target == InspectionView.Inside ? 0.8f : 1;
            CameraTo(range * zoom, 0.35);
            // With an item at the centre, the views turn the item: its front, its back, its edge.
            if (Held() is { } item && item.GetParent() == held)
            {
                (heldPitch, heldYaw) = (presetPitch, presetYaw);
                heldMotion?.Kill();
                heldMotion = Animate(item, "quaternion", HeldTurn());
                return;
            }
            (pitch, yaw) = (presetPitch, presetYaw);
            Animate(turntable, "rotation_degrees", new Vector3(pitch, yaw, 0));
        }

        void Advance(bool fromButton)
        {
            if (hinge is not null && !open)
                SetOpen(true);
            else if (fromButton && hinge is not null)
                SetOpen(false);
            else if (HoldsManual())
                ShowManual(profile.Id, game!, manualButton.Visible ? manualButton : surface);
            else if (extracted < 0 && NextItem() >= 0)
                NextMedium();
            else
                Play();
        }

        void SetOpen(bool value)
        {
            if (hinge is null)
                return;
            // Closing puts away what is out first, so nothing passes through the lid.
            double delay = 0;
            if (!value && extracted >= 0)
                delay = Extract(-1);
            open = value;
            view = value ? InspectionView.Inside : view == InspectionView.Inside ? InspectionView.Front : view;
            // A long box opens first: the flap lifts, the case inside rises out, the box slides away to the left and
            // the case comes to the centre, where it opens as any other.
            if (outer is { } box && value)
            {
                Animate(box.Flap, "rotation_degrees", Vector3.Right * box.FlapOpen, 0.45, delay, Tween.TransitionType.Sine, Tween.EaseType.InOut);
                Animate(box.Inner, "position", box.Lift, 0.5, delay + Pace(0.45), Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                // The camera steps back while the case rises over the box, then frames the case alone.
                After(delay, () => CameraTo(distance * zoom * 1.75f, 0.8));
                After(delay + Pace(0.95), () => SlideAside(box.Shell, true));
                Animate(box.Inner, "position", Vector3.Zero, 0.55, delay + Pace(1.0), Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                After(delay + Pace(1.0), () =>
                {
                    caseRange = range = ItemRange(box.Inner);
                    CameraTo(range * zoom, 0.55);
                });
                delay += Pace(1.55);
            }
            if (openAnimation is not null)
                After(delay, () => PlayIncluded(openAnimation, value));
            else
            {
                Animate(hinge, "rotation_degrees", hingeAxis * (value ? hingeOpen : 0), 0.6, delay, Tween.TransitionType.Sine, Tween.EaseType.InOut);
                // A leaf turns less than the lid and on the same curve, so the lid always stays outside it.
                foreach (var (pivot, angle) in leaves)
                    Animate(pivot, "rotation_degrees", hingeAxis * (value ? angle : 0), 0.6, delay, Tween.TransitionType.Sine, Tween.EaseType.InOut);
            }
            Animate(model, "position", value ? openShift : Vector3.Zero, 0.6, delay, Tween.TransitionType.Sine, Tween.EaseType.InOut);
            if (outer is { } closing && !value)
            {
                // Closed, the case rises over its place, the box comes back from the left and takes it in.
                double back = delay + Pace(0.65);
                After(back, () =>
                {
                    caseRange = range = distance;
                    CameraTo(distance * zoom * 1.75f, 0.45);
                });
                After(back + Pace(1.05), () => CameraTo(distance * zoom, 0.45));
                Animate(closing.Inner, "position", closing.Lift, 0.45, back, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                After(back, () => SlideAside(closing.Shell, false));
                Animate(closing.Inner, "position", closing.InnerHome, 0.45, back + Pace(0.6), Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                Animate(closing.Flap, "rotation_degrees", Vector3.Zero, 0.45, back + Pace(1.05), Tween.TransitionType.Sine, Tween.EaseType.InOut);
            }
            RefreshActions();
        }

        void NextMedium()
        {
            if (!open || (media.Count == 0 && manualNode is null))
                return;
            Extract(NextItem());
        }

        Node3D? Held() => extracted < 0 ? null : extracted < media.Count ? media[extracted].Node : manualNode;

        Node3D? Item(int index) => index < 0 ? null : index < media.Count ? media[index].Node : manualNode;

        // Seconds of an animation step, or none with reduced motion.
        double Pace(double seconds) => reduceMotion ? 0 : seconds;

        // How far left a node must go to leave the view entirely, even fully zoomed out and with the widest window.
        float Offscreen()
        {
            var pixels = viewport.Size;
            float aspect = pixels.Y > 0 ? (float)pixels.X / pixels.Y : 16f / 9;
            float far = Math.Max(distance, range) * 1.8f;
            return far * Mathf.Tan(Mathf.DegToRad(camera.Fov / 2)) * aspect * 1.3f + modelSize.Length() * 1.5f;
        }

        // R4.2, the universal extraction: the case slides away to the left until none of it is in view, and hides; it
        // comes back from the left when the item is put away.
        void CaseAside(bool aside)
        {
            caseMotion?.Kill();
            caseAside = aside;
            turntable.Visible = true;
            if (reduceMotion)
            {
                turntable.Position = aside ? new Vector3(-Offscreen(), 0, 0) : Vector3.Zero;
                turntable.Visible = !aside;
                return;
            }
            caseMotion = turntable.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(aside ? Tween.EaseType.In : Tween.EaseType.Out);
            caseMotion.TweenProperty(turntable, "position", aside ? new Vector3(-Offscreen(), 0, 0) : Vector3.Zero, 0.55);
            if (aside)
                caseMotion.TweenCallback(Callable.From(() => turntable.Visible = !caseAside));
        }

        // A part of the model (the long box) leaves the same way, through the stage, and comes back to its place.
        void SlideAside(Node3D part, bool aside)
        {
            if (!IsInstanceValid(part))
                return;
            if (aside)
            {
                asideHomes[part] = (part.GetParent<Node3D>(), part.Transform);
                part.Reparent(held, true);
                var away = part.Position + new Vector3(-Offscreen(), 0, 0);
                if (reduceMotion)
                {
                    part.Position = away;
                    part.Visible = false;
                    return;
                }
                var tween = part.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
                tween.TweenProperty(part, "position", away, 0.5);
                tween.TweenCallback(Callable.From(() => part.Visible = part.GetParent() != held));
                return;
            }
            if (!asideHomes.Remove(part, out var home) || !IsInstanceValid(home.Parent))
                return;
            part.Visible = true;
            var target = home.Parent.GlobalTransform * home.Local;
            void Settle()
            {
                part.Reparent(home.Parent, false);
                part.Transform = home.Local;
            }
            if (reduceMotion)
            {
                Settle();
                return;
            }
            part.Quaternion = target.Basis.GetRotationQuaternion();
            var back = part.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            back.TweenProperty(part, "position", target.Origin, 0.5);
            back.TweenCallback(Callable.From(Settle));
        }

        // The leaves take the pose an item needs (laid down for the disc on top of the leaf or in the lid), or their
        // open angle. Returns how long they take.
        double PoseLeaves(Node3D? item)
        {
            float? pose = item is not null && leafPoses.TryGetValue(item, out float angle) ? angle : null;
            bool moves = false;
            foreach (var (pivot, open) in leaves)
            {
                // The folded spine of a keep case only follows the lid, never the pose of the disc leaves.
                var target = hingeAxis * (pivot.Name == "SpineFold" ? open : pose ?? open);
                if (pivot.RotationDegrees.IsEqualApprox(target))
                    continue;
                moves = true;
                Animate(pivot, "rotation_degrees", target, 0.45, 0, Tween.TransitionType.Sine, Tween.EaseType.InOut);
            }
            return moves ? Pace(0.5) : 0;
        }

        // Puts away what is out and takes out <paramref name="index"/> (−1 takes nothing out). Returns how long it takes.
        double Extract(int index)
        {
            pan = Vector2.Zero;
            int previous = extracted;
            extracted = index;
            heldYaw = heldPitch = 0;
            int run = ++sequence;
            double wait = previous >= 0 ? PutAway(previous) : 0;
            if (index >= 0)
                After(wait, () =>
                {
                    if (run == sequence)
                        TakeOut(index, run);
                });
            RefreshActions();
            return wait;
        }

        // The item leaves its place (off its hub, out of the box, out from under the clips); then the case slides away
        // to the left while the item comes to the centre, facing the camera, where it turns and zooms on its own.
        void TakeOut(int index, int run)
        {
            if (Item(index) is not { } node || node.GetParent<Node3D>() is not { } parent)
                return;
            double wait = PoseLeaves(node);
            mediumAnimations.TryGetValue(node, out var included);
            After(wait, () =>
            {
                if (run != sequence)
                    return;
                homes[node] = (parent, node.Transform);
                if (included is not null)
                    PlayIncluded(included, true);
                else
                {
                    // Lifted out of a box, the item would leave the top of the view: the camera steps back meanwhile.
                    if (ExitOf(node).Y > 0.15f)
                        CameraTo(distance * zoom * 1.45f, 0.4);
                    heldMotion = Animate(node, "position", node.Position + ExitOf(node), 0.4, 0, Tween.TransitionType.Cubic, Tween.EaseType.Out);
                }
            });
            // After a model's own extraction animation the item rests a moment where the animation left it.
            wait += included is null ? Pace(0.42) : Pace(included.GetAnimation(included.GetAnimationList()[0]).Length + 0.3);
            After(wait, () =>
            {
                if (run != sequence || !IsInstanceValid(node))
                    return;
                if (included is not null)
                    homes[node] = (parent, node.Transform);
                exitPoses[node] = node.Transform;
                // Kept on the node for the regression: where the item left its place.
                node.SetMeta("exit_position", node.Position);
                node.Reparent(held, true);
                CaseAside(true);
                range = ItemRange(node);
                CameraTo(range * zoom, 0.55);
                heldMotion = Animate(node, "position", Vector3.Zero, 0.55, 0, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                Animate(node, "quaternion", HeldTurn(), 0.55, 0, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
            });
        }

        // The reverse: the case comes back from the left while the item goes to where it left its place, then it goes in.
        double PutAway(int index)
        {
            heldMotion?.Kill();
            if (Item(index) is not { } node || !homes.TryGetValue(node, out var home) || !IsInstanceValid(home.Parent))
                return 0;
            mediumAnimations.TryGetValue(node, out var included);
            var exit = exitPoses.GetValueOrDefault(node, new Transform3D(home.Local.Basis, home.Local.Origin + ExitOf(node)));
            double wait = 0;
            if (node.GetParent() == held)
            {
                // Where the exit point will be once the case is back in place.
                var relative = turntable.GlobalTransform.AffineInverse() * home.Parent.GlobalTransform;
                var target = new Transform3D(turntable.Basis, Vector3.Zero) * relative * exit;
                CaseAside(false);
                range = caseRange;
                CameraTo(range * zoom, 0.55);
                Animate(node, "position", target.Origin, 0.55, 0, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                Animate(node, "quaternion", target.Basis.GetRotationQuaternion(), 0.55, 0, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                wait = Pace(0.58);
            }
            else
            {
                // Taken back before it reached the centre: it returns from where it is.
                CaseAside(false);
                range = caseRange;
            }
            After(wait, () =>
            {
                if (!IsInstanceValid(node) || !IsInstanceValid(home.Parent))
                    return;
                node.Reparent(home.Parent, node.GetParent() != held);
                if (node.GetParent() == home.Parent && wait > 0)
                    node.Transform = exit;
                if (included is not null)
                    PlayIncluded(included, false);
                else
                {
                    Animate(node, "quaternion", home.Local.Basis.GetRotationQuaternion(), 0.4, 0, Tween.TransitionType.Cubic, Tween.EaseType.InOut);
                    Animate(node, "position", home.Local.Origin, 0.4, 0, Tween.TransitionType.Cubic, Tween.EaseType.In);
                }
                homes.Remove(node);
                exitPoses.Remove(node);
            });
            wait += included is null ? Pace(0.42) : Pace(included.GetAnimation(included.GetAnimationList()[0]).Length + 0.05);
            // The leaves go back to their open angle once the item is home, unless the next item needs them down too.
            if (leafPoses.ContainsKey(node))
                After(wait, () =>
                {
                    if (extracted < 0 || !leafPoses.ContainsKey(Item(extracted)!))
                        PoseLeaves(null);
                });
            return wait;
        }

        Vector3 ExitOf(Node3D node) => exits.TryGetValue(node, out var exit) ? exit : node.Basis.Z * 0.3f;

        // The camera distance that frames an item at the centre as the case was framed.
        float ItemRange(Node3D item)
        {
            Aabb? bounds = null;
            foreach (var mesh in FindNodes<MeshInstance3D>(item))
            {
                if (mesh.Mesh is null || !mesh.Visible)
                    continue;
                var box = LocalTransform(item, mesh) * mesh.Mesh.GetAabb();
                bounds = bounds is { } current ? current.Merge(box) : box;
            }
            var size = bounds?.Size ?? modelSize;
            return Math.Max(Math.Max(size.X, size.Y) * 2.6f + size.Z, 0.5f);
        }

        // An included animation runs forwards to open or extract and backwards to close or put away; with reduced
        // motion it jumps to its final state.
        void PlayIncluded(AnimationPlayer player, bool forward)
        {
            string name = player.GetAnimationList()[0];
            if (reduceMotion)
            {
                player.Play(name);
                player.Seek(forward ? player.CurrentAnimationLength : 0, true);
                player.Pause();
            }
            else if (forward)
                player.Play(name);
            else
                player.PlayBackwards(name);
        }

        Tween? Animate(Node3D node, string property, Variant target, double seconds = 0.35, double delay = 0,
            Tween.TransitionType transition = Tween.TransitionType.Cubic, Tween.EaseType ease = Tween.EaseType.Out)
        {
            if (reduceMotion)
            {
                node.Set(property, target);
                return null;
            }
            var tween = node.CreateTween().SetTrans(transition).SetEase(ease);
            if (delay > 0)
                tween.TweenInterval(delay);
            tween.TweenProperty(node, property, target, seconds);
            if (node == turntable)
                motion = tween;
            return tween;
        }

        void After(double seconds, System.Action run)
        {
            if (seconds <= 0)
            {
                run();
                return;
            }
            GetTree().CreateTimer(seconds).Timeout += () =>
            {
                if (_inspection == overlay)
                    run();
            };
        }

        void Play()
        {
            if (playButton.Disabled)
                return;
            if (subject.Play(surface, status, RefreshTexts))
                Close();
        }

        void StepBack()
        {
            if (extracted >= 0)
                Extract(-1);
            else if (open && hinge is not null)
                SetOpen(false);
            else
                Close();
        }

        void Close()
        {
            if (_inspection != overlay)
                return;
            CloseInspection();
            _inspectionHints = null;
            _back = previousBack;
            _viewOptions = previousOptions;
            _inspect = previousInspect;
            _interfaceShortcut = previousShortcut;
            RestoreFocus(opener);
            closed?.Invoke();
        }
    }

    /// <summary>The bumpers or the triggers in the symbols of the controller in use: "LB / RB", "L1 / R1", "L / R"…</summary>
    private static string Shoulders(ControllerSymbols symbols, bool trigger) => (symbols, trigger) switch
    {
        (ControllerSymbols.PlayStation, false) => "L1 / R1",
        (ControllerSymbols.PlayStation, true) => "L2 / R2",
        (ControllerSymbols.Nintendo, false) => "L / R",
        (ControllerSymbols.Nintendo, true) => "ZL / ZR",
        (_, false) => "LB / RB",
        _ => "LT / RT"
    };

    private const long PhysicalModelLimit = 64L * 1024 * 1024;

    /// <summary>Folders searched for <c>&lt;format&gt;.glb</c> or <c>.gltf</c>: the user's data first, then the official models.</summary>
    private IEnumerable<string> PhysicalModelFolders() =>
    [
        Path.Combine(_dataDirectory, "models"),
        Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "models")
    ];

    /// <summary>
    /// Loads the GLB/glTF model of a format when one exists and meets the contract in docs/ARCHITECTURE.md: the pivot of its
    /// template, a node per medium the format holds, and closed outer dimensions within 15% of the real ones. Any
    /// other file is ignored and the procedural model is used.
    /// </summary>
    private (Node3D Model, string Path)? LoadPhysicalModel(PhysicalFormat format, Vector3 size)
    {
        // The model chosen from a community package comes first, then the user's folder and the official one.
        var candidates = new List<string>();
        if (LauncherFeatures.CommunityContent && _database.Packages.Chosen("model:" + format.Key) is { } chosen)
            candidates.Add(chosen);
        candidates.AddRange(PhysicalModelFolders().SelectMany(folder => new[] { ".glb", ".gltf" }.Select(extension => Path.Combine(folder, format.Key + extension))));
        {
            foreach (string path in candidates)
            {
                var file = new FileInfo(path);
                if (!file.Exists)
                    continue;
                if (file.Length is 0 or > PhysicalModelLimit)
                {
                    GD.Print($"Physical model ignored: {file.Name} has an unsupported size.");
                    continue;
                }
                var document = new GltfDocument();
                var state = new GltfState();
                Node? scene = document.AppendFromFile(path, state) == Error.Ok ? document.GenerateScene(state) : null;
                if (scene is Node3D model && PhysicalModelProblem(model, format, size) is not { } problem)
                    return (model, path);
                GD.Print($"Physical model ignored: {file.Name} ({(scene is null ? "unreadable" : PhysicalModelProblem((Node3D)scene, format, size))}).");
                scene?.Free();
            }
        }
        return null;
    }

    private static string? PhysicalModelProblem(Node3D model, PhysicalFormat format, Vector3 size)
    {
        string pivot = format.Template == PhysicalTemplate.CardboardBox ? "BoxFlap" : "CaseHinge";
        if (FindNode<Node3D>(model, pivot) is null)
            return $"missing {pivot}";
        for (int index = 1; index <= format.Capacity; index++)
        {
            if (FindNode<Node3D>(model, $"Medium{index}") is null)
                return $"missing Medium{index}";
        }
        Aabb? bounds = null;
        foreach (var mesh in FindNodes<MeshInstance3D>(model))
        {
            if (mesh.Mesh is null || HasAncestorNamed(mesh, "Medium"))
                continue;
            var box = LocalTransform(model, mesh) * mesh.Mesh.GetAabb();
            bounds = bounds is { } current ? current.Merge(box) : box;
        }
        if (bounds is not { } outer)
            return "no meshes";
        for (int axis = 0; axis < 3; axis++)
        {
            if (Math.Abs(outer.Size[axis] - size[axis]) > size[axis] * 0.15f + 0.01f)
                return "dimensions differ from the format";
        }
        return null;
    }

    private static Transform3D LocalTransform(Node3D root, Node3D node)
    {
        var transform = Transform3D.Identity;
        for (Node? current = node; current is not null && current != root; current = current.GetParent())
        {
            if (current is Node3D spatial)
                transform = spatial.Transform * transform;
        }
        return transform;
    }

    private static bool HasAncestorNamed(Node node, string prefix)
    {
        for (Node? current = node; current is not null; current = current.GetParent())
        {
            if (current.Name.ToString().StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static T? FindNode<T>(Node root, string name) where T : Node =>
        FindNodes<T>(root).FirstOrDefault(node => node.Name == name);

    private static IEnumerable<T> FindNodes<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T match)
                yield return match;
            foreach (var nested in FindNodes<T>(child))
                yield return nested;
        }
    }

    private static StandardMaterial3D PhysicalMaterial(Color color, bool contrast, float roughness)
    {
        var material = new StandardMaterial3D { AlbedoColor = contrast ? new Color(color.Luminance > 0.5f ? Colors.White : Colors.Black, color.A) : color, Roughness = roughness };
        if (color.A < 1)
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        return material;
    }

    private static MeshInstance3D Box(Node3D parent, string name, Vector3 size, Vector3 position, StandardMaterial3D material)
    {
        using var mesh = new BoxMesh { Size = size };
        var instance = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position };
        parent.AddChild(instance);
        return instance;
    }

    private static void Quad(Node3D parent, string name, Texture2D texture, Vector2 size, Vector3 position, Vector3 rotation, bool transparent)
    {
        using var mesh = new QuadMesh { Size = size };
        // Cropped to the surface's proportion, never stretched (R4.2).
        var material = PrintMaterial(texture, transparent, size);
        material.Roughness = 0.55f;
        parent.AddChild(new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position, RotationDegrees = rotation });
    }

    /// <summary>Crops disc artwork to the printable ring: a circle with the centre hole left clear.</summary>
    private static ImageTexture? CircularLabel(Texture2D art)
    {
        using var source = art.GetImage();
        if (source is null || source.IsEmpty())
            return null;
        if (source.IsCompressed())
            source.Decompress();
        source.Convert(Image.Format.Rgba8);
        int side = Math.Min(512, Math.Min(source.GetWidth(), source.GetHeight()));
        using var square = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
        int width = source.GetWidth(), height = source.GetHeight(), crop = Math.Min(width, height);
        square.BlitRect(source, new Rect2I((width - crop) / 2, (height - crop) / 2, crop, crop), Vector2I.Zero);
        if (crop != side)
        {
            using var cropped = Image.CreateEmpty(crop, crop, false, Image.Format.Rgba8);
            cropped.BlitRect(source, new Rect2I((width - crop) / 2, (height - crop) / 2, crop, crop), Vector2I.Zero);
            cropped.Resize(side, side, Image.Interpolation.Bilinear);
            square.BlitRect(cropped, new Rect2I(0, 0, side, side), Vector2I.Zero);
        }
        float radius = side / 2f, hole = radius * 0.13f;
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).Length();
                if (distance > radius || distance < hole)
                    square.SetPixel(x, y, Colors.Transparent);
            }
        }
        return ImageTexture.CreateFromImage(square);
    }
}
