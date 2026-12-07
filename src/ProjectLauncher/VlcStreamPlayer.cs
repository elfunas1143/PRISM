using Godot;
using ProjectLauncher.Vlc;

/// <summary>
/// Plays one local file through LibVLC on a Godot generator, for formats Godot cannot decode itself (FLAC, M4A,
/// AAC, Opus and others). Used for a game's own music in the XMB presentation.
/// </summary>
public sealed partial class VlcStreamPlayer : AudioStreamPlayer
{
    private readonly float[] _left = new float[4096], _right = new float[4096];
    private VlcAudioDecoder? _decoder;
    private AudioStreamGeneratorPlayback? _playback;
    private string? _path;
    private bool _loop;

    public bool Active => _decoder is not null && _path is not null;

    public bool Open(string path, bool loop)
    {
        Close();
        _decoder ??= new VlcAudioDecoder();
        if (!_decoder.Open(path))
            return false;
        _path = path;
        _loop = loop;
        Stream = new AudioStreamGenerator { MixRate = VlcAudioDecoder.SampleRate, BufferLength = 0.25f };
        Play();
        _playback = (AudioStreamGeneratorPlayback)GetStreamPlayback();
        return true;
    }

    public void Close()
    {
        _decoder?.Stop();
        _path = null;
        _playback = null;
        Stop();
        Stream = null;
    }

    public override void _Process(double delta)
    {
        if (_decoder is null || _path is null || _playback is null)
            return;
        int wanted = Math.Min(_playback.GetFramesAvailable(), _left.Length);
        int read = wanted > 0 ? _decoder.Read(_left, _right, wanted) : 0;
        if (read > 0)
        {
            var frames = new Vector2[read];
            for (int index = 0; index < read; index++)
                frames[index] = new Vector2(_left[index], _right[index]);
            _playback.PushBuffer(frames);
        }
        if (_decoder.Failed)
        {
            GD.Print("Stream player: the media could not be played.");
            Close();
        }
        else if (_decoder.Ended)
        {
            if (_loop)
                _decoder.Open(_path);
            else
                Close();
        }
    }

    public override void _ExitTree()
    {
        _decoder?.Dispose();
        _decoder = null;
    }
}
