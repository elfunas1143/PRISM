using System.Text;

namespace ProjectLauncher.Core;

/// <summary>
/// Writes small uncompressed AVI videos for the tests and the controller regression: a bar crossing a coloured
/// picture (each frame differs) and, optionally, a stereo tone. Any player reads them, without codecs or downloads.
/// </summary>
public static class SyntheticVideo
{
    public const int SampleRate = 44100;

    /// <param name="paint">Optional picture: the colour (0xRRGGBB) of each pixel of each frame, given (frame, x, y) with y
    /// counted from the top; without it, the coloured picture with the moving bar.</param>
    public static void WriteAvi(string path, int width = 64, int height = 48, int fps = 10, double seconds = 2, double toneHz = 440, bool audio = true,
        Func<int, int, int, int>? paint = null)
    {
        if (width < 2 || height < 2 || fps < 1 || seconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        int frames = Math.Max(1, (int)Math.Round(seconds * fps));
        int stride = (width * 3 + 3) & ~3;
        int frameBytes = stride * height;
        int samplesPerFrame = SampleRate / fps;
        int audioBytes = samplesPerFrame * 4;
        int streams = audio ? 2 : 1;

        using var movi = new MemoryStream();
        var index = new List<(string Id, int Offset, int Size)>();
        var picture = new byte[frameBytes];
        var sound = new byte[audioBytes];
        long sample = 0;
        for (int frame = 0; frame < frames; frame++)
        {
            int bar = frame * width / frames;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int at = y * stride + x * 3;
                    if (paint is not null)
                    {
                        int rgb = paint(frame, x, height - 1 - y);
                        picture[at] = (byte)(rgb & 0xff);
                        picture[at + 1] = (byte)((rgb >> 8) & 0xff);
                        picture[at + 2] = (byte)((rgb >> 16) & 0xff);
                        continue;
                    }
                    bool inBar = Math.Abs(x - bar) < Math.Max(2, width / 16);
                    // BGR, bottom-up rows: blue to red from left to right, greener towards the top, with a white bar.
                    picture[at] = inBar ? (byte)255 : (byte)(255 - x * 255 / width);
                    picture[at + 1] = inBar ? (byte)255 : (byte)(y * 255 / height);
                    picture[at + 2] = inBar ? (byte)255 : (byte)(x * 255 / width);
                }
            Chunk(movi, index, "00db", picture);
            if (audio)
            {
                for (int item = 0; item < samplesPerFrame; item++, sample++)
                {
                    short value = (short)(Math.Sin(2 * Math.PI * toneHz * sample / SampleRate) * 12000);
                    BitConverter.TryWriteBytes(sound.AsSpan(item * 4), value);
                    BitConverter.TryWriteBytes(sound.AsSpan(item * 4 + 2), value);
                }
                Chunk(movi, index, "01wb", sound);
            }
        }

        using var header = new MemoryStream();
        using (var writer = new BinaryWriter(header, Encoding.ASCII, leaveOpen: true))
        {
            // Main header.
            writer.Write("avih"u8);
            writer.Write(56);
            writer.Write(1_000_000 / fps);
            writer.Write((frameBytes + audioBytes) * fps);
            writer.Write(0);
            writer.Write(0x10); // AVIF_HASINDEX
            writer.Write(frames);
            writer.Write(0);
            writer.Write(streams);
            writer.Write(frameBytes);
            writer.Write(width);
            writer.Write(height);
            for (int reserved = 0; reserved < 4; reserved++)
                writer.Write(0);
            // Picture stream.
            using var picturesList = new MemoryStream();
            using (var stream = new BinaryWriter(picturesList, Encoding.ASCII, leaveOpen: true))
            {
                StreamHeader(stream, "vids", "DIB ", 1, fps, frames, frameBytes, 0, width, height);
                stream.Write("strf"u8);
                stream.Write(40);
                stream.Write(40);
                stream.Write(width);
                stream.Write(height);
                stream.Write((short)1);
                stream.Write((short)24);
                stream.Write(0);
                stream.Write(frameBytes);
                stream.Write(2835);
                stream.Write(2835);
                stream.Write(0);
                stream.Write(0);
            }
            List(writer, "strl", picturesList.ToArray());
            if (audio)
            {
                using var soundList = new MemoryStream();
                using (var stream = new BinaryWriter(soundList, Encoding.ASCII, leaveOpen: true))
                {
                    StreamHeader(stream, "auds", "\0\0\0\0", 4, SampleRate * 4, frames * samplesPerFrame, audioBytes, 4, 0, 0);
                    stream.Write("strf"u8);
                    stream.Write(18);
                    stream.Write((short)1);
                    stream.Write((short)2);
                    stream.Write(SampleRate);
                    stream.Write(SampleRate * 4);
                    stream.Write((short)4);
                    stream.Write((short)16);
                    stream.Write((short)0);
                }
                List(writer, "strl", soundList.ToArray());
            }
        }

        using var file = File.Create(path);
        using var output = new BinaryWriter(file, Encoding.ASCII);
        using var body = new MemoryStream();
        using (var writer = new BinaryWriter(body, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("AVI "u8);
            List(writer, "hdrl", header.ToArray());
            List(writer, "movi", movi.ToArray());
            writer.Write("idx1"u8);
            writer.Write(index.Count * 16);
            foreach (var (id, offset, size) in index)
            {
                writer.Write(Encoding.ASCII.GetBytes(id));
                writer.Write(0x10); // AVIIF_KEYFRAME
                writer.Write(offset + 4); // from the "movi" type field
                writer.Write(size);
            }
        }
        output.Write("RIFF"u8);
        output.Write((int)body.Length);
        output.Write(body.ToArray());
    }

    /// <summary>Writes a 16-bit stereo WAV tone, for a video's separate sound.</summary>
    public static void WriteWav(string path, double seconds = 2, double toneHz = 440)
    {
        int samples = (int)(seconds * SampleRate);
        using var file = File.Create(path);
        using var writer = new BinaryWriter(file, Encoding.ASCII);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 4);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 4);
        for (int sample = 0; sample < samples; sample++)
        {
            short value = (short)(Math.Sin(2 * Math.PI * toneHz * sample / SampleRate) * 12000);
            writer.Write(value);
            writer.Write(value);
        }
    }

    private static void StreamHeader(BinaryWriter writer, string type, string handler, int scale, int rate, int length, int buffer, int sampleSize,
        int width, int height)
    {
        writer.Write("strh"u8);
        writer.Write(56);
        writer.Write(Encoding.ASCII.GetBytes(type));
        writer.Write(Encoding.ASCII.GetBytes(handler));
        writer.Write(0);
        writer.Write((short)0);
        writer.Write((short)0);
        writer.Write(0);
        writer.Write(scale);
        writer.Write(rate);
        writer.Write(0);
        writer.Write(length);
        writer.Write(buffer);
        writer.Write(-1);
        writer.Write(sampleSize);
        writer.Write((short)0);
        writer.Write((short)0);
        writer.Write((short)width);
        writer.Write((short)height);
    }

    private static void List(BinaryWriter writer, string type, byte[] content)
    {
        writer.Write("LIST"u8);
        writer.Write(content.Length + 4);
        writer.Write(Encoding.ASCII.GetBytes(type));
        writer.Write(content);
    }

    private static void Chunk(MemoryStream movi, List<(string, int, int)> index, string id, byte[] data)
    {
        index.Add((id, (int)movi.Position, data.Length));
        movi.Write(Encoding.ASCII.GetBytes(id));
        movi.Write(BitConverter.GetBytes(data.Length));
        movi.Write(data);
        if (data.Length % 2 == 1)
            movi.WriteByte(0);
    }
}
