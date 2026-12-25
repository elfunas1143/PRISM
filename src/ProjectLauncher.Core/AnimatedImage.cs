using System.Buffers.Binary;

namespace ProjectLauncher.Core;

/// <summary>A frame of an animated WebP or PNG as a still file of its own, and where and how it goes on the canvas.</summary>
public sealed record AnimatedFrame(byte[] File, int X, int Y, int Width, int Height, int DelayMilliseconds, bool Blend, AnimatedDispose Dispose);

public enum AnimatedDispose { Keep, Clear, Restore }

public sealed record AnimatedFrames(int Width, int Height, IReadOnlyList<AnimatedFrame> Frames);

/// <summary>
/// Takes animated WebP and PNG files apart into still ones, which the engine does know how to read. It reads only the
/// containers: no pixel is decoded here. A damaged end keeps the frames already found.
/// </summary>
public static class AnimatedImage
{
    public const int MaxFrames = 1200, MaxSide = 8192;

    /// <summary>The frames, or null when the file is a still picture or of another kind.</summary>
    public static AnimatedFrames? Split(byte[] data) => ArtworkProviders.ImageExtension(data) switch
    {
        ".webp" => WebP(data),
        ".png" => Png(data),
        _ => null
    };

    private static AnimatedFrames? WebP(byte[] data)
    {
        int width = 0, height = 0;
        var frames = new List<AnimatedFrame>();
        foreach (var (kind, at, length) in Riff(data, 12, data.Length))
        {
            var body = data.AsSpan(at, length);
            if (kind == "VP8X" && length >= 10)
                (width, height) = (Int24(body[4..]) + 1, Int24(body[7..]) + 1);
            if (kind != "ANMF" || length < 24 || frames.Count >= MaxFrames)
                continue;
            int wide = Int24(body[6..]) + 1, tall = Int24(body[9..]) + 1, flags = body[15];
            var pieces = Riff(data, at + 16, at + length).Where(piece => piece.Kind is "ALPH" or "VP8 " or "VP8L").ToArray();
            if (pieces.Length == 0)
                continue;
            using var file = new MemoryStream();
            file.Write("RIFF\0\0\0\0WEBP"u8);
            if (pieces.Any(piece => piece.Kind == "ALPH"))
            {
                // A separate transparency needs the extended header.
                Span<byte> header = stackalloc byte[18];
                "VP8X"u8.CopyTo(header);
                BinaryPrimitives.WriteInt32LittleEndian(header[4..], 10);
                header[8] = 0x10;
                Put24(header[12..], wide - 1);
                Put24(header[15..], tall - 1);
                file.Write(header);
            }
            foreach (var piece in pieces)
            {
                file.Write(data, piece.At - 8, 8 + piece.Length);
                if (piece.Length % 2 == 1)
                    file.WriteByte(0);
            }
            byte[] bytes = file.ToArray();
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
            frames.Add(new(bytes, Int24(body) * 2, Int24(body[3..]) * 2, wide, tall, Delay(Int24(body[12..])), (flags & 2) == 0, (flags & 1) == 1 ? AnimatedDispose.Clear : AnimatedDispose.Keep));
        }
        return Whole(width, height, frames);
    }

