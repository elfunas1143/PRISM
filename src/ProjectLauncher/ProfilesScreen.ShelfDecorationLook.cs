using Godot;
using ProjectLauncher.Core;

/// <summary>
/// How an image decoration looks on the Shelf's base (instrucción del usuario, 2026-12-17): a die-cut sticker with a
/// white edge that follows the picture's outline and a soft shadow on the wood, a print with a mat in a frame behind
/// glass, or the plain picture as before. GIFs only animate while they are in view, and a decoration that is put down
/// presses onto the base.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The longest side of an image decoration at scale 1, in Shelf units.</summary>
    private const float ShelfDecorationSide = 2.2f;
    /// <summary>The longest side, in pixels, an image decoration is decoded at: sharp up close, light for a full base.</summary>
    private const int ShelfDecorationPixels = 1024;
    /// <summary>The sizes offered by the decoration editor (2026-12-17): small, medium and large.</summary>
    private static readonly float[] ShelfDecorationSizes = [0.7f, 1f, 1.5f];

    private static readonly Dictionary<bool, Shader> ShelfStickerShaders = [];

    /// <summary>
    /// The sticker: the picture, a white die-cut edge grown from its alpha (a rounded edge around a photo without
    /// transparency) and a soft shadow, with a slight vinyl sheen. In high contrast it is unshaded.
    /// </summary>
    private static Shader ShelfStickerShader(bool unshaded)
    {
        if (ShelfStickerShaders.TryGetValue(unshaded, out var cached))
            return cached;
        var shader = new Shader
        {
            Code = $$"""
                shader_type spatial;
                render_mode blend_mix, cull_back, depth_draw_opaque{{(unshaded ? ", unshaded" : "")}};
                uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
                uniform vec2 picture_size = vec2(2.0);
                uniform float margin = 0.2;
                uniform float edge = 0.07;
                uniform vec2 shadow_offset = vec2(0.03, 0.05);
                uniform vec3 paper = vec3(0.97, 0.96, 0.93);

                float coverage(vec2 uv, float lod) {
                    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0)
                        return 0.0;
                    return textureLod(picture, uv, lod).a;
                }

                float grown(vec2 uv, float radius, float lod) {
                    float alpha = coverage(uv, lod);
                    for (int index = 0; index < 16; index++) {
                        float angle = float(index) * 0.39269908;
                        vec2 step = vec2(cos(angle), sin(angle)) * radius / picture_size;
                        alpha = max(alpha, max(coverage(uv + step, lod), coverage(uv + step * 0.5, lod)));
                    }
                    return alpha;
                }

                void fragment() {
                    vec2 uv = (UV * (picture_size + 2.0 * margin) - margin) / picture_size;
                    vec4 image = vec4(0.0);
                    if (uv.x >= 0.0 && uv.y >= 0.0 && uv.x <= 1.0 && uv.y <= 1.0)
                        image = texture(picture, uv);
                    float border = smoothstep(0.08, 0.45, grown(uv, edge, 1.0));
                    float shadow = 0.32 * smoothstep(0.02, 0.6, grown(uv - shadow_offset / picture_size, edge * 1.2, 3.0));
                    float sticker = max(border, image.a);
                    vec3 colour = mix(paper, image.rgb, image.a);
                    float alpha = sticker + shadow * (1.0 - sticker);
                    ALBEDO = colour * sticker / max(alpha, 0.0001);
                    ALPHA = alpha;
                    ROUGHNESS = mix(0.95, 0.32, sticker);
                    SPECULAR = mix(0.2, 0.65, sticker);
                }
                """
        };
        ShelfStickerShaders[unshaded] = shader;
        return shader;
    }

    /// <summary>The picture's size on the base at scale 1: its longest side is <see cref="ShelfDecorationSide"/>.</summary>
    private static Vector2 ShelfDecorationPictureSize(Texture2D frame)
    {
        float aspect = frame.GetWidth() / (float)Math.Max(1, frame.GetHeight());
        return aspect >= 1 ? new Vector2(ShelfDecorationSide, ShelfDecorationSide / aspect) : new Vector2(ShelfDecorationSide * aspect, ShelfDecorationSide);
    }

    /// <summary>
    /// Builds an image decoration inside <paramref name="holder"/> with its finish and returns how much of the base it
    /// covers, for the selection behind it. A GIF changes frame only while <paramref name="inView"/> says it is seen.
    /// </summary>
    private Vector2 AddShelfDecorationPicture(Node3D holder, GridWidgetMedia media, ShelfDecorationFinish finish, bool highContrast,
        Color frameColour, Func<bool> inView)
    {
        var size = ShelfDecorationPictureSize(media.Frames[0]);
        var shading = highContrast ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel;
        Action<Texture2D> show;
        Vector2 extent;
        switch (finish)
        {
            case ShelfDecorationFinish.Sticker:
            {
                float edge = 0.035f * ShelfDecorationSide, margin = edge * 1.2f + 0.09f;
                var material = new ShaderMaterial { Shader = ShelfStickerShader(highContrast) };
                material.SetShaderParameter("picture", media.Frames[0]);
                material.SetShaderParameter("picture_size", size);
                material.SetShaderParameter("margin", margin);
                material.SetShaderParameter("edge", edge);
                using var quad = new QuadMesh { Size = size + Vector2.One * margin * 2 };
                holder.AddChild(new MeshInstance3D { Name = "ShelfDecorationImage", Mesh = quad, MaterialOverride = material });
                show = frame => material.SetShaderParameter("picture", frame);
                extent = size + Vector2.One * edge * 2;
                break;
            }
            case ShelfDecorationFinish.Framed:
            {
                // A mat around the picture, a moulding in the furniture's colour, a faint glass and a soft shadow on the wood.
                // The whole frame, not only the picture, takes the decoration's size, so a print is not larger than a sticker.
                float mat = 0.11f * Math.Max(size.X, size.Y), bar = 0.13f, depth = 0.08f;
                float fit = ShelfDecorationSide / (Math.Max(size.X, size.Y) + 2 * (mat + bar));
                size *= fit;
                mat *= fit;
                var inner = size + Vector2.One * mat * 2;
                var outer = inner + Vector2.One * bar * 2;
                ShelfDecorationQuad(holder, "ShelfDecorationShadow", outer + Vector2.One * 0.12f, new Vector3(0.05f, -0.08f, 0.001f),
                    new StandardMaterial3D { AlbedoColor = new Color(0, 0, 0, 0.28f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
                ShelfDecorationQuad(holder, "ShelfDecorationMat", inner, new Vector3(0, 0, 0.01f),
                    new StandardMaterial3D { AlbedoColor = highContrast ? Colors.White : new Color("f1ebdd"), Roughness = 0.95f, ShadingMode = shading });
                var picture = new StandardMaterial3D { AlbedoTexture = media.Frames[0], Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    Roughness = 0.85f, ShadingMode = shading };
                ShelfDecorationQuad(holder, "ShelfDecorationImage", size, new Vector3(0, 0, 0.012f), picture);
                var moulding = new StandardMaterial3D { AlbedoColor = highContrast ? Colors.Black : frameColour, Roughness = 0.42f, Metallic = 0.05f, ShadingMode = shading };
                foreach (var (name, piece, place) in new[]
                {
                    ("Top", new Vector3(outer.X, bar, depth), new Vector3(0, (inner.Y + bar) / 2, depth / 2)),
                    ("Bottom", new Vector3(outer.X, bar, depth), new Vector3(0, -(inner.Y + bar) / 2, depth / 2)),
                    ("Left", new Vector3(bar, inner.Y, depth), new Vector3(-(inner.X + bar) / 2, 0, depth / 2)),
                    ("Right", new Vector3(bar, inner.Y, depth), new Vector3((inner.X + bar) / 2, 0, depth / 2))
                })
                {
                    using var box = new BoxMesh { Size = piece };
                    holder.AddChild(new MeshInstance3D { Name = "ShelfDecorationFrame" + name, Mesh = box, Position = place, MaterialOverride = moulding });
                }
                if (!highContrast)
                    ShelfDecorationQuad(holder, "ShelfDecorationGlass", inner, new Vector3(0, 0, depth * 0.75f),
                        new StandardMaterial3D { AlbedoColor = new Color(1, 1, 1, 0.045f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                            Roughness = 0.04f, Metallic = 0.1f, MetallicSpecular = 1 });
                show = frame => picture.AlbedoTexture = frame;
                extent = outer;
                break;
            }
            default:
            {
                // Lit by the room like printed paper, so it belongs to the base instead of glowing on it.
                var material = new StandardMaterial3D { AlbedoTexture = media.Frames[0], Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    Roughness = 0.85f, ShadingMode = shading };
                ShelfDecorationQuad(holder, "ShelfDecorationImage", size, Vector3.Zero, material);
                show = frame => material.AlbedoTexture = frame;
                extent = size;
                break;
            }
        }
        if (media.Frames.Length > 1)
            AnimateShelfDecoration(holder, media, show, inView);
        return extent;
    }

    /// <summary>
    /// The size a decoration covers at scale 1, as <see cref="AddShelfDecorationPicture"/> builds it: the picture with
    /// its sticker edge or its frame, or a widget's plate.
    /// </summary>
    private static Vector2 ShelfDecorationExtent(GridWidgetKind kind, GridWidgetMedia? media, ShelfDecorationFinish finish, ShelfClock? clock = null)
    {
        if (kind == GridWidgetKind.Clock && clock is not null)
        {
            var model = ShelfClockSize(clock.Model);
            return new Vector2(model.X, model.Y);
        }
        if (kind != GridWidgetKind.Image)
            return new Vector2(2.8f, 1.1f);
        if (media is null)
            return Vector2.One * ShelfDecorationSide;
        var size = ShelfDecorationPictureSize(media.Frames[0]);
        switch (finish)
        {
            case ShelfDecorationFinish.Sticker:
                return size + Vector2.One * 0.07f * ShelfDecorationSide;
            case ShelfDecorationFinish.Framed:
            {
                float mat = 0.11f * Math.Max(size.X, size.Y), bar = 0.13f;
                float fit = ShelfDecorationSide / (Math.Max(size.X, size.Y) + 2 * (mat + bar));
                return (size + Vector2.One * mat * 2) * fit + Vector2.One * bar * 2;
            }
            default:
                return size;
        }
    }

    private static void ShelfDecorationQuad(Node3D holder, string name, Vector2 size, Vector3 position, Material material)
    {
        using var quad = new QuadMesh { Size = size };
        holder.AddChild(new MeshInstance3D { Name = name, Mesh = quad, Position = position, MaterialOverride = material });
    }

    /// <summary>A GIF on the base: its frames go on only while it is in view, so a full base costs nothing off screen.</summary>
    private static void AnimateShelfDecoration(Node3D holder, GridWidgetMedia media, Action<Texture2D> show, Func<bool> inView)
    {
        int frame = 0;
        var timer = new Godot.Timer { Name = "ShelfDecorationAnimation", WaitTime = Math.Max(0.02f, media.Delays[0]), Autostart = true };
        holder.AddChild(timer);
        timer.Timeout += () =>
        {
            if (!inView())
            {
                timer.WaitTime = 0.25f;
                return;
            }
            frame = (frame + 1) % media.Frames.Length;
            show(media.Frames[frame]);
            timer.WaitTime = Math.Max(0.02f, media.Delays[frame]);
        };
    }

    /// <summary>
    /// A decoration being put down: it comes from just above the base, slightly larger and tilted, and presses onto it
    /// with a small give, as a sticker pressed with the thumb (2026-12-17).
    /// </summary>
    private static void PressShelfDecoration(Node3D holder)
    {
        var rest = holder.Transform;
        holder.Position = rest.Origin + new Vector3(0, 0.15f, 0.45f);
        holder.Scale = holder.Scale * 1.12f;
        holder.RotationDegrees = holder.RotationDegrees + new Vector3(-14, 0, 0);
        var tween = holder.CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(holder, "transform", rest, 0.32);
    }
}
