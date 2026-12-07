using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Shared 3D inspection: one viewer for the details screen and the three interfaces. The model is built
/// procedurally from the physical format contract (docs/MODELS_3D.md): one unit is 100 mm, the origin is the centre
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
        RemoveChild(overlay);
        overlay.QueueFree();
    }

    private void ShowInspection(LauncherProfile profile, GameEntry game, Control? opener, Action? refreshStats = null, Action? closed = null)
    {
        CloseInspection();
        var previousBack = _back;
        var previousOptions = _viewOptions;
        var previousInspect = _inspect;
        bool previousShortcut = _interfaceShortcut;
        bool reduceMotion = profile.Settings.Display.ReduceMotion;
        var assignment = _database.PhysicalFormats.Assign(game);
        var details = _database.Metadata.GetDetails(game.Id);

        var overlay = new PanelContainer { Name = "GameInspection", MouseFilter = MouseFilterEnum.Stop };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        using (var backdrop = new StyleBoxFlat { BgColor = profile.Settings.Display.HighContrast ? Colors.Black : new Color("101217") })
            overlay.AddThemeStyleboxOverride("panel", backdrop);
        _inspection = overlay;
        AddChild(overlay);
        RefreshFormSize();
        var columns = new HBoxContainer();
        overlay.AddChild(columns);
        var surface = new SubViewportContainer
        {
            Name = "InspectionView", Stretch = true, MouseTarget = true, ClipContents = true, FocusMode = FocusModeEnum.All,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.4f,
            AccessibilityName = T($"Inspección 3D de {game.Title}", $"3D inspection of {game.Title}")
        };
        columns.AddChild(surface);
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        surface.AddChild(viewport);
        var scene = new Node3D { Name = "InspectionScene" };
        viewport.AddChild(scene);
        var camera = new Camera3D { Name = "InspectionCamera", Fov = 32, Current = true };
        scene.AddChild(camera);
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -28, 0), LightEnergy = 1.1f, ShadowEnabled = true });
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, 150, 0), LightEnergy = 0.35f });
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("15181d"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.55f
        })
            environment.Environment = settings;
        scene.AddChild(environment);
        var turntable = new Node3D { Name = "InspectionTurntable" };
        scene.AddChild(turntable);

        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(column);
        // Information scrolls; the actions stay visible at the bottom at any text size.
        var scroll = new ScrollContainer
        {
            Name = "InspectionDetails", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None
        };
        column.AddChild(scroll);
        var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(side);
        var heading = new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        side.AddChild(heading);
        var formatLabel = new Label { Name = "InspectionFormat", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        side.AddChild(formatLabel);
        var info = new RichTextLabel
        {
            Name = "InspectionInfo", FitContent = true, ScrollActive = false, SelectionEnabled = false, FocusMode = FocusModeEnum.None
        };
        side.AddChild(info);
        side.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T($"Cruceta o stick: girar · Gatillos o rueda: acercar · Hombros: vistas · Confirmar: abrir, sacar y jugar · {ToolbarShortcut()}: acciones · Atrás: retroceder",
                $"D-pad or stick: rotate · Triggers or wheel: zoom · Bumpers: views · Confirm: open, take out and play · {ToolbarShortcut()}: actions · Back: step back")
        });
        var status = AddLaunchStatus(side);
        var bar = new HFlowContainer { Name = "InspectionActions" };
        column.AddChild(bar);
        Node3D model = null!;
        Node3D? hinge = null;
        float hingeOpen = 0;
        Vector3 hingeAxis = Vector3.Up;
        var media = new List<(Node3D Node, Vector3 Home)>();
        Vector3 mediaOut = Vector3.Zero, openShift = Vector3.Zero;
        string? modelFile = null;
        // Animations included in a GLB/glTF model: Open for the lid and Medium<N>Extract for each medium.
        AnimationPlayer? openAnimation = null;
        var mediumAnimations = new Dictionary<Node3D, AnimationPlayer>();
        bool open = false;
        int extracted = -1;
        var view = InspectionView.Front;
        float yaw = 0, pitch = 0, zoom = 1, distance = 3;
        Tween? motion = null;
        Button openButton = null!, formatButton = null!, mediaButton = null!, playButton = null!;
        Button Action(string name, string text, System.Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            bar.AddChild(button);
            return button;
        }
        openButton = Action("InspectionOpen", "", () => Advance(fromButton: true));
        mediaButton = Action("InspectionMedia", "", NextMedium);
        playButton = Action("InspectionPlay", T("Jugar", "Play"), Play);
        Button manualButton = null!;
        manualButton = Action("InspectionManual", T("Leer manual", "Read manual"), () => ShowManual(profile.Id, game, manualButton));
        manualButton.Visible = HasManual(game);
        var viewButton = Action("InspectionViewPreset", T("Cambiar vista", "Change view"), () => SetView((InspectionView)(((int)view + 1) % 4)));
        formatButton = Action("InspectionFormatButton", T("Formato físico", "Physical format"), ChooseFormat);
        var closeButton = Action("InspectionClose", T("Volver", "Back"), Close);

        Build();
        SetView(InspectionView.Front);

        _back = StepBack;
        _inspect = null;
        _interfaceShortcut = false;
        _viewOptions = _ =>
        {
            if (surface.HasFocus())
                (bar.GetChildren().OfType<Button>().FirstOrDefault(button => button.Visible && !button.Disabled) ?? closeButton).GrabFocus();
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
            foreach (var node in turntable.GetChildren())
            {
                turntable.RemoveChild(node);
                node.QueueFree();
            }
            media.Clear();
            hinge = null;
            openAnimation = null;
            mediumAnimations.Clear();
            openShift = Vector3.Zero;
            open = false;
            extracted = -1;
            model = new Node3D { Name = "InspectionModel" };
            turntable.AddChild(model);
            var format = assignment.Format;
            var size = new Vector3(format.Width, format.Height, format.Depth) * Millimetre;
            distance = Math.Max(size.X, size.Y) * 2.6f + size.Z;
            bool contrast = profile.Settings.Display.HighContrast;
            modelFile = null;
            if (format.Template is PhysicalTemplate.HingedCase or PhysicalTemplate.CardboardBox && LoadPhysicalModel(format, size) is var (loaded, path))
            {
                UseModel(loaded, format, size, contrast);
                modelFile = path;
            }
            else switch (format.Template)
            {
                case PhysicalTemplate.HingedCase:
                case PhysicalTemplate.VirtualCase:
                    BuildCase(format, size, contrast);
                    break;
                case PhysicalTemplate.CardboardBox:
                    BuildCardboard(format, size, contrast);
                    break;
                default:
                    BuildCard(size, contrast);
                    break;
            }
            formatLabel.Text = FormatSummary();
            info.Text = InspectionText();
            RefreshActions();
        }

        void BuildCase(PhysicalFormat format, Vector3 size, bool contrast)
        {
            bool jewel = format.Key.StartsWith("cd-jewel", StringComparison.Ordinal) || format.Key == "ps1-pal";
            bool virtualCase = format.Template == PhysicalTemplate.VirtualCase;
            var shell = PhysicalMaterial(virtualCase ? new Color("27486b") : jewel ? new Color(0.85f, 0.9f, 0.95f, 0.35f) : format.Key switch
            {
                "switch-case" => new Color("c8202a"),
                "3ds-case" => new Color("e8e8e6"),
                "steelbook" or "switch-steelbook" => new Color("a6abb3"),
                "bluray-game" or "ps3-case" => new Color("1f4fa8"),
                "gamecube-case" => new Color("1d1d1f"),
                _ => new Color("16171a")
            }, contrast, jewel ? 0.08f : 0.45f);
            if (format.Key is "steelbook" or "switch-steelbook") shell.Metallic = 0.85f;
            float half = size.Z / 2;
            var back = Box(model, "CaseBack", new Vector3(size.X, size.Y, half), new Vector3(0, 0, -half / 2), shell);
            Face(model, "BackCover", ResourceKind.BackCover, new Vector2(size.X, size.Y), new Vector3(0, 0, -half - 0.002f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.002f, 0, 0), new Vector3(0, -90, 0));
            if (virtualCase && FindArt(ResourceKind.BackCover) is null)
                BackText(model, size, new Vector3(0, 0, -half - 0.004f));
            _ = back;

            hinge = new Node3D { Name = "CaseHinge", Position = new Vector3(-size.X / 2, 0, 0) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Up;
            hingeOpen = -165;
            Box(hinge, "CaseCover", new Vector3(size.X, size.Y, half), new Vector3(size.X / 2, 0, half / 2), shell);
            Face(hinge, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(size.X / 2, 0, half + 0.002f), Vector3.Zero);
            Face(hinge, "Interior", ResourceKind.Interior, new Vector2(size.X * 0.94f, size.Y * 0.94f), new Vector3(size.X / 2, 0, -0.002f), new Vector3(0, 180, 0));

            int count = assignment.MediaCount;
            for (int index = 0; index < count; index++)
            {
                float step = count == 1 ? 0 : (index - (count - 1) / 2f) * Math.Min(0.16f, size.X * 0.5f / count);
                var rest = new Vector3(step, -step * 0.4f, 0.006f + index * (format.MediaDepth * Millimetre + 0.004f));
                AddMedium(format, index, rest, contrast);
            }
            // Opened, the case is centred with both halves in view and a disc comes forward towards the camera.
            openShift = new Vector3(size.X / 2, 0, 0);
            mediaOut = new Vector3(-size.X * 0.1f, 0, half + 0.55f);
        }

        // A GLB/glTF model that met the contract: its surfaces take the game's artwork or hide, and its pivots animate.
        void UseModel(Node3D loaded, PhysicalFormat format, Vector3 size, bool contrast)
        {
            model.AddChild(loaded);
            hinge = FindNode<Node3D>(loaded, "CaseHinge") ?? FindNode<Node3D>(loaded, "BoxFlap");
            bool flap = hinge?.Name == "BoxFlap";
            hingeAxis = flap ? Vector3.Right : Vector3.Up;
            hingeOpen = flap ? -115 : -165;
            foreach (var kind in new[] { ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine, ResourceKind.Interior })
            {
                if (FindNode<MeshInstance3D>(loaded, kind.ToString()) is not { } surface)
                    continue;
                var art = FindArt(kind);
                surface.Visible = art is not null;
                if (art is not null)
                    surface.MaterialOverride = new StandardMaterial3D { AlbedoTexture = art, Roughness = 0.55f };
            }
            // Each animation of the file gets its own player, so opening and extracting can run independently.
            var included = FindNodes<AnimationPlayer>(loaded).FirstOrDefault();
            included?.Stop();
            AnimationPlayer? FileAnimation(string name)
            {
                if (included is null || !included.HasAnimation(name) || included.GetParent() is not { } parent)
                    return null;
                var library = new AnimationLibrary();
                library.AddAnimation(name, included.GetAnimation(name));
                var player = new AnimationPlayer { Name = name + "Animation", RootNode = included.RootNode };
                parent.AddChild(player);
                player.AddAnimationLibrary("", library);
                return player;
            }
            openAnimation = FileAnimation("Open");
            var discArt = FindArt(ResourceKind.Disc);
            for (int index = 1; FindNode<Node3D>(loaded, $"Medium{index}") is { } medium; index++)
            {
                medium.Visible = index <= assignment.MediaCount;
                if (!medium.Visible)
                    continue;
                foreach (var label in new[] { "DiscLabel", "CartridgeLabel" })
                {
                    if (FindNode<MeshInstance3D>(medium, label) is not { } surface)
                        continue;
                    var art = discArt is null ? null : label == "DiscLabel" ? CircularLabel(discArt) : discArt;
                    surface.Visible = art is not null;
                    if (art is not null)
                        surface.MaterialOverride = new StandardMaterial3D
                        {
                            AlbedoTexture = art, Roughness = 0.55f, Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor
                        };
                }
                media.Add((medium, medium.Position));
                if (FileAnimation($"Medium{index}Extract") is { } extract)
                    mediumAnimations[medium] = extract;
            }
            openShift = flap ? Vector3.Zero : new Vector3(size.X / 2, 0, 0);
            mediaOut = flap ? new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f) : new Vector3(-size.X * 0.1f, 0, size.Z / 2 + 0.55f);
            _ = contrast;
        }

        void BuildCardboard(PhysicalFormat format, Vector3 size, bool contrast)
        {
            var card = PhysicalMaterial(new Color("d9d2c3"), contrast, 0.85f);
            Box(model, "BoxBody", new Vector3(size.X, size.Y - 0.01f, size.Z), new Vector3(0, -0.005f, 0), card);
            Face(model, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(0, 0, size.Z / 2 + 0.002f), Vector3.Zero);
            Face(model, "BackCover", ResourceKind.BackCover, new Vector2(size.X, size.Y), new Vector3(0, 0, -size.Z / 2 - 0.002f), new Vector3(0, 180, 0));
            Face(model, "Spine", ResourceKind.Spine, new Vector2(size.Z, size.Y), new Vector3(-size.X / 2 - 0.002f, 0, 0), new Vector3(0, -90, 0));
            // The top flap turns on the back edge to show the cartridge standing inside.
            hinge = new Node3D { Name = "BoxFlap", Position = new Vector3(0, size.Y / 2, -size.Z / 2) };
            model.AddChild(hinge);
            hingeAxis = Vector3.Right;
            hingeOpen = -115;
            Box(hinge, "BoxLid", new Vector3(size.X, 0.01f, size.Z), new Vector3(0, 0, size.Z / 2), card);
            for (int index = 0; index < assignment.MediaCount; index++)
                AddMedium(format, index, new Vector3(0, size.Y / 2 - format.MediaHeight * Millimetre / 2 - 0.02f, 0), contrast);
            openShift = Vector3.Zero;
            mediaOut = new Vector3(0, size.Y / 2 + format.MediaHeight * Millimetre * 0.7f, 0.2f);
        }

        void BuildCard(Vector3 size, bool contrast)
        {
            var paper = PhysicalMaterial(new Color("f2f0ea"), contrast, 0.7f);
            Box(model, "CardBody", size, Vector3.Zero, paper);
            Face(model, "FrontCover", ResourceKind.FrontCover, new Vector2(size.X, size.Y), new Vector3(0, 0, size.Z / 2 + 0.002f), Vector3.Zero);
            BackText(model, size, new Vector3(0, 0, -size.Z / 2 - 0.002f));
        }

        void AddMedium(PhysicalFormat format, int index, Vector3 rest, bool contrast)
        {
            var holder = new Node3D { Name = $"Medium{index + 1}", Position = rest };
            model.AddChild(holder);
            var art = FindArt(ResourceKind.Disc);
            if (format.Media == PhysicalMedia.Disc)
            {
                float radius = format.MediaWidth * Millimetre / 2;
                using var disc = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = format.MediaDepth * Millimetre, RadialSegments = 64 };
                using var silver = new StandardMaterial3D { AlbedoColor = contrast ? Colors.White : new Color("c9cdd3"), Metallic = 0.9f, Roughness = 0.18f };
                holder.AddChild(new MeshInstance3D { Name = "Disc", Mesh = disc, MaterialOverride = silver, RotationDegrees = new Vector3(90, 0, 0) });
                if (art is not null && CircularLabel(art) is { } label)
                    Quad(holder, "DiscLabel", label, new Vector2(radius * 2, radius * 2), new Vector3(0, 0, format.MediaDepth * Millimetre / 2 + 0.001f), Vector3.Zero, true);
            }
            else
            {
                var size = new Vector3(format.MediaWidth, format.MediaHeight, format.MediaDepth) * Millimetre;
                Box(holder, "Cartridge", size, Vector3.Zero, PhysicalMaterial(new Color("3a3c42"), contrast, 0.5f));
                if (art is not null)
                    Quad(holder, "CartridgeLabel", art, new Vector2(size.X * 0.82f, size.Y * 0.62f), new Vector3(0, size.Y * 0.1f, size.Z / 2 + 0.001f), Vector3.Zero, false);
            }
            media.Add((holder, rest));
        }

        void BackText(Node3D parent, Vector3 size, Vector3 position)
        {
            const float pixel = 0.0011f;
            var text = new Label3D
            {
                Name = "BackMetadata", Text = BackSummary(), PixelSize = pixel, FontSize = 30, OutlineSize = 0, Modulate = Colors.Black,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, Width = size.X * 0.86f / pixel, VerticalAlignment = VerticalAlignment.Top,
                // Left-aligned text grows along the label's +X, which faces the model's -X once turned to the back.
                HorizontalAlignment = HorizontalAlignment.Left, Position = position + new Vector3(size.X * 0.43f, size.Y * 0.44f, 0),
                RotationDegrees = new Vector3(0, 180, 0), DoubleSided = false, Shaded = false
            };
            parent.AddChild(text);
            parent.AddChild(new Label3D
            {
                Name = "DecorativeCode", PixelSize = pixel, FontSize = 30, Modulate = Colors.Black, OutlineSize = 0, DoubleSided = false,
                Text = T("Código decorativo, no canjeable", "Decorative code, not redeemable") + "\n" + PhysicalFormats.DecorativeCode(game.Id),
                Position = position + new Vector3(0, -size.Y * 0.4f, 0), RotationDegrees = new Vector3(0, 180, 0), Shaded = false
            });
        }

        string BackSummary()
        {
            var lines = new List<string> { game.Title };
            string credits = string.Join(" · ", new[] { details.ReleaseYear, details.Developer, details.Publisher }.Where(value => value.Length > 0));
            if (credits.Length > 0)
                lines.Add(credits);
            if (details.Genre.Length > 0)
                lines.Add(details.Genre);
            if (details.Players.Length > 0)
                lines.Add(T("Jugadores: ", "Players: ") + details.Players);
            if (details.Description.Length > 0)
                lines.Add(details.Description.Length > 420 ? details.Description[..417].TrimEnd() + "…" : details.Description);
            return string.Join("\n\n", lines);
        }

        string InspectionText()
        {
            var lines = new List<string>();
            foreach (var (label, value) in new[]
            {
                (T("Año", "Year"), details.ReleaseYear), (T("Desarrollador", "Developer"), details.Developer),
                (T("Editor", "Publisher"), details.Publisher), (T("Género", "Genre"), details.Genre),
                (T("Jugadores", "Players"), details.Players), (T("Región", "Region"), details.Region),
                (T("Descripción", "Description"), details.Description)
            })
            {
                if (value.Length > 0)
                    lines.Add($"{label}: {value}");
            }
            return lines.Count == 0 ? T("Sin metadatos guardados. El reverso queda vacío hasta que los confirmes en la ficha.",
                "No saved metadata. The back stays empty until you confirm it in the details.") : string.Join("\n", lines);
        }

        string FormatSummary()
        {
            var format = assignment.Format;
            string origin = assignment.Manual ? T("elegido por ti", "chosen by you") : T("propuesta automática", "automatic proposal");
            string mediaText = format.Media switch
            {
                PhysicalMedia.Disc => T($" · {assignment.MediaCount} disco(s)", $" · {assignment.MediaCount} disc(s)"),
                PhysicalMedia.Cartridge => T(" · cartucho", " · cartridge"),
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
            string source = modelFile is null ? T("Modelo procedural", "Procedural model") : T($"Modelo 3D: {Path.GetFileName(modelFile)}", $"3D model: {Path.GetFileName(modelFile)}");
            return $"{format.Name(_language)} ({origin}){mediaText}\n{size} · {classification}\n{T("Fuente", "Source")}: {reference}\n{source}";
        }

        Texture2D? FindArt(ResourceKind kind) =>
            profile.Settings.Resources.Allows(LauncherInterface.Shelf, kind) || profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)
                ? LoadPresentationArt(game.Id, kind) : null;

        // Surfaces without artwork stay empty, as the physical object would without its insert.
        void Face(Node3D parent, string name, ResourceKind kind, Vector2 faceSize, Vector3 position, Vector3 rotation)
        {
            if (FindArt(kind) is { } texture)
                Quad(parent, name, texture, faceSize, position, rotation, false);
        }

        void RefreshActions()
        {
            var format = assignment.Format;
            bool hasMedia = media.Count > 0;
            bool canOpen = hinge is not null;
            openButton.Visible = canOpen;
            openButton.Text = open ? T("Cerrar caja", "Close case") : T("Abrir caja", "Open case");
            mediaButton.Visible = hasMedia && open;
            mediaButton.Text = extracted < 0
                ? (format.Media == PhysicalMedia.Disc ? T("Sacar disco", "Take out disc") : T("Sacar cartucho", "Take out cartridge"))
                : extracted + 1 < media.Count ? T($"Siguiente disco ({extracted + 2} de {media.Count})", $"Next disc ({extracted + 2} of {media.Count})")
                : T("Guardar", "Put back");
            // Physical media launch from the disc or cartridge taken out of the case; digital templates launch directly.
            playButton.Disabled = hasMedia && extracted < 0;
            ConnectBar();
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
        }

        void OnInput(InputEvent input)
        {
            bool handled = true;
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
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder })
                SetView((InspectionView)(((int)view + 1) % 4));
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder })
                SetView((InspectionView)(((int)view + 3) % 4));
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Equal or Key.KpAdd or Key.Pageup }
                     or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp })
                Zoom(0.88f);
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract or Key.Pagedown }
                     or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown })
                Zoom(1 / 0.88f);
            else if (input is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag)
                Turn(drag.Relative.X * 0.4f, drag.Relative.Y * 0.4f);
            else
                handled = false;
            if (handled)
                surface.AcceptEvent();
        }

        // The right stick rotates continuously, as the controls proposal asks.
        void Stick()
        {
            if (!surface.HasFocus())
                return;
            float delta = (float)GetProcessDeltaTime();
            foreach (int device in Input.GetConnectedJoypads())
            {
                float x = Input.GetJoyAxis(device, JoyAxis.RightX), y = Input.GetJoyAxis(device, JoyAxis.RightY);
                if (Math.Abs(x) > 0.25f || Math.Abs(y) > 0.25f)
                {
                    Turn(x * 140 * delta, y * 110 * delta);
                    return;
                }
            }
        }

        void Turn(float x, float y)
        {
            yaw = Mathf.Wrap(yaw + x, -180, 180);
            pitch = Math.Clamp(pitch + y, -80, 80);
            motion?.Kill();
            turntable.RotationDegrees = new Vector3(pitch, yaw, 0);
        }

        void Zoom(float factor)
        {
            zoom = Math.Clamp(zoom * factor, 0.35f, 1.8f);
            camera.Position = new Vector3(0, 0, distance * zoom);
        }

        void SetView(InspectionView target)
        {
            view = target;
            (pitch, yaw) = target switch
            {
                InspectionView.Back => (0f, 180f),
                InspectionView.Spine => (0f, 90f),
                InspectionView.Inside => (-25f, 28f),
                _ => (0f, 0f)
            };
            zoom = target == InspectionView.Inside ? 0.8f : 1;
            camera.Position = new Vector3(0, 0, distance * zoom);
            Animate(turntable, "rotation_degrees", new Vector3(pitch, yaw, 0));
        }

        void Advance(bool fromButton)
        {
            if (hinge is not null && !open)
                SetOpen(true);
            else if (fromButton && hinge is not null)
                SetOpen(false);
            else if (media.Count > 0 && extracted < 0)
                NextMedium();
            else
                Play();
        }

        void SetOpen(bool value)
        {
            if (hinge is null)
                return;
            if (!value)
                Extract(-1);
            open = value;
            if (openAnimation is not null)
                PlayIncluded(openAnimation, value);
            else
                Animate(hinge, "rotation_degrees", hingeAxis * (value ? hingeOpen : 0));
            Animate(model, "position", value ? openShift : Vector3.Zero);
            RefreshActions();
        }

        void NextMedium()
        {
            if (!open || media.Count == 0)
                return;
            Extract(extracted + 1 < media.Count ? extracted + 1 : -1);
        }

        void Extract(int index)
        {
            void Move(Node3D node, bool outward)
            {
                if (mediumAnimations.TryGetValue(node, out var included))
                    PlayIncluded(included, outward);
                else
                    Animate(node, "position", outward ? mediaOut : media.First(item => item.Node == node).Home);
            }
            if (extracted >= 0)
                Move(media[extracted].Node, false);
            extracted = index;
            if (index >= 0)
                Move(media[index].Node, true);
            RefreshActions();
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

        void Animate(Node3D node, string property, Vector3 target)
        {
            if (reduceMotion)
            {
                node.Set(property, target);
                return;
            }
            var tween = node.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(node, property, target, 0.35f);
            if (node == turntable)
                motion = tween;
        }

        void Play()
        {
            if (playButton.Disabled)
                return;
            PlayGame(profile, game, surface, status, refreshStats ?? (() => { }));
        }

        void ChooseFormat()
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
                Build();
                SetView(InspectionView.Front);
            };
            UpdateRoute();
            OpenPreferencesDialog(dialog, new Vector2I(680, 520), choice);
        }

        void StepBack()
        {
            if (extracted >= 0)
                Extract(-1);
            else if (open)
                SetOpen(false);
            else
                Close();
        }

        void Close()
        {
            if (_inspection != overlay)
                return;
            CloseInspection();
            _back = previousBack;
            _viewOptions = previousOptions;
            _inspect = previousInspect;
            _interfaceShortcut = previousShortcut;
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                opener.GrabFocus();
            closed?.Invoke();
        }
    }

    private const long PhysicalModelLimit = 64L * 1024 * 1024;

    /// <summary>Folders searched for <c>&lt;format&gt;.glb</c> or <c>.gltf</c>: the user's data first, then the official models.</summary>
    private IEnumerable<string> PhysicalModelFolders() =>
    [
        Path.Combine(_dataDirectory, "models"),
        Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "models")
    ];

    /// <summary>
    /// Loads the GLB/glTF model of a format when one exists and meets the contract in docs/PHASE_5.md: the pivot of its
    /// template, a node per medium the format holds, and closed outer dimensions within 15% of the real ones. Any
    /// other file is ignored and the procedural model is used.
    /// </summary>
    private (Node3D Model, string Path)? LoadPhysicalModel(PhysicalFormat format, Vector3 size)
    {
        foreach (string folder in PhysicalModelFolders())
        {
            foreach (string extension in new[] { ".glb", ".gltf" })
            {
                string path = Path.Combine(folder, format.Key + extension);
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
        using var material = new StandardMaterial3D { AlbedoTexture = texture, Roughness = 0.55f };
        if (transparent)
            material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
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
