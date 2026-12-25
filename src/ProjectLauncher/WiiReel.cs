using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// An animation of a channel ready to be repeated: its frames as small pictures in one file of the cache, made once from the
/// GIF, WebP, PNG or video, without its sound. Many can move at the same time, which the video player cannot do. The
/// original is never changed; what part of it is seen is decided when it is drawn.
/// </summary>
public sealed class WiiReel
{
    private const uint Mark = 0x314C5257; // "WRL1"
    private static readonly SemaphoreSlim Videos = new(3), Pictures = new(2);
    private readonly string _file;
    private readonly object _gate = new();
    private long[] _from = [];
    private int[] _length = [];
    private double[] _until = [];
    private Microsoft.Win32.SafeHandles.SafeFileHandle? _handle;
    private Image? _arrived;
    private int _arrivedAt = -1, _shown = -1;
    private bool _reading;
    private volatile bool _ready, _failed;
    private ImageTexture? _texture;

    public Vector2 Size { get; private set; }
    public double Seconds => _until.Length > 0 ? _until[^1] : 0;
    public bool Ready => _ready;
    public bool Failed => _failed;
    public bool Moves => _until.Length > 1;

    private WiiReel(string file) => _file = file;

    /// <summary>The picture for a moment of the loop, or the last one that was ready; nothing until the first.</summary>
    public Texture2D? Picture(double time)
    {
        int wanted = 0;
        if (_ready && Seconds > 0)
        {
            double at = time % Seconds;
            wanted = Array.BinarySearch(_until, at);
            wanted = Math.Min(wanted < 0 ? ~wanted : wanted + 1, _until.Length - 1);
        }
        lock (_gate)
        {
            if (_arrived is { } image)
            {
                _arrived = null;
                _shown = _arrivedAt;
                if (_texture is null || _texture.GetSize() != (Vector2)image.GetSize())
                    _texture = ImageTexture.CreateFromImage(image);
                else
                    _texture.Update(image);
            }
            if (_ready && !_reading && wanted != _shown)
            {
                _reading = true;
                Task.Run(() => Read(wanted));
            }
        }
        return _texture;
    }

