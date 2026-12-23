using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace ProjectLauncher.Vlc;

/// <summary>
/// The LibVLC instance for videos, separate from <see cref="VlcEngine"/>, which is audio only (<c>--no-video</c>).
/// </summary>
public static class VlcVideoEngine
{
    private static readonly Lock Gate = new();
    private static LibVLC? _instance;

    public static LibVLC Instance
    {
        get
        {
            lock (Gate)
            {
                if (_instance is not null)
                    return _instance;
                _ = VlcEngine.Instance; // initialises the native libraries from the launcher's folder
                _instance = new LibVLC("--no-metadata-network-access", "--quiet", "--no-stats", "--no-osd", "--no-video-title-show",
                    "--no-sub-autodetect-file");
                return _instance;
            }
        }
    }
}

/// <summary>
/// Decodes one video at a time for the game engine: the picture as RGBA frames no larger than
/// <see cref="MaxWidth"/> × <see cref="MaxHeight"/>, and the sound as stereo 16-bit samples at <see cref="SampleRate"/>,
/// which the engine plays itself so that videos sound through the launcher's own audio, effects and volume.
/// A video whose sound comes apart (a YouTube download or stream) takes it as an extra input.
/// </summary>
public sealed class VlcVideoDecoder : IDisposable
{
    public const int SampleRate = VlcAudioDecoder.SampleRate;
    public const int MaxWidth = 1920, MaxHeight = 1080;
    // A quarter of a second of stereo samples: LibVLC takes sound as played when it is handed over, so a short buffer
    // keeps the sound in step with the picture.
    private const int Capacity = SampleRate / 2;
    private readonly short[] _ring = new short[Capacity];
    private readonly object _audioGate = new();
    private readonly object _frameGate = new();
    private readonly MediaPlayer _player;
    private LibVLCSharp.Shared.Media? _media;
    // LibVLC draws into _frame; each shown frame is copied to _front, which the engine reads.
    private IntPtr _frame;
    private byte[] _front = [];
    private int _frameBytes;
    private readonly MediaPlayer.LibVLCVideoFormatCb _format;
    private readonly MediaPlayer.LibVLCVideoCleanupCb _cleanup;
    private readonly MediaPlayer.LibVLCVideoLockCb _lock;
    private readonly MediaPlayer.LibVLCVideoDisplayCb _display;
    private int _width, _height;
    private long _frameNumber, _framesCopied;
    private int _start, _count;
    private bool _stopping;
    private volatile bool _ended, _failed;

    public VlcVideoDecoder()
    {
        _player = new MediaPlayer(VlcVideoEngine.Instance) { EnableHardwareDecoding = true, EnableKeyInput = false, EnableMouseInput = false };
        // The delegates live as long as the player, so the native side never calls a collected one.
        _format = OnFormat;
        _cleanup = OnCleanup;
        _lock = OnLock;
        _display = OnDisplay;
        _player.SetVideoFormatCallbacks(_format, _cleanup);
        _player.SetVideoCallbacks(_lock, null, _display);
        _player.SetAudioFormat("S16N", SampleRate, 2);
        _player.SetAudioCallbacks(OnPlay, null, null, OnFlush, null);
        _player.EndReached += (_, _) => _ended = true;
        _player.EncounteredError += (_, _) => _failed = true;
    }

    /// <summary>True once the video has played to its end.</summary>
    public bool Ended => _ended;
    public bool Failed => _failed;
    public bool Playing { get; private set; }
    public bool Loaded => _media is not null;
    /// <summary>The position in milliseconds, from LibVLC's clock.</summary>
    public long Time => _media is null ? 0 : Math.Max(0, _player.Time);
    public long Length => _player.Length > 0 ? _player.Length : _media?.Duration ?? 0;
    /// <summary>The size of the frames delivered, or zero before the first one.</summary>
    public (int Width, int Height) Size { get { lock (_frameGate) return (_width, _height); } }
    /// <summary>How many frames LibVLC has shown, and how many of them the engine took.</summary>
    public long FramesShown => Interlocked.Read(ref _frameNumber);
    public long FramesCopied => Interlocked.Read(ref _framesCopied);

