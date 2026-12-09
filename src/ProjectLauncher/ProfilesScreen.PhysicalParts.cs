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

    /// <summary>A solid plate with rounded corners, centred, its faces on ±Z. The faces map the whole texture.</summary>
    private static ArrayMesh RoundedSlab(Vector3 size, float radius)
    {
        var outline = RoundedOutline(new Vector2(size.X, size.Y), radius);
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
            var (a, normalA) = outline[index];
            var (b, normalB) = outline[(index + 1) % outline.Length];
            // Godot draws clockwise triangles as front faces.
            Vertex(new Vector3(0, 0, front), Vector3.Back, Uv(Vector2.Zero, false));
            Vertex(new Vector3(b.X, b.Y, front), Vector3.Back, Uv(b, false));
            Vertex(new Vector3(a.X, a.Y, front), Vector3.Back, Uv(a, false));
            Vertex(new Vector3(0, 0, back), Vector3.Forward, Uv(Vector2.Zero, true));
            Vertex(new Vector3(a.X, a.Y, back), Vector3.Forward, Uv(a, true));
            Vertex(new Vector3(b.X, b.Y, back), Vector3.Forward, Uv(b, true));
            Side(tool, a, b, normalA, normalB, front, back, index, outline.Length);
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
                // Clear plastic: almost no colour of its own, a sharp reflection and the insert seen through it.
                material.AlbedoColor = new Color(color, 0.14f);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.Roughness = 0.05f;
                material.MetallicSpecular = 0.75f;
                break;
            case ShellKind.Translucent:
                material.AlbedoColor = new Color(color, 0.86f);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.Roughness = 0.2f;
                material.MetallicSpecular = 0.6f;
                break;
            case ShellKind.Metal:
                material.Metallic = 0.85f;
                material.Roughness = 0.3f;
                break;
            case ShellKind.Cardboard:
                material.Roughness = 0.86f;
                material.MetallicSpecular = 0.25f;
                break;
            case ShellKind.Paper:
                material.Roughness = 0.74f;
                material.MetallicSpecular = 0.3f;
                break;
            default:
                // Moulded plastic with a satin finish.
                material.Roughness = 0.36f;
                material.MetallicSpecular = 0.5f;
                break;
        }
        // High contrast keeps the finish of the material and only reduces its colour to black or white.
        if (contrast)
            material.AlbedoColor = new Color(color.Luminance > 0.5f ? Colors.White : Colors.Black, material.AlbedoColor.A);
        return material;
    }

    private static StandardMaterial3D PlainMaterial(Color color, float roughness, float metallic = 0) =>
        new() { AlbedoColor = color, Roughness = roughness, Metallic = metallic };

    /// <summary>The clear film over a printed insert: barely visible, it only adds a glossy reflection.</summary>
    private static StandardMaterial3D SleeveMaterial() => new()
    {
        AlbedoColor = new Color(1, 1, 1, 0.045f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.04f,
        MetallicSpecular = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Back
    };

    /// <summary>A printed surface: artwork on paper or card, matte with a slight sheen.</summary>
    private static StandardMaterial3D PrintMaterial(Texture2D texture, bool transparent = false) => new()
    {
        AlbedoTexture = texture, Roughness = 0.58f, MetallicSpecular = 0.4f,
        Transparency = transparent ? BaseMaterial3D.TransparencyEnum.AlphaScissor : BaseMaterial3D.TransparencyEnum.Disabled
    };

    private static ImageTexture? _discDataTexture;

    /// <summary>
    /// The data side of an optical disc: silver with the faint rainbow that the pits split from the light, generated
    /// once and shared by every disc.
    /// </summary>
    private static ImageTexture DiscDataTexture()
    {
        if (_discDataTexture is not null)
            return _discDataTexture;
        const int side = 256;
        using var image = Image.CreateEmpty(side, side, false, Image.Format.Rgb8);
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                var point = new Vector2(x + 0.5f - side / 2f, y + 0.5f - side / 2f) / (side / 2f);
                float angle = Mathf.Atan2(point.Y, point.X) / Mathf.Tau + 0.5f;
                float radius = point.Length();
                // Two soft bands of colour cross the disc, as a light above it would show.
                float hue = Mathf.PosMod(angle * 2 + radius * 0.6f, 1);
                float band = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * Mathf.Tau)), 3);
                var rainbow = Color.FromHsv(hue, 0.5f, 1);
                var silver = new Color(0.8f, 0.82f, 0.86f);
                image.SetPixel(x, y, silver.Lerp(rainbow, 0.32f * band + 0.06f));
            }
        }
        return _discDataTexture = ImageTexture.CreateFromImage(image);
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
