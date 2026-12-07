namespace ProjectLauncher.Core;

/// <summary>One composed animation frame: RGBA8 pixels of the whole canvas and how long it stays visible.</summary>
public sealed record GifFrame(byte[] Rgba, int DelayMilliseconds);

public sealed record GifAnimation(int Width, int Height, IReadOnlyList<GifFrame> Frames);

/// <summary>
/// Decodes GIF87a and GIF89a images into composed RGBA frames: global and local palettes, transparency, interlacing
/// and the three disposal methods. Size limits keep a hostile file from exhausting memory; frames beyond the budget
/// are dropped and the animation keeps the ones already decoded.
/// </summary>
public static class GifDecoder
{
    public const int MaxSide = 4096;
    public const int MaxFrames = 256;
    public const long MaxDecodedBytes = 128L * 1024 * 1024;
    private const int DefaultDelay = 100;

    public static bool IsGif(ReadOnlySpan<byte> data) =>
        data.Length >= 6 && (data[..6].SequenceEqual("GIF87a"u8) || data[..6].SequenceEqual("GIF89a"u8));

    public static GifAnimation Decode(byte[] data)
    {
        if (!IsGif(data))
            throw new InvalidDataException("Not a GIF image.");
        var reader = new Reader(data, 6);
        int width = reader.UInt16();
        int height = reader.UInt16();
        int packed = reader.Byte();
        reader.Byte(); // background colour index: frames are composed on a transparent canvas
        reader.Byte(); // pixel aspect ratio
        if (width is < 1 or > MaxSide || height is < 1 or > MaxSide)
            throw new InvalidDataException("Unsupported GIF size.");
        byte[]? globalPalette = (packed & 0x80) != 0 ? reader.Bytes(3 << ((packed & 7) + 1)) : null;

        var canvas = new byte[width * height * 4];
        var frames = new List<GifFrame>();
        long frameBytes = canvas.Length;
        int delay = DefaultDelay, disposal = 0, transparent = -1;
        while (true)
        {
            int block = reader.Byte();
            if (block == 0x3B)
                break;
            if (block == 0x21)
            {
                int label = reader.Byte();
                if (label == 0xF9)
                {
                    int size = reader.Byte();
                    var control = reader.Bytes(size);
                    if (size >= 4)
                    {
                        disposal = (control[0] >> 2) & 7;
                        int hundredths = control[1] | control[2] << 8;
                        delay = hundredths <= 1 ? DefaultDelay : hundredths * 10;
                        transparent = (control[0] & 1) != 0 ? control[3] : -1;
                    }
                }
                reader.SkipSubBlocks();
                continue;
            }
            if (block != 0x2C)
                throw new InvalidDataException("Damaged GIF block.");

            int left = reader.UInt16(), top = reader.UInt16(), frameWidth = reader.UInt16(), frameHeight = reader.UInt16();
            int imagePacked = reader.Byte();
            byte[]? palette = (imagePacked & 0x80) != 0 ? reader.Bytes(3 << ((imagePacked & 7) + 1)) : globalPalette;
            if (palette is null)
                throw new InvalidDataException("GIF frame without a palette.");
            int minimumCodeSize = reader.Byte();
            if (minimumCodeSize is < 2 or > 8)
                throw new InvalidDataException("Damaged GIF image data.");
            var indices = Decompress(reader.ReadSubBlocks(), minimumCodeSize, checked(frameWidth * frameHeight));
            if (frames.Count >= MaxFrames || frameBytes + canvas.Length > MaxDecodedBytes)
                break;

            byte[]? previous = disposal == 3 ? (byte[])canvas.Clone() : null;
            bool interlaced = (imagePacked & 0x40) != 0;
            for (int row = 0; row < frameHeight; row++)
            {
                int y = top + (interlaced ? InterlacedRow(row, frameHeight) : row);
                if (y >= height)
                    continue;
                for (int column = 0; column < frameWidth; column++)
                {
                    int x = left + column;
                    int index = indices[row * frameWidth + column];
                    if (x >= width || index == transparent || index * 3 + 2 >= palette.Length)
                        continue;
                    int at = (y * width + x) * 4;
                    canvas[at] = palette[index * 3];
                    canvas[at + 1] = palette[index * 3 + 1];
                    canvas[at + 2] = palette[index * 3 + 2];
                    canvas[at + 3] = 255;
                }
            }
            frames.Add(new GifFrame((byte[])canvas.Clone(), delay));
            frameBytes += canvas.Length;

            if (disposal == 2)
            {
                for (int y = top; y < Math.Min(height, top + frameHeight); y++)
                    Array.Clear(canvas, (y * width + left) * 4, Math.Max(0, Math.Min(width, left + frameWidth) - left) * 4);
            }
            else if (previous is not null)
                canvas = previous;
            delay = DefaultDelay;
            disposal = 0;
            transparent = -1;
        }
        if (frames.Count == 0)
            throw new InvalidDataException("GIF without frames.");
        return new GifAnimation(width, height, frames);
    }

