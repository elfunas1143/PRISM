using System.IO.Compression;

namespace ProjectLauncher.Core;

/// <summary>
/// A game manual opened for reading, one page at a time. Images are a single page; CBZ files are read as a ZIP of
/// images in natural name order. Platform renderers provide additional paged formats.
/// </summary>
public sealed class GameManual : IDisposable
{
    public const int MaxPages = 2000;
    private static readonly string[] PageExtensions = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];
    private readonly Stream? _stream;
    private readonly ZipArchive? _archive;
    private readonly IReadOnlyList<ZipArchiveEntry> _pages = [];
    private readonly PresentationImage? _image;
    private readonly IManualDocument? _document;

    public string Format { get; }
    public bool Supported => Format != ".pdf" || _document is not null;
    public int PageCount => _document?.PageCount ?? (_image is not null ? 1 : _pages.Count);

    private GameManual(string format, PresentationImage? image, Stream? stream, ZipArchive? archive, IReadOnlyList<ZipArchiveEntry> pages, IManualDocument? document = null)
    {
        Format = format;
        _image = image;
        _stream = stream;
        _archive = archive;
        _pages = pages;
        _document = document;
    }

    /// <summary>Opens a stored manual. <paramref name="open"/> returns the resource bytes as a stream.</summary>
    internal static GameManual Open(string name, Func<Stream> open, long length, IManualRenderer? renderer)
    {
        string extension = Path.GetExtension(name).ToLowerInvariant();
        bool rendered = renderer?.CanOpen(extension) == true;
        if (extension == ".pdf" && !rendered)
            return new GameManual(extension, null, null, null, []);
        if (extension != ".cbz" && !rendered)
        {
            if (length > ResourceStore.MaxPresentationImageBytes || !PageExtensions.Contains(extension))
                throw new InvalidDataException("Unsupported manual page.");
            using var source = open();
            var bytes = new byte[length];
            source.ReadExactly(bytes);
            return new GameManual(extension, new PresentationImage(extension, bytes), null, null, []);
        }

        Stream stream = open();
        try
        {
            if (!stream.CanSeek)
            {
                // Compressed portable objects cannot seek; ZIP needs to, so the archive goes to a temporary file.
                using var compressed = stream;
                stream = new FileStream(Path.Combine(Path.GetTempPath(), "project-launcher-manual-" + Guid.NewGuid().ToString("N")),
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
                compressed.CopyTo(stream);
                stream.Position = 0;
            }
            if (rendered)
            {
                var document = renderer!.Open(stream);
                if (document.PageCount is > 0 and <= MaxPages)
                    return new GameManual(extension, null, stream, null, [], document);
                document.Dispose();
                throw new InvalidDataException("Unsupported manual page count.");
            }
            var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var pages = archive.Entries
                .Where(entry => entry.Name.Length > 0 && PageExtensions.Contains(Path.GetExtension(entry.Name).ToLowerInvariant())
                    && !entry.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal))
                .OrderBy(entry => entry.FullName, NaturalComparer.Instance)
                .Take(MaxPages + 1)
                .ToList();
            if (pages.Count is 0 or > MaxPages)
            {
                archive.Dispose();
                throw new InvalidDataException("Unsupported comic archive.");
            }
            return new GameManual(extension, null, stream, archive, pages);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>The page as image bytes, or null when the page is damaged or too large to show.</summary>
    public PresentationImage? ReadPage(int index, int maxSide = 2048)
    {
        if (index < 0 || index >= PageCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (_image is not null)
            return _image;
        if (_document is not null)
            return _document.RenderPage(index, Math.Clamp(maxSide, 1, 4096));
        var entry = _pages[index];
        if (entry.Length is <= 0 or > ResourceStore.MaxPresentationImageBytes)
            return null;
        try
        {
            using var page = entry.Open();
            var bytes = new byte[entry.Length];
            page.ReadExactly(bytes);
            if (page.ReadByte() != -1)
                return null;
            string extension = Path.GetExtension(entry.Name).ToLowerInvariant();
            return new PresentationImage(extension == ".jpeg" ? ".jpg" : extension, bytes);
        }
        catch (InvalidDataException) { return null; }
        catch (EndOfStreamException) { return null; }
    }

    public void Dispose()
    {
        _document?.Dispose();
        _archive?.Dispose();
        _stream?.Dispose();
    }

    /// <summary>Orders "page2" before "page10", ignoring case.</summary>
    private sealed class NaturalComparer : IComparer<string>
    {
        public static readonly NaturalComparer Instance = new();

        public int Compare(string? left, string? right)
        {
            left ??= "";
            right ??= "";
            int i = 0, j = 0;
            while (i < left.Length && j < right.Length)
            {
                if (char.IsDigit(left[i]) && char.IsDigit(right[j]))
                {
                    int startI = i, startJ = j;
                    while (i < left.Length && char.IsDigit(left[i])) i++;
                    while (j < right.Length && char.IsDigit(right[j])) j++;
                    string a = left[startI..i].TrimStart('0'), b = right[startJ..j].TrimStart('0');
                    int compare = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
                    if (compare != 0)
                        return compare;
                    continue;
                }
                int letters = char.ToLowerInvariant(left[i]).CompareTo(char.ToLowerInvariant(right[j]));
                if (letters != 0)
                    return letters;
                i++;
                j++;
            }
            return (left.Length - i).CompareTo(right.Length - j);
        }
    }
}
