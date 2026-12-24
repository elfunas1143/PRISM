using Godot;

/// <summary>
/// The small pieces of the XMB's redesign (canvas approved 2026-12-23): the timeline with its knob, the round controls,
/// the pills, the control hints in coloured circles, and the shaders of the turning record and of the cover's reflection.
/// </summary>
public static class XmbParts
{
    public static readonly Color Green = new("3fd07a"), Red = new("ff5a5a"), Blue = new("4f9bff"), Yellow = new("ffc23a");

    /// <summary>Places a control by hand inside its parent.</summary>
    public static T Put<T>(Control parent, T child, float x, float y, float width, float height) where T : Control
    {
        parent.AddChild(child);
        child.Position = new Vector2(x, y);
        child.Size = new Vector2(width, height);
        return child;
    }

    public static StyleBoxFlat Box(Color fill, float radius, float padX = 0, float padY = 0)
    {
        var box = new StyleBoxFlat { BgColor = fill, ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY };
        box.SetCornerRadiusAll((int)Math.Round(radius));
        return box;
    }

    /// <summary>A small rounded label over the picture (★ Favorito, ▶ Tráiler…).</summary>
    public static Label Pill(string text, int font, float unit)
    {
        var pill = XmbKit.Text("XmbPill", font, medium: true);
        pill.Text = text;
        pill.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        pill.VerticalAlignment = VerticalAlignment.Center;
        pill.CustomMinimumSize = new Vector2(0, 24 * unit);
        pill.AddThemeStyleboxOverride("normal", Box(new Color(1, 1, 1, 0.16f), 12 * unit, 11 * unit));
        return pill;
    }

    public static Texture2D? Blend(params (float At, Color Color)[] stops) => new GradientTexture2D
    {
        Gradient = new Gradient { Offsets = [.. stops.Select(stop => stop.At)], Colors = [.. stops.Select(stop => stop.Color)] },
        Width = 256, Height = 4, FillFrom = Vector2.Zero, FillTo = new Vector2(1, 0)
    };

    /// <summary>A gradient across (or down) a rectangle.</summary>
    public static TextureRect Shade(string name, bool down, params (float At, Color Color)[] stops)
    {
        var texture = (GradientTexture2D)Blend(stops)!;
        if (down)
            (texture.Width, texture.Height, texture.FillTo) = (4, 256, new Vector2(0, 1));
        return new TextureRect { Name = name, Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore };
    }

    public static ShaderMaterial Material(string code)
    {
        using var shader = new Shader { Code = code };
        return new ShaderMaterial { Shader = shader };
    }

    /// <summary>A vinyl record whose label is the cover: the texture turns by <c>angle</c>, which stops with the music.</summary>
    public const string RecordShader = """
        shader_type canvas_item;
        uniform float angle = 0.0;
        uniform float ring = 0.0;
        uniform float label = 0.30;
        uniform float plain = 0.0;
        // The colour of the fragment already carries the picture: an album without a cover, whose picture is the note, cut the record to its shape.
        varying float fade;
        void vertex() {
            fade = COLOR.a;
        }
        void fragment() {
            vec2 p = UV * 2.0 - 1.0;
            float r = length(p);
            float groove = 0.5 + 0.5 * sin(r * 190.0);
            vec3 c = mix(vec3(0.05), vec3(0.115), groove);
            vec2 d = p / max(r, 0.001);
            c += pow(abs(dot(d, vec2(0.7071, 0.7071))), 10.0) * 0.10;
            c = mix(c, vec3(0.07), plain);
            if (r < label) {
                vec2 q = mat2(vec2(cos(angle), -sin(angle)), vec2(sin(angle), cos(angle))) * p / label;
                vec4 paper = texture(TEXTURE, q * 0.5 + 0.5);
                c = mix(mix(vec3(0.86), paper.rgb, paper.a), vec3(0.82), plain);
            }
            if (r < 0.035)
                c = vec3(0.06);
            float soft = fwidth(r) * 1.5;
            c = mix(c, vec3(0.75), ring * smoothstep(0.95 - soft, 0.95, r));
            COLOR = vec4(c, (1.0 - smoothstep(1.0 - soft, 1.0, r)) * fade);
        }
        """;

    /// <summary>The floor's reflection of a cover drawn upside down: strongest at the edge it touches.</summary>
    public const string ReflectionShader = """
        shader_type canvas_item;
        uniform float reach = 0.24;
        void fragment() {
            float away = 1.0 - UV.y;
            COLOR = vec4(texture(TEXTURE, UV).rgb, 0.25 * clamp(1.0 - away / reach, 0.0, 1.0));
        }
        """;

    /// <summary>The options band: the XMB blurred behind it, darkening from its left edge as in the canvas.</summary>
    public const string BandShader = """
        shader_type canvas_item;
        uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
        void fragment() {
            vec3 behind = textureLod(screen_texture, SCREEN_UV, 2.6).rgb;
            float dark = UV.x < 0.18 ? mix(0.25, 0.72, UV.x / 0.18) : mix(0.72, 0.80, (UV.x - 0.18) / 0.82);
            COLOR = vec4(behind * (1.0 - dark), 1.0);
        }
        """;
}

/// <summary>A thin line of progress with its glowing knob, the buffered part and the chapter marks; a click moves to a point.</summary>
public sealed partial class XmbTimeline : Control
{
    private double _value, _buffered;
    private IReadOnlyList<double> _marks = [];

