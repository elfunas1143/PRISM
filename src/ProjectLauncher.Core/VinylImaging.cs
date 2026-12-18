using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;

namespace ProjectLauncher.Core;

/// <summary>
/// A decoded picture in memory, 8-bit RGBA, row by row. The record detection works on it without any image library:
/// the launcher decodes with Godot (or <see cref="PngCodec"/>) and hands the pixels over.
/// </summary>
public sealed class RgbaImage
{
    /// <summary>The largest picture the detection decodes: 8192 px on a side and 40 megapixels.</summary>
    public const int MaxSide = 8192;
    public const long MaxPixels = 40_000_000;

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public RgbaImage(int width, int height, byte[]? pixels = null)
    {
        if (width <= 0 || height <= 0 || width > MaxSide || height > MaxSide || (long)width * height > MaxPixels)
            throw new InvalidDataException("The image is empty or too large to decode.");
        Width = width;
        Height = height;
        Pixels = pixels ?? new byte[width * height * 4];
        if (Pixels.Length != width * height * 4)
            throw new ArgumentException("The pixels do not match the size.", nameof(pixels));
    }

    public void Set(int x, int y, byte r, byte g, byte b, byte a = 255)
    {
        int at = (y * Width + x) * 4;
        Pixels[at] = r;
        Pixels[at + 1] = g;
        Pixels[at + 2] = b;
        Pixels[at + 3] = a;
    }

    public (byte R, byte G, byte B, byte A) Get(int x, int y)
    {
        int at = (y * Width + x) * 4;
        return (Pixels[at], Pixels[at + 1], Pixels[at + 2], Pixels[at + 3]);
    }

    /// <summary>The colour at a point between pixels (bilinear), or transparent outside the picture.</summary>
    public Vector4 Sample(float x, float y)
    {
        x -= 0.5f;
        y -= 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        if (x0 < -1 || y0 < -1 || x0 >= Width || y0 >= Height)
            return Vector4.Zero;
        float fx = x - x0, fy = y - y0;
        Vector4 Pixel(int px, int py)
        {
            px = Math.Clamp(px, 0, Width - 1);
            py = Math.Clamp(py, 0, Height - 1);
            int at = (py * Width + px) * 4;
            return new Vector4(Pixels[at], Pixels[at + 1], Pixels[at + 2], Pixels[at + 3]);
        }
        var top = Vector4.Lerp(Pixel(x0, y0), Pixel(x0 + 1, y0), fx);
        var bottom = Vector4.Lerp(Pixel(x0, y0 + 1), Pixel(x0 + 1, y0 + 1), fx);
        return Vector4.Lerp(top, bottom, fy);
    }