    private void Read(int index)
    {
        Image? image = null;
        try
        {
            if (_handle is { IsClosed: false } handle)
            {
                var bytes = new byte[_length[index]];
                if (RandomAccess.Read(handle, bytes, _from[index]) == bytes.Length)
                {
                    image = new Image();
                    if (image.LoadJpgFromBuffer(bytes) != Error.Ok)
                        image = null;
                    else
                        image.Convert(Image.Format.Rgb8);
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or UnauthorizedAccessException) { }
        lock (_gate)
        {
            _reading = false;
            if (image is not null)
                (_arrived, _arrivedAt) = (image, index);
            else
                _shown = index;
        }
    }

    private void First(Image image)
    {
        lock (_gate)
            if (_shown < 0 && _arrived is null)
                (_arrived, _arrivedAt, Size) = (image, 0, image.GetSize());
    }

    private bool OpenFile()
    {
        if (!File.Exists(_file))
            return false;
        try
        {
            var handle = File.OpenHandle(_file, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read | FileShare.Delete);
            using var reader = new BinaryReader(new FileStream(_file, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read | FileShare.Delete));
            if (reader.ReadUInt32() != Mark)
                throw new InvalidDataException();
            Size = new Vector2(reader.ReadInt32(), reader.ReadInt32());
            int count = reader.ReadInt32();
            if (count is < 1 or > 5000)
                throw new InvalidDataException();
            (_from, _length, _until) = (new long[count], new int[count], new double[count]);
            long at = 16 + count * 8L;
            double time = 0;
            for (int index = 0; index < count; index++)
            {
                time += reader.ReadInt32() / 1000.0;
                (_until[index], _length[index], _from[index]) = (time, reader.ReadInt32(), at);
                at += _length[index];
            }
            if (reader.BaseStream.Length < at)
                throw new InvalidDataException();
            _handle = handle;
            _ready = true;
            File.SetLastAccessTimeUtc(_file, DateTime.UtcNow);
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // ---- The reels in use ----

    private static readonly ConcurrentDictionary<string, WiiReel> Open = new();

    /// <param name="media">The file of the animation; or its bytes, with a name of their own.</param>
    /// <param name="large">For the presentation of a channel; the small one is for the squares.</param>
    public static WiiReel Get(string cache, string media, bool large, byte[]? bytes = null)
    {
        string name = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(bytes is null ? Path.GetFileName(media) : media)))[..32] + (large ? "-l" : "-s") + ".reel";
        return Open.GetOrAdd(name, key =>
        {
            var reel = new WiiReel(Path.Combine(cache, key));
            Task.Run(async () =>
            {
                if (reel.OpenFile())
                    return;
                byte[] data;
                try
                {
                    data = bytes ?? await File.ReadAllBytesAsync(media);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    reel._failed = true;
                    return;
                }
                bool video = WiiStore.Extension(data) is ".webm" or ".mp4";
                var gate = video ? Videos : Pictures;
                await gate.WaitAsync();
                try
                {
                    Directory.CreateDirectory(cache);
                    using var maker = new Maker(reel, large);
                    if (video)
                        maker.Video(data, bytes is null ? media : null);
                    else
                        maker.Pictures(data);
                    if (!maker.Save() || !reel.OpenFile())
                        reel._failed = true;
                }
                catch (Exception error)
                {
                    // A broken file leaves the channel as PRISM draws it.
                    GD.Print($"Animation could not be prepared: {error.GetType().Name}");
                    reel._failed = true;
                }
                finally
                {
                    gate.Release();
                }
            });
            return reel;
        });
    }

    /// <summary>Closes every reel, when the interface goes; and leaves in the cache only the ones used last.</summary>
    public static void Forget(string cache)
    {
        foreach (var (key, reel) in Open.ToArray())
        {
            // One still being made stays: it will be there when the menu comes back.
            if (!reel._ready && !reel._failed)
                continue;
            Open.TryRemove(key, out _);
            reel._ready = false;
            reel._handle?.Dispose();
        }
        Task.Run(() =>
        {
            try
            {
                if (!Directory.Exists(cache))
                    return;
                long kept = 0;
                foreach (var file in new DirectoryInfo(cache).EnumerateFiles("*.reel").OrderByDescending(file => file.LastAccessTimeUtc))
                    if ((kept += file.Length) > 1536L * 1024 * 1024)
                        file.Delete();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        });
    }

    /// <summary>Takes frames, whatever they come from, to the size and the pace of a reel.</summary>
    private sealed class Maker(WiiReel reel, bool large) : IDisposable
    {
        private readonly List<(byte[] File, double Seconds)> _frames = [];
        private readonly double _pace = large ? 1 / 24.0 : 1 / 15.0, _most = large ? 30 : 15;
        private readonly Vector2 _box = large ? new(1280, 800) : new(480, 480);
        private Vector2I _size;
        private double _owed, _total;
        private string? _temporary;

        private bool Full => _total >= _most;

        /// <summary>A whole frame and how long it is seen; those faster than the pace are joined to the next.</summary>
        private void Add(Image image, double seconds)
        {
            if (Full)
                return;
            _owed += seconds;
            _total += seconds;
            if (_frames.Count > 0 && _owed < _pace * 0.98)
                return;
            if (image.GetFormat() != Image.Format.Rgb8)
                image.Convert(Image.Format.Rgb8);
            if (_size == default)
            {
                var own = (Vector2)image.GetSize();
                // The square of a channel is wide: what counts is the side that fills it.
                float scale = Math.Min(1, Math.Min(_box.X / own.X, _box.Y / own.Y));
                _size = (Vector2I)(own * scale).Round().Max(Vector2.One);
            }
            if (image.GetSize() != _size)
                image.Resize(_size.X, _size.Y, Image.Interpolation.Bilinear);
            if (_frames.Count == 0)
                reel.First((Image)image.Duplicate());
            _frames.Add((image.SaveJpgToBuffer(large ? 0.86f : 0.84f), _owed));
            _owed = 0;
        }

        public void Pictures(byte[] data)
        {
            if (GifDecoder.IsGif(data))
            {
                var gif = GifDecoder.Decode(data);
                foreach (var frame in gif.Frames)
                    Add(OverWhite(Image.CreateFromData(gif.Width, gif.Height, false, Image.Format.Rgba8, frame.Rgba)), Pace(frame.DelayMilliseconds, gif.Frames.Count));
                return;
            }
            if (AnimatedImage.Split(data) is { } moving)
            {
                var sheet = Image.CreateEmpty(moving.Width, moving.Height, false, Image.Format.Rgba8);
                foreach (var frame in moving.Frames)
                {
                    if (Full)
                        break;
                    var picture = Still(frame.File);
                    if (picture is null)
                        continue;
                    picture.Convert(Image.Format.Rgba8);
                    var before = frame.Dispose == AnimatedDispose.Restore ? (Image)sheet.Duplicate() : null;
                    var (whole, place) = (new Rect2I(0, 0, frame.Width, frame.Height), new Vector2I(frame.X, frame.Y));
                    if (frame.Blend)
                        sheet.BlendRect(picture, whole, place);
                    else
                        sheet.BlitRect(picture, whole, place);
                    Add(OverWhite((Image)sheet.Duplicate()), Pace(frame.DelayMilliseconds, moving.Frames.Count));
                    if (before is not null)
                        sheet = before;
                    else if (frame.Dispose == AnimatedDispose.Clear)
                        sheet.FillRect(new Rect2I(place, whole.Size), Colors.Transparent);
                }
                return;
            }
            if (Still(data) is { } image)
                Add(OverWhite(image), 1);
        }

        private static double Pace(int milliseconds, int frames) => frames == 1 ? 1 : milliseconds <= 10 ? 0.1 : milliseconds / 1000.0;

        private static Image? Still(byte[] data)
        {
            var image = new Image();
            var error = ArtworkProviders.ImageExtension(data) switch { ".webp" => image.LoadWebpFromBuffer(data), ".png" => image.LoadPngFromBuffer(data), _ => image.LoadJpgFromBuffer(data) };
            return error == Error.Ok && !image.IsEmpty() ? image : null;
        }

        private static Image OverWhite(Image image)
        {
            if (image.DetectAlpha() == Image.AlphaMode.None)
                return image;
            image.Convert(Image.Format.Rgba8);
            var paper = Image.CreateEmpty(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8);
            paper.Fill(Colors.White);
            paper.BlendRect(image, new Rect2I(Vector2I.Zero, image.GetSize()), Vector2I.Zero);
            return paper;
        }

        public void Video(byte[] data, string? file)
        {
            if (file is null)
                File.WriteAllBytes(file = _temporary = Path.Combine(Path.GetTempPath(), "prism-" + Guid.NewGuid().ToString("N") + WiiStore.Extension(data)), data);
            using var decoder = new VlcVideoDecoder();
            if (!decoder.Open(file))
                return;
            // Played once at its own pace, taking its pictures as they are shown.
            byte[] frame = [];
            var (left, right) = (new float[4096], new float[4096]);
            long seen = 0, quiet = Stopwatch.GetTimestamp();
            double last = -1;
            Image? held = null;
            while (!Full && !decoder.Failed)
            {
                // Its sound is not used, but the player waits until somebody takes it.
                while (decoder.ReadAudio(left, right, left.Length) > 0) { }
                long number = decoder.CopyFrame(ref frame, seen, out int width, out int height);
                double now = Stopwatch.GetElapsedTime(0).TotalSeconds;
                if (number != seen && width > 0 && frame.Length == width * height * 4)
                {
                    (seen, quiet) = (number, Stopwatch.GetTimestamp());
                    if (last >= 0 && now - last < _pace * 0.9)
                        continue;
                    if (held is not null)
                        Add(held, Math.Clamp(now - last, 0.01, 0.5));
                    held = Image.CreateFromData(width, height, false, Image.Format.Rgba8, frame);
                    last = now;
                }
                else if (decoder.Ended || Stopwatch.GetElapsedTime(quiet).TotalSeconds > 8)
                    break;
                else
                    Thread.Sleep(3);
            }
            if (held is not null)
                Add(held, 0.05);
            decoder.Stop();
            Trim();
        }

        /// <summary>Trailers end in black: a loop does not need it.</summary>
        private void Trim()
        {
            int end = _frames.Count;
            while (end > 12 && Black(_frames[end - 1].File))
                end--;
            // An animation that is dark as a whole stays as it is.
            if (end > _frames.Count / 3)
                _frames.RemoveRange(end, _frames.Count - end);
            int start = 0;
            while (start < _frames.Count - 12 && Black(_frames[start].File))
                start++;
            if (start < _frames.Count / 3)
                _frames.RemoveRange(0, start);
        }

        private static bool Black(byte[] file)
        {
            var image = new Image();
            if (image.LoadJpgFromBuffer(file) != Error.Ok)
                return false;
            image.Resize(16, 9, Image.Interpolation.Bilinear);
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 16; x++)
                    if (image.GetPixel(x, y).Luminance > 0.055f)
                        return false;
            return true;
        }

        public bool Save()
        {
            if (_frames.Count == 0)
                return false;
            string staged = reel._file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var writer = new BinaryWriter(File.Create(staged)))
            {
                writer.Write(Mark);
                writer.Write(_size.X);
                writer.Write(_size.Y);
                writer.Write(_frames.Count);
                foreach (var (file, seconds) in _frames)
                {
                    writer.Write(Math.Max(1, (int)Math.Round(seconds * 1000)));
                    writer.Write(file.Length);
                }
                foreach (var (file, _) in _frames)
                    writer.Write(file);
            }
            File.Move(staged, reel._file, overwrite: true);
            return true;
        }

        public void Dispose()
        {
            if (_temporary is null)
                return;
            try
            {
                File.Delete(_temporary);
            }
            catch (IOException) { }
        }
    }
}
