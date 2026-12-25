using Godot;
using ProjectLauncher.Core;

/// <summary>The short sounds every interface set offers (R16): moving, confirming, going back and a discreet error.</summary>
public enum InterfaceCue { Move, Confirm, Back, Error }

/// <summary>
/// The interface sound pack of the active profile (R16): the designed sounds, a softer and lower version of them, or
/// the user's own files (WAV, OGG or MP3 named move, confirm, back, error, open or launch, in the "sounds" folder of the
/// data, or in its "grid", "shelf", "xmb", "panel", "wii", "spiral", "spectrum", "towers", "plaza", "cube", "ship" or "bubbles" subfolder for one interface). Every interface sound goes to the Interface bus.
/// </summary>
public static class SoundPacks
{
    public const string Bus = "Interface";
    public static SoundPack Pack { get; private set; } = SoundPack.Standard;
    public static string Folder { get; private set; } = "";
    private static readonly Dictionary<string, AudioStream?> Loaded = [];

    public static void Use(SoundPack pack, string folder)
    {
        if (pack == Pack && folder == Folder)
            return;
        Pack = pack;
        Folder = folder;
        Loaded.Clear();
    }

    /// <summary>The user's file for a sound, when the custom pack is chosen and the file exists.</summary>
    public static AudioStream? Custom(string set, string cue)
    {
        if (Pack != SoundPack.Custom || Folder.Length == 0)
            return null;
        string key = $"{set}/{cue}";
        if (Loaded.TryGetValue(key, out var cached))
            return cached;
        AudioStream? stream = null;
        foreach (string folder in new[] { Path.Combine(Folder, set), Folder })
            foreach (string extension in new[] { ".wav", ".ogg", ".mp3" })
                if (stream is null && File.Exists(Path.Combine(folder, cue + extension)))
                    stream = Load(Path.Combine(folder, cue + extension));
        Loaded[key] = stream;
        return stream;
    }

    /// <summary>Tunes a player for the pack: the soft pack plays lower and quieter.</summary>
    public static void Prepare(AudioStreamPlayer player, float baseDb)
    {
        player.Bus = Bus;
        bool soft = Pack == SoundPack.Soft;
        player.PitchScale = soft ? 0.84f : 1f;
        player.VolumeDb = baseDb - (soft ? 5 : 0);
    }

    private static AudioStream? Load(string file)
    {
        try
        {
            if (new FileInfo(file).Length > 4 * 1024 * 1024)
                return null;
            byte[] bytes = File.ReadAllBytes(file);
            return Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".wav" => AudioStreamWav.LoadFromBuffer(bytes),
                ".ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes),
                _ => new AudioStreamMP3 { Data = bytes }
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"Custom sound unavailable: {error.GetType().Name}");
            return null;
        }
    }

    /// <summary>Notes with a soft attack and an exponential fade, as the designed sets use.</summary>
    public static AudioStreamWav Tones((double Frequency, double Seconds)[] notes, double level, double overtone = 0.25)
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
                double wave = Math.Sin(2 * Math.PI * frequency * t) + overtone * Math.Sin(4 * Math.PI * frequency * t);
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
/// The Shelf's discreet sounds (R16: a quiet, low selection tick, a soft confirm and back) and the neutral set used
/// where no interface is in front (the profile selector, the assistant).
/// </summary>
public partial class SoftSounds : Node
{
    private readonly string _set;
    private readonly Dictionary<InterfaceCue, AudioStreamWav> _streams = [];
    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[3];
    private int _next;
    private ulong _lastMove;
    public InterfaceCue? LastCue { get; private set; }

    public SoftSounds(string set)
    {
        _set = set;
        Name = set == "shelf" ? "ShelfSounds" : "UniversalSounds";
        for (int index = 0; index < _players.Length; index++)
        {
            _players[index] = new AudioStreamPlayer { Name = $"{Name}Player{index}" };
            AddChild(_players[index]);
        }
        bool shelf = set == "shelf";
        // The Shelf: wooden, low and short; the neutral set: the launcher's plain click pair.
        _streams[InterfaceCue.Move] = shelf ? SoundPacks.Tones([(523, 0.025)], 0.32, 0.1) : SoundPacks.Tones([(1319, 0.02)], 0.3, 0.1);
        _streams[InterfaceCue.Confirm] = shelf ? SoundPacks.Tones([(392, 0.04), (587, 0.06)], 0.5, 0.15) : SoundPacks.Tones([(880, 0.035), (1319, 0.05)], 0.5);
        _streams[InterfaceCue.Back] = shelf ? SoundPacks.Tones([(587, 0.04), (392, 0.06)], 0.45, 0.15) : SoundPacks.Tones([(1175, 0.035), (784, 0.05)], 0.45);
        _streams[InterfaceCue.Error] = SoundPacks.Tones([(196, 0.07), (175, 0.09)], 0.4, 0.1);
    }

    public void Play(InterfaceCue cue)
    {
        if (!IsInsideTree())
            return;
        if (cue == InterfaceCue.Move)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _lastMove < 45)
                return;
            _lastMove = now;
        }
        var player = _players[_next];
        _next = (_next + 1) % _players.Length;
        SoundPacks.Prepare(player, -18);
        player.Stream = (AudioStream?)SoundPacks.Custom(_set, cue.ToString().ToLowerInvariant()) ?? _streams[cue];
        player.Play();
        LastCue = cue;
    }
}

