using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Shelf television at its place on the left of the room. Proposal awaiting validation: four styles (modern,
/// LCD, CRT and a CRT in a wooden cabinet) and optional screen effects (curvature, scanlines, phosphor mask, aspect),
/// with a short power on and off animation. Videos play on its screen with the launcher's normal sound.
/// 1 unit = 100 mm, as in the rest of the Shelf.
/// </summary>
public partial class ProfilesScreen
{
    private const string TelevisionShader = """
        shader_type spatial;
        render_mode unshaded;
        uniform sampler2D picture : source_color, filter_linear;
        uniform bool has_picture = false;
        uniform float power = 0.0;
        uniform float curvature = 0.0;
        uniform float scanlines = 0.0;
        uniform float phosphor = 0.0;
        uniform float screen_aspect = 1.78;
        uniform float picture_aspect = 1.78;
        uniform vec3 off_color : source_color = vec3(0.02, 0.025, 0.03);

        void fragment() {
            vec2 uv = UV;
            if (curvature > 0.0) {
                vec2 c = uv * 2.0 - 1.0;
                c *= 1.0 + curvature * 0.1 * dot(c.yx, c.yx);
                uv = c * 0.5 + 0.5;
            }
            bool screen = uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0;
            vec2 p = uv - 0.5;
            float ratio = picture_aspect / screen_aspect;
            if (ratio > 1.0) p.y *= ratio; else p.x /= ratio;
            p += 0.5;
            bool inside = screen && p.x >= 0.0 && p.x <= 1.0 && p.y >= 0.0 && p.y <= 1.0;
            vec3 col = screen ? off_color : vec3(0.0);
            if (has_picture) col = inside ? texture(picture, p).rgb : vec3(0.0);
            // Power: the picture opens from a bright horizontal line and closes into it.
            float open = clamp(power, 0.0, 1.0);
            float half_height = 0.5 * open * open;
            float line = smoothstep(0.012, 0.0, abs(uv.y - 0.5)) * step(0.001, open) * (1.0 - open);
            col = abs(uv.y - 0.5) <= half_height ? col : (screen ? off_color : vec3(0.0));
            col += vec3(line);
            if (scanlines > 0.0 && has_picture)
                col *= 1.0 - scanlines * 0.35 * (0.5 + 0.5 * sin(uv.y * 900.0));
            if (phosphor > 0.0 && has_picture) {
                float m = mod(FRAGCOORD.x, 3.0);
                vec3 mask = vec3(m < 1.0 ? 1.0 : 0.72, (m >= 1.0 && m < 2.0) ? 1.0 : 0.72, m >= 2.0 ? 1.0 : 0.72);
                col *= mix(vec3(1.0), mask, phosphor) * (1.0 + 0.12 * phosphor);
            }
            ALBEDO = col;
        }
        """;

    private sealed class ShelfTelevision
    {
        private readonly ShaderMaterial _screen;
        private readonly bool _animate;
        private readonly VideoPreferences _preferences;
        private readonly Node3D _root;
        private Tween? _power;
        private Texture2D? _shown;

        public ShelfTelevision(Node3D room, VideoPreferences preferences, bool contrast, bool reduceMotion, Material furniture, float back, Node3D? model = null)
        {
            _preferences = preferences;
            _animate = preferences.PowerAnimation && !reduceMotion;
            _root = new Node3D { Name = "ShelfTelevisionSet" };
            room.AddChild(_root);
            var dark = PhysicalMaterial(new Color("111216"), contrast, 0.35f);
            var wood = PhysicalMaterial(new Color("6b4a2b"), contrast, 0.7f);
            var silver = PhysicalMaterial(new Color("9a9ca3"), contrast, 0.3f);
            const float x = -7.5f, standTop = 4.5f;
            ShelfBox(_root, "ShelfTelevisionStand", new Vector3(12f, standTop, 4f), new Vector3(x, standTop / 2, back + 2.2f), furniture);
            _screen = new ShaderMaterial();
            using (var shader = new Shader { Code = TelevisionShader })
                _screen.Shader = shader;
            _screen.SetShaderParameter("curvature", preferences.Curvature ? 1f : 0f);
            _screen.SetShaderParameter("scanlines", preferences.Scanlines ? 1f : 0f);
            _screen.SetShaderParameter("phosphor", preferences.Phosphor ? 1f : 0f);
            _screen.SetShaderParameter("off_color", contrast ? Colors.Black : new Color("05070a"));
            // A television from a community package (contract in docs/PHASE_11.md): scaled to the stand, with a
            // UV-mapped mesh named Screen that shows the picture.
            if (model is not null)
            {
                if (FindNode<MeshInstance3D>(model, "Screen") is { Mesh: not null } modelScreen && ModelBounds(model) is { } bounds && bounds.Size.X > 0.0001f)
                {
                    float scale = 12.2f / bounds.Size.X;
                    var size = bounds.Size * scale;
                    float depth = back + 1.2f + (size.Z > 1 ? size.Z / 2 - 0.15f : 0);
                    model.Name = "ShelfTelevision";
                    model.Scale = Vector3.One * scale;
                    model.Position = new Vector3(x - (bounds.Position.X + bounds.Size.X / 2) * scale, standTop - bounds.Position.Y * scale,
                        depth - (bounds.Position.Z + bounds.Size.Z / 2) * scale);
                    _root.AddChild(model);
                    modelScreen.Name = "ShelfTelevisionScreen";
                    modelScreen.MaterialOverride = _screen;
                    var area = modelScreen.Mesh.GetAabb();
                    var placement = LocalTransform(_root, modelScreen);
                    var shown = area.Size * placement.Basis.Scale;
                    Screen = modelScreen;
                    Center = placement * area.GetCenter();
                    ScreenSize = new Vector2(shown.X, shown.Y);
                    Body = size;
                    _screen.SetShaderParameter("screen_aspect", shown.X / Math.Max(0.0001f, shown.Y));
                    return;
                }
                GD.Print("Package television ignored: it needs a mesh named Screen.");
                model.Free();
            }
            Vector3 body, screen, offset = Vector3.Zero;
            Material shell = dark;
            float lift = 0.6f;
            switch (preferences.Television)
            {
                case TelevisionStyle.Lcd:
                    body = new Vector3(12.6f, 7.6f, 0.7f);
                    screen = new Vector3(11.4f, 6.4f, 0);
                    lift = 1.1f;
                    ShelfBox(_root, "ShelfTelevisionFoot", new Vector3(4f, 0.15f, 2.2f), new Vector3(x, standTop + 0.08f, back + 1.6f), silver);
                    ShelfBox(_root, "ShelfTelevisionNeck", new Vector3(0.8f, 1.0f, 0.3f), new Vector3(x, standTop + 0.6f, back + 1.4f), silver);
                    break;
                case TelevisionStyle.Crt:
                    body = new Vector3(9.6f, 7.8f, 5.5f);
                    screen = new Vector3(7.6f, 5.7f, 0);
                    lift = 0.05f;
                    break;
                case TelevisionStyle.Wood:
                    body = new Vector3(11.4f, 8.2f, 5.8f);
                    screen = new Vector3(7.6f, 5.7f, 0);
                    offset = new Vector3(-1.4f, 0.3f, 0);
                    shell = wood;
                    lift = 0.05f;
                    break;
                default:
                    body = new Vector3(12.2f, 6.9f, 0.3f);
                    screen = new Vector3(11.8f, 6.5f, 0);
                    break;
            }
            float z = back + 1.2f + (body.Z > 1 ? body.Z / 2 - 0.15f : 0);
            var television = ShelfBox(_root, "ShelfTelevision", body, new Vector3(x, standTop + lift + body.Y / 2, z), shell);
            if (preferences.Television == TelevisionStyle.Wood)
                for (int knob = 0; knob < 2; knob++)
                {
                    using var mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.2f };
                    television.AddChild(new MeshInstance3D
                    {
                        Name = $"ShelfTelevisionKnob{knob}", Mesh = mesh, MaterialOverride = silver,
                        Position = new Vector3(body.X / 2 - 1.5f, 1.2f - knob * 1.4f, body.Z / 2 + 0.05f), RotationDegrees = new Vector3(90, 0, 0)
                    });
                }
            if (preferences.Television is TelevisionStyle.Crt or TelevisionStyle.Wood)
                ShelfBox(television, "ShelfTelevisionBezel", new Vector3(screen.X + 0.6f, screen.Y + 0.6f, 0.04f), offset + new Vector3(0, 0, body.Z / 2 + 0.01f), dark);
            _screen.SetShaderParameter("screen_aspect", screen.X / screen.Y);
            using var quad = new QuadMesh { Size = new Vector2(screen.X, screen.Y) };
            Screen = new MeshInstance3D
            {
                Name = "ShelfTelevisionScreen", Mesh = quad, MaterialOverride = _screen,
                Position = offset + new Vector3(0, 0, body.Z / 2 + 0.04f)
            };
            television.AddChild(Screen);
            Center = television.Position + Screen.Position;
            ScreenSize = new Vector2(screen.X, screen.Y);
            Body = body;
        }

        public MeshInstance3D Screen { get; }
        /// <summary>The middle of the screen in room coordinates, for the camera.</summary>
        public Vector3 Center { get; }
        public Vector2 ScreenSize { get; }
        public Vector3 Body { get; }
        public bool On { get; private set; }
        public Texture2D? Picture => _shown;

        /// <summary>Shows a picture, switching on first; null switches the television off.</summary>
        public void Show(Texture2D? texture)
        {
            if (!GodotObject.IsInstanceValid(_root) || !_root.IsInsideTree())
                return;
            if (texture is null)
            {
                if (!On)
                    return;
                On = false;
                Power(0f, () =>
                {
                    _screen.SetShaderParameter("has_picture", false);
                    _shown = null;
                });
                return;
            }
            if (!ReferenceEquals(texture, _shown))
            {
                _shown = texture;
                _screen.SetShaderParameter("picture", texture);
                _screen.SetShaderParameter("has_picture", true);
                float aspect = _preferences.Aspect switch
                {
                    TelevisionAspect.Wide => 16f / 9f,
                    TelevisionAspect.Classic => 4f / 3f,
                    _ => texture.GetWidth() / (float)Math.Max(1, texture.GetHeight())
                };
                _screen.SetShaderParameter("picture_aspect", aspect);
            }
            if (!On)
            {
                On = true;
                Power(1f, null);
            }
        }

        private void Power(float target, Action? done)
        {
            _power?.Kill();
            if (!_animate)
            {
                _screen.SetShaderParameter("power", target);
                done?.Invoke();
                return;
            }
            float from = (float)_screen.GetShaderParameter("power");
            _power = _root.CreateTween();
            _power.TweenMethod(Callable.From<float>(value => _screen.SetShaderParameter("power", value)), from, target, 0.45);
            if (done is not null)
                _power.TweenCallback(Callable.From(done));
        }
    }
}

