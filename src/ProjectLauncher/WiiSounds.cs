using Godot;

public enum WiiCue { Hover, Select, Big, Back, Page, Label, Open, Close, Start, Letter, MenuIn, MenuOut, Alert, Error }

/// <summary>
/// The sounds of the Wii menu. As the XMB's and the Panel X's, the originals of the personal installation come with the
/// program (personal-wii, beside the executable; never in Git nor in a public distribution); plain tones of PRISM's own
/// stand in for the ones missing.
/// </summary>
public partial class WiiSounds : Node
{
    private const float OriginalDb = -7, OwnDb = -15, MusicDb = -4;
    private const int Rate = 32000;
    private static readonly Dictionary<string, AudioStream?> Originals = [];
    private static readonly Dictionary<WiiCue, AudioStreamWav> Own = [];
    /// <summary>
    /// The music of each part of the menu. Only the menu's and the shop's go on; the others are the short tunes of a
    /// channel, heard once on entering it (instrucción del usuario, 2026-12-25).
    /// </summary>
    public const string Menu = "bg-music", Disc = "ch-disc", Shop = "ch-shop", Photo = "ch-photo", News = "ch-news", Mii = "ch-mii";

    internal static string PersonalFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", "personal-wii"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "personal-wii");

    private static string Original(WiiCue cue) => cue switch
    {
        WiiCue.Hover => "button-hover", WiiCue.Select => "button-select", WiiCue.Big => "button-select-big", WiiCue.Back => "button-cancel", WiiCue.Page => "nextprev",
        WiiCue.Label => "label-appear", WiiCue.Open => "channel-open", WiiCue.Close => "channel-back", WiiCue.Start => "startup", WiiCue.Letter => "letter-in",
        WiiCue.MenuIn => "home-in", WiiCue.MenuOut => "home-return-to-app", _ => "alert"
    };

    internal static IEnumerable<string> Known => Enum.GetValues<WiiCue>().Select(Original).Distinct().Concat([Menu, Disc, Shop, Photo, News, Mii]);

    internal static AudioStream? Load(string name)
    {
        if (Originals.TryGetValue(name, out var known))
            return known;
        AudioStream? stream = null;
        foreach (string extension in new[] { ".wav", ".ogg" })
        {
            string file = Path.Combine(PersonalFolder, name + extension);
            try
            {
                if (stream is not null || !File.Exists(file) || new FileInfo(file).Length > 32 * 1024 * 1024)
                    continue;
                byte[] bytes = File.ReadAllBytes(file);
                stream = extension == ".wav" ? AudioStreamWav.LoadFromBuffer(bytes) : AudioStreamOggVorbis.LoadFromBuffer(bytes);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                GD.Print($"Wii sound unavailable: {error.GetType().Name}");
            }
        }
        if (stream is AudioStreamOggVorbis endless)
            endless.Loop = name is Menu or Shop;
        return Originals[name] = stream;
    }

    private readonly AudioStreamPlayer[] _players = [new(), new(), new(), new(), new()];
    private readonly AudioStreamPlayer _music = new() { Name = "WiiMusic", Bus = AmbientMusic.Bus, VolumeDb = -80 };
    private readonly Dictionary<string, float> _places = [];
    private int _next;
    private ulong _lastHover;
    private string _playing = "", _tune = "";
    private double _tuneFor;

    public bool Enabled { get; set; } = true;
    public bool Music { get; set; } = true;
    /// <summary>What the page in front asks to hear; empty for silence.</summary>
    public string Wanted { get; set; } = Menu;
    public Func<bool> Quiet { get; set; } = () => false;
    public WiiCue? LastCue { get; private set; }
    internal bool Sounding => _music.Playing;

    public WiiSounds()
    {
        Name = "WiiSounds";
        foreach (var player in _players)
            AddChild(player);
        AddChild(_music);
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
        var custom = SoundPacks.Custom("wii", cue switch
        {
            WiiCue.Hover or WiiCue.Label => "move", WiiCue.Select or WiiCue.Big or WiiCue.Page => "confirm", WiiCue.Back or WiiCue.Close or WiiCue.MenuOut => "back",
            WiiCue.Start => "launch", WiiCue.Alert or WiiCue.Error => "error", _ => "open"
        });
        var original = custom is null ? Load(Original(cue)) : null;
        SoundPacks.Prepare(player, original is null ? OwnDb : OriginalDb);
        player.Stream = custom ?? original ?? (Own.TryGetValue(cue, out var stream) ? stream : Own[cue] = Make(cue));
        player.Play();
        LastCue = cue;
    }

    public override void _Process(double delta)
    {
        string wanted = Music && !Quiet() ? Wanted : "";
        if (wanted.Length > 0 && Load(wanted) is null)
            wanted = Load(Menu) is null ? "" : Menu;
        // A tune starts on entering or not at all: not again after a window, a game or the user's music.
        if (Wanted != _tune)
            (_tune, _tuneFor) = (Wanted, 0);
        else
            _tuneFor += delta;
        if (wanted != Menu && wanted != Shop && wanted != _playing && _tuneFor > 1.2)
            wanted = "";
        bool changing = wanted != _playing;
        _music.VolumeDb = Mathf.MoveToward(_music.VolumeDb, changing ? -80 : MusicDb, (float)delta * (changing ? 150 : 90));
        if (!changing || _music.Playing && _music.VolumeDb > -60)
            return;
        // Each music goes on from where it was, as the console's.
        if (_music.Playing)
            _places[_playing] = _music.GetPlaybackPosition();
        _music.Stop();
        _playing = wanted;
        if (wanted.Length == 0)
            return;
        (_music.Stream, _music.VolumeDb) = (Load(wanted), -40);
        _music.Play(wanted == Menu ? _places.GetValueOrDefault(wanted) : 0);
    }

    private static AudioStreamWav Make(WiiCue cue)
    {
        (double[] notes, double length) = cue switch
        {
            WiiCue.Hover or WiiCue.Label => (new[] { 1318.5 }, 0.05), WiiCue.Select or WiiCue.Letter => ([1046.5, 1568], 0.12), WiiCue.Big or WiiCue.Open => ([784, 1046.5, 1568], 0.22),
            WiiCue.Back or WiiCue.Close or WiiCue.MenuOut => ([1046.5, 698.5], 0.16), WiiCue.Start => ([523.3, 784, 1046.5, 1318.5], 0.6), WiiCue.MenuIn => ([659.3, 987.8], 0.2),
            WiiCue.Page => ([880, 1174.7], 0.1), _ => ([440, 415.3], 0.2)
        };
        double seconds = length + 0.12;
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