/// <summary>
/// The ambient music of each interface (R16): short original loops synthesised by the launcher, one per interface
/// (bright handheld arpeggios for the Grid, warm electric piano chords for the Shelf, a slow airy pad for the XMB). It
/// fades between interfaces and fades out whenever other music, a trailer or a game takes over (<see cref="AudioPriority"/>).
/// </summary>
public partial class AmbientMusic : Node
{
    public const string Bus = "Ambient";
    private readonly Dictionary<LauncherInterface, AudioStreamWav> _loops = [];
    private readonly Dictionary<LauncherInterface, AudioStreamPlayer> _players = [];
    public LauncherInterface? Current { get; private set; }

    public AmbientMusic() => Name = "AmbientMusic";

    /// <summary>The interface whose loop should sound, or null for silence; the change fades over about a second.</summary>
    public void Target(LauncherInterface? type, bool reduceMotion)
    {
        if (type == Current)
            return;
        Current = type;
        foreach (var (each, player) in _players)
            if (each != type)
                Fade(player, false, reduceMotion);
        if (type is not { } wanted)
            return;
        if (!_players.TryGetValue(wanted, out var target))
        {
            target = new AudioStreamPlayer { Name = $"Ambient{wanted}", Bus = Bus, Stream = Loop(wanted), VolumeDb = -80 };
            AddChild(target);
            _players[wanted] = target;
        }
        Fade(target, true, reduceMotion);
    }

    public bool IsSounding(LauncherInterface type) => _players.TryGetValue(type, out var player) && player.Playing && player.VolumeDb > -60;

    private readonly Dictionary<AudioStreamPlayer, Tween> _fades = [];

    private void Fade(AudioStreamPlayer player, bool on, bool instant)
    {
        if (on && !player.Playing)
            player.Play();
        if (_fades.TryGetValue(player, out var running) && running.IsValid())
            running.Kill();
        var tween = _fades[player] = player.CreateTween();
        tween.TweenProperty(player, "volume_db", on ? 0f : -80f, instant ? 0.01 : on ? 1.2 : 0.6)
            .SetTrans(Tween.TransitionType.Sine).SetEase(on ? Tween.EaseType.Out : Tween.EaseType.In);
        if (!on)
            tween.TweenCallback(Callable.From(() =>
            {
                if (player.VolumeDb <= -79)
                    player.Stop();
            }));
    }

    private AudioStreamWav Loop(LauncherInterface type)
    {
        if (_loops.TryGetValue(type, out var cached))
            return cached;
        var loop = _loops[type] = type switch
        {
            LauncherInterface.Shelf => Compose(4.0, [[50, 53, 57, 60], [43, 47, 50, 53], [48, 52, 55, 59], [45, 49, 52, 55]], pad: 0.55, notesPerChord: 2, pluck: 0.25, tremolo: 4.5),
            LauncherInterface.Xmb => Compose(8.0, [[41, 45, 48, 52], [40, 43, 47, 50]], pad: 0.7, notesPerChord: 0, pluck: 0, tremolo: 0.2),
            _ => Compose(4.0, [[48, 52, 55, 60], [45, 48, 52, 57], [41, 45, 48, 53], [43, 47, 50, 55]], pad: 0.32, notesPerChord: 8, pluck: 0.5, tremolo: 0)
        };
        return loop;
    }

    /// <summary>
    /// A seamless loop: one held chord per bar (a soft pad that fades in and out across the bar) and, optionally, plucked
    /// notes of the chord in turn. Each bar ends where the next begins, and the last fades into the first.
    /// </summary>
    private static AudioStreamWav Compose(double bar, int[][] chords, double pad, int notesPerChord, double pluck, double tremolo)
    {
        const int rate = 22050;
        int barLength = (int)(bar * rate);
        int total = barLength * chords.Length;
        var mix = new float[total];
        static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);
        for (int index = 0; index < chords.Length; index++)
        {
            int start = index * barLength;
            // The pad: the chord with a slow raised-cosine envelope over its bar and half a bar of overlap each side.
            int span = barLength * 2;
            int from = start - barLength / 2;
            foreach (int note in chords[index])
            {
                double frequency = Hz(note);
                for (int i = 0; i < span; i++)
                {
                    double envelope = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / span);
                    double t = i / (double)rate;
                    double wobble = tremolo > 0 ? 1 - 0.15 * (0.5 + 0.5 * Math.Sin(2 * Math.PI * tremolo * t)) : 1;
                    double wave = Math.Sin(2 * Math.PI * frequency * t) + 0.3 * Math.Sin(2 * Math.PI * frequency * 1.003 * t);
                    int at = ((from + i) % total + total) % total;
                    mix[at] += (float)(wave * envelope * wobble * pad * 0.08);
                }
            }
            // The plucked notes: the chord's notes an octave up, in turn.
            for (int step = 0; step < notesPerChord; step++)
            {
                int note = chords[index][step % chords[index].Length] + 12;
                double frequency = Hz(note);
                int at0 = start + step * barLength / notesPerChord;
                int length = rate * 6 / 10;
                for (int i = 0; i < length; i++)
                {
                    double t = i / (double)rate;
                    double envelope = Math.Min(1, i / (rate * 0.005)) * Math.Exp(-t / 0.18);
                    double wave = Math.Sin(2 * Math.PI * frequency * t) + 0.2 * Math.Sin(4 * Math.PI * frequency * t);
                    mix[(at0 + i) % total] += (float)(wave * envelope * pluck * 0.09);
                }
            }
        }
        float peak = Math.Max(0.001f, mix.Max(Math.Abs));
        float gain = Math.Min(1f, 0.7f / peak);
        var data = new byte[total * 2];
        for (int i = 0; i < total; i++)
        {
            int sample = (int)(Math.Clamp(mix[i] * gain, -1f, 1f) * short.MaxValue);
            data[i * 2] = (byte)sample;
            data[i * 2 + 1] = (byte)(sample >> 8);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward, LoopBegin = 0, LoopEnd = total
        };
    }
}
