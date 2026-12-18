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
        Func<PhysicalModel, string> Subtitle, string FormatHeading, Func<PhysicalModel, string> FormatText, string InfoHeading, Func<string> InfoText,
        Func<string> TakeOutText, string PlayText, Func<Control, Label, Action, bool> Play, bool PlayNeedsMedium, string ExtraName, string ExtraText,
        Action<Button, Action> Extra, GameEntry? Game = null, bool Open = false, float SpineYaw = 90, bool InsideTakesOut = false,
        Func<int, InspectionSubject?>? Neighbour = null);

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
            T("Objeto físico", "Physical object"), FormatSummary, T("Ficha del juego", "Game record"), InspectionText,
            () => assignment.Format.Media switch
            {
                PhysicalMedia.Disc => T("Sacar disco", "Take out disc"),
                PhysicalMedia.Umd => T("Sacar UMD", "Take out UMD"),
                _ => T("Sacar cartucho", "Take out cartridge")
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
            "InspectionFormatButton", T("Formato físico", "Physical format"), ChooseFormat, Game: game,
            Neighbour: InspectionNeighbours(siblings, siblings?.ToList().FindIndex(item => item.Id == game.Id) ?? -1,
                item => GameInspection(profile, item, refreshStats, siblings)));
        return subject;

        string InspectionText()
        {
            var lines = new List<string>();
            // The player's own sessions come first (instrucción del usuario, 2026-12-18).
            var stats = _database.Sessions.Get(profile.Id, game.Id);
            if (stats.Launches == 0)
                lines.Add(InspectionLine(profile, T("Tus partidas", "Your sessions"), T("Aún no lo has jugado.", "Not played yet.")));
            else
            {
                lines.Add(InspectionLine(profile, T("Tiempo jugado", "Time played"), FormatPlayTime(stats.Observed)));
                lines.Add(InspectionLine(profile, T("Última partida", "Last session"), FormatDate(stats.LastLaunched!.Value)));
                lines.Add(InspectionLine(profile, T("Partidas", "Sessions"), stats.Launches.ToString(System.Globalization.CultureInfo.CurrentCulture)));
            }
            foreach (var (label, value) in new[]
            {
                (T("Año", "Year"), details.ReleaseYear), (T("Desarrollador", "Developer"), details.Developer),
                (T("Editor", "Publisher"), details.Publisher), (T("Género", "Genre"), details.Genre),
                (T("Jugadores", "Players"), details.Players), (T("Región", "Region"), details.Region),
                (T("Descripción", "Description"), details.Description)
            })
            {
                if (value.Length > 0)
                    lines.Add(InspectionLine(profile, label, value));
            }
            return lines.Count == 1 ? lines[0] + "\n\n" + T("Sin metadatos guardados. El reverso queda vacío hasta que los confirmes en la ficha.",
                "No saved metadata. The back stays empty until you confirm it in the details.") : string.Join("\n\n", lines);
        }

        string FormatSummary(PhysicalModel built)
        {
            var format = assignment.Format;
            string origin = assignment.Manual ? T("elegido por ti", "chosen by you") : T("propuesta automática", "automatic proposal");
            string mediaText = format.Media switch
            {
                PhysicalMedia.Disc => T($" · {assignment.MediaCount} disco(s)", $" · {assignment.MediaCount} disc(s)"),
                PhysicalMedia.Cartridge => T(" · cartucho", " · cartridge"),
                PhysicalMedia.Umd => " · UMD",
                _ => ""
            };
            string size = $"{format.Width:0.#} × {format.Height:0.#} × {format.Depth:0.#} mm";
            string classification = format.DimensionSource switch
            {
                DimensionSource.Custom => T("medidas personalizadas", "custom dimensions"),
                DimensionSource.Verified => T("medidas verificadas", "verified dimensions"),
                DimensionSource.Design => T("plantilla virtual", "virtual template"),
                _ => T("medidas aproximadas", "approximate dimensions")
            };
            string reference = format.Source(_language);
            string source = built.File is null ? T("Modelo procedural", "Procedural model") : T($"Modelo 3D: {Path.GetFileName(built.File)}", $"3D model: {Path.GetFileName(built.File)}");
            return $"{format.Name(_language)} ({origin}){mediaText}\n{size} · {classification}\n{T("Fuente", "Source")}: {reference}\n{source}";
        }

        void ChooseFormat(Button formatButton, Action rebuild)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("InspectionFormatDialog", T("Formato físico", "Physical format"), formatButton);
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("La propuesta automática usa la plataforma, el número de discos y el origen del juego. Puedes corregirla aquí.",
                    "The automatic proposal uses the platform, the number of discs and where the game comes from. You can correct it here.")
            });
            var choice = new OptionButton { Name = "InspectionFormatChoice", AccessibilityName = T("Formato", "Format") };
            choice.AddItem(T($"Automático: {assignment.Proposed.Name(_language)}", $"Automatic: {assignment.Proposed.Name(_language)}"));
            foreach (var format in PhysicalFormats.All)
                choice.AddItem(format.Name(_language));
            choice.Select(assignment.Manual ? PhysicalFormats.All.ToList().FindIndex(format => format.Key == assignment.Format.Key) + 1 : 0);
            body.AddChild(choice);
            var custom = new CheckBox { Name = "CustomDimensions", Text = T("Usar medidas personalizadas", "Use custom dimensions"),
                ButtonPressed = assignment.Format.DimensionSource == DimensionSource.Custom };
            body.AddChild(custom);
            var fields = new VBoxContainer { Visible = custom.ButtonPressed };
            body.AddChild(fields);
            var fieldRoute = new List<Control>();
            LineEdit Dimension(string name, string caption, float initial)
            {
                var row = new HBoxContainer();
                fields.AddChild(row);
                row.AddChild(new Label { Text = caption + " (mm)" });
                var field = new LineEdit { Name = name, Text = initial.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                    AccessibilityName = caption, MaxLength = 12, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                row.AddChild(field);
                var keyboard = TextEntry.KeyboardButton(field, () => _language == LauncherLanguage.Spanish);
                row.AddChild(keyboard);
                fieldRoute.Add(field);
                fieldRoute.Add(keyboard);
                return field;
            }
            var width = Dimension("PhysicalWidth", T("Ancho", "Width"), assignment.Format.Width);
            var height = Dimension("PhysicalHeight", T("Alto", "Height"), assignment.Format.Height);
            var depth = Dimension("PhysicalDepth", T("Grosor", "Depth"), assignment.Format.Depth);
            var error = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            fields.AddChild(error);
            void UpdateRoute()
            {
                fields.Visible = custom.ButtonPressed;
                SetFocusCycle([choice, custom, .. (custom.ButtonPressed ? fieldRoute : []), apply, cancel]);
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
                dialog.Hide();
                rebuild();
            };
            UpdateRoute();
            OpenPreferencesDialog(dialog, new Vector2I(680, 520), choice);
        }
    }

    /// <summary>A line of the information panel: its label over its value, or on one line in high contrast.</summary>
    private static string InspectionLine(LauncherProfile profile, string label, string value) => profile.Settings.Display.HighContrast
        ? $"[b]{label}[/b]  {value.Replace("[", "[lb]")}"
        : $"[color=#8f9bab]{label}[/color]\n{value.Replace("[", "[lb]")}";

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
        var stage = new Control { Name = "InspectionStage", MouseFilter = MouseFilterEnum.Ignore };
        overlay.AddChild(stage);
        var backdrop = new UniversalBackdrop();
        stage.AddChild(backdrop);
        backdrop.FadeTo(true, enter != 0 ? 0 : UniversalMotion.Scaled(UniversalMotion.WindowOpen, reduceMotion), contrast);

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
        var camera = new Camera3D { Name = "InspectionCamera", Fov = 30, Current = true, RotationDegrees = new Vector3(-CameraTilt, 0, 0) };
        scene.AddChild(camera);
        // A fixed studio light: a soft key with shadows, a fill from the other side and a rim from behind.
        scene.AddChild(new DirectionalLight3D
        {
            Name = "KeyLight", RotationDegrees = new Vector3(-42, -32, 0), LightEnergy = 1.15f, ShadowEnabled = true, ShadowBlur = 2.5f,
            LightAngularDistance = 2.5f
        });
        scene.AddChild(new DirectionalLight3D { Name = "FillLight", RotationDegrees = new Vector3(-12, 140, 0), LightEnergy = 0.38f, LightColor = new Color("dfe8ff") });
        scene.AddChild(new DirectionalLight3D { Name = "RimLight", RotationDegrees = new Vector3(-28, 195, 0), LightEnergy = 0.55f, LightColor = new Color("fff3e2") });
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

        // The title stays in view; the rest of the information lives in a panel that folds away.
        var titleCard = new VBoxContainer { Name = "InspectionTitle", MouseFilter = MouseFilterEnum.Ignore };
        titleCard.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        titleCard.Position = new Vector2(36, 28);
        stage.AddChild(titleCard);
        var heading = new Label { Text = subject.Title, MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        var subtitle = new Label { Name = "InspectionSubtitle", MouseFilter = MouseFilterEnum.Ignore };
        subtitle.AddThemeColorOverride("font_color", contrast ? Colors.White : new Color("b4bcc8"));
        foreach (var label in new[] { heading, subtitle })
        {
            label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.6f));
            label.AddThemeConstantOverride("shadow_offset_y", 1);
            titleCard.AddChild(label);
        }
        var status = AddLaunchStatus(titleCard);

        var panel = new PanelContainer
        {
            Name = "InspectionPanel", AnchorLeft = 0.70f, AnchorRight = 1, AnchorTop = 0, AnchorBottom = 1,
            OffsetLeft = 0, OffsetRight = -28, OffsetTop = 28, OffsetBottom = -150
        };
        using (var panelStyle = new StyleBoxFlat
        {
            BgColor = contrast ? Colors.Black : new Color(0.06f, 0.07f, 0.09f, 0.78f),
            BorderColor = contrast ? Colors.White : new Color(1, 1, 1, 0.08f),
            ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 18, ContentMarginBottom = 18
        })
        {
            panelStyle.SetBorderWidthAll(1);
            panelStyle.SetCornerRadiusAll(16);
            panel.AddThemeStyleboxOverride("panel", panelStyle);
        }
        stage.AddChild(panel);
        // Information scrolls; the actions stay visible at the bottom at any text size.
        var scroll = new ScrollContainer
        {
            Name = "InspectionDetails", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FocusMode = FocusModeEnum.None
        };
        panel.AddChild(scroll);
        var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(side);
        // Two sections, each under a small heading: the physical object, then the game's record.
        Label Heading(string name, string text)
        {
            var heading = new Label { Name = name, Text = text.ToUpperInvariant() };
            heading.AddThemeColorOverride("font_color", contrast ? Colors.White : new Color("8f9bab"));
            heading.AddThemeFontSizeOverride("font_size", 13);
            side.AddChild(heading);
            return heading;
        }
        Heading("InspectionFormatHeading", subject.FormatHeading);
        var formatLabel = new Label { Name = "InspectionFormat", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        formatLabel.AddThemeColorOverride("font_color", contrast ? Colors.White : new Color("dfe5ee"));
        formatLabel.AddThemeConstantOverride("line_spacing", 4);
        side.AddChild(formatLabel);
        using (var rule = new StyleBoxLine { Color = contrast ? Colors.White : new Color(1, 1, 1, 0.1f), Thickness = 1 })
        {
            var separator = new HSeparator();
            separator.AddThemeStyleboxOverride("separator", rule);
            separator.AddThemeConstantOverride("separation", 14);
            side.AddChild(separator);
        }
        Heading("InspectionInfoHeading", subject.InfoHeading);
        var info = new RichTextLabel
        {
            Name = "InspectionInfo", FitContent = true, ScrollActive = false, SelectionEnabled = false, FocusMode = FocusModeEnum.None,
            BbcodeEnabled = true
        };
        info.AddThemeColorOverride("default_color", contrast ? Colors.White : new Color("d4dbe5"));
        info.AddThemeConstantOverride("line_separation", 6);
        side.AddChild(info);

        var bar = new HFlowContainer { Name = "InspectionActions", Alignment = FlowContainer.AlignmentMode.Center };
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        bar.OffsetLeft = 36;
        bar.OffsetRight = -36;
        bar.OffsetBottom = -64;
        bar.GrowVertical = GrowDirection.Begin;
        bar.AddThemeConstantOverride("h_separation", 10);
        bar.AddThemeConstantOverride("v_separation", 10);
        stage.AddChild(bar);
        // The actions are rounded chips on frosted glass, like the rest of the redesigned interface: a quiet normal state,
        // a lighter hover and an outlined focus that reads from the sofa.
        var chipStyles = new Dictionary<string, StyleBoxFlat>();
        foreach (var (state, fill, border, width) in new (string, Color, Color, int)[]
        {
            ("normal", new Color(0.1f, 0.11f, 0.14f, 0.72f), new Color(1, 1, 1, 0.1f), 1),
            ("hover", new Color(0.18f, 0.2f, 0.25f, 0.85f), new Color(1, 1, 1, 0.2f), 1),
            ("pressed", new Color(0.24f, 0.27f, 0.33f, 0.92f), new Color(1, 1, 1, 0.28f), 1),
            ("focus", new Color(0, 0, 0, 0), new Color(0.92f, 0.95f, 1f, 0.95f), 2),
            ("disabled", new Color(0.08f, 0.09f, 0.11f, 0.5f), new Color(1, 1, 1, 0.05f), 1)
        })
        {
            var chip = new StyleBoxFlat
            {
                BgColor = contrast ? (state == "focus" ? new Color(0, 0, 0, 0) : Colors.Black) : fill,
                BorderColor = contrast ? Colors.White : border, ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 10, ContentMarginBottom = 10,
                AntiAliasing = true
            };
            chip.SetBorderWidthAll(contrast && state == "focus" ? 3 : width);
            chip.SetCornerRadiusAll(22);
            if (state == "focus")
                chip.ExpandMarginLeft = chip.ExpandMarginRight = chip.ExpandMarginTop = chip.ExpandMarginBottom = 3;
            chipStyles[state] = chip;
        }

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
        Button viewButton = null!, openButton = null!, formatButton = null!, mediaButton = null!, playButton = null!, infoButton = null!, manualButton = null!;
        Button Action(string name, string text, System.Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            foreach (var (state, chip) in chipStyles)
                button.AddThemeStyleboxOverride(state, chip);
            button.AddThemeColorOverride("font_color", contrast ? Colors.White : new Color("e6ebf2"));
            button.AddThemeColorOverride("font_hover_color", Colors.White);
            button.AddThemeColorOverride("font_focus_color", Colors.White);
            button.AddThemeColorOverride("font_pressed_color", Colors.White);
            button.AddThemeColorOverride("font_disabled_color", contrast ? new Color(1, 1, 1, 0.6f) : new Color(0.8f, 0.84f, 0.9f, 0.38f));
            button.Pressed += pressed;
            bar.AddChild(button);
            return button;
        }
        openButton = Action("InspectionOpen", "", () => Advance(fromButton: true));
        mediaButton = Action("InspectionMedia", "", NextMedium);
        playButton = Action("InspectionPlay", subject.PlayText, Play);
        manualButton = Action("InspectionManual", T("Leer manual", "Read manual"), () => ShowManual(profile.Id, game!, manualButton));
        manualButton.Visible = game is not null && HasManual(game);
        viewButton = Action("InspectionViewPreset", "", () => SetView((InspectionView)(((int)view + 1) % 4)));
        infoButton = Action("InspectionInfoToggle", "", () => ShowInfo(!panel.Visible));
        formatButton = Action(subject.ExtraName, subject.ExtraText, () => subject.Extra(formatButton, () =>
        {
            Build();
            SetView(InspectionView.Front);
        }));
        // Through the collection without closing (instrucción del usuario, 2026-12-18).
        var previousButton = Action("InspectionPrevious", T("Anterior", "Previous"), () => Step(-1));
        var nextButton = Action("InspectionNext", T("Siguiente", "Next"), () => Step(1));
        previousButton.Visible = nextButton.Visible = subject.Neighbour is not null;
        var closeButton = Action("InspectionClose", T("Volver", "Back"), Close);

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
        Button FirstAction() => bar.GetChildren().OfType<Button>().FirstOrDefault(button => button.Visible && !button.Disabled) ?? closeButton;
        _viewOptions = _ =>
        {
            if (surface.HasFocus())
                FirstAction().GrabFocus();
            else
                surface.GrabFocus();
        };
        surface.GuiInput += OnInput;
        var tree = GetTree();
        tree.ProcessFrame += Stick;
        overlay.TreeExiting += () => tree.ProcessFrame -= Stick;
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
            var fade = new Gradient { Offsets = [0, 0.55f, 1], Colors = [new Color(1, 1, 1, 0.9f), new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0)] };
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
                        AlbedoColor = contrast ? new Color(0.12f, 0.12f, 0.12f) : new Color("12151b"), AlbedoTexture = fadeTexture,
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
            // With the panel open the object is centred in the space left of it.
            surface.AnchorRight = shown ? panel.AnchorLeft : 1;
            surface.OffsetRight = 0;
            infoButton.Text = shown ? T("Ocultar información", "Hide information") : T("Mostrar información", "Show information");
        }

        void RefreshTexts()
        {
            subtitle.Text = subject.Subtitle(built);
            formatLabel.Text = subject.FormatText(built);
            info.Text = subject.InfoText();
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
            viewButton.Text = T($"Vista: {ViewName(view)}", $"View: {ViewName(view)}");
            bool hasMedia = media.Count > 0;
            openButton.Visible = hinge is not null;
            openButton.Text = open ? T("Cerrar caja", "Close case") : T("Abrir caja", "Open case");
            mediaButton.Visible = (hasMedia || manualNode is not null) && open;
            int next = NextItem();
            mediaButton.Text = next < 0 ? T("Guardar", "Put back")
                : next == media.Count ? T("Sacar manual", "Take out manual")
                : extracted >= 0 ? T($"Siguiente disco ({next + 1} de {media.Count})", $"Next disc ({next + 1} of {media.Count})")
                : subject.TakeOutText();
            // Physical media launch from the disc or cartridge taken out of the case; digital templates launch directly.
            playButton.Disabled = subject.PlayNeedsMedium && hasMedia && (extracted < 0 || extracted >= media.Count);
            ConnectBar();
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
            var buttons = bar.GetChildren().OfType<Button>().Where(button => button.Visible).ToArray();
            for (int index = 0; index < buttons.Length; index++)
            {
                var button = buttons[index];
                button.FocusNeighborLeft = button.GetPathTo(buttons[Math.Max(0, index - 1)]);
                button.FocusNeighborRight = button.GetPathTo(buttons[Math.Min(buttons.Length - 1, index + 1)]);
                button.FocusPrevious = button.GetPathTo(index == 0 ? surface : buttons[index - 1]);
                button.FocusNext = button.GetPathTo(index == buttons.Length - 1 ? surface : buttons[index + 1]);
                button.FocusNeighborTop = button.GetPathTo(surface);
                button.FocusNeighborBottom = button.GetPathTo(button);
            }
            surface.FocusNext = surface.GetPathTo(buttons[0]);
            surface.FocusPrevious = surface.GetPathTo(buttons[^1]);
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
                hints.Add(new(controller ? T("Stick der.", "R stick") : T("Flechas", "Arrows"),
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
                hints.Add(new(confirm, T("Seleccionar", "Select"), null));
            hints.Add(new(back, backText, StepBack));
            hints.Add(new(HintKey(ShortcutAction.ViewOptions), surface.HasFocus() ? T("Acciones", "Actions") : T("Objeto", "Object"),
                () => _viewOptions?.Invoke(GetViewport().GuiGetFocusOwner())));
            return hints;
        }

        void OnInput(InputEvent input)
        {
            bool handled = true;
            // The controller never carries the spin of a mouse drag.
            if (input is InputEventJoypadButton or InputEventJoypadMotion)
                inertia = Vector2.Zero;
            // The repeats of a held left stick do not turn it either.
            if (_directionFromStick && LauncherInput.IsRepeat(input))
            {
                surface.AcceptEvent();
                return;
            }
            // The left stick does not turn the object: down goes to the actions under it (instrucción del usuario,
            // 2026-12-18). The D-pad, the arrows and the right stick turn it.
            if (input is InputEventJoypadMotion && (input.IsActionPressed("ui_left", true, true) || input.IsActionPressed("ui_right", true, true)
                || input.IsActionPressed("ui_up", true, true) || input.IsActionPressed("ui_down", true, true)))
            {
                if (input.IsActionPressed("ui_down", false, true))
                    FirstAction().GrabFocus();
                surface.AcceptEvent();
                return;
            }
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
            // The shoulders go through the collection; the inspect button (V on the keyboard) goes through the views.
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.E })
                Step(1);
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q })
                Step(-1);
            else if (input is InputEventJoypadButton { Pressed: true } && input.IsActionPressed(LauncherInput.ActionName(ShortcutAction.Inspect), false, true)
                     || input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.V })
                SetView((InspectionView)(((int)view + 1) % 4));
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Equal or Key.KpAdd or Key.Pageup })
                Zoom(0.88f);
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract or Key.Pagedown })
                Zoom(1 / 0.88f);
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
            else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.I })
                ShowInfo(!panel.Visible);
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
            float delta = (float)GetProcessDeltaTime();
            if (inertia != Vector2.Zero && !Input.IsMouseButtonPressed(MouseButton.Left))
            {
                Turn(inertia.X * delta, inertia.Y * delta);
                inertia *= Mathf.Exp(-3.5f * delta);
                if (inertia.Length() < 4)
                    inertia = Vector2.Zero;
            }
            if (!surface.HasFocus() || ControllerHeldBack)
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
                var offset = (point - surface.Size / 2) / (surface.Size.Y / 2);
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
            viewButton.Text = T($"Vista: {ViewName(target)}", $"View: {ViewName(target)}");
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
