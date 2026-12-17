using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Shelf's room (R5): walls with wainscot, skirting and cornice, a plank floor, a ceiling, a rug, the collection's
/// bookcase in dark wood, brass plaques for its shelves, and the things that make the room lived in (a floor lamp, a
/// plant, framed prints). Everything is procedural and shares its materials and generated textures.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The surfaces of the room, resolved to materials once per build.</summary>
    private sealed record ShelfRoomLook(Material Furniture, Material Interior, Material Walls, Material Floor, Material Rug, Material Trim, Material Ceiling, bool Contrast);

    /// <summary>Where the room's pieces stand, in shelf units (1 = 100 mm), from the bookcase's layout.</summary>
    private readonly record struct ShelfRoomFrame(float Width, float Depth, float Top, float Ceiling, float Left, float Right, float Back)
    {
        public float Front => Depth / 2;
    }

    private const float ShelfWainscot = 9f, ShelfRugDepth = 9f, ShelfRoomLength = 60f;

    private ShelfRoomLook ShelfRoomMaterials(ShelfPreferences preferences, bool contrast) => new(
        ShelfSurfaceMaterial(preferences.Furniture, contrast, "a4a4a4", 2.5f),
        // The inside of the bookcase (its back panel) is a shade darker, so the shelves read against it.
        ShelfInteriorMaterial(ShelfSurfaceMaterial(preferences.Furniture, contrast, "7a7a7a", 2.5f), contrast),
        ShelfSurfaceMaterial(preferences.Walls, contrast, "242424", 6f),
        ShelfSurfaceMaterial(preferences.Floor, contrast, "3a3a3a", 4f, ShelfPattern.Planks),
        ShelfSurfaceMaterial(preferences.Rug, contrast, "303030", 9f, ShelfPattern.Rug),
        ShelfSurfaceMaterial(preferences.Trim, contrast, "5a5a5a", ShelfWainscot, ShelfPattern.Panels),
        PhysicalMaterial(contrast ? new Color("202020") : new Color("e8e2d6"), contrast, 0.95f),
        contrast);

    private static StandardMaterial3D ShelfInteriorMaterial(StandardMaterial3D material, bool contrast)
    {
        if (!contrast)
            material.AlbedoColor = material.AlbedoColor.Darkened(0.35f);
        return material;
    }

    /// <summary>The walls, floor, ceiling, trim and rug around the bookcase.</summary>
    private static void BuildShelfShell(Node3D room, ShelfRoomFrame frame, ShelfRoomLook look)
    {
        float span = frame.Right - frame.Left, middle = (frame.Left + frame.Right) / 2, back = frame.Back;
        float wallZ = back + ShelfRoomLength / 2;
        ShelfBox(room, "ShelfBackWall", new Vector3(span, frame.Ceiling + 1, 0.2f), new Vector3(middle, frame.Ceiling / 2 - 0.5f, back - 0.1f), look.Walls);
        ShelfBox(room, "ShelfFloor", new Vector3(span, 0.2f, ShelfRoomLength), new Vector3(middle, -0.1f, wallZ), look.Floor);
        ShelfBox(room, "ShelfCeiling", new Vector3(span, 0.2f, ShelfRoomLength), new Vector3(middle, frame.Ceiling + 0.1f, wallZ), look.Ceiling);
        ShelfBox(room, "ShelfLeftWall", new Vector3(0.2f, frame.Ceiling + 1, ShelfRoomLength), new Vector3(frame.Left - 0.1f, frame.Ceiling / 2 - 0.5f, wallZ), look.Walls);
        ShelfBox(room, "ShelfRightWall", new Vector3(0.2f, frame.Ceiling + 1, ShelfRoomLength), new Vector3(frame.Right + 0.1f, frame.Ceiling / 2 - 0.5f, wallZ), look.Walls);
        // Wainscot panelling with its rail, skirting and cornice along the back wall; skirting and cornice turn along the
        // side walls too.
        ShelfBox(room, "ShelfWainscot", new Vector3(span, ShelfWainscot, 0.08f), new Vector3(middle, ShelfWainscot / 2, back + 0.04f), look.Trim);
        ShelfBox(room, "ShelfChairRail", new Vector3(span, 0.35f, 0.16f), new Vector3(middle, ShelfWainscot, back + 0.08f), look.Trim);
        ShelfBox(room, "ShelfSkirting", new Vector3(span, 0.9f, 0.18f), new Vector3(middle, 0.45f, back + 0.09f), look.Trim);
        ShelfBox(room, "ShelfCornice", new Vector3(span, 0.7f, 0.35f), new Vector3(middle, frame.Ceiling - 0.35f, back + 0.17f), look.Trim);
        foreach (var (name, x) in new[] { ("Left", frame.Left + 0.09f), ("Right", frame.Right - 0.09f) })
        {
            ShelfBox(room, $"Shelf{name}Skirting", new Vector3(0.18f, 0.9f, ShelfRoomLength), new Vector3(x, 0.45f, wallZ), look.Trim);
            ShelfBox(room, $"Shelf{name}Cornice", new Vector3(0.35f, 0.7f, ShelfRoomLength), new Vector3(x, frame.Ceiling - 0.35f, wallZ), look.Trim);
        }
        // The rug lies in front of the bookcase, where one would stand to choose a game.
        float rugWidth = Math.Clamp(frame.Width * 0.8f, 10f, Math.Max(10f, span - 6f));
        ShelfBox(room, "ShelfRug", new Vector3(rugWidth, 0.05f, ShelfRugDepth), new Vector3(frame.Width / 2, 0.025f, frame.Front + 1.2f + ShelfRugDepth / 2), look.Rug);
    }

    /// <summary>The bookcase: sides, back, top with its cornice, a plinth and the low cupboard (the base) with doors.</summary>
    private static void BuildShelfCase(Node3D room, ShelfRoomFrame frame, ShelfRoomLook look, IEnumerable<float> boardTops)
    {
        float width = frame.Width, depth = frame.Depth, top = frame.Top, outer = width + 2 * ShelfSide;
        ShelfBox(room, "ShelfBackPanel", new Vector3(outer, top, 0.08f), new Vector3(width / 2, top / 2, -depth / 2 - 0.04f), look.Interior);
        foreach (var (name, x) in new[] { ("ShelfLeftSide", -ShelfSide / 2), ("ShelfRightSide", width + ShelfSide / 2) })
            ShelfBox(room, name, new Vector3(ShelfSide, top, depth), new Vector3(x, top / 2, 0), look.Furniture);
        ShelfBox(room, "ShelfTop", new Vector3(outer, ShelfBoard, depth), new Vector3(width / 2, top - ShelfBoard / 2, 0), look.Furniture);
        // A cornice overhangs the top, as on a library bookcase.
        ShelfBox(room, "ShelfCrown", new Vector3(outer + 0.5f, 0.4f, depth + 0.4f), new Vector3(width / 2, top + 0.2f, 0.1f), look.Furniture);
        ShelfBox(room, "ShelfBase", new Vector3(width, ShelfBaseHeight, depth), new Vector3(width / 2, ShelfBaseHeight / 2, 0), look.Furniture);
        ShelfBox(room, "ShelfPlinth", new Vector3(outer, 0.45f, depth + 0.1f), new Vector3(width / 2, 0.225f, 0.05f), look.Trim);
        // Cupboard doors on the base: framed panels with a small knob, about 60 cm wide each.
        var knob = PhysicalMaterial(new Color("b8913f"), look.Contrast, 0.3f);
        int doors = Math.Max(1, (int)MathF.Round(width / 6f));
        float door = width / doors;
        for (int index = 0; index < doors; index++)
        {
            float x = door * (index + 0.5f);
            ShelfBox(room, $"ShelfDoor{index}", new Vector3(door - 0.12f, ShelfBaseHeight - 0.9f, 0.05f),
                new Vector3(x, ShelfBaseHeight / 2 + 0.15f, depth / 2 + 0.025f), look.Furniture);
            using var sphere = new SphereMesh { Radius = 0.09f, Height = 0.18f };
            room.AddChild(new MeshInstance3D
            {
                Name = $"ShelfDoorKnob{index}", Mesh = sphere, MaterialOverride = knob,
                Position = new Vector3(x + (index % 2 == 0 ? 1 : -1) * (door / 2 - 0.45f), ShelfBaseHeight / 2 + 0.15f, depth / 2 + 0.12f)
            });
        }
        int board = 0;
        foreach (float rest in boardTops)
        {
            ShelfBox(room, $"ShelfBoard{board}", new Vector3(width, ShelfBoard, depth), new Vector3(width / 2, rest - ShelfBoard / 2, 0), look.Furniture);
            board++;
        }
    }

    /// <summary>A floor lamp, a plant and two framed prints, placed in the room's free corners.</summary>
    private static void BuildShelfProps(Node3D room, ShelfRoomFrame frame, ShelfRoomLook look, bool contrast)
    {
        var metal = PhysicalMaterial(new Color("2c2a28"), contrast, 0.35f);
        var brass = new StandardMaterial3D { AlbedoColor = new Color("b8913f"), Metallic = 0.85f, Roughness = 0.35f };
        // Floor lamp beyond the music cabinet, with a warm fabric shade that glows a little.
        var lamp = new Node3D { Name = "ShelfFloorLamp", Position = new Vector3(frame.Width + 12.2f, 0, frame.Back + 2.5f) };
        room.AddChild(lamp);
        using (var disc = new CylinderMesh { TopRadius = 1f, BottomRadius = 1.1f, Height = 0.25f })
            lamp.AddChild(new MeshInstance3D { Name = "ShelfLampBase", Mesh = disc, MaterialOverride = metal, Position = new Vector3(0, 0.125f, 0) });
        using (var pole = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 15f })
            lamp.AddChild(new MeshInstance3D { Name = "ShelfLampPole", Mesh = pole, MaterialOverride = brass, Position = new Vector3(0, 7.6f, 0) });
        var shadeMaterial = new StandardMaterial3D
        {
            AlbedoColor = contrast ? Colors.White : new Color("e9d6b0"), Roughness = 0.95f, EmissionEnabled = !contrast,
            Emission = new Color("ffcf8a"), EmissionEnergyMultiplier = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        using (var shade = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.7f, Height = 2f, CapTop = false, CapBottom = false })
            lamp.AddChild(new MeshInstance3D { Name = "ShelfLampShade", Mesh = shade, MaterialOverride = shadeMaterial, Position = new Vector3(0, 15.4f, 0) });
        lamp.AddChild(new OmniLight3D
        {
            Name = "ShelfFloorLampLight", Position = new Vector3(0, 15f, 0), OmniRange = 22f, LightEnergy = 0.9f,
            LightColor = new Color("ffcf8a"), ShadowEnabled = false
        });
        // A potted plant in the corner by the television; its leaves lean to the wall, never over the television (2026-12-17).
        var plant = new Node3D { Name = "ShelfPlant", Position = new Vector3(frame.Left + 2.6f, 0, frame.Back + 2.6f) };
        room.AddChild(plant);
        var pot = PhysicalMaterial(contrast ? new Color("606060") : new Color("9b5a3c"), contrast, 0.8f);
        using (var potMesh = new CylinderMesh { TopRadius = 1.3f, BottomRadius = 1f, Height = 2.6f })
            plant.AddChild(new MeshInstance3D { Name = "ShelfPlantPot", Mesh = potMesh, MaterialOverride = pot, Position = new Vector3(0, 1.3f, 0) });
        var leaves = PhysicalMaterial(contrast ? new Color("8a8a8a") : new Color("3f6b3a"), contrast, 0.7f);
        var random = new RandomNumberGenerator { Seed = 1985 };
        for (int index = 0; index < 9; index++)
        {
            float angle = index * 0.7f, height = 3.2f + random.RandfRange(0, 4.5f), reach = random.RandfRange(0.2f, 1.4f);
            using var leaf = new SphereMesh { Radius = random.RandfRange(0.9f, 1.4f), Height = random.RandfRange(1.4f, 2.4f) };
            plant.AddChild(new MeshInstance3D
            {
                Name = $"ShelfPlantLeaf{index}", Mesh = leaf, MaterialOverride = leaves,
                Position = new Vector3(Math.Min(MathF.Cos(angle) * reach, 0.2f), height, MathF.Sin(angle) * reach),
                RotationDegrees = new Vector3(random.RandfRange(-25, 25), angle * 57f, random.RandfRange(-30, 30))
            });
        }
        // Two framed prints: one over the television, one over the music cabinet, when the ceiling leaves room.
        float printY = Math.Min(frame.Ceiling - 4.5f, 17.5f);
        if (printY > 13.5f)
        {
            ShelfPrint(room, "ShelfPrintLeft", new Vector3(-7.5f, printY, frame.Back + 0.12f), new Vector2(6f, 4.2f), 0, contrast);
            ShelfPrint(room, "ShelfPrintRight", new Vector3(frame.Width + 5f, printY, frame.Back + 0.12f), new Vector2(4.2f, 5.4f), 1, contrast);
        }
    }

    private static void ShelfPrint(Node3D room, string name, Vector3 position, Vector2 size, int variant, bool contrast)
    {
        var holder = new Node3D { Name = name, Position = position };
        room.AddChild(holder);
        var frameMaterial = PhysicalMaterial(contrast ? Colors.White : new Color("1d1610"), contrast, 0.45f);
        ShelfBox(holder, $"{name}Frame", new Vector3(size.X + 0.5f, size.Y + 0.5f, 0.12f), Vector3.Zero, frameMaterial);
        var mat = PhysicalMaterial(contrast ? Colors.Black : new Color("f1ece2"), contrast, 0.9f);
        ShelfBox(holder, $"{name}Mat", new Vector3(size.X, size.Y, 0.02f), new Vector3(0, 0, 0.065f), mat);
        using var quad = new QuadMesh { Size = size * 0.78f };
        holder.AddChild(new MeshInstance3D
        {
            Name = $"{name}Art", Mesh = quad, Position = new Vector3(0, 0, 0.08f),
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = ShelfArtTexture(variant), Roughness = 0.8f }
        });
    }

    /// <summary>
    /// A brass plaque screwed to the front edge of a shelf with its name engraved and, when the shelf has one, its logo.
    /// </summary>
    private static MeshInstance3D ShelfPlaque(Node3D parent, string name, string text, Texture2D? logo, Vector3 position, bool contrast)
    {
        const float height = 0.19f, pixel = 0.0026f;
        const int fontSize = 48;
        // The logo keeps its proportions inside a box as tall as the text area and at most 3.6 times as wide
        // (2026-12-17: the included logos include long wordmarks).
        float logoAspect = logo is null ? 1 : logo.GetWidth() / (float)Math.Max(1, logo.GetHeight());
        float logoHeight = height * 0.8f, maxLogoWidth = logoHeight * 3.6f;
        float logoWidth = logo is null ? 0 : Math.Min(logoHeight * logoAspect, maxLogoWidth);
        if (logo is not null)
            logoHeight = logoWidth / logoAspect;
        // The text measured with the plaque's font, so the screws never cover its last letter.
        float textWidth = ThemeDB.FallbackFont.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X * pixel;
        float width = Math.Clamp(textWidth + 0.4f + (logo is null ? 0 : logoWidth + 0.12f), 1.2f, 9f);
        var brass = new StandardMaterial3D
        {
            // Satin brass: half metallic, so it stays bright without reflections to mirror.
            AlbedoColor = contrast ? new Color("ffff38") : new Color("d9b467"), Metallic = contrast ? 0 : 0.45f, Roughness = 0.38f
        };
        using var mesh = new BoxMesh { Size = new Vector3(width, height, 0.025f) };
        // Plaques are flat on the board: they cast no shadow, which keeps them out of the shadow passes.
        var plate = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = brass, Position = position + new Vector3(width / 2, 0, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(plate);
        var screw = PhysicalMaterial(new Color("4a3b22"), contrast, 0.4f);
        foreach (float side in new[] { -1f, 1f })
        {
            using var head = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 0.01f };
            plate.AddChild(new MeshInstance3D
            {
                Name = "ShelfPlaqueScrew", Mesh = head, MaterialOverride = screw, RotationDegrees = new Vector3(90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(side * (width / 2 - 0.08f), 0, 0.015f)
            });
        }
        float x = -width / 2 + 0.18f;
        if (logo is not null)
        {
            using var quad = new QuadMesh { Size = new Vector2(logoWidth, logoHeight) };
            plate.AddChild(new MeshInstance3D
            {
                Name = "ShelfPlaqueLogo", Mesh = quad, Position = new Vector3(x + logoWidth / 2, 0, 0.0135f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    // Smooth edges: a cut-out lost the thin strokes of small wordmarks.
                    AlbedoTexture = logo, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.5f,
                    AlbedoColor = Colors.White
                }
            });
            x += logoWidth + 0.12f;
        }
        plate.AddChild(new Label3D
        {
            Name = "ShelfPlaqueText", Text = text, FontSize = fontSize, PixelSize = pixel, OutlineSize = 0,
            Modulate = contrast ? Colors.Black : new Color("24180b"), Position = new Vector3(x, 0, 0.0135f),
            HorizontalAlignment = HorizontalAlignment.Left, Shaded = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return plate;
    }

    private enum ShelfPattern { Grain, Planks, Rug, Panels }

    private static readonly Dictionary<ShelfPattern, ImageTexture> ShelfPatterns = [];

    /// <summary>Greyscale patterns the surface colour tints: a bordered rug and raised wainscot panels (the boards: <see cref="ShelfPlanks"/>).</summary>
    private static ImageTexture ShelfPatternTexture(ShelfPattern pattern)
    {
        if (ShelfPatterns.TryGetValue(pattern, out var cached) && IsInstanceValid(cached))
            return cached;
        const int size = 256;
        using var noise = new FastNoiseLite { Seed = 11 + (int)pattern, Frequency = 0.03f };
        using var image = Image.CreateEmpty(size, size, true, Image.Format.Rgb8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = noise.GetNoise2D(x, y);
                float value;
                switch (pattern)
                {
                    case ShelfPattern.Rug:
                    {
                        // A plain field with a double border and a small woven texture.
                        int edge = Math.Min(Math.Min(x, size - 1 - x), Math.Min(y, size - 1 - y));
                        bool band = edge is > 10 and < 22 || edge is > 28 and < 32;
                        float weave = ((x + y) & 2) == 0 ? 0.04f : -0.04f;
                        value = (band ? 1.25f : 0.92f) + weave + 0.05f * n;
                        break;
                    }
                    case ShelfPattern.Panels:
                    {
                        // One raised panel per tile: a lit top-left bevel, a shaded bottom-right one, a flat field.
                        int inset = Math.Min(Math.Min(x, size - 1 - x), Math.Min(y, size - 1 - y));
                        value = inset < 14 ? 0.9f : inset < 24 ? (x < y ? 1.08f : 0.72f) : 0.95f;
                        value += 0.05f * n;
                        break;
                    }
                    default:
                        value = 0.84f + 0.16f * Mathf.Sin((y * 0.22f + n * 9f) * Mathf.Pi);
                        break;
                }
                value = Math.Clamp(value, 0, 1.4f) / 1.4f * 1.25f;
                image.SetPixel(x, y, new Color(Math.Min(value, 1), Math.Min(value, 1), Math.Min(value, 1)));
            }
        }
        image.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(image);
        ShelfPatterns[pattern] = texture;
        return texture;
    }

    private static readonly Dictionary<int, ImageTexture> ShelfArt = [];

    /// <summary>Generated retro prints (a sunset over hills, a geometric composition), so no third-party art is needed.</summary>
    private static ImageTexture ShelfArtTexture(int variant)
    {
        if (ShelfArt.TryGetValue(variant, out var cached) && IsInstanceValid(cached))
            return cached;
        const int width = 192, height = 192;
        using var image = Image.CreateEmpty(width, height, true, Image.Format.Rgb8);
        Color[] palette = variant == 0
            ? [new("2b1f4d"), new("e2665a"), new("f6b26b"), new("ffe39a"), new("1b2a3a")]
            : [new("0f3b45"), new("2f8f83"), new("e0c36a"), new("e86f3d"), new("f2ead8")];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)width, v = y / (float)height;
                Color color;
                if (variant == 0)
                {
                    // Sky gradient, a striped sun and two hill silhouettes.
                    color = palette[0].Lerp(palette[1], Math.Clamp(v * 1.4f, 0, 1));
                    float dx = u - 0.5f, dy = v - 0.55f;
                    if (dx * dx + dy * dy < 0.07f && !(v > 0.45f && (int)(v * 40) % 3 == 0))
                        color = palette[3].Lerp(palette[2], Math.Clamp((v - 0.3f) * 3, 0, 1));
                    if (v > 0.68f + 0.07f * Mathf.Sin(u * 7f))
                        color = palette[4].Lerp(palette[0], 0.25f);
                    if (v > 0.8f + 0.05f * Mathf.Sin(u * 11f + 1))
                        color = palette[4];
                }
                else
                {
                    // Bauhaus-like blocks, a quarter circle and a bar.
                    color = palette[4];
                    if (u < 0.5f && v < 0.55f)
                        color = palette[0];
                    if ((u - 0.5f) * (u - 0.5f) + (v - 0.55f) * (v - 0.55f) < 0.09f && u >= 0.5f && v < 0.55f)
                        color = palette[3];
                    if (v > 0.62f && v < 0.72f)
                        color = palette[2];
                    if (u > 0.15f && u < 0.4f && v > 0.75f)
                        color = palette[1];
                }
                image.SetPixel(x, y, color);
            }
        }
        image.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(image);
        ShelfArt[variant] = texture;
        return texture;
    }

    private static ImageTexture? _shelfWindowLight;

    /// <summary>
    /// The light of a window outside the view: four panes with soft mullions, projected by the daylight spot onto the
    /// room, so the room has natural light without a visible window (R5).
    /// </summary>
    private static ImageTexture ShelfWindowLight()
    {
        if (_shelfWindowLight is not null && IsInstanceValid(_shelfWindowLight))
            return _shelfWindowLight;
        const int size = 128;
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1), v = y / (float)(size - 1);
                // Soft frame edge, a cross of mullions, then the panes.
                float edge = Math.Min(Math.Min(u, 1 - u), Math.Min(v, 1 - v));
                float frame = Math.Clamp((edge - 0.08f) / 0.06f, 0, 1);
                float mullion = Math.Min(Math.Abs(u - 0.5f), Math.Abs(v - 0.5f));
                float bar = Math.Clamp((mullion - 0.015f) / 0.02f, 0, 1);
                float value = frame * bar;
                image.SetPixel(x, y, new Color(value, value, value));
            }
        }
        _shelfWindowLight = ImageTexture.CreateFromImage(image);
        return _shelfWindowLight;
    }
}
