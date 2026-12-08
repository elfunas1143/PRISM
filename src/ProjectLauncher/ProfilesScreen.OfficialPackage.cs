using System.Text;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Builds the official community package from code: original models (two televisions and a turntable exported to
/// GLB), images, templates, materials and widgets, all public domain (CC0). scripts/Package.ps1 places it in
/// <c>packages/</c> next to the program, and the launcher installs it on start.
/// </summary>
public partial class ProfilesScreen
{
    public const string OfficialPackageId = "projectlauncher.official";

    private static bool BuildOfficialPackage(string path)
    {
        try
        {
            var files = new Dictionary<string, byte[]>
            {
                ["models/tv-portable.glb"] = ExportGlb(PortableTelevision()),
                ["models/tv-studio.glb"] = ExportGlb(StudioMonitor()),
                ["models/turntable-suitcase.glb"] = ExportGlb(SuitcaseTurntable()),
                ["art/stars.png"] = StarsImage().SavePngToBuffer(),
                ["art/sunset-poster.png"] = SunsetPoster().SavePngToBuffer(),
                ["art/wood-grain.png"] = WoodGrain().SavePngToBuffer(),
                ["art/dots.png"] = Dots().SavePngToBuffer()
            };
            void Widget(string file, WidgetDefinition widget) => files[file] = Encoding.UTF8.GetBytes(widget.Validated().ToJson());
            Widget("widgets/clock-large.json", new WidgetDefinition("Reloj grande / Large clock", 384, 192, "#10141c",
            [
                new WidgetElement("rect", 0, 0, 1, 0.06f, Color: "#f3ae65"),
                new WidgetElement("text", 0.04f, 0.12f, 0.92f, 0.52f, "{time}", 72, "#ffffff", "center"),
                new WidgetElement("text", 0.04f, 0.66f, 0.92f, 0.26f, "{weekday} · {date}", 22, "#f3ae65", "center")
            ]));
            Widget("widgets/player-card.json", new WidgetDefinition("Tarjeta de jugador / Player card", 384, 192, "#1b2a4a",
            [
                new WidgetElement("rect", 0.03f, 0.06f, 0.94f, 0.88f, Color: "#24375f", Radius: 18),
                new WidgetElement("text", 0.07f, 0.1f, 0.86f, 0.3f, "{profile}", 36, "#ffffff", "left"),
                new WidgetElement("text", 0.07f, 0.42f, 0.86f, 0.22f, "▶ {last_game}", 20, "#cfd8ea", "left"),
                new WidgetElement("text", 0.07f, 0.66f, 0.86f, 0.22f, "⏱ {play_time}", 20, "#f3ae65", "left")
            ]));
            Widget("widgets/now-playing.json", new WidgetDefinition("Ahora suena / Now playing", 384, 128, "#000000cc",
            [
                new WidgetElement("image", 0.02f, 0.1f, 0.2f, 0.8f, File: "art/stars.png"),
                new WidgetElement("text", 0.25f, 0.08f, 0.72f, 0.38f, "♪", 30, "#f3ae65", "left"),
                new WidgetElement("text", 0.25f, 0.45f, 0.72f, 0.45f, "{music}", 22, "#ffffff", "left")
            ]));
            var manifest = new PackageManifest(OfficialPackageId, "Project Launcher: contenido oficial / official content", "Project Launcher", "1.1.0", "CC0-1.0",
            [
                new PackageResource(PackageResourceType.Television, "Televisor portátil / Portable television", "models/tv-portable.glb"),
                new PackageResource(PackageResourceType.Television, "Monitor de estudio / Studio monitor", "models/tv-studio.glb"),
                new PackageResource(PackageResourceType.Turntable, "Tornamesa de maleta / Suitcase turntable", "models/turntable-suitcase.glb"),
                new PackageResource(PackageResourceType.Template, "Medianoche / Midnight", "art/dots.png", For: "virtual-case", Color: "#1b2a4a", TextColor: "#f2f2f2"),
                new PackageResource(PackageResourceType.Template, "Blanco clásico / Classic white", For: "virtual-case", Color: "#ecebe6", TextColor: "#202020"),
                new PackageResource(PackageResourceType.Template, "Sepia", For: "booklet", Color: "#e9dcc0", TextColor: "#3b2a1a"),
                new PackageResource(PackageResourceType.Material, "Nogal / Walnut", Material: "wood", Color: "#5b3a22", Texture: "art/wood-grain.png"),
                new PackageResource(PackageResourceType.Material, "Laca roja / Red lacquer", Material: "lacquer", Color: "#8c1c1c"),
                new PackageResource(PackageResourceType.Material, "Pizarra / Slate", Material: "stone", Color: "#4a4f55"),
                new PackageResource(PackageResourceType.Material, "Terciopelo verde / Green velvet", Material: "fabric", Color: "#24513a"),
                new PackageResource(PackageResourceType.Decoration, "Estrellas / Stars", "art/stars.png"),
                new PackageResource(PackageResourceType.Decoration, "Póster del atardecer / Sunset poster", "art/sunset-poster.png"),
                new PackageResource(PackageResourceType.Widget, "Reloj grande / Large clock", "widgets/clock-large.json"),
                new PackageResource(PackageResourceType.Widget, "Tarjeta de jugador / Player card", "widgets/player-card.json"),
                new PackageResource(PackageResourceType.Widget, "Ahora suena / Now playing", "widgets/now-playing.json")
            ],
            "Recursos originales generados por código para Project Launcher; dominio público (CC0 1.0). / Original resources generated in code for Project Launcher; public domain (CC0 1.0).",
            "Televisores, tornamesa, plantillas, materiales, decoraciones y widgets de ejemplo. / Televisions, a turntable, templates, materials, decorations and sample widgets.",
            LauncherVersion.Text);
            PackageStore.Write(path, manifest, files);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or PackageRejectedException)
        {
            GD.PushError($"Official package failed ({error.Message}).");
            return false;
        }
    }

    /// <summary>
    /// Development aid (--render-official-models): renders each official model from three quarters to a PNG, to review
    /// the modelling. Needs a window; it does not run in the tests.
    /// </summary>
    private async Task RenderOfficialModels(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, build) in new (string, Func<Node3D>)[] { ("tv-portable", PortableTelevision), ("tv-studio", StudioMonitor), ("turntable-suitcase", SuitcaseTurntable) })
        {
            var viewport = new SubViewport { Size = new Vector2I(960, 720), TransparentBg = false, Msaa3D = Viewport.Msaa.Msaa4X, OwnWorld3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(viewport);
            var environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("2b2f36"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8a93a3"), AmbientLightEnergy = 0.6f };
            viewport.AddChild(new WorldEnvironment { Environment = environment });
            viewport.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40, 35, 0), LightEnergy = 1.4f, ShadowEnabled = true });
            viewport.AddChild(new OmniLight3D { Position = new Vector3(-0.6f, 0.5f, 0.8f), LightEnergy = 0.6f, OmniRange = 3 });
            var model = build();
            viewport.AddChild(model);
            var bounds = ModelBounds(model) ?? new Aabb(new Vector3(-0.2f, 0, -0.2f), new Vector3(0.4f, 0.4f, 0.4f));
            var centre = bounds.GetCenter();
            float distance = bounds.Size.Length() * 1.35f;
            var camera = new Camera3D { Fov = 35, Current = true };
            viewport.AddChild(camera);
            camera.LookAtFromPosition(centre + new Vector3(0.55f, 0.42f, 0.75f).Normalized() * distance, centre, Vector3.Up);
            for (int frame = 0; frame < 8; frame++)
                await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            viewport.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
            viewport.QueueFree();
        }
        GD.Print("PROJECT_LAUNCHER_MODELS_RENDERED");
        GetTree().Quit();
    }

    private static byte[] ExportGlb(Node3D root)
    {
        try
        {
            var document = new GltfDocument();
            var state = new GltfState();
            if (document.AppendFromScene(root, state) != Error.Ok)
                throw new InvalidOperationException($"{root.Name} could not be exported");
            byte[] bytes = document.GenerateBuffer(state);
            if (bytes.Length == 0)
                throw new InvalidOperationException($"{root.Name} produced an empty GLB");
            return bytes;
        }
        finally
        {
            root.Free();
        }
    }

    private static StandardMaterial3D OfficialMaterial(string html, float roughness = 0.5f, float metallic = 0, Image? texture = null,
        float emission = 0) =>
        new()
        {
            AlbedoColor = Color.FromHtml(html), Roughness = roughness, Metallic = metallic,
            AlbedoTexture = texture is null ? null : ImageTexture.CreateFromImage(texture),
            EmissionEnabled = emission > 0, Emission = Color.FromHtml(html), EmissionEnergyMultiplier = emission
        };

    /// <summary>A box; with a bevel radius its edges and corners are rounded (see <see cref="RoundedBox"/>).</summary>
    private static MeshInstance3D OfficialBox(Node3D parent, string name, Vector3 size, Vector3 position, Material material, float bevel = 0)
    {
        Mesh shape = bevel > 0 ? RoundedBox(size, bevel, 4, material) : new BoxMesh { Size = size, Material = material };
        var mesh = new MeshInstance3D { Name = name, Mesh = shape, Position = position };
        parent.AddChild(mesh);
        return mesh;
    }

    /// <summary>
    /// A box with rounded edges and corners: each face is a grid whose outer band is pushed onto a quarter circle of
    /// the given radius, with smooth normals and one UV square per face.
    /// </summary>
    private static ArrayMesh RoundedBox(Vector3 size, float radius, int segments, Material material)
    {
        var half = size / 2;
        radius = Math.Min(radius, Math.Min(half.X, Math.Min(half.Y, half.Z)) * 0.95f);
        var inner = half - new Vector3(radius, radius, radius);
        static float[] Coordinates(float half, float radius, int segments)
        {
            var values = new List<float>();
            for (int step = 0; step <= segments; step++)
                values.Add(-half + radius * step / segments);
            for (int step = 0; step <= segments; step++)
                values.Add(half - radius + radius * step / segments);
            return [.. values];
        }
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(material);
        Vector3[] axes = [Vector3.Right, Vector3.Up, Vector3.Back];
        foreach (var normal in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var along = axes.Where(axis => Mathf.IsZeroApprox(axis.Dot(normal))).ToArray();
            Vector3 u = along[0], v = along[1];
            float[] us = Coordinates(Math.Abs(u.Dot(half)), radius, segments), vs = Coordinates(Math.Abs(v.Dot(half)), radius, segments);
            var points = new Vector3[us.Length, vs.Length];
            var normals = new Vector3[us.Length, vs.Length];
            for (int i = 0; i < us.Length; i++)
            for (int j = 0; j < vs.Length; j++)
            {
                var point = normal * Math.Abs(normal.Dot(half)) + u * us[i] + v * vs[j];
                var core = point.Clamp(-inner, inner);
                var direction = (point - core).Normalized();
                if (direction.IsZeroApprox())
                    direction = normal;
                points[i, j] = core + direction * radius;
                normals[i, j] = direction;
            }
            void Corner(int i, int j)
            {
                tool.SetNormal(normals[i, j]);
                // UVs follow the position on the face, so a texture is not stretched across the flat centre.
                tool.SetUV(new Vector2((us[i] - us[0]) / (us[^1] - us[0]), 1 - (vs[j] - vs[0]) / (vs[^1] - vs[0])));
                tool.AddVertex(points[i, j]);
            }
            for (int i = 0; i < us.Length - 1; i++)
            for (int j = 0; j < vs.Length - 1; j++)
            {
                // Godot's front faces wind clockwise seen from outside.
                bool flip = (points[i + 1, j] - points[i, j]).Cross(points[i, j + 1] - points[i, j]).Dot(normal) > 0;
                (int, int)[] first = flip ? [(i, j), (i, j + 1), (i + 1, j)] : [(i, j), (i + 1, j), (i, j + 1)];
                (int, int)[] second = flip ? [(i + 1, j), (i, j + 1), (i + 1, j + 1)] : [(i + 1, j), (i + 1, j + 1), (i, j + 1)];
                foreach (var (a, b) in first.Concat(second))
                    Corner(a, b);
            }
        }
        tool.Index();
        tool.GenerateTangents();
        return tool.Commit();
    }

    private static MeshInstance3D OfficialCylinder(Node3D parent, string name, float radius, float height, Vector3 position, Vector3 rotation,
        Material material, float bottom = -1)
    {
        var mesh = new MeshInstance3D
        {
            Name = name,
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = bottom < 0 ? radius : bottom, Height = height, RadialSegments = 48, Material = material },
            Position = position, RotationDegrees = rotation
        };
        parent.AddChild(mesh);
        return mesh;
    }

    /// <summary>A knob: a slightly tapered cylinder with a white mark showing its position.</summary>
    private static void Knob(Node3D parent, string name, float radius, Vector3 position, Material body, Material mark, float turn)
    {
        var knob = new Node3D { Name = name, Position = position, RotationDegrees = new Vector3(0, 0, turn) };
        parent.AddChild(knob);
        OfficialCylinder(knob, $"{name}Body", radius, 0.018f, Vector3.Zero, new Vector3(90, 0, 0), body, radius * 1.12f);
        OfficialBox(knob, $"{name}Mark", new Vector3(radius * 0.18f, radius * 0.8f, 0.002f), new Vector3(0, radius * 0.45f, 0.0095f), mark);
    }

    /// <summary>A row of slots: ventilation or a speaker grille.</summary>
    private static void Slots(Node3D parent, string name, int count, Vector3 slot, Vector3 first, Vector3 step, Material material)
    {
        for (int index = 0; index < count; index++)
            OfficialBox(parent, $"{name}{index}", slot, first + step * index, material);
    }

    /// <summary>
    /// A small 1980s portable television, in metres: 36 × 30 × 28 cm. Rounded orange shell, recessed bezel with the
    /// screen, channel and volume knobs with marks, a speaker grille, a red power light, carrying handle, telescopic
    /// antennas, back vents and rubber feet.
    /// </summary>
    private static Node3D PortableTelevision()
    {
        var root = new Node3D { Name = "PortableTelevision" };
        var shell = OfficialMaterial("#d8682a", 0.38f);
        var trim = OfficialMaterial("#efe6d6", 0.5f);
        var dark = OfficialMaterial("#1b1c20", 0.55f);
        var rubber = OfficialMaterial("#0e0e10", 0.9f);
        var metal = OfficialMaterial("#c9ccd2", 0.18f, 0.9f);
        var white = OfficialMaterial("#f4f4f4", 0.4f);
        OfficialBox(root, "Body", new Vector3(0.36f, 0.30f, 0.28f), new Vector3(0, 0.15f, 0), shell, bevel: 0.025f);
        OfficialBox(root, "FrontPlate", new Vector3(0.34f, 0.27f, 0.012f), new Vector3(0, 0.152f, 0.136f), trim, bevel: 0.012f);
        OfficialBox(root, "Bezel", new Vector3(0.262f, 0.202f, 0.012f), new Vector3(-0.035f, 0.16f, 0.142f), dark, bevel: 0.016f);
        var screen = new MeshInstance3D
        {
            Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.236f, 0.177f), Material = OfficialMaterial("#05070a", 0.08f) },
            Position = new Vector3(-0.035f, 0.16f, 0.1485f)
        };
        root.AddChild(screen);
        Knob(root, "KnobChannel", 0.019f, new Vector3(0.135f, 0.228f, 0.146f), dark, white, -35);
        Knob(root, "KnobVolume", 0.015f, new Vector3(0.135f, 0.172f, 0.146f), dark, white, 50);
        Slots(root, "Grille", 5, new Vector3(0.05f, 0.004f, 0.004f), new Vector3(0.135f, 0.125f, 0.143f), new Vector3(0, -0.011f, 0), dark);
        OfficialBox(root, "PowerLight", new Vector3(0.008f, 0.004f, 0.004f), new Vector3(0.115f, 0.06f, 0.143f), OfficialMaterial("#ff3b2f", 0.3f, emission: 2.5f), bevel: 0.0015f);
        OfficialBox(root, "PowerSwitch", new Vector3(0.022f, 0.01f, 0.008f), new Vector3(0.148f, 0.06f, 0.143f), metal, bevel: 0.003f);
        OfficialBox(root, "Handle", new Vector3(0.25f, 0.018f, 0.032f), new Vector3(0, 0.334f, 0), dark, bevel: 0.008f);
        OfficialBox(root, "HandleLeft", new Vector3(0.022f, 0.036f, 0.032f), new Vector3(-0.115f, 0.315f, 0), dark, bevel: 0.006f);
        OfficialBox(root, "HandleRight", new Vector3(0.022f, 0.036f, 0.032f), new Vector3(0.115f, 0.315f, 0), dark, bevel: 0.006f);
        OfficialCylinder(root, "AntennaBase", 0.012f, 0.012f, new Vector3(0, 0.305f, -0.09f), Vector3.Zero, metal);
        OfficialCylinder(root, "AntennaLeft", 0.0028f, 0.32f, new Vector3(-0.066f, 0.445f, -0.09f), new Vector3(0, 0, 25), metal, 0.0042f);
        OfficialCylinder(root, "AntennaRight", 0.0028f, 0.32f, new Vector3(0.066f, 0.445f, -0.09f), new Vector3(0, 0, -25), metal, 0.0042f);
        Slots(root, "BackVent", 8, new Vector3(0.2f, 0.006f, 0.004f), new Vector3(0, 0.23f, -0.139f), new Vector3(0, -0.016f, 0), dark);
        foreach (var (x, z) in new[] { (-0.14f, 0.1f), (0.14f, 0.1f), (-0.14f, -0.1f), (0.14f, -0.1f) })
            OfficialCylinder(root, $"Foot{(x < 0 ? "L" : "R")}{(z < 0 ? "B" : "F")}", 0.014f, 0.008f, new Vector3(x, -0.003f, z), Vector3.Zero, rubber);
        return root;
    }

    /// <summary>
    /// A broadcast-style studio monitor with a 4:3 tube, 42 × 36 × 40 cm: rounded graphite shell, brushed metal rack
    /// frame with screws, recessed bezel, a tally light, a labelled row of buttons and back vents.
    /// </summary>
    private static Node3D StudioMonitor()
    {
        var root = new Node3D { Name = "StudioMonitor" };
        var shell = OfficialMaterial("#3a3d44", 0.5f, 0.15f);
        var frame = OfficialMaterial("#a8acb4", 0.32f, 0.85f, BrushedMetal());
        var dark = OfficialMaterial("#121316", 0.55f);
        var screw = OfficialMaterial("#d9dbe0", 0.25f, 0.95f);
        var labels = OfficialMaterial("#e9e9e9", 0.5f);
        OfficialBox(root, "Body", new Vector3(0.40f, 0.34f, 0.40f), new Vector3(0, 0.18f, -0.01f), shell, bevel: 0.02f);
        OfficialBox(root, "Frame", new Vector3(0.44f, 0.36f, 0.016f), new Vector3(0, 0.18f, 0.198f), frame, bevel: 0.006f);
        OfficialBox(root, "Bezel", new Vector3(0.336f, 0.262f, 0.012f), new Vector3(0, 0.2f, 0.206f), dark, bevel: 0.012f);
        root.AddChild(new MeshInstance3D
        {
            Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.30f, 0.225f), Material = OfficialMaterial("#05070a", 0.08f) },
            Position = new Vector3(0, 0.2f, 0.2125f)
        });
        foreach (var (x, y) in new[] { (-0.205f, 0.33f), (0.205f, 0.33f), (-0.205f, 0.03f), (0.205f, 0.03f) })
            OfficialCylinder(root, $"Screw{(x < 0 ? "L" : "R")}{(y > 0.1f ? "T" : "B")}", 0.0055f, 0.004f, new Vector3(x, y, 0.207f), new Vector3(90, 0, 0), screw);
        OfficialBox(root, "Tally", new Vector3(0.05f, 0.008f, 0.004f), new Vector3(0, 0.345f, 0.207f), OfficialMaterial("#ff2d2d", 0.3f, emission: 2f), bevel: 0.002f);
        for (int button = 0; button < 6; button++)
        {
            OfficialBox(root, $"Button{button}", new Vector3(0.032f, 0.014f, 0.012f), new Vector3(-0.15f + button * 0.045f, 0.045f, 0.209f), dark, bevel: 0.003f);
            OfficialBox(root, $"Label{button}", new Vector3(0.024f, 0.003f, 0.002f), new Vector3(-0.15f + button * 0.045f, 0.03f, 0.2065f), labels);
        }
        Slots(root, "BackVent", 10, new Vector3(0.28f, 0.007f, 0.004f), new Vector3(0, 0.29f, -0.211f), new Vector3(0, -0.022f, 0), dark);
        return root;
    }

    /// <summary>
    /// A suitcase record player, 42 × 12 × 33 cm: rounded leatherette case with metal corners, front speaker grilles,
    /// latch and handle, a cream deck with a rubber-matted platter and metal rim (it turns at its top centre), and a
    /// tonearm with counterweight and headshell that pivots at the back right over its rest, plus a speed selector.
    /// </summary>
    private static Node3D SuitcaseTurntable()
    {
        var root = new Node3D { Name = "SuitcaseTurntable" };
        var leather = OfficialMaterial("#7c2a24", 0.8f, 0, Leatherette());
        var cream = OfficialMaterial("#e8dcc4", 0.55f);
        var black = OfficialMaterial("#16171a", 0.45f);
        var rubber = OfficialMaterial("#202124", 0.95f, 0, RubberMat());
        var metal = OfficialMaterial("#c3c6cc", 0.18f, 0.92f);
        var grille = OfficialMaterial("#2a2523", 0.7f, 0, SpeakerGrille());
        OfficialBox(root, "Case", new Vector3(0.42f, 0.10f, 0.33f), new Vector3(0, 0.05f, 0), leather, bevel: 0.018f);
        OfficialBox(root, "Deck", new Vector3(0.396f, 0.008f, 0.306f), new Vector3(0, 0.103f, 0), cream, bevel: 0.004f);
        foreach (var (x, z) in new[] { (-0.2f, 0.155f), (0.2f, 0.155f), (-0.2f, -0.155f), (0.2f, -0.155f) })
            OfficialBox(root, $"Corner{(x < 0 ? "L" : "R")}{(z < 0 ? "B" : "F")}", new Vector3(0.034f, 0.104f, 0.034f), new Vector3(x, 0.05f, z), metal, bevel: 0.01f);
        OfficialBox(root, "GrilleLeft", new Vector3(0.11f, 0.06f, 0.004f), new Vector3(-0.12f, 0.048f, 0.166f), grille, bevel: 0.002f);
        OfficialBox(root, "GrilleRight", new Vector3(0.11f, 0.06f, 0.004f), new Vector3(0.12f, 0.048f, 0.166f), grille, bevel: 0.002f);
        OfficialBox(root, "Latch", new Vector3(0.05f, 0.022f, 0.01f), new Vector3(0, 0.072f, 0.168f), metal, bevel: 0.004f);
        OfficialBox(root, "HandleLeft", new Vector3(0.014f, 0.016f, 0.02f), new Vector3(-0.06f, 0.098f, 0.175f), black, bevel: 0.004f);
        OfficialBox(root, "HandleRight", new Vector3(0.014f, 0.016f, 0.02f), new Vector3(0.06f, 0.098f, 0.175f), black, bevel: 0.004f);
        OfficialBox(root, "Handle", new Vector3(0.13f, 0.014f, 0.016f), new Vector3(0, 0.108f, 0.185f), black, bevel: 0.006f);
        var platter = new Node3D { Name = "Platter", Position = new Vector3(-0.045f, 0.125f, 0) };
        root.AddChild(platter);
        OfficialCylinder(platter, "PlatterRim", 0.152f, 0.012f, new Vector3(0, -0.008f, 0), Vector3.Zero, metal);
        OfficialCylinder(platter, "PlatterDisc", 0.146f, 0.003f, new Vector3(0, -0.0005f, 0), Vector3.Zero, rubber);
        OfficialCylinder(platter, "Spindle", 0.0035f, 0.022f, new Vector3(0, 0.009f, 0), Vector3.Zero, metal);
        OfficialCylinder(root, "ArmRest", 0.004f, 0.03f, new Vector3(0.17f, 0.12f, 0.12f), Vector3.Zero, metal);
        OfficialCylinder(root, "ArmBase", 0.022f, 0.025f, new Vector3(0.17f, 0.12f, -0.12f), Vector3.Zero, metal, 0.026f);
        var arm = new Node3D { Name = "Tonearm", Position = new Vector3(0.17f, 0.135f, -0.12f) };
        root.AddChild(arm);
        OfficialCylinder(arm, "ArmTube", 0.0042f, 0.25f, new Vector3(0, 0, 0.125f), new Vector3(90, 0, 0), metal);
        OfficialCylinder(arm, "Counterweight", 0.012f, 0.022f, new Vector3(0, 0, -0.03f), new Vector3(90, 0, 0), black);
        OfficialBox(arm, "ArmHead", new Vector3(0.02f, 0.008f, 0.034f), new Vector3(0, -0.004f, 0.255f), black, bevel: 0.003f);
        OfficialBox(arm, "Stylus", new Vector3(0.004f, 0.006f, 0.004f), new Vector3(0, -0.011f, 0.262f), metal);
        Knob(root, "SpeedSelector", 0.012f, new Vector3(0.165f, 0.111f, 0.09f), black, OfficialMaterial("#f3ae65", 0.4f), 0);
        root.GetNode<Node3D>("SpeedSelector").RotationDegrees = new Vector3(-90, 0, 0);
        return root;
    }

    private static Image BrushedMetal()
    {
        var image = Image.CreateEmpty(256, 64, false, Image.Format.Rgba8);
        var random = new Random(7);
        for (int y = 0; y < 64; y++)
        {
            float line = 0.86f + (float)random.NextDouble() * 0.14f;
            for (int x = 0; x < 256; x++)
                image.SetPixel(x, y, new Color(line, line, line * 1.01f));
        }
        return image;
    }

    private static Image Leatherette()
    {
        var image = Image.CreateEmpty(128, 128, false, Image.Format.Rgba8);
        var random = new Random(11);
        for (int y = 0; y < 128; y++)
        for (int x = 0; x < 128; x++)
        {
            float grain = 0.82f + (float)random.NextDouble() * 0.18f;
            image.SetPixel(x, y, new Color(grain, grain, grain));
        }
        return image;
    }

    /// <summary>A rubber mat seen from above: fine concentric grooves around the centre.</summary>
    private static Image RubberMat()
    {
        const int size = 256;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - size / 2f, dy = y - size / 2f;
            float ring = (MathF.Sqrt(dx * dx + dy * dy) % 6) < 1.5f ? 0.7f : 1f;
            image.SetPixel(x, y, new Color(ring, ring, ring));
        }
        return image;
    }

    /// <summary>A speaker grille: round perforations on dark cloth.</summary>
    private static Image SpeakerGrille()
    {
        const int width = 440, height = 240, step = 10;
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        image.Fill(Colors.White);
        for (int row = 0, y = step / 2; y < height; row++, y += step)
        for (int x = step / 2 + row % 2 * step / 2; x < width; x += step)
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 2; dx++)
        {
            if (dx * dx + dy * dy <= 5 && x + dx < width && y + dy < height)
                image.SetPixel(x + dx, y + dy, new Color(0.2f, 0.2f, 0.2f));
        }
        image.GenerateMipmaps();
        return image;
    }

    private static Image StarsImage()
    {
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        foreach (var (cx, cy, radius, color) in new[] { (90f, 100f, 70f, "#f3c74a"), (190f, 70f, 36f, "#f3ae65"), (180f, 185f, 48f, "#ffe9a8") })
        {
            var tint = Color.FromHtml(color);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float dx = x - cx, dy = y - cy;
                float distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance > radius)
                    continue;
                // A five-pointed star: the allowed radius swings between the inner and outer points.
                float angle = MathF.Atan2(dy, dx) + MathF.PI / 2;
                float sector = MathF.Abs(((angle / (2 * MathF.PI / 5)) % 1 + 1) % 1 - 0.5f) * 2;
                if (distance <= radius * (0.42f + 0.58f * sector))
                    image.SetPixel(x, y, tint);
            }
        }
        return image;
    }

    private static Image SunsetPoster()
    {
        const int width = 256, height = 384;
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var top = Color.FromHtml("#2b1055");
        var horizon = Color.FromHtml("#f2709c");
        var ground = Color.FromHtml("#14082b");
        var line = Color.FromHtml("#ff7bd5");
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color color;
            if (y < height * 0.6f)
            {
                color = top.Lerp(horizon, y / (height * 0.6f));
                float dx = x - width / 2f, dy = y - height * 0.45f;
                if (dx * dx + dy * dy < 70 * 70 && (y < height * 0.45f || (int)(y - height * 0.45f) % 12 < 7))
                    color = Color.FromHtml("#ffd36b").Lerp(Color.FromHtml("#ff6f61"), Math.Clamp((y - height * 0.3f) / 100f, 0, 1));
            }
            else
            {
                float depth = (y - height * 0.6f) / (height * 0.4f);
                bool across = (int)(MathF.Pow(depth, 0.5f) * 14 * 4) % 4 == 0;
                float spread = (x - width / 2f) / Math.Max(0.05f, depth);
                bool along = MathF.Abs(spread % 60) < 3;
                color = across || along ? line : ground;
            }
            image.SetPixel(x, y, color);
        }
        return image;
    }

    private static Image WoodGrain()
    {
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        var noise = new FastNoiseLite { Seed = 11, Frequency = 0.02f };
        var light = Color.FromHtml("#a87b4f");
        var dark = Color.FromHtml("#6b4527");
        for (int y = 0; y < 256; y++)
        for (int x = 0; x < 256; x++)
        {
            float wave = MathF.Sin((x + noise.GetNoise2D(x, y) * 40) * 0.12f) * 0.5f + 0.5f;
            image.SetPixel(x, y, dark.Lerp(light, wave * 0.8f + noise.GetNoise2D(x * 4, y * 0.2f) * 0.2f));
        }
        return image;
    }

    private static Image Dots()
    {
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        image.Fill(Color.FromHtml("#1b2a4a"));
        var dot = Color.FromHtml("#2c4373");
        for (int y = 0; y < 256; y++)
        for (int x = 0; x < 256; x++)
        {
            int dx = x % 16 - 8, dy = y % 16 - 8;
            if (dx * dx + dy * dy <= 6)
                image.SetPixel(x, y, dot);
        }
        return image;
    }
}
