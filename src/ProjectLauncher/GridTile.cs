using Godot;
using ProjectLauncher.Core;

public enum GridTileKind { Game, Folder, Widget, Gap }

/// <summary>
/// One cell of the Grid (R3), drawn rather than built from controls: a rounded square with a thin white frame and a soft
/// shadow, as in iiSU. The face is clipped to the rounded shape by a shared shader; the badges sit on top, unclipped.
/// Tiles are reused while scrolling, so everything they show is set by <see cref="Bind"/>.
/// </summary>
public partial class GridTile : Control
{
    private static readonly Dictionary<(int, int, int), ShaderMaterial> Masks = [];
    private static Shader? _mask;
    private static Shader? _glassShader;
    private readonly Control _face = new() { Name = "Face", MouseFilter = MouseFilterEnum.Ignore };
    private readonly Control _badges = new() { Name = "Badges", MouseFilter = MouseFilterEnum.Ignore };
    private Texture2D[] _frames = [];
    private float[] _delays = [];
    private int _frame;
    private double _elapsed;
    private GridClockFace? _clock;
    private GridAnalogFace? _analog;
    private GridWidgetFace? _design;
    private GridSurface? _surface;
    private GridPlayTimeFace? _playTime;
    private Godot.Timer? _playTimeTimer;
    private ColorRect? _glass;

    public GridSurface? Surface { get; set; }
    /// <summary>The item index in the surface's plan, or -1 for an empty cell shown while editing.</summary>
    public int Item { get; set; } = -1;
    public int Slot { get; set; }
    public GridTileKind Kind { get; private set; } = GridTileKind.Gap;
    public long? GameId { get; private set; }
    public long? FolderId { get; private set; }
    public long? WidgetId { get; private set; }
    public string Title { get; set; } = "";
    public bool Occupied => Kind != GridTileKind.Gap;

    // What the face shows. The binder sets these; textures may arrive later from the loader.
    public Texture2D? Picture { get; set; }
    public Texture2D? Logo { get; set; }
    public Texture2D? LogoBackdrop { get; set; }
    /// <summary>A dark veil over a picture backdrop, so a logo on top of the game's own artwork stays readable.</summary>
    public float Scrim { get; set; }
    /// <summary>The picture goes over <see cref="Fill"/>: an icon with transparency shows the Grid's background through it.</summary>
    public bool PictureOverFill { get; set; }
    public Color Fill { get; set; } = new("3a4a6b");
    public Color Fill2 { get; set; } = new("1d2537");
    public bool Gradient { get; set; } = true;
    /// <summary>Text drawn on the face when there is no picture: the placeholder title, a folder name or widget lines.</summary>
    public string[] Lines { get; set; } = [];
    public string Caption { get; set; } = "";
    public Color Ink { get; set; } = Colors.White;
    public Texture2D?[] Thumbnails { get; set; } = [];
    public Texture2D? Glyph { get; set; }
    public bool Favorite { get; set; }
    /// <summary>An application shortcut: a badge at the top marks it apart from the games, like favourite or download.</summary>
    public bool AppBadge { get; set; }
    public bool NotInstalled { get; set; }
    public GameStatus Status { get; set; }
    public bool ShowIndicators { get; set; } = true;
    public bool Held { get; set; }
    public bool Editing { get; set; }
    public bool RemoveBadge { get; set; }
    /// <summary>Where the tile is gliding to while editing (the others make room for the one being moved).</summary>
    public Vector2? Goal { get; set; }
    /// <summary>A phase of its own, so the tiles of edit mode do not tremble in step.</summary>
    public float Wobble { get; set; }
    public Font? Font { get; set; }

    public bool Animated => _frames.Length > 1;
    public Texture2D? Icon => Picture ?? Logo;

