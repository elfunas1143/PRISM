using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Geometry and materials of the physical objects (R4): rounded plates and hollow frames for cases, rings for discs,
/// and the plastics, cardboard, paper and metal they are made of. Every mesh is built once per object, in
/// millimetres scaled by <see cref="Millimetre"/>, and uses plain PBR materials so a model still exports to GLB.
/// </summary>
public partial class ProfilesScreen
{
    private const int CornerSegments = 6;

    /// <summary>The outline of a rounded rectangle, counter-clockwise, with the outward normal of each point.</summary>
    private static (Vector2 Point, Vector2 Normal)[] RoundedOutline(Vector2 size, float radius)
    {
        radius = Math.Clamp(radius, 0.0001f, Math.Min(size.X, size.Y) / 2 - 0.0001f);
        var half = size / 2;
        var centres = new[]
        {
            new Vector2(half.X - radius, half.Y - radius), new Vector2(-half.X + radius, half.Y - radius),
            new Vector2(-half.X + radius, -half.Y + radius), new Vector2(half.X - radius, -half.Y + radius)
        };
        var points = new List<(Vector2, Vector2)>();
        for (int corner = 0; corner < 4; corner++)
        {
            for (int step = 0; step <= CornerSegments; step++)
            {
                float angle = Mathf.Pi / 2 * corner + Mathf.Pi / 2 * step / CornerSegments;
                var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points.Add((centres[corner] + normal * radius, normal));
            }
        }
        return [.. points];
    }