    /// <summary>
    /// Starts a file or a link from <paramref name="positionMs"/>; <paramref name="audio"/> is the separate sound, when
    /// the video has one. Links must be served locally (see <see cref="LocalStreamProxy"/>).
    /// </summary>
    public bool Open(string video, string? audio = null, long positionMs = 0)
    {
        Stop();
        lock (_audioGate)
        {
            _stopping = false;
            _start = _count = 0;
        }
        _ended = _failed = false;
        bool remote = video.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || video.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        _media = new LibVLCSharp.Shared.Media(VlcVideoEngine.Instance, video, remote ? FromType.FromLocation : FromType.FromPath);
        if (remote)
            _media.AddOption(":network-caching=2000");
        else
            _media.AddOption(":sub-autodetect-file");
        if (audio is not null)
            _media.AddOption(":input-slave=" + Location(audio));
        if (positionMs > 0)
            _media.AddOption($":start-time={positionMs / 1000.0:0.###}".Replace(',', '.'));
        Playing = _player.Play(_media);
        return Playing;
    }

    /// <summary>The subtitles the video carries (in the file or beside it); none for a stream.</summary>
    public IReadOnlyList<(int Id, string Name)> Subtitles => _media is null ? []
        : [.. _player.SpuDescription.Where(track => track.Id >= 0).Select(track => (track.Id, track.Name ?? ""))];

    /// <summary>The subtitles shown, or -1 for none.</summary>
    public int Subtitle
    {
        get => _media is null ? -1 : _player.Spu;
        set
        {
            if (_media is not null)
                _player.SetSpu(value);
        }
    }

    /// <summary>Where each chapter after the first starts, in milliseconds.</summary>
    public IReadOnlyList<long> Chapters => _media is null || _player.ChapterCount < 2 ? []
        : [.. _player.FullChapterDescriptions(-1).Select(chapter => chapter.TimeOffset).Where(start => start > 0)];

    /// <summary>The location LibVLC expects for an extra input: links stay, files become file URIs.</summary>
    public static string Location(string path) =>
        path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? path : new Uri(Path.GetFullPath(path)).AbsoluteUri;

    public void Pause()
    {
        if (Playing)
            _player.SetPause(true);
        Playing = false;
    }

    public void Resume()
    {
        if (_media is null || Playing)
            return;
        _player.SetPause(false);
        Playing = true;
    }

    public void Seek(long positionMs)
    {
        if (_media is null)
            return;
        long length = Length;
        _player.Time = Math.Clamp(positionMs, 0, length > 0 ? Math.Max(0, length - 500) : long.MaxValue);
        _ended = false;
        lock (_audioGate)
        {
            _start = _count = 0;
            Monitor.PulseAll(_audioGate);
        }
    }

    public void Stop()
    {
        lock (_audioGate)
        {
            _stopping = true;
            Monitor.PulseAll(_audioGate);
        }
        if (_media is not null)
        {
            _player.Stop();
            _media.Dispose();
            _media = null;
        }
        lock (_audioGate)
            _start = _count = 0;
        Playing = false;
    }

    /// <summary>
    /// Copies the latest frame into <paramref name="target"/> (resized when needed) when a new one arrived since
    /// <paramref name="seen"/>; returns the frame number, or <paramref name="seen"/> when nothing changed.
    /// </summary>
    public long CopyFrame(ref byte[] target, long seen, out int width, out int height)
    {
        lock (_frameGate)
        {
            width = _width;
            height = _height;
            long number = Interlocked.Read(ref _frameNumber);
            if (number == seen || _front.Length == 0)
                return seen;
            if (target.Length != _front.Length)
                target = new byte[_front.Length];
            Buffer.BlockCopy(_front, 0, target, 0, _front.Length);
            Interlocked.Increment(ref _framesCopied);
            return number;
        }
    }