    public GridTile()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _face.Draw += DrawFace;
        _badges.Draw += DrawBadges;
        AddChild(_face);
        AddChild(_badges);
    }

    public override void _Ready() => SetProcess(_frames.Length > 1 || _clock is not null || _analog is not null || _design is not null);

    /// <summary>Points the tile at an item; clears everything shown before, since tiles are reused.</summary>
    public void Bind(int item, int slot, GridTileKind kind, long id, string title)
    {
        Item = item;
        Slot = slot;
        Kind = kind;
        GameId = kind == GridTileKind.Game ? id : null;
        FolderId = kind == GridTileKind.Folder ? id : null;
        WidgetId = kind == GridTileKind.Widget ? id : null;
        Title = title;
        Name = kind == GridTileKind.Gap ? $"GridGap{slot}" : $"GridTile{slot}";
        Picture = Logo = LogoBackdrop = Glyph = null;
        PictureOverFill = false;
        _face.TextureFilter = TextureFilterEnum.ParentNode;
        Scrim = 0;
        Lines = [];
        Caption = "";
        Thumbnails = [];
        Favorite = NotInstalled = Held = RemoveBadge = AppBadge = false;
        Status = GameStatus.Pending;
        Ink = Colors.White;
        _frames = [];
        _delays = [];
        _clock = null;
        _analog = null;
        _design = null;
        _playTime = null;
        _playTimeTimer?.Stop();
        ResetShuffle();
        if (_glass is not null)
            _glass.Hide();
        SetProcess(false);
        Refresh();
    }

    internal void SetClock(GridClockFace clock)
    {
        _clock = clock;
        if (clock.CharacterArt)
            _face.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        if (clock.Default)
            Lines = clock.DefaultLines;
        SetProcess(true);
    }

    internal bool HasPlayTime(GridPlayTimeFace face) => ReferenceEquals(_playTime, face);
    internal bool PlayTimeHasPicture => _playTime?.HasPicture == true;

    internal void SetPlayTime(GridPlayTimeFace face, Func<TimeSpan> read)
    {
        _playTime = face;
        if (_playTimeTimer is null)
        {
            _playTimeTimer = new Godot.Timer { WaitTime = 15 };
            _playTimeTimer.Timeout += () =>
            {
                if (_playTime is { } live && IsVisibleInTree() && live.Update())
                    _face.QueueRedraw();
            };
            AddChild(_playTimeTimer);
        }
        face.Read = read;
        face.Update();
        if (IsInsideTree())
            _playTimeTimer.Start();
        else
            _playTimeTimer.Autostart = true;
    }

    /// <summary>The designed face of a last game, random game, image, application or music widget.</summary>
    internal GridWidgetFace? Design => _design;

    internal void SetDesign(GridWidgetFace design)
    {
        _design = design;
        _face.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(true);
        Refresh();
    }

    internal void SetAnalogClock(GridAnalogFace clock)
    {
        _analog = clock;
        if (clock.CharacterArt)
            _face.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        if (clock.Glass)
        {
            if (_glass is null)
            {
                _glass = new ColorRect
                {
                    Name = "GridClockGlass", MouseFilter = MouseFilterEnum.Ignore,
                    Material = new ShaderMaterial { Shader = GlassShader() }
                };
                AddChild(_glass);
                MoveChild(_glass, 0);
            }
            var material = (ShaderMaterial)_glass.Material;
            material.SetShaderParameter("tint", new Color(clock.GlassColour, clock.GlassAlpha));
            material.SetShaderParameter("blur", clock.Blur);
            _glass.Visible = clock.Blur > 0 || clock.GlassAlpha > 0;
        }
        SetProcess(true);
        Refresh();
    }

    /// <summary>Shows an animation by swapping the picture with the timing of each frame.</summary>
    public void Animate(Texture2D[] frames, float[] delays)
    {
        _face.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _frames = frames;
        _delays = delays;
        _frame = 0;
        _elapsed = 0;
        Picture = frames.Length > 0 ? frames[0] : null;
        SetProcess(frames.Length > 1);
        Refresh();
    }

    public void Refresh()
    {
        Layout();
        _face.QueueRedraw();
        _badges.QueueRedraw();
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            Layout();
    }

    public override void _Process(double delta)
    {
        if ((Shuffling || _confetti.Count > 0) && !StepShuffle(delta) && _frames.Length < 2 && _clock is null && _analog is null && _design is null)
        {
            SetProcess(false);
            return;
        }
        if (RenderingServer.RenderLoopEnabled && _design is { } design && IsVisibleInTree())
        {
            _surface ??= FindSurface();
            design.Selected = _surface is { } surface && surface.HasFocus() && surface.SelectedSlot is int slot && ReferenceEquals(surface.TileNode(slot), this);
            if (design.Tick())
                _face.QueueRedraw();
        }
        if (RenderingServer.RenderLoopEnabled && (_analog is not null || _clock is not null) && IsVisibleInTree())
        {
            if (_analog?.Tick() == true)
                _face.QueueRedraw();
            if (_clock is { } clock && clock.Tick())
            {
                if (clock.Default)
                    Lines = clock.DefaultLines;
                _face.QueueRedraw();
            }
        }
        if (_frames.Length < 2)
            return;
        _elapsed += delta;
        while (_elapsed >= _delays[_frame])
        {
            _elapsed -= _delays[_frame];
            _frame = (_frame + 1) % _frames.Length;
        }
        Picture = _frames[_frame];
        _face.QueueRedraw();
    }

    /// <summary>The frame round every icon: white, or grey in the handheld layout (2026-12-20). One Grid is shown at a time.</summary>
    public static Color FrameColour { get; set; } = Colors.White;
    /// <summary>Personalizar Cuadrícula (2026-12-20): no frame round the icons.</summary>
    public static bool Frameless { get; set; }
    /// <summary>Corner roundness: 0 square, 2 the usual, 4 a circle.</summary>
    public static int Corners { get; set; } = 2;
    public static bool Shadow { get; set; } = true;
    /// <summary>The game's name always shows at the foot of its icon.</summary>
    public static bool Names { get; set; }

    private float FrameWidth => Kind == GridTileKind.Gap || Frameless && Kind != GridTileKind.Widget ? 0 : Mathf.Clamp(Mathf.Min(Size.X, Size.Y) * 0.028f, 2, 7);
    private float Radius
    {
        get
        {
            float side = Mathf.Min(Size.X, Size.Y);
            return Corners switch
            {
                0 => Mathf.Clamp(side * 0.03f, 2, 6),
                1 => Mathf.Clamp(side * 0.065f, 4, 20),
                3 => Mathf.Clamp(side * 0.2f, 8, 60),
                4 when Kind == GridTileKind.Game && Mathf.Abs(Size.X - Size.Y) < 2 => side / 2,
                4 => Mathf.Clamp(side * 0.26f, 10, 80),
                _ => Mathf.Clamp(side * 0.11f, 6, 34)
            };
        }
    }

    private void Layout()
    {
        float frame = FrameWidth;
        _face.Position = new Vector2(frame, frame);
        _face.Size = (Size - new Vector2(frame, frame) * 2).Max(Vector2.One);
        if (_glass is { Visible: true } glass)
        {
            float side = Mathf.Min(_face.Size.X, _face.Size.Y) * 0.92f;
            glass.Size = new Vector2(side, side);
            glass.Position = (Size - glass.Size) / 2;
        }
        _badges.Size = Size;
        _face.Material = MaskFor(_face.Size, Mathf.Max(2, Radius - frame));
    }

    private static Shader GlassShader() => _glassShader ??= new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform sampler2D backdrop : hint_screen_texture, filter_linear_mipmap;
            uniform vec4 tint : source_color;
            uniform float blur;
            void fragment() {
                float d = length(UV - vec2(0.5));
                float edge = 1.0 - smoothstep(0.489, 0.5, d);
                vec3 background = textureLod(backdrop, SCREEN_UV, blur).rgb;
                COLOR = vec4(mix(background, tint.rgb, tint.a), edge);
            }
            """
    };

    /// <summary>One material per face size: all game icons of a layout share it.</summary>
    internal static ShaderMaterial MaskFor(Vector2 size, float radius)
    {
        var key = ((int)size.X, (int)size.Y, (int)radius);
        if (Masks.TryGetValue(key, out var material))
            return material;
        _mask ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec2 size = vec2(100.0);
                uniform float radius = 12.0;
                varying vec2 local;
                void vertex() { local = VERTEX; }
                void fragment() {
                    vec2 q = abs(local - size * 0.5) - size * 0.5 + radius;
                    float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
                    COLOR.a *= clamp(0.5 - d, 0.0, 1.0);
                }
                """
        };
        if (Masks.Count > 64)
            Masks.Clear();
        material = new ShaderMaterial { Shader = _mask };
        material.SetShaderParameter("size", new Vector2(key.Item1, key.Item2));
        material.SetShaderParameter("radius", (float)key.Item3);
        Masks[key] = material;
        return material;
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        if (Kind == GridTileKind.Gap)
        {
            if (!Editing)
                return;
            // An empty cell while editing: a soft dashed outline, so gaps can be seen and chosen.
            var dash = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.22f), BorderColor = new Color(0.35f, 0.42f, 0.55f, 0.45f) };
            dash.SetBorderWidthAll(2);
            dash.SetCornerRadiusAll((int)Radius);
            DrawStyleBox(dash, rect.Grow(-4));
            return;
        }
        var shadow = new StyleBoxFlat
        {
            BgColor = FrameWidth > 0 ? FrameColour : Colors.Transparent,
            ShadowColor = new Color(0.1f, 0.14f, 0.25f, Held ? 0.42f : Shadow ? 0.20f : 0), ShadowSize = Held ? 22 : Shadow ? 10 : 0,
            ShadowOffset = new Vector2(0, Held ? 10 : 4), AntiAliasing = true
        };
        if (_analog?.Transparent == true || _design?.Transparent == true || _design?.Glass == true)
        {
            shadow.DrawCenter = false;
            shadow.BorderColor = FrameColour;
            shadow.SetBorderWidthAll(Mathf.RoundToInt(FrameWidth));
        }
        shadow.SetCornerRadiusAll((int)Radius);
        DrawStyleBox(shadow, rect);
    }

    private void DrawFace()
    {
        if (Kind == GridTileKind.Gap)
            return;
        var area = new Rect2(Vector2.Zero, _face.Size);
        var dim = NotInstalled ? new Color(1, 1, 1, 0.62f) : Colors.White;
        switch (Kind)
        {
            case GridTileKind.Folder:
                DrawFolder(area);
                return;
            case GridTileKind.Widget:
                DrawWidget(area);
                return;
        }
        if (Picture is not null && Logo is null)
        {
            if (PictureOverFill)
            {
                // An icon keeps its proportions over the Grid's background, so transparency shows the background.
                DrawFittedPicture(Picture, area, dim);
                return;
            }
            _face.DrawTextureRectRegion(Picture, area, Cover(Picture, area.Size), dim);
            return;
        }
        DrawFill(area, dim);
        if (Logo is not null)
        {
            // The logo keeps its proportions inside a comfortable margin.
            var inner = area.Grow(-area.Size.X * 0.12f);
            _face.DrawTextureRect(Logo, Fit(Logo, inner), false, dim);
            return;
        }
        DrawText(area, Lines.Length > 0 ? Lines : [Title], Caption);
    }

    private void DrawFittedPicture(Texture2D picture, Rect2 area, Color modulate)
    {
        DrawFill(area, modulate);
        _face.DrawTextureRect(picture, Fit(picture, area), false, modulate);
    }

    private void DrawFill(Rect2 area, Color modulate)
    {
        if (LogoBackdrop is not null)
        {
            _face.DrawTextureRectRegion(LogoBackdrop, area, Cover(LogoBackdrop, area.Size), modulate);
            if (Scrim > 0)
                _face.DrawPolygon([area.Position, area.Position + new Vector2(area.Size.X, 0), area.End, area.Position + new Vector2(0, area.Size.Y)],
                    [new Color(0, 0, 0, Scrim * 0.6f), new Color(0, 0, 0, Scrim * 0.6f), new Color(0, 0, 0, Scrim), new Color(0, 0, 0, Scrim)]);
            return;
        }
        if (!Gradient)
        {
            _face.DrawRect(area, Fill * modulate);
            return;
        }
        // A diagonal gradient from the top-left corner.
        var points = new[] { area.Position, area.Position + new Vector2(area.Size.X, 0), area.End, area.Position + new Vector2(0, area.Size.Y) };
        var colors = new[] { Fill * modulate, Fill.Lerp(Fill2, 0.5f) * modulate, Fill2 * modulate, Fill.Lerp(Fill2, 0.5f) * modulate };
        _face.DrawPolygon(points, colors);
    }

    private void DrawText(Rect2 area, string[] lines, string caption)
    {
        var font = Font ?? ThemeDB.FallbackFont;
        float side = Mathf.Min(area.Size.X, area.Size.Y);
        int size = (int)Mathf.Clamp(side * 0.13f, 11, 44);
        float width = area.Size.X - side * 0.16f;
        float y = area.Position.Y + side * 0.12f;
        var text = string.Join("\n", lines);
        // Large first line, wrapped; the caption (platform, date) small at the foot.
        _face.DrawMultilineString(font, new Vector2(area.Position.X + side * 0.08f, y + size), text, HorizontalAlignment.Left, width, size,
            lines.Length > 1 ? 4 : 3, Ink);
        if (caption.Length > 0)
        {
            int small = (int)Mathf.Clamp(side * 0.085f, 10, 26);
            _face.DrawString(font, new Vector2(area.Position.X + side * 0.08f, area.End.Y - side * 0.08f), caption, HorizontalAlignment.Left,
                width, small, new Color(Ink, 0.78f));
        }
    }

    private void DrawFolder(Rect2 area)
    {
        if (Picture is not null)
        {
            _face.DrawTextureRectRegion(Picture, area, Cover(Picture, area.Size));
        }
        else
        {
            DrawFill(area, Colors.White);
            var shown = Thumbnails.Where(item => item is not null).Take(4).ToArray();
            if (shown.Length > 0)
            {
                // Up to four miniatures in a two-by-two grid, as in a handheld folder.
                float pad = area.Size.X * 0.1f;
                float gap = area.Size.X * 0.05f;
                float cell = (area.Size.X - pad * 2 - gap) / 2;
                for (int index = 0; index < shown.Length; index++)
                {
                    var position = area.Position + new Vector2(pad + index % 2 * (cell + gap), pad + index / 2 * (cell + gap));
                    var mini = new Rect2(position, new Vector2(cell, cell));
                    var back = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.9f) };
                    back.SetCornerRadiusAll((int)(cell * 0.14f));
                    _face.DrawStyleBox(back, mini.Grow(1.5f));
                    _face.DrawTextureRectRegion(shown[index]!, mini, Cover(shown[index]!, mini.Size));
                }
            }
            else
                DrawText(area, Lines.Length > 0 ? Lines : [Title], Caption);
        }
        if (Glyph is not null)
        {
            float glyph = Mathf.Max(14, area.Size.X * 0.2f);
            var plate = new Rect2(area.End - new Vector2(glyph + area.Size.X * 0.06f, glyph + area.Size.X * 0.06f), new Vector2(glyph, glyph));
            var chip = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.92f) };
            chip.SetCornerRadiusAll((int)(glyph / 2));
            _face.DrawStyleBox(chip, plate.Grow(glyph * 0.18f));
            _face.DrawTextureRect(Glyph, plate, false, new Color("4a5570"));
        }
    }

    private void DrawWidget(Rect2 area)
    {
        if (_design is { } design)
        {
            design.Draw(_face, area);
            return;
        }
        if (_playTime is { } playTime)
        {
            playTime.Draw(_face, area, Font ?? ThemeDB.FallbackFont);
            return;
        }
        if (_analog is { } analog)
        {
            analog.Draw(_face, area, Font ?? ThemeDB.FallbackFont);
            return;
        }
        if (_clock is { } clock)
        {
            clock.Draw(_face, area, Font ?? ThemeDB.FallbackFont);
            return;
        }
        if (Picture is not null && Lines.Length == 0)
        {
            if (PictureOverFill)
                DrawFittedPicture(Picture, area, Colors.White);
            else
                _face.DrawTextureRectRegion(Picture, area, Cover(Picture, area.Size));
            return;
        }
        if (Picture is not null)
        {
            _face.DrawTextureRectRegion(Picture, area, Cover(Picture, area.Size));
            // A soft shade at the foot keeps the text readable over the picture.
            var top = area.Position + new Vector2(0, area.Size.Y * 0.45f);
            _face.DrawPolygon([top, top + new Vector2(area.Size.X, 0), area.End, new Vector2(area.Position.X, area.End.Y)],
                [new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.7f), new Color(0, 0, 0, 0.7f)]);
        }
        else
            DrawFill(area, Colors.White);
        var font = Font ?? ThemeDB.FallbackFont;
        float unit = Mathf.Min(area.Size.Y, area.Size.X);
        float x = area.Position.X + unit * 0.1f;
        float y = area.End.Y - unit * 0.1f;
        float width = area.Size.X - unit * 0.2f;
        if (Glyph is not null && Picture is null)
        {
            float glyph = unit * 0.26f;
            _face.DrawTextureRect(Glyph, new Rect2(area.Position + new Vector2(unit * 0.1f, unit * 0.1f), new Vector2(glyph, glyph)), false,
                new Color(Ink, 0.9f));
        }
        // Lines from the bottom: the last one is the main value (time, title), the first a small label.
        string[] lines = Lines;
        for (int index = lines.Length - 1; index >= 0; index--)
        {
            bool main = index == lines.Length - 1;
            int size = (int)Mathf.Clamp(unit * (main ? 0.2f : 0.1f), 10, main ? 72 : 28);
            // A long main value (an application's name) gets smaller until it fits, then is cut with an ellipsis.
            while (main && size > (_clock is null ? 14 : 10) && font.GetStringSize(lines[index], HorizontalAlignment.Left, -1, size).X > width)
                size -= 2;
            _face.DrawString(font, new Vector2(x, y), Fitted(font, lines[index], width, size), HorizontalAlignment.Left, width, size,
                main ? Ink : new Color(Ink, 0.8f));
            y -= size * 1.25f;
        }
    }

    private static string Fitted(Font font, string text, float width, int size)
    {
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X <= width)
            return text;
        for (int length = text.Length - 1; length > 0; length--)
        {
            string cut = text[..length].TrimEnd() + "…";
            if (font.GetStringSize(cut, HorizontalAlignment.Left, -1, size).X <= width)
                return cut;
        }
        return "…";
    }

    private void DrawBadges()
    {
        if (Names && Kind is GridTileKind.Game or GridTileKind.Folder && Title.Length > 0 && Font is { } font && !Editing)
        {
            // The name at the foot of the icon, over a soft shade so it reads on any artwork.
            float frame = FrameWidth;
            var face = new Rect2(new Vector2(frame, frame), _face.Size);
            int fontSize = (int)Mathf.Clamp(face.Size.Y * 0.1f, 10, 28);
            float band = fontSize * 2.1f;
            var top = new Color(0, 0, 0, 0);
            var bottom = new Color(0.05f, 0.07f, 0.12f, 0.72f);
            float y0 = face.End.Y - band;
            // Rounder corners would show the shade's square edges: the name keeps a dark outline instead.
            if (Corners < 3)
                _badges.DrawPolygon([new Vector2(face.Position.X, y0), new Vector2(face.End.X, y0), face.End, new Vector2(face.Position.X, face.End.Y)],
                    [top, top, bottom, bottom]);
            var at = new Vector2(face.Position.X + fontSize * 0.6f, face.End.Y - fontSize * (Corners < 3 ? 0.55f : 1.2f));
            _badges.DrawStringOutline(font, at, Title, HorizontalAlignment.Center, face.Size.X - fontSize * 1.2f, fontSize,
                Mathf.Max(2, fontSize / 5), new Color(0.05f, 0.07f, 0.12f, 0.8f));
            _badges.DrawString(font, at, Title, HorizontalAlignment.Center, face.Size.X - fontSize * 1.2f, fontSize, Colors.White);
        }
        bool app = Kind == GridTileKind.Widget && AppBadge;
        if ((Kind != GridTileKind.Game && !app) || (!ShowIndicators && !RemoveBadge))
            return;
        float side = Mathf.Min(Size.X, Size.Y);
        float badge = Mathf.Clamp(side * 0.17f, 14, 40);
        float inset = Mathf.Max(4, side * 0.05f);
        if (app)
        {
            // Widgets have no remove badge, so the application's mark is all this tile shows.
            if (ShowIndicators)
                Badge(new Vector2(Size.X - inset - badge, inset), "apps", new Color("4b5876"));
            return;
        }
        if (RemoveBadge)
        {
            var center = new Vector2(Size.X - inset - badge / 2, inset + badge / 2);
            _badges.DrawCircle(center, badge / 2, Colors.White, antialiased: true);
            float arm = badge * 0.22f;
            var red = new Color("d62743");
            _badges.DrawLine(center - new Vector2(arm, arm), center + new Vector2(arm, arm), red, badge * 0.12f, true);
            _badges.DrawLine(center - new Vector2(arm, -arm), center + new Vector2(arm, -arm), red, badge * 0.12f, true);
            return;
        }
        if (Favorite)
            Badge(new Vector2(inset, inset), "heart", new Color("ff5c8a"));
        if (NotInstalled)
            Badge(new Vector2(Size.X - inset - badge, inset), "download", new Color("2f8cff"));
        string? status = Status switch
        {
            GameStatus.Playing => "play",
            GameStatus.Completed => "check",
            GameStatus.Abandoned => "pause",
            _ => null
        };
        if (status is not null)
            Badge(new Vector2(inset, Size.Y - inset - badge), status, Status switch
            {
                GameStatus.Completed => new Color("f0a81c"),
                GameStatus.Playing => new Color("2fbf71"),
                _ => new Color("8a93a6")
            });

        void Badge(Vector2 at, string icon, Color color)
        {
            var circle = new StyleBoxFlat { BgColor = Colors.White, ShadowColor = new Color(0, 0, 0, 0.18f), ShadowSize = 4, AntiAliasing = true };
            circle.SetCornerRadiusAll((int)(badge / 2));
            _badges.DrawStyleBox(circle, new Rect2(at, new Vector2(badge, badge)));
            float pad = badge * 0.22f;
            _badges.DrawTextureRect(UniversalIcons.Get(icon, (int)badge), new Rect2(at + new Vector2(pad, pad), new Vector2(badge - pad * 2, badge - pad * 2)),
                false, color);
        }
    }

    /// <summary>The part of a texture that covers an area without deforming it.</summary>
    public static Rect2 Cover(Texture2D texture, Vector2 area)
    {
        var size = texture.GetSize();
        if (size.X <= 0 || size.Y <= 0 || area.X <= 0 || area.Y <= 0)
            return new Rect2(Vector2.Zero, size);
        float scale = Mathf.Max(area.X / size.X, area.Y / size.Y);
        var shown = area / scale;
        return new Rect2((size - shown) / 2, shown);
    }

    /// <summary>The largest rectangle inside an area with the texture's proportions, centred.</summary>
    public static Rect2 Fit(Texture2D texture, Rect2 area)
    {
        var size = texture.GetSize();
        if (size.X <= 0 || size.Y <= 0)
            return area;
        float scale = Mathf.Min(area.Size.X / size.X, area.Size.Y / size.Y);
        var shown = size * scale;
        return new Rect2(area.Position + (area.Size - shown) / 2, shown);
    }

    private GridSurface? FindSurface()
    {
        for (Node? node = GetParent(); node is not null; node = node.GetParent())
            if (node is GridSurface surface)
                return surface;
        return null;
    }
}