    /// <summary>
    /// A solid plate with rounded corners, centred, its faces on ±Z. The faces map the whole texture. A
    /// <paramref name="bevel"/> softens the edges of both faces, as moulded plastic and folded card have.
    /// </summary>
    private static ArrayMesh RoundedSlab(Vector3 size, float radius, float bevel = 0)
    {
        bevel = Math.Clamp(bevel, 0, Math.Min(size.Z / 2.2f, Math.Min(size.X, size.Y) / 4));
        var outline = RoundedOutline(new Vector2(size.X, size.Y), radius);
        var face = bevel > 0 ? RoundedOutline(new Vector2(size.X, size.Y) - new Vector2(bevel, bevel) * 2, Math.Max(0.0002f, radius - bevel)) : outline;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        float front = size.Z / 2, back = -size.Z / 2;
        Vector2 Uv(Vector2 point, bool mirrored) =>
            new((mirrored ? -point.X : point.X) / size.X + 0.5f, 0.5f - point.Y / size.Y);
        void Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            tool.SetNormal(normal);
            tool.SetUV(uv);
            tool.AddVertex(position);
        }
        for (int index = 0; index < outline.Length; index++)
        {
            int next = (index + 1) % outline.Length;
            var (a, normalA) = outline[index];
            var (b, normalB) = outline[next];
            var (c, _) = face[index];
            var (d, _) = face[next];
            // Godot draws clockwise triangles as front faces.
            Vertex(new Vector3(0, 0, front), Vector3.Back, Uv(Vector2.Zero, false));
            Vertex(new Vector3(d.X, d.Y, front), Vector3.Back, Uv(d, false));
            Vertex(new Vector3(c.X, c.Y, front), Vector3.Back, Uv(c, false));
            Vertex(new Vector3(0, 0, back), Vector3.Forward, Uv(Vector2.Zero, true));
            Vertex(new Vector3(c.X, c.Y, back), Vector3.Forward, Uv(c, true));
            Vertex(new Vector3(d.X, d.Y, back), Vector3.Forward, Uv(d, true));
            Side(tool, a, b, normalA, normalB, front - bevel, back + bevel, index, outline.Length);
            if (bevel <= 0)
                continue;
            Vector3 Slant(Vector2 normal, float z) => new Vector3(normal.X, normal.Y, z).Normalized();
            Band(tool, new Vector3(c.X, c.Y, front), new Vector3(d.X, d.Y, front), new Vector3(a.X, a.Y, front - bevel), new Vector3(b.X, b.Y, front - bevel),
                Slant(normalA, 1), Slant(normalB, 1), Slant(normalA, 0.4f), Slant(normalB, 0.4f));
            Band(tool, new Vector3(a.X, a.Y, back + bevel), new Vector3(b.X, b.Y, back + bevel), new Vector3(c.X, c.Y, back), new Vector3(d.X, d.Y, back),
                Slant(normalA, -0.4f), Slant(normalB, -0.4f), Slant(normalA, -1), Slant(normalB, -1));
        }
        return tool.Commit();
    }

    /// <summary>
    /// A solid of <paramref name="depth"/> along Z from a convex outline given counter-clockwise, in units: the shape
    /// of a UMD, a cartridge or a card. Gentle turns of the outline are smoothed and sharp ones keep their edge. The
    /// faces map the bounding box of the outline.
    /// </summary>
    private static ArrayMesh Prism(IReadOnlyList<Vector2> outline, float depth)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        float front = depth / 2, back = -depth / 2;
        var min = new Vector2(outline.Min(point => point.X), outline.Min(point => point.Y));
        var max = new Vector2(outline.Max(point => point.X), outline.Max(point => point.Y));
        var span = max - min;
        var centre = outline.Aggregate(Vector2.Zero, (sum, point) => sum + point) / outline.Count;
        Vector2 Uv(Vector2 point, bool mirrored) =>
            new(mirrored ? 1 - (point.X - min.X) / span.X : (point.X - min.X) / span.X, 1 - (point.Y - min.Y) / span.Y);
        void Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            tool.SetNormal(normal);
            tool.SetUV(uv);
            tool.AddVertex(position);
        }
        int count = outline.Count;
        var edges = new Vector2[count];
        for (int index = 0; index < count; index++)
        {
            var direction = outline[(index + 1) % count] - outline[index];
            edges[index] = new Vector2(direction.Y, -direction.X).Normalized();
        }
        Vector2 Smooth(Vector2 own, Vector2 other) => own.Dot(other) > 0.8f ? (own + other).Normalized() : own;
        for (int index = 0; index < count; index++)
        {
            var a = outline[index];
            var b = outline[(index + 1) % count];
            Vertex(new Vector3(centre.X, centre.Y, front), Vector3.Back, Uv(centre, false));
            Vertex(new Vector3(b.X, b.Y, front), Vector3.Back, Uv(b, false));
            Vertex(new Vector3(a.X, a.Y, front), Vector3.Back, Uv(a, false));
            Vertex(new Vector3(centre.X, centre.Y, back), Vector3.Forward, Uv(centre, true));
            Vertex(new Vector3(a.X, a.Y, back), Vector3.Forward, Uv(a, true));
            Vertex(new Vector3(b.X, b.Y, back), Vector3.Forward, Uv(b, true));
            Side(tool, a, b, Smooth(edges[index], edges[(index + count - 1) % count]), Smooth(edges[index], edges[(index + 1) % count]),
                front, back, index, count);
        }
        return tool.Commit();
    }

    /// <summary>Points of an arc, counter-clockwise from <paramref name="from"/> to <paramref name="to"/> radians.</summary>
    private static IEnumerable<Vector2> Arc(Vector2 centre, Vector2 radii, float from, float to, int segments)
    {
        for (int step = 0; step <= segments; step++)
        {
            float angle = Mathf.Lerp(from, to, step / (float)segments);
            yield return centre + new Vector2(Mathf.Cos(angle) * radii.X, Mathf.Sin(angle) * radii.Y);
        }
    }

    /// <summary>A round wall, open at both ends, <paramref name="height"/> tall along Z: the well around a disc or a hub.</summary>
    private static ArrayMesh Tube(float inner, float outer, float height, int segments = 64)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var ring = new List<(Vector2, Vector2)>();
        var hole = new List<(Vector2, Vector2)>();
        for (int index = 0; index < segments; index++)
        {
            var normal = new Vector2(Mathf.Cos(Mathf.Tau * index / segments), Mathf.Sin(Mathf.Tau * index / segments));
            ring.Add((normal * outer, normal));
            hole.Add((normal * inner, normal));
        }
        float top = height / 2, bottom = -height / 2;
        for (int index = 0; index < segments; index++)
        {
            int next = (index + 1) % segments;
            Side(tool, ring[index].Item1, ring[next].Item1, ring[index].Item2, ring[next].Item2, top, bottom, index, segments);
            Side(tool, hole[next].Item1, hole[index].Item1, -hole[next].Item2, -hole[index].Item2, top, bottom, index, segments);
            var a = ring[index].Item1; var b = ring[next].Item1; var c = hole[index].Item1; var d = hole[next].Item1;
            foreach (var (z, normal, clockwise) in new[] { (top, Vector3.Back, true), (bottom, Vector3.Forward, false) })
            {
                var quad = new[] { new Vector3(a.X, a.Y, z), new Vector3(c.X, c.Y, z), new Vector3(d.X, d.Y, z), new Vector3(b.X, b.Y, z) };
                int[] order = clockwise ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
                foreach (int corner in order)
                {
                    tool.SetNormal(normal);
                    tool.SetUV(new Vector2(quad[corner].X / (outer * 2) + 0.5f, 0.5f - quad[corner].Y / (outer * 2)));
                    tool.AddVertex(quad[corner]);
                }
            }
        }
        return tool.Commit();
    }

    /// <summary>
    /// A hollow rim: the band between a rounded outline and the same outline moved inwards by <paramref name="wall"/>,
    /// <paramref name="height"/> tall along Z. With a <see cref="RoundedSlab"/> as its floor it makes an open tray.
    /// </summary>
    private static ArrayMesh RoundedFrame(Vector2 size, float radius, float wall, float height)
    {
        var outer = RoundedOutline(size, radius);
        var inner = RoundedOutline(size - new Vector2(wall, wall) * 2, Math.Max(0.0002f, radius - wall));
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        float top = height / 2, bottom = -height / 2;
        void Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            tool.SetNormal(normal);
            tool.SetUV(uv);
            tool.AddVertex(position);
        }
        for (int index = 0; index < outer.Length; index++)
        {
            int next = (index + 1) % outer.Length;
            var (a, normalA) = outer[index];
            var (b, normalB) = outer[next];
            var (c, normalC) = inner[index];
            var (d, normalD) = inner[next];
            Side(tool, a, b, normalA, normalB, top, bottom, index, outer.Length);
            // The inner wall faces inwards: the same quad with the order and normals reversed.
            Side(tool, d, c, -normalD, -normalC, top, bottom, index, outer.Length);
            foreach (var (z, normal, clockwise) in new[] { (top, Vector3.Back, true), (bottom, Vector3.Forward, false) })
            {
                var quad = new[] { new Vector3(a.X, a.Y, z), new Vector3(c.X, c.Y, z), new Vector3(d.X, d.Y, z), new Vector3(b.X, b.Y, z) };
                int[] order = clockwise ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
                foreach (int corner in order)
                    Vertex(quad[corner], normal, new Vector2(quad[corner].X / size.X + 0.5f, 0.5f - quad[corner].Y / size.Y));
            }
        }
        return tool.Commit();
    }

    private static void Side(SurfaceTool tool, Vector2 a, Vector2 b, Vector2 normalA, Vector2 normalB, float front, float back, int index, int count)
    {
        float u0 = index / (float)count, u1 = (index + 1) / (float)count;
        var corners = new (Vector3 Position, Vector2 Normal, Vector2 Uv)[]
        {
            (new Vector3(b.X, b.Y, front), normalB, new Vector2(u1, 0)), (new Vector3(b.X, b.Y, back), normalB, new Vector2(u1, 1)),
            (new Vector3(a.X, a.Y, back), normalA, new Vector2(u0, 1)), (new Vector3(a.X, a.Y, front), normalA, new Vector2(u0, 0))
        };
        foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
        {
            tool.SetNormal(new Vector3(corners[corner].Normal.X, corners[corner].Normal.Y, 0));
            tool.SetUV(corners[corner].Uv);
            tool.AddVertex(corners[corner].Position);
        }
    }

    /// <summary>A strip between an upper edge (a→b) and a lower one, wound like <see cref="Side"/>.</summary>
    private static void Band(SurfaceTool tool, Vector3 aUp, Vector3 bUp, Vector3 aDown, Vector3 bDown, Vector3 normalAUp, Vector3 normalBUp,
        Vector3 normalADown, Vector3 normalBDown)
    {
        var corners = new (Vector3 Position, Vector3 Normal, Vector2 Uv)[]
        {
            (bUp, normalBUp, new Vector2(1, 0)), (bDown, normalBDown, new Vector2(1, 1)), (aDown, normalADown, new Vector2(0, 1)), (aUp, normalAUp, new Vector2(0, 0))
        };
        foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
        {
            tool.SetNormal(corners[corner].Normal);
            tool.SetUV(corners[corner].Uv);
            tool.AddVertex(corners[corner].Position);
        }
    }

    /// <summary>
    /// A flat ring on Z = 0, facing +Z (or -Z when <paramref name="up"/> is false). Its UVs map a square texture over
    /// the full <paramref name="span"/> diameter, so a circular label lines up with the disc whatever the ring.
    /// </summary>
    private static ArrayMesh Ring(float inner, float outer, float span, bool up, int segments = 96)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var normal = up ? Vector3.Back : Vector3.Forward;
        void Vertex(float radius, float angle)
        {
            var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            tool.SetNormal(normal);
            tool.SetUV(new Vector2((up ? point.X : -point.X) / span + 0.5f, 0.5f - point.Y / span));
            tool.AddVertex(new Vector3(point.X, point.Y, 0));
        }
        for (int index = 0; index < segments; index++)
        {
            float a0 = Mathf.Tau * index / segments, a1 = Mathf.Tau * (index + 1) / segments;
            if (up)
            {
                Vertex(outer, a0); Vertex(inner, a0); Vertex(inner, a1);
                Vertex(outer, a0); Vertex(inner, a1); Vertex(outer, a1);
            }
            else
            {
                Vertex(outer, a0); Vertex(inner, a1); Vertex(inner, a0);
                Vertex(outer, a0); Vertex(outer, a1); Vertex(inner, a1);
            }
        }
        return tool.Commit();
    }

    /// <summary>The material of a shell, from how the real object is made.</summary>
    private static StandardMaterial3D ShellMaterial(Color color, ShellKind kind, bool contrast)
    {
        var material = new StandardMaterial3D { AlbedoColor = color };
        switch (kind)
        {
            case ShellKind.Clear:
                // Clear polystyrene: a faint grey body that still reads as a solid object, and a soft reflection.
                material.AlbedoColor = new Color(color.Lerp(new Color(0.78f, 0.81f, 0.84f), 0.4f), 0.12f);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.Roughness = 0.22f;
                material.MetallicSpecular = 0.3f;
                break;
            case ShellKind.Translucent:
                // Tinted polypropylene: mostly its own colour, with the insert only faintly through it.
                material.AlbedoColor = new Color(Desaturate(color), 0.93f);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.Roughness = 0.38f;
                material.MetallicSpecular = 0.4f;
                break;
            case ShellKind.Metal:
                // Painted steel: metallic under a satin lacquer.
                material.Metallic = 0.65f;
                material.Roughness = 0.42f;
                break;
            case ShellKind.Cardboard:
                material.Roughness = 0.93f;
                material.MetallicSpecular = 0.12f;
                break;
            case ShellKind.Paper:
                material.Roughness = 0.84f;
                material.MetallicSpecular = 0.18f;
                break;
            default:
                // Moulded plastic with a matte, slightly textured finish.
                material.AlbedoColor = Desaturate(color);
                material.Roughness = 0.52f;
                material.MetallicSpecular = 0.35f;
                break;
        }
        // High contrast keeps the finish of the material and only reduces its colour to black or white.
        if (contrast)
            material.AlbedoColor = new Color(color.Luminance > 0.5f ? Colors.White : Colors.Black, material.AlbedoColor.A);
        return material;
    }

    /// <summary>Real plastics are less saturated than the colour names suggest.</summary>
    private static Color Desaturate(Color color) => color.Lerp(new Color(color.Luminance, color.Luminance, color.Luminance, color.A), 0.2f);

    private static StandardMaterial3D PlainMaterial(Color color, float roughness, float metallic = 0) =>
        new() { AlbedoColor = color, Roughness = roughness, Metallic = metallic };

    /// <summary>The clear film over a printed insert: barely visible, it only adds a glossy reflection.</summary>
    private static StandardMaterial3D SleeveMaterial() => new()
    {
        AlbedoColor = new Color(1, 1, 1, 0.03f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.16f,
        MetallicSpecular = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Back
    };

    /// <summary>A printed surface: artwork on paper or card, matte with a slight sheen.</summary>
    /// <param name="fit">
    /// The size of the surface: the artwork is then cropped around its centre to that proportion instead of being
    /// stretched (R4.2). Without it the texture fills the surface as it is.
    /// </param>
    /// <param name="extendLeft">
    /// For a print narrower than its surface: keep it whole against the right edge and carry its left edge over the rest,
    /// instead of cropping its top and bottom (the jewel case front, whose square insert also covers the hinge strip).
    /// </param>
    private static StandardMaterial3D PrintMaterial(Texture2D texture, bool transparent = false, Vector2? fit = null, bool extendLeft = false)
    {
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture, Roughness = 0.7f, MetallicSpecular = 0.25f,
            Transparency = transparent ? BaseMaterial3D.TransparencyEnum.AlphaScissor : BaseMaterial3D.TransparencyEnum.Disabled
        };
        var pixels = texture.GetSize();
        if (fit is { X: > 0, Y: > 0 } surface && pixels.X > 0 && pixels.Y > 0)
        {
            float art = pixels.X / pixels.Y, target = surface.X / surface.Y;
            // Differences under 2 % are invisible; cropping them would only lose the edge of the print.
            if (extendLeft && art < target / 1.02f)
            {
                float stretch = target / art;
                material.TextureRepeat = false;
                material.Uv1Scale = new Vector3(stretch, 1, 1);
                material.Uv1Offset = new Vector3(1 - stretch, 0, 0);
            }
            else if (Math.Abs(art / target - 1) > 0.02f)
            {
                var scale = art > target ? new Vector2(target / art, 1) : new Vector2(1, art / target);
                material.Uv1Scale = new Vector3(scale.X, scale.Y, 1);
                material.Uv1Offset = new Vector3((1 - scale.X) / 2, (1 - scale.Y) / 2, 0);
            }
        }
        return material;
    }

    private static readonly Dictionary<DiscFinish, ImageTexture> _discDataTextures = [];
    private static readonly Dictionary<(DiscFinish, float, bool), StandardMaterial3D> _discDataMaterials = [];

    /// <summary>
    /// The data side of an optical disc in its finish, shared by every disc with that finish and reflectivity. Silver is
    /// aluminium under clear polycarbonate; black is the black-tinted polycarbonate of PlayStation discs: very dark and
    /// glossy, with a faint purple rainbow under a clear coat.
    /// </summary>
    private static StandardMaterial3D DiscDataMaterial(DiscFinish finish, float reflectivity, bool contrast)
    {
        if (_discDataMaterials.TryGetValue((finish, reflectivity, contrast), out var cached))
            return cached;
        var material = contrast ? new StandardMaterial3D { AlbedoColor = finish == DiscFinish.Black ? Colors.Black : Colors.White, Roughness = 0.4f }
            : finish == DiscFinish.Black
                ? new StandardMaterial3D
                {
                    AlbedoTexture = DiscDataTexture(finish), Metallic = 0.35f * reflectivity, Roughness = 0.12f, MetallicSpecular = 0.8f,
                    ClearcoatEnabled = true, Clearcoat = reflectivity, ClearcoatRoughness = 0.04f
                }
                : new StandardMaterial3D { AlbedoTexture = DiscDataTexture(finish), Metallic = 0.9f * reflectivity, Roughness = 0.16f };
        return _discDataMaterials[(finish, reflectivity, contrast)] = material;
    }

    /// <summary>
    /// The colour of a disc's data side: its base with the soft rainbow that the pits split from the light, generated
    /// once per finish.
    /// </summary>
    private static ImageTexture DiscDataTexture(DiscFinish finish = DiscFinish.Silver)
    {
        if (_discDataTextures.TryGetValue(finish, out var cached))
            return cached;
        const int side = 256;
        bool black = finish == DiscFinish.Black;
        var basis = black ? new Color(0.03f, 0.028f, 0.04f) : new Color(0.8f, 0.82f, 0.86f);
        using var image = Image.CreateEmpty(side, side, false, Image.Format.Rgb8);
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                var point = new Vector2(x + 0.5f - side / 2f, y + 0.5f - side / 2f) / (side / 2f);
                float angle = Mathf.Atan2(point.Y, point.X) / Mathf.Tau + 0.5f;
                float radius = point.Length();
                // Two soft bands of colour cross the disc, as a light above it would show; on black, only a purple sheen.
                float hue = black ? 0.72f + 0.1f * Mathf.Sin(radius * 6) : Mathf.PosMod(angle * 2 + radius * 0.6f, 1);
                float band = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * Mathf.Tau)), 3);
                var rainbow = Color.FromHsv(hue, black ? 0.6f : 0.5f, black ? 0.35f : 1);
                image.SetPixel(x, y, basis.Lerp(rainbow, (black ? 0.22f : 0.32f) * band + 0.06f));
            }
        }
        return _discDataTextures[finish] = ImageTexture.CreateFromImage(image);
    }

    private static ImageTexture? _pageEdgeTexture;
    private static StandardMaterial3D? _pageEdgeMaterial;

    /// <summary>The material of the page block of every manual, shared.</summary>
    private static StandardMaterial3D PageEdgeMaterial() =>
        _pageEdgeMaterial ??= new StandardMaterial3D { AlbedoTexture = PageEdgeTexture(), Roughness = 0.85f, MetallicSpecular = 0.15f };

    /// <summary>The edge of a block of pages: thin lines of paper, lighter and darker, along its thickness.</summary>
    private static ImageTexture PageEdgeTexture()
    {
        if (_pageEdgeTexture is not null)
            return _pageEdgeTexture;
        using var image = Image.CreateEmpty(4, 64, false, Image.Format.Rgb8);
        var random = new Random(7);
        for (int y = 0; y < 64; y++)
        {
            float shade = 0.9f + (float)random.NextDouble() * 0.07f - (y % 3 == 0 ? 0.06f : 0);
            for (int x = 0; x < 4; x++)
                image.SetPixel(x, y, new Color(shade, shade * 0.985f, shade * 0.95f));
        }
        return _pageEdgeTexture = ImageTexture.CreateFromImage(image);
    }

    /// <summary>A soft round shadow or glow: white in the centre fading to transparent, for a contact shadow.</summary>
    private static GradientTexture2D RadialFade(float inner = 0)
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(1, 1, 1, 1));
        gradient.SetColor(1, new Color(1, 1, 1, 0));
        gradient.SetOffset(0, inner);
        return new GradientTexture2D
        {
            Gradient = gradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
            Width = 256, Height = 256
        };
    }

    private static MeshInstance3D AddPart(Node3D parent, string name, Mesh mesh, Material material, Vector3 position, Vector3? rotation = null)
    {
        var instance = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position, RotationDegrees = rotation ?? Vector3.Zero };
        parent.AddChild(instance);
        return instance;
    }

    /// <summary>Flat text printed on a surface, for the provisional cover and the labels of media without artwork.</summary>
    private static Label3D PrintedText(Node3D parent, string name, string text, float width, Vector3 position, Vector3 rotation, Color ink,
        int fontSize = 110, bool bold = false)
    {
        const int pixels = 1000;
        var label = new Label3D
        {
            Name = name, Text = text, PixelSize = width / pixels, Width = pixels, FontSize = fontSize, OutlineSize = 0, Modulate = ink,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, Position = position,
            RotationDegrees = rotation, DoubleSided = false, Shaded = true, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
        if (bold)
            label.OutlineSize = 6;
        label.OutlineModulate = ink;
        parent.AddChild(label);
        return label;
    }
}
