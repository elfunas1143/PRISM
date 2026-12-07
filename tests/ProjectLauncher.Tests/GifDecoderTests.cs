using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class GifDecoderTests
{
    private static readonly byte[] Palette = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]; // red, green, blue, black

    [Fact]
    public void ComposesFramesWithTransparencyAndDisposal()
    {
        var gif = new GifWriter(3, 2);
        gif.Frame(0, 0, 3, 2, [0, 1, 2, 2, 1, 0], delay: 25);
        // Index 3 is transparent: the first frame stays visible under it.
        gif.Frame(1, 0, 2, 1, [3, 0], delay: 0, transparent: 3, disposal: 2);
        gif.Frame(0, 1, 1, 1, [1], delay: 7, disposal: 3);
        gif.Frame(2, 1, 1, 1, [2], delay: 5);
        var animation = GifDecoder.Decode(gif.Bytes());

        Assert.Equal((3, 2, 4), (animation.Width, animation.Height, animation.Frames.Count));
        Assert.Equal([250, 100, 70, 50], animation.Frames.Select(frame => frame.DelayMilliseconds));
        Assert.Equal(Red, Pixel(animation.Frames[0], 3, 0, 0));
        Assert.Equal(Green, Pixel(animation.Frames[0], 3, 1, 0));
        Assert.Equal(Green, Pixel(animation.Frames[1], 3, 1, 0));
        Assert.Equal(Red, Pixel(animation.Frames[1], 3, 2, 0));
        // Disposal 2 cleared the second frame's area; disposal 3 restored the canvas before the third frame.
        Assert.Equal(Clear, Pixel(animation.Frames[2], 3, 1, 0));
        Assert.Equal(Green, Pixel(animation.Frames[2], 3, 0, 1));
        Assert.Equal(Blue, Pixel(animation.Frames[3], 3, 0, 1));
        Assert.Equal(Blue, Pixel(animation.Frames[3], 3, 2, 1));
    }

    [Fact]
    public void ReadsInterlacedRowsAndLongCodes()
    {
        int width = 40, height = 9;
        var indices = Enumerable.Range(0, width * height).Select(index => (byte)(index / width % 3)).ToArray();
        var gif = new GifWriter(width, height);
        gif.Frame(0, 0, width, height, indices, delay: 10, interlaced: true);
        var frame = Assert.Single(GifDecoder.Decode(gif.Bytes()).Frames);
        for (int y = 0; y < height; y++)
            Assert.Equal((y % 3) switch { 0 => Red, 1 => Green, _ => Blue }, Pixel(frame, width, 5, y));

        var plain = new GifWriter(64, 64);
        plain.Frame(0, 0, 64, 64, Enumerable.Range(0, 64 * 64).Select(index => (byte)(index % 7 % 3)).ToArray(), delay: 10, compressed: true);
        var decoded = Assert.Single(GifDecoder.Decode(plain.Bytes()).Frames);
        Assert.Equal(Enumerable.Range(0, 64 * 64).Select(index => (index % 7 % 3) switch { 0 => Red, 1 => Green, _ => Blue }),
            Enumerable.Range(0, 64 * 64).Select(index => Pixel(decoded, 64, index % 64, index / 64)));
    }

    [Fact]
    public void RejectsInvalidFiles()
    {
        Assert.False(GifDecoder.IsGif("GIF88a"u8));
        Assert.Throws<InvalidDataException>(() => GifDecoder.Decode("not a gif"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => GifDecoder.Decode("GIF89a"u8.ToArray()));
        var huge = new GifWriter(5000, 1);
        Assert.Throws<InvalidDataException>(() => GifDecoder.Decode(huge.Bytes()));
        var empty = new GifWriter(2, 2);
        Assert.Throws<InvalidDataException>(() => GifDecoder.Decode(empty.Bytes()));
    }

    private static readonly (byte, byte, byte, byte) Red = (255, 0, 0, 255), Green = (0, 255, 0, 255), Blue = (0, 0, 255, 255), Clear = (0, 0, 0, 0);

    private static (byte, byte, byte, byte) Pixel(GifFrame frame, int width, int x, int y)
    {
        int at = (y * width + x) * 4;
        return (frame.Rgba[at], frame.Rgba[at + 1], frame.Rgba[at + 2], frame.Rgba[at + 3]);
    }

    /// <summary>Writes small GIFs. Codes stay three bits wide by clearing the table every two pixels, unless compressed.</summary>
    private sealed class GifWriter(int width, int height)
    {
        private readonly MemoryStream _body = new();

        public void Frame(int left, int top, int w, int h, byte[] indices, int delay, int transparent = -1, int disposal = 1,
            bool interlaced = false, bool compressed = false)
        {
            _body.Write([0x21, 0xF9, 4, (byte)(disposal << 2 | (transparent >= 0 ? 1 : 0)), (byte)delay, (byte)(delay >> 8),
                (byte)Math.Max(0, transparent), 0]);
            _body.WriteByte(0x2C);
            foreach (int value in new[] { left, top, w, h })
                _body.Write([(byte)value, (byte)(value >> 8)]);
            _body.WriteByte((byte)(interlaced ? 0x40 : 0));
            byte[] ordered = indices;
            if (interlaced)
            {
                var rows = Enumerable.Range(0, h).Where(row => row % 8 == 0).Concat(Enumerable.Range(0, h).Where(row => row % 8 == 4))
                    .Concat(Enumerable.Range(0, h).Where(row => row % 4 == 2)).Concat(Enumerable.Range(0, h).Where(row => row % 2 == 1));
                ordered = rows.SelectMany(row => indices.Skip(row * w).Take(w)).ToArray();
            }
            _body.WriteByte(2);
            var data = compressed ? Compress(ordered) : Encode(ordered);
            for (int offset = 0; offset < data.Length; offset += 255)
            {
                int size = Math.Min(255, data.Length - offset);
                _body.WriteByte((byte)size);
                _body.Write(data, offset, size);
            }
            _body.WriteByte(0);
        }

        public byte[] Bytes()
        {
            using var output = new MemoryStream();
            output.Write("GIF89a"u8);
            output.Write([(byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 0x81, 0, 0]);
            output.Write(Palette);
            _body.WriteTo(output);
            output.WriteByte(0x3B);
            return output.ToArray();
        }

        private static byte[] Encode(byte[] indices)
        {
            var codes = new List<int>();
            for (int index = 0; index < indices.Length; index++)
            {
                if (index % 2 == 0)
                    codes.Add(4);
                codes.Add(indices[index]);
            }
            codes.Add(5);
            return Pack(codes.Select(code => (code, 3)));
        }

        /// <summary>A real LZW encoder, so the decoder also meets growing code sizes and table resets.</summary>
        private static byte[] Compress(byte[] indices)
        {
            var output = new List<(int, int)>();
            var table = new Dictionary<string, int>();
            int size = 3, next = 6;
            output.Add((4, size));
            string current = "";
            foreach (byte value in indices)
            {
                string candidate = current + (char)value;
                if (current.Length == 0 || table.ContainsKey(candidate))
                {
                    current = candidate;
                    continue;
                }
                output.Add((current.Length == 1 ? current[0] : table[current], size));
                if (next < 4096)
                {
                    table[candidate] = next++;
                    if (next - 1 == 1 << size && size < 12)
                        size++;
                }
                else
                {
                    output.Add((4, size));
                    table.Clear();
                    size = 3;
                    next = 6;
                }
                current = ((char)value).ToString();
            }
            output.Add((current.Length == 1 ? current[0] : table[current], size));
            output.Add((5, size));
            return Pack(output);
        }

        private static byte[] Pack(IEnumerable<(int Code, int Size)> codes)
        {
            var bytes = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var (code, size) in codes)
            {
                buffer |= code << bits;
                bits += size;
                while (bits >= 8)
                {
                    bytes.Add((byte)buffer);
                    buffer >>= 8;
                    bits -= 8;
                }
            }
            if (bits > 0)
                bytes.Add((byte)buffer);
            return bytes.ToArray();
        }
    }
}
