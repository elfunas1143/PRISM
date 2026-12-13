using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Shelf television (R11) on its low wooden unit, at its place on the left of the room. Five models: the default
/// widescreen CRT, a 4:3 tube set, a tube set in a wooden cabinet, an LCD and a thin OLED panel. Tube sets switch on
/// from a bright line and off into a dot; modern panels fade. Screen effects are configurable (curvature, scanlines,
/// phosphor mask and vignette for tubes; sharpness and reflection for panels), with the aspect ratio. No sound is
/// added: the video plays with its own audio. 1 unit = 100 mm, as in the rest of the Shelf.
/// </summary>
public partial class ProfilesScreen
{
    private const string TelevisionShader = """
        shader_type spatial;
        render_mode unshaded;
        uniform sampler2D picture : source_color, filter_linear;
        uniform bool has_picture = false;
        uniform float power = 0.0;
        uniform bool closing = false;
        uniform bool tube = true;
        uniform float bulge = 0.0;
        uniform float curvature = 0.0;
        uniform float scanlines = 0.0;
        uniform float phosphor = 0.0;
        uniform float vignette = 0.0;
        uniform float sharpness = 0.0;
        uniform float reflection = 0.0;
        uniform float screen_aspect = 1.78;
        uniform float picture_aspect = 1.78;
        uniform vec2 texel = vec2(0.002, 0.002);
        uniform vec3 off_color : source_color = vec3(0.02, 0.025, 0.03);

        void vertex() {
            // Tube glass bulges towards the room.
            vec2 c = UV * 2.0 - 1.0;
            VERTEX.z += bulge * (1.0 - 0.5 * dot(c, c));
        }

        void fragment() {
            vec2 uv = UV;
            vec2 c = uv * 2.0 - 1.0;
            if (curvature > 0.0) {
                c *= 1.0 + curvature * 0.08 * dot(c.yx, c.yx);
                uv = c * 0.5 + 0.5;
            }
            bool screen = uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0;
            vec2 p = uv - 0.5;
            float ratio = picture_aspect / screen_aspect;
            if (ratio > 1.0) p.y *= ratio; else p.x /= ratio;
            p += 0.5;
            bool inside = screen && p.x >= 0.0 && p.x <= 1.0 && p.y >= 0.0 && p.y <= 1.0;
            vec3 col = vec3(0.0);
            if (has_picture && inside) {
                col = texture(picture, p).rgb;
                if (sharpness > 0.0) {
                    vec3 soft = (texture(picture, p + vec2(texel.x, 0.0)).rgb + texture(picture, p - vec2(texel.x, 0.0)).rgb
                        + texture(picture, p + vec2(0.0, texel.y)).rgb + texture(picture, p - vec2(0.0, texel.y)).rgb) * 0.25;
                    col = clamp(col + (col - soft) * 0.9 * sharpness, 0.0, 1.0);
                }
            }
            float open = clamp(power, 0.0, 1.0);
            vec3 off = screen ? off_color : vec3(0.0);
            if (tube) {
                float dy = abs(uv.y - 0.5), dx = abs(uv.x - 0.5);
                if (!closing) {
                    // On: a bright line opens into the picture.
                    float h = 0.5 * open * open;
                    col = dy <= h ? col * (1.0 + (1.0 - open) * 1.2) : off;
                    col += vec3(0.9) * smoothstep(0.012, 0.0, dy) * step(0.001, open) * (1.0 - open);
                } else {
                    // Off: the picture collapses into a line, the line into a dot, and the dot fades.
                    float v = clamp((open - 0.3) / 0.7, 0.0, 1.0);
                    float h = 0.5 * v * v;
                    float w = open >= 0.3 ? 0.5 : 0.5 * pow(open / 0.3, 2.0);
                    col = open > 0.3 && dy <= h ? col * (1.0 + (1.0 - v) * 1.5) : off;
                    float line = step(dx, w) * smoothstep(0.008, 0.0, dy) * step(0.001, open);
                    float dot_glow = exp(-dot(uv - 0.5, uv - 0.5) / 0.0006) * smoothstep(0.0, 0.06, open) * step(open, 0.3);
                    col += vec3(1.0) * max(line, dot_glow);
                }
                if (scanlines > 0.0 && has_picture)
                    col *= 1.0 - scanlines * 0.35 * (0.5 + 0.5 * sin(uv.y * 900.0));
                if (phosphor > 0.0 && has_picture) {
                    float m = mod(FRAGCOORD.x, 3.0);
                    vec3 mask = vec3(m < 1.0 ? 1.0 : 0.72, (m >= 1.0 && m < 2.0) ? 1.0 : 0.72, m >= 2.0 ? 1.0 : 0.72);
                    col *= mix(vec3(1.0), mask, phosphor) * (1.0 + 0.12 * phosphor);
                }
                col *= mix(1.0, smoothstep(1.6, 0.6, length(c)), vignette * 0.7);
            } else {
                // Modern panels fade in and out.
                col = mix(off, col, open);
            }
            // The light of the room on the glass.
            float gloss = smoothstep(0.35, 0.0, abs(UV.x * 0.8 + UV.y * 0.6 - 0.45)) * 0.07 * reflection;
            col += vec3(gloss) * (screen ? 1.0 : 0.0);
            ALBEDO = col;
        }
        """;

