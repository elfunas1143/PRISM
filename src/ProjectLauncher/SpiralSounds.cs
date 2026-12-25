using Godot;

/// <summary>
/// The sounds of «Espiral». As those of the other consoles, the originals of the personal installation come with the
/// program (personal-spiral, beside the executable; never in Git nor in a public distribution); plain tones of PRISM's own
/// stand in for the ones missing. The console's menu has no music, so there is none here.
/// </summary>
public partial class SpiralSounds : Node
{
    private const float OriginalDb = -8, OwnDb = -15;
    private const int Rate = 32000;
    public const string BootSound = "boot";
    private static readonly Dictionary<string, AudioStream?> Originals = [];
    private static readonly Dictionary<WiiCue, AudioStreamWav> Own = [];

    internal static string PersonalFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-spiral"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-spiral");

    /// <summary>Label is the jump of the minigame and Letter, the memory card.</summary>
    private static string Original(WiiCue cue) => cue switch
    {
        WiiCue.Hover or WiiCue.Page => "cursor", WiiCue.Back or WiiCue.Close or WiiCue.MenuOut => "back", WiiCue.Label => "sequence-4", WiiCue.Letter => "card-clock",
        WiiCue.Alert => "alert", WiiCue.Error => "error", _ => "confirm"
    };

    internal static IEnumerable<string> Known => Enum.GetValues<WiiCue>().Select(Original).Append(BootSound).Distinct();

    internal static AudioStream? Load(string name)
    {
        if (Originals.TryGetValue(name, out var known))
            return known;
        AudioStream? stream = null;
        string file = Path.Combine(PersonalFolder, name + ".wav");
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= 32 * 1024 * 1024)
                stream = AudioStreamWav.LoadFromBuffer(File.ReadAllBytes(file));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"Spiral sound unavailable: {error.GetType().Name}");
        }
        return Originals[name] = stream;
    }

    private readonly AudioStreamPlayer[] _players = [new(), new(), new(), new(), new()];
    private readonly AudioStreamPlayer _boot = new() { Name = "SpiralBoot" };
    private int _next;
    private ulong _lastHover;

    public bool Enabled { get; set; } = true;
    /// <summary>The user's music, a video or a game: the start of the console gives way to them.</summary>
    public Func<bool> Quiet { get; set; } = () => false;
    public WiiCue? LastCue { get; private set; }
    internal bool Booting => _boot.Playing;

    public SpiralSounds()
    {
        Name = "SpiralSounds";
        foreach (var player in _players)
            AddChild(player);
        AddChild(_boot);
    }

    public void Boot()
    {
        if (!Enabled || Quiet() || Load(BootSound) is not { } stream)
            return;
        SoundPacks.Prepare(_boot, OriginalDb);
        _boot.Stream = stream;
        _boot.Play();
    }

    public override void _Process(double delta)
    {
        if (_boot.Playing && Quiet())
            _boot.Stop();
    }

    public void Play(WiiCue cue)
    {
        if (!Enabled || !IsInsideTree())
            return;
        if (cue == WiiCue.Hover)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _lastHover < 45)
                return;
            _lastHover = now;
        }
        var player = _players[_next];
        _next = (_next + 1) % _players.Length;
        var custom = SoundPacks.Custom("spiral", cue switch
        {
            WiiCue.Hover or WiiCue.Page or WiiCue.Label or WiiCue.Letter => "move", WiiCue.Back or WiiCue.Close or WiiCue.MenuOut => "back",
            WiiCue.Start => "launch", WiiCue.Alert or WiiCue.Error => "error", WiiCue.Open or WiiCue.MenuIn => "open", _ => "confirm"
        });
        var original = custom is null ? Load(Original(cue)) : null;
        SoundPacks.Prepare(player, original is null ? OwnDb : OriginalDb);
        player.Stream = custom ?? original ?? (Own.TryGetValue(cue, out var stream) ? stream : Own[cue] = Make(cue));
        player.Play();
        LastCue = cue;
    }

    private static AudioStreamWav Make(WiiCue cue)
    {
        (double[] notes, double length) = Original(cue) switch
        {
            "cursor" => (new[] { 1174.7 }, 0.05), "back" => ([987.8, 659.3], 0.16), "sequence-4" => ([784, 1174.7], 0.09), "card-clock" => ([1568], 0.08),
            "alert" => ([440, 440, 415.3], 0.3), "error" => ([330, 311.1], 0.16), _ => ([880, 1318.5], 0.16)
        };
        double seconds = length + 0.14;
        var data = new byte[(int)(seconds * Rate) * 2];
        for (int index = 0; index < data.Length / 2; index++)
        {
            double t = index / (double)Rate, wave = 0;
            for (int note = 0; note < notes.Length; note++)
            {
                double from = t - note * length / notes.Length;
                if (from >= 0)
                    wave += Math.Sin(2 * Math.PI * notes[note] * from) * Math.Exp(-from / 0.05) * Math.Min(1, from / 0.002);
            }
            int sample = Math.Clamp((int)(wave * Math.Min(1, (seconds - t) / 0.02) * 11000), short.MinValue, short.MaxValue);
            (data[index * 2], data[index * 2 + 1]) = ((byte)sample, (byte)(sample >> 8));
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
    }
}
