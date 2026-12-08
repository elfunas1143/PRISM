using System.IO.Compression;

namespace ProjectLauncher.Core;

/// <summary>Limits for reading a ZIP that comes from outside: an update or a community package.</summary>
public sealed record ArchiveLimits(int MaxEntries, long MaxEntryBytes, long MaxTotalBytes, double MaxRatio, IReadOnlySet<string>? AllowedExtensions)
{
    public static ArchiveLimits Update { get; } = new(20_000, 1L << 30, 4L << 30, 200, null);
}

/// <summary>Why an archive was refused, in English (the message) and in Spanish.</summary>
public sealed class ArchiveRejectedException(string reason, string? spanish = null) : Exception(reason)
{
    public string Spanish { get; } = spanish ?? reason;
}

/// <summary>
/// Extracts ZIP archives without trusting them: every name stays inside the target folder (no absolute paths, drive
/// letters, "..", alternate data streams or device names), sizes and the compression ratio are bounded before and while
/// writing, and the result appears only when everything was valid.
/// </summary>
public static class SafeArchive
{
    private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <summary>The checked relative path of an entry, with forward slashes, or the reason it is refused.</summary>
    public static string NormalizeEntry(string name)
    {
        string path = name.Replace('\\', '/');
        if (path.Length == 0 || path.Length > 240 || path.StartsWith('/') || path.Contains(':') || path.Contains('\0'))
            throw new ArchiveRejectedException($"unsafe path: {name}", $"ruta insegura: {name}");
        var parts = path.TrimEnd('/').Split('/');
        foreach (string part in parts)
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith(' ') || part.EndsWith('.')
                || DeviceNames.Contains(Path.GetFileNameWithoutExtension(part)) || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArchiveRejectedException($"unsafe path: {name}", $"ruta insegura: {name}");
        }
        return string.Join('/', parts);
    }

    /// <summary>Checks the whole archive and returns its files (without folders) with their normalized paths.</summary>
    public static IReadOnlyList<(ZipArchiveEntry Entry, string Path)> Inspect(ZipArchive archive, ArchiveLimits limits)
    {
        if (archive.Entries.Count > limits.MaxEntries)
            throw new ArchiveRejectedException($"too many files ({archive.Entries.Count})", $"demasiados archivos ({archive.Entries.Count})");
        var files = new List<(ZipArchiveEntry, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            string path = NormalizeEntry(entry.FullName);
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                continue;
            if (!seen.Add(path))
                throw new ArchiveRejectedException($"duplicate file: {path}", $"archivo duplicado: {path}");
            if (limits.AllowedExtensions is { } allowed && !allowed.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new ArchiveRejectedException($"file type not allowed: {path}", $"tipo de archivo no permitido: {path}");
            if (entry.Length < 0 || entry.Length > limits.MaxEntryBytes)
                throw new ArchiveRejectedException($"file too large: {path}", $"archivo demasiado grande: {path}");
            if (entry.CompressedLength > 0 && entry.Length / (double)entry.CompressedLength > limits.MaxRatio)
                throw new ArchiveRejectedException($"suspicious compression: {path}", $"compresión sospechosa: {path}");
            total += entry.Length;
            if (total > limits.MaxTotalBytes)
                throw new ArchiveRejectedException("the archive is too large once extracted", "el archivo es demasiado grande al extraerlo");
            files.Add((entry, path));
        }
        return files;
    }

    /// <summary>
    /// Extracts into <paramref name="target"/>, which must not exist yet. Writing stops at the declared size of every
    /// entry, so a header that lies cannot fill the disk. On any problem nothing is left behind.
    /// </summary>
    public static IReadOnlyList<string> Extract(ZipArchive archive, string target, ArchiveLimits limits)
    {
        var files = Inspect(archive, limits);
        string root = Path.GetFullPath(target);
        if (Directory.Exists(root) || File.Exists(root))
            throw new IOException("The target folder already exists.");
        string staging = root + ".partial-" + Guid.NewGuid().ToString("N")[..8];
        Directory.CreateDirectory(staging);
        try
        {
            string stagingRoot = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
            long total = 0;
            foreach (var (entry, relative) in files)
            {
                string destination = Path.GetFullPath(Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!destination.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase))
                    throw new ArchiveRejectedException($"unsafe path: {relative}", $"ruta insegura: {relative}");
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var input = entry.Open();
                using var output = File.Create(destination);
                var buffer = new byte[81920];
                long written = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    written += read;
                    total += read;
                    if (written > entry.Length || written > limits.MaxEntryBytes || total > limits.MaxTotalBytes)
                        throw new ArchiveRejectedException($"file larger than declared: {relative}", $"archivo mayor de lo declarado: {relative}");
                    output.Write(buffer, 0, read);
                }
            }
            Directory.Move(staging, root);
            return files.Select(file => file.Path).ToList();
        }
        catch
        {
            try { Directory.Delete(staging, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }
}