    /// <summary>The model's name in the program's language.</summary>
    private static string TelevisionName(TelevisionStyle style, Func<string, string, string> t) => style switch
    {
        TelevisionStyle.CrtWide => t("CRT panorámico 16:9", "Widescreen 16:9 CRT"),
        TelevisionStyle.Crt => t("CRT de tubo 4:3", "4:3 tube CRT"),
        TelevisionStyle.Wood => t("CRT 4:3 con mueble de madera", "4:3 CRT in a wooden cabinet"),
        TelevisionStyle.Lcd => "LCD",
        _ => "OLED"
    };

    private sealed class ShelfTelevision
    {
        private const float PowerOnSeconds = 0.6f, PowerOffSeconds = 0.55f;
        private readonly ShaderMaterial _screen;
        private readonly bool _animate;
        private readonly VideoPreferences _preferences;
        private readonly Node3D _root;
        private Tween? _power;
        private Texture2D? _shown;

        public ShelfTelevision(Node3D room, VideoPreferences preferences, bool contrast, bool reduceMotion, Material stand, float back, Node3D? model = null)
        {
            _preferences = preferences;
            _animate = preferences.PowerAnimation && !reduceMotion;
            _root = new Node3D { Name = "ShelfTelevisionSet" };
            room.AddChild(_root);
            var style = preferences.Television;
            bool tube = style.IsTube();
            var dark = PhysicalMaterial(new Color("17181b"), contrast, 0.35f);
            var shellColor = PhysicalMaterial(new Color(style == TelevisionStyle.CrtWide ? "2b2d31" : "34353a"), contrast, 0.45f);
            var wood = PhysicalMaterial(new Color("6b4a2b"), contrast, 0.7f);
            var silver = PhysicalMaterial(new Color("a3a6ad"), contrast, 0.3f);
            var grille = PhysicalMaterial(new Color("0d0d0f"), contrast, 0.9f);
            const float x = -7.5f, standTop = 4.5f, standDepth = 5.2f;
            float standZ = back + 0.2f + standDepth / 2;
            BuildStand(_root, stand, dark, new Vector3(x, 0, standZ), new Vector3(14f, standTop, standDepth));
            _screen = new ShaderMaterial();
            using (var shader = new Shader { Code = TelevisionShader })
                _screen.Shader = shader;
            _screen.SetShaderParameter("tube", tube);
            _screen.SetShaderParameter("curvature", tube && preferences.Curvature ? 1f : 0f);
            _screen.SetShaderParameter("scanlines", tube && preferences.Scanlines ? 1f : 0f);
            _screen.SetShaderParameter("phosphor", tube && preferences.Phosphor ? 1f : 0f);
            _screen.SetShaderParameter("vignette", tube && preferences.Vignette ? 1f : 0f);
            _screen.SetShaderParameter("sharpness", !tube && preferences.Sharpness ? 1f : 0f);
            // Tube glass always catches a little light; on a panel it is the user's choice.
            _screen.SetShaderParameter("reflection", contrast ? 0f : tube ? 0.6f : preferences.Reflection ? 1f : 0f);
            _screen.SetShaderParameter("off_color", contrast ? Colors.Black : tube ? new Color("1b1f1e") : new Color("040506"));
            // A television from a community package (contract in docs/ARCHITECTURE.md): scaled to the stand, with a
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
                    Style = style;
                    _screen.SetShaderParameter("tube", false);
                    _screen.SetShaderParameter("screen_aspect", shown.X / Math.Max(0.0001f, shown.Y));
                    return;
                }
                GD.Print("Package television ignored: it needs a mesh named Screen.");
                model.Free();
            }
            // front: the face with the screen; tubeSize: the tapered rear that holds the tube (none on panels).
            Vector3 front, tubeSize = Vector3.Zero, screen;
            Vector3 offset = Vector3.Zero;
            Material shell = shellColor;
            float lift = 0.05f;
            switch (style)
            {
                case TelevisionStyle.CrtWide:
                    // A 36-inch widescreen tube set, with the speakers under the screen.
                    front = new Vector3(9.6f, 6.4f, 1.6f);
                    tubeSize = new Vector3(7.0f, 5.0f, 4.4f);
                    screen = new Vector3(8.0f, 4.5f, 0);
                    offset = new Vector3(0, 0.55f, 0);
                    break;
                case TelevisionStyle.Crt:
                    front = new Vector3(8.0f, 6.8f, 1.6f);
                    tubeSize = new Vector3(6.2f, 5.4f, 4.0f);
                    screen = new Vector3(6.4f, 4.8f, 0);
                    offset = new Vector3(0, 0.35f, 0);
                    break;
                case TelevisionStyle.Wood:
                    front = new Vector3(11.4f, 8.2f, 1.8f);
                    tubeSize = new Vector3(8.4f, 6.4f, 4.0f);
                    screen = new Vector3(7.6f, 5.7f, 0);
                    offset = new Vector3(-1.4f, 0.3f, 0);
                    shell = wood;
                    break;
                case TelevisionStyle.Lcd:
                    front = new Vector3(12.6f, 7.6f, 0.7f);
                    screen = new Vector3(11.4f, 6.4f, 0);
                    lift = 1.1f;
                    shell = dark;
                    break;
                default:
                    // OLED: a sheet of glass a few millimetres thick on a low bar.
                    front = new Vector3(12.2f, 6.9f, 0.12f);
                    screen = new Vector3(12.0f, 6.75f, 0);
                    lift = 0.7f;
                    shell = dark;
                    break;
            }
            float depthTotal = front.Z + tubeSize.Z;
            float rear = back + 0.45f;
            float frontZ = rear + depthTotal - front.Z / 2;
            if (!tube)
                frontZ = standZ - 0.4f;
            float centerY = standTop + lift + front.Y / 2;
            var television = ShelfBox(_root, "ShelfTelevision", front, new Vector3(x, centerY, frontZ), shell);
            television.SetMeta("style", (int)style);
            if (tube)
            {
                // The rear narrows towards the back, where the tube's neck sits.
                var neck = ShelfBox(television, "ShelfTelevisionTube", tubeSize, new Vector3(0, -0.2f, -front.Z / 2 - tubeSize.Z / 2), shell);
                ShelfBox(neck, "ShelfTelevisionNeck", new Vector3(tubeSize.X * 0.55f, tubeSize.Y * 0.6f, 1.2f), new Vector3(0, 0.2f, -tubeSize.Z / 2 - 0.6f), shell);
                ShelfBox(television, "ShelfTelevisionBezel", new Vector3(screen.X + 0.7f, screen.Y + 0.7f, 0.06f), offset + new Vector3(0, 0, front.Z / 2 + 0.02f), dark);
                if (style == TelevisionStyle.CrtWide)
                {
                    // Speaker grilles left and right under the screen, a silver strip and the power light.
                    for (int side = -1; side <= 1; side += 2)
                        ShelfBox(television, $"ShelfTelevisionSpeaker{(side < 0 ? "Left" : "Right")}", new Vector3(3.0f, 0.7f, 0.04f),
                            new Vector3(side * 2.6f, -front.Y / 2 + 0.55f, front.Z / 2 + 0.02f), grille);
                    ShelfBox(television, "ShelfTelevisionTrim", new Vector3(front.X - 0.2f, 0.12f, 0.05f), new Vector3(0, -front.Y / 2 + 1.05f, front.Z / 2 + 0.02f), silver);
                    ShelfBox(television, "ShelfTelevisionLed", new Vector3(0.12f, 0.12f, 0.05f), new Vector3(0, -front.Y / 2 + 0.55f, front.Z / 2 + 0.03f),
                        PhysicalMaterial(new Color("c0392b"), contrast, 0.2f));
                }
                if (style == TelevisionStyle.Wood)
                    for (int knob = 0; knob < 2; knob++)
                    {
                        using var mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.2f };
                        television.AddChild(new MeshInstance3D
                        {
                            Name = $"ShelfTelevisionKnob{knob}", Mesh = mesh, MaterialOverride = silver,
                            Position = new Vector3(front.X / 2 - 1.5f, 1.2f - knob * 1.4f, front.Z / 2 + 0.05f), RotationDegrees = new Vector3(90, 0, 0)
                        });
                    }
            }
            else if (style == TelevisionStyle.Lcd)
            {
                ShelfBox(_root, "ShelfTelevisionFoot", new Vector3(4f, 0.15f, 2.2f), new Vector3(x, standTop + 0.08f, frontZ - 0.2f), silver);
                ShelfBox(_root, "ShelfTelevisionPost", new Vector3(0.8f, 1.0f, 0.3f), new Vector3(x, standTop + 0.6f, frontZ - 0.45f), silver);
            }
            else
            {
                // The OLED's thicker lower module and its low bar.
                ShelfBox(television, "ShelfTelevisionModule", new Vector3(front.X * 0.9f, front.Y * 0.45f, 0.4f), new Vector3(0, -front.Y * 0.22f, -0.26f), dark);
                ShelfBox(_root, "ShelfTelevisionBar", new Vector3(front.X * 0.7f, 0.12f, 1.8f), new Vector3(x, standTop + 0.06f, frontZ - 0.3f), silver);
                ShelfBox(_root, "ShelfTelevisionPost", new Vector3(1.2f, lift, 0.3f), new Vector3(x, standTop + lift / 2, frontZ - 0.35f), silver);
            }
            _screen.SetShaderParameter("screen_aspect", screen.X / screen.Y);
            // Tube glass is a curved surface: a subdivided quad bent by the shader.
            using var quad = new PlaneMesh
            {
                Size = new Vector2(screen.X, screen.Y), Orientation = PlaneMesh.OrientationEnum.Z,
                SubdivideWidth = tube ? 24 : 0, SubdivideDepth = tube ? 16 : 0
            };
            _screen.SetShaderParameter("bulge", tube ? (preferences.Curvature ? 0.28f : 0.08f) : 0f);
            Screen = new MeshInstance3D
            {
                Name = "ShelfTelevisionScreen", Mesh = quad, MaterialOverride = _screen,
                Position = offset + new Vector3(0, 0, front.Z / 2 + 0.06f)
            };
            television.AddChild(Screen);
            Center = television.Position + Screen.Position;
            ScreenSize = new Vector2(screen.X, screen.Y);
            Body = new Vector3(front.X, front.Y, depthTotal);
            Style = style;
        }

        /// <summary>The low wooden unit: a top, sides, a shelf with a console on it, a back and four short legs.</summary>
        private static void BuildStand(Node3D root, Material wood, Material dark, Vector3 foot, Vector3 size)
        {
            const float board = 0.3f, legs = 0.5f;
            var unit = new Node3D { Name = "ShelfTelevisionStand", Position = foot };
            root.AddChild(unit);
            ShelfBox(unit, "ShelfTelevisionStandTop", new Vector3(size.X, board, size.Z), new Vector3(0, size.Y - board / 2, 0), wood);
            ShelfBox(unit, "ShelfTelevisionStandBottom", new Vector3(size.X, board, size.Z), new Vector3(0, legs + board / 2, 0), wood);
            for (int side = -1; side <= 1; side += 2)
                ShelfBox(unit, $"ShelfTelevisionStandSide{(side < 0 ? "Left" : "Right")}", new Vector3(board, size.Y - legs, size.Z),
                    new Vector3(side * (size.X - board) / 2, legs + (size.Y - legs) / 2, 0), wood);
            ShelfBox(unit, "ShelfTelevisionStandMiddle", new Vector3(board, size.Y - legs - board * 2, size.Z - 0.2f), new Vector3(0, legs + (size.Y - legs) / 2, 0), wood);
            ShelfBox(unit, "ShelfTelevisionStandBack", new Vector3(size.X, size.Y - legs, 0.12f), new Vector3(0, legs + (size.Y - legs) / 2, -size.Z / 2 + 0.06f), wood);
            ShelfBox(unit, "ShelfTelevisionStandShelf", new Vector3(size.X / 2 - board * 1.5f, board * 0.7f, size.Z - 0.3f),
                new Vector3(-size.X / 4, legs + (size.Y - legs) / 2, 0), wood);
            ShelfBox(unit, "ShelfTelevisionConsole", new Vector3(3.2f, 0.7f, 2.6f), new Vector3(size.X / 4, legs + board + 0.35f, 0), dark);
            for (int corner = 0; corner < 4; corner++)
                ShelfBox(unit, $"ShelfTelevisionStandLeg{corner}", new Vector3(0.4f, legs, 0.4f),
                    new Vector3((corner % 2 == 0 ? -1 : 1) * (size.X / 2 - 0.4f), legs / 2, (corner < 2 ? -1 : 1) * (size.Z / 2 - 0.4f)), wood);
        }

        public MeshInstance3D Screen { get; }
        /// <summary>The middle of the screen in room coordinates, for the camera.</summary>
        public Vector3 Center { get; }
        public Vector2 ScreenSize { get; }
        public Vector3 Body { get; }
        public TelevisionStyle Style { get; }
        public bool On { get; private set; }
        public Texture2D? Picture => _shown;
        /// <summary>The screen's power, from 0 (off) to 1 (on), for the checks.</summary>
        public float Power => (float)_screen.GetShaderParameter("power");
        public bool Closing => _screen.GetShaderParameter("closing").AsBool();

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
                Switch(0f, () =>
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
                _screen.SetShaderParameter("texel", new Vector2(1f / Math.Max(1, texture.GetWidth()), 1f / Math.Max(1, texture.GetHeight())));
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
                Switch(1f, null);
            }
        }

        private void Switch(float target, Action? done)
        {
            _power?.Kill();
            _screen.SetShaderParameter("closing", target < 0.5f);
            if (!_animate)
            {
                _screen.SetShaderParameter("power", target);
                done?.Invoke();
                return;
            }
            float from = (float)_screen.GetShaderParameter("power");
            _power = _root.CreateTween();
            _power.TweenMethod(Callable.From<float>(value => _screen.SetShaderParameter("power", value)), from, target,
                target > 0.5f ? PowerOnSeconds : PowerOffSeconds).SetTrans(Tween.TransitionType.Sine);
            if (done is not null)
                _power.TweenCallback(Callable.From(done));
        }
    }
}