public partial class ProfilesScreen
{
    /// <summary>The television's style and screen effects, saved with the profile's video preferences.</summary>
    private void ShowTelevisionLook(LauncherProfile active, Control opener, Action saved)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfTelevisionLook", T("Televisor", "Television"), opener);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(480, 0),
            Text = T("Propuesta por validar: estilos y efectos de pantalla. Los modelos 3D oficiales o de la comunidad llegarán con los recursos de la fase 11.",
                "Proposal awaiting validation: styles and screen effects. Official or community 3D models will come with the phase 11 resources.")
        });
        var style = ShelfChoice(body, "ShelfTelevisionStyle", T("Estilo", "Style"), (int)preferences.Television,
            T("Moderno", "Modern"), "LCD", "CRT", T("CRT con mueble de madera", "CRT in a wooden cabinet"));
        var aspect = ShelfChoice(body, "ShelfTelevisionAspect", T("Relación de aspecto", "Aspect ratio"), (int)preferences.Aspect,
            T("La del vídeo", "The video's own"), "16:9", "4:3");
        CheckBox Check(string name, string text, bool value)
        {
            var box = new CheckBox { Name = name, Text = text, ButtonPressed = value };
            body.AddChild(box);
            return box;
        }
        var curvature = Check("ShelfTelevisionCurvature", T("Curvatura de pantalla", "Screen curvature"), preferences.Curvature);
        var scanlines = Check("ShelfTelevisionScanlines", T("Líneas de barrido", "Scanlines"), preferences.Scanlines);
        var phosphor = Check("ShelfTelevisionPhosphor", T("Máscara de fósforo", "Phosphor mask"), preferences.Phosphor);
        var power = Check("ShelfTelevisionPower", T("Animación de encendido y apagado", "Power on and off animation"), preferences.PowerAnimation);
        apply.Pressed += () =>
        {
            _database.SaveVideoPreferences(active.Id, _database.GetVideoPreferences(active.Id) with
            {
                Television = (TelevisionStyle)Math.Max(0, style.Selected),
                Aspect = (TelevisionAspect)Math.Max(0, aspect.Selected),
                Curvature = curvature.ButtonPressed,
                Scanlines = scanlines.ButtonPressed,
                Phosphor = phosphor.ButtonPressed,
                PowerAnimation = power.ButtonPressed
            });
            dialog.Hide();
            saved();
        };
        SetPreferencesFocus(apply, cancel, style, aspect, curvature, scanlines, phosphor, power);
        OpenPreferencesDialog(dialog, new Vector2I(580, 520), style);
    }
}