    private static int InterlacedRow(int row, int height)
    {
        // Rows are stored in four passes: every 8th from 0, every 8th from 4, every 4th from 2, every 2nd from 1.
        int pass1 = (height + 7) / 8, pass2 = (height + 3) / 8, pass3 = (height + 1) / 4;
        if (row < pass1)
            return row * 8;
        row -= pass1;
        if (row < pass2)
            return 4 + row * 8;
        row -= pass2;
        if (row < pass3)
            return 2 + row * 4;
        return 1 + (row - pass3) * 2;
    }

    private static byte[] Decompress(byte[] data, int minimumCodeSize, int pixels)
    {
        var output = new byte[pixels];
        int clear = 1 << minimumCodeSize, end = clear + 1;
        var prefix = new short[4096];
        var suffix = new byte[4096];
        var stack = new byte[4097];
        int codeSize = minimumCodeSize + 1, next = end + 1, previous = -1, first = 0, written = 0;
        int bits = 0, buffer = 0, position = 0;
        for (int code = 0; code < clear; code++)
            suffix[code] = (byte)code;
        while (written < pixels)
        {
            while (bits < codeSize)
            {
                if (position >= data.Length)
                    return output; // Truncated data: keep what was decoded, as browsers do.
                buffer |= data[position++] << bits;
                bits += 8;
            }
            int current = buffer & ((1 << codeSize) - 1);
            buffer >>= codeSize;
            bits -= codeSize;
            if (current == clear)
            {
                codeSize = minimumCodeSize + 1;
                next = end + 1;
                previous = -1;
                continue;
            }
            if (current == end)
                break;
            if (previous == -1)
            {
                if (current >= clear)
                    throw new InvalidDataException("Damaged GIF image data.");
                output[written++] = (byte)current;
                previous = first = current;
                continue;
            }
            int code = current, top = 0;
            if (current >= next)
            {
                if (current > next)
                    throw new InvalidDataException("Damaged GIF image data.");
                stack[top++] = (byte)first;
                code = previous;
            }
            while (code >= clear)
            {
                stack[top++] = suffix[code];
                code = prefix[code];
            }
            first = suffix[code];
            stack[top++] = (byte)first;
            while (top > 0 && written < pixels)
                output[written++] = stack[--top];
            if (next < 4096)
            {
                prefix[next] = (short)previous;
                suffix[next] = (byte)first;
                next++;
                if (next == 1 << codeSize && codeSize < 12)
                    codeSize++;
            }
            previous = current;
        }
        return output;
    }

    private sealed class Reader(byte[] data, int position)
    {
        private int _position = position;

        public int Byte() => _position < data.Length ? data[_position++] : throw new InvalidDataException("Truncated GIF.");

        public int UInt16() => Byte() | Byte() << 8;

        public byte[] Bytes(int count)
        {
            if (_position + count > data.Length)
                throw new InvalidDataException("Truncated GIF.");
            var bytes = data.AsSpan(_position, count).ToArray();
            _position += count;
            return bytes;
        }

        public void SkipSubBlocks()
        {
            for (int size = Byte(); size > 0; size = Byte())
                Bytes(size);
        }

        public byte[] ReadSubBlocks()
        {
            using var stream = new MemoryStream();
            for (int size = Byte(); size > 0; size = Byte())
                stream.Write(Bytes(size));
            return stream.ToArray();
        }
    }
}
