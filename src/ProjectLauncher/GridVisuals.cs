using System.Collections.Concurrent;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The luminous outline of the Grid selection (R3): a rounded border in a slowly turning cyan–violet gradient with a soft
/// glow, as in iiSU. It glides to the selected cell; reduced motion makes it jump and stops the shimmer.
/// </summary>
public partial class GridSelectionGlow : Control
{
    private static Shader? _shader;
    private readonly ShaderMaterial _material;
    private Tween? _move;

    public float Glow { get; private set; } = 14;
    public bool ReduceMotion { get; set; }

    /// <summary>Personalizar Cuadrícula (2026-12-20): how the selection is marked and in which colour.</summary>
    public void Configure(GridSelectionStyle style, Color? colour)
    {
        _material.SetShaderParameter("halo_amount", style == GridSelectionStyle.Ring ? 0f : 1f);
        _material.SetShaderParameter("breathe", style == GridSelectionStyle.Pulse ? 1f : 0f);
        _material.SetShaderParameter("first", colour ?? new Color(0.2f, 0.85f, 1.0f));
        _material.SetShaderParameter("second", colour is { } chosen ? chosen.Lightened(0.25f) : new Color(0.62f, 0.42f, 1.0f));
        _material.SetShaderParameter("strength", style == GridSelectionStyle.Lift ? 0f : 1f);
    }
    public Rect2 Target { get; private set; }

