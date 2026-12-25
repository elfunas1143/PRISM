using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Shared pieces of the PS3-style XMB (R6): the typeface, the navigation sounds, the selection glow, white category
/// logos, the wave shader and the geometry of the bar and the column.
/// </summary>
public static class XmbKit
{
    private static FontFile? _regular, _medium;

    /// <summary>M PLUS 1p (SIL OFL 1.1), the free typeface closest to the PS3's Rodin, embedded in the assembly.</summary>
    public static FontFile Regular => _regular ??= LoadFont("Fonts.MPLUS1p-Regular.ttf");
    public static FontFile Medium => _medium ??= LoadFont("Fonts.MPLUS1p-Medium.ttf");

    internal static FontFile LoadFont(string name)
    {
        using var stream = typeof(XmbKit).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded font {name}.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return new FontFile { Data = memory.ToArray(), Antialiasing = TextServer.FontAntialiasing.Gray, SubpixelPositioning = TextServer.SubpixelPositioning.Auto };
    }

    /// <summary>A label in the XMB typeface: white, with the soft shadow that keeps it readable on any wave colour.</summary>
    public static Label Text(string name, int size, bool medium = false)
    {
        var label = new Label { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        Style(label, size, medium);
        return label;
    }

    /// <summary>Sets a font size only when it changes, so laying out every frame does not refresh the theme.</summary>
    public static void FontSize(Control control, int size)
    {
        if (control.GetThemeFontSize("font_size") != size)
            control.AddThemeFontSizeOverride("font_size", size);
    }

    public static void Style(Label label, int size, bool medium = false)
    {
        label.AddThemeFontOverride("font", medium ? Medium : Regular);
        label.AddThemeFontSizeOverride("font_size", Math.Max(9, size));
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.45f));
        label.AddThemeConstantOverride("shadow_offset_x", 0);
        label.AddThemeConstantOverride("shadow_offset_y", Math.Max(1, size / 14));
        label.AddThemeConstantOverride("shadow_outline_size", Math.Max(2, size / 6));
    }

    private static ImageTexture? _glow;

    /// <summary>The selection halo: a white radial falloff, wider than tall, drawn behind the selected item.</summary>
    public static ImageTexture Glow()
    {
        if (_glow is not null && GodotObject.IsInstanceValid(_glow))
            return _glow;
        const int width = 256, height = 128;
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = (x + 0.5f) / width * 2 - 1, dy = (y + 0.5f) / height * 2 - 1;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp(1 - distance, 0, 1);
                image.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        return _glow = ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// A logo as a white icon, like the PS3 category icons (R6-03). A logo drawn on transparency becomes its white
    /// silhouette; a filled badge (a coloured disc or shield with a light mark) keeps only its light mark, so it does not
    /// turn into a blank shape. The result is trimmed to its visible part.
    /// </summary>
    public static ImageTexture? WhiteLogo(Image source)
    {
        if (source.IsEmpty())
            return null;
        using var image = new Image();
        image.CopyFrom(source);
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        int width = image.GetWidth(), height = image.GetHeight();
        if (Math.Max(width, height) > 512)
        {
            float scale = 512f / Math.Max(width, height);
            image.Resize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)), Image.Interpolation.Bilinear);
            width = image.GetWidth();
            height = image.GetHeight();
        }
        double opaque = 0, coverage = 0, light = 0, bright = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var pixel = image.GetPixel(x, y);
                coverage += pixel.A;
                if (pixel.A > 0.5f)
                {
                    opaque++;
                    light += pixel.Luminance;
                    if (pixel.Luminance > 0.75f)
                        bright++;
                }
            }
        coverage /= width * height;
        double meanLight = opaque > 0 ? light / opaque : 0;
        double brightShare = opaque > 0 ? bright / opaque : 0;
        // A badge: most of the picture is painted, dark on average, with a light mark on it (the Steam disc). A filled
        // logo without a light mark (the Windows squares) is drawn whole.
        bool badge = coverage > 0.6 && meanLight < 0.55 && brightShare is > 0.03 and < 0.6;
        // A logo on an opaque light background: keep the dark parts.
        bool onPaper = coverage > 0.97 && meanLight >= 0.55;
        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var pixel = image.GetPixel(x, y);
                float alpha = badge ? pixel.A * Mathf.Clamp((pixel.Luminance - 0.45f) / 0.35f, 0, 1)
                    : onPaper ? pixel.A * Mathf.Clamp((0.8f - pixel.Luminance) / 0.4f, 0, 1)
                    : pixel.A;
                image.SetPixel(x, y, new Color(1, 1, 1, alpha));
                if (alpha > 0.04f)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }
        if (right < left)
            return null;
        using var trimmed = image.GetRegion(new Rect2I(left, top, right - left + 1, bottom - top + 1));
        return ImageTexture.CreateFromImage(trimmed);
    }

    /// <summary>The PS3-style date and time of the top right corner.</summary>
    public static (string Date, string Time) Clock(DateTime now, bool spanish) => spanish
        ? ($"{now.ToString("ddd", System.Globalization.CultureInfo.GetCultureInfo("es-ES")).TrimEnd('.')} {now.Day}/{now.Month}", $"{now:H:mm}")
        : ($"{now.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture)} {now.Month}/{now.Day}", now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// The vertical place of an item at <paramref name="offset"/> positions from the selection (fractional while it
    /// moves): the selection keeps its place, later items go below it and earlier ones above it, under the category bar.
    /// </summary>
    public static float ItemY(float offset, float selected, float below, float step, float above)
    {
        if (offset >= 0)
            return offset < 1 ? Mathf.Lerp(selected, below, offset) : below + (offset - 1) * step;
        float back = -offset;
        return back < 1 ? Mathf.Lerp(selected, above, back) : above - (back - 1) * step;
    }

    // PS3-style waves: fine threads of light drifting slowly over a gradient, and a few faint sparkles. Brightness scales the background; contrast turns everything black (high contrast mode).
    public const string WavesShader = """
        shader_type canvas_item;
        uniform float motion = 1.0;
        uniform float contrast = 0.0;
        uniform float brightness = 1.0;
        uniform vec4 wave : source_color = vec4(0.37, 0.77, 0.91, 1.0);
        uniform vec4 base_color : source_color = vec4(0.043, 0.114, 0.18, 1.0);
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        // A bundle of fine threads of light that part and meet again, with a faint veil between them.
        float threads(vec2 uv, float t) {
            float total = 0.0, low = 1.0, high = 0.0;
            for (int k = 0; k < 7; k++) {
                float f = float(k);
                float apart = (f - 3.0) * 0.012;
                float y = 0.655 - 0.085 * sin(uv.x * 3.9 - 0.75 + apart * 9.0 + t * 0.10) - 0.03 * sin(uv.x * 6.3 + 1.2 - t * 0.07 + f * 0.33)
                    + apart * (0.7 + 0.9 * sin(uv.x * 2.7 + t * 0.09 + f * 0.8));
                float width = 0.0016 + 0.0016 * fract(f * 0.61);
                float d = (uv.y - y) / width;
                total += exp(-d * d * 0.5) * (0.16 + 0.14 * fract(f * 0.37));
                low = min(low, y);
                high = max(high, y);
            }
            float veil = smoothstep(low - 0.02, low + 0.01, uv.y) * (1.0 - smoothstep(high - 0.01, high + 0.02, uv.y));
            return total + veil * 0.10;
        }
        void fragment() {
            vec2 uv = UV;
            float t = TIME * motion;
            // Lit from the top left corner and falling into darkness at the bottom right (canvas approved 2026-12-23).
            float fall = clamp(uv.y * 0.85 + uv.x * 0.2, 0.0, 1.0);
            vec3 base = min(base_color.rgb * brightness * mix(1.12, 0.46, smoothstep(0.0, 1.0, fall)), vec3(1.0));
            float light = threads(uv, t);
            // Sparkles: a tiny soft dot in a few cells, twinkling slowly.
            vec2 grid = uv * vec2(90.0, 50.0);
            vec2 cell = floor(grid);
            vec2 spot = vec2(hash(cell + 7.0), hash(cell + 11.0)) * 0.6 + 0.2;
            float dot_ = exp(-pow(length((fract(grid) - spot) ) * 11.0, 2.0));
            float star = step(0.99, hash(cell)) * dot_ * (0.5 + 0.5 * sin(t * 1.3 + hash(cell + 3.0) * 6.28));
            vec3 colour = base + mix(wave.rgb, vec3(1.0), 0.35) * light * 0.62 + vec3(star * 0.32);
            COLOR = vec4(mix(colour, vec3(0.0), contrast), 1.0);
        }
        """;
}

