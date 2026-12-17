using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The clocks of the Shelf (instrucción del usuario, 2026-12-17), small pieces of furniture instead of a plate with text:
/// a digital alarm clock with LED digits, a clock of falling cards, a small screen with any digital face of the Grid and
/// an analogue desk clock, all standing on top of the bookcase, and a round wall clock. Their faces are the Grid's own,
/// drawn into a texture that changes exactly when the minute (or the second shown) does, only while the clock is in
/// view; the luminous ones light the wood around them a little and dim at night.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The night of a clock's screen: from 22:00 to 7:00 its digits and their glow dim.</summary>
    private static bool ShelfClockNight(DateTime time) => time.Hour >= 22 || time.Hour < 7;

    /// <summary>
    /// A clock's case at scale 1, in Shelf units: front width, height and depth. A standing clock's origin is the middle of
    /// its foot; a wall clock's, the centre of its dial.
    /// </summary>
    private static Vector3 ShelfClockSize(ShelfClockModel model) => model switch
    {
        ShelfClockModel.Alarm => new Vector3(2.3f, 1.25f, 1.0f),
        ShelfClockModel.Flip => new Vector3(2.5f, 1.5f, 1.1f),
        ShelfClockModel.Screen => new Vector3(2.2f, 1.9f, 0.8f),
        ShelfClockModel.Desk => new Vector3(1.8f, 2.05f, 0.8f),
        _ => new Vector3(1.4f, 1.4f, 0.2f)
    };

    private static bool ShelfClockRound(ShelfClockModel model) => model is ShelfClockModel.Desk or ShelfClockModel.Wall;

    /// <summary>
    /// Builds a clock in <paramref name="holder"/> and returns its front size. The dial only redraws while
    /// <paramref name="inView"/> says the clock is on screen.
    /// </summary>
    private Vector2 AddShelfClock(Node3D holder, ShelfClock clock, float scale, bool reduceMotion, bool highContrast, Color frameColour,
        Func<bool> inView)
    {
        var size = ShelfClockSize(clock.Model);
        var dial = new ShelfClockDial(clock, PlayCulture(), reduceMotion, GetThemeDefaultFont() ?? ThemeDB.FallbackFont) { Name = "ShelfClockFace" };
        bool round = ShelfClockRound(clock.Model);
        // The dial's area on the case, and its pixels: sharp enough up close.
        var face = clock.Model switch
        {
            ShelfClockModel.Alarm => new Vector2(1.9f, 0.78f),
            ShelfClockModel.Flip => new Vector2(2.2f, 1.06f),
            ShelfClockModel.Screen => new Vector2(1.96f, 1.3f),
            ShelfClockModel.Desk => new Vector2(1.44f, 1.44f),
            _ => new Vector2(1.18f, 1.18f)
        };
        var pixels = new Vector2I(512, Mathf.RoundToInt(512 * face.Y / face.X));
        var viewport = new SubViewport
        {
            Name = "ShelfClockViewport", Size = pixels, Disable3D = true, TransparentBg = round,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once, RenderTargetClearMode = SubViewport.ClearMode.Always
        };
        dial.Size = pixels;
        viewport.AddChild(dial);
        holder.AddChild(viewport);
        bool luminous = clock.Model is ShelfClockModel.Alarm or ShelfClockModel.Screen;
        // A luminous screen only gives light (its unlit segments stay dark, the room's light does not wash them out); the
        // cards and the dials are lit by the room. A round dial is cut round, over a pale backing for the glass styles.
        Material screen;
        StandardMaterial3D? glowing = null;
        if (round)
        {
            var dialMaterial = new ShaderMaterial { Shader = ShelfRoundDialShader(highContrast) };
            dialMaterial.SetShaderParameter("face", viewport.GetTexture());
            dialMaterial.SetShaderParameter("backing", dial.Transparent ? new Color("eef2f6") : new Color("f4f1ea"));
            screen = dialMaterial;
        }
        else
            screen = glowing = new StandardMaterial3D
            {
                AlbedoTexture = luminous ? null : viewport.GetTexture(), AlbedoColor = luminous ? Colors.Black : Colors.White, Roughness = 0.35f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
                ShadingMode = highContrast ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
                EmissionEnabled = luminous, EmissionTexture = luminous ? viewport.GetTexture() : null, Emission = Colors.Black
            };
        if (luminous && highContrast && glowing is not null)
        {
            glowing.AlbedoTexture = viewport.GetTexture();
            glowing.AlbedoColor = Colors.White;
        }

        Color plastic = highContrast ? Colors.Black : new Color("1d1f24");
        var caseMaterial = PlainMaterial(plastic, 0.45f);
        float dialZ;
        float dialY;
        switch (clock.Model)
        {
            case ShelfClockModel.Alarm:
                ShelfBox(holder, "ShelfClockCase", new Vector3(size.X, size.Y - 0.08f, size.Z), new Vector3(0, 0.08f + (size.Y - 0.08f) / 2, 0), caseMaterial);
                ShelfBox(holder, "ShelfClockWindow", new Vector3(2.02f, 0.9f, 0.02f), new Vector3(0, 0.68f, size.Z / 2 + 0.005f), PlainMaterial(Colors.Black, 0.2f));
                ShelfBox(holder, "ShelfClockSnooze", new Vector3(0.7f, 0.07f, 0.3f), new Vector3(0, size.Y + 0.03f, -0.1f), PlainMaterial(new Color("b33a2a"), 0.5f));
                foreach (float x in new[] { -0.85f, 0.85f })
                    ShelfBox(holder, "ShelfClockFoot", new Vector3(0.3f, 0.08f, 0.6f), new Vector3(x, 0.04f, 0), PlainMaterial(new Color("101114"), 0.8f));
                (dialY, dialZ) = (0.68f, size.Z / 2 + 0.02f);
                break;
            case ShelfClockModel.Flip:
                var cream = PlainMaterial(highContrast ? Colors.White : new Color("e9e2d0"), 0.55f);
                ShelfBox(holder, "ShelfClockCase", new Vector3(size.X, size.Y - 0.1f, size.Z), new Vector3(0, 0.1f + (size.Y - 0.1f) / 2, 0), cream);
                ShelfBox(holder, "ShelfClockWindow", new Vector3(2.32f, 1.18f, 0.02f), new Vector3(0, 0.8f, size.Z / 2 + 0.005f), PlainMaterial(new Color("2a2b2f"), 0.4f));
                foreach (float x in new[] { -1.0f, 1.0f })
                    ShelfBox(holder, "ShelfClockFoot", new Vector3(0.25f, 0.1f, 0.8f), new Vector3(x, 0.05f, 0), PlainMaterial(new Color("8b7a5e"), 0.5f, 0.4f));
                (dialY, dialZ) = (0.8f, size.Z / 2 + 0.02f);
                break;
            case ShelfClockModel.Screen:
                ShelfBox(holder, "ShelfClockStand", new Vector3(0.9f, 0.12f, 0.7f), new Vector3(0, 0.06f, 0), caseMaterial);
                ShelfBox(holder, "ShelfClockNeck", new Vector3(0.22f, 0.32f, 0.12f), new Vector3(0, 0.28f, -0.1f), caseMaterial);
                ShelfBox(holder, "ShelfClockCase", new Vector3(size.X, 1.5f, 0.14f), new Vector3(0, 1.15f, 0), caseMaterial);
                (dialY, dialZ) = (1.15f, 0.08f);
                break;
            case ShelfClockModel.Desk:
                var brass = PlainMaterial(highContrast ? Colors.White : new Color("b08d57"), 0.3f, 0.8f);
                ShelfBox(holder, "ShelfClockStand", new Vector3(1.4f, 0.22f, 0.7f), new Vector3(0, 0.11f, 0), PlainMaterial(frameColour, 0.5f));
                Disc(holder, "ShelfClockCase", 0.86f, 0.36f, new Vector3(0, 1.17f, 0), brass);
                (dialY, dialZ) = (1.17f, 0.185f);
                break;
            default:
                Disc(holder, "ShelfClockCase", 0.7f, size.Z, Vector3.Zero, PlainMaterial(highContrast ? Colors.White : frameColour, 0.45f));
                (dialY, dialZ) = (0, size.Z / 2 + 0.005f);
                break;
        }
        using (var quad = new QuadMesh { Size = face })
            holder.AddChild(new MeshInstance3D { Name = "ShelfClockDial", Mesh = quad, MaterialOverride = screen, Position = new Vector3(0, dialY, dialZ) });
        // The glass over an analogue dial: a faint reflection.
        if (round && !highContrast)
            using (var glass = new QuadMesh { Size = face })
                holder.AddChild(new MeshInstance3D
                {
                    Name = "ShelfClockGlass", Mesh = glass, Position = new Vector3(0, dialY, dialZ + 0.01f),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(1, 1, 1, 0.06f), Roughness = 0.05f, Metallic = 0.2f,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoTexture = RoundMask()
                    }
                });
        // The digits of a luminous clock light the wood in front of them a little.
        OmniLight3D? glow = null;
        if (luminous && !highContrast)
        {
            glow = new OmniLight3D
            {
                Name = "ShelfClockGlow", Position = new Vector3(0, 0.12f, size.Z / 2 + 0.35f), OmniRange = 2f * scale, ShadowEnabled = false,
                LightColor = clock.Model == ShelfClockModel.Alarm ? new Color("65ff67") : new Color("cfe3ff")
            };
            holder.AddChild(glow);
        }
        bool night = !ShelfClockNight(DateTime.Now);
        void Dim()
        {
            bool now = ShelfClockNight(DateTime.Now);
            if (now == night)
                return;
            night = now;
            if (glowing is not null)
                glowing.EmissionEnergyMultiplier = night ? 0.5f : 1.3f;
            if (glow is not null)
                glow.LightEnergy = night ? 0.08f : 0.2f;
        }
        Dim();
        dial.Tick();
        // Every tenth of a second while in view: the face redraws when the Grid's face says it changed, so the minute turns
        // exactly on time, a second hand sweeps and the cards fall; out of view nothing is drawn at all.
        var timer = new Godot.Timer { Name = "ShelfClockTimer", WaitTime = 0.1, Autostart = true };
        timer.Timeout += () =>
        {
            if (!inView())
                return;
            Dim();
            if (dial.Tick())
            {
                dial.QueueRedraw();
                viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            }
        };
        holder.AddChild(timer);
        return new Vector2(size.X, size.Y);
    }

    /// <summary>
    /// The selection around a clock follows its shape: a ring behind a round dial, an outline of the case behind the others.
    /// </summary>
    private static void AddShelfClockFocus(Node3D holder, ShelfClockModel model, Color colour)
    {
        var size = ShelfClockSize(model);
        var material = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        if (model == ShelfClockModel.Wall)
            Disc(holder, "ShelfDecorationFocus", size.X / 2 + 0.14f, 0.02f, new Vector3(0, 0, -size.Z / 2 - 0.02f), material);
        else if (model == ShelfClockModel.Desk)
        {
            Disc(holder, "ShelfDecorationFocus", 0.86f + 0.12f, 0.02f, new Vector3(0, 1.17f, -0.2f), material);
            ShelfBox(holder, "ShelfDecorationFocusFoot", new Vector3(1.64f, 0.34f, 0.02f), new Vector3(0, 0.17f, -0.37f), material);
        }
        else
        {
            float bottom = model == ShelfClockModel.Screen ? 0.3f : 0;
            ShelfBox(holder, "ShelfDecorationFocus", new Vector3(size.X + 0.24f, size.Y - bottom + 0.24f, 0.02f),
                new Vector3(0, bottom + (size.Y - bottom) / 2, -size.Z / 2 - 0.03f), material);
        }
    }

    /// <summary>A flat cylinder facing the room.</summary>
    private static void Disc(Node3D holder, string name, float radius, float depth, Vector3 position, Material material)
    {
        using var mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = depth, RadialSegments = 48 };
        holder.AddChild(new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, Position = position, RotationDegrees = new Vector3(90, 0, 0) });
    }

    private static readonly Dictionary<bool, Shader> ShelfRoundDialShaders = [];

    /// <summary>A dial cut round, over a backing colour where the face is transparent.</summary>
    private static Shader ShelfRoundDialShader(bool unshaded)
    {
        if (ShelfRoundDialShaders.TryGetValue(unshaded, out var cached))
            return cached;
        var shader = new Shader
        {
            Code = $$"""
                shader_type spatial;
                render_mode cull_back{{(unshaded ? ", unshaded" : "")}};
                uniform sampler2D face : source_color, filter_linear_mipmap, repeat_disable;
                uniform vec3 backing : source_color = vec3(0.95);
                void fragment() {
                    if (length(UV - vec2(0.5)) > 0.5) {
                        discard;
                    }
                    vec4 colour = texture(face, UV);
                    ALBEDO = mix(backing, colour.rgb, colour.a);
                    ROUGHNESS = 0.4;
                }
                """
        };
        ShelfRoundDialShaders[unshaded] = shader;
        return shader;
    }

    private static ImageTexture? _shelfRoundMask;

    /// <summary>A white disc on transparency, so the glass of a round dial is round.</summary>
    private static ImageTexture RoundMask()
    {
        if (_shelfRoundMask is not null)
            return _shelfRoundMask;
        const int side = 128;
        var image = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float distance = new Vector2(x + 0.5f - side / 2f, y + 0.5f - side / 2f).Length() / (side / 2f);
                // Brighter towards the upper left, as light from the room.
                float shine = Mathf.Clamp(1.2f - (x + y) / (float)side, 0.3f, 1);
                image.SetPixel(x, y, new Color(1, 1, 1, distance <= 1 ? shine : 0));
            }
        return _shelfRoundMask = ImageTexture.CreateFromImage(image);
    }
}
