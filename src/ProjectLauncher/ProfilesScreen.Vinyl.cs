using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The 12-inch record of an album: a 314 mm sleeve with its cover and back, and its 300 mm record. With the album's
/// record art the record shows it over its whole face, in its original colours; without it (R9) the record is pressed
/// in a dark tone of the cover's colours, with grooves and a label designed from the same palette. The CD's disc art is
/// never used for the sleeve or the record, and the record is never replaced by a CD. Shared by the music section, the Shelf and the
/// XMB; 1 unit = 100 mm.
/// </summary>
public partial class ProfilesScreen
{
    public const float SleeveSize = 3.14f, SleeveDepth = 0.04f, RecordRadius = 1.5f, LabelRadius = 0.5f;

    private sealed record VinylModel(Node3D Root, Node3D Sleeve, Node3D Record, Vector3 RecordOut);

    private VinylModel BuildVinyl(Node3D parent, MusicAlbum album, bool contrast, string name = "VinylModel")
    {
        var root = new Node3D { Name = name };
        parent.AddChild(root);
        var sleeve = new Node3D { Name = "VinylSleeve" };
        root.AddChild(sleeve);
        // The sleeve wears the album's front and back (of a vinyl, CD or digital edition). The CD's disc art is a picture
        // of the CD itself: it never dresses the sleeve or the record, which keep their default look without art.
        var coverTexture = LoadGridMedia(album.Cover, reduceMotion: true)?.Frames[0];
        var backTexture = LoadGridMedia(album.Back, reduceMotion: true)?.Frames[0];
        var palette = coverTexture is null ? CoverPalette.Neutral : PaletteOf(coverTexture);
        var card = PhysicalMaterial(contrast ? Colors.White : ToColor(palette.Background, 1).Lightened(0.12f), contrast, 0.85f);
        Box(sleeve, "SleeveBody", new Vector3(SleeveSize, SleeveSize, SleeveDepth), Vector3.Zero, card);
        // Surfaces without artwork stay plain, as a sleeve without its print would.
        if (coverTexture is not null)
            Quad(sleeve, "SleeveFront", coverTexture, new Vector2(SleeveSize, SleeveSize), new Vector3(0, 0, SleeveDepth / 2 + 0.002f), Vector3.Zero, false);
        if (backTexture is not null)
            Quad(sleeve, "SleeveBack", backTexture, new Vector2(SleeveSize, SleeveSize), new Vector3(0, 0, -SleeveDepth / 2 - 0.002f), new Vector3(0, 180, 0), false);
        else
            sleeve.AddChild(new Label3D
            {
                Name = "SleeveBackText", Text = string.Join("\n", new[] { album.Title, album.Artist, album.Year }.Where(value => value.Length > 0)),
                PixelSize = 0.004f, FontSize = 48, Modulate = contrast ? Colors.Black : Colors.White, OutlineSize = 0, DoubleSided = false,
                Position = new Vector3(0, 0, -SleeveDepth / 2 - 0.004f), RotationDegrees = new Vector3(0, 180, 0), Shaded = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, Width = SleeveSize * 0.8f / 0.004f
            });
        sleeve.AddChild(new Label3D
        {
            Name = "SleeveSpine", Text = album.Title, PixelSize = 0.0016f, FontSize = 24, OutlineSize = 0, Modulate = contrast ? Colors.Black : Colors.White,
            Position = new Vector3(SleeveSize / 2 + 0.002f, 0, 0), RotationDegrees = new Vector3(0, 90, 90), Shaded = false
        });

        var record = new Node3D { Name = "VinylRecord" };
        root.AddChild(record);
        var recordArt = LoadGridMedia(album.Vinyl, reduceMotion: true)?.Frames[0];
        // Without record art, the vinyl takes a deep tone of the cover; black in high contrast.
        var pressing = contrast ? Colors.Black : recordArt is not null ? new Color("0d0d0f") : ToColor(palette.Deep, 1).Lerp(ToColor(palette.Accent, 1), 0.18f).Darkened(0.35f);
        record.SetMeta("pressing", pressing);
        record.SetMeta("album", album.Id);
        using (var disc = new CylinderMesh { TopRadius = RecordRadius, BottomRadius = RecordRadius, Height = 0.02f, RadialSegments = 96 })
            record.AddChild(new MeshInstance3D { Name = "RecordDisc", Mesh = disc, MaterialOverride = new StandardMaterial3D { AlbedoColor = pressing, Roughness = 0.28f, Metallic = 0.2f },
                RotationDegrees = new Vector3(90, 0, 0) });
        var front = recordArt is null ? null : CircularLabel(recordArt);
        bool art = front is not null;
        if (front is not null)
        {
            // The record art shows the whole record, label included, in its original colours.
            Quad(record, "RecordArtFront", front, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, 0.011f), Vector3.Zero, true);
            Quad(record, "RecordArtBack", front, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, -0.011f), new Vector3(0, 180, 0), true);
        }
        // The grooves and the designed label are always built: a record with its art wears them only with a colour
        // chosen by the user, which replaces the art (instrucción del usuario, 2026-12-14).
        if (!contrast)
        {
            Quad(record, "RecordGrooves", Grooves, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, 0.0105f), Vector3.Zero, true);
            Quad(record, "RecordGroovesBack", Grooves, new Vector2(RecordRadius * 2, RecordRadius * 2), new Vector3(0, 0, -0.0105f), new Vector3(0, 180, 0), true);
        }
        var label = GeneratedLabel(contrast ? Colors.White : ToColor(palette.Accent, 1), contrast ? Colors.Black : ToColor(palette.Background, 1));
        Quad(record, "RecordLabelFront", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, 0.011f), Vector3.Zero, true);
        Quad(record, "RecordLabelBack", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, -0.011f), new Vector3(0, 180, 0), true);
        record.AddChild(new Label3D
        {
            Name = "RecordLabelTitle", Text = album.Title, PixelSize = 0.0012f, FontSize = 32, OutlineSize = 4, Modulate = Colors.White,
            OutlineModulate = new Color(0, 0, 0, 0.6f), Position = new Vector3(0, -LabelRadius * 0.55f, 0.013f), Shaded = false, DoubleSided = false,
            Width = LabelRadius * 1.4f / 0.0012f, AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        record.SetMeta("art", art);
        PaintRecord(record, VinylColorOf(album.Id));
        // The record waits inside the sleeve and slides out of its open side.
        return new VinylModel(root, sleeve, record, new Vector3(SleeveSize * 0.78f, 0, 0));
    }

    /// <summary>The colour the active profile chose for an album's record, or null for its own colour.</summary>
    private Color? VinylColorOf(long albumId) =>
        _store.GetActiveProfile() is { } profile && _database.Music.GetPreferences(profile.Id).VinylColors.TryGetValue(albumId, out var hex)
            ? new Color("#" + hex) : null;

    /// <summary>
    /// Paints a record in place, even while it turns on the platter: a chosen colour presses it in that colour with its
    /// grooves and label (over any record art); null gives it back its own look.
    /// </summary>
    private static void PaintRecord(Node3D record, Color? color)
    {
        if (!GodotObject.IsInstanceValid(record))
            return;
        bool art = record.HasMeta("art") && record.GetMeta("art").AsBool() && color is null;
        if (record.GetNodeOrNull<MeshInstance3D>("RecordDisc")?.MaterialOverride is StandardMaterial3D vinyl)
            vinyl.AlbedoColor = color ?? record.GetMeta("pressing", new Color("0d0d0f")).AsColor();
        foreach (string name in new[] { "RecordArtFront", "RecordArtBack" })
            if (record.GetNodeOrNull<Node3D>(name) is { } node)
                node.Visible = art;
        foreach (string name in new[] { "RecordGrooves", "RecordGroovesBack", "RecordLabelFront", "RecordLabelBack", "RecordLabelTitle" })
            if (record.GetNodeOrNull<Node3D>(name) is { } node)
                node.Visible = !art;
    }

    private static ImageTexture? _grooves;

    /// <summary>
    /// Fine concentric grooves with a soft sheen, drawn over the record's colour (shared by every record): a run-out
    /// area near the label and a smooth lead-in at the edge, as on a pressed record.
    /// </summary>
    private static ImageTexture Grooves
    {
        get
        {
            if (_grooves is not null)
                return _grooves;
            const int size = 512;
            using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            float radius = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var offset = new Vector2(x + 0.5f - radius, y + 0.5f - radius);
                    float ring = offset.Length() / radius;
                    if (ring > 1 || ring < LabelRadius / RecordRadius)
                        continue;
                    bool lead = ring > 0.975f, runout = ring < 0.39f;
                    // Alternating fine rings, and a band of light across the record like a lamp's reflection.
                    float groove = lead || runout ? 0.04f : 0.10f + 0.08f * MathF.Sin(ring * 900);
                    float sheen = MathF.Pow(MathF.Abs(MathF.Cos(MathF.Atan2(offset.Y, offset.X) * 2 + 0.6f)), 18) * 0.22f;
                    image.SetPixel(x, y, new Color(1, 1, 1, Math.Clamp(groove * 0.5f + sheen, 0, 0.4f)));
                }
            }
            return _grooves = ImageTexture.CreateFromImage(image);
        }
    }

    /// <summary>A label designed from two colours: rings around a centre hole, for albums without record art.</summary>
    private static ImageTexture GeneratedLabel(Color main, Color accent)
    {
        const int size = 256;
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float radius = size / 2f, hole = radius * 0.07f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).Length();
                if (distance > radius || distance < hole)
                    continue;
                float ring = distance / radius;
                var color = ring > 0.86f ? accent : ring is > 0.18f and < 0.24f ? accent : main;
                if (y > size * 0.6f && ring < 0.86f)
                    color = color.Darkened(0.12f);
                image.SetPixel(x, y, color);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// Inspects an album's sleeve and record: turn it, zoom, take the record out and play the album. Back puts the
    /// record away, then closes.
    /// </summary>
    private void ShowVinylInspection(LauncherProfile profile, MusicAlbum album, Control? opener)
    {
        CloseInspection();
        var previousBack = _back;
        var previousOptions = _viewOptions;
        var previousInspect = _inspect;
        bool previousShortcut = _interfaceShortcut;
        bool reduceMotion = profile.Settings.Display.ReduceMotion;
        var overlay = new PanelContainer { Name = "VinylInspection", MouseFilter = MouseFilterEnum.Stop };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        using (var backdrop = new StyleBoxFlat { BgColor = profile.Settings.Display.HighContrast ? Colors.Black : new Color("101217") })
            overlay.AddThemeStyleboxOverride("panel", backdrop);
        _inspection = overlay;
        AddChild(overlay);
        var columns = new VBoxContainer();
        overlay.AddChild(columns);
        var surface = new SubViewportContainer
        {
            Name = "VinylView", Stretch = true, FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = T($"Vinilo de {album.Title}", $"Record of {album.Title}")
        };
        columns.AddChild(surface);
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        surface.AddChild(viewport);
        var scene = new Node3D { Name = "VinylScene" };
        viewport.AddChild(scene);
        var camera = new Camera3D { Name = "VinylCamera", Fov = 32, Current = true, Position = new Vector3(0, 0, 13) };
        scene.AddChild(camera);
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -28, 0), LightEnergy = 1.1f });
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, 150, 0), LightEnergy = 0.35f });
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("15181d"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.55f
        })
            environment.Environment = settings;
        scene.AddChild(environment);
        var turntable = new Node3D { Name = "VinylTurntable" };
        scene.AddChild(turntable);
        var model = BuildVinyl(turntable, album, profile.Settings.Display.HighContrast);
        var heading = new Label { Text = $"{album.Title}{(album.Artist.Length > 0 ? " — " + album.Artist : "")} · {MusicKindName(album.Kind)}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart };
        columns.AddChild(heading);
        var instructions = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Cruceta o arrastrar: girar libremente · Hombros: vistas (portada, reverso, lomo, disco) · Gatillos o rueda: acercar · Confirmar: sacar o guardar el vinilo · Atrás: guardar y volver",
                "D-pad or drag: turn freely · Shoulders: views (cover, back, spine, record) · Triggers or wheel: zoom · Confirm: take out or put away the record · Back: put away and return")
        };
        columns.AddChild(instructions);
        var bar = new HFlowContainer { Name = "VinylActions" };
        columns.AddChild(bar);
        bool outside = false;
        float yaw = 0, pitch = 0, zoom = 1;
        Tween? motion = null;
        Button extract = null!;
        // R9-03.4: preset views, as in the universal inspection (R4.2).
        int view = 0;
        Button viewButton = null!;
        Button Action(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            bar.AddChild(button);
            return button;
        }
        extract = Action("VinylExtract", "", Toggle);
        viewButton = Action("VinylViewPreset", "", () => SetView((view + 1) % 4));
        // The information (title and instructions) starts hidden, as in the inspection of games, until the user shows it.
        Button infoButton = null!;
        void ShowInfo(bool shown)
        {
            _inspectionInfoShown = shown;
            heading.Visible = instructions.Visible = shown;
            infoButton.Text = shown ? T("Ocultar información", "Hide information") : T("Mostrar información", "Show information");
        }
        infoButton = Action("VinylInfoToggle", "", () => ShowInfo(!heading.Visible));
        ShowInfo(_inspectionInfoShown);
        Action("VinylPlay", T("Reproducir álbum", "Play album"), () =>
        {
            var tracks = _database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
            if (tracks.Length > 0)
                _music.Play(tracks);
        });
        Action("VinylClose", T("Volver", "Back"), Close);
        // The bar is gone through in reading order and up goes to the record; nothing leads behind the inspection.
        var barButtons = bar.GetChildren().OfType<Button>().ToArray();
        for (int index = 0; index < barButtons.Length; index++)
        {
            var button = barButtons[index];
            button.FocusNeighborLeft = button.GetPathTo(barButtons[Math.Max(0, index - 1)]);
            button.FocusNeighborRight = button.GetPathTo(barButtons[Math.Min(barButtons.Length - 1, index + 1)]);
            button.FocusNeighborTop = button.GetPathTo(surface);
            button.FocusNeighborBottom = button.GetPathTo(button);
            button.FocusPrevious = button.GetPathTo(index == 0 ? surface : barButtons[index - 1]);
            button.FocusNext = button.GetPathTo(index == barButtons.Length - 1 ? surface : barButtons[index + 1]);
        }
        surface.FocusNeighborBottom = surface.GetPathTo(barButtons[0]);
        // The record turns with the other directions.
        surface.FocusNeighborTop = surface.FocusNeighborLeft = surface.FocusNeighborRight = surface.GetPathTo(surface);
        surface.FocusNext = surface.GetPathTo(barButtons[0]);
        surface.FocusPrevious = surface.GetPathTo(barButtons[^1]);
        Refresh();
        _back = StepBack;
        _inspect = null;
        _interfaceShortcut = false;
        _viewOptions = _ =>
        {
            if (surface.HasFocus())
                extract.GrabFocus();
            else
                surface.GrabFocus();
        };
        surface.GuiInput += input =>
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
                Toggle();
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Keycode: Key.E })
                SetView((view + 1) % 4);
            else if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Keycode: Key.Q })
                SetView((view + 3) % 4);
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Equal or Key.KpAdd }
                     or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp })
                zoom = Math.Max(0.4f, zoom * 0.88f);
            else if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.5f }
                     or InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract }
                     or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown })
                zoom = Math.Min(2f, zoom / 0.88f);
            else if (input is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag)
                Turn(drag.Relative.X * 0.4f, drag.Relative.Y * 0.4f);
            else
                handled = false;
            if (!handled)
                return;
            camera.Position = new Vector3(0, 0, 13 * zoom);
            surface.AcceptEvent();
        };
        surface.GrabFocus();

        void Turn(float x, float y)
        {
            yaw = Mathf.Wrap(yaw + x, -180, 180);
            pitch = Math.Clamp(pitch + y, -80, 80);
            turntable.RotationDegrees = new Vector3(pitch, yaw, 0);
        }

        void Toggle()
        {
            outside = !outside;
            var target = outside ? model.RecordOut : Vector3.Zero;
            motion?.Kill();
            if (reduceMotion)
                model.Record.Position = target;
            else
            {
                motion = overlay.CreateTween();
                motion.TweenProperty(model.Record, "position", target, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            }
            Refresh();
        }

        void Refresh()
        {
            extract.Text = outside ? T("Guardar vinilo", "Put record away") : T("Sacar vinilo", "Take record out");
            viewButton.Text = T($"Vista: {ViewName(view)}", $"View: {ViewName(view)}");
        }

        string ViewName(int index) => index switch
        {
            1 => T("reverso", "back"),
            2 => T("lomo", "spine"),
            3 => T("disco", "record"),
            _ => T("portada", "cover")
        };

        // Cover, back and spine turn the sleeve; the record view takes the record out and looks at it from above.
        void SetView(int target)
        {
            view = target;
            (pitch, yaw) = target switch
            {
                1 => (0f, 180f),
                2 => (0f, -90f),
                3 => (-62f, -20f),
                _ => (0f, 0f)
            };
            if ((target == 3) != outside)
                Toggle();
            zoom = target == 3 ? 0.85f : 1;
            camera.Position = new Vector3(0, 0, 13 * zoom);
            var goal = new Vector3(pitch, yaw, 0);
            if (reduceMotion)
                turntable.RotationDegrees = goal;
            else
            {
                var turn = overlay.CreateTween();
                turn.TweenProperty(turntable, "rotation_degrees", goal, 0.35).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            }
            Refresh();
        }

        void StepBack()
        {
            if (outside)
                Toggle();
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
            RestoreFocus(opener);
        }
    }
}
