using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// The video player shared by every interface. LibVLC decodes the picture into a texture any interface can show (a
/// window, the XMB stage or the Shelf television) and the sound into a generator on the "Video" bus. YouTube videos
/// stream through a local server at the quality the connection carries, or play from their offline copy. The music
/// pauses while a video plays and continues when it ends.
/// </summary>
public sealed partial class LauncherVideo : Node
{
    public const string Bus = "Video";
    private readonly AudioStreamPlayer _output = new() { Name = "VideoOutput", Bus = Bus };
    private AudioStreamGeneratorPlayback? _playback;
    private VlcVideoDecoder? _decoder;
    private LocalStreamProxy? _proxy;
    private readonly float[] _left = new float[4096], _right = new float[4096];
    private byte[] _frame = [];
    private long _seen;
    private Image? _image;
    private CancellationTokenSource? _resolving;
    private int _volume = 90;
    private bool _endNotified;

    /// <summary>Something about the playback changed: a video started, paused, ended or failed.</summary>
    public event Action? Changed;
    /// <summary>The video played to its end (not stopped by the user).</summary>
    public event Action? Finished;
    /// <summary>Raised when a video begins and when the player becomes idle, to pause and resume the music.</summary>
    public event Action? Started, Stopped;

    /// <summary>Finds the picture and sound of a YouTube video no taller than the given height.</summary>
    public Func<string, int, CancellationToken, Task<VideoStreams>>? Resolve { get; set; }

    public GameVideo? Video { get; private set; }
    public ImageTexture? Texture { get; private set; }
    public bool Playing { get; private set; }
    public bool Loading { get; private set; }
    public bool Active => Video is not null;
    public string? Error { get; private set; }
    /// <summary>The height asked for, and the one YouTube delivered (0 for local files).</summary>
    public int Height { get; private set; }
    public long PositionMs => _decoder?.Time ?? 0;
    public long LengthMs => Video is { DurationMs: > 0 } video ? Math.Max(video.DurationMs, _decoder?.Length ?? 0) : _decoder?.Length ?? 0;
    /// <summary>The connection speed measured while streaming, in bits per second.</summary>
    public double MeasuredBitsPerSecond => _proxy?.BitsPerSecond ?? 0;
    /// <summary>Frames shown on screen since the video started, for the regression.</summary>
    public long FramesShown { get; private set; }
    public (int Width, int Height) Size => _decoder?.Size ?? (0, 0);
    /// <summary>True when the current video is playing from a file rather than streaming.</summary>
    public bool Local { get; private set; }