    /// <summary>Copies up to <paramref name="frames"/> stereo frames of sound as floats between -1 and 1.</summary>
    public int ReadAudio(Span<float> left, Span<float> right, int frames)
    {
        lock (_audioGate)
        {
            int available = Math.Min(frames, _count / 2);
            for (int frame = 0; frame < available; frame++)
            {
                left[frame] = _ring[_start] / 32768f;
                right[frame] = _ring[(_start + 1) % Capacity] / 32768f;
                _start = (_start + 2) % Capacity;
            }
            _count -= available * 2;
            if (available > 0)
                Monitor.PulseAll(_audioGate);
            return available;
        }
    }

    /// <summary>The size LibVLC delivers: the video's own, shrunk to fit <see cref="MaxWidth"/> × <see cref="MaxHeight"/>.</summary>
    public static (int Width, int Height) Fit(uint width, uint height)
    {
        if (width == 0 || height == 0)
            return (640, 360);
        double scale = Math.Min(1.0, Math.Min((double)MaxWidth / width, (double)MaxHeight / height));
        int fitted = Math.Max(2, (int)Math.Round(width * scale) & ~1);
        int tall = Math.Max(2, (int)Math.Round(height * scale) & ~1);
        return (fitted, tall);
    }

    private uint OnFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        var (fitted, tall) = Fit(width, height);
        // "RV32" would need a byte swap for the engine; LibVLC converts straight to RGBA.
        byte[] fourcc = "RGBA"u8.ToArray();
        Marshal.Copy(fourcc, 0, chroma, 4);
        width = (uint)fitted;
        height = (uint)tall;
        pitches = (uint)(fitted * 4);
        lines = (uint)tall;
        lock (_frameGate)
        {
            if (_frame != IntPtr.Zero)
                Marshal.FreeHGlobal(_frame);
            _frameBytes = fitted * tall * 4;
            _frame = Marshal.AllocHGlobal(_frameBytes);
            _front = new byte[_frameBytes];
            _width = fitted;
            _height = tall;
        }
        return 1;
    }

    private void OnCleanup(ref IntPtr opaque)
    {
    }

    private IntPtr OnLock(IntPtr opaque, IntPtr planes)
    {
        Marshal.WriteIntPtr(planes, _frame);
        return IntPtr.Zero;
    }

    private void OnDisplay(IntPtr opaque, IntPtr picture)
    {
        // Lock and display may come from different threads; the frame is complete here, so it is copied now.
        lock (_frameGate)
        {
            if (_frame == IntPtr.Zero || _front.Length != _frameBytes)
                return;
            Marshal.Copy(_frame, _front, 0, _frameBytes);
            Interlocked.Increment(ref _frameNumber);
        }
    }

    private void OnPlay(IntPtr data, IntPtr samples, uint count, long pts)
    {
        int total = checked((int)count * 2);
        var buffer = new short[total];
        Marshal.Copy(samples, buffer, 0, total);
        int written = 0;
        lock (_audioGate)
        {
            while (written < total)
            {
                if (_stopping)
                    return;
                int space = Capacity - _count;
                if (space == 0)
                {
                    Monitor.Wait(_audioGate, 50);
                    continue;
                }
                int chunk = Math.Min(space, total - written);
                for (int index = 0; index < chunk; index++)
                    _ring[(_start + _count + index) % Capacity] = buffer[written + index];
                _count += chunk;
                written += chunk;
            }
        }
    }

    private void OnFlush(IntPtr data, long pts)
    {
        lock (_audioGate)
            _start = _count = 0;
    }

    public void Dispose()
    {
        Stop();
        _player.Dispose();
        lock (_frameGate)
        {
            if (_frame != IntPtr.Zero)
                Marshal.FreeHGlobal(_frame);
            _frame = IntPtr.Zero;
            _frameBytes = 0;
            _front = [];
        }
    }
}
