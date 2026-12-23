using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// The music library player. It lives above every screen so music keeps playing while browsing. LibVLC decodes the
/// file; the samples are pushed to a Godot generator on the "Music" bus, whose spectrum feeds the visualizers.
/// Listening time is recorded for the active profile, and a song counts as played once per listen.
/// </summary>
public sealed partial class LauncherMusic : Node
{
    public const string Bus = "Music";
    private const int SpectrumBands = 32;
    private readonly MusicQueue _queue = new();
    private readonly AudioStreamPlayer _output = new() { Name = "MusicOutput", Bus = Bus };
    private AudioStreamGeneratorPlayback? _playback;
    private AudioEffectSpectrumAnalyzerInstance? _spectrum;
    private VlcAudioDecoder? _decoder;
    private LauncherDatabase _database = null!;
    private Func<long?> _profile = () => null;
    private readonly float[] _left = new float[4096], _right = new float[4096];
    private long _frameCount, _startMs, _listenedFrames;
    private bool _counted;
    private int _volume = 80;

    public event Action? Changed;

    public MusicTrack? Track { get; private set; }
    public MusicAlbum? Album { get; private set; }
    public bool Playing { get; private set; }
    /// <summary>Paused by the launcher itself, for example while a game runs, rather than by the user.</summary>
    public bool Suspended { get; private set; }
    public bool Active => Track is not null;
    public string? Error { get; private set; }
    /// <summary>A streamed song is waiting for its audio link.</summary>
    public bool Loading { get; private set; }
    /// <summary>Finds where a song plays from: its file, or a fresh link for a song streamed from YouTube.</summary>
    public Func<MusicTrack, CancellationToken, Task<string>>? Locate { get; set; }
    private CancellationTokenSource? _locating;
    public MusicQueue Queue => _queue;
    public long PositionMs => _startMs + _frameCount * 1000 / VlcAudioDecoder.SampleRate;
    public long LengthMs => Track is { DurationMs: > 0 } track ? track.DurationMs : _decoder?.Length ?? 0;
    public int Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 100);
            ApplyVolume();
        }
    }

    private float _categoryGainDb;

    /// <summary>R16: the extra gain of the playing music's category (the game music volume for soundtracks).</summary>
    public float CategoryGainDb
    {
        get => _categoryGainDb;
        set
        {
            if (Mathf.IsEqualApprox(_categoryGainDb, value))
                return;
            _categoryGainDb = value;
            ApplyVolume();
        }
    }

    private void ApplyVolume() =>
        _output.VolumeDb = _volume == 0 || _categoryGainDb <= -79 ? -80 : Mathf.LinearToDb(_volume / 100f) + _categoryGainDb;

    public void Initialize(LauncherDatabase database, Func<long?> profile)
    {
        _database = database;
        _profile = profile;
        if (AudioServer.GetBusIndex(Bus) < 0)
        {
            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, Bus);
            AudioServer.SetBusSend(index, "Master");
            AudioServer.AddBusEffect(index, new AudioEffectSpectrumAnalyzer { FftSize = AudioEffectSpectrumAnalyzer.FftSizeEnum.Size1024, BufferLength = 0.5f });
        }
        _output.Stream = new AudioStreamGenerator { MixRate = VlcAudioDecoder.SampleRate, BufferLength = 0.25f };
        AddChild(_output);
        LoadPreferences();
    }

    /// <summary>Applies the profile's volume, shuffle and repeat after a profile change.</summary>
    public void LoadPreferences()
    {
        if (_profile() is not { } profile)
            return;
        var preferences = _database.Music.GetPreferences(profile);
        Volume = preferences.Volume;
        _queue.SetShuffle(preferences.Shuffle);
        _queue.Repeat = preferences.Repeat;
        Changed?.Invoke();
    }

    private ulong _heldUntil;

    /// <summary>
    /// The turntable is placing a record: the song starts but is not heard (nor does its time run) until
    /// <see cref="ReleaseNeedle"/>, or until <paramref name="longest"/> passes whatever happens to the scene.
    /// </summary>
    public void HoldForNeedle(TimeSpan longest) => _heldUntil = Time.GetTicksMsec() + (ulong)longest.TotalMilliseconds;

    public void ReleaseNeedle() => _heldUntil = 0;

    /// <summary>The sound waits for the turntable's needle.</summary>
    public bool Held => _heldUntil > Time.GetTicksMsec();

    public void Play(IReadOnlyList<long> tracks, int start = 0)
    {
        Finish();
        _queue.Play(tracks, start);
        Start();
    }

    public void Enqueue(IEnumerable<long> tracks)
    {
        bool idle = !Active;
        _queue.Enqueue(tracks);
        if (idle)
            Start();
        else
            Changed?.Invoke();
    }

    public void PlayNext(long track)
    {
        bool idle = !Active;
        _queue.PlayNext(track);
        if (idle)
            Start();
        else
            Changed?.Invoke();
    }

    public void JumpTo(int index)
    {
        Finish();
        _queue.JumpTo(index);
        Start();
    }

    /// <summary>Takes a coming song out of the queue: 1 is the next one.</summary>
    public void RemoveAhead(int songs)
    {
        _queue.RemoveAhead(songs);
        Changed?.Invoke();
    }

    /// <summary>Moves to a song of <see cref="MusicQueue.Upcoming"/>: 1 is the next one.</summary>
    public void JumpAhead(int songs)
    {
        Finish();
        _queue.JumpAhead(songs);
        Start();
    }

    public void Toggle()
    {
        if (Playing)
            Pause();
        else
            Resume();
    }

    public void Pause()
    {
        if (Loading)
        {
            // Pausing a song that is still being located simply waits; resuming locates it again.
            CancelLocating();
            Changed?.Invoke();
            return;
        }
        if (!Playing)
            return;
        _decoder?.Pause();
        _output.StreamPaused = true;
        Playing = false;
        Suspended = false;
        Changed?.Invoke();
    }

    public void Resume()
    {
        if (!Active)
        {
            if (_queue.CurrentTrack is not null)
                Start();
            return;
        }
        if (Playing || Loading)
            return;
        if (_decoder is not { Loaded: true })
        {
            Start();
            return;
        }
        _decoder.Resume();
        _output.StreamPaused = false;
        Playing = true;
        Suspended = false;
        Changed?.Invoke();
    }

    /// <summary>Pauses for a game when the profile allows it; <see cref="ResumeAfterGame"/> continues only what this paused.</summary>
    public void SuspendForGame()
    {
        if (!Playing || _profile() is not { } profile || !_database.Music.GetPreferences(profile).PauseForGames)
            return;
        Pause();
        Suspended = true;
    }

    public void ResumeAfterGame()
    {
        if (Suspended)
            Resume();
    }

    private bool _videoSuspended;

    /// <summary>Always pauses for a video; <see cref="ResumeAfterVideo"/> continues only what this paused.</summary>
    public void SuspendForVideo()
    {
        if (!Playing && !Loading)
            return;
        Pause();
        Suspended = true;
        _videoSuspended = true;
    }

    public void ResumeAfterVideo()
    {
        if (!_videoSuspended)
            return;
        _videoSuspended = false;
        if (Suspended)
            Resume();
    }

    public void Next()
    {
        Finish();
        if (_queue.Next())
            Start();
        else
            Stop();
    }

    /// <summary>Restarts the song after three seconds, as players do; earlier it goes to the previous song.</summary>
    public void Previous()
    {
        if (PositionMs > 3000)
        {
            Seek(0);
            return;
        }
        Finish();
        // At the start of the queue without repeat the first song simply starts again.
        _queue.Previous();
        Start();
    }

    public void Seek(long positionMs)
    {
        if (_decoder is null || !Active)
            return;
        positionMs = Math.Clamp(positionMs, 0, Math.Max(0, LengthMs - 500));
        _decoder.Seek(positionMs);
        _playback?.ClearBuffer();
        _startMs = positionMs;
        _frameCount = 0;
        Changed?.Invoke();
    }

    public void SetShuffle(bool shuffle)
    {
        _queue.SetShuffle(shuffle);
        SavePreferences(preferences => preferences with { Shuffle = shuffle });
    }

    public void SetRepeat(MusicRepeat repeat)
    {
        _queue.Repeat = repeat;
        SavePreferences(preferences => preferences with { Repeat = repeat });
    }

    public void SetVolume(int volume)
    {
        Volume = volume;
        SavePreferences(preferences => preferences with { Volume = Volume });
    }

    private void CancelLocating()
    {
        _locating?.Cancel();
        _locating = null;
        Loading = false;
    }

    /// <summary>
    /// Reads the playing album again after its data or images changed: the album is read once when a song starts, so
    /// the turntable, the mini player and the players would otherwise keep showing the old cover and record.
    /// </summary>
    public void ReloadAlbum(long albumId)
    {
        if (Album?.Id != albumId || _database.Music.Album(albumId) is not { } album)
            return;
        Album = album;
        Changed?.Invoke();
    }

    public void Stop()
    {
        CancelLocating();
        Finish();
        _decoder?.Stop();
        _output.Stop();
        Track = null;
        Album = null;
        Playing = false;
        Suspended = false;
        _heldUntil = 0;
        Changed?.Invoke();
    }

    /// <summary>Levels of the music in <see cref="SpectrumBands"/> bands from low to high, between 0 and 1.</summary>
    public float[] Spectrum(int bands = SpectrumBands)
    {
        var levels = new float[bands];
        if (!Playing)
            return levels;
        _spectrum ??= AudioServer.GetBusEffectInstance(AudioServer.GetBusIndex(Bus), 0) as AudioEffectSpectrumAnalyzerInstance;
        if (_spectrum is null)
            return levels;
        float low = 40;
        for (int band = 0; band < bands; band++)
        {
            float high = 40 * Mathf.Pow(16000f / 40, (band + 1f) / bands);
            var magnitude = _spectrum.GetMagnitudeForFrequencyRange(low, high);
            float energy = Mathf.Clamp((Mathf.LinearToDb(magnitude.Length()) + 60) / 60, 0, 1);
            levels[band] = energy;
            low = high;
        }
        return levels;
    }

    public override void _Process(double delta)
    {
        if (_decoder is null || !Active || Loading)
            return;
        if (Playing && _playback is not null && !Held)
        {
            int wanted = Math.Min(_playback.GetFramesAvailable(), _left.Length);
            int read = wanted > 0 ? _decoder.Read(_left, _right, wanted) : 0;
            if (read > 0)
            {
                var frames = new Vector2[read];
                for (int index = 0; index < read; index++)
                    frames[index] = new Vector2(_left[index], _right[index]);
                _playback.PushBuffer(frames);
                _frameCount += read;
                _listenedFrames += read;
            }
            if (!_counted && Track is { } track && MusicStore.CountsAsPlay(_listenedFrames * 1000 / VlcAudioDecoder.SampleRate, LengthMs))
            {
                _counted = true;
                Record(track, counted: true);
            }
        }
        if (_decoder.Failed)
        {
            Error = Track?.Path;
            GD.Print("Music track could not be played; skipping to the next one.");
            Advance();
        }
        else if (_decoder.Ended)
            Advance();
    }

    private void Advance()
    {
        if (Track is { DurationMs: 0 } track && PositionMs > 0)
            _database.Music.SetDuration(track.Id, PositionMs);
        Finish();
        if (_queue.Next(automatic: true))
            Start();
        else
            Stop();
    }

    private void Start()
    {
        if (_queue.CurrentTrack is not { } id || _database.Music.Track(id) is not { } track)
        {
            Stop();
            return;
        }
        Track = track;
        Album = _database.Music.Album(track.AlbumId);
        Error = null;
        _decoder ??= new VlcAudioDecoder();
        _startMs = 0;
        _frameCount = 0;
        _listenedFrames = 0;
        _counted = false;
        CancelLocating();
        if (YouTubeLinks.IsStream(track.Path))
        {
            // A streamed song first needs a fresh audio link; it starts when the link arrives, if still current.
            if (Locate is null)
            {
                Fail(track);
                return;
            }
            _decoder.Stop();
            _output.Stop();
            Loading = true;
            Playing = false;
            var cancel = _locating = new CancellationTokenSource();
            Changed?.Invoke();
            _ = LocateAndOpen(track, cancel);
            return;
        }
        if (!File.Exists(track.Path))
        {
            Fail(track);
            return;
        }
        Open(track, track.Path);
    }

    private async Task LocateAndOpen(MusicTrack track, CancellationTokenSource cancel)
    {
        string? location = null;
        try { location = await Locate!(track, cancel.Token); }
        catch (OperationCanceledException) { return; }
        catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            GD.Print($"Music stream unavailable: {error.Message}");
        }
        if (cancel.IsCancellationRequested || !IsInstanceValid(this))
            return;
        CallDeferred(MethodName.OpenLocated, track.Id, location ?? "");
    }

    private void OpenLocated(long trackId, string location)
    {
        if (!Loading || Track?.Id != trackId)
            return;
        Loading = false;
        _locating = null;
        if (location.Length == 0)
            Fail(Track);
        else
            Open(Track, location);
    }

    private void Open(MusicTrack track, string location)
    {
        if (_decoder is null || !_decoder.Open(location))
        {
            Fail(track);
            return;
        }
        _output.StreamPaused = false;
        _output.Play();
        _playback = (AudioStreamGeneratorPlayback)_output.GetStreamPlayback();
        Playing = true;
        Suspended = false;
        Changed?.Invoke();
    }

    private void Fail(MusicTrack track)
    {
        Error = track.Path;
        Playing = false;
        Loading = false;
        Changed?.Invoke();
        // A missing file is skipped on the next frame, like a decoding failure.
        CallDeferred(MethodName.SkipMissing);
    }

    private void SkipMissing()
    {
        if (!Playing && Active && Error == Track?.Path)
        {
            if (_queue.Tracks.Count > 1 && _queue.Next())
                Start();
            else
                Stop();
        }
    }

    /// <summary>Records what was heard of the current song that was not recorded yet.</summary>
    private void Finish()
    {
        if (Track is { } track && _listenedFrames > 0)
            Record(track, counted: false);
        _listenedFrames = 0;
    }

    private void Record(MusicTrack track, bool counted)
    {
        if (_profile() is not { } profile)
            return;
        long seconds = _listenedFrames / VlcAudioDecoder.SampleRate;
        _listenedFrames -= seconds * VlcAudioDecoder.SampleRate;
        try { _database.Music.RecordListening(profile, track.Id, seconds, counted); }
        catch (Microsoft.Data.Sqlite.SqliteException) { }
    }

    private void SavePreferences(Func<MusicPreferences, MusicPreferences> change)
    {
        if (_profile() is { } profile)
            _database.Music.SavePreferences(profile, change(_database.Music.GetPreferences(profile)));
        Changed?.Invoke();
    }

    public override void _ExitTree()
    {
        Finish();
        _decoder?.Dispose();
        _decoder = null;
    }
}