    /// <summary>A smaller copy (area average) whose longer side is at most <paramref name="longest"/>; the same picture when it already fits.</summary>
    public RgbaImage Downscaled(int longest, out float scale)
    {
        int side = Math.Max(Width, Height);
        if (side <= longest)
        {
            scale = 1;
            return this;
        }
        scale = longest / (float)side;
        int width = Math.Max(1, (int)Math.Round(Width * scale)), height = Math.Max(1, (int)Math.Round(Height * scale));
        var result = new RgbaImage(width, height);
        float stepX = Width / (float)width, stepY = Height / (float)height;
        for (int y = 0; y < height; y++)
        {
            int y0 = (int)(y * stepY), y1 = Math.Max(y0 + 1, Math.Min(Height, (int)((y + 1) * stepY)));
            for (int x = 0; x < width; x++)
            {
                int x0 = (int)(x * stepX), x1 = Math.Max(x0 + 1, Math.Min(Width, (int)((x + 1) * stepX)));
                long r = 0, g = 0, b = 0, a = 0;
                for (int sy = y0; sy < y1; sy++)
                {
                    int at = (sy * Width + x0) * 4;
                    for (int sx = x0; sx < x1; sx++, at += 4)
                    {
                        r += Pixels[at];
                        g += Pixels[at + 1];
                        b += Pixels[at + 2];
                        a += Pixels[at + 3];
                    }
                }
                int count = (y1 - y0) * (x1 - x0);
                result.Set(x, y, (byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
            }
        }
        return result;
    }

    /// <summary>Luminance from 0 to 1 per pixel; transparent pixels count as white paper.</summary>
    public float[] Luminance()
    {
        var gray = new float[Width * Height];
        for (int index = 0, at = 0; index < gray.Length; index++, at += 4)
        {
            float alpha = Pixels[at + 3] / 255f;
            float value = (0.299f * Pixels[at] + 0.587f * Pixels[at + 1] + 0.114f * Pixels[at + 2]) / 255f;
            gray[index] = value * alpha + (1 - alpha);
        }
        return gray;
    }
}

/// <summary>
/// PNG without any library: decoding of 8-bit greyscale, RGB, palette and RGBA images (the common ones), and
/// encoding of RGBA with transparency for the record textures.
/// </summary>
public static class PngCodec
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static byte[] Encode(RgbaImage image)
    {
        using var output = new MemoryStream();
        output.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8;
        header[9] = 6;
        Chunk(output, "IHDR", header);
        using (var raw = new MemoryStream())
        {
            using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = image.Width * 4;
                var previous = new byte[stride];
                var filtered = new byte[stride + 1];
                for (int y = 0; y < image.Height; y++)
                {
                    // Filter «Up» compresses smooth pictures well and is cheap.
                    var row = image.Pixels.AsSpan(y * stride, stride);
                    filtered[0] = 2;
                    for (int index = 0; index < stride; index++)
                        filtered[index + 1] = (byte)(row[index] - previous[index]);
                    zlib.Write(filtered);
                    row.CopyTo(previous);
                }
            }
            Chunk(output, "IDAT", raw.ToArray());
        }
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    public static RgbaImage Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8 || !data[..8].SequenceEqual(Signature))
            throw new InvalidDataException("Not a PNG image.");
        int width = 0, height = 0, depth = 0, color = 0, interlace = 0;
        byte[]? palette = null, transparency = null;
        using var compressed = new MemoryStream();
        int at = 8;
        while (at + 8 <= data.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(data[at..]);
            string type = System.Text.Encoding.ASCII.GetString(data.Slice(at + 4, 4));
            if (length < 0 || at + 12 + (long)length > data.Length)
                throw new InvalidDataException("A PNG chunk is cut.");
            var body = data.Slice(at + 8, length);
            switch (type)
            {
                case "IHDR":
                    width = BinaryPrimitives.ReadInt32BigEndian(body);
                    height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                    depth = body[8];
                    color = body[9];
                    interlace = body[12];
                    break;
                case "PLTE":
                    palette = body.ToArray();
                    break;
                case "tRNS":
                    transparency = body.ToArray();
                    break;
                case "IDAT":
                    compressed.Write(body);
                    break;
            }
            at += 12 + length;
            if (type == "IEND")
                break;
        }
        if (depth != 8 || interlace != 0 || color is not (0 or 2 or 3 or 4 or 6))
            throw new InvalidDataException("This PNG layout is not supported here.");
        var image = new RgbaImage(width, height);
        int channels = color switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
        int stride = width * channels;
        compressed.Position = 0;
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        var current = new byte[stride];
        var previous = new byte[stride];
        for (int y = 0; y < height; y++)
        {
            int filter = zlib.ReadByte();
            zlib.ReadExactly(current);
            Unfilter(filter, current, previous, channels);
            for (int x = 0; x < width; x++)
            {
                int p = x * channels;
                switch (color)
                {
                    case 0: image.Set(x, y, current[p], current[p], current[p]); break;
                    case 2: image.Set(x, y, current[p], current[p + 1], current[p + 2]); break;
                    case 4: image.Set(x, y, current[p], current[p], current[p], current[p + 1]); break;
                    case 6: image.Set(x, y, current[p], current[p + 1], current[p + 2], current[p + 3]); break;
                    default:
                        int entry = current[p];
                        if (palette is null || entry * 3 + 2 >= palette.Length)
                            throw new InvalidDataException("A PNG palette entry is missing.");
                        image.Set(x, y, palette[entry * 3], palette[entry * 3 + 1], palette[entry * 3 + 2],
                            transparency is not null && entry < transparency.Length ? transparency[entry] : (byte)255);
                        break;
                }
            }
            (current, previous) = (previous, current);
        }
        return image;
    }

    private static void Unfilter(int filter, byte[] row, byte[] above, int step)
    {
        for (int index = 0; index < row.Length; index++)
        {
            int left = index >= step ? row[index - step] : 0, up = above[index], corner = index >= step ? above[index - step] : 0;
            row[index] = filter switch
            {
                0 => row[index],
                1 => (byte)(row[index] + left),
                2 => (byte)(row[index] + up),
                3 => (byte)(row[index] + (left + up) / 2),
                4 => (byte)(row[index] + Paeth(left, up, corner)),
                _ => throw new InvalidDataException("Unknown PNG filter.")
            };
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void Chunk(Stream output, string type, byte[] body)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, body.Length);
        output.Write(number);
        var name = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(name);
        output.Write(body);
        uint crc = Crc32(name, 0xFFFFFFFF);
        crc = Crc32(body, crc) ^ 0xFFFFFFFF;
        BinaryPrimitives.WriteUInt32BigEndian(number, crc);
        output.Write(number);
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++)
            c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private static uint Crc32(byte[] data, uint crc)
    {
        foreach (byte value in data)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}

/// <summary>Fingerprints that tell the same picture apart from re-encodings: exact (SHA-256) and perceptual (dHash).</summary>
public static class ImageFingerprint
{
    public static string Exact(ReadOnlySpan<byte> bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));

    /// <summary>A 64-bit difference hash: 9 × 8 greys, one bit per left-to-right brightening.</summary>
    public static ulong Perceptual(RgbaImage image)
    {
        // Area average to exactly 9 × 8.
        var gray = new float[9 * 8];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 9; x++)
            {
                int x0 = x * image.Width / 9, x1 = Math.Max(x0 + 1, (x + 1) * image.Width / 9);
                int y0 = y * image.Height / 8, y1 = Math.Max(y0 + 1, (y + 1) * image.Height / 8);
                double sum = 0;
                int count = 0;
                for (int sy = y0; sy < y1; sy += Math.Max(1, (y1 - y0) / 8))
                    for (int sx = x0; sx < x1; sx += Math.Max(1, (x1 - x0) / 8))
                    {
                        var (r, g, b, _) = image.Get(sx, sy);
                        sum += 0.299 * r + 0.587 * g + 0.114 * b;
                        count++;
                    }
                gray[y * 9 + x] = (float)(sum / count);
            }
        ulong hash = 0;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                if (gray[y * 9 + x + 1] > gray[y * 9 + x])
                    hash |= 1UL << (y * 8 + x);
        return hash;
    }

    public static int Distance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);

    /// <summary>Two pictures that look the same (resized or recompressed copies).</summary>
    public static bool Similar(ulong a, ulong b) => Distance(a, b) <= 6;
}