public partial class ProfilesScreen
{
    /// <summary>The television's model, its unit, its screen effects and aspect, saved with the profile's video preferences.</summary>
    private PopupPanel ShowTelevisionLook(LauncherProfile active, Control opener, Action saved)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ShelfTelevisionLook", T("Televisor", "Television"), opener);
        var fields = new List<BaseButton>();
        var styles = TelevisionStyles.Ordered;
        var style = ShelfChoice(body, "ShelfTelevisionStyle", T("Modelo", "Model"), Math.Max(0, styles.ToList().IndexOf(preferences.Television)),
            [.. styles.Select(item => TelevisionName(item, T))]);
        fields.Add(style);
        var peeks = new List<Func<ShelfSurface>>();
        var stand = SurfaceEditor(body, "TelevisionStand", T("Mueble del televisor", "Television unit"), preferences.Stand, fields, peeks);
        var aspect = ShelfChoice(body, "ShelfTelevisionAspect", T("Relación de aspecto", "Aspect ratio"), (int)preferences.Aspect,
            T("Automática (la del vídeo)", "Automatic (the video's own)"), "16:9", "4:3");
        fields.Add(aspect);
        CheckBox Check(string name, string text, bool value)
        {
            var box = new CheckBox { Name = name, Text = text, ButtonPressed = value };
            body.AddChild(box);
            fields.Add(box);
            return box;
        }
        body.AddChild(new Label { Text = T("Efectos de los televisores de tubo", "Tube television effects") });
        var curvature = Check("ShelfTelevisionCurvature", T("Pantalla curvada", "Curved screen"), preferences.Curvature);
        var scanlines = Check("ShelfTelevisionScanlines", T("Líneas de barrido", "Scanlines"), preferences.Scanlines);
        var phosphor = Check("ShelfTelevisionPhosphor", T("Máscara de fósforo", "Phosphor mask"), preferences.Phosphor);
        var vignette = Check("ShelfTelevisionVignette", T("Esquinas más oscuras", "Darker corners"), preferences.Vignette);
        body.AddChild(new Label { Text = T("Efectos de los televisores modernos", "Modern television effects") });
        var sharpness = Check("ShelfTelevisionSharpness", T("Nitidez", "Sharpness"), preferences.Sharpness);
        var reflection = Check("ShelfTelevisionReflection", T("Reflejo en el cristal", "Reflection on the glass"), preferences.Reflection);
        var power = Check("ShelfTelevisionPower", T("Animación de encendido y apagado", "Power on and off animation"), preferences.PowerAnimation);
        var status = new Label { Name = "ShelfTelevisionStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        VideoPreferences Chosen(ShelfSurface unit) => _database.GetVideoPreferences(active.Id) with
        {
            Television = styles[Math.Clamp(style.Selected, 0, styles.Count - 1)],
            Stand = unit,
            Aspect = (TelevisionAspect)Math.Max(0, aspect.Selected),
            Curvature = curvature.ButtonPressed,
            Scanlines = scanlines.ButtonPressed,
            Phosphor = phosphor.ButtonPressed,
            Vignette = vignette.ButtonPressed,
            Sharpness = sharpness.ButtonPressed,
            Reflection = reflection.ButtonPressed,
            PowerAnimation = power.ButtonPressed
        };
        LivePreview(dialog, body, apply, () =>
        {
            _database.SaveVideoPreferences(active.Id, Chosen(peeks[0]()));
            saved();
        }, () =>
        {
            _database.SaveVideoPreferences(active.Id, preferences);
            saved();
        });
        apply.Pressed += () =>
        {
            try
            {
                _database.SaveVideoPreferences(active.Id, _database.GetVideoPreferences(active.Id) with
                {
                    Television = styles[Math.Clamp(style.Selected, 0, styles.Count - 1)],
                    Stand = stand(),
                    Aspect = (TelevisionAspect)Math.Max(0, aspect.Selected),
                    Curvature = curvature.ButtonPressed,
                    Scanlines = scanlines.ButtonPressed,
                    Phosphor = phosphor.ButtonPressed,
                    Vignette = vignette.ButtonPressed,
                    Sharpness = sharpness.ButtonPressed,
                    Reflection = reflection.ButtonPressed,
                    PowerAnimation = power.ButtonPressed
                });
                dialog.Hide();
                saved();
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                    : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
            }
        };
        SetPreferencesFocus(apply, cancel, [.. fields]);
        OpenPreferencesDialog(dialog, new Vector2I(620, 640), style);
        return dialog;
    }
}