    public GridSelectionGlow()
    {
        Name = "GridSelection";
        MouseFilter = MouseFilterEnum.Ignore;
        _shader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec2 size = vec2(100.0);
                uniform float radius = 16.0;
                uniform float border = 4.0;
                uniform float glow = 14.0;
                uniform float motion = 1.0;
                uniform vec4 first : source_color = vec4(0.2, 0.85, 1.0, 1.0);
                uniform vec4 second : source_color = vec4(0.62, 0.42, 1.0, 1.0);
                uniform float halo_amount = 1.0;
                uniform float breathe = 0.0;
                uniform float strength = 1.0;
                varying vec2 local;
                void vertex() { local = VERTEX; }
                void fragment() {
                    vec2 p = local - size * 0.5;
                    vec2 half_size = size * 0.5 - glow;
                    vec2 q = abs(p) - half_size + radius;
                    float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
                    float turn = atan(p.y, p.x) / 6.2831 + TIME * 0.12 * motion;
                    vec3 color = mix(first.rgb, second.rgb, 0.5 + 0.5 * sin(turn * 6.2831));
                    float band = smoothstep(-border - 1.0, -border, d) * (1.0 - smoothstep(-0.5, 0.75, d));
                    float pulse = mix(1.0, 0.72 + 0.28 * sin(TIME * 3.2), motion);
                    pulse *= mix(1.0, 0.45 + 0.55 * (0.5 + 0.5 * sin(TIME * 4.4)), breathe * motion);
                    float halo = d > 0.0 ? exp(-d / max(1.0, glow * 0.38)) * 0.6 * pulse * halo_amount : 0.0;
                    COLOR = vec4(mix(color, vec3(1.0), band * 0.15), max(band, halo) * strength);
                }
                """
        };
        _material = new ShaderMaterial { Shader = _shader };
        Material = _material;
    }

    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Colors.White);

    /// <summary>Moves the outline around <paramref name="rect"/> (in the parent's coordinates).</summary>
    public void Follow(Rect2 rect, bool animate)
    {
        float side = Mathf.Min(rect.Size.X, rect.Size.Y);
        Glow = Mathf.Clamp(side * 0.09f, 8, 26);
        float border = Mathf.Clamp(side * 0.035f, 3, 8);
        var outer = rect.Grow(Glow + border * 0.6f);
        Target = rect;
        _material.SetShaderParameter("radius", Mathf.Clamp(side * 0.11f, 6, 34) + border * 0.6f);
        _material.SetShaderParameter("border", border);
        _material.SetShaderParameter("glow", Glow);
        _material.SetShaderParameter("motion", ReduceMotion ? 0f : 1f);
        _move?.Kill();
        if (!animate || ReduceMotion || !Visible || Size == Vector2.Zero)
        {
            Position = outer.Position;
            Size = outer.Size;
            _material.SetShaderParameter("size", outer.Size);
            return;
        }
        _move = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _move.TweenProperty(this, "position", outer.Position, UniversalMotion.Selection);
        _move.TweenProperty(this, "size", outer.Size, UniversalMotion.Selection);
        _move.TweenMethod(Callable.From<Vector2>(value => _material.SetShaderParameter("size", value)), Size, outer.Size, UniversalMotion.Selection);
    }

    /// <summary>Keeps the outline on its target when the grid scrolls under it.</summary>
    public void Shift(Vector2 delta)
    {
        if (_move is { } move && move.IsRunning())
            move.Kill();
        Position += delta;
        Target = new Rect2(Target.Position + delta, Target.Size);
        _material.SetShaderParameter("size", Size);
    }
}

/// <summary>
/// Loads Grid artwork off the main thread (R3). Decoding runs on the thread pool, a few at a time; textures are created
/// on the main thread, a few per frame, so scrolling never waits for an image. Recent textures stay in a cache; a request
/// whose tile was reused for another item is simply ignored when it arrives.
/// </summary>
public partial class GridArtLoader : Node
{
    private const int Parallel = 3;
    private const int PerFrame = 6;
    private readonly ConcurrentQueue<(string Key, Image? Image)> _done = new();
    private readonly Dictionary<string, List<Action<Texture2D?>>> _waiting = [];
    private readonly Dictionary<string, (Texture2D? Texture, ulong Used)> _cache = [];
    private readonly Queue<(string Key, Func<Image?> Load)> _pending = new();
    private int _running;
    private ulong _clock;

    public int Capacity { get; set; } = 700;
    public int Loaded { get; private set; }

    public GridArtLoader() => Name = "GridArt";

    /// <summary>A cached texture, if this key was loaded before (null texture when it has no image).</summary>
    public bool TryGet(string key, out Texture2D? texture)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            _cache[key] = (entry.Texture, ++_clock);
            texture = entry.Texture;
            return true;
        }
        texture = null;
        return false;
    }

    /// <summary>Calls <paramref name="ready"/> with the texture of <paramref name="key"/>, now when cached or later.</summary>
    public void Request(string key, Func<Image?> load, Action<Texture2D?> ready)
    {
        if (TryGet(key, out var texture))
        {
            ready(texture);
            return;
        }
        if (_waiting.TryGetValue(key, out var callbacks))
        {
            callbacks.Add(ready);
            return;
        }
        _waiting[key] = [ready];
        _pending.Enqueue((key, load));
        Pump();
    }

    /// <summary>Forgets requests nobody waits for any more (the grid was rebuilt).</summary>
    public void CancelPending()
    {
        while (_pending.TryDequeue(out var item))
            _waiting.Remove(item.Key);
    }

    public void Forget(string prefix)
    {
        foreach (var key in _cache.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _cache.Remove(key);
    }

    private void Pump()
    {
        while (_running < Parallel && _pending.TryDequeue(out var item))
        {
            _running++;
            var (key, load) = item;
            _ = Task.Run(() =>
            {
                Image? image = null;
                try { image = load(); }
                catch (Exception error) { GD.PushWarning($"Grid artwork unavailable ({error.GetType().Name})."); }
                _done.Enqueue((key, image));
            });
        }
    }

    public override void _Process(double delta)
    {
        for (int count = 0; count < PerFrame && _done.TryDequeue(out var item); count++)
        {
            _running--;
            Texture2D? texture = null;
            if (item.Image is { } image)
            {
                using (image)
                    texture = image.IsEmpty() ? null : ImageTexture.CreateFromImage(image);
                Loaded++;
            }
            _cache[item.Key] = (texture, ++_clock);
            if (_waiting.Remove(item.Key, out var callbacks))
                foreach (var callback in callbacks)
                    callback(texture);
        }
        Pump();
        if (_cache.Count > Capacity)
            foreach (var key in _cache.OrderBy(entry => entry.Value.Used).Take(_cache.Count - Capacity * 9 / 10).Select(entry => entry.Key).ToList())
                _cache.Remove(key);
    }
}

/// <summary>
/// The Grid's own sounds (R3), synthesised at start so they are original: a soft tick to move, a rounded two-note pop to
/// confirm, a falling pair to go back, a short chime to open and a bright arpeggio to launch. They follow the profile's
/// sound setting and the Grid's own switch, and stay quiet under the music.
/// </summary>
public partial class GridSounds : Node
{
    public enum Cue { Move, Confirm, Back, Open, Launch, Edge, Page }

    private readonly Dictionary<Cue, AudioStreamWav> _streams = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[3];
    private int _next;
    private ulong _lastMove;

    public bool Enabled { get; set; } = true;
    /// <summary>Volume of the navigation sounds, 0 to 1 (Personalizar Cuadrícula › Sonido).</summary>
    public float Level { get; set; } = 1;
    public Cue? LastCue { get; private set; }

    public GridSounds()
    {
        Name = "GridSounds";
        for (int index = 0; index < _players.Length; index++)
        {
            _players[index] = new AudioStreamPlayer { Name = $"GridSoundPlayer{index}", VolumeDb = -17 };
            AddChild(_players[index]);
        }
        _streams[Cue.Move] = Tones([(1568, 0.032)], 0.55);
        _streams[Cue.Page] = Tones([(1175, 0.03), (1568, 0.04)], 0.5);
        _streams[Cue.Confirm] = Tones([(988, 0.045), (1480, 0.07)], 0.7);
        _streams[Cue.Back] = Tones([(1319, 0.04), (880, 0.06)], 0.6);
        _streams[Cue.Open] = Tones([(784, 0.04), (1175, 0.04), (1568, 0.07)], 0.6);
        _streams[Cue.Launch] = Tones([(1047, 0.06), (1319, 0.06), (1568, 0.06), (2093, 0.16)], 0.7);
        _streams[Cue.Edge] = Tones([(330, 0.05)], 0.45);
    }

    public void Play(Cue cue)
    {
        if (!Enabled || !IsInsideTree())
            return;
        if (cue == Cue.Move)
        {
            // Fast repeats keep a light tick without piling up.
            ulong now = Time.GetTicksMsec();
            if (now - _lastMove < 45)
                return;
            _lastMove = now;
        }
        // A few players in turn, so a quick sequence of sounds does not cut itself off.
        var player = _players[_next];
        _next = (_next + 1) % _players.Length;
        // R16: the Interface bus and the profile's sound pack (soft, or the user's own files).
        SoundPacks.Prepare(player, -17 + Mathf.LinearToDb(Mathf.Clamp(Level, 0.01f, 1f)));
        string name = cue switch { Cue.Page => "move", Cue.Edge => "error", _ => cue.ToString().ToLowerInvariant() };
        player.Stream = (AudioStream?)SoundPacks.Custom("grid", name) ?? _streams[cue];
        player.Play();
        LastCue = cue;
    }

    /// <summary>Notes with a soft attack and an exponential fade; a quiet octave above gives them a glassy colour.</summary>
    private static AudioStreamWav Tones((double Frequency, double Seconds)[] notes, double level)
    {
        const int rate = 32000;
        int total = notes.Sum(note => (int)(note.Seconds * rate)) + rate / 20;
        var data = new byte[total * 2];
        int offset = 0;
        foreach (var (frequency, seconds) in notes)
        {
            int length = (int)(seconds * rate);
            int tail = Math.Min(total - offset, length + rate / 20);
            for (int i = 0; i < tail; i++)
            {
                double t = i / (double)rate;
                double attack = Math.Min(1, i / (rate * 0.004));
                double decay = Math.Exp(-t / (seconds * 0.55));
                double wave = Math.Sin(2 * Math.PI * frequency * t) + 0.25 * Math.Sin(4 * Math.PI * frequency * t);
                int index = (offset + i) * 2;
                int existing = (short)(data[index] | data[index + 1] << 8);
                int sample = Math.Clamp(existing + (int)(wave * attack * decay * level * 9000), short.MinValue, short.MaxValue);
                data[index] = (byte)sample;
                data[index + 1] = (byte)(sample >> 8);
            }
            offset += length;
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}

/// <summary>
/// The Grid background: a theme, a gradient or a solid colour with an optional soft dot pattern. An image (the user's
/// own or the selected game's artwork) can go over it, tinted by those colours (2026-12-15) so icons and text keep their
/// contrast. Pictures cross-fade.
/// </summary>
public partial class GridBackdrop : Control
{
    private Texture2D? _current;
    private Texture2D? _previous;
    private float _blend = 1;
    private Tween? _fade;

    public GridAppearance Appearance
    {
        get => _appearance;
        set
        {
            _appearance = value;
            _blurred.Clear();
            SetProcess((value.Particles || value.AnimatedBackground) && !ReduceMotion);
            QueueRedraw();
        }
    }
    private GridAppearance _appearance = GridAppearance.Default;
    public bool ReduceMotion { get; set; }
    public Texture2D? Picture => _current;
    private readonly Dictionary<Texture2D, Texture2D> _blurred = [];
    private double _time;

    public override void _Ready() => SetProcess((_appearance.Particles || _appearance.AnimatedBackground) && !ReduceMotion);

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    /// <summary>The image softened by its blur option: made smaller and drawn back at full size (2026-12-20).</summary>
    private Texture2D Soft(Texture2D picture)
    {
        int blur = _appearance.BackgroundBlur;
        if (blur <= 0)
            return picture;
        if (_blurred.TryGetValue(picture, out var ready))
            return ready;
        var image = picture.GetImage();
        if (image is null)
            return picture;
        if (image.IsCompressed())
            image.Decompress();
        float keep = Mathf.Lerp(1f, 0.02f, Mathf.Pow(blur / 100f, 0.6f));
        int width = Math.Max(8, (int)(image.GetWidth() * keep)), height = Math.Max(8, (int)(image.GetHeight() * keep));
        image.Resize(width, height, Image.Interpolation.Lanczos);
        var soft = ImageTexture.CreateFromImage(image);
        if (_blurred.Count > 8)
            _blurred.Clear();
        _blurred[picture] = soft;
        return soft;
    }

    public GridBackdrop()
    {
        Name = "GridBackdrop";
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Whether the background is dark, so text drawn on it should be light.</summary>
    public bool Dark => (Appearance.Background == GridBackgroundKind.Solid ? new Color(Appearance.Color).Luminance
        : (new Color(Appearance.Color).Luminance + new Color(Appearance.Color2).Luminance) / 2) < 0.45f;

    public void Show(Texture2D? picture)
    {
        if (picture == _current)
            return;
        _previous = _current;
        _current = picture;
        _fade?.Kill();
        if (ReduceMotion || _previous is null)
        {
            _blend = 1;
            QueueRedraw();
            return;
        }
        _blend = 0;
        _fade = CreateTween();
        _fade.TweenMethod(Callable.From<float>(value =>
        {
            _blend = value;
            QueueRedraw();
        }), 0f, 1f, 0.35);
    }

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size);
        var first = new Color(Appearance.Color);
        var second = Appearance.Background == GridBackgroundKind.Solid ? first : new Color(Appearance.Color2);
        if (Appearance.AnimatedBackground && !ReduceMotion)
        {
            // The two colours drift slowly into each other and back.
            float drift = 0.5f + 0.5f * Mathf.Sin((float)_time * 0.18f);
            var lighter = first.Lightened(0.12f);
            (first, second) = (first.Lerp(second, drift * 0.55f).Lerp(lighter, (1 - drift) * 0.3f), second.Lerp(first, (1 - drift) * 0.45f));
        }
        DrawPolygon([area.Position, new Vector2(area.End.X, 0), area.End, new Vector2(0, area.End.Y)], [first, first, second, second]);
        bool picture = Appearance.ImageMode != GridBackgroundImage.None && (_current is not null || _previous is not null && _blend < 1);
        if (picture)
        {
            // The image is tinted by the background colours (top to bottom), so the icons and text stay readable.
            float wash = Appearance.ImageMode == GridBackgroundImage.Game ? 0.42f : 0.2f;
            if (_previous is not null && _blend < 1)
            {
                var soft = Soft(_previous);
                DrawTextureRectRegion(soft, area, GridTile.Cover(soft, area.Size), new Color(1, 1, 1, 1 - _blend));
            }
            if (_current is not null)
            {
                var soft = Soft(_current);
                DrawTextureRectRegion(soft, area, GridTile.Cover(soft, area.Size), new Color(1, 1, 1, _blend));
            }
            DrawPolygon([area.Position, new Vector2(area.End.X, 0), area.End, new Vector2(0, area.End.Y)],
                [new Color(first, wash), new Color(first, wash), new Color(second, wash + 0.12f), new Color(second, wash + 0.12f)]);
        }
        else if (Appearance.Dots)
        {
            // A soft dot pattern, as on handheld console menus.
            float step = Mathf.Max(18, Size.Y / 46);
            var dot = Dark ? new Color(1, 1, 1, 0.05f) : new Color(0.25f, 0.32f, 0.45f, 0.07f);
            for (float y = step / 2; y < Size.Y; y += step)
                for (float x = (int)(y / step) % 2 == 0 ? step / 2 : step; x < Size.X; x += step)
                    DrawCircle(new Vector2(x, y), Mathf.Max(1.2f, step * 0.07f), dot);
        }
        if (Appearance.BackgroundShade != 0)
        {
            // Darker below zero, lighter above.
            float amount = Mathf.Abs(Appearance.BackgroundShade) / 50f * 0.7f;
            DrawRect(area, Appearance.BackgroundShade < 0 ? new Color(0, 0, 0, amount) : new Color(1, 1, 1, amount));
        }
        if (Appearance.Particles)
        {
            // Soft specks that rise slowly; still with reduced motion.
            float time = ReduceMotion ? 0 : (float)_time;
            var speck = Dark ? new Color(1, 1, 1, 0.16f) : new Color(1, 1, 1, 0.55f);
            for (int index = 0; index < 46; index++)
            {
                float seedX = Mathf.PosMod(index * 0.6180339f, 1f), seedY = Mathf.PosMod(index * 0.3819660f + 0.17f, 1f);
                float speed = 0.012f + Mathf.PosMod(index * 0.137f, 1f) * 0.02f;
                float x = (seedX + Mathf.Sin(time * 0.3f + index) * 0.01f) * Size.X;
                float y = Mathf.PosMod(seedY - time * speed, 1f) * Size.Y;
                float radius = Mathf.Max(1.5f, Size.Y / 1080f * (2 + Mathf.PosMod(index * 0.71f, 1f) * 5));
                DrawCircle(new Vector2(x, y), radius * 2.2f, new Color(speck, speck.A * 0.25f));
                DrawCircle(new Vector2(x, y), radius, speck);
            }
        }
    }
}
