using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace ProjectLauncher.Vlc;

/// <summary>
/// Decodes one local audio file or stream at a time into interleaved stereo 16-bit samples at <see cref="SampleRate"/>, which
/// the game engine pulls with <see cref="Read"/> to mix, analyse and play. LibVLC delivers in real time; when the
/// buffer is full the decoder waits, so nothing is dropped.
/// </summary>
public sealed class VlcAudioDecoder : IDisposable
{
    public const int SampleRate = 44100;
    private const int Capacity = SampleRate * 2 * 2; // two seconds of stereo samples
    private readonly short[] _ring = new short[Capacity];
    private readonly object _gate = new();
    private readonly MediaPlayer _player;
    private LibVLCSharp.Shared.Media? _media;
    private RangedHttpStream? _remote;
    private StreamMediaInput? _input;
    private int _start, _count;
    private bool _stopping;
    private volatile bool _ended;
    private volatile bool _failed;

    public VlcAudioDecoder()
    {
        _player = new MediaPlayer(VlcEngine.Instance);
        _player.SetAudioFormat("S16N", SampleRate, 2);
        _player.SetAudioCallbacks(OnPlay, null, null, OnFlush, null);
        _player.EndReached += (_, _) => _ended = true;
        _player.EncounteredError += (_, _) => _failed = true;
    }

    /// <summary>True once the file has been decoded to the end and every sample has been read.</summary>
    public bool Ended { get { lock (_gate) return _ended && _count == 0; } }
    public bool Failed => _failed;
    /// <summary>The length LibVLC found, in milliseconds, or 0 while unknown.</summary>
    public long Length => _player.Length > 0 ? _player.Length : _media?.Duration ?? 0;
    public bool Playing { get; private set; }
    /// <summary>A file or stream is open, playing or paused.</summary>
    public bool Loaded => _media is not null;

    /// <summary>Starts a file, or an HTTPS stream such as a YouTube audio link, from <paramref name="positionMs"/>.</summary>
    public bool Open(string path, long positionMs = 0)
    {
        Stop();
        lock (_gate)
        {
            _stopping = false;
            _ended = false;
            _failed = false;
            _start = _count = 0;
        }
        bool remote = path.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        if (remote)
        {
            // Read through bounded range requests: YouTube refuses LibVLC's open-ended ones for some clients.
            _remote = new RangedHttpStream(path);
            _input = new StreamMediaInput(_remote);
            _media = new LibVLCSharp.Shared.Media(VlcEngine.Instance, _input);
        }
        else
            _media = new LibVLCSharp.Shared.Media(VlcEngine.Instance, path, FromType.FromPath);
        if (positionMs > 0)
            _media.AddOption($":start-time={positionMs / 1000.0:0.###}".Replace(',', '.'));
        Playing = _player.Play(_media);
        return Playing;
    }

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

    /// <summary>Jumps within the current file; the samples already buffered are discarded.</summary>
    public void Seek(long positionMs)
    {
        if (_media is null)
            return;
        _player.Time = Math.Max(0, positionMs);
        lock (_gate)
        {
            _start = _count = 0;
            _ended = false;
            Monitor.PulseAll(_gate);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _stopping = true;
            Monitor.PulseAll(_gate);
        }
        _remote?.Cancel();
        if (_media is not null)
        {
            _player.Stop();
            _media.Dispose();
            _media = null;
        }
        _input?.Dispose();
        _input = null;
        _remote?.Dispose();
        _remote = null;
        lock (_gate)
            _start = _count = 0;
        Playing = false;
    }

    /// <summary>Copies up to <paramref name="frames"/> stereo frames as floats between -1 and 1; returns the frames copied.</summary>
    public int Read(Span<float> left, Span<float> right, int frames)
    {
        lock (_gate)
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
                Monitor.PulseAll(_gate);
            return available;
        }
    }

    private void OnPlay(IntPtr data, IntPtr samples, uint count, long pts)
    {
        int total = checked((int)count * 2);
        var buffer = new short[total];
        Marshal.Copy(samples, buffer, 0, total);
        int written = 0;
        lock (_gate)
        {
            while (written < total)
            {
                if (_stopping)
                    return;
                int space = Capacity - _count;
                if (space == 0)
                {
                    // Back pressure: wait for the engine to read, without blocking a stop for long.
                    Monitor.Wait(_gate, 50);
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
        lock (_gate)
            _start = _count = 0;
    }

    public void Dispose()
    {
        Stop();
        _player.Dispose();
    }
}