/// <summary>
/// Personal PS3 navigation effects follow the global interface audio settings.
/// </summary>
public partial class XmbSounds : Node
{
    private readonly Dictionary<XmbSoundCue, AudioStream> _streams = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[3];
    private int _next;
    private ulong _lastMove;

    public bool Enabled { get; set; } = true;
    public bool Original { get; private set; }
    public XmbSoundCue? LastCue { get; private set; }
    private readonly float _db;

    internal int LoadedCount { get; }
    internal static string PersonalFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-xmb"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-xmb");

    public XmbSounds(string folder, int volume)
    {
        Name = "XmbSounds";
        float db = _db = volume <= 0 ? -80 : Mathf.LinearToDb(volume / 100f) - 12;
        for (int index = 0; index < _players.Length; index++)
        {
            _players[index] = new AudioStreamPlayer { Name = $"XmbSoundPlayer{index}", VolumeDb = db };
            AddChild(_players[index]);
        }
        var own = new Dictionary<XmbSoundCue, AudioStream>();
        foreach (var (cue, file) in XmbSoundFiles.Installed(folder))
            if (Load(file) is { } stream)
                own[cue] = stream;
        Original = own.Count > 0;
        foreach (var (cue, file) in XmbSoundFiles.Installed(PersonalFolder))
            if (!own.ContainsKey(cue) && Load(file) is { } effect)
                own[cue] = effect;
        LoadedCount = own.Count;
        // A missing original borrows its closest sibling before falling back to the synthesised set.
        (XmbSoundCue Cue, XmbSoundCue Like)[] borrow =
        [
            (XmbSoundCue.Category, XmbSoundCue.Cursor), (XmbSoundCue.Options, XmbSoundCue.Confirm),
            (XmbSoundCue.Launch, XmbSoundCue.Confirm), (XmbSoundCue.Error, XmbSoundCue.Back)
        ];
        foreach (var (cue, like) in borrow)
            if (!own.ContainsKey(cue) && own.TryGetValue(like, out var sibling))
                own[cue] = sibling;
        foreach (var cue in Enum.GetValues<XmbSoundCue>())
            _streams[cue] = own.TryGetValue(cue, out var stream) ? stream : Synthesised(cue);
    }

    public void Play(XmbSoundCue cue)
    {
        // The controls checkbox governs confirmations and returns. Movement follows the Interface bus.
        if (!IsInsideTree() || (!Enabled && cue is not (XmbSoundCue.Cursor or XmbSoundCue.Category)))
            return;
        if (cue is XmbSoundCue.Cursor or XmbSoundCue.Category)
        {
            // Held directions repeat quickly: a light tick each time without piling up.
            ulong now = Time.GetTicksMsec();
            if (now - _lastMove < 40)
                return;
            _lastMove = now;
        }
        var player = _players[_next];
        _next = (_next + 1) % _players.Length;
        // R16: the Interface bus and the sound pack; the user's original PS3 sounds always go first.
        SoundPacks.Prepare(player, _db);
        string name = cue switch { XmbSoundCue.Cursor or XmbSoundCue.Category => "move", XmbSoundCue.Options => "open", _ => cue.ToString().ToLowerInvariant() };
        player.Stream = Original ? _streams[cue] : SoundPacks.Custom("xmb", name) ?? _streams[cue];
        if (cue is XmbSoundCue.Cursor or XmbSoundCue.Category && player.Stream is AudioStreamOggVorbis)
            player.VolumeDb += 10;
        player.Play();
        LastCue = cue;
    }

    private static AudioStream? Load(string file)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(file);
            return Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".wav" => AudioStreamWav.LoadFromBuffer(bytes),
                ".ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes),
                ".mp3" => new AudioStreamMP3 { Data = bytes },
                _ => null
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"XMB sound unavailable: {error.GetType().Name}");
            return null;
        }
    }

    /// <summary>Soft, airy sounds in the PS3 manner: a short glassy tick to move, a round tone to confirm, a falling one back.</summary>
    private static AudioStreamWav Synthesised(XmbSoundCue cue) => cue switch
    {
        XmbSoundCue.Cursor => Tones([(2093, 0.022)], 0.42, 0.35),
        XmbSoundCue.Category => Tones([(1760, 0.026)], 0.46, 0.35),
        XmbSoundCue.Confirm => Tones([(1319, 0.05), (1976, 0.09)], 0.55, 0.6),
        XmbSoundCue.Back => Tones([(1568, 0.045), (1047, 0.07)], 0.5, 0.6),
        XmbSoundCue.Options => Tones([(1175, 0.04), (1760, 0.06)], 0.45, 0.6),
        XmbSoundCue.Launch => Tones([(784, 0.08), (1175, 0.08), (1568, 0.1), (2349, 0.3)], 0.55, 0.9),
        _ => Tones([(220, 0.07), (196, 0.1)], 0.5, 0.5)
    };

    private static AudioStreamWav Tones((double Frequency, double Seconds)[] notes, double level, double softness)
    {
        const int rate = 32000;
        int total = notes.Sum(note => (int)(note.Seconds * rate)) + rate / 12;
        var data = new byte[total * 2];
        int offset = 0;
        foreach (var (frequency, seconds) in notes)
        {
            int length = (int)(seconds * rate);
            int tail = Math.Min(total - offset, length + rate / 12);
            for (int i = 0; i < tail; i++)
            {
                double t = i / (double)rate;
                double attack = Math.Min(1, i / (rate * 0.003));
                double decay = Math.Exp(-t / (seconds * (0.45 + softness * 0.3)));
                // A pure tone with a faint fifth above: the glassy, rounded colour of the console's sounds.
                double wave = Math.Sin(2 * Math.PI * frequency * t) + 0.18 * Math.Sin(2 * Math.PI * frequency * 1.5 * t) * Math.Exp(-t * 30);
                int index = (offset + i) * 2;
                int existing = (short)(data[index] | data[index + 1] << 8);
                int sample = Math.Clamp(existing + (int)(wave * attack * decay * level * 8000), short.MinValue, short.MaxValue);
                data[index] = (byte)sample;
                data[index + 1] = (byte)(sample >> 8);
            }
            offset += length;
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
