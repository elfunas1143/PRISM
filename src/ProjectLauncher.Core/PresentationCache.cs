using System.Buffers.Binary;

namespace ProjectLauncher.Core;

public sealed class PresentationCache
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);
    private readonly string _root;
    private readonly string _directory;
    private readonly object _sync = new();
    private int _generation;

    internal PresentationCache(LauncherDatabase database)
    {
        _root = Path.Combine(Path.GetDirectoryName(database.FilePath)!, "cache");
        _directory = Path.Combine(_root, "presentation-v1");
    }

    public int Generation => Volatile.Read(ref _generation);

    public byte[]? Read(PresentationSource source, int size)
    {
        string path = Entry(source, size);
        try
        {
            VerifyDirectory();
            var file = new FileInfo(path);
            if (!file.Exists || IsLink(file) || file.Length is < 33 or > ResourceStore.MaxPresentationImageBytes)
                return null;
            using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (input.Length is < 33 or > ResourceStore.MaxPresentationImageBytes)
                return null;
            var bytes = new byte[(int)input.Length];
            input.ReadExactly(bytes);
            if (!HasPreviewHeader(bytes, size))
                return null;
            if (file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1))
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            return bytes;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public void Write(PresentationSource source, int size, byte[] png, int generation)
    {
        string path = Entry(source, size);
        if (!HasPreviewHeader(png, size))
            return;
        lock (_sync)
        {
            if (generation != Generation)
                return;
            string temporary = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".stage");
            try
            {
                VerifyDirectory();
                Directory.CreateDirectory(_directory);
                if (File.Exists(path) && IsLink(new FileInfo(path)))
                    return;
                using (var output = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(png);
                File.Move(temporary, path, overwrite: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally
            {
                if (File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }

    public ResourceCleanup Inspect() => Scan(null);
    public ResourceCleanup Clear() => Scan(DateTime.MaxValue);
    public ResourceCleanup RemoveExpired() => Scan(DateTime.UtcNow - Retention);

    /// <summary>
    /// R17: keeps the cache under <paramref name="maxBytes"/>, removing the copies used least recently first (each read
    /// refreshes its date at most once a day). Returns what was removed.
    /// </summary>
    public ResourceCleanup Trim(long maxBytes)
    {
        lock (_sync)
        {
            VerifyDirectory();
            if (!Directory.Exists(_directory))
                return new ResourceCleanup(0, 0);
            var entries = new DirectoryInfo(_directory).EnumerateFiles("*.png").Where(file => !IsLink(file))
                .OrderByDescending(file => file.LastWriteTimeUtc).ToList();
            long kept = 0, removed = 0;
            int count = 0;
            foreach (var file in entries)
            {
                long length;
                try { length = file.Length; }
                catch (FileNotFoundException) { continue; }
                if (kept + length <= maxBytes)
                {
                    kept += length;
                    continue;
                }
                try
                {
                    file.Delete();
                    removed += length;
                    count++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return new ResourceCleanup(count, removed);
        }
    }

    private ResourceCleanup Scan(DateTime? before)
    {
        lock (_sync)
        {
            if (before == DateTime.MaxValue)
                Interlocked.Increment(ref _generation);
            VerifyDirectory();
            int count = 0;
            long bytes = 0;
            if (!Directory.Exists(_directory))
                return new ResourceCleanup(count, bytes);
            foreach (var file in new DirectoryInfo(_directory).EnumerateFiles())
            {
                try
                {
                    string stem = Path.GetFileNameWithoutExtension(file.Name);
                    bool entry = file.Extension == ".png" && stem.Length > 65 && stem[64] == '-'
                        && stem[..64].All(Uri.IsHexDigit) && int.TryParse(stem.AsSpan(65), out _);
                    bool stage = file.Extension == ".stage" && Guid.TryParseExact(stem, "N", out _);
                    if ((!entry && !stage) || IsLink(file) || (before is { } expiry && file.LastWriteTimeUtc >= expiry))
                        continue;
                    long length = file.Length;
                    if (before is not null)
                        file.Delete();
                    count++;
                    bytes += length;
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
            return new ResourceCleanup(count, bytes);
        }
    }

    private string Entry(PresentationSource source, int size)
    {
        if (source.Hash.Length != 64 || !source.Hash.All(Uri.IsHexDigit) || size <= 0)
            throw new ArgumentException("Invalid presentation cache key.");
        return Path.Combine(_directory, FormattableString.Invariant($"{source.Hash}-{size}.png"));
    }

    private static bool HasPreviewHeader(ReadOnlySpan<byte> png, int size)
    {
        ReadOnlySpan<byte> header = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
        if (png.Length is < 33 or > ResourceStore.MaxPresentationImageBytes || !png.StartsWith(header))
            return false;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(png[16..]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(png[20..]);
        return width > 0 && height > 0 && Math.Max(width, height) == size;
    }

    private void VerifyDirectory()
    {
        if ((Directory.Exists(_root) && IsLink(new DirectoryInfo(_root)))
            || (Directory.Exists(_directory) && IsLink(new DirectoryInfo(_directory))))
            throw new IOException("Unexpected link in presentation cache.");
    }

    private static bool IsLink(FileSystemInfo file) => file.Attributes.HasFlag(FileAttributes.ReparsePoint);
}
