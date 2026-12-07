using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The 12-inch record of an album: a 314 mm sleeve with its cover and back, and one black record per album with a
/// label. The label uses the album's record art, or a design made from the cover's colours; the CD's disc art is
/// never used for the record. Shared by the music section, the Shelf and the XMB; 1 unit = 100 mm.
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
        // A missing cover or back takes the CD's art; the record label never does.
        var coverTexture = LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
        var backTexture = LoadGridMedia(album.Back ?? album.Cd, reduceMotion: true)?.Frames[0];
        var (main, accent) = CoverColors(coverTexture);
        var card = PhysicalMaterial(contrast ? Colors.White : main.Darkened(0.25f), contrast, 0.85f);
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
        using (var disc = new CylinderMesh { TopRadius = RecordRadius, BottomRadius = RecordRadius, Height = 0.02f, RadialSegments = 96 })
        using (var black = new StandardMaterial3D { AlbedoColor = contrast ? Colors.Black : new Color("0d0d0f"), Roughness = 0.28f, Metallic = 0.2f })
            record.AddChild(new MeshInstance3D { Name = "RecordDisc", Mesh = disc, MaterialOverride = black, RotationDegrees = new Vector3(90, 0, 0) });
        var label = LoadGridMedia(album.Vinyl, reduceMotion: true)?.Frames[0] is { } art ? CircularLabel(art) : GeneratedLabel(main, accent);
        if (label is not null)
        {
            Quad(record, "RecordLabelFront", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, 0.011f), Vector3.Zero, true);
            Quad(record, "RecordLabelBack", label, new Vector2(LabelRadius * 2, LabelRadius * 2), new Vector3(0, 0, -0.011f), new Vector3(0, 180, 0), true);
        }
        record.AddChild(new Label3D
        {
            Name = "RecordLabelTitle", Text = album.Title, PixelSize = 0.0012f, FontSize = 32, OutlineSize = 4, Modulate = Colors.White,
            OutlineModulate = new Color(0, 0, 0, 0.6f), Position = new Vector3(0, -LabelRadius * 0.55f, 0.013f), Shaded = false, DoubleSided = false,
            Width = LabelRadius * 1.4f / 0.0012f, AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = album.Vinyl is null
        });
        // The record waits inside the sleeve and slides out of its open side.
        return new VinylModel(root, sleeve, record, new Vector3(SleeveSize * 0.78f, 0, 0));
    }

    /// <summary>The cover's average colour and a contrasting accent, for sleeves and generated labels.</summary>
    private static (Color Main, Color Accent) CoverColors(Texture2D? cover)
    {
        if (cover?.GetImage() is not { } image || image.IsEmpty())
            return (new Color("3d4a5c"), new Color("d8c27a"));
        using var copy = (Image)image.Duplicate();
        if (copy.IsCompressed())
            copy.Decompress();
        copy.Convert(Image.Format.Rgba8);
        copy.Resize(2, 2, Image.Interpolation.Bilinear);
        var colors = new[] { copy.GetPixel(0, 0), copy.GetPixel(1, 0), copy.GetPixel(0, 1), copy.GetPixel(1, 1) };
        var main = new Color(colors.Average(c => c.R), colors.Average(c => c.G), colors.Average(c => c.B));
        var accent = colors.MaxBy(color => Math.Abs(color.Luminance - main.Luminance))!;
        if (Math.Abs(accent.Luminance - main.Luminance) < 0.25f)
            accent = main.Luminance > 0.5f ? main.Darkened(0.55f) : main.Lightened(0.55f);
        return (main, accent);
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
        columns.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Cruceta: girar · Gatillos o rueda: acercar · Confirmar: sacar o guardar el vinilo · Atrás: guardar y volver",
                "D-pad: turn · Triggers or wheel: zoom · Confirm: take out or put away the record · Back: put away and return")
        });
        var bar = new HFlowContainer { Name = "VinylActions" };
        columns.AddChild(bar);
        bool outside = false;
        float yaw = 0, pitch = 0, zoom = 1;
        Tween? motion = null;
        Button extract = null!;
        Button Action(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            bar.AddChild(button);
            return button;
        }
        extract = Action("VinylExtract", "", Toggle);
        Action("VinylPlay", T("Reproducir álbum", "Play album"), () =>
        {
            var tracks = _database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
            if (tracks.Length > 0)
                _music.Play(tracks);
        });
        Action("VinylClose", T("Volver", "Back"), Close);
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

        void Refresh() => extract.Text = outside ? T("Guardar vinilo", "Put record away") : T("Sacar vinilo", "Take record out");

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
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                opener.GrabFocus();
        }
    }
}
