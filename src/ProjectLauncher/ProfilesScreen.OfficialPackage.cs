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
            var manifest = new PackageManifest(OfficialPackageId, "Project Launcher: contenido oficial / official content", "Project Launcher", "1.0.0", "CC0-1.0",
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

    private static StandardMaterial3D OfficialMaterial(string html, float roughness = 0.5f, float metallic = 0) =>
        new() { AlbedoColor = Color.FromHtml(html), Roughness = roughness, Metallic = metallic };

    private static MeshInstance3D OfficialBox(Node3D parent, string name, Vector3 size, Vector3 position, Material material)
    {
        var mesh = new MeshInstance3D { Name = name, Mesh = new BoxMesh { Size = size, Material = material }, Position = position };
        parent.AddChild(mesh);
        return mesh;
    }

    private static MeshInstance3D OfficialCylinder(Node3D parent, string name, float radius, float height, Vector3 position, Vector3 rotation, Material material)
    {
        var mesh = new MeshInstance3D
        {
            Name = name, Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 32, Material = material },
            Position = position, RotationDegrees = rotation
        };
        parent.AddChild(mesh);
        return mesh;
    }

    /// <summary>A small 1980s portable television, in metres: 36 × 30 × 28 cm, with handle, antennas and knobs.</summary>
    private static Node3D PortableTelevision()
    {
        var root = new Node3D { Name = "PortableTelevision" };
        var shell = OfficialMaterial("#d8682a", 0.45f);
        var dark = OfficialMaterial("#1b1c20", 0.6f);
        var metal = OfficialMaterial("#b9bcc2", 0.25f, 0.85f);
        OfficialBox(root, "Body", new Vector3(0.36f, 0.30f, 0.28f), new Vector3(0, 0.15f, 0), shell);
        OfficialBox(root, "Bezel", new Vector3(0.27f, 0.21f, 0.01f), new Vector3(-0.035f, 0.16f, 0.142f), dark);
        var screen = new MeshInstance3D
        {
            Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.24f, 0.18f), Material = OfficialMaterial("#05070a", 0.2f) },
            Position = new Vector3(-0.035f, 0.16f, 0.148f)
        };
        root.AddChild(screen);
        OfficialCylinder(root, "KnobChannel", 0.018f, 0.02f, new Vector3(0.14f, 0.2f, 0.145f), new Vector3(90, 0, 0), dark);
        OfficialCylinder(root, "KnobVolume", 0.014f, 0.02f, new Vector3(0.14f, 0.12f, 0.145f), new Vector3(90, 0, 0), dark);
        OfficialBox(root, "Handle", new Vector3(0.24f, 0.02f, 0.03f), new Vector3(0, 0.33f, 0), dark);
        OfficialBox(root, "HandleLeft", new Vector3(0.02f, 0.03f, 0.03f), new Vector3(-0.11f, 0.315f, 0), dark);
        OfficialBox(root, "HandleRight", new Vector3(0.02f, 0.03f, 0.03f), new Vector3(0.11f, 0.315f, 0), dark);
        OfficialCylinder(root, "AntennaLeft", 0.003f, 0.3f, new Vector3(-0.07f, 0.43f, -0.08f), new Vector3(0, 0, 25), metal);
        OfficialCylinder(root, "AntennaRight", 0.003f, 0.3f, new Vector3(0.07f, 0.43f, -0.08f), new Vector3(0, 0, -25), metal);
        return root;
    }

    /// <summary>A broadcast-style studio monitor with a 4:3 tube: 42 × 36 × 40 cm, metal frame and a row of buttons.</summary>
    private static Node3D StudioMonitor()
    {
        var root = new Node3D { Name = "StudioMonitor" };
        var shell = OfficialMaterial("#3a3d44", 0.55f);
        var frame = OfficialMaterial("#9ea2aa", 0.3f, 0.8f);
        var dark = OfficialMaterial("#121316", 0.6f);
        OfficialBox(root, "Body", new Vector3(0.42f, 0.36f, 0.40f), new Vector3(0, 0.18f, 0), shell);
        OfficialBox(root, "Frame", new Vector3(0.42f, 0.36f, 0.015f), new Vector3(0, 0.18f, 0.2f), frame);
        OfficialBox(root, "Bezel", new Vector3(0.33f, 0.26f, 0.01f), new Vector3(0, 0.2f, 0.209f), dark);
        root.AddChild(new MeshInstance3D
        {
            Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.30f, 0.225f), Material = OfficialMaterial("#05070a", 0.2f) },
            Position = new Vector3(0, 0.2f, 0.215f)
        });
        for (int button = 0; button < 6; button++)
            OfficialBox(root, $"Button{button}", new Vector3(0.03f, 0.012f, 0.01f), new Vector3(-0.15f + button * 0.045f, 0.035f, 0.21f), dark);
        return root;
    }

    /// <summary>A suitcase record player, 42 × 12 × 33 cm: the platter turns at its top centre and the arm pivots at the back right.</summary>
    private static Node3D SuitcaseTurntable()
    {
        var root = new Node3D { Name = "SuitcaseTurntable" };
        var leather = OfficialMaterial("#7c2a24", 0.75f);
        var cream = OfficialMaterial("#e8dcc4", 0.6f);
        var black = OfficialMaterial("#16171a", 0.4f);
        var metal = OfficialMaterial("#c3c6cc", 0.2f, 0.9f);
        OfficialBox(root, "Case", new Vector3(0.42f, 0.10f, 0.33f), new Vector3(0, 0.05f, 0), leather);
        OfficialBox(root, "Deck", new Vector3(0.40f, 0.01f, 0.31f), new Vector3(0, 0.105f, 0), cream);
        OfficialBox(root, "Latch", new Vector3(0.05f, 0.02f, 0.01f), new Vector3(0, 0.07f, 0.168f), metal);
        var platter = new Node3D { Name = "Platter", Position = new Vector3(-0.045f, 0.125f, 0) };
        root.AddChild(platter);
        OfficialCylinder(platter, "PlatterDisc", 0.15f, 0.012f, new Vector3(0, -0.006f, 0), Vector3.Zero, black);
        OfficialCylinder(platter, "Spindle", 0.004f, 0.02f, new Vector3(0, 0.008f, 0), Vector3.Zero, metal);
        var arm = new Node3D { Name = "Tonearm", Position = new Vector3(0.17f, 0.135f, -0.12f) };
        root.AddChild(arm);
        OfficialBox(arm, "ArmTube", new Vector3(0.008f, 0.008f, 0.25f), new Vector3(0, 0, 0.125f), metal);
        OfficialBox(arm, "ArmHead", new Vector3(0.02f, 0.01f, 0.03f), new Vector3(0, -0.004f, 0.25f), black);
        OfficialCylinder(root, "ArmBase", 0.02f, 0.025f, new Vector3(0.17f, 0.12f, -0.12f), Vector3.Zero, metal);
        return root;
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