    public float Thickness { get; init; } = 4;
    public float Knob { get; init; } = 8;
    public Action<double>? Seek { get; init; }

    public double Value { get => _value; set => Set(ref _value, value); }
    public double Buffered { get => _buffered; set => Set(ref _buffered, value); }
    public IReadOnlyList<double> Marks { get => _marks; set { _marks = value; QueueRedraw(); } }

    private void Set(ref double field, double value)
    {
        value = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
        if (Math.Abs(field - value) < 0.0002)
            return;
        field = value;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (Seek is null || Size.X < 1)
            return;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            Seek(Math.Clamp(click.Position.X / Size.X, 0, 1));
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        float middle = Size.Y / 2, at = (float)_value * Size.X;
        void Line(float from, float to, float alpha)
        {
            if (to - from < 1)
                return;
            var box = XmbParts.Box(new Color(1, 1, 1, alpha), Thickness / 2);
            DrawStyleBox(box, new Rect2(from, middle - Thickness / 2, to - from, Thickness));
        }
        Line(0, Size.X, 0.25f);
        if (_buffered > _value)
            Line(at, (float)_buffered * Size.X, 0.4f);
        Line(0, at, 1);
        foreach (double mark in _marks)
            DrawRect(new Rect2((float)mark * Size.X, middle - Thickness * 0.7f, Math.Max(2, Thickness * 0.6f), Thickness * 1.4f), new Color(0, 0, 0, 0.5f));
        if (Knob <= 0)
            return;
        for (int ring = 4; ring > 0; ring--)
            DrawCircle(new Vector2(at, middle), Knob * (1 + ring * 0.28f), new Color(1, 1, 1, 0.10f), antialiased: true);
        DrawCircle(new Vector2(at, middle), Knob, Colors.White, antialiased: true);
    }
}

/// <summary>A round control: a faint white disc with an icon or a short text; lit, it is white with a glow and dark ink.</summary>
public sealed partial class XmbRound : Button
{
    private static readonly Color Ink = new("1a0a10");
    private readonly float _unit;
    private bool? _lit;

    public XmbRound(string name, string caption, float side, float unit, int font, Action pressed)
    {
        Name = name;
        _unit = unit;
        FocusMode = FocusModeEnum.None;
        AccessibilityName = TooltipText = caption;
        CustomMinimumSize = Size = new Vector2(side, side);
        IconAlignment = HorizontalAlignment.Center;
        VerticalIconAlignment = VerticalAlignment.Center;
        AddThemeFontOverride("font", XmbKit.Medium);
        AddThemeFontSizeOverride("font_size", font);
        Pressed += pressed;
        Lit = false;
    }

    /// <summary>The icon's name, or a text of a few characters when there is no such icon.</summary>
    public string Face
    {
        set
        {
            if (HasMeta("face") && (string)GetMeta("face") == value)
                return;
            SetMeta("face", value);
            bool drawn = UniversalIcons.Has(value);
            Icon = drawn ? UniversalIcons.Get(value, (int)Math.Round(20 * _unit)) : null;
            Text = drawn ? "" : value;
        }
    }

    public bool Lit
    {
        set
        {
            if (_lit == value)
                return;
            _lit = value;
            StyleBoxFlat Disc(float alpha)
            {
                var box = XmbParts.Box(value ? Colors.White : new Color(1, 1, 1, alpha), 200);
                box.CornerDetail = 20;
                if (value)
                    (box.ShadowColor, box.ShadowSize) = (new Color(1, 1, 1, 0.28f), (int)(12 * _unit));
                return box;
            }
            AddThemeStyleboxOverride("normal", Disc(0.12f));
            AddThemeStyleboxOverride("hover", Disc(0.24f));
            AddThemeStyleboxOverride("pressed", Disc(0.32f));
            AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "icon_normal_color", "icon_hover_color",
                "icon_pressed_color", "icon_focus_color" })
                AddThemeColorOverride(state, value ? Ink : Colors.White);
        }
    }
}

/// <summary>The green switch of the options.</summary>
public sealed partial class XmbSwitch : Control
{
    private bool _on;
    public bool On { get => _on; set { _on = value; QueueRedraw(); } }

    public override void _Draw()
    {
        DrawStyleBox(XmbParts.Box(_on ? XmbParts.Green : new Color(1, 1, 1, 0.25f), Size.Y / 2), new Rect2(Vector2.Zero, Size));
        DrawCircle(new Vector2(_on ? Size.X - Size.Y / 2 : Size.Y / 2, Size.Y / 2), Size.Y * 0.35f, Colors.White, antialiased: true);
    }
}

/// <summary>Five thin bars that move while the song plays and rest low when it is paused.</summary>
public sealed partial class XmbEqualizer : Control
{
    private static readonly float[] Rest = [6, 11, 8, 12, 5];
    private double _time;
    public bool Playing { get; set; }
    public bool Still { get; init; }

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
            return;
        if (Playing && !Still)
            _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float unit = Size.Y / 12;
        for (int index = 0; index < 5; index++)
        {
            float height = !Playing ? 3 : Still ? Rest[index] : 7 + 5 * MathF.Sin((float)_time * (5 + index * 1.3f) + index * 2.1f);
            DrawRect(new Rect2(index * 4 * unit, Size.Y - height * unit, 2 * unit, height * unit), Colors.White);
        }
    }
}