    private static IEnumerable<(string Kind, int At, int Length)> Riff(byte[] data, int at, int end)
    {
        while (at + 8 <= end)
        {
            string kind = System.Text.Encoding.ASCII.GetString(data, at, 4);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at + 4));
            if (length > (uint)(end - at - 8))
                yield break;
            yield return (kind, at + 8, (int)length);
            at += 8 + (int)length + (int)(length & 1);
        }
    }

    private static AnimatedFrames? Png(byte[] data)
    {
        int width = 0, height = 0, at = 8;
        bool animated = false;
        byte[] header = [];
        using var shared = new MemoryStream();
        var frames = new List<AnimatedFrame>();
        AnimatedFrame? frame = null;
        MemoryStream? pixels = null;
        void Finish()
        {
            if (frame is null || pixels is not { Length: > 0 } || frames.Count >= MaxFrames)
                return;
            byte[] own = [.. header];
            BinaryPrimitives.WriteInt32BigEndian(own, frame.Width);
            BinaryPrimitives.WriteInt32BigEndian(own.AsSpan(4), frame.Height);
            using var file = new MemoryStream();
            file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
            Chunk(file, "IHDR"u8, own);
            shared.WriteTo(file);
            Chunk(file, "IDAT"u8, pixels.ToArray());
            Chunk(file, "IEND"u8, []);
            frames.Add(frame with { File = file.ToArray() });
        }
        while (at + 12 <= data.Length)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            if (length > (uint)(data.Length - at - 12))
                break;
            string kind = System.Text.Encoding.ASCII.GetString(data, at + 4, 4);
            var body = data.AsSpan(at + 8, (int)length);
            switch (kind)
            {
                case "IHDR" when length == 13:
                    header = body.ToArray();
                    (width, height) = (BinaryPrimitives.ReadInt32BigEndian(body), BinaryPrimitives.ReadInt32BigEndian(body[4..]));
                    break;
                case "acTL":
                    animated = true;
                    break;
                case "PLTE" or "tRNS" or "gAMA" or "sRGB":
                    shared.Write(data, at, (int)length + 12);
                    break;
                case "fcTL" when length == 26:
                    Finish();
                    int number = BinaryPrimitives.ReadUInt16BigEndian(body[20..]), under = BinaryPrimitives.ReadUInt16BigEndian(body[22..]);
                    frame = new([], BinaryPrimitives.ReadInt32BigEndian(body[12..]), BinaryPrimitives.ReadInt32BigEndian(body[16..]),
                        BinaryPrimitives.ReadInt32BigEndian(body[4..]), BinaryPrimitives.ReadInt32BigEndian(body[8..]),
                        Delay(number * 1000 / (under == 0 ? 100 : under)), body[25] == 1, (AnimatedDispose)Math.Min(body[24], (byte)2));
                    pixels = new MemoryStream();
                    break;
                case "IDAT":
                    // Before the first frame's own header it is the still picture other programs show.
                    pixels?.Write(body);
                    break;
                case "fdAT" when length > 4:
                    pixels?.Write(body[4..]);
                    break;
            }
            at += (int)length + 12;
        }
        Finish();
        return animated && header.Length == 13 ? Whole(width, height, frames) : null;
    }

    private static AnimatedFrames? Whole(int width, int height, List<AnimatedFrame> frames) =>
        frames.Count > 0 && width is > 0 and <= MaxSide && height is > 0 and <= MaxSide
            && frames.All(frame => frame.X >= 0 && frame.Y >= 0 && frame.Width > 0 && frame.Height > 0 && frame.X + frame.Width <= width && frame.Y + frame.Height <= height)
            ? new(width, height, frames) : null;

    /// <summary>Browsers show anything faster than 20 ms at ten frames a second.</summary>
    private static int Delay(int milliseconds) => milliseconds < 11 ? 100 : Math.Min(milliseconds, 10_000);
    private static int Int24(ReadOnlySpan<byte> at) => at[0] | at[1] << 8 | at[2] << 16;
    private static void Put24(Span<byte> at, int value) => (at[0], at[1], at[2]) = ((byte)value, (byte)(value >> 8), (byte)(value >> 16));

    private static void Chunk(Stream file, ReadOnlySpan<byte> kind, byte[] body)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, body.Length);
        file.Write(number);
        file.Write(kind);
        file.Write(body);
        uint crc = Crc(Crc(uint.MaxValue, kind), body) ^ uint.MaxValue;
        BinaryPrimitives.WriteUInt32BigEndian(number, crc);
        file.Write(number);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }
        return crc;
    }
}
