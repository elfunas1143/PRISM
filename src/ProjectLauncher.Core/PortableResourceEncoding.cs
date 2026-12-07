using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace ProjectLauncher.Core;

internal static class PortableResourceEncoding
{
    private static ReadOnlySpan<byte> Magic => "PLMEDIA1"u8;
    private const int HeaderLength = 16;

    internal static bool IsCandidate(FileInfo file, long logicalLength)
    {
        if (file.Length <= HeaderLength || file.Length >= logicalLength)
            return false;
        try
        {
            using var input = OpenFile(file.FullName);
            return ReadHeader(input, logicalLength);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static void Encode(Stream input, Stream output)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteInt64LittleEndian(header[8..], input.Length);
        output.Write(header);
        using var compressed = new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true);
        input.CopyTo(compressed);
    }

    internal static Stream Open(string path, long logicalLength)
    {
        var input = OpenFile(path);
        if (input.Length == logicalLength)
            return input;
        try
        {
            if (!ReadHeader(input, logicalLength))
                throw new InvalidDataException("Invalid managed resource encoding.");
            return new BrotliStream(input, CompressionMode.Decompress);
        }
        catch
        {
            input.Dispose();
            throw;
        }
    }

    internal static bool Matches(Stream input, long logicalLength, string hash)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[64 * 1024];
        long remaining = logicalLength;
        while (remaining > 0)
        {
            int count = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
            if (count == 0)
                return false;
            digest.AppendData(buffer, 0, count);
            remaining -= count;
        }
        return input.ReadByte() == -1 && Convert.ToHexString(digest.GetHashAndReset()).Equals(hash, StringComparison.Ordinal);
    }

    private static FileStream OpenFile(string path) => File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    private static bool ReadHeader(Stream input, long logicalLength)
    {
        if (input.Length <= HeaderLength || input.Length >= logicalLength)
            return false;
        Span<byte> header = stackalloc byte[HeaderLength];
        input.ReadExactly(header);
        return header[..8].SequenceEqual(Magic) && BinaryPrimitives.ReadInt64LittleEndian(header[8..]) == logicalLength;
    }
}