    public int Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 100);
            ApplyVolume();
        }
    }

    private void ApplyVolume() => _output.VolumeDb = _volume == 0 || Silent ? -80 : Mathf.LinearToDb(_volume / 100f);

    /// <summary>A preview behind the XMB's menu: without sound, so the music goes on.</summary>
    public bool Silent { get; private set; }
    /// <summary>How far the stream has been read ahead, from 0 to 1; 0 for a file.</summary>
    public double Buffered => _served is null ? 0 : _proxy?.Delivered(_served) ?? 0;
    private string? _served;
    public IReadOnlyList<(int Id, string Name)> Subtitles => _decoder?.Subtitles ?? [];
    public IReadOnlyList<long> Chapters => _decoder?.Chapters ?? [];
    private int _subtitle = -1;
    /// <summary>The subtitles shown, or -1 for none: a video starts without them.</summary>
    public int Subtitle
    {
        get => _subtitle;
        set
        {
            _subtitle = value;
            if (_decoder is { Loaded: true } decoder)
                decoder.Subtitle = value;
        }
    }

    public override void _Ready()
    {
        if (AudioServer.GetBusIndex(Bus) < 0)
        {
            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, Bus);
            AudioServer.SetBusSend(index, "Master");
        }
        _output.Stream = new AudioStreamGenerator { MixRate = VlcVideoDecoder.SampleRate, BufferLength = 0.1f };
        AddChild(_output);
    }

    /// <summary>Plays a video: its offline copy when it has one, else the file or the YouTube stream.</summary>
    public async void Play(GameVideo video, int height, long positionMs = 0, bool silent = false)
    {
        Stop(notify: false);
        Silent = silent;
        ApplyVolume();
        _served = null;
        _subtitle = -1;
        Video = video;
        Error = null;
        Height = height;
        FramesShown = 0;
        _endNotified = false;
        Started?.Invoke();
        string picture;
        string? sound = null;
        if (video.Downloaded)
        {
            (picture, sound, Local) = (video.VideoFile!, video.AudioFile, true);
        }
        else if (!video.IsYouTube)
        {
            if (!File.Exists(video.Source))
            {
                Fail(TranslationKey.Missing);
                return;
            }
            (picture, Local) = (video.Source, true);
        }
        else
        {
            if (Resolve is null || video.YouTubeId is not { } id)
            {
                Fail(TranslationKey.Unavailable);
                return;
            }
            Loading = true;
            Local = false;
            Changed?.Invoke();
            _resolving = new CancellationTokenSource();
            var token = _resolving.Token;
            try
            {
                var streams = await Resolve(id, height, token);
                if (token.IsCancellationRequested || Video != video)
                    return;
                Height = streams.Height > 0 ? streams.Height : height;
                picture = Serve(streams.Video);
                _served = picture == streams.Video ? null : picture;
                sound = streams.Audio is { } audio ? Serve(audio) : null;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException
                or System.ComponentModel.Win32Exception or HttpRequestException or ArgumentException)
            {
                if (Video != video)
                    return;
                GD.Print($"Video could not be resolved: {error.Message}");
                Error = error.Message;
                Loading = false;
                Playing = false;
                Changed?.Invoke();
                return;
            }
            finally
            {
                if (Video == video)
                    Loading = false;
            }
        }
        Open(picture, sound, positionMs);
    }

    private enum TranslationKey { Missing, Unavailable }

    private void Fail(TranslationKey key)
    {
        Error = key == TranslationKey.Missing ? "missing" : "unavailable";
        Playing = false;
        Loading = false;
        GD.Print("Video could not be played.");
        Changed?.Invoke();
    }

    /// <summary>Links go through the local server; files are opened directly.</summary>
    private string Serve(string location)
    {
        if (!location.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return location;
        _proxy ??= new LocalStreamProxy();
        return _proxy.Register(location);
    }

    private void Open(string picture, string? sound, long positionMs)
    {
        _decoder ??= new VlcVideoDecoder();
        _seen = 0;
        if (!_decoder.Open(picture, sound, positionMs))
        {
            Error = "decoder";
            Changed?.Invoke();
            return;
        }
        _output.StreamPaused = false;
        _output.Play();
        _playback = (AudioStreamGeneratorPlayback)_output.GetStreamPlayback();
        Playing = true;
        Changed?.Invoke();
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
        if (!Playing)
            return;
        _decoder?.Pause();
        _output.StreamPaused = true;
        Playing = false;
        Changed?.Invoke();
    }

    public void Resume()
    {
        if (Playing || Loading || Video is null)
            return;
        if (_decoder is not { Loaded: true } || _decoder.Ended)
        {
            Play(Video, Height, 0, Silent);
            return;
        }
        _decoder.Resume();
        _output.StreamPaused = false;
        Playing = true;
        Changed?.Invoke();
    }

    public void Seek(long positionMs)
    {
        if (_decoder is not { Loaded: true })
            return;
        _decoder.Seek(Math.Max(0, positionMs));
        _endNotified = false;
        Changed?.Invoke();
    }

    public void SeekBy(long deltaMs) => Seek(PositionMs + deltaMs);

    /// <summary>Stops the video; the music continues if the video paused it.</summary>
    public void Stop() => Stop(notify: true);

    private void Stop(bool notify)
    {
        _resolving?.Cancel();
        _resolving = null;
        bool was = Video is not null;
        _decoder?.Stop();
        _output.Stop();
        _playback = null;
        _proxy?.Clear();
        Video = null;
        Playing = false;
        Loading = false;
        if (notify && was)
        {
            Stopped?.Invoke();
            Changed?.Invoke();
        }
    }

    public override void _Process(double delta)
    {
        if (_decoder is not { Loaded: true } decoder || Video is null)
            return;
        if (Playing && _playback is not null)
        {
            int wanted = Math.Min(_playback.GetFramesAvailable(), _left.Length);
            int read = wanted > 0 ? decoder.ReadAudio(_left, _right, wanted) : 0;
            if (read > 0)
            {
                var frames = new Vector2[read];
                for (int index = 0; index < read; index++)
                    frames[index] = new Vector2(_left[index], _right[index]);
                _playback.PushBuffer(frames);
            }
        }
        long number = decoder.CopyFrame(ref _frame, _seen, out int width, out int height);
        if (number != _seen && width > 0 && height > 0 && _frame.Length == width * height * 4)
        {
            _seen = number;
            // The file's own default subtitles stay off until they are asked for.
            if (FramesShown++ == 0 && _subtitle < 0)
                decoder.Subtitle = -1;
            if (_image is null || _image.GetWidth() != width || _image.GetHeight() != height || Texture is null)
            {
                _image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, _frame);
                Texture = ImageTexture.CreateFromImage(_image);
                Changed?.Invoke();
            }
            else
            {
                _image.SetData(width, height, false, Image.Format.Rgba8, _frame);
                Texture.Update(_image);
            }
        }
        if (decoder.Failed && Error is null)
        {
            Error = "decoder";
            Playing = false;
            GD.Print("Video could not be played.");
            Changed?.Invoke();
        }
        else if (decoder.Ended && !_endNotified)
        {
            _endNotified = true;
            Playing = false;
            Changed?.Invoke();
            Finished?.Invoke();
        }
    }

    public override void _ExitTree()
    {
        _resolving?.Cancel();
        _decoder?.Dispose();
        _decoder = null;
        _proxy?.Dispose();
        _proxy = null;
    }
}
