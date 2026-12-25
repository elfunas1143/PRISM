using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The sounds of the interfaces after a console. The originals of the personal installation come with the program
/// (personal-spectrum, personal-towers…, beside the executable; never in Git nor in a public distribution); plain tones of
/// PRISM's own stand in for the ones missing. Those whose menu had music bring it too.
/// </summary>
public partial class ConsoleSounds(LauncherInterface type) : Node
{
    private const float OriginalDb = -8, OwnDb = -15, MusicDb = -9;
    private const int Rate = 32000;
    public const string BootSound = "boot", Tune = "music";
    private static readonly Dictionary<string, AudioStream?> Originals = [];
    private static readonly Dictionary<(LauncherInterface, WiiCue), AudioStreamWav> Own = [];
    private readonly AudioStreamPlayer[] _players = [new(), new(), new(), new(), new()];
    private readonly AudioStreamPlayer _boot = new() { Name = "ConsoleBoot" }, _music = new() { Name = "ConsoleMusic", Bus = AmbientMusic.Bus, VolumeDb = -80 };
    private static readonly Dictionary<LauncherInterface, float> Places = [];
    private int _next;
    private ulong _lastHover;

    public static string Slug(LauncherInterface type) => type.ToString().ToLowerInvariant();

    internal static string PersonalFolder(LauncherInterface type) => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-" + Slug(type)))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-" + Slug(type));

    internal static bool HasMusic(LauncherInterface type) => type is LauncherInterface.Cube or LauncherInterface.Plaza or LauncherInterface.Bubbles;

    /// <summary>The files that may answer to a cue, the closest first.</summary>
    private static string[] Files(WiiCue cue) => cue switch
    {
        WiiCue.Hover or WiiCue.Label or WiiCue.Letter => ["hover"], WiiCue.Page => ["page", "hover"], WiiCue.Select => ["select"], WiiCue.Big => ["big", "select"],
        WiiCue.Back => ["back"], WiiCue.Close => ["close", "back"], WiiCue.Open => ["open", "select"], WiiCue.Start => ["start", "select"],
        WiiCue.MenuIn => ["menuin", "open", "select"], WiiCue.MenuOut => ["menuout", "close", "back"], _ => ["alert"]
    };

    internal static AudioStream? Load(LauncherInterface type, string name)
    {
        string key = Slug(type) + "/" + name;
        if (Originals.TryGetValue(key, out var known))
            return known;
        AudioStream? stream = null;
        string file = Path.Combine(PersonalFolder(type), name);
        try
        {
            if (File.Exists(file + ".wav") && new FileInfo(file + ".wav").Length <= 32 * 1024 * 1024)
                stream = AudioStreamWav.LoadFromBuffer(File.ReadAllBytes(file + ".wav"));
            else if (File.Exists(file + ".mp3") && new FileInfo(file + ".mp3").Length <= 32 * 1024 * 1024)
                stream = new AudioStreamMP3 { Data = File.ReadAllBytes(file + ".mp3"), Loop = true };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"Console sound unavailable: {error.GetType().Name}");
        }
        return Originals[key] = stream;
    }

    public bool Enabled { get; set; } = true;
    public bool Music { get; set; } = true;
    /// <summary>The user's music, a video or a game: the music of the console gives way to them.</summary>
    public Func<bool> Quiet { get; set; } = () => false;
    public WiiCue? LastCue { get; private set; }
    internal bool Booting => _boot.Playing;
    internal bool Sounding => _music.Playing;

    public override void _Ready()
    {
        foreach (var player in _players)
            AddChild(player);
        AddChild(_boot);
        AddChild(_music);
    }

    public void Boot()
    {
        if (!Enabled || Quiet() || Load(type, BootSound) is not { } stream)
            return;
        SoundPacks.Prepare(_boot, OriginalDb);
        _boot.Stream = stream;
        _boot.Play();
    }

    public override void _Process(double delta)
    {
        bool quiet = Quiet();
        if (_boot.Playing && quiet)
            _boot.Stop();
        bool wanted = Music && !quiet && !_boot.Playing && Load(type, Tune) is not null;
        if (!wanted && !_music.Playing)
            return;
        if (wanted && !_music.Playing)
        {
            (_music.Stream, _music.VolumeDb) = (Load(type, Tune), -45);
            _music.Play(Places.GetValueOrDefault(type));
        }
        _music.VolumeDb = Mathf.MoveToward(_music.VolumeDb, wanted ? MusicDb : -80, (float)delta * (wanted ? 40 : 150));
        Places[type] = _music.GetPlaybackPosition();
        if (!wanted && _music.VolumeDb <= -60)
            _music.Stop();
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
        var custom = SoundPacks.Custom(Slug(type), cue switch
        {
            WiiCue.Hover or WiiCue.Page or WiiCue.Label or WiiCue.Letter => "move", WiiCue.Back or WiiCue.Close or WiiCue.MenuOut => "back",
            WiiCue.Start => "launch", WiiCue.Alert or WiiCue.Error => "error", WiiCue.Open or WiiCue.MenuIn => "open", _ => "confirm"
        });
        var original = custom is null ? Files(cue).Select(name => Load(type, name)).FirstOrDefault(found => found is not null) : null;
        SoundPacks.Prepare(player, original is null ? OwnDb : OriginalDb);
        player.Stream = custom ?? original ?? (Own.TryGetValue((type, cue), out var stream) ? stream : Own[(type, cue)] = Make(cue));
        player.Play();
        LastCue = cue;
    }

    /// <summary>A tone of PRISM's own: round for the bubbles, bright for the square, low and metallic for the ship.</summary>
    private AudioStreamWav Make(WiiCue cue)
    {
        double root = type switch { LauncherInterface.Bubbles => 620, LauncherInterface.Plaza => 880, LauncherInterface.Ship => 392, _ => 523 }, fall = type == LauncherInterface.Ship ? 0.09 : 0.05;
        (double[] steps, double length) = Files(cue)[0] switch
        {
            "hover" => (new[] { 1.5 }, 0.05), "page" => ([1, 1.5], 0.08), "back" or "close" or "menuout" => ([1.5, 1], 0.14), "alert" => ([0.75, 0.75, 0.7], 0.3),
            "start" => ([1, 1.25, 1.5, 2], 0.34), "open" or "menuin" => ([1, 1.5, 2], 0.18), _ => ([1.5, 2], 0.14)
        };
        double seconds = length + 0.2;
        var data = new byte[(int)(seconds * Rate) * 2];
        for (int index = 0; index < data.Length / 2; index++)
        {
            double t = index / (double)Rate, wave = 0;
            for (int note = 0; note < steps.Length; note++)
            {
                double from = t - note * length / steps.Length;
                if (from < 0)
                    continue;
                // A bubble rises while it sounds; the metal of the ship has a second voice.
                double pitch = root * steps[note] * (type == LauncherInterface.Bubbles ? 1 + 0.35 * Math.Min(1, from / 0.06) : 1);
                double voice = Math.Sin(2 * Math.PI * pitch * from) + (type == LauncherInterface.Ship ? 0.35 * Math.Sin(2 * Math.PI * pitch * 2.76 * from) * Math.Exp(-from / 0.03) : 0);
                wave += voice * Math.Exp(-from / fall) * Math.Min(1, from / 0.003);
            }
            int sample = Math.Clamp((int)(wave * Math.Min(1, (seconds - t) / 0.02) * 11000), short.MinValue, short.MaxValue);
            (data[index * 2], data[index * 2 + 1]) = ((byte)sample, (byte)(sample >> 8));
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
    }
}
